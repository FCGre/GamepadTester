using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;
using Microsoft.Win32.SafeHandles;

namespace GamepadTesterOffline.Backends
{
    public sealed class SonyHidController : IGamepadBackend
    {
        private readonly DetectedDeviceInfo _info;
        private readonly ControllerSnapshot _latest;
        private readonly SnapshotTripleBuffer _triple;
        private readonly OverlappedHidReader _hidIo = new OverlappedHidReader();
        private readonly object _outBufLock = new object();
        private byte[] _outputBuf = new byte[128];

        private SafeFileHandle _handle;
        private Thread _readThread;
        private volatile bool _running;
        private bool _readOnlyMode;
        private string _interferenceNote;
        private byte _btSeq = 0;
        private volatile bool _switchCenterInit;
        private int _swCenterLX = 2048, _swCenterLY = 2048, _swCenterRX = 2048, _swCenterRY = 2048;

        public ControllerKind Kind { get { return _info.Kind; } }
        public bool IsRunning { get { return _running; } }
        public string LastError { get; private set; }

        public SonyHidController(DetectedDeviceInfo info)
        {
            _info = info;
            _latest = new ControllerSnapshot
            {
                Connected = false,
                Kind = info.Kind,
                Transport = info.Transport,
                DeviceName = info.DisplayName,
                DeviceId = info.Id,
                VendorId = info.VendorId,
                ProductId = info.ProductId,
                HasTouchpad = (info.Kind != ControllerKind.SwitchPro),
                TouchpadMaxX = 1920,
                TouchpadMaxY = info.Kind == ControllerKind.DualShock4 ? 943 : 1080,
                HasIMU = true,
                HasBattery = true,
                SupportsRumble = (info.Kind != ControllerKind.SwitchPro),
                SupportsLightbar = (info.Kind != ControllerKind.SwitchPro),
                SupportsAdaptiveTriggers = (info.Kind == ControllerKind.DualSense || info.Kind == ControllerKind.DualSenseEdge),
                HasHidChatter = true,
                HidButtonTested = new bool[ButtonChatterEngine.ButtonCount],
                HidButtonClicks = new int[ButtonChatterEngine.ButtonCount],
                HidButtonChatters = new int[ButtonChatterEngine.ButtonCount],
                HidButtonBounceMs = new double[ButtonChatterEngine.ButtonCount]
            };
            _triple = new SnapshotTripleBuffer(_latest);
        }

        public void ResetDiagnostics()
        {
            _hidIo.RequestDiagnosticReset();
        }

        public void RecenterSwitchProSticks()
        {
            _switchCenterInit = false;
        }

        public bool Start()
        {
            _handle = NativeMethods.CreateFile(
                _info.DevicePath,
                NativeMethods.GENERIC_READ | NativeMethods.GENERIC_WRITE,
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero,
                NativeMethods.OPEN_EXISTING,
                NativeMethods.FILE_FLAG_OVERLAPPED,
                IntPtr.Zero);

            if (_handle.IsInvalid)
            {
                // Retry read-only if write access is blocked by another driver (Steam Input, DS4Windows, etc.)
                _handle = NativeMethods.CreateFile(
                    _info.DevicePath,
                    NativeMethods.GENERIC_READ,
                    NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    NativeMethods.OPEN_EXISTING,
                    NativeMethods.FILE_FLAG_OVERLAPPED,
                    IntPtr.Zero);
                if (!_handle.IsInvalid)
                {
                    _readOnlyMode = true;
                    _interferenceNote = HidDeviceEnumerator.DetectInterferingSoftware();
                    AppLogger.Warn("HID opened in Read-Only mode for " + _info.DisplayName +
                        (string.IsNullOrEmpty(_interferenceNote) ? "" : (" (Active: " + _interferenceNote + ")")));
                }
            }

            if (_handle.IsInvalid)
            {
                string lockHint = HidDeviceEnumerator.DetectInterferingSoftware();
                LastError = "Unable to open HID device (Error " + Marshal.GetLastWin32Error() + ")"
                    + (string.IsNullOrEmpty(lockHint) ? "" : (" — Possible exclusive lock by: " + lockHint));
                return false;
            }

            // Trigger full Bluetooth extended report mode if connected via Bluetooth
            if (_info.Transport == ConnectionTransport.Bluetooth)
            {
                try
                {
                    if (_info.Kind == ControllerKind.DualShock4)
                    {
                        byte[] feat = new byte[Math.Max(37, _info.FeatureReportLength)];
                        feat[0] = 0x02;
                        NativeMethods.HidD_GetFeature(_handle, feat, feat.Length);
                    }
                    else if (_info.Kind == ControllerKind.DualSense || _info.Kind == ControllerKind.DualSenseEdge)
                    {
                        byte[] feat = new byte[Math.Max(41, _info.FeatureReportLength)];
                        feat[0] = 0x05;
                        NativeMethods.HidD_GetFeature(_handle, feat, feat.Length);
                    }
                }
                catch
                {
                    // Non-fatal; fallback parser still handles 0x01 minimal packets
                }
            }

            // Trigger Switch Pro full 0x30 mode if Nintendo Switch Pro
            if (_info.Kind == ControllerKind.SwitchPro)
            {
                InitSwitchProController();
            }
            else
            {
                // Safely read read-only Firmware / Hardware / MAC Feature Reports
                ReadControllerHardwareInfo();
            }

            _running = true;
            _latest.Connected = true;
            _latest.IsReadOnlyMode = _readOnlyMode;
            _latest.InterferenceWarning = _interferenceNote;
            _triple.InitializeFrom(_latest);

            _readThread = new Thread(ReadLoop)
            {
                IsBackground = true,
                Name = "SonyHidReader"
            };
            _readThread.Start();
            return true;
        }

        private void ReadControllerHardwareInfo()
        {
            _latest.HardwareInfo = SonyFeatureAndOutputHelper.ReadControllerHardwareInfo(_handle, _info);
        }

        public ControllerSnapshot GetSnapshot()
        {
            return _triple.AcquireLatest();
        }

        public int DrainRecentIntervals(double[] dest)
        {
            return _hidIo.DrainRecentIntervals(dest);
        }

        private void ReadLoop()
        {
            _hidIo.RunReadLoop(
                _handle,
                Math.Max(78, _info.InputReportLength),
                4.0,
                0.1,
                delegate { return _running; },
                delegate(byte[] buffer, int copyLen, long packetCount, double avgIntervalMs, long nowTicks)
                {
                    _latest.Connected = true;
                    _latest.ConnectionLost = false;
                    _latest.PacketCount = packetCount;
                    _latest.IntervalMs = avgIntervalMs;
                    _latest.PollingRateHz = avgIntervalMs > 0.01 ? (1000.0 / avgIntervalMs) : 0.0;
                    _latest.LastReportId = buffer[0];

                    if (_info.Kind == ControllerKind.DualShock4)
                    {
                        ParseDualShock4(buffer, copyLen, _latest);
                    }
                    else if (_info.Kind == ControllerKind.SwitchPro)
                    {
                        bool swInit = _switchCenterInit;
                        ParseSwitchProPacket(buffer, copyLen, _latest,
                            ref swInit, ref _swCenterLX, ref _swCenterLY, ref _swCenterRX, ref _swCenterRY);
                        _switchCenterInit = swInit;
                    }
                    else
                    {
                        ParseDualSense(buffer, copyLen, _latest);
                    }

                    _hidIo.UpdateChatter(_latest, nowTicks);
                    _triple.Publish(_latest);
                },
                delegate
                {
                    _latest.ConnectionLost = true;
                    _triple.Publish(_latest);
                },
                delegate
                {
                    _latest.Connected = false;
                    _triple.Publish(_latest);
                });
        }

        public static void ParseDualShock4(byte[] data, int len, ControllerSnapshot s)
        {
            SonyProtocolParsers.ParseDualShock4(data, len, s);
        }

        public static void ParseDualSense(byte[] data, int len, ControllerSnapshot s)
        {
            SonyProtocolParsers.ParseDualSense(data, len, s);
        }

        private void InitSwitchProController()
        {
            try
            {
                if (_info.Transport == ConnectionTransport.USB)
                {
                    byte[] hs1 = new byte[Math.Max(64, _info.OutputReportLength)];
                    hs1[0] = 0x80; hs1[1] = 0x02;
                    WriteOutputReport(hs1, false);
                    Thread.Sleep(25);
                    byte[] hs2 = new byte[Math.Max(64, _info.OutputReportLength)];
                    hs2[0] = 0x80; hs2[1] = 0x04;
                    WriteOutputReport(hs2, false);
                    Thread.Sleep(25);
                }
                // Subcommand 0x03 -> 0x30 (Standard full mode with IMU & 12-bit sticks)
                byte[] cmd = new byte[Math.Max(49, _info.OutputReportLength)];
                cmd[0] = 0x01;
                cmd[1] = 0x00;
                cmd[2] = 0x00; cmd[3] = 0x01; cmd[4] = 0x40; cmd[5] = 0x40;
                cmd[6] = 0x00; cmd[7] = 0x01; cmd[8] = 0x40; cmd[9] = 0x40;
                cmd[10] = 0x03;
                cmd[11] = 0x30;
                WriteOutputReport(cmd, false);
            }
            catch { }
        }

        public static void ParseSwitchProPacket(
            byte[] data,
            int len,
            ControllerSnapshot s,
            ref bool switchCenterInit,
            ref int swCenterLX,
            ref int swCenterLY,
            ref int swCenterRX,
            ref int swCenterRY)
        {
            SonyProtocolParsers.ParseSwitchProPacket(
                data, len, s,
                ref switchCenterInit, ref swCenterLX, ref swCenterLY, ref swCenterRX, ref swCenterRY);
        }

        public bool SendFeedback(
            byte leftRumble,
            byte rightRumble,
            byte ledR,
            byte ledG,
            byte ledB,
            byte playerLedMask,
            AdaptiveTriggerMode leftTriggerMode,
            byte leftTriggerStrength,
            AdaptiveTriggerMode rightTriggerMode,
            byte rightTriggerStrength)
        {
            if (_handle == null || _handle.IsInvalid || _handle.IsClosed || _info.Kind == ControllerKind.SwitchPro)
                return false;

            lock (_outBufLock)
            {
                int needed = Math.Max(78, _info.OutputReportLength);
                if (_outputBuf.Length < needed) _outputBuf = new byte[needed];
                bool isBt;
                int pktLen = (_info.Kind == ControllerKind.DualShock4)
                    ? SonyFeatureAndOutputHelper.FillDualShock4OutputPacket(_info, _outputBuf, leftRumble, rightRumble, ledR, ledG, ledB, out isBt)
                    : SonyFeatureAndOutputHelper.FillDualSenseOutputPacket(
                        _info, _outputBuf, ref _btSeq, leftRumble, rightRumble, ledR, ledG, ledB, playerLedMask,
                        leftTriggerMode, leftTriggerStrength, rightTriggerMode, rightTriggerStrength, out isBt);
                if (pktLen <= 0) return false;
                return _hidIo.WriteOutput(_handle, _outputBuf, pktLen, isBt);
            }
        }

        public bool SetControllerSpeakerMode(bool enableSpeaker, byte ledR, byte ledG, byte ledB, byte playerLedMask)
        {
            if (_handle == null || _handle.IsInvalid || _handle.IsClosed || _info.Kind == ControllerKind.SwitchPro)
                return false;

            bool isBt;
            byte[] pkt = SonyFeatureAndOutputHelper.BuildSpeakerModePacket(
                _info, ref _btSeq, enableSpeaker, ledR, ledG, ledB, playerLedMask, out isBt);
            return WriteOutputReport(pkt, isBt);
        }

        public static void ApplySpeakerRoutingToDualShock4(byte[] pkt, bool isBluetooth, bool enableSpeaker)
        {
            SonyProtocolParsers.ApplySpeakerRoutingToDualShock4(pkt, isBluetooth, enableSpeaker);
        }

        public static void ApplySpeakerRoutingToDualSense(byte[] pkt, int commonOffset, bool enableSpeaker)
        {
            SonyProtocolParsers.ApplySpeakerRoutingToDualSense(pkt, commonOffset, enableSpeaker);
        }

        private bool WriteOutputReport(byte[] pkt, bool preferHidSetOutput)
        {
            if (_handle == null || _handle.IsInvalid || _handle.IsClosed || _info.Kind == ControllerKind.SwitchPro)
                return false;
            return _hidIo.WriteOutput(_handle, pkt, preferHidSetOutput);
        }

        public static uint ComputeBtCrc32(byte seedByte, byte[] data, int length)
        {
            return SonyProtocolParsers.ComputeBtCrc32(seedByte, data, length);
        }

        public void Dispose()
        {
            _running = false;
            try
            {
                if (_handle != null && !_handle.IsInvalid && !_handle.IsClosed)
                    NativeMethods.CancelIoEx(_handle, IntPtr.Zero);
            }
            catch { }

            try
            {
                if (_readThread != null && _readThread.IsAlive)
                    _readThread.Join(500);
            }
            catch { }

            try { _hidIo.Dispose(); } catch { }

            try
            {
                if (_handle != null && !_handle.IsInvalid && !_handle.IsClosed)
                    _handle.Close();
            }
            catch { }
        }
    }
}

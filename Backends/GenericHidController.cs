using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;
using Microsoft.Win32.SafeHandles;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Universal Win32 HID backend using Windows HidP report descriptor parsing (hid.dll)
    /// for third-party USB and Bluetooth HID controllers (8BitDo, Logitech DirectInput, Hori, PDP, PowerA, GameSir, clones).
    /// </summary>
    public sealed class GenericHidController : IGamepadBackend
    {
        private struct AxisRange
        {
            public bool Present;
            public ushort UsagePage;
            public ushort Usage;
            public int LogicalMin;
            public int LogicalMax;
            public ushort BitSize;
        }

        private readonly DetectedDeviceInfo _info;
        private readonly ControllerSnapshot _latest;
        private readonly SnapshotTripleBuffer _triple;
        private readonly OverlappedHidReader _hidIo = new OverlappedHidReader();
        private ushort[] _usageScratch = new ushort[32];

        private SafeFileHandle _handle;
        private IntPtr _preparsedData = IntPtr.Zero;
        private Thread _readThread;
        private volatile bool _running;

        private AxisRange _axX, _axY, _axZ, _axRx, _axRy, _axRz, _axSlider, _hat;
        private AxisRange _axSimBrake, _axSimAccel;
        private uint _maxUsages;

        public ControllerKind Kind { get { return _info.Kind; } }
        public string LastError { get; private set; }

        public GenericHidController(DetectedDeviceInfo info)
        {
            _info = info;
            _latest = new ControllerSnapshot
            {
                Connected = false,
                IsThirdParty = info.IsThirdParty,
                Kind = info.Kind,
                Transport = info.Transport,
                DeviceName = info.DisplayName,
                DeviceId = info.Id,
                VendorId = info.VendorId,
                ProductId = info.ProductId,
                HasTouchpad = false,
                HasIMU = false,
                HasBattery = false,
                SupportsRumble = false,
                SupportsLightbar = false,
                SupportsAdaptiveTriggers = false,
                HasHidChatter = true,
                HidButtonTested = new bool[ButtonChatterEngine.ButtonCount],
                HidButtonClicks = new int[ButtonChatterEngine.ButtonCount],
                HidButtonChatters = new int[ButtonChatterEngine.ButtonCount],
                HidButtonBounceMs = new double[ButtonChatterEngine.ButtonCount]
            };
            _triple = new SnapshotTripleBuffer(_latest);
        }

        public bool Start()
        {
            try
            {
                _handle = NativeMethods.CreateFile(
                    _info.DevicePath,
                    NativeMethods.GENERIC_READ,
                    NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                    IntPtr.Zero,
                    NativeMethods.OPEN_EXISTING,
                    NativeMethods.FILE_FLAG_OVERLAPPED,
                    IntPtr.Zero);

                if (_handle == null || _handle.IsInvalid)
                {
                    LastError = "Unable to open generic HID device handle.";
                    return false;
                }

                if (!NativeMethods.HidD_GetPreparsedData(_handle, out _preparsedData) || _preparsedData == IntPtr.Zero)
                {
                    LastError = "Unable to inspect HID descriptor.";
                    Dispose();
                    return false;
                }

                NativeMethods.HIDP_CAPS caps;
                if (NativeMethods.HidP_GetCaps(_preparsedData, out caps) < 0)
                {
                    LastError = "Unable to read HID capabilities.";
                    Dispose();
                    return false;
                }

                ParseValueDescriptor(caps.NumberInputValueCaps);
                _maxUsages = Math.Max(32u, NativeMethods.HidP_MaxUsageListLength(NativeMethods.HidP_Input, 0x09, _preparsedData));
                _usageScratch = new ushort[_maxUsages];
                _triple.InitializeFrom(_latest);

                _running = true;
                _readThread = new Thread(ReadLoop)
                {
                    IsBackground = true,
                    Priority = ThreadPriority.AboveNormal,
                    Name = "GenericHidReadThread"
                };
                _readThread.Start();
                return true;
            }
            catch (Exception ex)
            {
                LastError = ex.Message;
                Dispose();
                return false;
            }
        }

        private void ParseValueDescriptor(ushort capCount)
        {
            if (capCount == 0) return;
            var vCaps = new NativeMethods.HIDP_VALUE_CAPS[capCount];
            ushort len = capCount;
            if (NativeMethods.HidP_GetValueCaps(NativeMethods.HidP_Input, vCaps, ref len, _preparsedData) < 0)
                return;

            for (int i = 0; i < len; i++)
            {
                var vc = vCaps[i];
                if (vc.UsagePage != 0x01 && vc.UsagePage != 0x02) continue; // Generic Desktop or Simulation Controls
                int lMin = vc.LogicalMin;
                int lMax = vc.LogicalMax;
                if (lMax <= lMin)
                {
                    lMin = 0;
                    lMax = vc.BitSize >= 16 ? 65535 : ((1 << Math.Max(1, (int)vc.BitSize)) - 1);
                }

                ushort startUsage = vc.UsageMin;
                ushort endUsage = vc.IsRange != 0 ? Math.Min(vc.UsageMax, (ushort)(vc.UsageMin + 7)) : vc.UsageMin;
                for (ushort usage = startUsage; usage <= endUsage; usage++)
                {
                    var ar = new AxisRange
                    {
                        Present = true,
                        UsagePage = vc.UsagePage,
                        Usage = usage,
                        LogicalMin = lMin,
                        LogicalMax = lMax,
                        BitSize = vc.BitSize
                    };
                    AssignValueRange(vc.UsagePage, usage, ar);
                }
            }
        }

        private void AssignValueRange(ushort usagePage, ushort usage, AxisRange ar)
        {
            if (usagePage == 0x01)
            {
                switch (usage)
                {
                    case 0x30: _axX = ar; break;       // X (Left Stick X)
                    case 0x31: _axY = ar; break;       // Y (Left Stick Y)
                    case 0x32: _axZ = ar; break;       // Z (Right Stick X or LT)
                    case 0x33: _axRx = ar; break;      // Rx (LT or Right Stick X)
                    case 0x34: _axRy = ar; break;      // Ry (RT or Right Stick Y)
                    case 0x35: _axRz = ar; break;      // Rz (Right Stick Y)
                    case 0x36: _axSlider = ar; break;  // Slider
                    case 0x39: _hat = ar; break;       // Hat switch (D-Pad)
                }
            }
            else if (usagePage == 0x02)
            {
                switch (usage)
                {
                    case 0xC4: _axSimAccel = ar; break; // Accelerator (R2)
                    case 0xC5: _axSimBrake = ar; break; // Brake (L2)
                }
            }
        }

        private float ReadNormalizedAxis(AxisRange ar, byte[] report, int reportLen, out byte rawByte)
        {
            rawByte = 128;
            if (!ar.Present) return 0f;
            uint raw;
            if (NativeMethods.HidP_GetUsageValue(NativeMethods.HidP_Input, ar.UsagePage, 0, ar.Usage, out raw, _preparsedData, report, (uint)reportLen) < 0)
                return 0f;
            return NormalizeLogicalValue(raw, ar.LogicalMin, ar.LogicalMax, ar.BitSize, true, out rawByte);
        }

        private float ReadTriggerValue(AxisRange ar, byte[] report, int reportLen, out byte rawByte)
        {
            rawByte = 0;
            if (!ar.Present) return 0f;
            uint raw;
            if (NativeMethods.HidP_GetUsageValue(NativeMethods.HidP_Input, ar.UsagePage, 0, ar.Usage, out raw, _preparsedData, report, (uint)reportLen) < 0)
                return 0f;
            return NormalizeLogicalValue(raw, ar.LogicalMin, ar.LogicalMax, ar.BitSize, false, out rawByte);
        }

        internal static float NormalizeLogicalValue(uint raw, int logicalMin, int logicalMax, ushort bitSize, bool signedSymmetric, out byte rawByte)
        {
            double val;
            if (logicalMin < 0 && bitSize > 0 && bitSize < 32)
            {
                uint signBit = 1u << (bitSize - 1);
                uint mask = (1u << bitSize) - 1u;
                uint v = raw & mask;
                val = (v & signBit) != 0 ? (double)((int)(v | ~mask)) : (double)v;
            }
            else
            {
                val = raw;
            }

            double span = Math.Max(1.0, (double)logicalMax - logicalMin);
            double unit = (val - logicalMin) / span;
            if (unit < 0.0) unit = 0.0;
            if (unit > 1.0) unit = 1.0;
            rawByte = (byte)Math.Round(unit * 255.0);
            if (!signedSymmetric) return (float)unit;
            float f = (float)(unit * 2.0 - 1.0);
            return f < -1f ? -1f : (f > 1f ? 1f : f);
        }

        private void ReadLoop()
        {
            _hidIo.RunReadLoop(
                _handle,
                Math.Max(64, _info.InputReportLength),
                8.0,
                0.12,
                delegate { return _running; },
                delegate(byte[] buffer, int copyLen, long packetCount, double avgIntervalMs, long nowTicks)
                {
                    _latest.Connected = true;
                    _latest.ConnectionLost = false;
                    _latest.PacketCount = packetCount;
                    _latest.IntervalMs = avgIntervalMs;
                    _latest.PollingRateHz = avgIntervalMs > 0.01 ? (1000.0 / avgIntervalMs) : 0.0;
                    _latest.LastReportId = buffer[0];

                    DecodeGenericHidReport(buffer, copyLen);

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

        private void DecodeGenericHidReport(byte[] report, int len)
        {
            _latest.LeftStickX = ReadNormalizedAxis(_axX, report, len, out _latest.RawLX);
            _latest.LeftStickY = ReadNormalizedAxis(_axY, report, len, out _latest.RawLY);

            // Standard DirectInput uses Z + Rz for Right Stick; modern HID uses Rx + Ry (or Simulation 0x02 Brake/Accel triggers)
            if (_axZ.Present && _axRz.Present)
            {
                _latest.RightStickX = ReadNormalizedAxis(_axZ, report, len, out _latest.RawRX);
                _latest.RightStickY = ReadNormalizedAxis(_axRz, report, len, out _latest.RawRY);
                if (_axSimBrake.Present || _axSimAccel.Present)
                {
                    _latest.L2 = _axSimBrake.Present ? ReadTriggerValue(_axSimBrake, report, len, out _latest.RawL2) : 0f;
                    _latest.R2 = _axSimAccel.Present ? ReadTriggerValue(_axSimAccel, report, len, out _latest.RawR2) : 0f;
                }
                else if (_axRx.Present && _axRy.Present)
                {
                    _latest.L2 = ReadTriggerValue(_axRx, report, len, out _latest.RawL2);
                    _latest.R2 = ReadTriggerValue(_axRy, report, len, out _latest.RawR2);
                }
            }
            else if (_axRx.Present && _axRy.Present)
            {
                _latest.RightStickX = ReadNormalizedAxis(_axRx, report, len, out _latest.RawRX);
                _latest.RightStickY = ReadNormalizedAxis(_axRy, report, len, out _latest.RawRY);
                if (_axSimBrake.Present || _axSimAccel.Present)
                {
                    _latest.L2 = _axSimBrake.Present ? ReadTriggerValue(_axSimBrake, report, len, out _latest.RawL2) : 0f;
                    _latest.R2 = _axSimAccel.Present ? ReadTriggerValue(_axSimAccel, report, len, out _latest.RawR2) : 0f;
                }
            }
            else if (_axSimBrake.Present || _axSimAccel.Present)
            {
                _latest.L2 = _axSimBrake.Present ? ReadTriggerValue(_axSimBrake, report, len, out _latest.RawL2) : 0f;
                _latest.R2 = _axSimAccel.Present ? ReadTriggerValue(_axSimAccel, report, len, out _latest.RawR2) : 0f;
            }

            _latest.Buttons = new ButtonStates();
            if (_hat.Present)
            {
                uint hv;
                if (NativeMethods.HidP_GetUsageValue(NativeMethods.HidP_Input, 0x01, 0, 0x39, out hv, _preparsedData, report, (uint)len) >= 0)
                {
                    int step = (int)hv - _hat.LogicalMin;
                    int stepCount = Math.Max(4, _hat.LogicalMax - _hat.LogicalMin + 1);
                    MapHatStep(step, stepCount, ref _latest.Buttons);
                }
            }

            uint uLen = _maxUsages;
            ushort[] usages = _usageScratch;
            uint mask = 0;
            if (NativeMethods.HidP_GetUsages(NativeMethods.HidP_Input, 0x09, 0, usages, ref uLen, _preparsedData, report, (uint)len) >= 0)
            {
                for (int i = 0; i < uLen; i++)
                {
                    int b = usages[i] - 1;
                    if (b >= 0 && b < 16)
                        mask |= (1u << b);
                }
            }

            _latest.RawButtonMask = mask;
            _latest.RawButtonCount = 16;

            // Standard 1..14 DirectInput / Android / Generic HID gamepad button order
            _latest.Buttons.Square = (mask & 0x0001) != 0;
            _latest.Buttons.Cross = (mask & 0x0002) != 0;
            _latest.Buttons.Circle = (mask & 0x0004) != 0;
            _latest.Buttons.Triangle = (mask & 0x0008) != 0;
            _latest.Buttons.L1 = (mask & 0x0010) != 0;
            _latest.Buttons.R1 = (mask & 0x0020) != 0;
            _latest.Buttons.L2Digital = (mask & 0x0040) != 0 || _latest.RawL2 > 30;
            _latest.Buttons.R2Digital = (mask & 0x0080) != 0 || _latest.RawR2 > 30;
            _latest.Buttons.Share = (mask & 0x0100) != 0;
            _latest.Buttons.Options = (mask & 0x0200) != 0;
            _latest.Buttons.L3 = (mask & 0x0400) != 0;
            _latest.Buttons.R3 = (mask & 0x0800) != 0;
            _latest.Buttons.PS = (mask & 0x1000) != 0;
            _latest.Buttons.TouchpadClick = (mask & 0x2000) != 0;
        }

        internal static void MapHatStep(int step, int stepCount, ref ButtonStates btn)
        {
            if (step < 0) return;
            if (stepCount <= 4)
            {
                if (step > 3) return;
                step *= 2;
            }
            else if (step > 7)
            {
                return;
            }

            btn.DPadUp = (step == 0 || step == 1 || step == 7);
            btn.DPadRight = (step == 1 || step == 2 || step == 3);
            btn.DPadDown = (step == 3 || step == 4 || step == 5);
            btn.DPadLeft = (step == 5 || step == 6 || step == 7);
        }

        public ControllerSnapshot GetSnapshot()
        {
            return _triple.AcquireLatest();
        }

        public int DrainRecentIntervals(double[] dest)
        {
            return _hidIo.DrainRecentIntervals(dest);
        }

        public void ResetDiagnostics()
        {
            _hidIo.RequestDiagnosticReset();
        }

        public bool SendFeedback(byte l, byte r, byte rC, byte gC, byte bC, byte leds, AdaptiveTriggerMode lm, byte ls, AdaptiveTriggerMode rm, byte rs)
        {
            return false;
        }

        public bool SetControllerSpeakerMode(bool enableSpeaker, byte r, byte g, byte b, byte playerLedMask)
        {
            return false;
        }

        public void Dispose()
        {
            _running = false;
            if (_handle != null && !_handle.IsInvalid && !_handle.IsClosed)
            {
                try { NativeMethods.CancelIoEx(_handle, IntPtr.Zero); } catch { }
            }
            if (_readThread != null && _readThread.IsAlive)
            {
                try { _readThread.Join(300); } catch { }
            }
            try { _hidIo.Dispose(); } catch { }
            if (_preparsedData != IntPtr.Zero)
            {
                try { NativeMethods.HidD_FreePreparsedData(_preparsedData); } catch { }
                _preparsedData = IntPtr.Zero;
            }
            if (_handle != null && !_handle.IsInvalid)
            {
                _handle.Dispose();
                _handle = null;
            }
        }
    }
}

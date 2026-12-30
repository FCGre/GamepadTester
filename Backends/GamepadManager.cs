using System;
using System.Collections.Generic;
using System.Threading;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    public sealed class GamepadManager : IDisposable
    {
        private struct PendingFeedback
        {
            public bool Valid;
            public byte LeftRumble;
            public byte RightRumble;
            public byte LedR;
            public byte LedG;
            public byte LedB;
            public byte PlayerLedMask;
            public AdaptiveTriggerMode LeftTriggerMode;
            public byte LeftTriggerStrength;
            public AdaptiveTriggerMode RightTriggerMode;
            public byte RightTriggerStrength;
        }

        private static readonly ControllerSnapshot DisconnectedSnapshot = new ControllerSnapshot();

        private IGamepadBackend _active;
        private DetectedDeviceInfo _activeInfo;

        // Latest-wins coalescing async feedback worker prevents UI stalls on slow Bluetooth HID writes.
        private readonly object _fbLock = new object();
        private readonly AutoResetEvent _fbSignal = new AutoResetEvent(false);
        private PendingFeedback _pendingFb;
        private Thread _fbThread;
        private volatile bool _fbStop;

        public bool IsConnected { get { return _active != null; } }
        public DetectedDeviceInfo ActiveDevice { get { return _activeInfo; } }

        public static List<DetectedDeviceInfo> EnumerateDevices()
        {
            return HidDeviceEnumerator.EnumerateAllDevices();
        }

        private void EnsureFeedbackWorkerStarted()
        {
            if (_fbThread != null && _fbThread.IsAlive)
                return;
            _fbStop = false;
            _fbThread = new Thread(FeedbackWorkerLoop)
            {
                IsBackground = true,
                Name = "GamepadFeedbackWorker"
            };
            _fbThread.Start();
        }

        private void StopFeedbackWorker()
        {
            _fbStop = true;
            lock (_fbLock)
            {
                _pendingFb.Valid = false;
            }
            try { _fbSignal.Set(); } catch { }
            if (_fbThread != null && _fbThread.IsAlive)
            {
                try { _fbThread.Join(250); } catch { }
            }
            _fbThread = null;
        }

        private void FeedbackWorkerLoop()
        {
            while (!_fbStop)
            {
                _fbSignal.WaitOne(120);
                if (_fbStop) break;

                PendingFeedback item;
                lock (_fbLock)
                {
                    if (!_pendingFb.Valid)
                        continue;
                    item = _pendingFb;
                    _pendingFb.Valid = false;
                }

                IGamepadBackend backend = _active;
                if (backend != null && !_fbStop)
                {
                    try
                    {
                        backend.SendFeedback(
                            item.LeftRumble, item.RightRumble,
                            item.LedR, item.LedG, item.LedB,
                            item.PlayerLedMask,
                            item.LeftTriggerMode, item.LeftTriggerStrength,
                            item.RightTriggerMode, item.RightTriggerStrength);
                    }
                    catch { }
                }
            }
        }

        public bool Connect(DetectedDeviceInfo dev, byte r, byte g, byte b, byte playerLeds, out string errorMessage)
        {
            errorMessage = null;
            Disconnect(r, g, b, playerLeds);
            if (dev == null)
                return false;

            IGamepadBackend backend;
            if (dev.Kind == ControllerKind.DualShock4
                || dev.Kind == ControllerKind.DualSense
                || dev.Kind == ControllerKind.DualSenseEdge
                || dev.Kind == ControllerKind.SwitchPro)
            {
                backend = new SonyHidController(dev);
            }
            else if (dev.Kind == ControllerKind.GenericHid)
            {
                backend = new GenericHidController(dev);
            }
            else
            {
                backend = new FallbackGamepadPoller(dev);
            }

            if (!backend.Start())
            {
                errorMessage = backend.LastError ?? "Failed to start controller backend.";
                AppLogger.Warn("Backend start failed for " + dev.DisplayName + ": " + errorMessage);
                try { backend.Dispose(); } catch { }
                return false;
            }

            _active = backend;
            _activeInfo = dev;
            EnsureFeedbackWorkerStarted();
            AppLogger.Info("Connected controller: " + dev.DisplayName + " (" + dev.Kind + ", " + dev.Transport + ")");
            return true;
        }

        public void Disconnect(byte r, byte g, byte b, byte playerLeds)
        {
            StopFeedbackWorker();
            if (_active == null) return;
            try
            {
                _active.SendFeedback(0, 0, r, g, b, playerLeds, AdaptiveTriggerMode.Off, 1, AdaptiveTriggerMode.Off, 1);
            }
            catch { }

            try
            {
                _active.Dispose();
            }
            catch (Exception ex)
            {
                AppLogger.Error("GamepadManager.Disconnect", ex);
            }

            _active = null;
            _activeInfo = null;
        }

        public ControllerSnapshot Poll()
        {
            if (_active == null)
                return DisconnectedSnapshot;
            return _active.GetSnapshot();
        }

        public int DrainRecentIntervals(double[] dest)
        {
            if (_active == null || dest == null || dest.Length == 0)
                return 0;
            return _active.DrainRecentIntervals(dest);
        }

        public void ResetDiagnostics()
        {
            if (_active != null)
                _active.ResetDiagnostics();
        }

        public void RecenterSticks()
        {
            var sony = _active as SonyHidController;
            if (sony != null)
                sony.RecenterSwitchProSticks();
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
            if (_active == null) return false;
            EnsureFeedbackWorkerStarted();
            lock (_fbLock)
            {
                _pendingFb = new PendingFeedback
                {
                    Valid = true,
                    LeftRumble = leftRumble,
                    RightRumble = rightRumble,
                    LedR = ledR,
                    LedG = ledG,
                    LedB = ledB,
                    PlayerLedMask = playerLedMask,
                    LeftTriggerMode = leftTriggerMode,
                    LeftTriggerStrength = leftTriggerStrength,
                    RightTriggerMode = rightTriggerMode,
                    RightTriggerStrength = rightTriggerStrength
                };
            }
            _fbSignal.Set();
            return true;
        }

        public bool SetControllerSpeakerMode(bool enableSpeaker, byte r, byte g, byte b, byte playerLedMask)
        {
            if (_active == null) return false;
            return _active.SetControllerSpeakerMode(enableSpeaker, r, g, b, playerLedMask);
        }

        public void Dispose()
        {
            Disconnect(0, 0, 0, 0);
            try { _fbSignal.Close(); } catch { }
        }
    }
}

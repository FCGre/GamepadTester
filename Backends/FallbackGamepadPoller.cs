using System;
using System.Diagnostics;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Facade delegating non-Sony polling either to native XInput (XInputPoller)
    /// or legacy DirectInput/WinMM (WinMmPoller).
    /// </summary>
    public sealed class FallbackGamepadPoller : IGamepadBackend
    {
        private readonly DetectedDeviceInfo _info;
        private readonly XInputPoller _xinput;
        private readonly WinMmPoller _winMm;
        private readonly Stopwatch _sw = Stopwatch.StartNew();
        private long _lastTicks;
        private double _avgMs = 16.0;
        private double _lastIntervalSampleMs;
        private bool _hasNewInterval;

        public ControllerKind Kind { get { return _info.Kind; } }
        public string LastError { get { return null; } }

        public FallbackGamepadPoller(DetectedDeviceInfo info)
        {
            _info = info;
            _lastTicks = _sw.ElapsedTicks;
            if (info.Kind == ControllerKind.XInput)
                _xinput = new XInputPoller(info);
            else
                _winMm = new WinMmPoller(info);
        }

        public bool Start()
        {
            return true;
        }

        public ControllerSnapshot GetSnapshot()
        {
            return Poll();
        }

        public int DrainRecentIntervals(double[] dest)
        {
            if (!_hasNewInterval || dest == null || dest.Length == 0) return 0;
            _hasNewInterval = false;
            dest[0] = _lastIntervalSampleMs;
            return 1;
        }

        public void ResetDiagnostics()
        {
            _hasNewInterval = false;
        }

        internal static bool TryXInputGetState(uint userIndex, out NativeMethods.XINPUT_STATE state)
        {
            return XInputPoller.TryGetState(userIndex, out state);
        }

        public static bool TryXInputSetState(uint userIndex, byte leftMotor, byte rightMotor)
        {
            return XInputPoller.TrySetState(userIndex, leftMotor, rightMotor);
        }

        public ControllerSnapshot Poll()
        {
            var s = new ControllerSnapshot
            {
                Kind = _info.Kind,
                Transport = _info.Transport,
                DeviceName = _info.DisplayName,
                DeviceId = _info.Id,
                VendorId = _info.VendorId,
                ProductId = _info.ProductId,
                IsThirdParty = _info.IsThirdParty,
                SupportsRumble = (_info.Kind == ControllerKind.XInput)
            };

            long now = _sw.ElapsedTicks;
            double dtMs = (now - _lastTicks) * 1000.0 / Stopwatch.Frequency;
            _lastTicks = now;
            if (dtMs > 0.1 && dtMs < 500.0)
            {
                _avgMs = _avgMs * 0.85 + dtMs * 0.15;
                _lastIntervalSampleMs = dtMs;
                _hasNewInterval = true;
            }

            s.IntervalMs = _avgMs;
            s.PollingRateHz = _avgMs > 0.01 ? 1000.0 / _avgMs : 0.0;

            if (_xinput != null)
                _xinput.PollInto(s);
            else if (_winMm != null)
                _winMm.PollInto(s);

            return s;
        }

        public void SetRumble(byte left, byte right)
        {
            if (_xinput != null)
                XInputPoller.TrySetState((uint)_info.SlotIndex, left, right);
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
            if (_xinput != null)
                return _xinput.SendFeedback(leftRumble, rightRumble);
            return false;
        }

        public bool SetControllerSpeakerMode(bool enableSpeaker, byte r, byte g, byte b, byte playerLedMask)
        {
            return false;
        }

        public void Dispose()
        {
            try { SetRumble(0, 0); } catch { }
        }
    }
}

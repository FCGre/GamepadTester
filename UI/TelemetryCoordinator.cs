using System;
using System.Drawing;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.UI
{
    /// <summary>
    /// Coordinates per-frame UI telemetry distribution across active controls
    /// while gating expensive health/warning work on inactive tabs.
    /// </summary>
    public sealed class TelemetryCoordinator
    {
        private readonly ControllerCanvas _controllerCanvas;
        private readonly StickLabControl _stickLab;
        private readonly StickRadarControl _leftStickRadar;
        private readonly StickRadarControl _rightStickRadar;
        private readonly TouchAndImuControl _touchImuControl;
        private readonly ButtonChecklistControl _checklistControl;
        private readonly DeviceInfoControl _deviceInfoControl;
        private readonly ProLabControl _proLabControl;
        private readonly HeaderBarControl _headerBar;
        private readonly DiagnosticsTabHost _tabHost;
        private readonly HardwareLabControl _hardwareLab;
        private readonly Func<int> _computeHealthScore;

        private int _tickCount;
        private string _lastWarnedSignature = "";

        public event Action<string, bool, int> AlertRequested;

        public TelemetryCoordinator(
            ControllerCanvas controllerCanvas,
            StickLabControl stickLab,
            StickRadarControl leftStickRadar,
            StickRadarControl rightStickRadar,
            TouchAndImuControl touchImuControl,
            ButtonChecklistControl checklistControl,
            DeviceInfoControl deviceInfoControl,
            ProLabControl proLabControl,
            HeaderBarControl headerBar,
            DiagnosticsTabHost tabHost,
            HardwareLabControl hardwareLab,
            Func<int> computeHealthScore)
        {
            _controllerCanvas = controllerCanvas;
            _stickLab = stickLab;
            _leftStickRadar = leftStickRadar;
            _rightStickRadar = rightStickRadar;
            _touchImuControl = touchImuControl;
            _checklistControl = checklistControl;
            _deviceInfoControl = deviceInfoControl;
            _proLabControl = proLabControl;
            _headerBar = headerBar;
            _tabHost = tabHost;
            _hardwareLab = hardwareLab;
            _computeHealthScore = computeHealthScore;
        }

        public void ResetWarningMemory()
        {
            _lastWarnedSignature = "";
        }

        public void ProcessFrame(
            ControllerSnapshot snap,
            double[] intervals,
            int intervalCount,
            int activeTab,
            Color lightbarColor,
            byte leftRumble,
            byte rightRumble)
        {
            AdaptiveTriggerMode lMode = AdaptiveTriggerMode.Off;
            AdaptiveTriggerMode rMode = AdaptiveTriggerMode.Off;
            byte trigStr;
            if (_hardwareLab != null && snap.SupportsAdaptiveTriggers)
                _hardwareLab.GetTriggerSettings(out lMode, out rMode, out trigStr);

            if (_controllerCanvas != null)
                _controllerCanvas.UpdateState(snap, lightbarColor, leftRumble, rightRumble, lMode, rMode);
            if (_stickLab != null)
                _stickLab.UpdateSticks(snap);
            if (_touchImuControl != null)
                _touchImuControl.UpdateState(snap);

            // Background data tracking always runs, while Visible checks inside controls avoid repainting hidden tabs.
            if (_checklistControl != null)
                _checklistControl.UpdateState(snap);
            if (_deviceInfoControl != null && (activeTab == 2 || snap.PacketCount <= 5 || !snap.Connected))
                _deviceInfoControl.UpdateState(snap);

            if (_proLabControl != null)
            {
                if ((activeTab == 3 || (_tickCount++ % 8) == 0) && _computeHealthScore != null)
                    _proLabControl.SetHealthScore(_computeHealthScore());
                _proLabControl.UpdateTelemetry(
                    snap,
                    intervals,
                    intervalCount,
                    _leftStickRadar != null ? _leftStickRadar.UniqueSteps : 0,
                    _leftStickRadar != null ? _leftStickRadar.AxialSnapPercent : 0.0,
                    _rightStickRadar != null ? _rightStickRadar.UniqueSteps : 0,
                    _rightStickRadar != null ? _rightStickRadar.AxialSnapPercent : 0.0);
            }

            if (_headerBar != null)
                _headerBar.UpdateTelemetry(snap);

            if (_hardwareLab != null)
                _hardwareLab.SetCapabilities(snap.Connected && snap.SupportsRumble, snap.Connected && snap.SupportsLightbar, snap.Connected && snap.SupportsAdaptiveTriggers);

            if (_tabHost != null)
                _tabHost.UpdateRawTelemetry(snap);

            EvaluateExclusiveLockAlert(snap);
        }

        private void EvaluateExclusiveLockAlert(ControllerSnapshot snap)
        {
            if (snap == null || !snap.Connected)
                return;

            if (snap.IsReadOnlyMode && snap.PacketCount >= 3)
            {
                string lockApp = !string.IsNullOrEmpty(snap.InterferenceWarning) ? snap.InterferenceWarning : "OS/App";
                string sig = snap.DeviceId + "|" + lockApp;
                if (!string.Equals(sig, _lastWarnedSignature, StringComparison.Ordinal))
                {
                    _lastWarnedSignature = sig;
                    string msg = !string.IsNullOrEmpty(snap.InterferenceWarning)
                        ? string.Format(LocalizationStrings.Get("err.hid_locked_fmt"), snap.InterferenceWarning)
                        : LocalizationStrings.Get("err.hid_locked_generic");
                    if (AlertRequested != null)
                        AlertRequested(msg, false, 9000);
                }
            }
        }
    }
}

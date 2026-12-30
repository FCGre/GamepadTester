using System;
using System.Collections.Generic;
using GamepadTesterOffline.Backends;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Core
{
    /// <summary>
    /// Pure non-UI controller session orchestrator handling device enumeration,
    /// connection lifecycle, MAC-keyed calibration profile sync, and report building.
    /// </summary>
    public sealed class DiagnosticsSession : IDisposable
    {
        private readonly GamepadManager _gamepad = new GamepadManager();
        private readonly AppSettings _settings;
        private string _lastAppliedProfileMac = "";
        private readonly double[] _intervalScratch = new double[128];

        public AppSettings Settings { get { return _settings; } }
        public GamepadManager Gamepad { get { return _gamepad; } }
        public bool IsConnected { get { return _gamepad.IsConnected; } }
        public DetectedDeviceInfo ActiveDevice { get { return _gamepad.ActiveDevice; } }

        public DiagnosticsSession(AppSettings settings)
        {
            _settings = settings ?? new AppSettings();
        }

        public static List<DetectedDeviceInfo> EnumerateDevices()
        {
            return GamepadManager.EnumerateDevices();
        }

        public static string BuildDeviceSignature(List<DetectedDeviceInfo> list)
        {
            if (list == null || list.Count == 0) return "";
            var arr = new string[list.Count];
            for (int i = 0; i < list.Count; i++)
                arr[i] = list[i].Id ?? list[i].DisplayName ?? "";
            return string.Join("|", arr);
        }

        public bool Connect(DetectedDeviceInfo dev, byte r, byte g, byte b, byte ledMask, out string error)
        {
            _lastAppliedProfileMac = "";
            return _gamepad.Connect(dev, r, g, b, ledMask, out error);
        }

        public void Disconnect(byte r, byte g, byte b, byte ledMask)
        {
            _lastAppliedProfileMac = "";
            _gamepad.Disconnect(r, g, b, ledMask);
        }

        public ControllerSnapshot Poll(out double[] intervals, out int intervalCount)
        {
            ControllerSnapshot snap = _gamepad.Poll();
            intervalCount = _gamepad.DrainRecentIntervals(_intervalScratch);
            intervals = _intervalScratch;
            return snap;
        }

        public bool TryResolveNewMacDeadzone(ControllerSnapshot snap, out int savedDeadzone)
        {
            savedDeadzone = _settings.DeadzonePercent;
            if (snap == null || !snap.Connected || snap.HardwareInfo == null)
                return false;

            string hwMac = snap.HardwareInfo.MacAddress;
            if (string.IsNullOrEmpty(hwMac) || string.Equals(hwMac, _lastAppliedProfileMac, StringComparison.OrdinalIgnoreCase))
                return false;

            _lastAppliedProfileMac = hwMac;
            return _settings.GetDeadzoneForMac(hwMac, out savedDeadzone);
        }

        public void UpdateDeadzoneMemory(ControllerSnapshot snap, int deadzonePercent)
        {
            int clamped = Math.Max(0, Math.Min(25, deadzonePercent));
            _settings.DeadzonePercent = clamped;
            if (snap != null && snap.Connected && snap.HardwareInfo != null)
                _settings.SetDeadzoneForMac(snap.HardwareInfo.MacAddress, clamped);
        }

        public void SaveDeadzone(ControllerSnapshot snap, int deadzonePercent)
        {
            UpdateDeadzoneMemory(snap, deadzonePercent);
            _settings.Save();
        }

        public void ResetDiagnostics()
        {
            _gamepad.ResetDiagnostics();
        }

        public void RecenterSticks()
        {
            _gamepad.RecenterSticks();
        }

        public bool SendFeedback(
            byte lRumble, byte rRumble,
            byte r, byte g, byte b, byte leds,
            AdaptiveTriggerMode lMode, byte lStrength,
            AdaptiveTriggerMode rMode, byte rStrength)
        {
            return _gamepad.SendFeedback(lRumble, rRumble, r, g, b, leds, lMode, lStrength, rMode, rStrength);
        }

        public bool SetControllerSpeakerMode(bool enableSpeaker, byte r, byte g, byte b, byte leds)
        {
            return _gamepad.SetControllerSpeakerMode(enableSpeaker, r, g, b, leds);
        }

        public static ReportExportData BuildReportData(
            ControllerSnapshot snap,
            string authenticityVerdict,
            string chatterSummary,
            double leftErr, int leftCov, float leftDrift, float leftJitter, float[] leftSectors,
            double rightErr, int rightCov, float rightDrift, float rightJitter, float[] rightSectors,
            byte maxL2, byte maxR2,
            int buttonsTested, int buttonsTotal,
            int chatterCount,
            int pollingDrops)
        {
            int healthScore = ControllerHealthScorer.ComputeHealthScore(
                leftErr, leftCov, rightErr, rightCov, leftDrift, rightDrift,
                chatterCount, pollingDrops);

            return new ReportExportData
            {
                Snapshot = snap ?? new ControllerSnapshot(),
                AuthenticityVerdict = authenticityVerdict,
                ChatterSummary = chatterSummary,
                LeftCircularityErr = leftErr,
                LeftCoveragePct = leftCov,
                LeftRestDrift = leftDrift,
                LeftRestJitter = leftJitter,
                RightCircularityErr = rightErr,
                RightCoveragePct = rightCov,
                RightRestDrift = rightDrift,
                RightRestJitter = rightJitter,
                MaxL2 = maxL2,
                MaxR2 = maxR2,
                ButtonsTested = buttonsTested,
                ButtonsTotal = buttonsTotal,
                HealthScore = healthScore,
                LeftStickSectors = leftSectors,
                RightStickSectors = rightSectors
            };
        }

        public void Dispose()
        {
            _gamepad.Dispose();
        }
    }
}

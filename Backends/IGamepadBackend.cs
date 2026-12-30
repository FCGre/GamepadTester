using System;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    public interface IGamepadBackend : IDisposable
    {
        ControllerKind Kind { get; }
        string LastError { get; }
        bool Start();
        ControllerSnapshot GetSnapshot();
        int DrainRecentIntervals(double[] dest);
        void ResetDiagnostics();
        bool SendFeedback(
            byte leftRumble,
            byte rightRumble,
            byte ledR,
            byte ledG,
            byte ledB,
            byte playerLedMask,
            AdaptiveTriggerMode leftTriggerMode,
            byte leftTriggerStrength,
            AdaptiveTriggerMode rightTriggerMode,
            byte rightTriggerStrength);
        bool SetControllerSpeakerMode(bool enableSpeaker, byte r, byte g, byte b, byte playerLedMask);
    }
}

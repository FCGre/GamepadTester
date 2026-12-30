using System;
using System.Reflection;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Late-bound WinRT Windows.Gaming.Input bridge for Xbox One / Series Impulse Trigger rumble on Windows 10/11.
    /// Safely no-ops on Windows 7 / 8 / 8.1 without any compile-time WinMD dependencies.
    /// </summary>
    public static class XboxTriggerRumble
    {
        private static readonly object _initLock = new object();
        private static volatile int _initState = 0; // 0=untested, 1=ready, -1=unavailable
        private static PropertyInfo _propGamepads;
        private static PropertyInfo _propCount;
        private static PropertyInfo _propItem;
        private static PropertyInfo _propVibration;
        private static Type _vibType;
        private static FieldInfo _fLeftMotor;
        private static FieldInfo _fRightMotor;
        private static FieldInfo _fLeftTrigger;
        private static FieldInfo _fRightTrigger;

        public static bool IsSupportedOnCurrentOs
        {
            get
            {
                EnsureInitialized();
                return _initState == 1;
            }
        }

        private static void EnsureInitialized()
        {
            if (_initState != 0) return;
            lock (_initLock)
            {
                if (_initState != 0) return;
                Core.SystemCaps.Initialize();
                if (!Core.SystemCaps.IsWindows10OrNewer)
                {
                    _initState = -1;
                    return;
                }
                try
                {
                    Type padType = Type.GetType("Windows.Gaming.Input.Gamepad, Windows, ContentType=WindowsRuntime", false);
                    Type vibType = Type.GetType("Windows.Gaming.Input.GamepadVibration, Windows, ContentType=WindowsRuntime", false);
                    if (padType == null || vibType == null)
                    {
                        _initState = -1;
                        return;
                    }

                    _propGamepads = padType.GetProperty("Gamepads", BindingFlags.Public | BindingFlags.Static);
                    _propVibration = padType.GetProperty("Vibration", BindingFlags.Public | BindingFlags.Instance);
                    _vibType = vibType;
                    _fLeftMotor = vibType.GetField("LeftMotor");
                    _fRightMotor = vibType.GetField("RightMotor");
                    _fLeftTrigger = vibType.GetField("LeftTrigger");
                    _fRightTrigger = vibType.GetField("RightTrigger");

                    if (_propGamepads == null || _propVibration == null || _fLeftTrigger == null || _fRightTrigger == null)
                    {
                        _initState = -1;
                        return;
                    }

                    object pads = _propGamepads.GetValue(null, null);
                    if (pads != null)
                    {
                        Type listType = pads.GetType();
                        _propCount = listType.GetProperty("Count");
                        _propItem = listType.GetProperty("Item");
                    }

                    _initState = (_propCount != null && _propItem != null) ? 1 : -1;
                }
                catch
                {
                    _initState = -1;
                }
            }
        }

        public static bool TrySetImpulseTriggers(int slotIndex, double leftMotor, double rightMotor, double leftTrigger, double rightTrigger)
        {
            EnsureInitialized();
            if (_initState != 1 || slotIndex < 0) return false;

            try
            {
                object pads = _propGamepads.GetValue(null, null);
                if (pads == null) return false;
                int count = Convert.ToInt32(_propCount.GetValue(pads, null));
                if (slotIndex >= count) return false;

                object pad = _propItem.GetValue(pads, new object[] { slotIndex });
                if (pad == null) return false;

                object vib = Activator.CreateInstance(_vibType);
                if (_fLeftMotor != null) _fLeftMotor.SetValue(vib, Clamp01(leftMotor));
                if (_fRightMotor != null) _fRightMotor.SetValue(vib, Clamp01(rightMotor));
                _fLeftTrigger.SetValue(vib, Clamp01(leftTrigger));
                _fRightTrigger.SetValue(vib, Clamp01(rightTrigger));

                _propVibration.SetValue(pad, vib, null);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static double Clamp01(double v)
        {
            if (v < 0.0) return 0.0;
            if (v > 1.0) return 1.0;
            return v;
        }
    }
}

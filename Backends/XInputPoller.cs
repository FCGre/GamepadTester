using System;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Native XInput poller supporting xinput1_4 (Win8+), xinput1_3, and xinput9_1_0 (Win7),
    /// with wireless battery reporting and late-bound Windows 10/11 Xbox Impulse Triggers.
    /// </summary>
    internal sealed class XInputPoller
    {
        // 0=untested, 1=xinput1_4+Ex, 2=xinput1_4, 4=xinput1_3+Ex, 5=xinput1_3, 3=xinput9_1_0, -1=unavailable
        private static int _xinputMode = 0;

        private readonly DetectedDeviceInfo _info;
        private uint _lastXInputPacket;
        private long _packetCount;
        private int _batTickCounter;
        private bool _cachedHasBat;
        private int _cachedBatPct;
        private bool _cachedWired;

        public XInputPoller(DetectedDeviceInfo info)
        {
            _info = info;
            RefreshBattery();
        }

        public static bool TryGetState(uint userIndex, out NativeMethods.XINPUT_STATE state)
        {
            state = new NativeMethods.XINPUT_STATE();
            if (_xinputMode == -1) return false;

            if (_xinputMode == 0 || _xinputMode == 1)
            {
                try
                {
                    uint res = NativeMethods.XInputGetStateEx_14(userIndex, out state);
                    _xinputMode = 1;
                    return res == 0;
                }
                catch (DllNotFoundException) { _xinputMode = 4; }
                catch (EntryPointNotFoundException) { _xinputMode = 2; }
            }

            if (_xinputMode == 2)
            {
                try
                {
                    uint res = NativeMethods.XInputGetState_14(userIndex, out state);
                    return res == 0;
                }
                catch (DllNotFoundException) { _xinputMode = 4; }
                catch (EntryPointNotFoundException) { _xinputMode = 4; }
            }

            if (_xinputMode == 4)
            {
                try
                {
                    uint res = NativeMethods.XInputGetStateEx_13(userIndex, out state);
                    return res == 0;
                }
                catch (DllNotFoundException) { _xinputMode = 3; }
                catch (EntryPointNotFoundException) { _xinputMode = 5; }
            }

            if (_xinputMode == 5)
            {
                try
                {
                    uint res = NativeMethods.XInputGetState_13(userIndex, out state);
                    return res == 0;
                }
                catch (DllNotFoundException) { _xinputMode = 3; }
                catch (EntryPointNotFoundException) { _xinputMode = 3; }
            }

            if (_xinputMode == 3)
            {
                try
                {
                    uint res = NativeMethods.XInputGetState_910(userIndex, out state);
                    return res == 0;
                }
                catch
                {
                    _xinputMode = -1;
                }
            }

            return false;
        }

        public static bool TrySetState(uint userIndex, byte leftMotor, byte rightMotor)
        {
            var vib = new NativeMethods.XINPUT_VIBRATION
            {
                wLeftMotorSpeed = (ushort)(leftMotor * 257),
                wRightMotorSpeed = (ushort)(rightMotor * 257)
            };

            try
            {
                if (_xinputMode == 1 || _xinputMode == 2)
                    return NativeMethods.XInputSetState_14(userIndex, ref vib) == 0;
                if (_xinputMode == 4 || _xinputMode == 5)
                    return NativeMethods.XInputSetState_13(userIndex, ref vib) == 0;
                if (_xinputMode == 3)
                    return NativeMethods.XInputSetState_910(userIndex, ref vib) == 0;
            }
            catch { }
            return false;
        }

        private void RefreshBattery()
        {
            if (_xinputMode != 1 && _xinputMode != 2 && _xinputMode != 4 && _xinputMode != 5) return;
            try
            {
                NativeMethods.XINPUT_BATTERY_INFORMATION bat;
                uint rc = (_xinputMode == 4 || _xinputMode == 5)
                    ? NativeMethods.XInputGetBatteryInformation_13((uint)_info.SlotIndex, NativeMethods.BATTERY_DEVTYPE_GAMEPAD, out bat)
                    : NativeMethods.XInputGetBatteryInformation_14((uint)_info.SlotIndex, NativeMethods.BATTERY_DEVTYPE_GAMEPAD, out bat);
                if (rc == 0)
                {
                    _cachedWired = (bat.BatteryType == NativeMethods.BATTERY_TYPE_WIRED);
                    if (bat.BatteryType == NativeMethods.BATTERY_TYPE_ALKALINE || bat.BatteryType == NativeMethods.BATTERY_TYPE_NIMH)
                    {
                        _cachedHasBat = true;
                        switch (bat.BatteryLevel)
                        {
                            case NativeMethods.BATTERY_LEVEL_EMPTY: _cachedBatPct = 10; break;
                            case NativeMethods.BATTERY_LEVEL_LOW: _cachedBatPct = 35; break;
                            case NativeMethods.BATTERY_LEVEL_MEDIUM: _cachedBatPct = 70; break;
                            case NativeMethods.BATTERY_LEVEL_FULL: _cachedBatPct = 100; break;
                            default: _cachedBatPct = 50; break;
                        }
                    }
                    else if (_cachedWired)
                    {
                        _cachedHasBat = true;
                        _cachedBatPct = 100;
                    }
                    else
                    {
                        _cachedHasBat = false;
                    }
                }
            }
            catch { }
        }

        public bool PollInto(ControllerSnapshot s)
        {
            NativeMethods.XINPUT_STATE xst;
            if (!TryGetState((uint)_info.SlotIndex, out xst))
            {
                s.Connected = false;
                s.ConnectionLost = (_packetCount > 0);
                return false;
            }

            s.Connected = true;
            if ((_batTickCounter++ % 120) == 0)
                RefreshBattery();
            s.HasBattery = _cachedHasBat;
            s.BatteryPercent = _cachedBatPct;
            s.IsCharging = _cachedWired;
            s.Transport = _cachedWired ? ConnectionTransport.USB : ConnectionTransport.XInput;

            if (xst.dwPacketNumber != _lastXInputPacket)
            {
                _lastXInputPacket = xst.dwPacketNumber;
                _packetCount++;
            }
            s.PacketCount = _packetCount;

            var g = xst.Gamepad;
            s.LeftStickX = NormShort(g.sThumbLX);
            s.LeftStickY = -NormShort(g.sThumbLY);
            s.RightStickX = NormShort(g.sThumbRX);
            s.RightStickY = -NormShort(g.sThumbRY);

            s.RawLX = (byte)((s.LeftStickX + 1f) * 127.5f);
            s.RawLY = (byte)((s.LeftStickY + 1f) * 127.5f);
            s.RawRX = (byte)((s.RightStickX + 1f) * 127.5f);
            s.RawRY = (byte)((s.RightStickY + 1f) * 127.5f);

            s.RawL2 = g.bLeftTrigger;
            s.RawR2 = g.bRightTrigger;
            s.L2 = g.bLeftTrigger / 255.0f;
            s.R2 = g.bRightTrigger / 255.0f;

            ushort w = g.wButtons;
            s.Buttons.DPadUp = (w & 0x0001) != 0;
            s.Buttons.DPadDown = (w & 0x0002) != 0;
            s.Buttons.DPadLeft = (w & 0x0004) != 0;
            s.Buttons.DPadRight = (w & 0x0008) != 0;
            s.Buttons.Options = (w & 0x0010) != 0;
            s.Buttons.Share = (w & 0x0020) != 0;
            s.Buttons.L3 = (w & 0x0040) != 0;
            s.Buttons.R3 = (w & 0x0080) != 0;
            s.Buttons.L1 = (w & 0x0100) != 0;
            s.Buttons.R1 = (w & 0x0200) != 0;
            s.Buttons.PS = (w & 0x0400) != 0;
            s.Buttons.Cross = (w & 0x1000) != 0;
            s.Buttons.Circle = (w & 0x2000) != 0;
            s.Buttons.Square = (w & 0x4000) != 0;
            s.Buttons.Triangle = (w & 0x8000) != 0;
            s.Buttons.L2Digital = s.RawL2 > 30;
            s.Buttons.R2Digital = s.RawR2 > 30;
            s.RawButtonMask = w;
            s.RawButtonCount = 16;
            return true;
        }

        public bool SendFeedback(byte leftRumble, byte rightRumble)
        {
            bool ok = TrySetState((uint)_info.SlotIndex, leftRumble, rightRumble);
            double lM = leftRumble / 255.0;
            double rM = rightRumble / 255.0;
            XboxTriggerRumble.TrySetImpulseTriggers(_info.SlotIndex, lM, rM, lM * 0.65, rM * 0.65);
            return ok;
        }

        private static float NormShort(short v)
        {
            return v < 0 ? v / 32768.0f : v / 32767.0f;
        }
    }
}

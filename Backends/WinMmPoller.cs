using System;
using System.Runtime.InteropServices;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Legacy DirectInput / Multimedia joystick poller via WinMM joyGetPosEx,
    /// providing universal fallback for third-party USB and gameport controllers on Windows 7..11.
    /// </summary>
    internal sealed class WinMmPoller
    {
        private const uint JOYCAPS_HASZ = 0x0001;
        private const uint JOYCAPS_HASR = 0x0002;
        private const uint JOYCAPS_HASU = 0x0004;
        private const uint JOYCAPS_HASV = 0x0008;

        private readonly DetectedDeviceInfo _info;
        private long _packetCount;

        private uint _xMin = 0, _xMax = 65535;
        private uint _yMin = 0, _yMax = 65535;
        private uint _zMin = 0, _zMax = 65535;
        private uint _rMin = 0, _rMax = 65535;
        private uint _uMin = 0, _uMax = 65535;
        private uint _vMin = 0, _vMax = 65535;
        private bool _hasZ = true;
        private bool _hasR = true;
        private bool _hasU = true;
        private bool _hasV = true;

        public WinMmPoller(DetectedDeviceInfo info)
        {
            _info = info;
            LoadDeviceCaps((uint)info.SlotIndex);
        }

        private void LoadDeviceCaps(uint slot)
        {
            try
            {
                var caps = new NativeMethods.JOYCAPS();
                if (NativeMethods.joyGetDevCaps(slot, ref caps, (uint)Marshal.SizeOf(typeof(NativeMethods.JOYCAPS))) != 0)
                    return;

                if (caps.wXmax > caps.wXmin) { _xMin = caps.wXmin; _xMax = caps.wXmax; }
                if (caps.wYmax > caps.wYmin) { _yMin = caps.wYmin; _yMax = caps.wYmax; }
                if (caps.wZmax > caps.wZmin) { _zMin = caps.wZmin; _zMax = caps.wZmax; }
                if (caps.wRmax > caps.wRmin) { _rMin = caps.wRmin; _rMax = caps.wRmax; }
                if (caps.wUmax > caps.wUmin) { _uMin = caps.wUmin; _uMax = caps.wUmax; }
                if (caps.wVmax > caps.wVmin) { _vMin = caps.wVmin; _vMax = caps.wVmax; }

                if (caps.wCaps != 0 || caps.wNumAxes > 0)
                {
                    _hasZ = (caps.wCaps & JOYCAPS_HASZ) != 0 || caps.wNumAxes >= 3;
                    _hasR = (caps.wCaps & JOYCAPS_HASR) != 0 || caps.wNumAxes >= 4;
                    _hasU = (caps.wCaps & JOYCAPS_HASU) != 0 || caps.wNumAxes >= 5;
                    _hasV = (caps.wCaps & JOYCAPS_HASV) != 0 || caps.wNumAxes >= 6;
                }
            }
            catch { }
        }

        public bool PollInto(ControllerSnapshot s)
        {
            var info = new NativeMethods.JOYINFOEX();
            info.dwSize = Marshal.SizeOf(info);
            info.dwFlags = NativeMethods.JOY_RETURNALL;
            if (NativeMethods.joyGetPosEx((uint)_info.SlotIndex, ref info) != 0)
            {
                s.Connected = false;
                s.ConnectionLost = (_packetCount > 0);
                return false;
            }

            s.Connected = true;
            _packetCount++;
            s.PacketCount = _packetCount;

            // Auto-expand observed axis bounds when uncalibrated third-party pads exceed reported JOYCAPS range
            if (info.dwXpos < _xMin) _xMin = info.dwXpos; else if (info.dwXpos > _xMax) _xMax = info.dwXpos;
            if (info.dwYpos < _yMin) _yMin = info.dwYpos; else if (info.dwYpos > _yMax) _yMax = info.dwYpos;
            if (_hasZ) { if (info.dwZpos < _zMin) _zMin = info.dwZpos; else if (info.dwZpos > _zMax) _zMax = info.dwZpos; }
            if (_hasR) { if (info.dwRpos < _rMin) _rMin = info.dwRpos; else if (info.dwRpos > _rMax) _rMax = info.dwRpos; }
            if (_hasU) { if (info.dwUpos < _uMin) _uMin = info.dwUpos; else if (info.dwUpos > _uMax) _uMax = info.dwUpos; }
            if (_hasV) { if (info.dwVpos < _vMin) _vMin = info.dwVpos; else if (info.dwVpos > _vMax) _vMax = info.dwVpos; }

            s.LeftStickX = NormalizeRange(info.dwXpos, _xMin, _xMax);
            s.LeftStickY = NormalizeRange(info.dwYpos, _yMin, _yMax);
            s.RightStickX = _hasZ ? NormalizeRange(info.dwZpos, _zMin, _zMax) : 0f;
            s.RightStickY = _hasR ? NormalizeRange(info.dwRpos, _rMin, _rMax) : 0f;

            s.RawLX = (byte)Math.Round((s.LeftStickX + 1f) * 127.5f);
            s.RawLY = (byte)Math.Round((s.LeftStickY + 1f) * 127.5f);
            s.RawRX = (byte)Math.Round((s.RightStickX + 1f) * 127.5f);
            s.RawRY = (byte)Math.Round((s.RightStickY + 1f) * 127.5f);

            uint btn = info.dwButtons;
            s.RawButtonMask = btn;
            s.RawButtonCount = 16;

            s.Buttons.Square = (btn & 0x0001) != 0;
            s.Buttons.Cross = (btn & 0x0002) != 0;
            s.Buttons.Circle = (btn & 0x0004) != 0;
            s.Buttons.Triangle = (btn & 0x0008) != 0;
            s.Buttons.L1 = (btn & 0x0010) != 0;
            s.Buttons.R1 = (btn & 0x0020) != 0;
            s.Buttons.L2Digital = (btn & 0x0040) != 0;
            s.Buttons.R2Digital = (btn & 0x0080) != 0;
            s.Buttons.Share = (btn & 0x0100) != 0;
            s.Buttons.Options = (btn & 0x0200) != 0;
            s.Buttons.L3 = (btn & 0x0400) != 0;
            s.Buttons.R3 = (btn & 0x0800) != 0;
            s.Buttons.PS = (btn & 0x1000) != 0;
            s.Buttons.TouchpadClick = (btn & 0x2000) != 0;

            s.L2 = _hasU ? NormalizeUnit(info.dwUpos, _uMin, _uMax) : (s.Buttons.L2Digital ? 1f : 0f);
            s.R2 = _hasV ? NormalizeUnit(info.dwVpos, _vMin, _vMax) : (s.Buttons.R2Digital ? 1f : 0f);
            s.RawL2 = (byte)Math.Round(s.L2 * 255f);
            s.RawR2 = (byte)Math.Round(s.R2 * 255f);

            if (info.dwPOV != 0xFFFF && info.dwPOV < 36000)
            {
                uint deg = info.dwPOV / 100;
                s.Buttons.DPadUp = (deg <= 45 || deg >= 315);
                s.Buttons.DPadRight = (deg >= 45 && deg <= 135);
                s.Buttons.DPadDown = (deg >= 135 && deg <= 225);
                s.Buttons.DPadLeft = (deg >= 225 && deg <= 315);
            }

            return true;
        }

        internal static float NormalizeRange(uint raw, uint minVal, uint maxVal)
        {
            if (maxVal <= minVal) return 0f;
            float unit = (float)(raw - minVal) / (float)(maxVal - minVal);
            float f = unit * 2.0f - 1.0f;
            if (f < -1f) return -1f;
            if (f > 1f) return 1f;
            return f;
        }

        internal static float NormalizeUnit(uint raw, uint minVal, uint maxVal)
        {
            if (maxVal <= minVal) return 0f;
            float unit = (float)(raw - minVal) / (float)(maxVal - minVal);
            if (unit < 0f) return 0f;
            if (unit > 1f) return 1f;
            return unit;
        }
    }
}

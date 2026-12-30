using System;
using System.Runtime.InteropServices;

namespace GamepadTesterOffline.Backends
{
    internal static partial class NativeMethods
    {
        // ==========================================
        // XInput (Windows 8 has xinput1_4.dll; fallback xinput1_3.dll / xinput9_1_0.dll)
        // ==========================================
        [StructLayout(LayoutKind.Sequential)]
        internal struct XINPUT_GAMEPAD
        {
            public ushort wButtons;
            public byte bLeftTrigger;
            public byte bRightTrigger;
            public short sThumbLX;
            public short sThumbLY;
            public short sThumbRX;
            public short sThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct XINPUT_STATE
        {
            public uint dwPacketNumber;
            public XINPUT_GAMEPAD Gamepad;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct XINPUT_VIBRATION
        {
            public ushort wLeftMotorSpeed;
            public ushort wRightMotorSpeed;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct XINPUT_BATTERY_INFORMATION
        {
            public byte BatteryType;
            public byte BatteryLevel;
        }

        internal const byte BATTERY_DEVTYPE_GAMEPAD = 0x00;
        internal const byte BATTERY_TYPE_DISCONNECTED = 0x00;
        internal const byte BATTERY_TYPE_WIRED = 0x01;
        internal const byte BATTERY_TYPE_ALKALINE = 0x02;
        internal const byte BATTERY_TYPE_NIMH = 0x03;
        internal const byte BATTERY_TYPE_UNKNOWN = 0xFF;

        internal const byte BATTERY_LEVEL_EMPTY = 0x00;
        internal const byte BATTERY_LEVEL_LOW = 0x01;
        internal const byte BATTERY_LEVEL_MEDIUM = 0x02;
        internal const byte BATTERY_LEVEL_FULL = 0x03;

        // Ordinal #100 is undocumented XInputGetStateEx (exposes Xbox Guide button 0x0400)
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", EntryPoint = "#100")]
        internal static extern uint XInputGetStateEx_14(uint dwUserIndex, out XINPUT_STATE pState);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        internal static extern uint XInputGetState_14(uint dwUserIndex, out XINPUT_STATE pState);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", EntryPoint = "XInputSetState")]
        internal static extern uint XInputSetState_14(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetBatteryInformation")]
        internal static extern uint XInputGetBatteryInformation_14(uint dwUserIndex, byte devType, out XINPUT_BATTERY_INFORMATION pBatteryInformation);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_3.dll", EntryPoint = "#100")]
        internal static extern uint XInputGetStateEx_13(uint dwUserIndex, out XINPUT_STATE pState);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        internal static extern uint XInputGetState_13(uint dwUserIndex, out XINPUT_STATE pState);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_3.dll", EntryPoint = "XInputSetState")]
        internal static extern uint XInputSetState_13(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetBatteryInformation")]
        internal static extern uint XInputGetBatteryInformation_13(uint dwUserIndex, byte devType, out XINPUT_BATTERY_INFORMATION pBatteryInformation);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")]
        internal static extern uint XInputGetState_910(uint dwUserIndex, out XINPUT_STATE pState);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputSetState")]
        internal static extern uint XInputSetState_910(uint dwUserIndex, ref XINPUT_VIBRATION pVibration);

        // ==========================================
        // WinMM (Generic DirectInput / Joystick fallback)
        // ==========================================
        internal const uint JOY_RETURNALL = 0x000000FF;

        [StructLayout(LayoutKind.Sequential)]
        internal struct JOYINFOEX
        {
            public int dwSize;
            public uint dwFlags;
            public uint dwXpos;
            public uint dwYpos;
            public uint dwZpos;
            public uint dwRpos;
            public uint dwUpos;
            public uint dwVpos;
            public uint dwButtons;
            public uint dwButtonNumber;
            public uint dwPOV;
            public uint dwReserved1;
            public uint dwReserved2;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct JOYCAPS
        {
            public ushort wMid;
            public ushort wPid;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint wXmin;
            public uint wXmax;
            public uint wYmin;
            public uint wYmax;
            public uint wZmin;
            public uint wZmax;
            public uint wNumButtons;
            public uint wPeriodMin;
            public uint wPeriodMax;
            public uint wRmin;
            public uint wRmax;
            public uint wUmin;
            public uint wUmax;
            public uint wVmin;
            public uint wVmax;
            public uint wCaps;
            public uint wMaxAxes;
            public uint wNumAxes;
            public uint wMaxButtons;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szRegKey;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string szOEMVxD;
        }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint joyGetNumDevs();

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        internal static extern uint joyGetDevCaps(uint uJoyID, ref JOYCAPS pjc, uint cbjc);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint joyGetPosEx(uint uJoyID, ref JOYINFOEX pji);

        // ==========================================
        // WinMM WaveIn / WaveOut (Mic & 3.5mm Audio Test)
        // ==========================================
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct WAVEINCAPS
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct WAVEOUTCAPS
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
            public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wSupport;
            public ushort wReserved1;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        internal const uint WAVE_MAPPER = 0xFFFFFFFF;
        internal const ushort WAVE_FORMAT_PCM = 1;
        internal const uint CALLBACK_EVENT = 0x00050000;
        internal const uint WHDR_DONE = 0x00000001;
        internal const uint WHDR_PREPARED = 0x00000002;

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInGetNumDevs();

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        internal static extern uint waveInGetDevCaps(uint uDeviceID, out WAVEINCAPS pwic, uint cbwic);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInOpen(out IntPtr phwi, uint uDeviceID, ref WAVEFORMATEX pwfx, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInPrepareHeader(IntPtr hwi, IntPtr pwh, uint cbwh);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInUnprepareHeader(IntPtr hwi, IntPtr pwh, uint cbwh);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInAddBuffer(IntPtr hwi, IntPtr pwh, uint cbwh);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInStart(IntPtr hwi);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInStop(IntPtr hwi);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInReset(IntPtr hwi);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveInClose(IntPtr hwi);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutGetNumDevs();

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        internal static extern uint waveOutGetDevCaps(uint uDeviceID, out WAVEOUTCAPS pwoc, uint cbwoc);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutOpen(out IntPtr phwo, uint uDeviceID, ref WAVEFORMATEX pwfx, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutPrepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutUnprepareHeader(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutWrite(IntPtr hwo, IntPtr pwh, uint cbwh);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutReset(IntPtr hwo);

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("winmm.dll")]
        internal static extern uint waveOutClose(IntPtr hwo);
    }
}

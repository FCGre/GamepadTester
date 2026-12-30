using System;

namespace GamepadTesterOffline.Models
{
    public enum ControllerKind
    {
        None = 0,
        DualShock4,
        DualSense,
        DualSenseEdge,
        SwitchPro,
        XInput,
        GenericWinMM,
        GenericHid
    }

    public enum ConnectionTransport
    {
        None = 0,
        USB,
        Bluetooth,
        WirelessDongle,
        XInput,
        WinMM,
        GenericHID
    }

    public enum AdaptiveTriggerMode : byte
    {
        Off = 0x05,
        Feedback = 0x21,
        Weapon = 0x25,
        Bow = 0x22,
        Vibration = 0x26,
        MachineGun = 0x27
    }

    public struct TouchPointState
    {
        public bool Active;
        public int TrackingId;
        public int X; // 0..1919
        public int Y; // 0..1079 (DualSense) or 0..942 (DS4)
    }

    public struct ButtonStates
    {
        public bool Cross;      // A
        public bool Circle;     // B
        public bool Square;     // X
        public bool Triangle;   // Y
        public bool DPadUp;
        public bool DPadDown;
        public bool DPadLeft;
        public bool DPadRight;
        public bool L1;         // LB
        public bool R1;         // RB
        public bool L2Digital;
        public bool R2Digital;
        public bool L3;         // LS
        public bool R3;         // RS
        public bool Share;      // Create / Back
        public bool Options;    // Start
        public bool PS;         // Guide
        public bool TouchpadClick;
        public bool Mute;
        public bool FnLeft;
        public bool FnRight;
        public bool PaddleLeft;
        public bool PaddleRight;
    }

    public sealed class ControllerHardwareInfo
    {
        public bool FeatureReadAttempted;
        public bool FirmwareSupported;
        public bool MacSupported;
        public string FirmwareVersion = "--";
        public string HardwareInfo = "--";
        public string BuildDate = "--";
        public string MacAddress = "--";
        public string BoardGuess = "--";
    }

    public sealed class ControllerSnapshot
    {
        public bool Connected;
        public bool ConnectionLost;
        public bool IsThirdParty;
        public ControllerKind Kind;
        public ConnectionTransport Transport;
        public string DeviceName = "";
        public string DeviceId = "";
        public ushort VendorId;
        public ushort ProductId;

        public float LeftStickX;
        public float LeftStickY;
        public float RightStickX;
        public float RightStickY;

        public byte RawLX = 128;
        public byte RawLY = 128;
        public byte RawRX = 128;
        public byte RawRY = 128;

        public float L2;
        public float R2;
        public byte RawL2;
        public byte RawR2;

        public ButtonStates Buttons;

        public bool HasTouchpad;
        public int TouchpadMaxX = 1920;
        public int TouchpadMaxY = 1080;
        public TouchPointState Touch1;
        public TouchPointState Touch2;

        public bool HasIMU;
        public short GyroX;
        public short GyroY;
        public short GyroZ;
        public short AccelX;
        public short AccelY;
        public short AccelZ;

        public bool HasBattery;
        public int BatteryPercent; // 0..100
        public bool IsCharging;
        public bool IsBatteryFull;

        public double PollingRateHz;
        public double IntervalMs;
        public long PacketCount;
        public byte LastReportId;

        public bool SupportsRumble;
        public bool SupportsLightbar;
        public bool SupportsAdaptiveTriggers;
        public bool IsReadOnlyMode;
        public string InterferenceWarning;

        public int RawButtonCount;
        public uint RawButtonMask;

        public ControllerHardwareInfo HardwareInfo = new ControllerHardwareInfo();

        public bool HasHidChatter;
        public bool[] HidButtonTested;
        public int[] HidButtonClicks;
        public int[] HidButtonChatters;
        public double[] HidButtonBounceMs;

        public bool IsXboxLayout { get { return Kind == ControllerKind.XInput || Kind == ControllerKind.GenericWinMM || Kind == ControllerKind.GenericHid; } }
        public bool IsSwitchLayout { get { return Kind == ControllerKind.SwitchPro; } }
        public string LeftTriggerLabel { get { return IsSwitchLayout ? "ZL" : (IsXboxLayout ? "LT" : "L2"); } }
        public string RightTriggerLabel { get { return IsSwitchLayout ? "ZR" : (IsXboxLayout ? "RT" : "R2"); } }

        public void CopyFrom(ControllerSnapshot src)
        {
            if (src == null) return;
            Connected = src.Connected;
            ConnectionLost = src.ConnectionLost;
            IsThirdParty = src.IsThirdParty;
            Kind = src.Kind;
            Transport = src.Transport;
            DeviceName = src.DeviceName;
            DeviceId = src.DeviceId;
            VendorId = src.VendorId;
            ProductId = src.ProductId;

            LeftStickX = src.LeftStickX;
            LeftStickY = src.LeftStickY;
            RightStickX = src.RightStickX;
            RightStickY = src.RightStickY;
            RawLX = src.RawLX;
            RawLY = src.RawLY;
            RawRX = src.RawRX;
            RawRY = src.RawRY;

            L2 = src.L2;
            R2 = src.R2;
            RawL2 = src.RawL2;
            RawR2 = src.RawR2;

            Buttons = src.Buttons;
            HasTouchpad = src.HasTouchpad;
            TouchpadMaxX = src.TouchpadMaxX;
            TouchpadMaxY = src.TouchpadMaxY;
            Touch1 = src.Touch1;
            Touch2 = src.Touch2;

            HasIMU = src.HasIMU;
            GyroX = src.GyroX;
            GyroY = src.GyroY;
            GyroZ = src.GyroZ;
            AccelX = src.AccelX;
            AccelY = src.AccelY;
            AccelZ = src.AccelZ;

            HasBattery = src.HasBattery;
            BatteryPercent = src.BatteryPercent;
            IsCharging = src.IsCharging;
            IsBatteryFull = src.IsBatteryFull;

            PollingRateHz = src.PollingRateHz;
            IntervalMs = src.IntervalMs;
            PacketCount = src.PacketCount;
            LastReportId = src.LastReportId;

            SupportsRumble = src.SupportsRumble;
            SupportsLightbar = src.SupportsLightbar;
            SupportsAdaptiveTriggers = src.SupportsAdaptiveTriggers;
            IsReadOnlyMode = src.IsReadOnlyMode;
            InterferenceWarning = src.InterferenceWarning;

            RawButtonCount = src.RawButtonCount;
            RawButtonMask = src.RawButtonMask;
            HardwareInfo = src.HardwareInfo;

            HasHidChatter = src.HasHidChatter;
            CopyArray(src.HidButtonTested, ref HidButtonTested);
            CopyArray(src.HidButtonClicks, ref HidButtonClicks);
            CopyArray(src.HidButtonChatters, ref HidButtonChatters);
            CopyArray(src.HidButtonBounceMs, ref HidButtonBounceMs);
        }

        private static void CopyArray<T>(T[] src, ref T[] dst)
        {
            if (src == null)
            {
                dst = null;
                return;
            }
            if (dst == null || dst.Length != src.Length)
                dst = new T[src.Length];
            Array.Copy(src, dst, src.Length);
        }

        public ControllerSnapshot Clone()
        {
            var copy = (ControllerSnapshot)MemberwiseClone();
            if (HasHidChatter)
            {
                if (HidButtonTested != null) copy.HidButtonTested = (bool[])HidButtonTested.Clone();
                if (HidButtonClicks != null) copy.HidButtonClicks = (int[])HidButtonClicks.Clone();
                if (HidButtonChatters != null) copy.HidButtonChatters = (int[])HidButtonChatters.Clone();
                if (HidButtonBounceMs != null) copy.HidButtonBounceMs = (double[])HidButtonBounceMs.Clone();
            }
            return copy;
        }
    }

    public sealed class DetectedDeviceInfo
    {
        public string Id;
        public string DisplayName;
        public ControllerKind Kind;
        public ConnectionTransport Transport;
        public ushort VendorId;
        public ushort ProductId;
        public bool IsThirdParty;
        public string DevicePath;
        public int InputReportLength;
        public int OutputReportLength;
        public int FeatureReportLength;
        public int SlotIndex;

        public override string ToString()
        {
            return DisplayName;
        }
    }
}

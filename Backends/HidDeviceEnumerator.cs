using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using GamepadTesterOffline.Models;
using Microsoft.Win32.SafeHandles;

namespace GamepadTesterOffline.Backends
{
    public static class HidDeviceEnumerator
    {
        public const ushort SONY_VID = 0x054C;
        public const ushort DS4_V1_PID = 0x05C4;
        public const ushort DS4_V2_PID = 0x09CC;
        public const ushort DS4_DONGLE_PID = 0x0BA0;
        public const ushort DUALSENSE_PID = 0x0CE6;
        public const ushort DUALSENSE_EDGE_PID = 0x0DF2;
        public const ushort NINTENDO_VID = 0x057E;
        public const ushort SWITCH_PRO_PID = 0x2009;

        // Well-known 3rd-Party Controller Vendors
        public const ushort HORI_VID = 0x0F0D;
        public const ushort NACON_VID = 0x146B;
        public const ushort NACON_PRO_VID = 0x3285;
        public const ushort RAZER_VID = 0x1532;
        public const ushort BROOK_VID = 0x0C12;
        public const ushort SCUF_VID = 0x2E95;
        public const ushort BITDO_VID = 0x2DC8;
        public const ushort POWERA_VID = 0x20D6;
        public const ushort PDP_VID = 0x0E6F;
        public const ushort LOGITECH_VID = 0x046D;
        public const ushort GAMESIR_VID = 0x3537;
        public const ushort GULIKIT_VID = 0x2F24;
        public const ushort FLYDIGI_VID = 0x3669;
        public const ushort MICROSOFT_VID = 0x045E;

        public static List<DetectedDeviceInfo> EnumerateAllDevices()
        {
            var results = new List<DetectedDeviceInfo>();

            // 1. Enumerate XInput slots first so we can deduplicate XInput HID/WinMM virtual paths ("IG_")
            EnumerateXInputDevices(results);

            // 2. Enumerate Sony, Nintendo & Third-Party HID Gamepads (USB & Bluetooth)
            EnumerateGamepadHidDevices(results);

            // 3. Enumerate WinMM joysticks (fallback for legacy DirectInput / gameport / adapter gamepads)
            EnumerateWinMmDevices(results);

            return results;
        }

        private sealed class VendorEntry
        {
            public readonly string Brand;
            public readonly bool PreferSonyDs4Format;
            public readonly bool ForceGamepadSuffix;

            public VendorEntry(string brand, bool preferSonyDs4Format, bool forceGamepadSuffix)
            {
                Brand = brand;
                PreferSonyDs4Format = preferSonyDs4Format;
                ForceGamepadSuffix = forceGamepadSuffix;
            }
        }

        private static readonly Dictionary<ushort, VendorEntry> _thirdPartyVendors = new Dictionary<ushort, VendorEntry>
        {
            { HORI_VID,      new VendorEntry("HORI",     true,  false) },
            { NACON_VID,     new VendorEntry("Nacon",    true,  false) },
            { NACON_PRO_VID, new VendorEntry("Nacon",    true,  false) },
            { RAZER_VID,     new VendorEntry("Razer",    true,  false) },
            { BROOK_VID,     new VendorEntry("Brook",    true,  false) },
            { SCUF_VID,      new VendorEntry("SCUF",     true,  false) },
            { BITDO_VID,     new VendorEntry("8BitDo",   false, true)  },
            { POWERA_VID,    new VendorEntry("PowerA",   false, true)  },
            { PDP_VID,       new VendorEntry("PDP",      false, true)  },
            { GULIKIT_VID,   new VendorEntry("GuliKit",  false, true)  },
            { GAMESIR_VID,   new VendorEntry("GameSir",  false, true)  },
            { FLYDIGI_VID,   new VendorEntry("Flydigi",  false, true)  },
            { LOGITECH_VID,  new VendorEntry("Logitech", false, true)  }
        };

        private static void EnumerateGamepadHidDevices(List<DetectedDeviceInfo> results)
        {
            Guid hidGuid;
            NativeMethods.HidD_GetHidGuid(out hidGuid);

            IntPtr deviceInfoSet = NativeMethods.SetupDiGetClassDevs(
                ref hidGuid,
                IntPtr.Zero,
                IntPtr.Zero,
                NativeMethods.DIGCF_PRESENT | NativeMethods.DIGCF_DEVICEINTERFACE);

            if (deviceInfoSet == IntPtr.Zero || deviceInfoSet == new IntPtr(-1))
                return;

            bool hasXInput = false;
            for (int i = 0; i < results.Count; i++)
            {
                if (results[i].Kind == ControllerKind.XInput) { hasXInput = true; break; }
            }

            int detailCap = 2048;
            IntPtr detailPtr = Marshal.AllocHGlobal(detailCap);
            byte[] prodBuf = new byte[256];
            try
            {
                var interfaceData = new NativeMethods.SP_DEVICE_INTERFACE_DATA();
                interfaceData.cbSize = Marshal.SizeOf(interfaceData);

                int index = 0;
                while (NativeMethods.SetupDiEnumDeviceInterfaces(deviceInfoSet, IntPtr.Zero, ref hidGuid, index, ref interfaceData))
                {
                    index++;
                    int requiredSize = 0;
                    NativeMethods.SetupDiGetDeviceInterfaceDetail(deviceInfoSet, ref interfaceData, IntPtr.Zero, 0, out requiredSize, IntPtr.Zero);
                    if (requiredSize <= 0 || requiredSize > 16384)
                        continue;

                    if (requiredSize > detailCap)
                    {
                        Marshal.FreeHGlobal(detailPtr);
                        detailCap = requiredSize;
                        detailPtr = Marshal.AllocHGlobal(detailCap);
                    }

                    // Crucial for 32-bit vs 64-bit Windows compatibility:
                    // SP_DEVICE_INTERFACE_DETAIL_DATA_W cbSize is 6 on x86, 8 on x64
                    Marshal.WriteInt32(detailPtr, IntPtr.Size == 8 ? 8 : 6);

                    int dummySize;
                    if (!NativeMethods.SetupDiGetDeviceInterfaceDetail(deviceInfoSet, ref interfaceData, detailPtr, requiredSize, out dummySize, IntPtr.Zero))
                        continue;

                    string devicePath = Marshal.PtrToStringUni(new IntPtr(detailPtr.ToInt64() + 4));
                    if (string.IsNullOrEmpty(devicePath))
                        continue;

                    var info = InspectGamepadHidDevice(devicePath, hasXInput, prodBuf);
                    if (info != null)
                        results.Add(info);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(detailPtr);
                NativeMethods.SetupDiDestroyDeviceInfoList(deviceInfoSet);
            }
        }

        public static bool ClassifyHidDevice(
            ushort vid,
            ushort pid,
            ushort inputReportLen,
            string productStr,
            out ControllerKind kind,
            out bool isThirdParty,
            out string baseName)
        {
            kind = ControllerKind.GenericHid;
            isThirdParty = true;
            baseName = string.IsNullOrEmpty(productStr) ? string.Format("HID Gamepad ({0:X4}:{1:X4})", vid, pid) : productStr;

            if (vid == SONY_VID)
            {
                isThirdParty = false;
                switch (pid)
                {
                    case DS4_V1_PID:
                        kind = ControllerKind.DualShock4;
                        baseName = "DualShock 4 (CUH-ZCT1)";
                        return true;
                    case DS4_V2_PID:
                        kind = ControllerKind.DualShock4;
                        baseName = "DualShock 4 (CUH-ZCT2)";
                        return true;
                    case DS4_DONGLE_PID:
                        kind = ControllerKind.DualShock4;
                        baseName = "DualShock 4 Wireless Adapter";
                        return true;
                    case DUALSENSE_PID:
                        kind = ControllerKind.DualSense;
                        baseName = "DualSense (PS5)";
                        return true;
                    case DUALSENSE_EDGE_PID:
                        kind = ControllerKind.DualSenseEdge;
                        baseName = "DualSense Edge (PS5)";
                        return true;
                    default:
                        kind = ControllerKind.GenericHid;
                        isThirdParty = false;
                        return true;
                }
            }

            if (vid == NINTENDO_VID && pid == SWITCH_PRO_PID)
            {
                kind = ControllerKind.SwitchPro;
                isThirdParty = false;
                baseName = "Nintendo Switch Pro";
                return true;
            }

            string pLower = (productStr ?? "").ToLowerInvariant();

            VendorEntry vendor;
            if (_thirdPartyVendors.TryGetValue(vid, out vendor))
            {
                if (vendor.PreferSonyDs4Format && inputReportLen == 64
                    && (pLower.IndexOf("ps4") >= 0 || pLower.IndexOf("dualshock") >= 0 || pLower.IndexOf("nacon") >= 0
                        || pLower.IndexOf("raiju") >= 0 || pLower.IndexOf("vantage") >= 0 || pLower.IndexOf("fighting") >= 0))
                {
                    kind = ControllerKind.DualShock4;
                }
                else if (pLower.IndexOf("pro controller") >= 0 || pLower.IndexOf("switch") >= 0 || pLower.IndexOf("pokken") >= 0 || pLower.IndexOf("horipad") >= 0)
                {
                    kind = (!vendor.PreferSonyDs4Format || inputReportLen == 64) ? ControllerKind.SwitchPro : ControllerKind.GenericHid;
                }
                else
                {
                    kind = ControllerKind.GenericHid;
                }

                if (string.IsNullOrEmpty(productStr))
                    baseName = string.Format("{0} {1} ({2:X4})", vendor.Brand, vendor.ForceGamepadSuffix ? "Gamepad" : "Controller", pid);
                return true;
            }

            // Generic third-party USB/Bluetooth HID Gamepad (DirectInput / clones / custom adapters)
            if (pLower.IndexOf("pro controller") >= 0 && inputReportLen == 64)
            {
                kind = ControllerKind.SwitchPro;
                return true;
            }
            kind = ControllerKind.GenericHid;
            return true;
        }

        private static DetectedDeviceInfo InspectGamepadHidDevice(string devicePath, bool hasXInput, byte[] prodBuf)
        {
            // Skip XInput virtual HID mirror paths ("&ig_") when native XInput already claims the controller
            if (hasXInput && devicePath.IndexOf("&ig_", StringComparison.OrdinalIgnoreCase) >= 0)
                return null;

            using (SafeFileHandle handle = NativeMethods.CreateFile(
                devicePath,
                0, // Query-only open so we don't fail if another app is active
                NativeMethods.FILE_SHARE_READ | NativeMethods.FILE_SHARE_WRITE,
                IntPtr.Zero,
                NativeMethods.OPEN_EXISTING,
                0,
                IntPtr.Zero))
            {
                if (handle.IsInvalid)
                    return null;

                var attrs = new NativeMethods.HIDD_ATTRIBUTES();
                attrs.Size = Marshal.SizeOf(attrs);
                if (!NativeMethods.HidD_GetAttributes(handle, ref attrs))
                    return null;

                // Ignore Microsoft XInput HID collections when already enumerated by XInput slots
                if (hasXInput && attrs.VendorID == MICROSOFT_VID)
                    return null;

                IntPtr preparsedData = IntPtr.Zero;
                if (!NativeMethods.HidD_GetPreparsedData(handle, out preparsedData))
                    return null;

                NativeMethods.HIDP_CAPS caps;
                try
                {
                    if (NativeMethods.HidP_GetCaps(preparsedData, out caps) < 0)
                        return null;
                }
                finally
                {
                    NativeMethods.HidD_FreePreparsedData(preparsedData);
                }

                // Filter out non-gamepad HID collections (UsagePage 0x01 Generic Desktop, Usage 0x05 Gamepad or 0x04 Joystick)
                if (caps.UsagePage != 0x01 || (caps.Usage != 0x05 && caps.Usage != 0x04))
                    return null;

                string productStr = "";
                if (NativeMethods.HidD_GetProductString(handle, prodBuf, prodBuf.Length))
                    productStr = Encoding.Unicode.GetString(prodBuf).TrimEnd('\0').Trim();

                ControllerKind kind;
                bool isThirdParty;
                string baseName;
                if (!ClassifyHidDevice(attrs.VendorID, attrs.ProductID, caps.InputReportByteLength, productStr, out kind, out isThirdParty, out baseName))
                    return null;

                ConnectionTransport transport;
                if (attrs.VendorID == SONY_VID && attrs.ProductID == DS4_DONGLE_PID)
                    transport = ConnectionTransport.WirelessDongle;
                else if (devicePath.IndexOf("bth", StringComparison.OrdinalIgnoreCase) >= 0 || devicePath.IndexOf("{00001124", StringComparison.OrdinalIgnoreCase) >= 0)
                    transport = ConnectionTransport.Bluetooth;
                else if (caps.InputReportByteLength == 64 || kind == ControllerKind.GenericHid)
                    transport = ConnectionTransport.USB;
                else
                    transport = ConnectionTransport.Bluetooth;

                string transportLabel = transport == ConnectionTransport.USB ? "USB"
                    : transport == ConnectionTransport.WirelessDongle ? "Dongle"
                    : "Bluetooth";
                string suffix = isThirdParty ? "3rd-Party HID" : "HID";

                return new DetectedDeviceInfo
                {
                    Id = "HID:" + devicePath,
                    DisplayName = string.Format("{0} [{1}] ({2})", baseName, transportLabel, suffix),
                    Kind = kind,
                    Transport = transport,
                    VendorId = attrs.VendorID,
                    ProductId = attrs.ProductID,
                    IsThirdParty = isThirdParty,
                    DevicePath = devicePath,
                    InputReportLength = caps.InputReportByteLength,
                    OutputReportLength = caps.OutputReportByteLength,
                    FeatureReportLength = caps.FeatureReportByteLength,
                    SlotIndex = -1
                };
            }
        }

        private static void EnumerateXInputDevices(List<DetectedDeviceInfo> results)
        {
            for (uint i = 0; i < 4; i++)
            {
                NativeMethods.XINPUT_STATE state;
                if (FallbackGamepadPoller.TryXInputGetState(i, out state))
                {
                    results.Add(new DetectedDeviceInfo
                    {
                        Id = "XINPUT:" + i,
                        DisplayName = string.Format("Xbox / XInput Controller #{0}", i + 1),
                        Kind = ControllerKind.XInput,
                        Transport = ConnectionTransport.XInput,
                        SlotIndex = (int)i
                    });
                }
            }
        }

        private static void EnumerateWinMmDevices(List<DetectedDeviceInfo> results)
        {
            bool hasXInput = false;
            foreach (var r in results)
            {
                if (r.Kind == ControllerKind.XInput) { hasXInput = true; break; }
            }

            uint maxDevs = NativeMethods.joyGetNumDevs();
            if (maxDevs > 16) maxDevs = 16;

            for (uint i = 0; i < maxDevs; i++)
            {
                var info = new NativeMethods.JOYINFOEX();
                info.dwSize = Marshal.SizeOf(info);
                info.dwFlags = NativeMethods.JOY_RETURNALL;
                if (NativeMethods.joyGetPosEx(i, ref info) == 0)
                {
                    var caps = new NativeMethods.JOYCAPS();
                    string name = string.Format("Gamepad #{0}", i + 1);
                    if (NativeMethods.joyGetDevCaps(i, ref caps, (uint)Marshal.SizeOf(caps)) == 0 && !string.IsNullOrEmpty(caps.szPname))
                    {
                        name = caps.szPname.Trim();
                    }

                    // Avoid showing duplicate generic WinMM entry when HID or XInput already owns it
                    if (hasXInput && name.IndexOf("PC-joystick", StringComparison.OrdinalIgnoreCase) >= 0)
                        continue;

                    bool skipDup = false;
                    if (caps.wPid != 0)
                    {
                        foreach (var ex in results)
                        {
                            if (ex.VendorId == caps.wMid && ex.ProductId == caps.wPid && ex.Transport != ConnectionTransport.WinMM)
                            {
                                skipDup = true;
                                break;
                            }
                        }
                    }
                    if (skipDup) continue;

                    results.Add(new DetectedDeviceInfo
                    {
                        Id = "WINMM:" + i,
                        DisplayName = string.Format("{0} (WinMM #{1})", name, i + 1),
                        Kind = ControllerKind.GenericWinMM,
                        Transport = ConnectionTransport.WinMM,
                        VendorId = caps.wMid,
                        ProductId = caps.wPid,
                        IsThirdParty = (caps.wMid != MICROSOFT_VID && caps.wMid != SONY_VID && caps.wMid != NINTENDO_VID),
                        SlotIndex = (int)i
                    });
                }
            }
        }

        public static string DetectInterferingSoftware()
        {
            try
            {
                var found = new List<string>();
                string[] targets = { "steam", "ds4windows", "rewasd", "inputmapper", "betterjoy", "hidhideclient" };
                string[] labels = { "Steam", "DS4Windows", "reWASD", "InputMapper", "BetterJoy", "HidHide" };
                var procs = System.Diagnostics.Process.GetProcesses();
                foreach (var p in procs)
                {
                    try
                    {
                        string pname = (p.ProcessName ?? "").ToLowerInvariant();
                        for (int i = 0; i < targets.Length; i++)
                        {
                            if (pname.IndexOf(targets[i], StringComparison.Ordinal) >= 0 && !found.Contains(labels[i]))
                                found.Add(labels[i]);
                        }
                    }
                    catch { }
                    finally { try { p.Dispose(); } catch { } }
                }
                return found.Count > 0 ? string.Join(", ", found.ToArray()) : null;
            }
            catch
            {
                return null;
            }
        }
    }
}

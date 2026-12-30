using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Lightweight, zero-dependency COM bridge to Windows CoreAudio (MMDeviceEnumerator)
    /// providing full untruncated audio endpoint FriendlyNames beyond WinMM's 31-char limit
    /// on Windows 7, 8, 8.1, 10, and 11.
    /// </summary>
    internal static class CoreAudioBridge
    {
        private const int ERender = 0;
        private const int ECapture = 1;
        private const uint DeviceStateActive = 0x00000001;
        private const int StgmRead = 0;
        private const ushort VtLpwstr = 31;

        private static readonly Guid ClsidMmDeviceEnumerator = new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static readonly PROPERTYKEY PkeyDeviceFriendlyName = new PROPERTYKEY
        {
            fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"),
            pid = 14
        };

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT pvar);

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPERTYKEY
        {
            public Guid fmtid;
            public uint pid;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PROPVARIANT
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr ptrVal;
        }

        [ComImport]
        [Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint cProps);
            [PreserveSig] int GetAt(uint iProp, out PROPERTYKEY pkey);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
        }

        [ComImport]
        [Guid("D666063F-1587-4E43-81F1-B948E807363F")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            [PreserveSig] int Activate(ref Guid iid, uint dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
            [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore ppProperties);
            [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string ppstrId);
            [PreserveSig] int GetState(out uint pdwState);
        }

        [ComImport]
        [Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceCollection
        {
            [PreserveSig] int GetCount(out uint pcDevices);
            [PreserveSig] int Item(uint nDevice, out IMMDevice ppDevice);
        }

        [ComImport]
        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            [PreserveSig] int EnumAudioEndpoints(int dataFlow, uint dwStateMask, out IMMDeviceCollection ppDevices);
        }

        public static List<string> GetActiveFriendlyNames(bool capture)
        {
            var names = new List<string>();
            object obj = null;
            IMMDeviceCollection col = null;
            try
            {
                Type enumType = Type.GetTypeFromCLSID(ClsidMmDeviceEnumerator, false);
                if (enumType == null) return names;

                obj = Activator.CreateInstance(enumType);
                var enumerator = obj as IMMDeviceEnumerator;
                if (enumerator == null) return names;

                int hr = enumerator.EnumAudioEndpoints(capture ? ECapture : ERender, DeviceStateActive, out col);
                if (hr != 0 || col == null) return names;

                uint count;
                if (col.GetCount(out count) != 0) return names;

                for (uint i = 0; i < count; i++)
                {
                    IMMDevice dev = null;
                    IPropertyStore store = null;
                    PROPVARIANT pv = new PROPVARIANT();
                    try
                    {
                        if (col.Item(i, out dev) != 0 || dev == null) continue;
                        if (dev.OpenPropertyStore(StgmRead, out store) != 0 || store == null) continue;
                        PROPERTYKEY key = PkeyDeviceFriendlyName;
                        if (store.GetValue(ref key, out pv) == 0 && pv.vt == VtLpwstr && pv.ptrVal != IntPtr.Zero)
                        {
                            string friendly = Marshal.PtrToStringUni(pv.ptrVal);
                            if (!string.IsNullOrEmpty(friendly))
                                names.Add(friendly.Trim());
                        }
                    }
                    catch { }
                    finally
                    {
                        try { PropVariantClear(ref pv); } catch { }
                        ReleaseCom(store);
                        ReleaseCom(dev);
                    }
                }
            }
            catch
            {
                // Safely fall back to WinMM names when CoreAudio service is disabled/unavailable
            }
            finally
            {
                ReleaseCom(col);
                ReleaseCom(obj);
            }
            return names;
        }

        public static string ResolveFullName(string winMmTruncatedName, List<string> activeFriendlyNames)
        {
            if (string.IsNullOrEmpty(winMmTruncatedName) || activeFriendlyNames == null || activeFriendlyNames.Count == 0)
                return winMmTruncatedName;

            if (winMmTruncatedName.Length < 30)
                return winMmTruncatedName;

            for (int i = 0; i < activeFriendlyNames.Count; i++)
            {
                string full = activeFriendlyNames[i];
                if (full.Length > winMmTruncatedName.Length &&
                    full.StartsWith(winMmTruncatedName, StringComparison.OrdinalIgnoreCase))
                {
                    return full;
                }
            }
            return winMmTruncatedName;
        }

        private static void ReleaseCom(object comObj)
        {
            if (comObj != null && Marshal.IsComObject(comObj))
            {
                try { Marshal.ReleaseComObject(comObj); } catch { }
            }
        }
    }
}

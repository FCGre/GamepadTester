using System;
using System.Text;
using GamepadTesterOffline.Models;
using Microsoft.Win32.SafeHandles;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Stateless HID feature-report reader and output-report builder for Sony controllers
    /// (DualShock 4, DualSense, DualSense Edge) over USB and Bluetooth.
    /// </summary>
    internal static class SonyFeatureAndOutputHelper
    {
        public static ControllerHardwareInfo ReadControllerHardwareInfo(SafeFileHandle handle, DetectedDeviceInfo info)
        {
            var hw = new ControllerHardwareInfo { FeatureReadAttempted = true };
            if (handle == null || handle.IsInvalid || info == null) return hw;
            int featLen = Math.Max(64, info.FeatureReportLength);

            try
            {
                if (info.Kind == ControllerKind.DualSense || info.Kind == ControllerKind.DualSenseEdge)
                {
                    byte[] fwBuf = new byte[featLen];
                    fwBuf[0] = 0x20;
                    if (NativeMethods.HidD_GetFeature(handle, fwBuf, fwBuf.Length))
                    {
                        string date = ReadAscii(fwBuf, 1, 11);
                        string time = ReadAscii(fwBuf, 12, 8);
                        uint hwInfo = BitConverter.ToUInt32(fwBuf, 24);
                        uint fwVer = BitConverter.ToUInt32(fwBuf, 28);
                        if (!string.IsNullOrEmpty(date) || fwVer != 0)
                        {
                            hw.FirmwareSupported = true;
                            hw.BuildDate = string.IsNullOrEmpty(time) ? date : (date + " " + time);
                            byte maj = (byte)((fwVer >> 24) & 0xFF);
                            byte min = (byte)((fwVer >> 16) & 0xFF);
                            ushort bld = (ushort)(fwVer & 0xFFFF);
                            hw.FirmwareVersion = string.Format("v{0}.{1}.{2} (0x{3:X8})", maj, min, bld, fwVer);
                            hw.HardwareInfo = string.Format("0x{0:X8}", hwInfo);
                            uint gen = (hwInfo >> 8) & 0xFF;
                            if (gen == 0x03) hw.BoardGuess = "BDM-010 / 020";
                            else if (gen == 0x04) hw.BoardGuess = "BDM-030";
                            else if (gen == 0x05) hw.BoardGuess = "BDM-040 / 050";
                            else hw.BoardGuess = string.Format("Gen 0x{0:X2}", gen);
                        }
                    }

                    byte[] macBuf = new byte[featLen];
                    macBuf[0] = 0x09;
                    if (NativeMethods.HidD_GetFeature(handle, macBuf, macBuf.Length))
                    {
                        hw.MacSupported = true;
                        hw.MacAddress = FormatMacLE(macBuf, 1);
                    }
                }
                else if (info.Kind == ControllerKind.DualShock4)
                {
                    byte[] fwBuf = new byte[Math.Max(49, info.FeatureReportLength)];
                    fwBuf[0] = 0xA3;
                    if (NativeMethods.HidD_GetFeature(handle, fwBuf, fwBuf.Length))
                    {
                        string date = ReadAscii(fwBuf, 1, 16);
                        string time = ReadAscii(fwBuf, 17, 16);
                        ushort hwMaj = BitConverter.ToUInt16(fwBuf, 33);
                        ushort hwMin = BitConverter.ToUInt16(fwBuf, 35);
                        uint fwMaj = BitConverter.ToUInt32(fwBuf, 37);
                        ushort fwMin = BitConverter.ToUInt16(fwBuf, 41);
                        if (!string.IsNullOrEmpty(date) || fwMaj != 0)
                        {
                            hw.FirmwareSupported = true;
                            hw.BuildDate = string.IsNullOrEmpty(time) ? date : (date + " " + time);
                            hw.FirmwareVersion = string.Format("0x{0:X4}.{1:X4}", fwMaj, fwMin);
                            hw.HardwareInfo = string.Format("0x{0:X4}.{1:X4}", hwMaj, hwMin);
                            hw.BoardGuess = info.ProductId == HidDeviceEnumerator.DS4_V2_PID ? "DS4 v2 (JDM-040/05x)" : "DS4 v1 (JDM-001..030)";
                        }
                    }

                    byte[] macBuf = new byte[Math.Max(16, info.FeatureReportLength)];
                    macBuf[0] = 0x12;
                    if (NativeMethods.HidD_GetFeature(handle, macBuf, macBuf.Length))
                    {
                        hw.MacSupported = true;
                        hw.MacAddress = FormatMacLE(macBuf, 1);
                    }
                    else
                    {
                        byte[] mac81 = new byte[Math.Max(7, info.FeatureReportLength)];
                        mac81[0] = 0x81;
                        if (NativeMethods.HidD_GetFeature(handle, mac81, mac81.Length))
                        {
                            hw.MacSupported = true;
                            hw.MacAddress = FormatMacLE(mac81, 1);
                        }
                    }
                }
            }
            catch { }

            return hw;
        }

        public static int FillDualShock4OutputPacket(DetectedDeviceInfo info, byte[] buffer, byte leftRumble, byte rightRumble, byte r, byte g, byte b, out bool isBt)
        {
            isBt = (info.Transport == ConnectionTransport.Bluetooth);
            int len = isBt ? Math.Max(78, info.OutputReportLength) : Math.Max(32, info.OutputReportLength);
            if (buffer == null || buffer.Length < len) return 0;
            Array.Clear(buffer, 0, len);
            if (isBt)
            {
                buffer[0] = 0x11;
                buffer[1] = 0xC0;
                buffer[2] = 0x20;
                buffer[3] = 0x07;
                buffer[6] = rightRumble;
                buffer[7] = leftRumble;
                buffer[8] = r;
                buffer[9] = g;
                buffer[10] = b;
                StampBtCrc(buffer);
            }
            else
            {
                buffer[0] = 0x05;
                buffer[1] = 0x07;
                buffer[4] = rightRumble;
                buffer[5] = leftRumble;
                buffer[6] = r;
                buffer[7] = g;
                buffer[8] = b;
            }
            return len;
        }

        public static byte[] BuildDualShock4OutputPacket(DetectedDeviceInfo info, byte leftRumble, byte rightRumble, byte r, byte g, byte b, out bool isBt)
        {
            isBt = (info.Transport == ConnectionTransport.Bluetooth);
            int len = isBt ? Math.Max(78, info.OutputReportLength) : Math.Max(32, info.OutputReportLength);
            byte[] pkt = new byte[len];
            FillDualShock4OutputPacket(info, pkt, leftRumble, rightRumble, r, g, b, out isBt);
            return pkt;
        }

        public static int FillDualSenseOutputPacket(
            DetectedDeviceInfo info,
            byte[] buffer,
            ref byte btSeq,
            byte leftRumble,
            byte rightRumble,
            byte r,
            byte g,
            byte b,
            byte playerLedMask,
            AdaptiveTriggerMode leftMode,
            byte leftStrength,
            AdaptiveTriggerMode rightMode,
            byte rightStrength,
            out bool isBt)
        {
            isBt = (info.Transport == ConnectionTransport.Bluetooth);
            int len = isBt ? Math.Max(78, info.OutputReportLength) : Math.Max(48, info.OutputReportLength);
            if (buffer == null || buffer.Length < len) return 0;
            Array.Clear(buffer, 0, len);
            int c;

            if (isBt)
            {
                buffer[0] = 0x31;
                buffer[1] = (byte)(((btSeq++ & 0x0F) << 4) | 0x02);
                buffer[2] = 0x10;
                c = 3;
            }
            else
            {
                buffer[0] = 0x02;
                c = 1;
            }

            buffer[c + 0] = 0x0F;
            buffer[c + 1] = 0x14;
            buffer[c + 2] = rightRumble;
            buffer[c + 3] = leftRumble;

            SonyProtocolParsers.FillTriggerBlock(buffer, c + 10, rightMode, rightStrength);
            SonyProtocolParsers.FillTriggerBlock(buffer, c + 21, leftMode, leftStrength);

            buffer[c + 38] = 0x02;
            buffer[c + 41] = 0x02;
            buffer[c + 43] = playerLedMask;
            buffer[c + 44] = r;
            buffer[c + 45] = g;
            buffer[c + 46] = b;

            if (isBt)
                StampBtCrc(buffer);

            return len;
        }

        public static byte[] BuildDualSenseOutputPacket(
            DetectedDeviceInfo info,
            ref byte btSeq,
            byte leftRumble,
            byte rightRumble,
            byte r,
            byte g,
            byte b,
            byte playerLedMask,
            AdaptiveTriggerMode leftMode,
            byte leftStrength,
            AdaptiveTriggerMode rightMode,
            byte rightStrength,
            out bool isBt)
        {
            isBt = (info.Transport == ConnectionTransport.Bluetooth);
            int len = isBt ? Math.Max(78, info.OutputReportLength) : Math.Max(48, info.OutputReportLength);
            byte[] pkt = new byte[len];
            FillDualSenseOutputPacket(
                info, pkt, ref btSeq, leftRumble, rightRumble, r, g, b, playerLedMask,
                leftMode, leftStrength, rightMode, rightStrength, out isBt);
            return pkt;
        }

        public static byte[] BuildSpeakerModePacket(
            DetectedDeviceInfo info,
            ref byte btSeq,
            bool enableSpeaker,
            byte ledR,
            byte ledG,
            byte ledB,
            byte playerLedMask,
            out bool isBt)
        {
            isBt = (info.Transport == ConnectionTransport.Bluetooth);
            if (info.Kind == ControllerKind.DualShock4)
            {
                int len = isBt ? Math.Max(78, info.OutputReportLength) : Math.Max(32, info.OutputReportLength);
                byte[] pkt = new byte[len];
                if (isBt)
                {
                    pkt[0] = 0x11; pkt[1] = 0xC0; pkt[2] = 0x20;
                    pkt[8] = ledR; pkt[9] = ledG; pkt[10] = ledB;
                }
                else
                {
                    pkt[0] = 0x05;
                    pkt[6] = ledR; pkt[7] = ledG; pkt[8] = ledB;
                }
                SonyProtocolParsers.ApplySpeakerRoutingToDualShock4(pkt, isBt, enableSpeaker);
                if (isBt) StampBtCrc(pkt);
                return pkt;
            }
            else
            {
                int len = isBt ? Math.Max(78, info.OutputReportLength) : Math.Max(48, info.OutputReportLength);
                byte[] pkt = new byte[len];
                int c;
                if (isBt)
                {
                    pkt[0] = 0x31;
                    pkt[1] = (byte)(((btSeq++ & 0x0F) << 4) | 0x02);
                    pkt[2] = 0x10;
                    c = 3;
                }
                else
                {
                    pkt[0] = 0x02;
                    c = 1;
                }
                pkt[c + 0] = 0x03;
                pkt[c + 1] = 0x14;
                pkt[c + 38] = 0x02;
                pkt[c + 41] = 0x02;
                pkt[c + 43] = playerLedMask;
                pkt[c + 44] = ledR; pkt[c + 45] = ledG; pkt[c + 46] = ledB;
                SonyProtocolParsers.ApplySpeakerRoutingToDualSense(pkt, c, enableSpeaker);
                if (isBt) StampBtCrc(pkt);
                return pkt;
            }
        }

        private static void StampBtCrc(byte[] pkt)
        {
            uint crc = SonyProtocolParsers.ComputeBtCrc32(0xA2, pkt, 74);
            pkt[74] = (byte)(crc & 0xFF);
            pkt[75] = (byte)((crc >> 8) & 0xFF);
            pkt[76] = (byte)((crc >> 16) & 0xFF);
            pkt[77] = (byte)((crc >> 24) & 0xFF);
        }

        private static string ReadAscii(byte[] buf, int offset, int maxLen)
        {
            if (offset + maxLen > buf.Length) return "";
            int end = offset;
            while (end < offset + maxLen && buf[end] >= 0x20 && buf[end] <= 0x7E)
                end++;
            if (end == offset) return "";
            return Encoding.ASCII.GetString(buf, offset, end - offset).Trim();
        }

        private static string FormatMacLE(byte[] buf, int offset)
        {
            if (offset + 5 >= buf.Length) return "--";
            return string.Format("{0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2}",
                buf[offset + 5], buf[offset + 4], buf[offset + 3],
                buf[offset + 2], buf[offset + 1], buf[offset + 0]);
        }
    }
}

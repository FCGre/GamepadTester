using System;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Stateless HID protocol decoders and output packet encoders for Sony DualShock 4,
    /// Sony DualSense / Edge, and Nintendo Switch Pro controllers.
    /// </summary>
    public static class SonyProtocolParsers
    {
        private static readonly uint[] Crc32Table = BuildCrc32Table();

        private static float NormAxis(byte v)
        {
            float f = (v - 127.5f) / 127.5f;
            if (f < -1.0f) return -1.0f;
            if (f > 1.0f) return 1.0f;
            return f;
        }

        private static float Clamp1(float v)
        {
            return v < -1f ? -1f : (v > 1f ? 1f : v);
        }

        private static void ParseDPadHat(byte hat, ref ButtonStates btn)
        {
            byte d = (byte)(hat & 0x0F);
            btn.DPadUp = (d == 0 || d == 1 || d == 7);
            btn.DPadRight = (d == 1 || d == 2 || d == 3);
            btn.DPadDown = (d == 3 || d == 4 || d == 5);
            btn.DPadLeft = (d == 5 || d == 6 || d == 7);
        }

        private static void ParseTouchPoint(byte[] data, int offset, out TouchPointState tp)
        {
            tp = new TouchPointState();
            if (offset + 3 >= data.Length)
                return;

            byte contact = data[offset];
            tp.Active = (contact & 0x80) == 0;
            tp.TrackingId = contact & 0x7F;
            tp.X = data[offset + 1] | ((data[offset + 2] & 0x0F) << 8);
            tp.Y = ((data[offset + 2] & 0xF0) >> 4) | (data[offset + 3] << 4);
        }

        public static void ParseDualShock4(byte[] data, int len, ControllerSnapshot s)
        {
            if (data == null || s == null || len < 1) return;
            byte reportId = data[0];
            if (reportId == 0x01 && len < 64)
            {
                if (len < 10) return;
                s.RawLX = data[1]; s.RawLY = data[2];
                s.RawRX = data[3]; s.RawRY = data[4];
                s.LeftStickX = NormAxis(s.RawLX);
                s.LeftStickY = NormAxis(s.RawLY);
                s.RightStickX = NormAxis(s.RawRX);
                s.RightStickY = NormAxis(s.RawRY);

                ParseDPadHat(data[5], ref s.Buttons);
                s.Buttons.Square = (data[5] & 0x10) != 0;
                s.Buttons.Cross = (data[5] & 0x20) != 0;
                s.Buttons.Circle = (data[5] & 0x40) != 0;
                s.Buttons.Triangle = (data[5] & 0x80) != 0;

                s.Buttons.L1 = (data[6] & 0x01) != 0;
                s.Buttons.R1 = (data[6] & 0x02) != 0;
                s.Buttons.L2Digital = (data[6] & 0x04) != 0;
                s.Buttons.R2Digital = (data[6] & 0x08) != 0;
                s.Buttons.Share = (data[6] & 0x10) != 0;
                s.Buttons.Options = (data[6] & 0x20) != 0;
                s.Buttons.L3 = (data[6] & 0x40) != 0;
                s.Buttons.R3 = (data[6] & 0x80) != 0;

                s.Buttons.PS = (data[7] & 0x01) != 0;
                s.Buttons.TouchpadClick = (data[7] & 0x02) != 0;
                s.RawL2 = data[8];
                s.RawR2 = data[9];
                s.L2 = s.RawL2 / 255.0f;
                s.R2 = s.RawR2 / 255.0f;
                return;
            }

            int baseOff = (reportId == 0x11) ? 3 : 1;
            if (len < baseOff + 42)
                return;

            s.RawLX = data[baseOff + 0];
            s.RawLY = data[baseOff + 1];
            s.RawRX = data[baseOff + 2];
            s.RawRY = data[baseOff + 3];
            s.LeftStickX = NormAxis(s.RawLX);
            s.LeftStickY = NormAxis(s.RawLY);
            s.RightStickX = NormAxis(s.RawRX);
            s.RightStickY = NormAxis(s.RawRY);

            byte b0 = data[baseOff + 4];
            byte b1 = data[baseOff + 5];
            byte b2 = data[baseOff + 6];
            ParseDPadHat(b0, ref s.Buttons);
            s.Buttons.Square = (b0 & 0x10) != 0;
            s.Buttons.Cross = (b0 & 0x20) != 0;
            s.Buttons.Circle = (b0 & 0x40) != 0;
            s.Buttons.Triangle = (b0 & 0x80) != 0;

            s.Buttons.L1 = (b1 & 0x01) != 0;
            s.Buttons.R1 = (b1 & 0x02) != 0;
            s.Buttons.L2Digital = (b1 & 0x04) != 0;
            s.Buttons.R2Digital = (b1 & 0x08) != 0;
            s.Buttons.Share = (b1 & 0x10) != 0;
            s.Buttons.Options = (b1 & 0x20) != 0;
            s.Buttons.L3 = (b1 & 0x40) != 0;
            s.Buttons.R3 = (b1 & 0x80) != 0;

            s.Buttons.PS = (b2 & 0x01) != 0;
            s.Buttons.TouchpadClick = (b2 & 0x02) != 0;

            s.RawL2 = data[baseOff + 7];
            s.RawR2 = data[baseOff + 8];
            s.L2 = s.RawL2 / 255.0f;
            s.R2 = s.RawR2 / 255.0f;

            s.GyroX = BitConverter.ToInt16(data, baseOff + 12);
            s.GyroY = BitConverter.ToInt16(data, baseOff + 14);
            s.GyroZ = BitConverter.ToInt16(data, baseOff + 16);
            s.AccelX = BitConverter.ToInt16(data, baseOff + 18);
            s.AccelY = BitConverter.ToInt16(data, baseOff + 20);
            s.AccelZ = BitConverter.ToInt16(data, baseOff + 22);

            byte bat = data[baseOff + 29];
            int level = bat & 0x0F;
            bool cable = (bat & 0x10) != 0;
            s.IsCharging = cable && level <= 10;
            s.IsBatteryFull = cable && level >= 11;
            int pct = cable ? Math.Min(level * 10, 100) : Math.Min(level * 10 + 5, 100);
            if (level == 0 && !cable) pct = 5;
            s.BatteryPercent = pct;

            ParseTouchPoint(data, baseOff + 34, out s.Touch1);
            ParseTouchPoint(data, baseOff + 38, out s.Touch2);
        }

        public static void ParseDualSense(byte[] data, int len, ControllerSnapshot s)
        {
            if (data == null || s == null || len < 1) return;
            byte reportId = data[0];
            if (reportId == 0x01 && len < 64)
            {
                if (len < 10) return;
                s.RawLX = data[1]; s.RawLY = data[2];
                s.RawRX = data[3]; s.RawRY = data[4];
                s.LeftStickX = NormAxis(s.RawLX);
                s.LeftStickY = NormAxis(s.RawLY);
                s.RightStickX = NormAxis(s.RawRX);
                s.RightStickY = NormAxis(s.RawRY);

                ParseDPadHat(data[5], ref s.Buttons);
                s.Buttons.Square = (data[5] & 0x10) != 0;
                s.Buttons.Cross = (data[5] & 0x20) != 0;
                s.Buttons.Circle = (data[5] & 0x40) != 0;
                s.Buttons.Triangle = (data[5] & 0x80) != 0;

                s.Buttons.L1 = (data[6] & 0x01) != 0;
                s.Buttons.R1 = (data[6] & 0x02) != 0;
                s.Buttons.L2Digital = (data[6] & 0x04) != 0;
                s.Buttons.R2Digital = (data[6] & 0x08) != 0;
                s.Buttons.Share = (data[6] & 0x10) != 0;
                s.Buttons.Options = (data[6] & 0x20) != 0;
                s.Buttons.L3 = (data[6] & 0x40) != 0;
                s.Buttons.R3 = (data[6] & 0x80) != 0;

                s.Buttons.PS = (data[7] & 0x01) != 0;
                s.Buttons.TouchpadClick = (data[7] & 0x02) != 0;
                s.Buttons.Mute = (data[7] & 0x04) != 0;

                s.RawL2 = data[8];
                s.RawR2 = data[9];
                s.L2 = s.RawL2 / 255.0f;
                s.R2 = s.RawR2 / 255.0f;
                return;
            }

            int baseOff = (reportId == 0x31) ? 2 : 1;
            if (len < baseOff + 53)
                return;

            s.RawLX = data[baseOff + 0];
            s.RawLY = data[baseOff + 1];
            s.RawRX = data[baseOff + 2];
            s.RawRY = data[baseOff + 3];
            s.LeftStickX = NormAxis(s.RawLX);
            s.LeftStickY = NormAxis(s.RawLY);
            s.RightStickX = NormAxis(s.RawRX);
            s.RightStickY = NormAxis(s.RawRY);

            s.RawL2 = data[baseOff + 4];
            s.RawR2 = data[baseOff + 5];
            s.L2 = s.RawL2 / 255.0f;
            s.R2 = s.RawR2 / 255.0f;

            byte b0 = data[baseOff + 7];
            byte b1 = data[baseOff + 8];
            byte b2 = data[baseOff + 9];
            ParseDPadHat(b0, ref s.Buttons);
            s.Buttons.Square = (b0 & 0x10) != 0;
            s.Buttons.Cross = (b0 & 0x20) != 0;
            s.Buttons.Circle = (b0 & 0x40) != 0;
            s.Buttons.Triangle = (b0 & 0x80) != 0;

            s.Buttons.L1 = (b1 & 0x01) != 0;
            s.Buttons.R1 = (b1 & 0x02) != 0;
            s.Buttons.L2Digital = (b1 & 0x04) != 0;
            s.Buttons.R2Digital = (b1 & 0x08) != 0;
            s.Buttons.Share = (b1 & 0x10) != 0;
            s.Buttons.Options = (b1 & 0x20) != 0;
            s.Buttons.L3 = (b1 & 0x40) != 0;
            s.Buttons.R3 = (b1 & 0x80) != 0;

            s.Buttons.PS = (b2 & 0x01) != 0;
            s.Buttons.TouchpadClick = (b2 & 0x02) != 0;
            s.Buttons.Mute = (b2 & 0x04) != 0;
            s.Buttons.FnLeft = (b2 & 0x10) != 0;
            s.Buttons.FnRight = (b2 & 0x20) != 0;
            s.Buttons.PaddleLeft = (b2 & 0x40) != 0;
            s.Buttons.PaddleRight = (b2 & 0x80) != 0;

            s.GyroX = BitConverter.ToInt16(data, baseOff + 15);
            s.GyroY = BitConverter.ToInt16(data, baseOff + 17);
            s.GyroZ = BitConverter.ToInt16(data, baseOff + 19);
            s.AccelX = BitConverter.ToInt16(data, baseOff + 21);
            s.AccelY = BitConverter.ToInt16(data, baseOff + 23);
            s.AccelZ = BitConverter.ToInt16(data, baseOff + 25);

            ParseTouchPoint(data, baseOff + 32, out s.Touch1);
            ParseTouchPoint(data, baseOff + 36, out s.Touch2);

            byte bat = data[baseOff + 52];
            int level = bat & 0x0F;
            int status = (bat & 0xF0) >> 4;
            s.IsCharging = (status == 1);
            s.IsBatteryFull = (status == 2);
            s.BatteryPercent = status == 2 ? 100 : Math.Min(level * 10 + 5, 100);
        }

        public static void ParseSwitchProPacket(
            byte[] data,
            int len,
            ControllerSnapshot s,
            ref bool switchCenterInit,
            ref int swCenterLX,
            ref int swCenterLY,
            ref int swCenterRX,
            ref int swCenterRY)
        {
            if (data == null || s == null || len < 12) return;
            byte rep = data[0];
            if (rep == 0x3F)
            {
                byte b0 = data[1], b1 = data[2], hat = data[3];
                s.Buttons.Cross = (b0 & 0x01) != 0;
                s.Buttons.Circle = (b0 & 0x02) != 0;
                s.Buttons.Square = (b0 & 0x04) != 0;
                s.Buttons.Triangle = (b0 & 0x08) != 0;
                s.Buttons.L1 = (b0 & 0x10) != 0;
                s.Buttons.R1 = (b0 & 0x20) != 0;
                s.Buttons.L2Digital = (b0 & 0x40) != 0;
                s.Buttons.R2Digital = (b0 & 0x80) != 0;
                s.Buttons.Share = (b1 & 0x01) != 0;
                s.Buttons.Options = (b1 & 0x02) != 0;
                s.Buttons.L3 = (b1 & 0x04) != 0;
                s.Buttons.R3 = (b1 & 0x08) != 0;
                s.Buttons.PS = (b1 & 0x10) != 0;
                s.Buttons.TouchpadClick = (b1 & 0x20) != 0;
                ParseDPadHat(hat, ref s.Buttons);
                s.L2 = s.Buttons.L2Digital ? 1f : 0f;
                s.R2 = s.Buttons.R2Digital ? 1f : 0f;
                s.RawL2 = (byte)(s.L2 * 255);
                s.RawR2 = (byte)(s.R2 * 255);
                s.LeftStickX = (BitConverter.ToUInt16(data, 4) - 32767.5f) / 32767.5f;
                s.LeftStickY = (BitConverter.ToUInt16(data, 6) - 32767.5f) / 32767.5f;
                s.RightStickX = (BitConverter.ToUInt16(data, 8) - 32767.5f) / 32767.5f;
                s.RightStickY = (BitConverter.ToUInt16(data, 10) - 32767.5f) / 32767.5f;
                return;
            }

            if ((rep == 0x30 || rep == 0x21) && len >= 25)
            {
                byte batConn = data[2];
                int batLevel = (batConn & 0xF0) >> 4;
                s.IsCharging = (batConn & 0x01) != 0;
                s.BatteryPercent = batLevel >= 8 ? 100 : batLevel >= 6 ? 75 : batLevel >= 4 ? 50 : batLevel >= 2 ? 25 : 10;

                byte rBtn = data[3], mBtn = data[4], lBtn = data[5];
                s.Buttons.Triangle = (rBtn & 0x02) != 0;
                s.Buttons.Square = (rBtn & 0x01) != 0;
                s.Buttons.Circle = (rBtn & 0x08) != 0;
                s.Buttons.Cross = (rBtn & 0x04) != 0;
                s.Buttons.R1 = (rBtn & 0x40) != 0;
                s.Buttons.R2Digital = (rBtn & 0x80) != 0;

                s.Buttons.Share = (mBtn & 0x01) != 0;
                s.Buttons.Options = (mBtn & 0x02) != 0;
                s.Buttons.R3 = (mBtn & 0x04) != 0;
                s.Buttons.L3 = (mBtn & 0x08) != 0;
                s.Buttons.PS = (mBtn & 0x10) != 0;
                s.Buttons.TouchpadClick = (mBtn & 0x20) != 0;

                s.Buttons.DPadDown = (lBtn & 0x01) != 0;
                s.Buttons.DPadUp = (lBtn & 0x02) != 0;
                s.Buttons.DPadRight = (lBtn & 0x04) != 0;
                s.Buttons.DPadLeft = (lBtn & 0x08) != 0;
                s.Buttons.L1 = (lBtn & 0x40) != 0;
                s.Buttons.L2Digital = (lBtn & 0x80) != 0;

                s.L2 = s.Buttons.L2Digital ? 1f : 0f;
                s.R2 = s.Buttons.R2Digital ? 1f : 0f;
                s.RawL2 = (byte)(s.L2 * 255);
                s.RawR2 = (byte)(s.R2 * 255);

                int lx = data[6] | ((data[7] & 0x0F) << 8);
                int ly = (data[7] >> 4) | (data[8] << 4);
                int rx = data[9] | ((data[10] & 0x0F) << 8);
                int ry = (data[10] >> 4) | (data[11] << 4);

                if (!switchCenterInit)
                {
                    switchCenterInit = true;
                    swCenterLX = lx; swCenterLY = ly;
                    swCenterRX = rx; swCenterRY = ry;
                }

                s.LeftStickX = Clamp1((lx - swCenterLX) / 1450f);
                s.LeftStickY = Clamp1(-((ly - swCenterLY) / 1450f));
                s.RightStickX = Clamp1((rx - swCenterRX) / 1450f);
                s.RightStickY = Clamp1(-((ry - swCenterRY) / 1450f));

                s.RawLX = (byte)((s.LeftStickX + 1f) * 127.5f);
                s.RawLY = (byte)((s.LeftStickY + 1f) * 127.5f);
                s.RawRX = (byte)((s.RightStickX + 1f) * 127.5f);
                s.RawRY = (byte)((s.RightStickY + 1f) * 127.5f);

                s.AccelX = BitConverter.ToInt16(data, 13);
                s.AccelY = BitConverter.ToInt16(data, 15);
                s.AccelZ = BitConverter.ToInt16(data, 17);
                s.GyroX = BitConverter.ToInt16(data, 19);
                s.GyroY = BitConverter.ToInt16(data, 21);
                s.GyroZ = BitConverter.ToInt16(data, 23);
            }
        }

        public static void ApplySpeakerRoutingToDualShock4(byte[] pkt, bool isBluetooth, bool enableSpeaker)
        {
            if (pkt == null) return;
            int flagIdx = isBluetooth ? 3 : 1;
            int volBase = isBluetooth ? 21 : 19;
            if (pkt.Length <= volBase + 3) return;

            pkt[flagIdx] = 0xB7;
            if (enableSpeaker)
            {
                pkt[volBase + 0] = 0x00;
                pkt[volBase + 1] = 0x00;
                pkt[volBase + 3] = 0x4E;
            }
            else
            {
                pkt[volBase + 0] = 0x45;
                pkt[volBase + 1] = 0x45;
                pkt[volBase + 3] = 0x00;
            }
        }

        public static void ApplySpeakerRoutingToDualSense(byte[] pkt, int commonOffset, bool enableSpeaker)
        {
            if (pkt == null || pkt.Length <= commonOffset + 8) return;
            pkt[commonOffset + 0] |= 0xB0;
            if (enableSpeaker)
            {
                pkt[commonOffset + 4] = 0x00;
                pkt[commonOffset + 5] = 0x62;
                pkt[commonOffset + 7] = 0x30;
            }
            else
            {
                pkt[commonOffset + 4] = 0x58;
                pkt[commonOffset + 5] = 0x00;
                pkt[commonOffset + 7] = 0x00;
            }
        }

        public static void FillTriggerBlock(byte[] pkt, int offset, AdaptiveTriggerMode mode, byte strength)
        {
            byte s = Math.Max((byte)1, Math.Min((byte)8, strength));
            switch (mode)
            {
                case AdaptiveTriggerMode.Off:
                    pkt[offset + 0] = 0x05;
                    break;
                case AdaptiveTriggerMode.Feedback:
                    pkt[offset + 0] = 0x21;
                    pkt[offset + 1] = 0xF0;
                    pkt[offset + 2] = 0x03;
                    pkt[offset + 3] = (byte)(s & 0x07);
                    pkt[offset + 4] = (byte)(s & 0x07);
                    pkt[offset + 5] = (byte)(s & 0x07);
                    pkt[offset + 6] = (byte)(s & 0x07);
                    break;
                case AdaptiveTriggerMode.Weapon:
                    pkt[offset + 0] = 0x25;
                    pkt[offset + 1] = 0x84;
                    pkt[offset + 2] = 0x01;
                    pkt[offset + 3] = (byte)(Math.Min(7, (int)s) & 0x07);
                    break;
                case AdaptiveTriggerMode.Bow:
                    pkt[offset + 0] = 0x22;
                    pkt[offset + 1] = 0x42;
                    pkt[offset + 2] = 0x01;
                    byte bowForce = (byte)Math.Min(7, Math.Max(1, (int)s - 1));
                    pkt[offset + 3] = (byte)(bowForce | (bowForce << 3));
                    break;
                case AdaptiveTriggerMode.Vibration:
                    pkt[offset + 0] = 0x26;
                    pkt[offset + 1] = 0xFC;
                    pkt[offset + 2] = 0x03;
                    pkt[offset + 3] = (byte)(s & 0x07);
                    pkt[offset + 4] = (byte)(s & 0x07);
                    pkt[offset + 5] = 28;
                    break;
                case AdaptiveTriggerMode.MachineGun:
                    pkt[offset + 0] = 0x27;
                    pkt[offset + 1] = 0xFC;
                    pkt[offset + 2] = 0x03;
                    byte minF = (byte)Math.Max(1, s / 2);
                    byte maxF = (byte)Math.Min(7, (int)s);
                    pkt[offset + 3] = (byte)((minF << 3) | maxF);
                    pkt[offset + 4] = 14;
                    break;
            }
        }

        private static uint[] BuildCrc32Table()
        {
            uint[] table = new uint[256];
            const uint poly = 0xEDB88320u;
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int j = 0; j < 8; j++)
                    c = ((c & 1) != 0) ? (poly ^ (c >> 1)) : (c >> 1);
                table[i] = c;
            }
            return table;
        }

        public static uint ComputeBtCrc32(byte seedByte, byte[] data, int length)
        {
            uint crc = 0xFFFFFFFFu;
            crc = Crc32Table[(crc ^ seedByte) & 0xFF] ^ (crc >> 8);
            for (int i = 0; i < length; i++)
                crc = Crc32Table[(crc ^ data[i]) & 0xFF] ^ (crc >> 8);
            return ~crc;
        }
    }
}

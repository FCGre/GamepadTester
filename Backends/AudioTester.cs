using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GamepadTesterOffline.Backends
{
    public sealed class AudioDeviceItem
    {
        public uint DeviceId;
        public string Name;
        public bool IsControllerAudio;

        public override string ToString()
        {
            return IsControllerAudio ? ("[Controller] " + Name) : Name;
        }
    }

    public sealed class AudioTester : IDisposable
    {
        private IntPtr _hWaveIn = IntPtr.Zero;
        private IntPtr _micEvent = IntPtr.Zero;
        private Thread _micThread;
        private volatile bool _micRunning;
        private float _micPeak;
        private readonly object _micLock = new object();

        public bool IsMicActive { get { return _micRunning; } }

        public float GetMicPeak()
        {
            lock (_micLock) return _micPeak;
        }

        public static List<AudioDeviceItem> GetInputDevices()
        {
            var list = new List<AudioDeviceItem>();
            List<string> fullNames = CoreAudioBridge.GetActiveFriendlyNames(true);
            uint count = NativeMethods.waveInGetNumDevs();
            for (uint i = 0; i < count; i++)
            {
                NativeMethods.WAVEINCAPS caps;
                if (NativeMethods.waveInGetDevCaps(i, out caps, (uint)Marshal.SizeOf(typeof(NativeMethods.WAVEINCAPS))) == 0)
                {
                    string name = (caps.szPname ?? "").Trim();
                    name = CoreAudioBridge.ResolveFullName(name, fullNames);
                    if (string.IsNullOrEmpty(name)) name = "Microphone #" + (i + 1);
                    list.Add(new AudioDeviceItem
                    {
                        DeviceId = i,
                        Name = name,
                        IsControllerAudio = IsSonyAudioName(name)
                    });
                }
            }
            return list;
        }

        public static List<AudioDeviceItem> GetOutputDevices()
        {
            var list = new List<AudioDeviceItem>();
            List<string> fullNames = CoreAudioBridge.GetActiveFriendlyNames(false);
            uint count = NativeMethods.waveOutGetNumDevs();
            for (uint i = 0; i < count; i++)
            {
                NativeMethods.WAVEOUTCAPS caps;
                if (NativeMethods.waveOutGetDevCaps(i, out caps, (uint)Marshal.SizeOf(typeof(NativeMethods.WAVEOUTCAPS))) == 0)
                {
                    string name = (caps.szPname ?? "").Trim();
                    name = CoreAudioBridge.ResolveFullName(name, fullNames);
                    if (string.IsNullOrEmpty(name)) name = "Speaker #" + (i + 1);
                    list.Add(new AudioDeviceItem
                    {
                        DeviceId = i,
                        Name = name,
                        IsControllerAudio = IsSonyAudioName(name)
                    });
                }
            }
            return list;
        }

        private static bool IsSonyAudioName(string name)
        {
            return name.IndexOf("Wireless Controller", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("DualSense", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("DualShock", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Sony Interactive", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("Controller Speaker", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("PS5", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("PS4", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static float ComputePcmPeak(byte[] pcm16, int byteLength)
        {
            if (pcm16 == null || byteLength < 2)
                return 0f;
            int limit = Math.Min(pcm16.Length, byteLength);
            int maxAbs = 0;
            for (int i = 0; i + 1 < limit; i += 2)
            {
                short sample = (short)(pcm16[i] | (pcm16[i + 1] << 8));
                int abs = sample == short.MinValue ? 32767 : Math.Abs((int)sample);
                if (abs > maxAbs) maxAbs = abs;
            }
            return Math.Min(1f, maxAbs / 24000f);
        }

        public bool StartMicMonitor(uint deviceId)
        {
            StopMicMonitor();

            var fmt = new NativeMethods.WAVEFORMATEX
            {
                wFormatTag = NativeMethods.WAVE_FORMAT_PCM,
                nChannels = 1,
                nSamplesPerSec = 16000,
                wBitsPerSample = 16,
                nBlockAlign = 2,
                nAvgBytesPerSec = 32000,
                cbSize = 0
            };

            _micEvent = NativeMethods.CreateEvent(IntPtr.Zero, false, false, null);
            uint openFlags = _micEvent != IntPtr.Zero ? NativeMethods.CALLBACK_EVENT : 0u;
            if (NativeMethods.waveInOpen(out _hWaveIn, deviceId, ref fmt, _micEvent, IntPtr.Zero, openFlags) != 0)
            {
                _hWaveIn = IntPtr.Zero;
                if (_micEvent != IntPtr.Zero)
                {
                    NativeMethods.CloseHandle(_micEvent);
                    _micEvent = IntPtr.Zero;
                }
                return false;
            }

            _micRunning = true;
            _micThread = new Thread(MicLoop) { IsBackground = true, Name = "MicMonitor" };
            _micThread.Start();
            return true;
        }

        private void MicLoop()
        {
            const int bufCount = 2;
            const int bufBytes = 1600; // 50ms @ 16kHz 16-bit mono
            int hdrSize = Marshal.SizeOf(typeof(NativeMethods.WAVEHDR));
            int flagsOff = Marshal.OffsetOf(typeof(NativeMethods.WAVEHDR), "dwFlags").ToInt32();
            int bytesRecOff = Marshal.OffsetOf(typeof(NativeMethods.WAVEHDR), "dwBytesRecorded").ToInt32();

            IntPtr[] dataPtrs = new IntPtr[bufCount];
            IntPtr[] hdrPtrs = new IntPtr[bufCount];
            bool[] prepared = new bool[bufCount];
            byte[] managed = new byte[bufBytes];

            try
            {
                for (int i = 0; i < bufCount; i++)
                {
                    dataPtrs[i] = Marshal.AllocHGlobal(bufBytes);
                    hdrPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                    var hdr = new NativeMethods.WAVEHDR { lpData = dataPtrs[i], dwBufferLength = bufBytes };
                    Marshal.StructureToPtr(hdr, hdrPtrs[i], false);
                    if (NativeMethods.waveInPrepareHeader(_hWaveIn, hdrPtrs[i], (uint)hdrSize) != 0)
                        return;
                    prepared[i] = true;
                    if (NativeMethods.waveInAddBuffer(_hWaveIn, hdrPtrs[i], (uint)hdrSize) != 0)
                        return;
                }

                if (NativeMethods.waveInStart(_hWaveIn) != 0)
                    return;

                int idx = 0;
                while (_micRunning && _hWaveIn != IntPtr.Zero)
                {
                    if (_micEvent != IntPtr.Zero)
                        NativeMethods.WaitForSingleObject(_micEvent, 80);
                    else
                        Thread.Sleep(15);

                    for (int probe = 0; probe < bufCount && _micRunning; probe++)
                    {
                        int curIdx = (idx + probe) % bufCount;
                        uint flags = (uint)Marshal.ReadInt32(hdrPtrs[curIdx], flagsOff);
                        if ((flags & NativeMethods.WHDR_DONE) == 0)
                            continue;

                        int recorded = Math.Min(bufBytes, Marshal.ReadInt32(hdrPtrs[curIdx], bytesRecOff));
                        if (recorded >= 2)
                        {
                            Marshal.Copy(dataPtrs[curIdx], managed, 0, recorded);
                            float level = ComputePcmPeak(managed, recorded);
                            lock (_micLock)
                                _micPeak = _micPeak * 0.55f + level * 0.45f;
                        }

                        // Clear WHDR_DONE & re-queue immediately without Unprepare/Prepare gap
                        Marshal.WriteInt32(hdrPtrs[curIdx], bytesRecOff, 0);
                        Marshal.WriteInt32(hdrPtrs[curIdx], flagsOff, (int)(flags & ~NativeMethods.WHDR_DONE));
                        if (_micRunning && NativeMethods.waveInAddBuffer(_hWaveIn, hdrPtrs[curIdx], (uint)hdrSize) != 0)
                            return;

                        idx = (curIdx + 1) % bufCount;
                    }
                }
            }
            catch { }
            finally
            {
                for (int i = 0; i < bufCount; i++)
                {
                    if (prepared[i] && _hWaveIn != IntPtr.Zero)
                    {
                        try { NativeMethods.waveInUnprepareHeader(_hWaveIn, hdrPtrs[i], (uint)hdrSize); } catch { }
                    }
                    if (hdrPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(hdrPtrs[i]);
                    if (dataPtrs[i] != IntPtr.Zero) Marshal.FreeHGlobal(dataPtrs[i]);
                }
                lock (_micLock) _micPeak = 0f;
            }
        }

        public void StopMicMonitor()
        {
            _micRunning = false;
            try
            {
                if (_hWaveIn != IntPtr.Zero)
                {
                    NativeMethods.waveInReset(_hWaveIn);
                    NativeMethods.waveInStop(_hWaveIn);
                }
            }
            catch { }

            try
            {
                if (_micThread != null && _micThread.IsAlive)
                    _micThread.Join(250);
            }
            catch { }

            try
            {
                if (_hWaveIn != IntPtr.Zero)
                {
                    NativeMethods.waveInClose(_hWaveIn);
                    _hWaveIn = IntPtr.Zero;
                }
            }
            catch { }
            try
            {
                if (_micEvent != IntPtr.Zero)
                {
                    NativeMethods.CloseHandle(_micEvent);
                    _micEvent = IntPtr.Zero;
                }
            }
            catch { }
            lock (_micLock) _micPeak = 0f;
        }

        public static uint? FindControllerOutputDeviceId()
        {
            var outs = GetOutputDevices();
            for (int i = 0; i < outs.Count; i++)
            {
                if (outs[i].IsControllerAudio)
                    return outs[i].DeviceId;
            }
            return null;
        }

        public static byte[] BuildSpeakerChimePcm(out int sampleRate)
        {
            // 48kHz 16-bit stereo ascending 3-note bell chime (C5-E5-G5, 1.05s) optimal for DualSense/DS4 mono speakers
            sampleRate = 48000;
            int totalSamples = (int)(sampleRate * 1.05);
            byte[] pcm = new byte[totalSamples * 4];
            double[] freqs = { 523.25, 659.25, 783.99 };
            int noteLen = totalSamples / 3;

            for (int i = 0; i < totalSamples; i++)
            {
                int noteIdx = Math.Min(2, i / noteLen);
                int local = i - noteIdx * noteLen;
                double env = 1.0;
                if (local < 900) env = local / 900.0;
                else env = Math.Max(0.08, 1.0 - (double)local / noteLen * 0.72);

                double f = freqs[noteIdx];
                double wave = 0.78 * Math.Sin(2.0 * Math.PI * f * i / sampleRate)
                            + 0.22 * Math.Sin(2.0 * Math.PI * f * 2.0 * i / sampleRate);
                short val = (short)(wave * 17500.0 * env);
                int off = i * 4;
                pcm[off + 0] = (byte)(val & 0xFF);
                pcm[off + 1] = (byte)((val >> 8) & 0xFF);
                pcm[off + 2] = pcm[off + 0];
                pcm[off + 3] = pcm[off + 1];
            }
            return pcm;
        }

        public static void PlayControllerSpeakerTestAsync(uint deviceId, Action<bool> routeHidSpeaker, Action onDone)
        {
            Thread t = new Thread(delegate()
            {
                try
                {
                    if (routeHidSpeaker != null) routeHidSpeaker(true);
                    Thread.Sleep(140);
                    int sr;
                    byte[] pcm = BuildSpeakerChimePcm(out sr);
                    PlayPcmSync(deviceId, pcm, sr);
                }
                catch (Exception ex)
                {
                    AppLogger.Error("AudioTester.PlayControllerSpeakerTestAsync", ex);
                }
                finally
                {
                    try { if (routeHidSpeaker != null) routeHidSpeaker(false); } catch { }
                    try { if (onDone != null) onDone(); } catch { }
                }
            }) { IsBackground = true, Name = "CtrlSpeakerTest" };
            t.Start();
        }

        public static void PlayStereoTestToneAsync(uint deviceId)
        {
            Thread t = new Thread(delegate()
            {
                try { PlayStereoTestToneSync(deviceId); }
                catch { }
            }) { IsBackground = true };
            t.Start();
        }

        private static void PlayStereoTestToneSync(uint deviceId)
        {
            const int sampleRate = 44100;
            const int totalSamples = sampleRate; // 1.0 sec stereo (0.5s Left 440Hz, 0.5s Right 660Hz)
            byte[] pcm = new byte[totalSamples * 4];
            for (int i = 0; i < totalSamples; i++)
            {
                bool isLeft = i < totalSamples / 2;
                double freq = isLeft ? 440.0 : 660.0;
                double env = 1.0;
                int local = isLeft ? i : (i - totalSamples / 2);
                int half = totalSamples / 2;
                if (local < 1200) env = local / 1200.0;
                else if (local > half - 1200) env = (half - local) / 1200.0;

                short val = (short)(Math.Sin(2.0 * Math.PI * freq * i / sampleRate) * 14000.0 * env);
                short l = isLeft ? val : (short)0;
                short r = isLeft ? (short)0 : val;
                int off = i * 4;
                pcm[off + 0] = (byte)(l & 0xFF);
                pcm[off + 1] = (byte)((l >> 8) & 0xFF);
                pcm[off + 2] = (byte)(r & 0xFF);
                pcm[off + 3] = (byte)((r >> 8) & 0xFF);
            }

            PlayPcmSync(deviceId, pcm, sampleRate);
        }

        private static void PlayPcmSync(uint deviceId, byte[] pcm, int sampleRate)
        {
            var fmt = new NativeMethods.WAVEFORMATEX
            {
                wFormatTag = NativeMethods.WAVE_FORMAT_PCM,
                nChannels = 2,
                nSamplesPerSec = (uint)sampleRate,
                wBitsPerSample = 16,
                nBlockAlign = 4,
                nAvgBytesPerSec = (uint)(sampleRate * 4),
                cbSize = 0
            };

            IntPtr hOut;
            if (NativeMethods.waveOutOpen(out hOut, deviceId, ref fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                return;

            int hdrSize = Marshal.SizeOf(typeof(NativeMethods.WAVEHDR));
            IntPtr dataPtr = Marshal.AllocHGlobal(pcm.Length);
            IntPtr hdrPtr = Marshal.AllocHGlobal(hdrSize);
            try
            {
                Marshal.Copy(pcm, 0, dataPtr, pcm.Length);
                var hdr = new NativeMethods.WAVEHDR { lpData = dataPtr, dwBufferLength = (uint)pcm.Length };
                Marshal.StructureToPtr(hdr, hdrPtr, false);

                if (NativeMethods.waveOutPrepareHeader(hOut, hdrPtr, (uint)hdrSize) == 0)
                {
                    if (NativeMethods.waveOutWrite(hOut, hdrPtr, (uint)hdrSize) == 0)
                    {
                        for (int k = 0; k < 40; k++)
                        {
                            var cur = (NativeMethods.WAVEHDR)Marshal.PtrToStructure(hdrPtr, typeof(NativeMethods.WAVEHDR));
                            if ((cur.dwFlags & NativeMethods.WHDR_DONE) != 0) break;
                            Thread.Sleep(40);
                        }
                    }
                    NativeMethods.waveOutUnprepareHeader(hOut, hdrPtr, (uint)hdrSize);
                }
            }
            finally
            {
                NativeMethods.waveOutReset(hOut);
                NativeMethods.waveOutClose(hOut);
                Marshal.FreeHGlobal(hdrPtr);
                Marshal.FreeHGlobal(dataPtr);
            }
        }

        public void Dispose()
        {
            StopMicMonitor();
        }
    }
}

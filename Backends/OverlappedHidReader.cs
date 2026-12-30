using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using GamepadTesterOffline.Core;
using GamepadTesterOffline.Models;
using Microsoft.Win32.SafeHandles;

namespace GamepadTesterOffline.Backends
{
    /// <summary>
    /// Shared overlapped Win32 HID reader/writer engine with lock-protected polling interval ring,
    /// thread-safe chatter tracking, and reusable unmanaged buffers (zero per-packet alloc/free churn).
    /// </summary>
    internal sealed class OverlappedHidReader : IDisposable
    {
        private readonly object _iqLock = new object();
        private readonly double[] _intervalQueue = new double[128];
        private int _iqHead;
        private int _iqCount;
        private readonly ButtonChatterEngine _chatterEngine = new ButtonChatterEngine();
        private volatile bool _resetChatterPending;

        private readonly object _writeLock = new object();
        private IntPtr _writeEvent = IntPtr.Zero;
        private IntPtr _writeOvPtr = IntPtr.Zero;
        private IntPtr _writeBufPtr = IntPtr.Zero;
        private int _writeBufCap = 0;
        private int _writeFailCount = 0;

        public void PushInterval(double dtMs)
        {
            if (dtMs <= 0.05 || dtMs >= 500.0) return;
            lock (_iqLock)
            {
                _intervalQueue[_iqHead] = dtMs;
                _iqHead = (_iqHead + 1) % _intervalQueue.Length;
                if (_iqCount < _intervalQueue.Length) _iqCount++;
            }
        }

        public int DrainRecentIntervals(double[] dest)
        {
            if (dest == null || dest.Length == 0) return 0;
            lock (_iqLock)
            {
                if (_iqCount == 0) return 0;
                int n = Math.Min(_iqCount, dest.Length);
                int start = (_iqHead - n + _intervalQueue.Length) % _intervalQueue.Length;
                for (int i = 0; i < n; i++)
                    dest[i] = _intervalQueue[(start + i) % _intervalQueue.Length];
                _iqCount = 0;
                return n;
            }
        }

        public void RequestDiagnosticReset()
        {
            lock (_iqLock) { _iqCount = 0; }
            _resetChatterPending = true;
        }

        public void UpdateChatter(ControllerSnapshot target, long nowTicks)
        {
            if (_resetChatterPending)
            {
                _resetChatterPending = false;
                _chatterEngine.Reset();
                Array.Clear(target.HidButtonTested, 0, ButtonChatterEngine.ButtonCount);
                Array.Clear(target.HidButtonClicks, 0, ButtonChatterEngine.ButtonCount);
                Array.Clear(target.HidButtonChatters, 0, ButtonChatterEngine.ButtonCount);
                Array.Clear(target.HidButtonBounceMs, 0, ButtonChatterEngine.ButtonCount);
            }

            _chatterEngine.ProcessState(target.Buttons, target.RawL2, target.RawR2, nowTicks);
            Array.Copy(_chatterEngine.Tested, target.HidButtonTested, ButtonChatterEngine.ButtonCount);
            Array.Copy(_chatterEngine.Clicks, target.HidButtonClicks, ButtonChatterEngine.ButtonCount);
            Array.Copy(_chatterEngine.ChatterCount, target.HidButtonChatters, ButtonChatterEngine.ButtonCount);
            Array.Copy(_chatterEngine.LastBounceMs, target.HidButtonBounceMs, ButtonChatterEngine.ButtonCount);
        }

        public void RunReadLoop(
            SafeFileHandle handle,
            int minBufSize,
            double initialAvgMs,
            double emaWeight,
            Func<bool> isRunning,
            Action<byte[], int, long, double, long> onPacket,
            Action onConnectionLost,
            Action onExit)
        {
            int bufSize = Math.Max(64, minBufSize);
            byte[] buffer = new byte[bufSize];
            IntPtr readEvent = NativeMethods.CreateEvent(IntPtr.Zero, true, false, null);
            int ovSize = Marshal.SizeOf(typeof(NativeMethods.OVERLAPPED));
            IntPtr unmBuf = Marshal.AllocHGlobal(bufSize);
            IntPtr ovPtr = Marshal.AllocHGlobal(ovSize);
            bool ioPending = false;

            Stopwatch sw = Stopwatch.StartNew();
            long lastTicks = sw.ElapsedTicks;
            double avgIntervalMs = initialAvgMs;
            long packetCount = 0;

            try
            {
                while (isRunning() && handle != null && !handle.IsInvalid && !handle.IsClosed)
                {
                    int bytesRead = 0;
                    if (!ioPending)
                    {
                        var ov = new NativeMethods.OVERLAPPED { hEvent = readEvent };
                        Marshal.StructureToPtr(ov, ovPtr, false);
                        bool ok = NativeMethods.ReadFile(handle, unmBuf, bufSize, out bytesRead, ovPtr);
                        if (!ok)
                        {
                            int err = Marshal.GetLastWin32Error();
                            if (err != NativeMethods.ERROR_IO_PENDING)
                            {
                                if (onConnectionLost != null) onConnectionLost();
                                break;
                            }
                            ioPending = true;
                        }
                    }

                    if (ioPending)
                    {
                        uint wait = NativeMethods.WaitForSingleObject(readEvent, 150);
                        if (!isRunning()) break;
                        if (wait == NativeMethods.WAIT_TIMEOUT) continue;
                        if (wait != NativeMethods.WAIT_OBJECT_0) break;

                        ioPending = false;
                        if (!NativeMethods.GetOverlappedResult(handle, ovPtr, out bytesRead, false))
                        {
                            if (onConnectionLost != null) onConnectionLost();
                            break;
                        }
                    }

                    if (bytesRead <= 0) continue;
                    int copyLen = Math.Min(bytesRead, buffer.Length);
                    Marshal.Copy(unmBuf, buffer, 0, copyLen);

                    long nowTicks = sw.ElapsedTicks;
                    double dtMs = (nowTicks - lastTicks) * 1000.0 / Stopwatch.Frequency;
                    lastTicks = nowTicks;
                    if (dtMs > 0.05 && dtMs < 500.0)
                    {
                        avgIntervalMs = avgIntervalMs * (1.0 - emaWeight) + dtMs * emaWeight;
                        PushInterval(dtMs);
                    }
                    packetCount++;

                    onPacket(buffer, copyLen, packetCount, avgIntervalMs, nowTicks);
                }
            }
            catch
            {
                // Clean exit on unplug/shutdown
            }
            finally
            {
                if (ioPending && handle != null && !handle.IsInvalid && !handle.IsClosed)
                {
                    try
                    {
                        NativeMethods.CancelIoEx(handle, ovPtr);
                        int drained;
                        NativeMethods.GetOverlappedResult(handle, ovPtr, out drained, true);
                    }
                    catch { }
                }
                Marshal.FreeHGlobal(ovPtr);
                Marshal.FreeHGlobal(unmBuf);
                if (onExit != null) onExit();
                if (readEvent != IntPtr.Zero) NativeMethods.CloseHandle(readEvent);
            }
        }

        public bool WriteOutput(SafeFileHandle handle, byte[] pkt, bool preferHidSetOutput)
        {
            return WriteOutput(handle, pkt, pkt != null ? pkt.Length : 0, preferHidSetOutput);
        }

        public bool WriteOutput(SafeFileHandle handle, byte[] pkt, int pktLength, bool preferHidSetOutput)
        {
            if (handle == null || handle.IsInvalid || handle.IsClosed || pkt == null || pktLength <= 0 || pktLength > pkt.Length)
                return false;

            if (preferHidSetOutput && NativeMethods.HidD_SetOutputReport(handle, pkt, pktLength))
            {
                _writeFailCount = 0;
                return true;
            }

            lock (_writeLock)
            {
                if (_writeEvent == IntPtr.Zero)
                    _writeEvent = NativeMethods.CreateEvent(IntPtr.Zero, true, false, null);
                if (_writeOvPtr == IntPtr.Zero)
                    _writeOvPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeMethods.OVERLAPPED)));
                if (_writeBufCap < pktLength)
                {
                    if (_writeBufPtr != IntPtr.Zero) Marshal.FreeHGlobal(_writeBufPtr);
                    _writeBufPtr = Marshal.AllocHGlobal(pktLength);
                    _writeBufCap = pktLength;
                }

                bool ioPending = false;
                try
                {
                    Marshal.Copy(pkt, 0, _writeBufPtr, pktLength);
                    var ov = new NativeMethods.OVERLAPPED { hEvent = _writeEvent };
                    Marshal.StructureToPtr(ov, _writeOvPtr, false);

                    int written = 0;
                    bool ok = NativeMethods.WriteFile(handle, _writeBufPtr, pktLength, out written, _writeOvPtr);
                    if (!ok)
                    {
                        int err = Marshal.GetLastWin32Error();
                        if (err == NativeMethods.ERROR_IO_PENDING)
                        {
                            ioPending = true;
                            uint wait = NativeMethods.WaitForSingleObject(_writeEvent, 100);
                            if (wait == NativeMethods.WAIT_OBJECT_0)
                            {
                                ioPending = false;
                                if (NativeMethods.GetOverlappedResult(handle, _writeOvPtr, out written, false))
                                {
                                    _writeFailCount = 0;
                                    return true;
                                }
                            }
                            NoteWriteFailure(err);
                            return false;
                        }
                        if (NativeMethods.HidD_SetOutputReport(handle, pkt, pktLength))
                        {
                            _writeFailCount = 0;
                            return true;
                        }
                        NoteWriteFailure(err);
                        return false;
                    }
                    _writeFailCount = 0;
                    return true;
                }
                finally
                {
                    if (ioPending && !handle.IsInvalid && !handle.IsClosed)
                    {
                        try
                        {
                            NativeMethods.CancelIoEx(handle, _writeOvPtr);
                            int drained;
                            NativeMethods.GetOverlappedResult(handle, _writeOvPtr, out drained, true);
                        }
                        catch { }
                    }
                }
            }
        }

        private void NoteWriteFailure(int win32Err)
        {
            _writeFailCount++;
            if (_writeFailCount == 1 || (_writeFailCount % 25) == 0)
                AppLogger.Warn("Transient HID output write failure (count=" + _writeFailCount + ", err=" + win32Err + ")");
        }

        public void Dispose()
        {
            lock (_writeLock)
            {
                if (_writeOvPtr != IntPtr.Zero) { Marshal.FreeHGlobal(_writeOvPtr); _writeOvPtr = IntPtr.Zero; }
                if (_writeBufPtr != IntPtr.Zero) { Marshal.FreeHGlobal(_writeBufPtr); _writeBufPtr = IntPtr.Zero; _writeBufCap = 0; }
                if (_writeEvent != IntPtr.Zero) { NativeMethods.CloseHandle(_writeEvent); _writeEvent = IntPtr.Zero; }
            }
        }
    }
}

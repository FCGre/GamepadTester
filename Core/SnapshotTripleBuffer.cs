using System;
using System.Threading;
using GamepadTesterOffline.Models;

namespace GamepadTesterOffline.Core
{
    /// <summary>
    /// Wait-free single-producer single-consumer triple buffer for ControllerSnapshot.
    /// Eliminates lock contention and per-frame heap allocations at 1000Hz HID polling.
    /// </summary>
    public sealed class SnapshotTripleBuffer
    {
        private const int DirtyBit = 0x10;
        private const int IndexMask = 0x03;

        private readonly ControllerSnapshot[] _slots;
        private int _writeIdx = 0;
        private int _sharedState = 1;
        private int _readIdx = 2;

        public SnapshotTripleBuffer(ControllerSnapshot initial)
        {
            _slots = new[]
            {
                new ControllerSnapshot(),
                new ControllerSnapshot(),
                new ControllerSnapshot()
            };
            InitializeFrom(initial);
        }

        public void InitializeFrom(ControllerSnapshot template)
        {
            if (template == null) return;
            for (int i = 0; i < 3; i++)
                _slots[i].CopyFrom(template);
        }

        public void Publish(ControllerSnapshot writerState)
        {
            if (writerState == null) return;
            _slots[_writeIdx].CopyFrom(writerState);
            int prev = Interlocked.Exchange(ref _sharedState, _writeIdx | DirtyBit);
            _writeIdx = prev & IndexMask;
        }

        public ControllerSnapshot AcquireLatest()
        {
            int cur = Thread.VolatileRead(ref _sharedState);
            if ((cur & DirtyBit) != 0)
            {
                int taken = Interlocked.Exchange(ref _sharedState, _readIdx);
                _readIdx = taken & IndexMask;
            }
            return _slots[_readIdx];
        }
    }
}

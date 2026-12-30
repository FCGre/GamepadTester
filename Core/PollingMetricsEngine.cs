using System;

namespace GamepadTesterOffline.Core
{
    public sealed class PollingMetricsEngine
    {
        public const int Capacity = 100;

        private readonly double[] _intervals = new double[Capacity];
        private int _sampleCount;
        private int _writeIdx;

        public int DropCount { get; private set; }
        public double AvgHz { get; private set; }
        public double MinHz { get; private set; }
        public double MaxHz { get; private set; }
        public double JitterMs { get; private set; }
        public double StdDevMs { get; private set; }
        public int SampleCount { get { return _sampleCount; } }

        // Latency histogram percentages over active circular window
        public int PctUnder5ms { get; private set; }
        public int Pct5To10ms { get; private set; }
        public int Pct10To20ms { get; private set; }
        public int PctOver20ms { get; private set; }

        public void Reset()
        {
            _sampleCount = 0;
            _writeIdx = 0;
            DropCount = 0;
            AvgHz = 0;
            MinHz = 0;
            MaxHz = 0;
            JitterMs = 0;
            StdDevMs = 0;
            PctUnder5ms = 0;
            Pct5To10ms = 0;
            Pct10To20ms = 0;
            PctOver20ms = 0;
        }

        public void PushInterval(double ms)
        {
            if (ms <= 0.15 || ms >= 200.0) return;
            if (_sampleCount >= 12)
            {
                double med = ComputeMedianInterval();
                if (med > 0.3 && ms > Math.Max(med * 2.4, 12.0))
                    DropCount++;
            }

            _intervals[_writeIdx] = ms;
            _writeIdx = (_writeIdx + 1) % Capacity;
            if (_sampleCount < Capacity) _sampleCount++;
            RecomputeStats();
        }

        public double ComputeMedianInterval()
        {
            int n = Math.Min(_sampleCount, Capacity);
            if (n == 0) return 0;
            double[] copy = new double[n];
            for (int i = 0; i < n; i++) copy[i] = _intervals[i];
            Array.Sort(copy);
            return copy[n / 2];
        }

        public int CopyOrderedSamples(double[] dest)
        {
            if (dest == null || _sampleCount == 0) return 0;
            int n = Math.Min(_sampleCount, dest.Length);
            int start = (_writeIdx - n + Capacity) % Capacity;
            for (int i = 0; i < n; i++)
                dest[i] = _intervals[(start + i) % Capacity];
            return n;
        }

        private void RecomputeStats()
        {
            if (_sampleCount == 0) return;
            double sum = 0;
            double minMs = double.MaxValue;
            double maxMs = 0;
            int b1 = 0, b2 = 0, b3 = 0, b4 = 0;
            for (int i = 0; i < _sampleCount; i++)
            {
                double v = _intervals[i];
                sum += v;
                if (v < minMs) minMs = v;
                if (v > maxMs) maxMs = v;
                if (v < 5.0) b1++;
                else if (v < 10.0) b2++;
                else if (v < 20.0) b3++;
                else b4++;
            }
            double avgMs = sum / _sampleCount;
            AvgHz = avgMs > 0 ? 1000.0 / avgMs : 0;
            MaxHz = minMs > 0 ? 1000.0 / minMs : 0;
            MinHz = maxMs > 0 ? 1000.0 / maxMs : 0;

            // Windowed standard deviation (ms) & peak-to-peak jitter proxy
            double varSum = 0;
            for (int i = 0; i < _sampleCount; i++)
            {
                double diff = _intervals[i] - avgMs;
                varSum += diff * diff;
            }
            StdDevMs = Math.Sqrt(varSum / _sampleCount);
            JitterMs = (_sampleCount >= 2) ? (maxMs - minMs) : 0;

            int p1 = (int)Math.Round(b1 * 100.0 / _sampleCount);
            int p2 = (int)Math.Round(b2 * 100.0 / _sampleCount);
            int p3 = (int)Math.Round(b3 * 100.0 / _sampleCount);
            int p4 = Math.Max(0, 100 - p1 - p2 - p3);
            if (b4 == 0 && p4 > 0)
            {
                int excess = p1 + p2 + p3 - 100;
                if (p1 >= p2 && p1 >= p3) p1 -= excess;
                else if (p2 >= p3) p2 -= excess;
                else p3 -= excess;
                p4 = 0;
            }
            PctUnder5ms = Math.Max(0, p1);
            Pct5To10ms = Math.Max(0, p2);
            Pct10To20ms = Math.Max(0, p3);
            PctOver20ms = Math.Max(0, p4);
        }
    }
}

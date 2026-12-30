using System;

namespace GamepadTesterOffline.Core
{
    public sealed class StickMetricsEngine
    {
        public const int SectorCount = 72; // 5-degree bins around 360 deg
        public const int CometLen = 20;

        private readonly float[] _maxRadiusBySector = new float[SectorCount];
        private readonly bool[] _sectorCovered = new bool[SectorCount];
        private readonly float[] _baselineRadiusBySector = new float[SectorCount];
        private readonly bool[] _baselineCovered = new bool[SectorCount];
        private bool _hasBaseline;
        private double _baselineErrPct;
        private readonly float[] _cometX = new float[CometLen];
        private readonly float[] _cometY = new float[CometLen];
        private int _cometCount;
        private int _cometHead;

        private bool _hasRestSample;
        private float _minRestX, _maxRestX, _minRestY, _maxRestY;
        private float _maxRestRadius;
        private float _restEmaX, _restEmaY;
        private bool _hasRestEma;
        private readonly bool[] _seenX = new bool[256];
        private readonly bool[] _seenY = new bool[256];
        private int _uniqueStepsX;
        private int _uniqueStepsY;
        private int _movedSamples;
        private int _axialSnapSamples;

        public float X { get; private set; }
        public float Y { get; private set; }
        public byte RawX { get; private set; }
        public byte RawY { get; private set; }
        public bool Clicked { get; private set; }

        public float MaxRestingDrift { get { return _maxRestRadius; } }
        /// <summary>Short moving-average resting center offset radius (separates persistent drift from thermal jitter).</summary>
        public float SmoothedRestOffset { get { return _hasRestEma ? (float)Math.Sqrt(_restEmaX * _restEmaX + _restEmaY * _restEmaY) : 0f; } }
        public int UniqueSteps { get { return Math.Max(_uniqueStepsX, _uniqueStepsY); } }
        public double AxialSnapPercent { get { return _movedSamples > 20 ? (_axialSnapSamples * 100.0 / _movedSamples) : 0.0; } }
        public int CometCount { get { return _cometCount; } }
        public bool HasBaseline { get { return _hasBaseline; } }
        public double BaselineErrPercent { get { return _baselineErrPct; } }

        public float RestingJitter
        {
            get
            {
                if (!_hasRestSample) return 0f;
                return Math.Max(_maxRestX - _minRestX, _maxRestY - _minRestY);
            }
        }

        public StickMetricsEngine()
        {
            RawX = 128;
            RawY = 128;
        }

        public void Reset()
        {
            Array.Clear(_maxRadiusBySector, 0, SectorCount);
            Array.Clear(_sectorCovered, 0, SectorCount);
            Array.Clear(_seenX, 0, 256);
            Array.Clear(_seenY, 0, 256);
            _uniqueStepsX = 0;
            _uniqueStepsY = 0;
            _movedSamples = 0;
            _axialSnapSamples = 0;
            _hasRestSample = false;
            _hasRestEma = false;
            _restEmaX = 0f;
            _restEmaY = 0f;
            _maxRestRadius = 0f;
            _cometCount = 0;
            _cometHead = 0;
        }

        public void UpdateStick(float x, float y, byte rawX, byte rawY, bool clicked, bool circularityEnabled)
        {
            X = x;
            Y = y;
            RawX = rawX;
            RawY = rawY;
            Clicked = clicked;

            if (!_seenX[rawX]) { _seenX[rawX] = true; _uniqueStepsX++; }
            if (!_seenY[rawY]) { _seenY[rawY] = true; _uniqueStepsY++; }

            _cometX[_cometHead] = x;
            _cometY[_cometHead] = y;
            _cometHead = (_cometHead + 1) % CometLen;
            if (_cometCount < CometLen) _cometCount++;

            float r = (float)Math.Sqrt(x * x + y * y);
            if (r > 0.25f)
            {
                _movedSamples++;
                if ((Math.Abs(x) > 0.25f && Math.Abs(y) < 0.015f) || (Math.Abs(y) > 0.25f && Math.Abs(x) < 0.015f))
                    _axialSnapSamples++;
            }

            if (r < 0.35f)
            {
                if (!_hasRestEma)
                {
                    _hasRestEma = true;
                    _restEmaX = x;
                    _restEmaY = y;
                }
                else
                {
                    _restEmaX += (x - _restEmaX) * 0.12f;
                    _restEmaY += (y - _restEmaY) * 0.12f;
                }
                if (!_hasRestSample)
                {
                    _hasRestSample = true;
                    _minRestX = _maxRestX = x;
                    _minRestY = _maxRestY = y;
                }
                else
                {
                    if (x < _minRestX) _minRestX = x;
                    if (x > _maxRestX) _maxRestX = x;
                    if (y < _minRestY) _minRestY = y;
                    if (y > _maxRestY) _maxRestY = y;
                }
                if (r > _maxRestRadius)
                    _maxRestRadius = r;
            }

            if (circularityEnabled && r >= 0.65f)
            {
                double ang = Math.Atan2(y, x);
                if (ang < 0) ang += Math.PI * 2.0;
                int sector = (int)(ang / (Math.PI * 2.0) * SectorCount) % SectorCount;
                _sectorCovered[sector] = true;
                if (r > _maxRadiusBySector[sector])
                    _maxRadiusBySector[sector] = Math.Min(1.42f, r);
            }
        }

        public void GetCometPoint(int orderedIndex, out float x, out float y)
        {
            int start = (_cometHead - _cometCount + CometLen) % CometLen;
            int idx = (start + orderedIndex) % CometLen;
            x = _cometX[idx];
            y = _cometY[idx];
        }

        public bool TryGetSectorRadius(int sector, out float radius)
        {
            radius = _maxRadiusBySector[sector];
            return _sectorCovered[sector];
        }

        public float[] CopySectorRadii()
        {
            var copy = new float[SectorCount];
            for (int i = 0; i < SectorCount; i++)
                copy[i] = _sectorCovered[i] ? _maxRadiusBySector[i] : 0f;
            return copy;
        }

        public bool TryGetBaselineSectorRadius(int sector, out float radius)
        {
            radius = _baselineRadiusBySector[sector];
            return _hasBaseline && _baselineCovered[sector];
        }

        public bool CaptureBaseline()
        {
            int cov;
            double err = ComputeAvgCircularityErrorPercent(out cov);
            if (cov <= 0) return false;
            Array.Copy(_maxRadiusBySector, _baselineRadiusBySector, SectorCount);
            Array.Copy(_sectorCovered, _baselineCovered, SectorCount);
            _baselineErrPct = err;
            _hasBaseline = true;
            return true;
        }

        public void ClearBaseline()
        {
            _hasBaseline = false;
            Array.Clear(_baselineRadiusBySector, 0, SectorCount);
            Array.Clear(_baselineCovered, 0, SectorCount);
            _baselineErrPct = 0.0;
        }

        public double ComputeAvgCircularityErrorPercent(out int coveragePercent)
        {
            int count = 0;
            double errSum = 0;
            for (int i = 0; i < SectorCount; i++)
            {
                if (_sectorCovered[i])
                {
                    count++;
                    errSum += Math.Abs(_maxRadiusBySector[i] - 1.0f) * 100.0;
                }
            }
            coveragePercent = (int)Math.Round(count * 100.0 / SectorCount);
            return count == 0 ? 0.0 : (errSum / count);
        }
    }
}

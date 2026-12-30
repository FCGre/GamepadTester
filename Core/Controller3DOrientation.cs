using System;

namespace GamepadTesterOffline.Core
{
    public struct Vec3
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public float Length()
        {
            return (float)Math.Sqrt(X * X + Y * Y + Z * Z);
        }

        public Vec3 Normalized()
        {
            float len = Length();
            if (len < 1e-6f) return new Vec3(0f, 0f, 0f);
            float inv = 1f / len;
            return new Vec3(X * inv, Y * inv, Z * inv);
        }

        public static float Dot(Vec3 a, Vec3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        public static Vec3 Cross(Vec3 a, Vec3 b)
        {
            return new Vec3(
                a.Y * b.Z - a.Z * b.Y,
                a.Z * b.X - a.X * b.Z,
                a.X * b.Y - a.Y * b.X);
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator *(Vec3 a, float s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
    }

    public struct Quat
    {
        public float W;
        public float X;
        public float Y;
        public float Z;

        public static Quat Identity { get { return new Quat(1f, 0f, 0f, 0f); } }

        public Quat(float w, float x, float y, float z)
        {
            W = w;
            X = x;
            Y = y;
            Z = z;
        }

        public Quat Normalized()
        {
            float len = (float)Math.Sqrt(W * W + X * X + Y * Y + Z * Z);
            if (len < 1e-6f) return Identity;
            float inv = 1f / len;
            return new Quat(W * inv, X * inv, Y * inv, Z * inv);
        }

        public static Quat Multiply(Quat a, Quat b)
        {
            return new Quat(
                a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z,
                a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
                a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
                a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W);
        }

        public Vec3 Rotate(Vec3 v)
        {
            // q * (0, v) * q^-1 optimized
            Vec3 qv = new Vec3(X, Y, Z);
            Vec3 t = Vec3.Cross(qv, v) * 2f;
            return v + t * W + Vec3.Cross(qv, t);
        }

        public static Quat FromAxisAngle(Vec3 axis, float rad)
        {
            float half = rad * 0.5f;
            float s = (float)Math.Sin(half);
            Vec3 n = axis.Normalized();
            return new Quat((float)Math.Cos(half), n.X * s, n.Y * s, n.Z * s);
        }

        public static Quat FromEuler(float pitchRad, float yawRad, float rollRad)
        {
            Quat qYaw = FromAxisAngle(new Vec3(0f, 1f, 0f), yawRad);
            Quat qPitch = FromAxisAngle(new Vec3(1f, 0f, 0f), pitchRad);
            Quat qRoll = FromAxisAngle(new Vec3(0f, 0f, 1f), rollRad);
            return Multiply(Multiply(qYaw, qPitch), qRoll).Normalized();
        }

        public static Quat FromUnitVectors(Vec3 from, Vec3 to)
        {
            float dot = Vec3.Dot(from, to);
            if (dot < -0.999999f)
            {
                Vec3 ortho = Vec3.Cross(new Vec3(1f, 0f, 0f), from);
                if (ortho.Length() < 1e-4f)
                    ortho = Vec3.Cross(new Vec3(0f, 1f, 0f), from);
                return FromAxisAngle(ortho.Normalized(), (float)Math.PI);
            }
            Vec3 c = Vec3.Cross(from, to);
            return new Quat(1f + dot, c.X, c.Y, c.Z).Normalized();
        }

        public static Quat Slerp(Quat a, Quat b, float t)
        {
            if (t <= 0f) return a;
            if (t >= 1f) return b;
            float dot = a.W * b.W + a.X * b.X + a.Y * b.Y + a.Z * b.Z;
            Quat bAdj = b;
            if (dot < 0f)
            {
                dot = -dot;
                bAdj = new Quat(-b.W, -b.X, -b.Y, -b.Z);
            }
            if (dot > 0.9995f)
            {
                return new Quat(
                    a.W + (bAdj.W - a.W) * t,
                    a.X + (bAdj.X - a.X) * t,
                    a.Y + (bAdj.Y - a.Y) * t,
                    a.Z + (bAdj.Z - a.Z) * t).Normalized();
            }
            float theta0 = (float)Math.Acos(Math.Max(-1f, Math.Min(1f, dot)));
            float sin0 = (float)Math.Sin(theta0);
            float theta = theta0 * t;
            float s0 = (float)Math.Sin(theta0 - theta) / sin0;
            float s1 = (float)Math.Sin(theta) / sin0;
            return new Quat(
                a.W * s0 + bAdj.W * s1,
                a.X * s0 + bAdj.X * s1,
                a.Y * s0 + bAdj.Y * s1,
                a.Z * s0 + bAdj.Z * s1).Normalized();
        }
    }

    /// <summary>
    /// Quaternion complementary filter fusing gyro angular rate and accelerometer gravity tilt
    /// for jitter-free DualSense / DualShock 4 3D controller orientation (ported from KevzPeter/Online-Controller-Tester).
    /// </summary>
    public sealed class Controller3DOrientation
    {
        // On Sony HID (DualSense / DualShock 4), resting flat/upright puts +1g along +Y (matches TouchAndImuControl).
        private static readonly Vec3 LevelGravity = new Vec3(0f, 1f, 0f);
        private const float AccelUnitsPerG = 8192f;
        private const float GyroUnitsPerDegSec = 16.384f;

        private Quat _quat = Quat.Identity;
        private bool _initialized;
        private bool _hasGravity;
        private Vec3 _latestGravity;
        private double _lastTimeSec = -1.0;

        public Quat Orientation { get { return _quat; } }
        public bool IsInitialized { get { return _initialized; } }

        public void Reset()
        {
            _quat = Quat.Identity;
            _initialized = false;
            _hasGravity = false;
            _lastTimeSec = -1.0;
        }

        public void RecenterHeading()
        {
            if (_hasGravity)
                _quat = Quat.FromUnitVectors(_latestGravity, LevelGravity);
            else
                _quat = Quat.Identity;
        }

        public void UpdateRaw(short rawGx, short rawGy, short rawGz, short rawAx, short rawAy, short rawAz, double timeSec)
        {
            Update(
                rawGx / GyroUnitsPerDegSec,
                rawGy / GyroUnitsPerDegSec,
                rawGz / GyroUnitsPerDegSec,
                rawAx / AccelUnitsPerG,
                rawAy / AccelUnitsPerG,
                rawAz / AccelUnitsPerG,
                timeSec);
        }

        public void Update(float gyroXDeg, float gyroYDeg, float gyroZDeg, float accelXg, float accelYg, float accelZg, double timeSec)
        {
            Vec3 accel = new Vec3(accelXg, accelYg, accelZg);
            float mag = accel.Length();
            bool gravityValid = mag > 0.75f && mag < 1.25f;
            if (gravityValid)
            {
                accel = new Vec3(accel.X / mag, accel.Y / mag, accel.Z / mag);
                _latestGravity = accel;
                _hasGravity = true;
                if (!_initialized)
                {
                    _quat = Quat.FromUnitVectors(accel, LevelGravity);
                    _initialized = true;
                }
            }

            double delta = (_lastTimeSec < 0.0) ? 0.0 : Math.Min(0.05, Math.Max(0.0, timeSec - _lastTimeSec));
            _lastTimeSec = timeSec;
            if (!_initialized || delta <= 0.0001) return;

            // Gyro pitch/yaw/roll map to model X/Z/-Y while acceleration stays in XYZ.
            Vec3 omega = new Vec3(gyroXDeg, -gyroZDeg, gyroYDeg);
            float speed = omega.Length();
            if (speed > 0.08f)
            {
                float rad = speed * (float)(Math.PI / 180.0) * (float)delta;
                Quat step = Quat.FromAxisAngle(omega, rad);
                _quat = Quat.Multiply(_quat, step).Normalized();
            }

            if (gravityValid)
            {
                Vec3 worldAccel = _quat.Rotate(accel);
                Quat correction = Quat.FromUnitVectors(worldAccel, LevelGravity);
                Quat target = Quat.Multiply(correction, _quat);
                float blend = (float)(1.0 - Math.Exp(-2.0 * delta));
                _quat = Quat.Slerp(_quat, target, blend).Normalized();
            }
        }
    }
}

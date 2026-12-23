// Kleines Ersatz-Unity für die Offline-Bühne (Tests/render): gerade so viel von UnityEngine, dass der Darstellungscode des Projekts
// (Anatomy, Rooms, Simulation) unverändert läuft und die fertige Szene ausgegeben werden kann. Keine Physik, kein UI, kein Editor.
#pragma warning disable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization.Json;
using System.Text;

namespace UnityEngine
{
    // ---------------------------------------------------------------- Mathematik
    public struct Vector2
    {
        public float x, y; public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => new Vector2(0, 0); public static Vector2 one => new Vector2(1, 1);
        public static implicit operator Vector2(Vector3 v) => new Vector2(v.x, v.y); public static implicit operator Vector3(Vector2 v) => new Vector3(v.x, v.y, 0);
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y); public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float s) => new Vector2(a.x * s, a.y * s); public static Vector2 operator /(Vector2 a, float s) => new Vector2(a.x / s, a.y / s);
        public float magnitude => (float)Math.Sqrt(x * x + y * y); public float sqrMagnitude => x * x + y * y;
        public Vector2 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } }
    }
    public struct Vector3 : IEquatable<Vector3>
    {
        public float x, y, z; public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; } public Vector3(float x, float y) { this.x = x; this.y = y; z = 0; }
        public static readonly Vector3 zero = new Vector3(0, 0, 0), one = new Vector3(1, 1, 1), up = new Vector3(0, 1, 0), down = new Vector3(0, -1, 0), left = new Vector3(-1, 0, 0), right = new Vector3(1, 0, 0), forward = new Vector3(0, 0, 1), back = new Vector3(0, 0, -1);
        public float this[int i] { get => i == 0 ? x : i == 1 ? y : z; set { if (i == 0) x = value; else if (i == 1) y = value; else z = value; } }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z); public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z); public static Vector3 operator *(Vector3 a, float s) => new Vector3(a.x * s, a.y * s, a.z * s);
        public static Vector3 operator *(float s, Vector3 a) => a * s; public static Vector3 operator /(Vector3 a, float s) => new Vector3(a.x / s, a.y / s, a.z / s);
        public static bool operator ==(Vector3 a, Vector3 b) => (a - b).sqrMagnitude < 9.99999944E-11f; public static bool operator !=(Vector3 a, Vector3 b) => !(a == b);
        public bool Equals(Vector3 o) => x == o.x && y == o.y && z == o.z; public override bool Equals(object o) => o is Vector3 v && Equals(v); public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode() << 2 ^ z.GetHashCode() >> 2;
        public float sqrMagnitude => x * x + y * y + z * z; public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized { get { float m = magnitude; return m > 1e-5f ? this / m : zero; } } public void Normalize() { this = normalized; }
        public static Vector3 Normalize(Vector3 v) => v.normalized; public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static Vector3 Cross(Vector3 a, Vector3 b) => new Vector3(a.y * b.z - a.z * b.y, a.z * b.x - a.x * b.z, a.x * b.y - a.y * b.x);
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude; public static float SqrMagnitude(Vector3 a) => a.sqrMagnitude; public static float Magnitude(Vector3 a) => a.magnitude;
        public static Vector3 Lerp(Vector3 a, Vector3 b, float t) { t = Mathf.Clamp01(t); return a + (b - a) * t; } public static Vector3 LerpUnclamped(Vector3 a, Vector3 b, float t) => a + (b - a) * t;
        public static Vector3 Scale(Vector3 a, Vector3 b) => new Vector3(a.x * b.x, a.y * b.y, a.z * b.z); public void Scale(Vector3 b) { x *= b.x; y *= b.y; z *= b.z; }
        public static Vector3 Min(Vector3 a, Vector3 b) => new Vector3(Math.Min(a.x, b.x), Math.Min(a.y, b.y), Math.Min(a.z, b.z)); public static Vector3 Max(Vector3 a, Vector3 b) => new Vector3(Math.Max(a.x, b.x), Math.Max(a.y, b.y), Math.Max(a.z, b.z));
        public static Vector3 Project(Vector3 v, Vector3 n) { float d = Dot(n, n); return d < 1e-12f ? zero : n * (Dot(v, n) / d); } public static Vector3 ProjectOnPlane(Vector3 v, Vector3 n) => v - Project(v, n);
        public static float Angle(Vector3 a, Vector3 b) { float d = (float)Math.Sqrt((double)a.sqrMagnitude * b.sqrMagnitude); return d < 1e-15f ? 0 : (float)Math.Acos(Mathf.Clamp(Dot(a, b) / d, -1, 1)) * Mathf.Rad2Deg; }
        public static Vector3 Slerp(Vector3 a, Vector3 b, float t) => Lerp(a, b, t); public static Vector3 MoveTowards(Vector3 a, Vector3 b, float d) { var v = b - a; float m = v.magnitude; return m <= d || m == 0 ? b : a + v / m * d; }
        public override string ToString() => $"({x:0.00}, {y:0.00}, {z:0.00})"; public string ToString(string f) => $"({x.ToString(f)}, {y.ToString(f)}, {z.ToString(f)})";
    }
    public struct Vector4
    {
        public float x, y, z, w; public Vector4(float x, float y, float z = 0, float w = 0) { this.x = x; this.y = y; this.z = z; this.w = w; }
        public static implicit operator Vector4(Vector3 v) => new Vector4(v.x, v.y, v.z, 0); public static implicit operator Vector3(Vector4 v) => new Vector3(v.x, v.y, v.z); public static Vector4 zero => new Vector4(0, 0, 0, 0);
        public static Vector4 operator *(Vector4 a, float s) => new Vector4(a.x * s, a.y * s, a.z * s, a.w * s); public static Vector4 operator +(Vector4 a, Vector4 b) => new Vector4(a.x + b.x, a.y + b.y, a.z + b.z, a.w + b.w);
        public float this[int i] => i == 0 ? x : i == 1 ? y : i == 2 ? z : w;
    }
    public struct Color
    {
        public float r, g, b, a; public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color white => new Color(1, 1, 1); public static Color black => new Color(0, 0, 0); public static Color red => new Color(1, 0, 0); public static Color clear => new Color(0, 0, 0, 0); public static Color gray => new Color(.5f, .5f, .5f); public static Color green => new Color(0, 1, 0); public static Color blue => new Color(0, 0, 1); public static Color yellow => new Color(1, 0.92f, 0.016f);
        public static Color Lerp(Color a, Color b, float t) { t = Mathf.Clamp01(t); return new Color(a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t, a.a + (b.a - a.a) * t); }
        public static Color operator *(Color a, float s) => new Color(a.r * s, a.g * s, a.b * s, a.a * s); public static Color operator *(Color a, Color s) => new Color(a.r * s.r, a.g * s.g, a.b * s.b, a.a * s.a); public static Color operator +(Color a, Color b) => new Color(a.r + b.r, a.g + b.g, a.b + b.b, a.a + b.a);
        public static implicit operator Vector4(Color c) => new Vector4(c.r, c.g, c.b, c.a); public static implicit operator Color(Vector4 c) => new Color(c.x, c.y, c.z, c.w);
        static float L(float c) => c <= 0.04045f ? c / 12.92f : c < 1 ? (float)Math.Pow((c + 0.055) / 1.055, 2.4) : (float)Math.Pow(c, 2.2);
        public Color linear => new Color(L(r), L(g), L(b), a);
    }
    public struct Color32 { public byte r, g, b, a; public Color32(byte r, byte g, byte b, byte a) { this.r = r; this.g = g; this.b = b; this.a = a; } public static implicit operator Color32(Color c) => new Color32((byte)(Mathf.Clamp01(c.r) * 255 + .5f), (byte)(Mathf.Clamp01(c.g) * 255 + .5f), (byte)(Mathf.Clamp01(c.b) * 255 + .5f), (byte)(Mathf.Clamp01(c.a) * 255 + .5f)); }
    public struct Quaternion
    {
        public float x, y, z, w; public Quaternion(float x, float y, float z, float w) { this.x = x; this.y = y; this.z = z; this.w = w; } public static Quaternion identity => new Quaternion(0, 0, 0, 1);
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion(a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y, a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z, a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x, a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z);
        public static Vector3 operator *(Quaternion q, Vector3 v) { var u = new Vector3(q.x, q.y, q.z); var t = Vector3.Cross(u, v) * 2; return v + t * q.w + Vector3.Cross(u, t); }
        public static Quaternion AngleAxis(float deg, Vector3 ax) { ax = ax.normalized; float h = deg * Mathf.Deg2Rad / 2; float s = (float)Math.Sin(h); return new Quaternion(ax.x * s, ax.y * s, ax.z * s, (float)Math.Cos(h)); }
        public static Quaternion Euler(float x, float y, float z) => AngleAxis(y, Vector3.up) * AngleAxis(x, Vector3.right) * AngleAxis(z, Vector3.forward); public static Quaternion Euler(Vector3 e) => Euler(e.x, e.y, e.z);
        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w); public static Quaternion LookRotation(Vector3 f) => LookRotation(f, Vector3.up);
        public static Quaternion LookRotation(Vector3 f, Vector3 up)
        {
            f = f.normalized; if (f == Vector3.zero) return identity; var r = Vector3.Cross(up, f); if (r.sqrMagnitude < 1e-8f) r = Vector3.Cross(Math.Abs(f.y) > 0.9f ? Vector3.forward : Vector3.up, f); r = r.normalized; var u = Vector3.Cross(f, r);
            return FromM(r, u, f);
        }
        internal static Quaternion FromM(Vector3 r, Vector3 u, Vector3 f)
        {
            float t = r.x + u.y + f.z; if (t > 0) { float s = (float)Math.Sqrt(t + 1) * 2; return new Quaternion((u.z - f.y) / s, (f.x - r.z) / s, (r.y - u.x) / s, s / 4); }
            if (r.x > u.y && r.x > f.z) { float s = (float)Math.Sqrt(1 + r.x - u.y - f.z) * 2; return new Quaternion(s / 4, (u.x + r.y) / s, (f.x + r.z) / s, (u.z - f.y) / s); }
            if (u.y > f.z) { float s = (float)Math.Sqrt(1 + u.y - r.x - f.z) * 2; return new Quaternion((u.x + r.y) / s, s / 4, (f.y + u.z) / s, (f.x - r.z) / s); }
            { float s = (float)Math.Sqrt(1 + f.z - r.x - u.y) * 2; return new Quaternion((f.x + r.z) / s, (f.y + u.z) / s, s / 4, (r.y - u.x) / s); }
        }
        public static Quaternion FromToRotation(Vector3 a, Vector3 b) { a = a.normalized; b = b.normalized; float d = Vector3.Dot(a, b); if (d > 0.999999f) return identity; if (d < -0.999999f) return AngleAxis(180, Math.Abs(a.x) < 0.9f ? Vector3.Cross(a, Vector3.right) : Vector3.Cross(a, Vector3.up)); return AngleAxis((float)Math.Acos(d) * Mathf.Rad2Deg, Vector3.Cross(a, b)); }
        public static float Dot(Quaternion a, Quaternion b) => a.x * b.x + a.y * b.y + a.z * b.z + a.w * b.w;
        public static Quaternion Slerp(Quaternion a, Quaternion b, float t) { float d = Dot(a, b); if (d < 0) { b = new Quaternion(-b.x, -b.y, -b.z, -b.w); } var q = new Quaternion(a.x + (b.x - a.x) * t, a.y + (b.y - a.y) * t, a.z + (b.z - a.z) * t, a.w + (b.w - a.w) * t); float m = (float)Math.Sqrt(Dot(q, q)); return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m); }
        public static float Angle(Quaternion a, Quaternion b) => (float)Math.Acos(Math.Min(1, Math.Abs(Dot(a, b)))) * 2 * Mathf.Rad2Deg;
    }
    public struct Matrix4x4
    {
        public float m00, m10, m20, m30, m01, m11, m21, m31, m02, m12, m22, m32, m03, m13, m23, m33;
        public static Matrix4x4 identity { get { var m = new Matrix4x4(); m.m00 = m.m11 = m.m22 = m.m33 = 1; return m; } }
        public float this[int r, int c] { get { switch (4 * c + r) { case 0: return m00; case 1: return m10; case 2: return m20; case 3: return m30; case 4: return m01; case 5: return m11; case 6: return m21; case 7: return m31; case 8: return m02; case 9: return m12; case 10: return m22; case 11: return m32; case 12: return m03; case 13: return m13; case 14: return m23; default: return m33; } }
            set { switch (4 * c + r) { case 0: m00 = value; break; case 1: m10 = value; break; case 2: m20 = value; break; case 3: m30 = value; break; case 4: m01 = value; break; case 5: m11 = value; break; case 6: m21 = value; break; case 7: m31 = value; break; case 8: m02 = value; break; case 9: m12 = value; break; case 10: m22 = value; break; case 11: m32 = value; break; case 12: m03 = value; break; case 13: m13 = value; break; case 14: m23 = value; break; default: m33 = value; break; } } }
        public static Matrix4x4 TRS(Vector3 t, Quaternion q, Vector3 s) { var m = identity; Vector3 a = q * Vector3.right * s.x, b = q * Vector3.up * s.y, c = q * Vector3.forward * s.z; m.m00 = a.x; m.m10 = a.y; m.m20 = a.z; m.m01 = b.x; m.m11 = b.y; m.m21 = b.z; m.m02 = c.x; m.m12 = c.y; m.m22 = c.z; m.m03 = t.x; m.m13 = t.y; m.m23 = t.z; return m; }
        public static Matrix4x4 Translate(Vector3 t) => TRS(t, Quaternion.identity, Vector3.one); public static Matrix4x4 Rotate(Quaternion q) => TRS(Vector3.zero, q, Vector3.one); public static Matrix4x4 Scale(Vector3 s) => TRS(Vector3.zero, Quaternion.identity, s);
        public static Matrix4x4 operator *(Matrix4x4 a, Matrix4x4 b) { var m = new Matrix4x4(); for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) { float s = 0; for (int k = 0; k < 4; k++) s += a[r, k] * b[k, c]; m[r, c] = s; } return m; }
        public Vector3 MultiplyPoint3x4(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z + m03, m10 * p.x + m11 * p.y + m12 * p.z + m13, m20 * p.x + m21 * p.y + m22 * p.z + m23); public Vector3 MultiplyPoint(Vector3 p) => MultiplyPoint3x4(p);
        public Vector3 MultiplyVector(Vector3 p) => new Vector3(m00 * p.x + m01 * p.y + m02 * p.z, m10 * p.x + m11 * p.y + m12 * p.z, m20 * p.x + m21 * p.y + m22 * p.z);
        public Matrix4x4 transpose { get { var m = new Matrix4x4(); for (int r = 0; r < 4; r++) for (int c = 0; c < 4; c++) m[r, c] = this[c, r]; return m; } }
        public Matrix4x4 inverse
        {
            get
            {   // affin: 3×3 invertieren
                double a = m00, b = m01, c = m02, d = m10, e = m11, f = m12, g = m20, h = m21, i = m22, det = a * (e * i - f * h) - b * (d * i - f * g) + c * (d * h - e * g); var r = identity; if (Math.Abs(det) < 1e-30) return r; double k = 1 / det;
                r.m00 = (float)((e * i - f * h) * k); r.m01 = (float)((c * h - b * i) * k); r.m02 = (float)((b * f - c * e) * k); r.m10 = (float)((f * g - d * i) * k); r.m11 = (float)((a * i - c * g) * k); r.m12 = (float)((c * d - a * f) * k); r.m20 = (float)((d * h - e * g) * k); r.m21 = (float)((b * g - a * h) * k); r.m22 = (float)((a * e - b * d) * k);
                var t = r.MultiplyVector(new Vector3(m03, m13, m23)); r.m03 = -t.x; r.m13 = -t.y; r.m23 = -t.z; return r;
            }
        }
        public Vector4 GetColumn(int c) => new Vector4(this[0, c], this[1, c], this[2, c], this[3, c]);
    }
    public struct Bounds { public Vector3 center, size; public Bounds(Vector3 c, Vector3 s) { center = c; size = s; } public Vector3 min => center - size / 2; public Vector3 max => center + size / 2; public Vector3 extents => size / 2; public bool Contains(Vector3 p) => p.x >= min.x && p.x <= max.x && p.y >= min.y && p.y <= max.y && p.z >= min.z && p.z <= max.z; public void Encapsulate(Vector3 p) { var a = Vector3.Min(min, p); var b = Vector3.Max(max, p); center = (a + b) / 2; size = b - a; } public void Encapsulate(Bounds o) { Encapsulate(o.min); Encapsulate(o.max); } }
    public struct Ray { public Vector3 origin, direction; public Ray(Vector3 o, Vector3 d) { origin = o; direction = d.normalized; } public Vector3 GetPoint(float t) => origin + direction * t; }
    public struct Rect { public float x, y, width, height; public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; } }
    public struct BoneWeight { public int boneIndex0, boneIndex1, boneIndex2, boneIndex3; public float weight0, weight1, weight2, weight3; }
    public static class Mathf
    {
        public const float PI = 3.14159274f, Deg2Rad = 0.0174532924f, Rad2Deg = 57.29578f, Infinity = float.PositiveInfinity, Epsilon = 1.401298E-45f;
        public static float Sin(float x) => (float)Math.Sin(x); public static float Cos(float x) => (float)Math.Cos(x); public static float Tan(float x) => (float)Math.Tan(x); public static float Asin(float x) => (float)Math.Asin(x); public static float Acos(float x) => (float)Math.Acos(x); public static float Atan(float x) => (float)Math.Atan(x); public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float x) => (float)Math.Sqrt(x); public static float Pow(float a, float b) => (float)Math.Pow(a, b); public static float Exp(float a) => (float)Math.Exp(a); public static float Log(float a) => (float)Math.Log(a); public static float Log10(float a) => (float)Math.Log10(a); public static float Abs(float a) => Math.Abs(a); public static int Abs(int a) => Math.Abs(a);
        public static float Min(float a, float b) => a < b ? a : b; public static float Max(float a, float b) => a > b ? a : b; public static int Min(int a, int b) => a < b ? a : b; public static int Max(int a, int b) => a > b ? a : b; public static float Min(params float[] a) => a.Min(); public static float Max(params float[] a) => a.Max();
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v; public static int Clamp(int v, int a, int b) => v < a ? a : v > b ? b : v; public static float Clamp01(float v) => v < 0 ? 0 : v > 1 ? 1 : v; public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t); public static float LerpUnclamped(float a, float b, float t) => a + (b - a) * t; public static float InverseLerp(float a, float b, float v) => a == b ? 0 : Clamp01((v - a) / (b - a));
        public static float Sign(float a) => a >= 0 ? 1 : -1; public static float Floor(float a) => (float)Math.Floor(a); public static float Ceil(float a) => (float)Math.Ceiling(a); public static float Round(float a) => (float)Math.Round(a); public static int FloorToInt(float a) => (int)Math.Floor(a); public static int CeilToInt(float a) => (int)Math.Ceiling(a); public static int RoundToInt(float a) => (int)Math.Round(a);
        public static float SmoothStep(float a, float b, float t) { t = Clamp01(t); t = t * t * (3 - 2 * t); return a + (b - a) * t; } public static float Repeat(float t, float l) => Clamp(t - Floor(t / l) * l, 0, l); public static float MoveTowards(float a, float b, float d) => Math.Abs(b - a) <= d ? b : a + Sign(b - a) * d; public static bool Approximately(float a, float b) => Math.Abs(a - b) < 1e-6f; public static float DeltaAngle(float a, float b) { float d = Repeat(b - a, 360); return d > 180 ? d - 360 : d; }
        static float H(int x, int y) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xffff) / 65535f; } }
        public static float PerlinNoise(float x, float y) { int i = FloorToInt(x), j = FloorToInt(y); float u = x - i, v = y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return Lerp(Lerp(H(i, j), H(i + 1, j), u), Lerp(H(i, j + 1), H(i + 1, j + 1), u), v); }
    }
    public static class Random { static System.Random r = new System.Random(7); public static float value => (float)r.NextDouble(); public static float Range(float a, float b) => a + (b - a) * value; public static int Range(int a, int b) => r.Next(a, b); public static Vector3 insideUnitSphere { get { while (true) { var v = new Vector3(Range(-1f, 1f), Range(-1f, 1f), Range(-1f, 1f)); if (v.sqrMagnitude <= 1) return v; } } } public static Vector3 onUnitSphere => insideUnitSphere.normalized; public static void InitState(int s) { r = new System.Random(s); } }

    // ---------------------------------------------------------------- Objekte
    public enum HideFlags { None, HideAndDontSave, DontSave } public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad } public enum FindObjectsSortMode { None } public enum FindObjectsInactive { Exclude, Include }
    public class Object
    {
        public string name = ""; public HideFlags hideFlags; internal bool _dead; static int _ids; readonly int _id = ++_ids; public int GetInstanceID() => _id;
        public static implicit operator bool(Object o) => !ReferenceEquals(o, null) && !o._dead;
        public static bool operator ==(Object a, Object b) { bool na = ReferenceEquals(a, null) || a._dead, nb = ReferenceEquals(b, null) || b._dead; return na || nb ? na == nb : ReferenceEquals(a, b); } public static bool operator !=(Object a, Object b) => !(a == b); public override bool Equals(object o) => ReferenceEquals(this, o); public override int GetHashCode() => _id;
        public static void Destroy(Object o, float t = 0) { if (ReferenceEquals(o, null)) return; if (o is GameObject g) g.Kill(); else if (o is Component c && !ReferenceEquals(c.gameObject, null)) { c.gameObject._comps.Remove(c); o._dead = true; } else o._dead = true; } public static void DestroyImmediate(Object o) => Destroy(o); public static void DontDestroyOnLoad(Object o) { }
        public static T FindAnyObjectByType<T>() where T : Object => FindObjectsByType<T>().FirstOrDefault(); public static T FindFirstObjectByType<T>() where T : Object => FindAnyObjectByType<T>(); public static T[] FindObjectsByType<T>(FindObjectsSortMode m = 0) where T : Object => GameObject.All.Where(g => g.activeInHierarchy).SelectMany(g => g._comps).OfType<T>().ToArray();
        public static T Instantiate<T>(T o) where T : Object { if (o is Mesh me) return (T)(Object)me.Copy(); if (o is Material ma) return (T)(Object)new Material(ma); throw new NotSupportedException("Instantiate " + typeof(T)); }
        public override string ToString() => name;
    }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject, new() => new T(); }
    public class Component : Object
    {
        public GameObject gameObject; public Transform transform => gameObject._t; public string tag;
        public T GetComponent<T>() => gameObject.GetComponent<T>(); public T[] GetComponentsInChildren<T>(bool inactive = false) => gameObject.GetComponentsInChildren<T>(inactive); public T GetComponentInChildren<T>(bool inactive = false) => gameObject.GetComponentInChildren<T>(inactive); public T GetComponentInParent<T>() { for (var t = transform; !ReferenceEquals(t, null); t = t.parent) { var c = t.gameObject.GetComponent<T>(); if (c != null) return c; } return default(T); } public T[] GetComponents<T>() => gameObject._comps.OfType<T>().ToArray();
    }
    public class Behaviour : Component { public bool enabled = true; public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy; }
    public class Coroutine { }
    public class YieldInstruction { }
    public class WaitForSeconds : YieldInstruction { public WaitForSeconds(float s) { } }
    public class MonoBehaviour : Behaviour { public Coroutine StartCoroutine(IEnumerator e) { int guard = 0; while (e.MoveNext() && guard++ < 100000) { } return new Coroutine(); } public void StopCoroutine(Coroutine c) { } public void StopAllCoroutines() { } }
    public class GameObject : Object
    {
        internal static readonly List<GameObject> All = new List<GameObject>(); internal readonly List<Component> _comps = new List<Component>(); internal Transform _t; bool _active = true; public int layer; public string tag = "Untagged"; public Transform transform => _t; public GameObject gameObject => this;
        public GameObject(string n = "GameObject", params Type[] types) { name = n; _t = new Transform { gameObject = this }; _comps.Add(_t); All.Add(this); foreach (var t in types) if (t != typeof(RectTransform)) AddComponent(t); }
        public Component AddComponent(Type t) { if (t == typeof(ParticleSystem)) AddComponent(typeof(ParticleSystemRenderer)); var c = (Component)Activator.CreateInstance(t); c.gameObject = this; c.name = name; _comps.Add(c); var m = t.GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public); if (c is MonoBehaviour && m != null) m.Invoke(c, null); return c; }
        public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T)); public T GetComponent<T>() => _comps.OfType<T>().FirstOrDefault(); public bool TryGetComponent<T>(out T c) { c = GetComponent<T>(); return c != null; }
        static void Rec<T>(Transform t, bool inactive, List<T> l) { if (!inactive && !t.gameObject.activeSelf) return; l.AddRange(t.gameObject._comps.OfType<T>()); foreach (var c in t._kids) Rec(c, inactive, l); } public T[] GetComponentsInChildren<T>(bool inactive = false) { var l = new List<T>(); Rec(_t, inactive, l); return l.ToArray(); } public T GetComponentInChildren<T>(bool inactive = false) => GetComponentsInChildren<T>(inactive).FirstOrDefault();
        public bool activeSelf => _active; public bool activeInHierarchy { get { for (var t = _t; !ReferenceEquals(t, null); t = t.parent) if (!t.gameObject._active) return false; return true; } } public void SetActive(bool a) { _active = a; }
        public static GameObject Find(string n) => All.FirstOrDefault(g => g.name == n && g.activeInHierarchy);
        internal void Kill() { foreach (var k in _t._kids.ToArray()) k.gameObject.Kill(); if (!ReferenceEquals(_t.parent, null)) _t.parent._kids.Remove(_t); _dead = true; _active = false; foreach (var c in _comps) c._dead = true; All.Remove(this); }
        public static GameObject CreatePrimitive(PrimitiveType t) { var g = new GameObject(t.ToString()); var mf = g.AddComponent<MeshFilter>(); mf.sharedMesh = Primitives.Get(t); g.AddComponent<MeshRenderer>(); if (t == PrimitiveType.Cube) g.AddComponent<BoxCollider>(); else if (t == PrimitiveType.Sphere) g.AddComponent<SphereCollider>(); else g.AddComponent<CapsuleCollider>(); return g; }
    }
    public class Transform : Component, IEnumerable
    {
        internal readonly List<Transform> _kids = new List<Transform>(); Transform _p; public Vector3 localPosition; public Quaternion localRotation = Quaternion.identity; public Vector3 localScale = Vector3.one;
        public Transform parent { get => _p; set => SetParent(value, true); } public int childCount => _kids.Count; public Transform GetChild(int i) => _kids[i]; public IEnumerator GetEnumerator() => _kids.ToList().GetEnumerator(); public Transform root { get { var t = this; while (!ReferenceEquals(t._p, null)) t = t._p; return t; } }
        public void SetParent(Transform p, bool stay = true) { var w = localToWorldMatrix; var q = rotation; var ls = lossyScale; if (!ReferenceEquals(_p, null)) _p._kids.Remove(this); _p = ReferenceEquals(p, null) ? null : p; if (!ReferenceEquals(_p, null)) _p._kids.Add(this); if (stay) { position = new Vector3(w.m03, w.m13, w.m23); rotation = q; var ps = ReferenceEquals(_p, null) ? Vector3.one : _p.lossyScale; localScale = new Vector3(ls.x / ps.x, ls.y / ps.y, ls.z / ps.z); } }
        Matrix4x4 Local => Matrix4x4.TRS(localPosition, localRotation, localScale); public Matrix4x4 localToWorldMatrix => ReferenceEquals(_p, null) ? Local : _p.localToWorldMatrix * Local; public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;
        public Vector3 position { get { var m = localToWorldMatrix; return new Vector3(m.m03, m.m13, m.m23); } set => localPosition = ReferenceEquals(_p, null) ? value : _p.worldToLocalMatrix.MultiplyPoint3x4(value); }
        public Quaternion rotation { get => ReferenceEquals(_p, null) ? localRotation : _p.rotation * localRotation; set => localRotation = ReferenceEquals(_p, null) ? value : Quaternion.Inverse(_p.rotation) * value; }
        public Vector3 lossyScale { get { var s = localScale; for (var t = _p; !ReferenceEquals(t, null); t = t._p) s = Vector3.Scale(s, t.localScale); return s; } } public Vector3 localEulerAngles { set => localRotation = Quaternion.Euler(value); get => Vector3.zero; } public Vector3 eulerAngles { set => rotation = Quaternion.Euler(value); get => Vector3.zero; }
        public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); } public Vector3 up { get => rotation * Vector3.up; set => rotation = Quaternion.FromToRotation(Vector3.up, value); } public Vector3 right { get => rotation * Vector3.right; set => rotation = Quaternion.FromToRotation(Vector3.right, value); }
        public Vector3 TransformPoint(Vector3 p) => localToWorldMatrix.MultiplyPoint3x4(p); public Vector3 InverseTransformPoint(Vector3 p) => worldToLocalMatrix.MultiplyPoint3x4(p); public Vector3 TransformDirection(Vector3 d) => rotation * d; public Vector3 InverseTransformDirection(Vector3 d) => Quaternion.Inverse(rotation) * d; public Vector3 TransformVector(Vector3 d) => localToWorldMatrix.MultiplyVector(d); public Vector3 InverseTransformVector(Vector3 d) => worldToLocalMatrix.MultiplyVector(d);
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; } public Transform Find(string n) { var parts = n.Split('/'); Transform t = this; foreach (var s in parts) { t = t._kids.FirstOrDefault(k => k.gameObject.name == s); if (ReferenceEquals(t, null)) return null; } return t; } public bool IsChildOf(Transform o) { for (var t = this; !ReferenceEquals(t, null); t = t._p) if (ReferenceEquals(t, o)) return true; return false; }
        public void Rotate(Vector3 e) { localRotation = localRotation * Quaternion.Euler(e); } public void LookAt(Vector3 p) { rotation = Quaternion.LookRotation(p - position); } public void LookAt(Transform p) => LookAt(p.position); public void SetAsLastSibling() { }
    }
    public class RectTransform : Transform { public Vector2 anchorMin, anchorMax, pivot, sizeDelta, anchoredPosition, offsetMin, offsetMax; }

    // ---------------------------------------------------------------- Netze
    public class Mesh : Object
    {
        Vector3[] _v = new Vector3[0]; Vector3[] _n = new Vector3[0]; Vector4[] _t = new Vector4[0]; Color[] _c = new Color[0]; internal readonly Dictionary<int, (int dim, Vector4[] d)> _uv = new Dictionary<int, (int, Vector4[])>(); internal List<int[]> _tri = new List<int[]> { new int[0] }; BoneWeight[] _bw = new BoneWeight[0]; Matrix4x4[] _bp = new Matrix4x4[0];
        internal class Shape { public string Name; public List<(float w, Vector3[] v)> Frames = new List<(float, Vector3[])>(); } internal readonly List<Shape> _shapes = new List<Shape>(); public Rendering.IndexFormat indexFormat; public Bounds bounds;
        public Mesh Copy() { var m = new Mesh { name = name, _v = (Vector3[])_v.Clone(), _n = (Vector3[])_n.Clone(), _t = (Vector4[])_t.Clone(), _c = (Color[])_c.Clone(), _bw = (BoneWeight[])_bw.Clone(), _bp = (Matrix4x4[])_bp.Clone(), indexFormat = indexFormat, bounds = bounds, _tri = _tri.Select(x => (int[])x.Clone()).ToList() }; foreach (var k in _uv) m._uv[k.Key] = (k.Value.dim, (Vector4[])k.Value.d.Clone()); foreach (var s in _shapes) { var c = new Shape { Name = s.Name }; c.Frames.AddRange(s.Frames.Select(f => (f.w, (Vector3[])f.v.Clone()))); m._shapes.Add(c); } return m; }
        public int vertexCount => _v.Length; void Check(int n, string what) { if (n != 0 && n != _v.Length) throw new ArgumentException($"Mesh {name}: {what} hat {n} statt {_v.Length} Werte"); }
        public Vector3[] vertices { get => (Vector3[])_v.Clone(); set { if (_v.Length != value.Length && _tri.Any(t => t.Any(i => i >= value.Length))) throw new ArgumentException($"Mesh {name}: Dreiecke außerhalb der Ecken"); _v = (Vector3[])value.Clone(); } } public Vector3[] normals { get => (Vector3[])_n.Clone(); set { Check(value.Length, "normals"); _n = (Vector3[])value.Clone(); } } public Vector4[] tangents { get => (Vector4[])_t.Clone(); set { Check(value.Length, "tangents"); _t = (Vector4[])value.Clone(); } } public Color[] colors { get => (Color[])_c.Clone(); set { Check(value.Length, "colors"); _c = (Color[])value.Clone(); } }
        public Vector2[] uv { get => _uv.TryGetValue(0, out var u) ? u.d.Select(x => new Vector2(x.x, x.y)).ToArray() : new Vector2[0]; set => SetUVs(0, value.ToList()); }
        public BoneWeight[] boneWeights { get => (BoneWeight[])_bw.Clone(); set { Check(value.Length, "boneWeights"); _bw = (BoneWeight[])value.Clone(); } } public Matrix4x4[] bindposes { get => (Matrix4x4[])_bp.Clone(); set => _bp = (Matrix4x4[])value.Clone(); }
        public int subMeshCount { get => _tri.Count; set { while (_tri.Count < value) _tri.Add(new int[0]); while (_tri.Count > value) _tri.RemoveAt(_tri.Count - 1); } }
        void SetTri(int[] t, int s) { if (s >= _tri.Count) throw new ArgumentException($"Mesh {name}: Teilnetz {s} gibt es nicht (subMeshCount {_tri.Count})"); foreach (int i in t) if (i < 0 || i >= _v.Length) throw new ArgumentException($"Mesh {name}: Index {i} außerhalb"); if (_v.Length > 65535 && indexFormat == Rendering.IndexFormat.UInt16) throw new ArgumentException($"Mesh {name}: {_v.Length} Ecken, aber 16-Bit-Indizes"); _tri[s] = (int[])t.Clone(); }
        public void SetTriangles(int[] t, int s) => SetTri(t, s); public void SetTriangles(List<int> t, int s) => SetTri(t.ToArray(), s); public int[] GetTriangles(int s) => (int[])_tri[s].Clone(); public int[] triangles { get => _tri.SelectMany(x => x).ToArray(); set { subMeshCount = 1; SetTri(value, 0); } } public void SetIndices(int[] t, MeshTopology m, int s) => SetTri(t, s); public uint GetIndexCount(int s) => (uint)_tri[s].Length;
        public void SetVertices(List<Vector3> v) => vertices = v.ToArray(); public void SetVertices(Vector3[] v) => vertices = v; public void SetNormals(List<Vector3> v) => normals = v.ToArray(); public void SetNormals(Vector3[] v) => normals = v; public void SetColors(List<Color> v) => colors = v.ToArray(); public void SetTangents(List<Vector4> v) => tangents = v.ToArray();
        public void SetUVs(int ch, List<Vector2> u) { Check(u.Count, "uv" + ch); _uv[ch] = (2, u.Select(x => new Vector4(x.x, x.y, 0, 0)).ToArray()); } public void SetUVs(int ch, List<Vector3> u) { Check(u.Count, "uv" + ch); _uv[ch] = (3, u.Select(x => new Vector4(x.x, x.y, x.z, 0)).ToArray()); } public void SetUVs(int ch, List<Vector4> u) { Check(u.Count, "uv" + ch); _uv[ch] = (4, u.ToArray()); } public void SetUVs(int ch, Vector2[] u) => SetUVs(ch, u.ToList()); public void SetUVs(int ch, Vector3[] u) => SetUVs(ch, u.ToList()); public void SetUVs(int ch, Vector4[] u) => SetUVs(ch, u.ToList());
        public void GetUVs(int ch, List<Vector2> o) { o.Clear(); if (_uv.TryGetValue(ch, out var u)) o.AddRange(u.d.Select(x => new Vector2(x.x, x.y))); } public void GetUVs(int ch, List<Vector3> o) { o.Clear(); if (_uv.TryGetValue(ch, out var u)) o.AddRange(u.d.Select(x => new Vector3(x.x, x.y, x.z))); } public void GetUVs(int ch, List<Vector4> o) { o.Clear(); if (_uv.TryGetValue(ch, out var u)) o.AddRange(u.d); }
        public int blendShapeCount => _shapes.Count; public string GetBlendShapeName(int i) => _shapes[i].Name; public int GetBlendShapeIndex(string n) => _shapes.FindIndex(s => s.Name == n); public int GetBlendShapeFrameCount(int i) => _shapes[i].Frames.Count; public float GetBlendShapeFrameWeight(int i, int f) => _shapes[i].Frames[f].w; public void ClearBlendShapes() => _shapes.Clear();
        public void AddBlendShapeFrame(string n, float w, Vector3[] dv, Vector3[] dn, Vector3[] dt) { if (dv.Length != _v.Length) throw new ArgumentException($"Mesh {name}: Blendshape {n} hat {dv.Length} statt {_v.Length} Werte"); var s = _shapes.FirstOrDefault(x => x.Name == n); if (s == null) _shapes.Add(s = new Shape { Name = n }); s.Frames.Add((w, (Vector3[])dv.Clone())); }
        public void GetBlendShapeFrameVertices(int i, int f, Vector3[] dv, Vector3[] dn, Vector3[] dt) { if (dv.Length != _v.Length) throw new ArgumentException($"Mesh {name}: Blendshape-Feld hat {dv.Length} statt {_v.Length} Werte"); Array.Copy(_shapes[i].Frames[f].v, dv, dv.Length); }
        public void Clear(bool keep = true) { _v = new Vector3[0]; _n = new Vector3[0]; _t = new Vector4[0]; _c = new Color[0]; _uv.Clear(); _bw = new BoneWeight[0]; _tri = new List<int[]> { new int[0] }; } public void MarkDynamic() { } public void UploadMeshData(bool b) { } public void Optimize() { }
        internal static Vector3[] Normals(Vector3[] v, List<int[]> tri) { var n = new Vector3[v.Length]; foreach (var t in tri) for (int k = 0; k + 2 < t.Length; k += 3) { var a = v[t[k]]; var f = Vector3.Cross(v[t[k + 1]] - a, v[t[k + 2]] - a); n[t[k]] += f; n[t[k + 1]] += f; n[t[k + 2]] += f; } for (int i = 0; i < n.Length; i++) { float m = n[i].magnitude; n[i] = m > 1e-20f ? n[i] / m : Vector3.up; } return n; }
        public void RecalculateNormals() { _n = Normals(_v, _tri); } public void RecalculateTangents() { } public void RecalculateBounds() { if (_v.Length == 0) return; var a = _v[0]; var b = _v[0]; foreach (var p in _v) { a = Vector3.Min(a, p); b = Vector3.Max(b, p); } bounds = new Bounds((a + b) / 2, b - a); }
        internal Vector3[] V => _v; internal Vector3[] N => _n; internal Color[] C => _c; internal BoneWeight[] BW => _bw; internal Matrix4x4[] BP => _bp;
    }
    public enum MeshTopology { Triangles, Lines, LineStrip, Points, Quads }
    static class Primitives
    {
        static readonly Dictionary<PrimitiveType, Mesh> _m = new Dictionary<PrimitiveType, Mesh>();
        public static Mesh Get(PrimitiveType t)
        {
            if (_m.TryGetValue(t, out var m)) return m; var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector2>(); var i = new List<int>();
            Action<Vector3, Vector3, Vector3> Quad = (c, a, b) => { int o = v.Count; var nn = Vector3.Cross(a, b).normalized; for (int q = 0; q < 4; q++) { float s = q == 1 || q == 2 ? 1 : -1, r = q >= 2 ? 1 : -1; v.Add(c + a * s + b * r); n.Add(nn); u.Add(new Vector2((s + 1) / 2f, (r + 1) / 2f)); } i.AddRange(new[] { o, o + 1, o + 2, o, o + 2, o + 3 }); };
            if (t == PrimitiveType.Cube) foreach (var w in new[] { new[] { Vector3.up, Vector3.forward, Vector3.right }, new[] { Vector3.down, Vector3.right, Vector3.forward }, new[] { Vector3.right, Vector3.up, Vector3.forward }, new[] { Vector3.left, Vector3.forward, Vector3.up }, new[] { Vector3.forward, Vector3.right, Vector3.up }, new[] { Vector3.back, Vector3.up, Vector3.right } }) Quad(w[0] * 0.5f, w[1] * 0.5f, w[2] * 0.5f);
            else if (t == PrimitiveType.Plane) Quad(Vector3.zero, Vector3.forward * 5, Vector3.right * 5); else if (t == PrimitiveType.Quad) Quad(Vector3.zero, Vector3.up * 0.5f, Vector3.right * 0.5f);
            else if (t == PrimitiveType.Sphere) { const int S = 32, R = 16; for (int r = 0; r <= R; r++) for (int s = 0; s <= S; s++) { float th = Mathf.PI * r / R, ph = 2 * Mathf.PI * s / S; var p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)); v.Add(p * 0.5f); n.Add(p); u.Add(new Vector2(s / (float)S, 1 - r / (float)R)); } for (int r = 0; r < R; r++) for (int s = 0; s < S; s++) { int a = r * (S + 1) + s, b = a + S + 1; i.AddRange(new[] { a, a + 1, b, a + 1, b + 1, b }); } }
            else { const int S = 24; bool cap = t == PrimitiveType.Capsule; for (int s = 0; s <= S; s++) { float ph = 2 * Mathf.PI * s / S; var d = new Vector3(Mathf.Cos(ph), 0, Mathf.Sin(ph)); foreach (float y in new[] { -1f, 1f }) { v.Add(d * 0.5f + Vector3.up * y); n.Add(d); u.Add(new Vector2(s / (float)S, (y + 1) / 2)); } } for (int s = 0; s < S; s++) { int a = 2 * s; i.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); } foreach (float y in new[] { -1f, 1f }) { int c = v.Count; v.Add(Vector3.up * y); n.Add(Vector3.up * y); u.Add(new Vector2(.5f, .5f)); for (int s = 0; s <= S; s++) { float ph = 2 * Mathf.PI * s / S; v.Add(new Vector3(Mathf.Cos(ph) * .5f, y, Mathf.Sin(ph) * .5f)); n.Add(Vector3.up * y); u.Add(new Vector2(.5f + Mathf.Cos(ph) / 2, .5f + Mathf.Sin(ph) / 2)); } for (int s = 0; s < S; s++) i.AddRange(y > 0 ? new[] { c, c + 2 + s, c + 1 + s } : new[] { c, c + 1 + s, c + 2 + s }); } }
            m = new Mesh { name = t.ToString() }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(i, 0); m.RecalculateBounds(); _m[t] = m; return m;
        }
    }

    // ---------------------------------------------------------------- Material, Renderer
    public class Texture : Object { public int width, height; public FilterMode filterMode = FilterMode.Bilinear; public TextureWrapMode wrapMode; public int anisoLevel; public virtual int mipmapCount => 1; }
    public enum TextureFormat { RGBA32, RGB24, Alpha8, R8, RFloat, RGBAHalf, RGBAFloat, RG16, ARGB32 } public enum FilterMode { Point, Bilinear, Trilinear } public enum TextureWrapMode { Repeat, Clamp, Mirror }
    public class Texture2D : Texture
    {
        public Color[] Px; public bool linear; public Texture2D(int w, int h) : this(w, h, TextureFormat.RGBA32, true) { } public Texture2D(int w, int h, TextureFormat f, bool mip) : this(w, h, f, mip, false) { } public Texture2D(int w, int h, TextureFormat f, bool mip, bool linear) { width = w; height = h; Px = new Color[w * h]; this.linear = linear; }
        public void SetPixel(int x, int y, Color c) { Px[((y % height + height) % height) * width + ((x % width + width) % width)] = c; } public Color GetPixel(int x, int y) => Px[y * width + x]; public void SetPixels(Color[] c) { if (c.Length != Px.Length) throw new ArgumentException("SetPixels: Länge"); Px = (Color[])c.Clone(); } public void SetPixels32(Color32[] c) { if (c.Length != Px.Length) throw new ArgumentException("SetPixels32: Länge"); Px = c.Select(q => new Color(q.r / 255f, q.g / 255f, q.b / 255f, q.a / 255f)).ToArray(); } public Color[] GetPixels() => (Color[])Px.Clone(); public void Apply(bool m = true, bool r = false) { } public static Texture2D whiteTexture => new Texture2D(1, 1) { Px = new[] { Color.white } };
    }
    public class RenderTexture : Texture { }
    public class Shader : Object
    {
        public bool isSupported = true; public string Path; internal HashSet<string> Props = new HashSet<string>(); internal HashSet<string> ColorProps = new HashSet<string>(); static readonly Dictionary<string, Shader> _byName = new Dictionary<string, Shader>(); static readonly Dictionary<string, int> _ids = new Dictionary<string, int>(); internal static readonly List<string> Names = new List<string>();
        public static int PropertyToID(string n) { if (!_ids.TryGetValue(n, out int i)) { i = Names.Count; _ids[n] = i; Names.Add(n); } return i; }
        internal static Shader FromFile(string path) { var s = File.ReadAllText(path); string nm = System.Text.RegularExpressions.Regex.Match(s, "Shader\\s+\"([^\"]+)\"").Groups[1].Value; if (_byName.TryGetValue(nm, out var e)) return e; var sh = new Shader { name = nm, Path = path }; int a = s.IndexOf("Properties"), b = s.IndexOf("SubShader"); if (a >= 0 && b > a) foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(s.Substring(a, b - a), "(?m)^\\s*(?:\\[[^\\]]*\\]\\s*)*([A-Za-z_]\\w*)\\s*\\(\\s*\"[^\"]*\"\\s*,\\s*([A-Za-z0-9]+)")) { sh.Props.Add(m.Groups[1].Value); if (m.Groups[2].Value == "Color") sh.ColorProps.Add(m.Groups[1].Value); } _byName[nm] = sh; return sh; }
        public static Shader Find(string n) { if (_byName.TryGetValue(n, out var s)) return s; if (n.StartsWith("Universal Render Pipeline/")) { var f = System.IO.Path.Combine(Application.urp, "Shaders", n.Substring(26) + ".shader"); if (n.EndsWith("Particles/Unlit")) f = System.IO.Path.Combine(Application.urp, "Shaders/Particles/ParticlesUnlit.shader"); if (File.Exists(f)) return FromFile(f); } foreach (var f in Directory.GetFiles(Application.resources, "*.shader")) FromFile(f); return _byName.TryGetValue(n, out s) ? s : null; }
        public static readonly Dictionary<string, object> Globals = new Dictionary<string, object>(); public static void SetGlobalFloat(string n, float v) => Globals[n] = v; public static void SetGlobalVector(string n, Vector4 v) => Globals[n] = v; public static void SetGlobalTexture(string n, Texture v) => Globals[n] = v; public static void SetGlobalFloat(int n, float v) => Globals[Names[n]] = v; public static void SetGlobalVector(int n, Vector4 v) => Globals[Names[n]] = v; public static void SetGlobalTexture(int n, Texture v) => Globals[Names[n]] = v;
    }
    public class PropertyBag : Object
    {
        public readonly Dictionary<string, object> P = new Dictionary<string, object>(); static string N(int i) => Shader.Names[i];
        public void SetFloat(string n, float v) => P[n] = v; public void SetInt(string n, int v) => P[n] = (float)v; public void SetInteger(string n, int v) => P[n] = (float)v; public void SetColor(string n, Color v) => P[n] = (Vector4)v.linear; public void SetVector(string n, Vector4 v) => P[n] = v; public void SetTexture(string n, Texture v) => P[n] = v; public void SetVectorArray(string n, Vector4[] v) => P[n] = (Vector4[])v.Clone(); public void SetMatrix(string n, Matrix4x4 v) => P[n] = v;
        public void SetFloat(int n, float v) => SetFloat(N(n), v); public void SetInt(int n, int v) => SetInt(N(n), v); public void SetColor(int n, Color v) => SetColor(N(n), v); public void SetVector(int n, Vector4 v) => SetVector(N(n), v); public void SetTexture(int n, Texture v) => SetTexture(N(n), v); public void SetVectorArray(int n, Vector4[] v) => SetVectorArray(N(n), v);
        public float GetFloat(string n) => P.TryGetValue(n, out var v) && v is float f ? f : 0; public Vector4 GetVector(string n) => P.TryGetValue(n, out var v) && v is Vector4 f ? f : default(Vector4);
    }
    public class MaterialPropertyBlock : PropertyBag { public void Clear() => P.Clear(); public bool isEmpty => P.Count == 0; }
    public enum MaterialGlobalIlluminationFlags { None, RealtimeEmissive, BakedEmissive, EmissiveIsBlack }
    public class Material : PropertyBag
    {
        public Shader shader; public int renderQueue = -1; public MaterialGlobalIlluminationFlags globalIlluminationFlags; public readonly HashSet<string> Keywords = new HashSet<string>(); public bool enableInstancing;
        Color _gamma = Color.white; public Material(Shader s) { if (ReferenceEquals(s, null)) throw new ArgumentNullException("Material: Shader fehlt"); shader = s; name = s.name; } public Material(Material m) { shader = m.shader; name = m.name; renderQueue = m.renderQueue; _gamma = m._gamma; foreach (var k in m.P) P[k.Key] = k.Value; foreach (var k in m.Keywords) Keywords.Add(k); }
        public Color color { get => _gamma; set { _gamma = value; SetColor(shader.Props.Contains("_BaseColor") ? "_BaseColor" : "_Color", value); } } public Texture mainTexture { set => SetTexture("_BaseMap", value); get => P.TryGetValue("_BaseMap", out var t) ? (Texture)t : null; } public Vector2 mainTextureScale { set => P["_BaseMap_ST"] = new Vector4(value.x, value.y, 0, 0); }
        public bool HasProperty(string n) => shader.Props.Contains(n); public bool HasProperty(int n) => HasProperty(Shader.Names[n]); public void EnableKeyword(string k) => Keywords.Add(k); public void DisableKeyword(string k) => Keywords.Remove(k); public bool IsKeywordEnabled(string k) => Keywords.Contains(k); public void SetOverrideTag(string a, string b) { } public void SetPass(int i) { }
    }
    public class Renderer : Component
    {
        public bool enabled = true; public Material[] sharedMaterials = new Material[0]; public Material sharedMaterial { get => sharedMaterials.Length > 0 ? sharedMaterials[0] : null; set => sharedMaterials = new[] { value }; } public Material material { get { if (sharedMaterials.Length > 0) sharedMaterials[0] = new Material(sharedMaterials[0]); return sharedMaterial; } set => sharedMaterial = value; } public Material[] materials { get => sharedMaterials; set => sharedMaterials = value; }
        public Rendering.ShadowCastingMode shadowCastingMode = Rendering.ShadowCastingMode.On; public bool receiveShadows = true; public int sortingOrder; public Bounds bounds; internal readonly Dictionary<int, Dictionary<string, object>> Blocks = new Dictionary<int, Dictionary<string, object>>();
        public void SetPropertyBlock(MaterialPropertyBlock b) => SetPropertyBlock(b, -1); public void SetPropertyBlock(MaterialPropertyBlock b, int i) { Blocks[i] = b == null ? new Dictionary<string, object>() : new Dictionary<string, object>(b.P); } public void GetPropertyBlock(MaterialPropertyBlock b) => GetPropertyBlock(b, -1); public void GetPropertyBlock(MaterialPropertyBlock b, int i) { b.P.Clear(); if (Blocks.TryGetValue(i, out var d)) foreach (var k in d) b.P[k.Key] = k.Value; }
    }
    public class MeshRenderer : Renderer { }
    public class MeshFilter : Component { public Mesh sharedMesh; public Mesh mesh { get => sharedMesh; set => sharedMesh = value; } }
    public class SkinQualityDummy { }
    public enum SkinQuality { Auto, Bone1, Bone2, Bone4 }
    public class SkinnedMeshRenderer : Renderer
    {
        public Mesh sharedMesh; public Transform[] bones = new Transform[0]; public Transform rootBone; public bool updateWhenOffscreen; public SkinQuality quality; readonly Dictionary<int, float> _w = new Dictionary<int, float>(); public Bounds localBounds;
        public void SetBlendShapeWeight(int i, float w) { if (i < 0 || i >= sharedMesh.blendShapeCount) throw new ArgumentException($"{name}: Blendshape {i} gibt es nicht"); _w[i] = w; } public float GetBlendShapeWeight(int i) => _w.TryGetValue(i, out float w) ? w : 0;
        /// <summary>Ecken und Normalen in Weltkoordinaten (Blendshapes, dann höchstens 4 Knochen je Ecke).</summary>
        public void Posed(out Vector3[] v, out Vector3[] n)
        {
            var m = sharedMesh; v = m.vertices; n = m.normals; if (n.Length != v.Length) n = Mesh.Normals(v, m._tri);
            for (int s = 0; s < m.blendShapeCount; s++) { float w = GetBlendShapeWeight(s); if (w == 0) continue; var f = m._shapes[s].Frames[m._shapes[s].Frames.Count - 1]; float k = w / f.w; for (int i = 0; i < v.Length; i++) v[i] += f.v[i] * k; }
            var bp = m.BP; var bm = new Matrix4x4[bones.Length]; for (int b = 0; b < bones.Length; b++) bm[b] = (bones[b] != null ? bones[b].localToWorldMatrix : Matrix4x4.identity) * (b < bp.Length ? bp[b] : Matrix4x4.identity);
            var bw = m.BW; if (bw.Length != v.Length) { var l = transform.localToWorldMatrix; for (int i = 0; i < v.Length; i++) { v[i] = l.MultiplyPoint3x4(v[i]); n[i] = l.MultiplyVector(n[i]).normalized; } return; }
            for (int i = 0; i < v.Length; i++)
            {
                var w = bw[i]; Vector3 p = Vector3.zero, q = Vector3.zero, a = v[i], b = n[i];
                Add(bm, w.boneIndex0, w.weight0, a, b, ref p, ref q); Add(bm, w.boneIndex1, w.weight1, a, b, ref p, ref q); Add(bm, w.boneIndex2, w.weight2, a, b, ref p, ref q); Add(bm, w.boneIndex3, w.weight3, a, b, ref p, ref q);
                v[i] = p; float mg = q.magnitude; n[i] = mg > 1e-12f ? q / mg : Vector3.up;
            }
        }
        public Vector4[] PosedTangents()
        {
            var m = sharedMesh; var t = m.tangents; if (t.Length != m.vertexCount || m.BW.Length != t.Length) return new Vector4[0]; var bp = m.BP;
            for (int i = 0; i < t.Length; i++) { int b = m.BW[i].boneIndex0; var d = (bones[b].localToWorldMatrix * bp[b]).MultiplyVector(new Vector3(t[i].x, t[i].y, t[i].z)).normalized; t[i] = new Vector4(d.x, d.y, d.z, t[i].w); }
            return t;
        }
        static void Add(Matrix4x4[] bm, int b, float x, Vector3 v, Vector3 n, ref Vector3 p, ref Vector3 q) { if (x <= 0) return; p += bm[b].MultiplyPoint3x4(v) * x; q += bm[b].MultiplyVector(n) * x; }
        public void BakeMesh(Mesh o) => BakeMesh(o, false);
        public void BakeMesh(Mesh o, bool useScale) { Posed(out var v, out var n); var t = transform; var inv = (useScale ? t.localToWorldMatrix : Matrix4x4.TRS(t.position, t.rotation, Vector3.one)).inverse; for (int i = 0; i < v.Length; i++) { v[i] = inv.MultiplyPoint3x4(v[i]); n[i] = inv.MultiplyVector(n[i]).normalized; } o.Clear(); o.indexFormat = sharedMesh.indexFormat; o.vertices = v; o.normals = n; o.subMeshCount = sharedMesh.subMeshCount; for (int s = 0; s < sharedMesh.subMeshCount; s++) o.SetTriangles(sharedMesh.GetTriangles(s), s); }
    }
    public class LineRenderer : Renderer { public int positionCount; public float startWidth, endWidth, widthMultiplier; public void SetPosition(int i, Vector3 p) { } public void SetPositions(Vector3[] p) { } public bool useWorldSpace; public Color startColor, endColor; }
    public enum LightType { Spot, Directional, Point, Area, Rectangle = 3, Disc = 4 } public enum LightShadows { None, Hard, Soft }
    public class Light : Behaviour { public LightType type = LightType.Point; public float intensity = 1, range = 10, spotAngle = 30, innerSpotAngle = 21.8f, shadowStrength = 1, shadowBias = 0.05f, shadowNormalBias = 0.4f, shadowNearPlane = 0.2f; public Color color = Color.white; public LightShadows shadows; public Rendering.LightShadowResolution shadowResolution; public float bounceIntensity; }
    public enum CameraClearFlags { Skybox, SolidColor, Depth, Nothing }
    public class Camera : Behaviour { public static Camera main => FindAnyObjectByType<Camera>(); public float fieldOfView = 60, nearClipPlane = 0.3f, farClipPlane = 1000; public CameraClearFlags clearFlags; public Color backgroundColor; public bool allowHDR; public Ray ScreenPointToRay(Vector3 p) => new Ray(transform.position, transform.forward); }
    public class ReflectionProbe : Behaviour { public Rendering.ReflectionProbeMode mode; public Rendering.ReflectionProbeRefreshMode refreshMode; public Rendering.ReflectionProbeTimeSlicingMode timeSlicingMode; public Vector3 size, center; public bool boxProjection, hdr; public float intensity = 1; public int resolution = 128; public int RenderProbe() => 0; }
    public static class RenderSettings { public static Rendering.AmbientMode ambientMode; public static Color ambientSkyColor, ambientEquatorColor, ambientGroundColor, ambientLight, fogColor; public static bool fog; public static float fogDensity, reflectionIntensity = 1; public static Material skybox; }

    // ---------------------------------------------------------------- Kollider: nur Strahlen auf Quader und Netze
    public class Collider : Component { public bool enabled = true, isTrigger; public Bounds bounds; }
    public class BoxCollider : Collider { public Vector3 center, size = Vector3.one; } public class SphereCollider : Collider { public Vector3 center; public float radius = 0.5f; } public class CapsuleCollider : Collider { public Vector3 center; public float radius = 0.5f, height = 2; public int direction = 1; } public class MeshCollider : Collider { public Mesh sharedMesh; public bool convex; }
    public struct RaycastHit { public Vector3 point, normal; public float distance; public Collider collider; public Transform transform => collider.transform; public int triangleIndex; }
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }
    public static class Physics
    {
        public static void SyncTransforms() { } public static Vector3 gravity = new Vector3(0, -9.81f, 0);
        public static RaycastHit[] RaycastAll(Vector3 o, Vector3 d, float max = 1e9f, int mask = -1, QueryTriggerInteraction q = 0)
        {
            d = d.normalized; var hits = new List<RaycastHit>();
            foreach (var g in GameObject.All.ToArray()) { if (!g.activeInHierarchy || (mask & (1 << g.layer)) == 0) continue; foreach (var c in g._comps.OfType<Collider>()) if (c.enabled && Hit(c, o, d, max, out var h)) hits.Add(h); } return hits.ToArray();
        }
        public static bool Raycast(Vector3 o, Vector3 d, out RaycastHit hit, float max = 1e9f, int mask = -1, QueryTriggerInteraction q = 0) { var h = RaycastAll(o, d, max, mask, q); hit = default(RaycastHit); if (h.Length == 0) return false; hit = h.OrderBy(x => x.distance).First(); return true; } public static bool Raycast(Ray r, out RaycastHit hit, float max = 1e9f, int mask = -1) => Raycast(r.origin, r.direction, out hit, max, mask); public static bool Raycast(Vector3 o, Vector3 d, float max = 1e9f, int mask = -1) => Raycast(o, d, out _, max, mask);
        static bool Hit(Collider c, Vector3 o, Vector3 d, float max, out RaycastHit h)
        {
            h = default(RaycastHit); var w2l = c.transform.worldToLocalMatrix; Vector3 lo = w2l.MultiplyPoint3x4(o), ld = w2l.MultiplyVector(d); float best = max; Vector3 nl = Vector3.zero; bool ok = false;
            Vector3 ce = Vector3.zero, si = Vector3.zero; if (c is BoxCollider b) { ce = b.center; si = b.size; } else if (c is CapsuleCollider k) { ce = k.center; si = new Vector3(k.radius * 2, k.height, k.radius * 2); }
            if (si != Vector3.zero) { float t0 = -1e30f, t1 = 1e30f; int ax = -1; for (int a = 0; a < 3; a++) { float mn = ce[a] - si[a] / 2, mx = ce[a] + si[a] / 2; if (Math.Abs(ld[a]) < 1e-12f) { if (lo[a] < mn || lo[a] > mx) return false; continue; } float p = (mn - lo[a]) / ld[a], q = (mx - lo[a]) / ld[a]; if (p > q) { var s = p; p = q; q = s; } if (p > t0) { t0 = p; ax = a; } t1 = Math.Min(t1, q); } if (t0 <= t1 && t0 >= 0 && t0 <= best && ax >= 0) { best = t0; nl[ax] = -Math.Sign(ld[ax]); ok = true; } }
            else if (c is MeshCollider mc && mc.sharedMesh != null) { var v = mc.sharedMesh.V; foreach (var t in mc.sharedMesh._tri) for (int i = 0; i + 2 < t.Length; i += 3) { var a = v[t[i]]; var e1 = v[t[i + 1]] - a; var e2 = v[t[i + 2]] - a; var p = Vector3.Cross(ld, e2); float det = Vector3.Dot(e1, p); if (det <= 1e-14f) continue; var s = lo - a; float u = Vector3.Dot(s, p) / det; if (u < 0 || u > 1) continue; var q = Vector3.Cross(s, e1); float w = Vector3.Dot(ld, q) / det; if (w < 0 || u + w > 1) continue; float tt = Vector3.Dot(e2, q) / det; if (tt >= 0 && tt < best) { best = tt; nl = Vector3.Cross(e1, e2).normalized; ok = true; } } }
            if (!ok) return false; h = new RaycastHit { distance = best, point = o + d * best, collider = c, normal = w2l.transpose.MultiplyVector(nl).normalized }; return true;
        }
    }
    public class Rigidbody : Component { public Vector3 position, linearVelocity, velocity, angularVelocity; public Quaternion rotation; public float mass; public bool isKinematic, useGravity; }
    public class PhysicsMaterial : Object { }

    // ---------------------------------------------------------------- Partikel (nur Hülle)
    public enum ParticleSystemSimulationSpace { Local, World } public enum ParticleSystemStopBehavior { StopEmitting, StopEmittingAndClear } public enum ParticleSystemCollisionType { Planes, World } public enum ParticleSystemRenderMode { Billboard, Stretch, HorizontalBillboard, VerticalBillboard, Mesh, None }
    public class ParticleSystem : Component
    {
        public struct MinMaxCurve { public float a, b; public MinMaxCurve(float x) { a = b = x; } public MinMaxCurve(float x, float y) { a = x; b = y; } public static implicit operator MinMaxCurve(float f) => new MinMaxCurve(f); } public struct MinMaxGradient { public static implicit operator MinMaxGradient(Color c) => new MinMaxGradient(); }
        public class MainModule { public bool loop, playOnAwake; public MinMaxCurve startLifetime, startSize, startSpeed, gravityModifier; public MinMaxGradient startColor; public ParticleSystemSimulationSpace simulationSpace; public int maxParticles; } public class EmissionModule { public bool enabled; public MinMaxCurve rateOverTime; } public class ShapeModule { public bool enabled; }
        public class LimitVelocityOverLifetimeModule { public bool enabled; public MinMaxCurve limit; public MinMaxCurve drag; public bool multiplyDragByParticleVelocity, multiplyDragByParticleSize; } public class CollisionModule { public bool enabled, sendCollisionMessages; public ParticleSystemCollisionType type; public MinMaxCurve lifetimeLoss, bounce, dampen; public LayerMask collidesWith; }
        public MainModule main = new MainModule(); public EmissionModule emission = new EmissionModule(); public ShapeModule shape = new ShapeModule(); public LimitVelocityOverLifetimeModule limitVelocityOverLifetime = new LimitVelocityOverLifetimeModule(); public CollisionModule collision = new CollisionModule();
        public struct EmitParams { public Vector3 position, velocity; public bool applyShapeToPosition; public float startSize, startLifetime; } public static readonly List<EmitParams> Emitted = new List<EmitParams>(); public void Emit(EmitParams p, int n) { Emitted.Add(p); } public void Play(bool c = true) { } public void Stop(bool c = true, ParticleSystemStopBehavior b = 0) { } public int particleCount => 0;
    }
    public class ParticleSystemRenderer : Renderer { public ParticleSystemRenderMode renderMode; public float lengthScale, velocityScale; public Mesh mesh; }
    public struct LayerMask { public int value; public static implicit operator int(LayerMask m) => m.value; public static implicit operator LayerMask(int v) => new LayerMask { value = v }; public static int NameToLayer(string s) => 0; }

    // ---------------------------------------------------------------- Umgebung
    public static class Application { public static string streamingAssetsPath, resources, urp, persistentDataPath = "/tmp", dataPath = "/tmp", version = "offline"; public static bool isPlaying = true, isEditor = false; public static int targetFrameRate; public static event Action quitting; public static void Quit() { } }
    public static class Time { public static float deltaTime = 0.02f, time, timeScale = 1, unscaledDeltaTime = 0.02f, unscaledTime, fixedDeltaTime = 0.02f; public static int frameCount; }
    public static class Debug { public static bool Quiet; public static void Log(object o) { if (!Quiet) Console.WriteLine("  " + o); } public static void LogWarning(object o) { Console.WriteLine("  WARNUNG " + o); } public static void LogError(object o) { Console.WriteLine("  FEHLER " + o); } public static void LogException(Exception e) { Console.WriteLine("  FEHLER " + e); } }
    public static class Input { public static Vector3 mousePosition; public static bool GetKeyDown(KeyCode k) => false; public static bool GetKey(KeyCode k) => false; public static bool GetMouseButton(int i) => false; public static float GetAxis(string s) => 0; } public enum KeyCode { None, A, D, E, F, G, H, M, Q, S, T, V, W, Escape, Space, LeftShift }
    public static class PlayerPrefs { static readonly Dictionary<string, object> d = new Dictionary<string, object>(); public static int GetInt(string k, int v = 0) => d.TryGetValue(k, out var x) ? (int)x : v; public static float GetFloat(string k, float v = 0) => d.TryGetValue(k, out var x) ? (float)x : v; public static string GetString(string k, string v = "") => d.TryGetValue(k, out var x) ? (string)x : v; public static void SetInt(string k, int v) => d[k] = v; public static void SetFloat(string k, float v) => d[k] = v; public static void SetString(string k, string v) => d[k] = v; public static void Save() { } public static bool HasKey(string k) => d.ContainsKey(k); }
    public static class Resources { public static T Load<T>(string n) where T : Object { if (typeof(T) == typeof(Shader)) { var f = System.IO.Path.Combine(Application.resources, n + ".shader"); return File.Exists(f) ? (T)(Object)Shader.FromFile(f) : null; } return null; } }
    public static class JsonUtility
    {
        public static T FromJson<T>(string s) { using (var m = new MemoryStream(Encoding.UTF8.GetBytes(s))) return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(m); }
        public static string ToJson(object o, bool pretty = false) { using (var m = new MemoryStream()) { new DataContractJsonSerializer(o.GetType()).WriteObject(m, o); return Encoding.UTF8.GetString(m.ToArray()); } }
    }
    public class AudioClip : Object { } public class AudioSource : Behaviour { public AudioClip clip; public float volume; public void Play() { } public void PlayOneShot(AudioClip c, float v = 1) { } }

    // ---------------------------------------------------------------- Attribute
    public class SerializeField : Attribute { } public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } } public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } } public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } } public class TextAreaAttribute : Attribute { public TextAreaAttribute(int a = 0, int b = 0) { } } public class HideInInspector : Attribute { }
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)] public class RequireComponent : Attribute { public RequireComponent(Type t) { } } public class DisallowMultipleComponent : Attribute { } public class DefaultExecutionOrder : Attribute { public DefaultExecutionOrder(int i) { } } public class ContextMenu : Attribute { public ContextMenu(string s) { } }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, SubsystemRegistration } public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t = 0) { } }
}
namespace UnityEngine.Rendering
{
    public enum IndexFormat { UInt16, UInt32 } public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly } public enum AmbientMode { Skybox, Trilight, Flat = 3, Custom = 4 } public enum ReflectionProbeMode { Baked, Realtime, Custom } public enum ReflectionProbeRefreshMode { OnAwake, EveryFrame, ViaScripting } public enum ReflectionProbeTimeSlicingMode { AllFacesAtOnce, IndividualFaces, NoTimeSlicing } public enum LightShadowResolution { FromQualitySettings = -1, Low, Medium, High, VeryHigh }
    public enum BlendMode { Zero, One, DstColor, SrcColor, OneMinusDstColor, SrcAlpha, OneMinusSrcColor, DstAlpha, OneMinusDstAlpha, SrcAlphaSaturate, OneMinusSrcAlpha } public enum CompareFunction { Disabled, Never, Less, Equal, LessEqual, Greater, NotEqual, GreaterEqual, Always } public enum RenderQueue { Background = 1000, Geometry = 2000, AlphaTest = 2450, Transparent = 3000, Overlay = 4000 }
}
namespace UnityEngine.SceneManagement { public struct Scene { public string name; public int buildIndex; } public static class SceneManager { public static Scene GetActiveScene() => new Scene(); public static void LoadScene(string n) { } public static void LoadScene(int n) { } } }
namespace UnityEngine.EventSystems { public class PointerEventData { } public interface IPointerClickHandler { void OnPointerClick(PointerEventData e); } }
namespace UnityEngine.UI { public class Graphic : MonoBehaviour { public Color color; } public class Image : Graphic { } }
namespace TMPro { public class TMP_Text : UnityEngine.UI.Graphic { public string text; public float fontSize; } }

using System.Collections.Generic;
using NotfallSIM.Rooms;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Aussehen der Innenraumteile: Lenkrad als Ring mit Speichen, Airbag als Kissen, Polster und Verkleidung mit runden Kanten.
    /// Getauscht wird nur das sichtbare Netz (auf den Einheitswürfel bezogen); Quader-Kollider, Größe und Physik bleiben gleich.
    /// </summary>
    public static class InteriorLook
    {
        static readonly Dictionary<string, Mesh> _cache = new Dictionary<string, Mesh>();

        public static void Apply(GameObject go, string name, Vector3 size)
        {
            var mf = go != null ? go.GetComponent<MeshFilter>() : null; if (mf == null || size.x <= 0 || size.y <= 0 || size.z <= 0) return;
            Mesh m; float smooth = 0.30f;
            if (name == "Lenkrad") { m = Cached("L", size, SteeringWheel); smooth = 0.35f; }
            else if (name == "Airbag") { m = Cached("A", size, Cushion); smooth = 0.12f; }
            else if (name == "Sitzpolster" || name.StartsWith("Lehne") || name == "Rückbank" || name == "Kopfstütze" || name == "Sitzbank") { m = RoundedBox.For(size, 0.035f); smooth = 0.18f; }
            else if (name == "Armaturenbrett") m = RoundedBox.For(size, 0.045f);
            else m = RoundedBox.For(size);
            if (m == null) return;
            mf.sharedMesh = m;
            var r = go.GetComponent<Renderer>(); if (r != null && r.sharedMaterial != null && r.sharedMaterial.HasProperty("_Smoothness")) r.sharedMaterial.SetFloat("_Smoothness", smooth);
        }

        static Mesh Cached(string kind, Vector3 size, System.Func<Vector3, Mesh> build)
        {
            string key = $"{kind} {size.x:0.000} {size.y:0.000} {size.z:0.000}"; Mesh m;
            if (!_cache.TryGetValue(key, out m) || m == null) _cache[key] = m = build(size);
            return m;
        }

        /// <summary>Netz in Metern sammeln und auf den Einheitswürfel beziehen (Normalen mit der Größe zurückgerechnet).</summary>
        class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>(), N = new List<Vector3>(); public readonly List<int> T = new List<int>();
            public void Grid(int nu, int nv, System.Func<int, int, Vector3> p, System.Func<int, int, Vector3> n)
            {
                int b = V.Count; for (int i = 0; i <= nu; i++) for (int j = 0; j <= nv; j++) { V.Add(p(i, j)); N.Add(n(i, j)); }
                for (int i = 0; i < nu; i++)
                    for (int j = 0; j < nv; j++)
                    {
                        int a = b + i * (nv + 1) + j, c = a + 1, d = a + nv + 1, e = d + 1;
                        // Umlauf so, dass die Fläche in Richtung der Normalen zeigt
                        var f = Vector3.Cross(V[d] - V[a], V[c] - V[a]) + Vector3.Cross(V[c] - V[e], V[d] - V[e]); bool flip = Vector3.Dot(f, N[a] + N[e]) < 0;
                        if (flip) { T.Add(a); T.Add(c); T.Add(d); T.Add(c); T.Add(e); T.Add(d); } else { T.Add(a); T.Add(d); T.Add(c); T.Add(c); T.Add(d); T.Add(e); }
                    }
            }
            public Mesh Mesh(string name, Vector3 size)
            {
                for (int i = 0; i < V.Count; i++) { V[i] = new Vector3(V[i].x / size.x, V[i].y / size.y, V[i].z / size.z); N[i] = new Vector3(N[i].x * size.x, N[i].y * size.y, N[i].z * size.z).normalized; }
                var m = new Mesh { name = name }; m.SetVertices(V); m.SetNormals(N); m.SetTriangles(T, 0); m.RecalculateBounds(); return m;
            }
        }

        /// <summary>Kranz 30 mm dick, Prallplatte und drei Speichen.</summary>
        static Mesh SteeringWheel(Vector3 size)
        {
            const float tube = 0.015f; const int U = 40, W = 10; float R = Mathf.Min(size.x, size.y) / 2 - tube; var b = new Builder();
            System.Func<int, Vector3> dir = i => new Vector3(Mathf.Cos(2 * Mathf.PI * i / U), Mathf.Sin(2 * Mathf.PI * i / U), 0);
            System.Func<int, int, Vector3> nt = (i, j) => { float a = 2 * Mathf.PI * j / W; return dir(i) * Mathf.Cos(a) + new Vector3(0, 0, Mathf.Sin(a)); };
            b.Grid(U, W, (i, j) => dir(i) * R + nt(i, j) * tube, nt);
            Ellipsoid(b, Vector3.zero, new Vector3(0.080f, 0.070f, 0.030f), 24, 10, 0.75f);
            foreach (float deg in new[] { 0f, 180f, 270f })
            {
                var d = new Vector3(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad), 0); var s = new Vector3(-d.y, d.x, 0);
                System.Func<int, int, Vector3> n = (i, j) => { float a = 2 * Mathf.PI * j / 8; return s * Mathf.Cos(a) + new Vector3(0, 0, Mathf.Sin(a)); };
                b.Grid(4, 8, (i, j) => { float a = 2 * Mathf.PI * j / 8; return d * Mathf.Lerp(0.05f, R, i / 4f) + s * (Mathf.Cos(a) * Mathf.Lerp(0.026f, 0.016f, i / 4f)) + new Vector3(0, 0, Mathf.Sin(a) * 0.009f); }, n);
            }
            return b.Mesh("Lenkrad", size);
        }

        /// <summary>Gefülltes Gewebekissen: in der Mitte dick, am Rand schmal.</summary>
        static Mesh Cushion(Vector3 size) { var b = new Builder(); Ellipsoid(b, Vector3.zero, size / 2, 36, 18, 0.62f); return b.Mesh("Airbag", size); }

        /// <summary>Superellipsoid; e &lt; 1 macht es kissenförmig (e = 1: Ellipsoid).</summary>
        static void Ellipsoid(Builder b, Vector3 c, Vector3 h, int nu, int nv, float e)
        {
            System.Func<float, float> sp = x => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), e), sn = x => Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 2 - e);
            System.Func<int, int, float> U = (i, j) => 2 * Mathf.PI * i / nu, W = (i, j) => Mathf.PI * j / nv - Mathf.PI / 2;
            b.Grid(nu, nv, (i, j) => { float u = U(i, j), w = W(i, j); return c + new Vector3(h.x * sp(Mathf.Cos(w)) * sp(Mathf.Cos(u)), h.y * sp(Mathf.Cos(w)) * sp(Mathf.Sin(u)), h.z * Mathf.Sin(w)); },
                           (i, j) => { float u = U(i, j), w = W(i, j); var n = new Vector3(sn(Mathf.Cos(w)) * sn(Mathf.Cos(u)) / h.x, sn(Mathf.Cos(w)) * sn(Mathf.Sin(u)) / h.y, Mathf.Sin(w) / h.z); return n.sqrMagnitude > 1e-9f ? n.normalized : new Vector3(0, 0, Mathf.Sign(w)); });
        }
    }
}

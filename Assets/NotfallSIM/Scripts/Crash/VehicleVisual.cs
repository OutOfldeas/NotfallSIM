using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Sichtbares Fahrzeug aus <see cref="VehicleShape"/>: ein Netz mit sieben Materialien (Lack, Glas, Reifen, Lampen,
    /// Metall, Sitz) als Kind eines Fahrzeugs, ohne Kollider. Die Verformung (<see cref="DeformState"/>) wird je aufgezeichnetem
    /// Bild gespeichert und bei der Wiedergabe auf die Ecken übertragen.
    /// </summary>
    public class VehicleVisual
    {
        public ShapeMesh Shape;
        public CarProfile Profile;
        public bool Motorcycle;
        public Mesh Mesh;
        public GameObject Go;
        /// <summary>Liefert die aktuelle Verformung (null = starr).</summary>
        public Func<DeformState> Source;
        public readonly List<DeformState> Frames = new List<DeformState>();

        // ---- Verformbares Gerüst (SoftBody): Haut folgt den aufgezeichneten Punktlagen statt der berechneten Form
        public SoftSkin SoftSkin;
        /// <summary>Liefert die aktuelle Lage aller Gerüstpunkte relativ zur Fahrgastzelle (<see cref="SoftCrashRun.Snapshot"/>).</summary>
        public Func<float[]> SoftSource;
        public readonly List<float[]> SoftFrames = new List<float[]>();
        /// <summary>Dellen am Gerüst aus dem Knautschweg des Stoßmodells (<see cref="Source"/>) — alle Modi außer dem Frontalcrash gegen die Wand.</summary>
        public SoftDent Dent;
        float _lastRecord = float.NaN;
        float[] _softA, _softB; float _softU;

        // ---- Scheiben (siehe GlassBreak): Zeitpunkt des Zerfalls je ESG-Scheibe, Risse und Wölbung der Frontscheibe, Glaswürfel
        /// <summary>Zeitpunkt (Aufzeichnungszeit, s), ab dem die Scheibe zerfallen ist; ∞ = heil.</summary>
        public readonly float[] PaneBreak = { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
        /// <summary>Anprallort auf der Frontscheibe (Modellkoordinaten), Richtung der Wölbung (+1 nach außen, −1 nach innen).</summary>
        public float ShieldX, ShieldZ, ShieldSign = 1, ShieldRadius = 0.25f;
        public bool HasShieldImpact;
        /// <summary>Wölbung im laufenden Schritt (vom Rig gesetzt, wird mit aufgezeichnet).</summary>
        public float ShieldDepthNow;
        readonly List<CrackLine> _cracks = new List<CrackLine>();
        readonly List<GlassCrumbs> _crumbs = new List<GlassCrumbs>();
        GameObject _crackGo; Mesh _crackMesh; Vector3[] _crackBuf;
        int _brokenMask = -1;
        float _crackShown = -1;
        bool _deformChanged;

        struct CrackLine { public VehicleShape.Anchor P0, P1; public float Appear, Width; }

        Vector3[] _buf;
        /// <summary>Anzeige-Ecke → Ecke der Form (an Kanten gedoppelt) und Dreiecke je Teil in Anzeige-Ecken.</summary>
        int[] _map; int[][] _tri;
        DeformState _shown;
        bool _any;

        public static VehicleVisual Car(Transform parent, CarProfile p, Color paint, Vector3 localPos, Quaternion localRot) =>
            Create(parent, VehicleShape.Car(p), paint, localPos, localRot, p, false);

        public static VehicleVisual Moto(Transform parent, VehicleShape.MotoProfile p, Color paint, Vector3 localPos) =>
            Create(parent, VehicleShape.Motorcycle(p), paint, localPos, Quaternion.identity, null, true);

        static VehicleVisual Create(Transform parent, ShapeMesh shape, Color paint, Vector3 localPos, Quaternion localRot, CarProfile car, bool moto)
        {
            var go = new GameObject(moto ? "Motorrad (Modell)" : "Karosserie (Modell)");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            var mesh = new Mesh { name = go.name };
            mesh.MarkDynamic();
            int[] map; int[][] tri; SplitCreases(shape, 32, out map, out tri);
            var v = new Vector3[map.Length];
            for (int i = 0; i < v.Length; i++) { int q = 3 * map[i]; v[i] = new Vector3(shape.Rest[q], shape.Rest[q + 1], shape.Rest[q + 2]); }
            mesh.vertices = v;
            mesh.subMeshCount = tri.Length;
            for (int s = 0; s < tri.Length; s++) mesh.SetTriangles(tri[s], s);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = Materials(paint);
            return new VehicleVisual { Shape = shape, Profile = car, Motorcycle = moto, Mesh = mesh, Go = go, _buf = v, _map = map, _tri = tri };
        }

        /// <summary>Werkstoffe je Teil: Klarlack, Glas, Gummi, Streuscheiben, Leichtmetall, Kunststoff/Stoff (Glätte und Metallanteil: Darstellung).</summary>
        static Material[] Materials(Color paint)
        {
            var glass = CrashPhysics.GlassMat(new Color(0.40f, 0.50f, 0.54f, 0.24f)); Finish(glass, 0.96f, 0);
            return new[]
            {
                Finish(CrashPhysics.Mat(paint), 0.88f, 0.12f),
                glass,
                Finish(CrashPhysics.Mat(new Color(0.055f, 0.055f, 0.06f)), 0.30f, 0),
                Finish(CrashPhysics.Mat(new Color(0.92f, 0.93f, 0.92f)), 0.90f, 0),
                Finish(CrashPhysics.Mat(new Color(0.55f, 0.03f, 0.03f)), 0.90f, 0),
                Finish(CrashPhysics.Mat(new Color(0.72f, 0.73f, 0.75f)), 0.68f, 0.85f),
                Finish(CrashPhysics.Mat(new Color(0.09f, 0.09f, 0.10f)), 0.35f, 0),
            };
        }

        static Material Finish(Material m, float smoothness, float metallic)
        {
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        /// <summary>
        /// Ecken an Kanten doppeln: Je Ecke und Teil teilen sich nur Dreiecke eine Normale, die weniger als <paramref name="deg"/> gegeneinander
        /// geneigt sind — Blechkanten bleiben scharf, Wölbungen glatt. Die Form selbst (Verformung, Scheiben, Gerüst) behält ihre Ecken.
        /// </summary>
        public static void SplitCreases(ShapeMesh shape, float deg, out int[] map, out int[][] tri)
        {
            float cos = Mathf.Cos(deg * Mathf.Deg2Rad); var ids = new List<int>(); var sum = new List<Vector3>(); tri = new int[shape.Tri.Length][];
            Func<int, Vector3> P = i => new Vector3(shape.Rest[3 * i], shape.Rest[3 * i + 1], shape.Rest[3 * i + 2]);
            for (int s = 0; s < tri.Length; s++)
            {
                var t = shape.Tri[s]; var o = new int[t.Count]; var at = new Dictionary<int, List<int>>();
                for (int i = 0; i < t.Count; i += 3)
                {
                    Vector3 a = P(t[i]), n = Vector3.Cross(P(t[i + 1]) - a, P(t[i + 2]) - a);
                    for (int k = 0; k < 3; k++)
                    {
                        List<int> l; if (!at.TryGetValue(t[i + k], out l)) at[t[i + k]] = l = new List<int>();
                        int hit = -1; foreach (var d in l) if (n.sqrMagnitude < 1e-14f || Vector3.Dot(sum[d].normalized, n.normalized) > cos) { hit = d; break; }
                        if (hit < 0) { hit = ids.Count; ids.Add(t[i + k]); sum.Add(Vector3.zero); l.Add(hit); }
                        sum[hit] += n; o[i + k] = hit;
                    }
                }
                tri[s] = o;
            }
            map = ids.ToArray();
        }

        /// <summary>Verformung zeigen (nur wenn sie sich geändert hat).</summary>
        public void Apply(DeformState d)
        {
            if (_any && d.Equals(_shown)) return;
            _shown = d; _any = true;
            if (Motorcycle) VehicleShape.DeformMotorcycle(Shape, d.Front);
            else
            {
                if (SoftSkin != null && _softA != null) SoftSkin.Apply(_softA, _softB, _softU);
                else VehicleShape.DeformCar(Shape, Profile, d);
                if (HasShieldImpact && d.Shield > 1e-4f) VehicleShape.BulgeShield(Shape, Profile, ShieldX, ShieldZ, ShieldSign * d.Shield, ShieldRadius);
            }
            _deformChanged = true;
            for (int i = 0; i < _buf.Length; i++) { int q = 3 * _map[i]; _buf[i] = new Vector3(Shape.V[q], Shape.V[q + 1], Shape.V[q + 2]); }
            Mesh.vertices = _buf;
            Mesh.RecalculateNormals();
            Mesh.RecalculateBounds();
        }

        public void Record(float time)
        {
            var d = Source != null ? Source() : default(DeformState);
            d.Shield = ShieldDepthNow;
            Frames.Add(d);
            if (SoftSource != null) SoftFrames.Add(SoftSource());
            else if (Dent != null)
            {
                Dent.Advance(d, float.IsNaN(_lastRecord) ? 0 : time - _lastRecord);
                SoftFrames.Add(Dent.Snapshot());
            }
            _lastRecord = time;
        }

        public void ClearRecording() { Frames.Clear(); SoftFrames.Clear(); _lastRecord = float.NaN; }


        // ---------------------------------------------------------------- Scheiben

        /// <summary>Spinnennetz in der Frontscheibe um (x, z) (Modellkoordinaten), wächst ab <paramref name="start"/> in 4 ms auf.</summary>
        public void AddCrack(float x, float z, float radius, float start, int seed)
        {
            if (Profile == null) return;
            VehicleShape.ClampToShield(Profile, ref x, ref z);
            var tris = VehicleShape.PaneTriangles(Shape, Pane.Front);
            foreach (var seg in GlassCrack.Pattern(seed, radius))
            {
                float x0, y0, z0, x1, y1, z1;
                VehicleShape.ShieldPoint(Profile, x, z, seg.A0, seg.B0, out x0, out y0, out z0);
                VehicleShape.ShieldPoint(Profile, x, z, seg.A1, seg.B1, out x1, out y1, out z1);
                VehicleShape.Anchor a0, a1;
                if (!VehicleShape.Attach(Shape, tris, x0, y0, z0, out a0) || !VehicleShape.Attach(Shape, tris, x1, y1, z1, out a1)) continue;
                _cracks.Add(new CrackLine { P0 = a0, P1 = a1, Appear = start + 0.004f * Mathf.Clamp01(seg.Reach), Width = seg.Reach < 0.1f ? 0.005f : 0.0035f });
            }
            _crackShown = -1;
            if (_crackGo == null)
            {
                _crackGo = new GameObject("Risse (Frontscheibe)");
                _crackGo.transform.SetParent(Go.transform, false);
                _crackMesh = new Mesh { name = "Risse" };
                _crackMesh.MarkDynamic();
                _crackGo.AddComponent<MeshFilter>().sharedMesh = _crackMesh;
                var cr = _crackGo.AddComponent<MeshRenderer>();
                cr.sharedMaterial = CrashPhysics.GlassMat(new Color(0.93f, 0.96f, 1f, 0.85f));
                cr.enabled = Go.GetComponent<MeshRenderer>().enabled;   // während der Rechnung ist das Fahrzeug ausgeblendet
            }
            // je Riss zwei Vierecke (außen und innen sichtbar)
            int n = _cracks.Count;
            _crackBuf = new Vector3[8 * n];
            var tri = new int[12 * n];
            for (int i = 0; i < n; i++)
            {
                int v = 8 * i, t = 12 * i;
                tri[t] = v; tri[t + 1] = v + 1; tri[t + 2] = v + 2; tri[t + 3] = v; tri[t + 4] = v + 2; tri[t + 5] = v + 3;
                tri[t + 6] = v + 4; tri[t + 7] = v + 6; tri[t + 8] = v + 5; tri[t + 9] = v + 4; tri[t + 10] = v + 7; tri[t + 11] = v + 6;
            }
            _crackMesh.Clear();
            _crackMesh.vertices = _crackBuf;
            _crackMesh.triangles = tri;
        }

        /// <summary>ESG-Scheibe zerfällt bei <paramref name="time"/>: Würfel starten an Punkten der Scheibe (Welt), Geschwindigkeit je Punkt.</summary>
        public void AddCrumbs(GlassCrumbs c) { if (c != null) _crumbs.Add(c); }

        /// <summary>Zufällige Punkte (Modellkoordinaten) auf einer Scheibe, flächengleich verteilt.</summary>
        public List<Vector3> PanePoints(Pane pane, int count, System.Random rng)
        {
            var tris = VehicleShape.PaneTriangles(Shape, pane);
            var pts = new List<Vector3>();
            if (tris.Count == 0) return pts;
            var area = new float[tris.Count / 3];
            float sum = 0;
            Func<int, Vector3> P = i => new Vector3(Shape.V[3 * i], Shape.V[3 * i + 1], Shape.V[3 * i + 2]);
            for (int t = 0; t < area.Length; t++)
            {
                sum += Vector3.Cross(P(tris[3 * t + 1]) - P(tris[3 * t]), P(tris[3 * t + 2]) - P(tris[3 * t])).magnitude / 2;
                area[t] = sum;
            }
            for (int k = 0; k < count; k++)
            {
                float pick = (float)rng.NextDouble() * sum;
                int t = Array.FindIndex(area, cum => cum >= pick);
                if (t < 0) t = area.Length - 1;
                float u = (float)rng.NextDouble(), w = (float)rng.NextDouble();
                if (u + w > 1) { u = 1 - u; w = 1 - w; }
                Vector3 a = P(tris[3 * t]), b = P(tris[3 * t + 1]), c = P(tris[3 * t + 2]);
                pts.Add(a + u * (b - a) + w * (c - a));
            }
            return pts;
        }

        /// <summary>Scheiben, Risse und Würfel zum Zeitpunkt t (Aufzeichnungszeit) zeigen — nach <see cref="Show"/>.</summary>
        public void ShowEffects(float t)
        {
            if (Motorcycle) return;
            int mask = 0;
            for (int i = 0; i < PaneBreak.Length; i++) if (PaneBreak[i] <= t) mask |= 1 << i;
            if (mask != _brokenMask)
            {
                _brokenMask = mask;
                var g = _tri[(int)ShapePart.Glas]; var left = new List<int>(g.Length);
                for (int i = 0; i < Shape.GlassPane.Count; i++) if ((mask & (1 << Shape.GlassPane[i])) == 0) { left.Add(g[3 * i]); left.Add(g[3 * i + 1]); left.Add(g[3 * i + 2]); }
                Mesh.SetTriangles(left, (int)ShapePart.Glas);
            }
            if (_crackGo != null) _crackGo.GetComponent<MeshRenderer>().enabled = Go.GetComponent<MeshRenderer>().enabled;
            if (_crackMesh != null && (_deformChanged || Mathf.Abs(t - _crackShown) > 1e-5f)) UpdateCracks(t);
            _deformChanged = false;
            foreach (var c in _crumbs) c.Show(t);
        }

        void UpdateCracks(float t)
        {
            _crackShown = t;
            for (int i = 0; i < _cracks.Count; i++)
            {
                var c = _cracks[i];
                int v = 8 * i;
                if (t < c.Appear) { for (int k = 0; k < 8; k++) _crackBuf[v + k] = Vector3.zero; continue; }
                float x0, y0, z0, nx, ny, nz, x1, y1, z1, mx, my, mz;
                VehicleShape.Evaluate(Shape, c.P0, out x0, out y0, out z0, out nx, out ny, out nz);
                VehicleShape.Evaluate(Shape, c.P1, out x1, out y1, out z1, out mx, out my, out mz);
                Vector3 p0 = new Vector3(x0, y0, z0), p1 = new Vector3(x1, y1, z1), n = new Vector3(nx + mx, ny + my, nz + mz).normalized;
                var side = Vector3.Cross(p1 - p0, n);
                side = side.sqrMagnitude > 1e-12f ? side.normalized * (c.Width / 2) : Vector3.zero;
                Vector3 o = n * 0.004f;
                _crackBuf[v] = p0 - side + o; _crackBuf[v + 1] = p0 + side + o; _crackBuf[v + 2] = p1 + side + o; _crackBuf[v + 3] = p1 - side + o;
                _crackBuf[v + 4] = p0 - side - o; _crackBuf[v + 5] = p0 + side - o; _crackBuf[v + 6] = p1 + side - o; _crackBuf[v + 7] = p1 - side - o;
            }
            _crackMesh.vertices = _crackBuf;
            _crackMesh.RecalculateNormals();
            _crackMesh.RecalculateBounds();
        }

        /// <summary>Aufgezeichnete Verformung zwischen zwei Bildern zeigen.</summary>
        public void Show(int lo, int hi, float u)
        {
            if (Frames.Count == 0) return;
            lo = Mathf.Clamp(lo, 0, Frames.Count - 1); hi = Mathf.Clamp(hi, 0, Frames.Count - 1);
            if (SoftSkin != null && SoftFrames.Count > 0)
            {
                var a = SoftFrames[Mathf.Min(lo, SoftFrames.Count - 1)]; var b = SoftFrames[Mathf.Min(hi, SoftFrames.Count - 1)];
                if (a != _softA || b != _softB || u != _softU) { _softA = a; _softB = b; _softU = u; _any = false; }
            }
            Apply(DeformState.Lerp(Frames[lo], Frames[hi], u));
        }
    }

    /// <summary>
    /// Glaswürfel einer zerfallenen ESG-Scheibe (ein Netz, ohne Physik): Flugbahn mit Schwerkraft, auf dem Boden Rutschen mit
    /// µ = 0,6 bis zum Stillstand — als Funktion der Zeit, damit Wiedergabe und Spulen immer dasselbe Bild zeigen.
    /// </summary>
    public class GlassCrumbs
    {
        const float G = 9.81f, Mu = 0.6f;
        /// <summary>Höhe der Fahrbahn (Welt), auf der die Würfel landen; gilt für danach erzeugte Scheiben.</summary>
        public static float GroundY;
        float _ground;
        public GameObject Go;
        Mesh _mesh;
        Vector3[] _p0, _v, _axis, _buf;
        float[] _size, _spin;
        float _t0, _shown = float.NaN;
        static readonly Vector3[] Corner =
        {
            new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(-1, 1, -1), new Vector3(1, 1, -1),
            new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(-1, 1, 1), new Vector3(1, 1, 1)
        };

        public static GlassCrumbs Create(string name, List<Vector3> starts, List<Vector3> velocities, float t0, int seed)
        {
            int n = starts.Count;
            if (n == 0) return null;
            var rng = new System.Random(seed);
            var c = new GlassCrumbs { _ground = GroundY, _t0 = t0, _p0 = starts.ToArray(), _v = velocities.ToArray(), _axis = new Vector3[n], _size = new float[n], _spin = new float[n], _buf = new Vector3[8 * n] };
            for (int i = 0; i < n; i++)
            {
                c._size[i] = 0.004f + 0.004f * (float)rng.NextDouble();          // halbe Kantenlänge: Würfel 8–16 mm
                c._axis[i] = new Vector3((float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f, (float)rng.NextDouble() - 0.5f).normalized;
                c._spin[i] = 600 + 1800 * (float)rng.NextDouble();               // °/s
            }
            var tri = new int[36 * n];
            int[] faces = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };
            for (int i = 0; i < n; i++) for (int k = 0; k < 36; k++) tri[36 * i + k] = 8 * i + faces[k];
            c.Go = new GameObject(name);
            c._mesh = new Mesh { name = name };
            c._mesh.MarkDynamic();
            c._mesh.vertices = c._buf;
            c._mesh.triangles = tri;
            c.Go.AddComponent<MeshFilter>().sharedMesh = c._mesh;
            c.Go.AddComponent<MeshRenderer>().sharedMaterial = CrashPhysics.GlassMat(new Color(0.78f, 0.9f, 0.95f, 0.6f));
            c.Show(0);
            return c;
        }

        public void Show(float t)
        {
            if (t == _shown) return;
            _shown = t;
            float dt = t - _t0;
            var r = Go.GetComponent<MeshRenderer>();
            r.enabled = dt >= 0;
            if (dt < 0) return;
            for (int i = 0; i < _p0.Length; i++)
            {
                Vector3 p0 = _p0[i], v = _v[i];
                float h = _size[i], floor = _ground + h;
                float y0 = Mathf.Max(p0.y, floor);
                float tHit = (v.y + Mathf.Sqrt(v.y * v.y + 2 * G * (y0 - floor))) / G;
                Vector3 pos; float ang;
                if (dt < tHit) { pos = p0 + v * dt + new Vector3(0, -0.5f * G * dt * dt, 0); ang = _spin[i] * dt; }
                else
                {
                    var hit = p0 + v * tHit; hit.y = floor;
                    var vh = new Vector3(v.x, 0, v.z);
                    float sp = vh.magnitude, tau = Mathf.Min(dt - tHit, sp / (Mu * G));
                    float dist = sp * tau - 0.5f * Mu * G * tau * tau;
                    pos = sp > 1e-4f ? hit + vh / sp * dist : hit;
                    ang = _spin[i] * tHit;
                }
                var q = Quaternion.AngleAxis(ang, _axis[i]);
                for (int k = 0; k < 8; k++) _buf[8 * i + k] = pos + q * (Corner[k] * h);
            }
            _mesh.vertices = _buf;
            _mesh.RecalculateNormals();
            _mesh.RecalculateBounds();
        }
    }
}

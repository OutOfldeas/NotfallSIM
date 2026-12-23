using System.Collections.Generic;
using System.IO;
using NotfallSIM.Anatomy;
using UnityEngine;

namespace NotfallSIM.Crash
{
    /// <summary>
    /// Sichtbarer Dreipunktgurt: 48 mm breites Band von der B-Säule über Schulter und Brustbein zum Schloss und vom Schweller über das Becken
    /// zum Schloss. Der Verlauf auf dem Körper ist derselbe wie bei den Gurtmarken (crash_marks.json); jeder Punkt hängt mit den Gewichten der
    /// Haut an seinen Segmenten, die Enden am Fahrzeug. Nur Darstellung — die Kräfte rechnen <see cref="BeltStrap"/> für Schulter- und Beckengurt.
    /// </summary>
    public class BeltVisual : MonoBehaviour
    {
        const float Half = 0.024f, Lift = 0.008f;                       // halbe Bandbreite; Abstand zur Haut
        struct Point { public int A, B; public float W; public Vector3 PA, PB, NA, NB; }    // Lage und Normale in den Achsen beider Segmente

        /// <summary>Verlauf in Ruhelage (Modelleinheiten), für alle Insassen gleich.</summary>
        static readonly Dictionary<AnatomyData, List<Vector3[]>[]> _paths = new Dictionary<AnatomyData, List<Vector3[]>[]>();

        Transform[] _bones; Transform _car; readonly List<Point>[] _pts = { new List<Point>(), new List<Point>() };
        readonly Vector3[] _from = new Vector3[2], _to = new Vector3[2];   // Befestigung am Fahrzeug (dessen Achsen): Anfang und Schloss
        Mesh _mesh; Vector3[] _v, _n; float _fat; readonly List<Vector3> _c = new List<Vector3>(), _cn = new List<Vector3>();

        /// <summary>Gurt anlegen. <paramref name="scale"/>: Modelleinheiten → Einheiten des Hautnetzes; Haltung = Sitzhaltung beim Aufbau.</summary>
        public static BeltVisual Add(SkinnedMeshRenderer skin, AnatomyData data, float scale, Transform pelvis, Transform car, Transform parent, float fat_m = 0)
        {
            var md = data?.Meshes.Find(m => m.Info.layer == "skin"); if (skin == null || md?.Bones == null || car == null || pelvis == null) return null;
            var paths = Paths(data); if (paths == null) return null;
            var go = new GameObject("Gurt"); go.transform.SetParent(parent, false); var b = go.AddComponent<BeltVisual>(); b._bones = skin.bones; b._car = car;
            var bind = skin.sharedMesh.bindposes;
            for (int k = 0; k < 2; k++)
                foreach (var q in paths[k])
                {
                    int best = 0; float bd = float.MaxValue; var p = md.Positions;
                    for (int i = 0; i < p.Length; i += 3) { float dx = p[i] - q[0].x, dy = p[i + 1] - q[0].y, dz = p[i + 2] - q[0].z, d = dx * dx + dy * dy + dz * dz; if (d < bd) { bd = d; best = i / 3; } }
                    int x = md.Bones[2 * best], y = md.Bones[2 * best + 1]; Vector3 at = q[0] * scale;
                    b._pts[k].Add(new Point { A = x, B = y, W = md.Weight0[best] / 255f, PA = bind[x].MultiplyPoint3x4(at), PB = bind[y].MultiplyPoint3x4(at), NA = bind[x].MultiplyVector(q[1]), NB = bind[y].MultiplyVector(q[1]) });
                }
            b._fat = Mathf.Max(0, fat_m);
            // Befestigung: Umlenker an der B-Säule links hinter der Schulter, Endbeschlag am Schweller, Schloss an der Sitzinnenseite (übliche Lage, Darstellung)
            float h = data.Header.modelHeight * scale / 1.75f * Mathf.Abs(parent.lossyScale.y); System.Func<float, float, float, Vector3> L = (x, y, z) => car.InverseTransformPoint(pelvis.position + car.rotation * new Vector3(x, y * h, z));
            b._from[0] = L(-0.27f, 0.64f, -0.30f); b._from[1] = L(-0.25f, -0.09f, -0.10f); b._to[0] = b._to[1] = L(0.22f, -0.02f, -0.06f);
            int n = 0; foreach (var l in b._pts) n += l.Count + 2;
            b._v = new Vector3[4 * n]; b._n = new Vector3[4 * n]; var t = new List<int>(); int o = 0;
            foreach (var l in b._pts)
            {
                for (int i = 0; i + 1 < l.Count + 2; i++) { int a = 4 * (o + i), c = a + 4; t.AddRange(new[] { a, a + 1, c, a + 1, c + 1, c, a + 2, c + 2, a + 3, a + 3, c + 2, c + 3 }); }
                o += l.Count + 2;
            }
            b._mesh = new Mesh { name = "Gurt" }; b._mesh.MarkDynamic(); b._mesh.vertices = b._v; b._mesh.normals = b._n; b._mesh.triangles = t.ToArray();
            go.AddComponent<MeshFilter>().sharedMesh = b._mesh; var mat = CrashPhysics.Mat(new Color(0.045f, 0.045f, 0.05f)); if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.32f);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat; b.Refresh(); return b;
        }
        static List<Vector3[]>[] Paths(AnatomyData data)
        {
            List<Vector3[]>[] r; if (_paths.TryGetValue(data, out r)) return r;
            string file = Path.Combine(Data.InjuryDatabase.Root, "crash_marks.json"); if (!File.Exists(file)) return null;
            var rules = JsonUtility.FromJson<CrashMarkRules>(File.ReadAllText(file)); float s = 1.75f / data.Header.modelHeight; r = new List<Vector3[]>[2];
            for (int k = 0; k < 2; k++)
            {
                var l = new List<Vector3[]>(); var stamps = SkinDamage.Belt(data, k == 0 ? rules.shoulderBelt : rules.lapBelt, s, 100, 0); if (stamps.Count < 2) return null;
                for (int i = 0; i < stamps.Count; i++) { if (i == 0) l.Add(new[] { AnatomyBuilder.V(stamps[i].P0), AnatomyBuilder.V(stamps[i].Normal) }); l.Add(new[] { AnatomyBuilder.V(stamps[i].P1), AnatomyBuilder.V(stamps[i].Normal) }); }
                if (k == 0) l.InsertRange(0, OverShoulder(data, l[0][0]));
                // straffes Band: überspannt Mulden, statt jeder Hautwelle zu folgen
                for (int it = 0; it < 12; it++)
                    for (int c = 0; c < 2; c++)
                    {
                        var q = new Vector3[l.Count]; for (int i = 0; i < q.Length; i++) q[i] = i == 0 || i == q.Length - 1 ? l[i][c] : l[i - 1][c] * 0.25f + l[i][c] * 0.5f + l[i + 1][c] * 0.25f;
                        for (int i = 0; i < q.Length; i++) { if (c == 1) l[i][c] = q[i].normalized; else { float d = Vector3.Dot(q[i] - l[i][0], l[i][1]); l[i][0] = q[i] - l[i][1] * Mathf.Min(0, d); } }   // nur nach außen
                    }
                r[k] = l;
            }
            _paths[data] = r; return r;
        }

        /// <summary>Punkte vom Schultergrat zum Beginn des Verlaufs (Schlüsselbein): höchste Hautstelle je Tiefe, von hinten nach vorn.</summary>
        static List<Vector3[]> OverShoulder(AnatomyData data, Vector3 p0)
        {
            var md = data.Meshes.Find(m => m.Info.layer == "skin"); var p = md.Positions; var l = new List<Vector3[]>();
            for (float z = -0.050f; z < p0.z - 0.012f; z += 0.018f)
            {
                int best = -1; for (int i = 0; i < p.Length; i += 3) if (Mathf.Abs(p[i] - p0.x) < 0.012f && Mathf.Abs(p[i + 2] - z) < 0.010f && (best < 0 || p[i + 1] > p[best + 1])) best = i;
                if (best < 0) continue; float u = Mathf.Clamp01((z + 0.05f) / 0.08f); l.Add(new[] { new Vector3(p0.x, p[best + 1], z), new Vector3(0, 1 - 0.3f * u, 0.7f * u).normalized });
            }
            return l;
        }

        void LateUpdate() => Refresh();

        /// <summary>Band an die aktuelle Lage von Körper und Fahrzeug anpassen.</summary>
        public void Refresh()
        {
            if (_mesh == null || _car == null) return; int o = 0; var w2l = transform.worldToLocalMatrix;
            for (int k = 0; k < 2; k++)
            {
                _c.Clear(); _cn.Clear(); _c.Add(_car.TransformPoint(_from[k])); _cn.Add(Vector3.zero);
                foreach (var p in _pts[k])
                {
                    var a = _bones[p.A]; var b = _bones[p.B]; if (a == null || b == null) return;
                    var n = (a.TransformVector(p.NA) * p.W + b.TransformVector(p.NB) * (1 - p.W)).normalized;
                    _c.Add(a.TransformPoint(p.PA) * p.W + b.TransformPoint(p.PB) * (1 - p.W) + n * (Lift + _fat)); _cn.Add(n);
                }
                _c.Add(_car.TransformPoint(_to[k])); _cn.Add(Vector3.zero); int m = _c.Count; _cn[0] = _cn[1]; _cn[m - 1] = _cn[m - 2];
                for (int i = 0; i < m; i++)
                {
                    var t = _c[Mathf.Min(i + 1, m - 1)] - _c[Mathf.Max(i - 1, 0)]; var n = Vector3.ProjectOnPlane(_cn[i], t).normalized; var s = Vector3.Cross(t.normalized, n) * Half; int v = 4 * (o + i);
                    Vector3 l = w2l.MultiplyPoint3x4(_c[i] - s), r = w2l.MultiplyPoint3x4(_c[i] + s), ln = w2l.MultiplyVector(n).normalized;
                    _v[v] = l; _v[v + 1] = r; _v[v + 2] = l; _v[v + 3] = r; _n[v] = _n[v + 1] = ln; _n[v + 2] = _n[v + 3] = ln * -1;
                }
                o += m;
            }
            _mesh.vertices = _v; _mesh.normals = _n; _mesh.RecalculateBounds();
        }
    }
}

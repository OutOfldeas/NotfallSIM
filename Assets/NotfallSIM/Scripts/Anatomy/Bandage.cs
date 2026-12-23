using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Sichtbare Verbände: gespanntes Band um eine Gliedmaße oder das Becken. Ein straffes Band überbrückt Mulden, deshalb folgt es der
    /// konvexen Hülle des Hautquerschnitts (Druckverband über der Wunde, Tourniquet, Beckengurt) und nicht der Haut selbst. Aktuelle
    /// Blendshapes (Körperfett, Schwellung) sind eingerechnet; das Band hängt an denselben Knochen wie die Haut darunter.
    /// Stoff: Shader NotfallSIM/Cloth (Gewebe, eingezogenes Blut), sonst URP/Lit.
    /// </summary>
    public static class Bandage
    {
        public static readonly Color Gauze = new Color(0.90f, 0.89f, 0.85f), Strap = new Color(0.075f, 0.08f, 0.09f), Binder = new Color(0.10f, 0.105f, 0.115f), BinderFront = new Color(0.80f, 0.32f, 0.07f);

        /// <summary>Lage auf der Achse des Segments (0 = proximales Gelenk, 1 = distaler Punkt) für die Ecken mit <paramref name="pick"/>, gemittelt.</summary>
        public static float AxisPosition(AnatomyRig rig, string segment, System.Func<int, bool> pick)
        {
            var sg = rig.Data.Header.segments.FirstOrDefault(s => s.name == segment);
            var md = rig.Data.Meshes.First(m => m.Info.layer == "skin");
            if (sg?.joint == null || sg.end == null) return 0.5f;
            Vector3 a = AnatomyBuilder.V(sg.joint), b = AnatomyBuilder.V(sg.end), ax = b - a;
            float sum = 0; int n = 0;
            for (int i = 0; i < md.Positions.Length / 3; i++)
                if (pick(i)) { sum += Vector3.Dot(new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]) - a, ax) / ax.sqrMagnitude; n++; }
            return n > 0 ? sum / n : 0.5f;
        }

        /// <summary>Druckverband (Mullbinde) um das Segment bei Achsenlage <paramref name="at"/>; Blut zieht an der Wunde durch (Radius m).</summary>
        public static SkinnedMeshRenderer Dressing(AnatomyRig rig, string segment, float at, Vector3? wound, float soak_m)
        {
            var m = Stoff(Gauze, 1000, 0.9f, 0.35f, 0.30f);
            if (wound.HasValue && m.HasProperty("_Soak")) { var w = wound.Value; m.SetVector("_Soak", new Vector4(w.x, w.y, w.z, soak_m / rig.Scale)); }
            return Limb(rig, segment, at, 0.085f, 0.0050f, m, "Druckverband " + segment, 0.0011f);
        }

        /// <summary>Tourniquet: 38 mm breiter Gurt mit Knebel und Schnalle (Bauart CAT), proximal am Segment.</summary>
        public static SkinnedMeshRenderer Tourniquet(AnatomyRig rig, string segment, float at)
        {
            var r = Limb(rig, segment, at, 0.038f, 0.0035f, Stoff(Strap, 1300, 0.8f, 0.05f, 0.10f), "Tourniquet " + segment, 0);
            if (r == null) return null;
            // Knebel und Halteplatte vorn auf dem Gurt
            int si = rig.Data.SegmentIndex(segment); var sg = rig.Data.Header.segments[si]; Vector3 a = AnatomyBuilder.V(sg.joint), ax = AnatomyBuilder.V(sg.end) - a; var c = a + ax * at; var d = ax.normalized;
            float front = 0; foreach (var p in r.sharedMesh.vertices) if (Mathf.Abs(Vector3.Dot(p - c, d)) < 0.02f && Mathf.Abs(p.x - c.x) < 0.012f) front = Mathf.Max(front, p.z - c.z);
            var black = AnatomyBuilder.Lit(new Color(0.045f, 0.045f, 0.05f), 0.45f); float k = 1 / rig.Scale; var joint = a; var bone = rig.Bones[si];
            var plate = NotfallSIM.Rooms.TraumaRoom.Box(bone, "Platte", c - joint + new Vector3(0, 0, front + 0.002f * k), new Vector3(0.062f, 0.034f, 0.005f) * k, black); Object.Destroy(plate.GetComponent<Collider>());
            var rod = GameObject.CreatePrimitive(PrimitiveType.Capsule); rod.name = "Knebel"; Object.Destroy(rod.GetComponent<Collider>()); rod.transform.SetParent(bone, false);
            rod.transform.localPosition = c - joint + new Vector3(0, 0, front + 0.010f * k); rod.transform.localRotation = Quaternion.Euler(0, 0, 78); rod.transform.localScale = new Vector3(0.010f, 0.056f, 0.010f) * k; rod.GetComponent<Renderer>().sharedMaterial = black;
            return r;
        }

        /// <summary>Beckengurt in Höhe der Trochanteren (Kopf des Femurs), 14 cm breit, vorn mit Schnalle — über der Unterhose.</summary>
        public static SkinnedMeshRenderer PelvicBinder(AnatomyRig rig)
        {
            var h = rig.Data.Header; int si = rig.Data.SegmentIndex("Becken"); var hip = h.joints.Where(j => j.name.StartsWith("Hüfte") || j.name.StartsWith("Hüftgelenk")).Select(j => AnatomyBuilder.V(j.pos)).ToList();
            if (si < 0) return null;
            float y = hip.Count > 0 ? hip.Average(p => p.y) : AnatomyBuilder.V(h.segments[rig.Data.SegmentIndex("Oberschenkel rechts")].joint).y; var c = new Vector3(0, y - 0.02f / rig.Scale, 0);
            var segs = new HashSet<int> { si, rig.Data.SegmentIndex("Oberschenkel rechts"), rig.Data.SegmentIndex("Oberschenkel links"), rig.Data.SegmentIndex("Abdomen") };
            var r = Wrap(rig, segs, c, Vector3.down, 0.14f, 0.0085f, Stoff(Binder, 1100, 0.6f, 0.22f, 0.12f), "Beckengurt", 0, si);
            if (r == null) return null;
            float front = 0; foreach (var p in r.sharedMesh.vertices) if (Mathf.Abs(p.x) < 0.05f) front = Mathf.Max(front, p.z);
            float k = 1 / rig.Scale; var joint = AnatomyBuilder.V(h.segments[si].joint);
            var pad = NotfallSIM.Rooms.TraumaRoom.Box(rig.Bones[si], "Schnalle Beckengurt", c - joint + new Vector3(0, 0, front - 0.0005f * k), new Vector3(0.105f, 0.075f, 0.004f) * k, Stoff(BinderFront, 1100, 0.6f, 0.05f, 0.12f)); Object.Destroy(pad.GetComponent<Collider>());
            var buckle = NotfallSIM.Rooms.TraumaRoom.Box(rig.Bones[si], "Schieber Beckengurt", c - joint + new Vector3(0.012f * k, 0, front + 0.004f * k), new Vector3(0.042f, 0.055f, 0.007f) * k, AnatomyBuilder.Lit(new Color(0.05f, 0.05f, 0.055f), 0.5f)); Object.Destroy(buckle.GetComponent<Collider>());
            return r;
        }

        static Material Stoff(Color c, float threads, float relief, float folds, float fuzz)
        {
            var sh = Resources.Load<Shader>("Cloth") ?? Shader.Find("NotfallSIM/Cloth");
            if (sh == null || !sh.isSupported) return AnatomyBuilder.Lit(c, 0.15f, true);
            var m = new Material(sh) { name = "Verband" };
            m.SetColor("_BaseColor", c); m.SetFloat("_Threads", threads); m.SetFloat("_Relief", relief); m.SetFloat("_Folds", folds); m.SetFloat("_Fuzz", fuzz); return m;
        }

        static SkinnedMeshRenderer Limb(AnatomyRig rig, string segment, float at, float width, float thickness, Material mat, string name, float overlap)
        {
            var sg = rig?.Data.Header.segments.FirstOrDefault(s => s.name == segment);
            if (sg?.joint == null || sg.end == null) return null;
            Vector3 a = AnatomyBuilder.V(sg.joint), ax = AnatomyBuilder.V(sg.end) - a; int si = System.Array.IndexOf(rig.Data.Header.segments, sg);
            return Wrap(rig, new HashSet<int> { si }, a + ax * at, ax.normalized, width, thickness, mat, name, overlap, -1);
        }

        /// <summary>
        /// Band senkrecht zur Achse <paramref name="axis"/> um den Punkt <paramref name="c"/> (Maße in Metern, Lage in Modelleinheiten).
        /// <paramref name="overlap"/> &gt; 0: Binde mit überlappenden Touren (Stufe je Tour in Metern). Knochen −1: Gewichte der Haut darunter.
        /// </summary>
        static SkinnedMeshRenderer Wrap(AnatomyRig rig, HashSet<int> segs, Vector3 c, Vector3 axis, float width, float thickness, Material mat, string name, float overlap, int rigidBone)
        {
            var smr = rig?.Skin; if (smr == null) return null;
            var md = rig.Data.Meshes.First(m => m.Info.layer == "skin"); var mesh = smr.sharedMesh; int n = mesh.vertexCount; if (n != md.Positions.Length / 3) return null;
            float k = 1 / rig.Scale; width *= k; thickness *= k; overlap *= k;
            // aktuelle Form der Haut: Ecken + gewichtete Blendshapes
            var v = mesh.vertices; var dv = new Vector3[n];
            for (int s = 0; s < mesh.blendShapeCount; s++)
            {
                float w = smr.GetBlendShapeWeight(s) / 100f; if (w <= 0 || mesh.GetBlendShapeFrameCount(s) == 0) continue;
                mesh.GetBlendShapeFrameVertices(s, mesh.GetBlendShapeFrameCount(s) - 1, dv, null, null); for (int i = 0; i < n; i++) v[i] += dv[i] * w;
            }
            var e1 = Vector3.Cross(axis, Mathf.Abs(axis.z) < 0.8f ? Vector3.forward : Vector3.right).normalized; var e2 = Vector3.Cross(axis, e1);
            var near = new List<int>(); int walls = md.Info.submeshes != null && md.Info.submeshes.Length > 2 ? md.Info.submeshes[0] + md.Info.submeshes[1] : md.Indices.Length; var used = new bool[n]; for (int i = 0; i < walls; i++) used[md.Indices[i]] = true;
            for (int i = 0; i < n; i++) if (used[i] && Mathf.Abs(Vector3.Dot(v[i] - c, axis)) < width * 0.5f + 0.012f && (segs.Contains(md.Weight0[i] >= 128 ? md.Bones[2 * i] : md.Bones[2 * i + 1]))) near.Add(i);
            if (near.Count < 30) return null;

            const int N = 96; int rows = Mathf.Max(6, Mathf.RoundToInt(width / 0.005f)); var radius = new float[rows + 1][]; var ctr = new Vector2[rows + 1];
            for (int r = 0; r <= rows; r++)
            {
                float t = (r / (float)rows - 0.5f) * width; var p = new List<Vector2>();
                foreach (int i in near) { var q = v[i] - c; if (Mathf.Abs(Vector3.Dot(q, axis) - t) < 0.0065f) p.Add(new Vector2(Vector3.Dot(q, e1), Vector3.Dot(q, e2))); }
                var hull = Hull(p); if (hull.Count < 3) return null; var m = Vector2.zero; foreach (var q in hull) m += q; ctr[r] = m / hull.Count;
                radius[r] = new float[N]; for (int j = 0; j < N; j++) { float an = 2 * Mathf.PI * j / N; radius[r][j] = Reach(hull, ctr[r], new Vector2(Mathf.Cos(an), Mathf.Sin(an))); }
            }
            // über die Zeilen glätten (straffes Band)
            for (int it = 0; it < 3; it++) for (int r = 1; r < rows; r++) for (int j = 0; j < N; j++) radius[r][j] = Mathf.Max(radius[r][j], 0.25f * radius[r - 1][j] + 0.5f * radius[r][j] + 0.25f * radius[r + 1][j]);

            var pos = new List<Vector3>(); var uv0 = new List<Vector3>(); var uv1 = new List<Vector4>(); var tris = new List<int>(); var bw = mesh.boneWeights; var wts = new List<BoneWeight>(); int W = N + 1;
            for (int r = -1; r <= rows + 1; r++)
                for (int j = 0; j <= N; j++)
                {
                    int rr = Mathf.Clamp(r, 0, rows), jj = j % N; float an = 2 * Mathf.PI * j / N, t = (rr / (float)rows - 0.5f) * width; bool lip = r < 0 || r > rows;
                    // Touren: jede Lage liegt auf der vorigen, die Kanten laufen schräg um die Gliedmaße
                    float h = lip ? -0.0015f * k : thickness; if (overlap > 0 && !lip) h += overlap * Mathf.Repeat(t / (0.020f * k) + j / (float)N, 1f);
                    float rad = radius[rr][jj] + h; var p = c + axis * t + e1 * (ctr[rr].x + Mathf.Cos(an) * rad) + e2 * (ctr[rr].y + Mathf.Sin(an) * rad);
                    pos.Add(p); uv0.Add(p); uv1.Add(new Vector4(rr == 0 || rr == rows ? 1 : 0, 1, 0, 0));
                    var b = new BoneWeight { boneIndex0 = Mathf.Max(0, rigidBone), weight0 = 1 };
                    if (rigidBone < 0) { int best = near[0]; float bd = float.MaxValue; foreach (int i in near) { float d = (v[i] - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } } b = bw[best]; }
                    wts.Add(b);
                }
            for (int r = 0; r < rows + 2; r++) for (int j = 0; j < N; j++) { int a = r * W + j, d = a + W; tris.AddRange(new[] { a, a + 1, d, d, a + 1, d + 1 }); }
            // nach außen drehen
            { var a = pos[tris[W * 12]]; var nn = Vector3.Cross(pos[tris[W * 12 + 1]] - a, pos[tris[W * 12 + 2]] - a); if (Vector3.Dot(nn, a - c - axis * Vector3.Dot(a - c, axis)) < 0) for (int i = 0; i < tris.Count; i += 3) { int q = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = q; } }
            var band = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            band.SetVertices(pos); band.SetTriangles(tris, 0); band.SetUVs(0, uv0); band.SetUVs(1, uv1); band.boneWeights = wts.ToArray(); band.bindposes = mesh.bindposes; band.RecalculateNormals(); band.RecalculateBounds();
            // Naht der Umrundung: erste und letzte Spalte mit gleicher Normale
            var nr = band.normals; for (int r = 0; r < rows + 3; r++) { var s = (nr[r * W] + nr[r * W + N]).normalized; nr[r * W] = s; nr[r * W + N] = s; } band.normals = nr;
            var go = new GameObject(name); go.transform.SetParent(smr.transform.parent, false);
            go.transform.localPosition = smr.transform.localPosition; go.transform.localRotation = smr.transform.localRotation; go.transform.localScale = smr.transform.localScale;
            var o = go.AddComponent<SkinnedMeshRenderer>(); o.sharedMesh = band; o.bones = smr.bones; o.rootBone = smr.rootBone; o.sharedMaterial = mat; o.updateWhenOffscreen = true;
            return o;
        }

        /// <summary>Konvexe Hülle (Andrew 1979), gegen den Uhrzeigersinn.</summary>
        static List<Vector2> Hull(List<Vector2> p)
        {
            p = p.OrderBy(q => q.x).ThenBy(q => q.y).ToList(); var h = new List<Vector2>(); if (p.Count < 3) return h;
            System.Func<Vector2, Vector2, Vector2, float> X = (a, b, c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            for (int pass = 0; pass < 2; pass++)
            {
                int s0 = h.Count; foreach (var q in p) { while (h.Count >= s0 + 2 && X(h[h.Count - 2], h[h.Count - 1], q) <= 0) h.RemoveAt(h.Count - 1); h.Add(q); }
                h.RemoveAt(h.Count - 1); p.Reverse();
            }
            return h;
        }

        /// <summary>Abstand vom Punkt im Inneren bis zum Rand der Hülle in Richtung <paramref name="d"/>.</summary>
        static float Reach(List<Vector2> h, Vector2 c, Vector2 d)
        {
            float best = 0;
            for (int i = 0; i < h.Count; i++)
            {
                Vector2 a = h[i] - c, b = h[(i + 1) % h.Count] - c, e = b - a; float det = d.x * e.y - d.y * e.x; if (Mathf.Abs(det) < 1e-12f) continue;
                float t = (a.x * e.y - a.y * e.x) / det, u = (a.x * d.y - a.y * d.x) / det; if (t > 0 && u >= -1e-4f && u <= 1.0001f) best = Mathf.Max(best, t);
            }
            return best;
        }
    }
}

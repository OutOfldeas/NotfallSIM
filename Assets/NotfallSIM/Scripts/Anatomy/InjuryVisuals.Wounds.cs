using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotfallSIM.Anatomy
{
    /// <summary>Offene Wunden als echte Schnitte: Wundwände aus dem Anatomiemodell, Wundsaum, Blut in der Wunde und auf der Haut.</summary>
    public partial class InjuryVisuals
    {
        class Wound
        {
            public SkinMark Def; public Mark Owner; public SkinCutResult Cut; public SkinPatch Patch;
            public Renderer Level; public MaterialPropertyBlock Mpb = new MaterialPropertyBlock();
        }

        readonly Dictionary<SkinMark, Wound> _opened = new Dictionary<SkinMark, Wound>();
        /// <summary>Hautorte aller Zeichen vor dem Schneiden (danach ginge der Strahl durch die offene Wunde).</summary>
        readonly Dictionary<SkinMark, SkinPatch> _hit = new Dictionary<SkinMark, SkinPatch>();
        MaterialPropertyBlock _wallMpb;

        /// <summary>Alle offenen Wunden in die Haut schneiden. true, wenn sich das Hautnetz geändert hat.</summary>
        bool OpenAll(List<SkinMark> marks, float[] normals, List<int>[] adj, int visibleTris)
        {
            // Orte zuerst alle bestimmen (am unveränderten Netz), dann schneiden: alte Ecken behalten Index und Ruhelage
            var plan = new List<(SkinMark m, SkinPatch p, SkinCutSpec s)>();
            bool fine = false;
            foreach (var m in marks.Where(x => x.amputation))
            {
                var o = SkinMarks.AnchorPoint(_rig.Data, m.anchor, _rig.Scale); if (o == null) continue;
                LiveSkinCut.RefinePlane(_rig, o, m.anchor.direction, 0.0019f / _rig.Scale, 0.012f / _rig.Scale, null); fine = true;
            }
            if (!marks.Any(OpenWounds.IsOpen)) return fine;
            if (fine)
            {
                var sk = _rig.Data.Meshes[0]; visibleTris = sk.Info.submeshes[0] / 3; int all = (sk.Info.submeshes[0] + sk.Info.submeshes[1]) / 3;
                normals = SkinMarks.VertexNormals(sk.Positions, sk.Indices, all); adj = SkinMarks.Adjacency(sk.Info.vertexCount, sk.Indices, visibleTris);
            }
            foreach (var m in marks)
            {
                if (m.amputation) continue;
                var p = SkinMarks.Select(_rig.Data, m, _rig.Scale, visibleTris, normals, adj);
                if (p != null) _hit[m] = p;
                var s = OpenWounds.Plan(_rig.Data, m, p, _rig.Scale);
                if (s != null) plan.Add((m, p, s));
            }
            // Blut auf der Haut derselben Verletzung liegt um die Wunde, etwas in Fließrichtung versetzt
            foreach (var m in marks.Where(m => m.kind == "blutspur" && _hit.ContainsKey(m)))
            {
                var o = plan.FirstOrDefault(x => x.m.injuryId == m.injuryId && x.m.injuryId != "");
                if (o.p == null) continue;
                var c = AnatomyBuilder.V(o.p.HitPoint); var n = AnatomyBuilder.V(o.p.HitNormal); int seg = SegmentAt(_rig.Data.Meshes[0], o.p.Vertices.Length > 0 ? o.p.Vertices[0] : 0);
                var f = Vector3.ProjectOnPlane(_rig.Bones[seg].InverseTransformDirection(Vector3.down), n); c += f * (0.30f * m.radius_m / _rig.Scale);
                _hit[m] = new SkinPatch { HitPoint = new[] { c.x, c.y, c.z }, HitNormal = o.p.HitNormal, HitTriangle = o.p.HitTriangle, Vertices = o.p.Vertices, HiddenByShorts = o.p.HiddenByShorts };
            }
            foreach (var x in plan)
            {
                var r = LiveSkinCut.Apply(_rig, x.s);
                if (r == null) { Debug.LogWarning("[Verletzungen] Wunde nicht geschnitten: " + x.m.id); continue; }
                _opened[x.m] = new Wound { Def = x.m, Cut = r, Patch = x.p };
                if (SkinDamageView.Supports(_rig.Skin)) _stamps.AddRange(OpenWounds.Margin(r, x.m, _rig.Scale));
            }
            return fine || _opened.Count > 0;
        }

        /// <summary>
        /// Amputationsstumpf: Fläche mit der Karte des Querschnitts, dazu die echten Knochenenden (ragen vor, weil sich die Muskeln
        /// zurückziehen), Gefäß- und Nervenstümpfe an ihrem Ort. null ohne Gewebe-Shader oder ohne geschlossenen Rand.
        /// </summary>
        SkinnedMeshRenderer Stump(SkinMark m, SkinMarks.Amputation a, Mesh mesh)
        {
            var wall = AnatomyBuilder.TissueMaterial();
            if (a.RimEdges == null || !wall.HasProperty("_UseSection")) return null;
            var data = _rig.Data; var skin = data.Meshes[0]; var rim = StumpBuilder.Rim(a.RimEdges); if (rim.Count < 20) return null;
            var o = a.PlanePoint.Select(x => (double)x).ToArray(); var nv = AnatomyBuilder.V(a.PlaneNormal).normalized; var n = new double[] { nv.x, nv.y, nv.z };
            var segs = SkinMarks.AmputationSegments(data, m.segments);
            var pts = rim.Select(v => new double[] { skin.Positions[3 * v], skin.Positions[3 * v + 1], skin.Positions[3 * v + 2] }).ToList();
            var map = StumpBuilder.Section(data, o, n, pts, segs); var s = StumpBuilder.Surface(map, skin.Positions, rim, _rig.Scale); if (s == null) return null;

            var tex = new Texture2D(map.Size, map.Size, TextureFormat.RGBA32, false, true) { name = "Querschnitt", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[map.Size * map.Size]; float far = 0.008f / _rig.Scale;
            for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(map.Kind[i] * 40), (byte)(255 * Mathf.Clamp01(map.Edge[i] / far)), map.Part[i], 255);
            tex.SetPixels32(px); tex.Apply(false, true);
            var mat = new Material(wall) { name = "Stumpf" }; float w = (float)(map.Size * map.Pixel);
            mat.SetTexture("_Section", tex); mat.SetFloat("_UseSection", 1); mat.SetVector("_SecO", new Vector4((float)map.Origin[0], (float)map.Origin[1], (float)map.Origin[2], far));
            mat.SetVector("_SecU", new Vector4((float)map.U[0], (float)map.U[1], (float)map.U[2], 0) * (1 / w)); mat.SetVector("_SecV", new Vector4((float)map.V[0], (float)map.V[1], (float)map.V[2], 0) * (1 / w));
            mat.SetVector("_SecN", nv); mat.SetFloat("_Blood", 0.05f); mat.SetFloat("_Clots", 1);
            int c = s.Src.Length;
            var smr = BuildSkinned("Stumpf " + m.id, s.Pos, null, s.SkinDistance, new float[4 * c], s.Src, null, s.Tris, mesh, null, 0, null, mat);
            smr.sharedMesh.SetUVs(1, s.SkinDistance.Select(d => new Vector3(d, 0.003f, 0.06f)).ToList());
            smr.sharedMesh.SetUVs(3, Enumerable.Repeat(new Vector4(1, 0.5f + 0.5f * nv.x, 0.5f + 0.5f * nv.y, 0.5f + 0.5f * nv.z), c).ToList());
            smr.shadowCastingMode = ShadowCastingMode.On;

            // Knochen: Rinde und Mark, 14 bzw. 7 mm über der Ebene gebrochen
            var side = Vector3.Cross(nv, Vector3.forward).normalized; int seed = 0; var bone = _rig.Bones[SegmentAt(skin, rim[0])]; int seg = SegmentAt(skin, rim[0]); var joint = AnatomyBuilder.V(data.Header.segments[seg].joint);
            foreach (var md in data.Meshes.Where(x => x.Info != null && x.Info.layer == "bone" && segs.Contains(x.Info.segment)))
            {
                var loops = StumpBuilder.Slice(md.Positions, md.Indices, o, n); if (loops.Count == 0) continue;
                float per = 0; foreach (var l in loops) for (int i = 0; i < l.Count; i++) { var p = l[i]; var q = l[(i + 1) % l.Count]; per += (float)System.Math.Sqrt((p[0] - q[0]) * (p[0] - q[0]) + (p[1] - q[1]) * (p[1] - q[1]) + (p[2] - q[2]) * (p[2] - q[2])); }
                var ctr = Vector3.zero; int cn = 0; foreach (var l in loops) foreach (var p in l) { ctr += new Vector3((float)p[0], (float)p[1], (float)p[2]); cn++; } ctr /= Mathf.Max(1, cn);
                bool big = per > 0.055f; ctr += nv * ((big ? 0.016f : 0.009f) / _rig.Scale); var pv = new[] { ctr.x, ctr.y, ctr.z };
                var parts = BoneFracture.Split(md.Positions, md.Indices, pv, a.PlaneNormal, new[] { side.x, side.y, side.z }, big ? FracturePattern.Transverse : FracturePattern.Oblique, _rig.Scale, 2.1f + seed++);
                var tip = BoneFracture.MarrowEnd(parts.Item1, pv, a.PlaneNormal, 0.045f / _rig.Scale, false, (big ? 0.0048f : 0.0026f) / _rig.Scale);
                Attach("Knochenstumpf " + md.Info.label, bone, joint, tip);
            }
            // Gefäße und Nerven: kurze Stümpfe, etwas aus der Fläche ragend
            foreach (var v in map.Vessels)
            {
                bool nerve = v.Layer == "nerve"; double r = System.Math.Max(v.Radius, 0.0014 / _rig.Scale);
                Attach(v.Label + " (Stumpf)", bone, joint, StumpBuilder.Tube(v.Center, n, nerve ? System.Math.Min(r, 0.004) : r, (nerve ? 0.016 : 0.011) / _rig.Scale, !nerve, 5 + seed++));
            }
            return smr;
        }

        /// <summary>Blut auf der Haut rings um den Stumpf: Bereich bis 6 cm vom Rand, Stärke nimmt nach proximal ab.</summary>
        SkinPatch Cuff(SkinMarks.Amputation a, HashSet<int> removed, float[] normals, float width)
        {
            var skin = _rig.Data.Meshes[0]; var P = skin.Positions; var N = a.PlaneNormal; var o = a.PlanePoint; int n0 = skin.Info.submeshes[0]; var map = new Dictionary<int, int>(); var v = new List<int>(); var t = new List<int>(); var f = new List<float>();
            System.Func<int, float> D = i => -((P[3 * i] - o[0]) * N[0] + (P[3 * i + 1] - o[1]) * N[1] + (P[3 * i + 2] - o[2]) * N[2]);
            for (int k = 0; k < n0; k += 3)
            {
                bool ok = true; for (int j = 0; j < 3 && ok; j++) { int i = skin.Indices[k + j]; float d = D(i); ok = d < width && d > -0.02f && P[3 * i] * o[0] > 0 && (removed == null || !removed.Contains(i)); }
                if (!ok) continue;
                for (int j = 0; j < 3; j++) { int i = skin.Indices[k + j]; if (!map.TryGetValue(i, out int q)) { q = v.Count; map[i] = q; v.Add(i); f.Add(Mathf.Clamp01(1 - D(i) / width)); } t.Add(q); }
            }
            var p = new SkinPatch { HitPoint = o, HitNormal = new[] { 0f, 0f, 1f }, HitTriangle = 0, Vertices = v.ToArray(), Falloff = f.ToArray(), RFalloff = f.ToArray(), Triangles = t.ToArray(), Src = new int[3 * v.Count], W = new float[3 * v.Count], Pos = new float[3 * v.Count], Nrm = new float[3 * v.Count] };
            for (int i = 0; i < v.Count; i++) { for (int j = 0; j < 3; j++) { p.Src[3 * i + j] = v[i]; p.Pos[3 * i + j] = P[3 * v[i] + j]; p.Nrm[3 * i + j] = normals[3 * v[i] + j]; } p.W[3 * i] = 1; }
            return p;
        }

        void Attach(string name, Transform bone, Vector3 joint, BoneEnd e)
        {
            var go = new GameObject(name); go.transform.SetParent(bone, false); go.transform.localPosition = -joint;
            go.AddComponent<MeshFilter>().sharedMesh = AnatomyBuilder.TissueMesh(name, e.Positions, e.Indices, e.Kind, null, 0.02f, 0.003f, 0.06f);
            go.AddComponent<MeshRenderer>().sharedMaterial = AnatomyBuilder.TissueMaterial();
        }

        /// <summary>Offene Kopfwunden: Ort (Ruhelage) und Radius, in dem Blut das Haar verklebt.</summary>
        public List<Vector4> HeadWounds() => _opened.Values.Where(w => w.Def.segments != null && w.Def.segments.Contains("Kopf"))
            .Select(w => new Vector4(w.Patch.HitPoint[0], w.Patch.HitPoint[1], w.Patch.HitPoint[2], (float)(0.5 * w.Cut.Length_m) + 0.022f / _rig.Scale)).ToList();

        /// <summary>Blutspiegel in der Wunde (Platzwunden stehen halb voll, ein Stich fast randvoll).</summary>
        void FinishWound(Wound w, Mesh skinMesh)
        {
            var mats = BloodLook.Materials(BloodLook.Kind.WoundLevel);
            if (mats == null) return;
            double level = w.Def.kind == "stichwunde" ? 0.10 : w.Def.kind == "offene_fraktur" ? 0.62 : 0.58;
            var l = OpenWounds.Level(w.Cut, level);
            if (l == null) return;
            int n = l.Src.Length; var u1 = new List<Vector4>(n); var u2 = new List<Vector4>(n);
            float cap = 0; foreach (var t in l.Thickness) cap = Mathf.Max(cap, t);
            for (int i = 0; i < n; i++) { u1.Add(new Vector4(l.Thickness[i] * _rig.Scale, l.Edge[i] * _rig.Scale, 0, 0)); u2.Add(new Vector4(cap * _rig.Scale, 0, 0, 0)); }
            var smr = BuildSkinned("Blut in der Wunde " + w.Def.id, l.Pos, null, l.Thickness, new float[4 * n], l.Src, null, l.Tris, skinMesh, null, 0, null, mats[0]);
            smr.sharedMesh.SetUVs(1, u1); smr.sharedMesh.SetUVs(2, u2); smr.sharedMaterials = mats;
            w.Level = smr;
        }

        /// <summary>Schmierfilm auf der Haut (blutspur): dünnes Blut, das in Fließrichtung verläuft.</summary>
        SkinnedMeshRenderer Smear(Mark mk, SkinPatch p, Mesh mesh, float lift)
        {
            var mats = BloodLook.Materials(BloodLook.Kind.Smear);
            var smr = BuildSkinned("Blut " + mk.Def.id, p.Pos, p.Nrm, p.RFalloff, new float[4 * p.RFalloff.Length], p.Src, p.W, p.Triangles, mesh, mk.Kind, lift * 0.8f, null, mats[0]);
            smr.sharedMaterials = mats;
            int seg = SegmentAt(_rig.Data.Meshes[0], p.Vertices.Length > 0 ? p.Vertices[0] : 0);
            var g = _rig.Bones[seg].InverseTransformDirection(Vector3.down); var n = new Vector3(p.HitNormal[0], p.HitNormal[1], p.HitNormal[2]);
            var flow = Vector3.ProjectOnPlane(g, n); if (flow.magnitude < 0.2f) flow = Vector3.ProjectOnPlane(new Vector3(0.7f, 0.2f, 0.4f), n);
            mk.Mpb.SetVector("_Flow", flow.normalized); mk.Mpb.SetFloat("_Film", 0.055f); mk.Mpb.SetFloat("_Seed", (mk.Def.id ?? "").Length);
            mk.Mpb.SetFloat("_So2", 0.8f);
            return smr;
        }

        /// <summary>
        /// Quelle eines Rinnsals an einem echten Schnitt: Ecke des tiefer liegenden Wundrands (Rückgabe) und als Startpunkt der Bahn eine
        /// Hautecke 9 mm weiter abwärts — der eingesunkene Rand selbst wäre für den steilsten Abstieg eine Mulde.
        /// </summary>
        int Lip(Wound w, int r, int count, float[] normals, float[][] gSeg, ref int start)
        {
            var c = w.Cut; var skin = _rig.Data.Meshes[0]; int col = Mathf.Clamp((int)(c.WallColumns * (0.28f + 0.44f * (r + 0.5f) / count)), 1, c.WallColumns - 2);
            var g = AnatomyBuilder.V(gSeg[SegmentAt(skin, c.Source[c.WallStart])]); var m = new Vector3((float)c.Geometry.M[0], (float)c.Geometry.M[1], (float)c.Geometry.M[2]);
            int rim = RimVertex(c, col, Vector3.Dot(g, m) >= 0 ? 1 : -1); var p = Pos(skin, rim); var n = new Vector3(normals[3 * rim], normals[3 * rim + 1], normals[3 * rim + 2]);
            var t = Vector3.ProjectOnPlane(g, n); if (t.magnitude < 0.05f) return -1;
            var q = p + t.normalized * (0.009f / _rig.Scale); float best = float.MaxValue; int s0 = skin.Info.submeshes[0];
            for (int k = 0; k < s0; k++) { int v = skin.Indices[k]; float d = (Pos(skin, v) - q).sqrMagnitude; if (d < best) { best = d; start = v; } }
            return rim;
        }

        static Vector3 Pos(AnatomyMeshData md, int i) => new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]);

        /// <summary>Hautecke am Wundrand zu einer Spalte der Wundwand (Seite +1 oder −1): nächste Hautecke zur obersten Wandecke.</summary>
        int RimVertex(SkinCutResult c, int col, int side)
        {
            var md = c.Mesh; var p = Pos(md, c.WallStart + (side > 0 ? 0 : c.WallColumns * c.WallRowCount) + col * c.WallRowCount); int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < c.WallStart; i++) { float d = (Pos(md, i) - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
            return best;
        }

        void UpdateWound(Wound w, double t, bool xray)
        {
            var o = w.Owner; if (o == null) return;
            bool hem = DefOf(w.Def.injuryId)?.effects?.Any(e => e.effectType == "Hemorrhage") ?? false;
            double lost = _sim.Engine.InjuryBloodLoss_mL(w.Def.injuryId);
            float dry = (float)UpdateDryness(o, lost, t);
            if (w.Level != null)
            {
                w.Level.forceRenderingOff = xray;
                w.Mpb.SetFloat("_Clot", Mathf.Clamp01((float)(t / 600)) * (hem ? 0.5f : 1f)); w.Mpb.SetFloat("_So2", hem ? 0.75f : 0.5f); w.Mpb.SetFloat("_Fill", 1);
                w.Level.SetPropertyBlock(w.Mpb);
            }
            // Wundwände: Teilnetz 2 der Haut (ein Werkstoff für alle Wunden), trocknet am Rand an
            if (_rig.Skin.sharedMaterials.Length > 2)
            {
                if (_wallMpb == null) _wallMpb = new MaterialPropertyBlock();
                _wallMpb.SetFloat("_Dry", dry * 0.35f); _wallMpb.SetFloat("_Pallor", Mathf.Clamp01((float)(_sim.Vitals.BloodLossFraction - 0.15) / 0.3f));
                _rig.Skin.SetPropertyBlock(_wallMpb, 2);
            }
            if (o.Streams.Count > 0) UpdateStreams(o, lost, t, hem, dry, !xray);
        }
    }
}

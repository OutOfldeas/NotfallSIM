using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Schnitt in die Haut des Patienten im Schockraum (z. B. Thorakotomie, Laparotomie), ohne den Körper neu aufzubauen:
    /// Die Haut wird mit <see cref="SkinCut"/> geöffnet und das vorhandene Unity-Netz ersetzt. Alles, was bereits an den
    /// Hautecken hängt — Atmungs-, Körperfett- und Schwellungs-Blendshapes, Normale der Ruhelage, gekürzte Teilnetze nach
    /// einer Amputation — wird über die Herkunft je Ecke (<see cref="SkinCutResult.Source"/>) auf die neuen Ecken übertragen.
    /// Alte Ecken behalten ihren Index, die Auflagen der Verletzungszeichen bleiben gültig.
    /// </summary>
    public static class LiveSkinCut
    {
        public static SkinCutResult Apply(AnatomyRig rig, SkinCutSpec spec)
        {
            if (rig?.Skin == null || spec == null) return null;
            int si = rig.Data.Meshes.FindIndex(m => m.Info.layer == "skin");
            if (si < 0) return null;
            var md = rig.Data.Meshes[si];
            var smr = rig.Skin;
            var mesh = smr.sharedMesh;
            int n0 = mesh.vertexCount;
            if (n0 != md.Positions.Length / 3) { Debug.LogWarning("[Schnitt] Hautnetz und Anatomiedaten passen nicht zusammen."); return null; }

            if (spec.Refine_m > 0) { Refine(rig, si, spec); md = rig.Data.Meshes[si]; }
            var cut = rig.Cut;
            var r = SkinCut.Apply(Current(rig, si), spec, null, cut?.Depth, cut?.Sub, SkinCut.TissueFromModel(rig.Data), cut?.Kind, cut?.Color, cut?.Closed);
            if (r == null) return null;
            Transfer(smr, md, r.Mesh, r.Source, r.Source);
            rig.Data.Meshes[si] = r.Mesh;
            rig.Cut = new SkinCutSnapshot { Mesh = r.Mesh, Depth = r.WallDepth, Sub = r.Subcutis, Kind = r.Tissue, Color = r.TissueColor, Closed = r.Closed };
            AnatomyBuilder.SetWoundAttributes(smr, r.WallDepth, r.Subcutis, r.Tissue, r.TissueColor);
            return r;
        }

        /// <summary>Hautnetz mit dem aktuellen Stand der Teilnetze (Amputation kürzt Teilnetz 0).</summary>
        static AnatomyMeshData Current(AnatomyRig rig, int si)
        {
            var md = rig.Data.Meshes[si]; var mesh = rig.Skin.sharedMesh;
            var subs = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++) subs.Add(mesh.GetTriangles(s));
            while (subs.Count < 2) subs.Add(new int[0]);
            var info = SkinCut.Clone(md.Info);
            info.submeshes = subs.Select(x => x.Length).ToArray();
            info.indexCount = info.submeshes.Sum();
            return new AnatomyMeshData { Info = info, Positions = md.Positions, Indices = subs.SelectMany(x => x).ToArray(), Bones = md.Bones, Weight0 = md.Weight0, Detail = md.Detail, BlendShapes = md.BlendShapes };
        }

        /// <summary>Haut um die Schnittlinie feiner vernetzen (Wundrand ≈ 1 mm statt 4 mm).</summary>
        static void Refine(AnatomyRig rig, int si, SkinCutSpec spec) => Refine(rig, si, SkinRefine.Near(Current(rig, si), spec.Start, spec.End, spec.Refine_m));

        /// <summary>Haut an einer Ebene feiner vernetzen (Amputation), nur Ecken der angegebenen Segmente.</summary>
        public static void RefinePlane(AnatomyRig rig, float[] o, float[] n, double edge, double reach, HashSet<int> segments)
        {
            int si = rig.Data.Meshes.FindIndex(m => m.Info.layer == "skin"); if (si < 0) return;
            var h = rig.Data.Header; float limit = 0.12f;      // nur die betroffene Gliedmaße, nicht die Gegenseite auf gleicher Höhe
            Refine(rig, si, SkinRefine.Near(Current(rig, si), (x, y, z) =>
            {
                double dx = x - o[0], dy = y - o[1], dz = z - o[2], d = dx * n[0] + dy * n[1] + dz * n[2], r = System.Math.Sqrt(System.Math.Max(0, dx * dx + dy * dy + dz * dz - d * d));
                return r > limit || x * o[0] < 0 ? 1 : System.Math.Abs(d);
            }, edge, reach));
        }

        static void Refine(AnatomyRig rig, int si, SkinRefineResult f)
        {
            if (f == null) return;
            var md = rig.Data.Meshes[si];
            Transfer(rig.Skin, md, f.Mesh, f.A, f.B);
            rig.Data.Meshes[si] = f.Mesh;
            var c = rig.Cut; int n = f.A.Length;
            if (c == null) return;
            rig.Cut = new SkinCutSnapshot { Mesh = f.Mesh, Depth = SkinRefine.Pad(c.Depth, 1, n, -1), Sub = SkinRefine.Pad(c.Sub, 1, n, 0), Kind = SkinRefine.Pad(c.Kind, 1, n, -1),
                                            Color = SkinRefine.Pad(c.Color, 4, n, 0), Closed = SkinRefine.Spread(c.Closed, 3, n, f.A, f.B) };
            AnatomyBuilder.SetWoundAttributes(rig.Skin, rig.Cut.Depth, rig.Cut.Sub, rig.Cut.Kind, rig.Cut.Color);
        }

        /// <summary>
        /// Unity-Netz auf das neue Hautnetz umstellen. Jede neue Ecke übernimmt das Mittel ihrer Eltern <paramref name="A"/>, <paramref name="B"/>
        /// (Schnitt: beide gleich) für alles, was am alten Netz hing: Versatz, Gewichte (auch der Bruchstücke), Blendshapes, Merkmale.
        /// </summary>
        static void Transfer(SkinnedMeshRenderer smr, AnatomyMeshData old, AnatomyMeshData md, int[] A, int[] B)
        {
            var mesh = smr.sharedMesh; int n0 = mesh.vertexCount, n = md.Positions.Length / 3;
            var oldV = mesh.vertices; var oldW = mesh.boneWeights; var ofs = new Vector3[n]; var v = new Vector3[n]; var w = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]); int a = A[i], b = B[i];
                if (a == i) { ofs[i] = oldV[i] - new Vector3(old.Positions[3 * i], old.Positions[3 * i + 1], old.Positions[3 * i + 2]); w[i] = oldW[i]; }
                else { ofs[i] = (ofs[a] + ofs[b]) * 0.5f; w[i] = a == b ? w[a] : Mix(w[a], w[b]); }
                v[i] = p + ofs[i];
            }
            var uv2 = new List<Vector3>(); mesh.GetUVs(2, uv2); var uv5 = new List<Vector2>(); mesh.GetUVs(5, uv5);
            var bind = mesh.bindposes;
            // Blendshapes sichern (Name, Gewicht, Deltas je Bild)
            var shapes = new List<(string name, float weight, List<(float w, Vector3[] dv)> frames)>();
            for (int b = 0; b < mesh.blendShapeCount; b++)
            {
                var frames = new List<(float, Vector3[])>();
                for (int f = 0; f < mesh.GetBlendShapeFrameCount(b); f++)
                {
                    var dv = new Vector3[n0];
                    mesh.GetBlendShapeFrameVertices(b, f, dv, null, null);
                    frames.Add((mesh.GetBlendShapeFrameWeight(b, f), Spread(dv, n, A, B)));
                }
                shapes.Add((mesh.GetBlendShapeName(b), smr.GetBlendShapeWeight(b), frames));
            }

            mesh.Clear(false);
            mesh.ClearBlendShapes();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.SetUVs(0, Enumerable.Range(0, n).Select(i => new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2])).ToList());
            if (uv2.Count == n0) mesh.SetUVs(2, Spread(uv2.ToArray(), n, A, B).ToList());
            AnatomyBuilder.SkinDetail(mesh, md, uv5.Count != n0);
            if (uv5.Count == n0)     // Krümmung übernehmen: am feineren Netz neu gerechnet wäre sie nur an den alten Kanten ungleich null
            {
                var c = Spread(uv5.Select(x => new Vector3(x.x, x.y, 0)).ToArray(), n, A, B); mesh.SetUVs(5, c.Select(x => new Vector2(x.x, x.y)).ToList());
            }
            mesh.boneWeights = w;
            mesh.bindposes = bind;
            var sm = md.Info.submeshes;
            mesh.subMeshCount = sm.Length;
            int off = 0;
            for (int s = 0; s < sm.Length; s++)
            {
                var tri = new int[sm[s]];
                System.Array.Copy(md.Indices, off, tri, 0, sm[s]);
                mesh.SetTriangles(tri, s);
                off += sm[s];
            }
            foreach (var sh in shapes) foreach (var fr in sh.frames) mesh.AddBlendShapeFrame(sh.name, fr.w, fr.dv, null, null);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            smr.sharedMesh = mesh;
            for (int b = 0; b < shapes.Count; b++) smr.SetBlendShapeWeight(b, shapes[b].weight);
        }

        static Vector3[] Spread(Vector3[] v, int n, int[] A, int[] B)
        {
            var r = new Vector3[n];
            for (int i = 0; i < n; i++) r[i] = A[i] == i ? v[i] : A[i] == B[i] ? r[A[i]] : (r[A[i]] + r[B[i]]) * 0.5f;
            return r;
        }

        /// <summary>Mittel zweier Knochengewichte (höchstens vier Knochen).</summary>
        static BoneWeight Mix(BoneWeight a, BoneWeight b)
        {
            var acc = new Dictionary<int, float>();
            System.Action<int, float> Add = (k, w) => { if (w > 0) acc[k] = (acc.TryGetValue(k, out var x) ? x : 0) + w * 0.5f; };
            Add(a.boneIndex0, a.weight0); Add(a.boneIndex1, a.weight1); Add(a.boneIndex2, a.weight2); Add(a.boneIndex3, a.weight3);
            Add(b.boneIndex0, b.weight0); Add(b.boneIndex1, b.weight1); Add(b.boneIndex2, b.weight2); Add(b.boneIndex3, b.weight3);
            var t = acc.OrderByDescending(x => x.Value).Take(4).ToArray(); float sum = t.Sum(x => x.Value); var r = new BoneWeight();
            if (sum <= 0) return a;
            if (t.Length > 0) { r.boneIndex0 = t[0].Key; r.weight0 = t[0].Value / sum; }
            if (t.Length > 1) { r.boneIndex1 = t[1].Key; r.weight1 = t[1].Value / sum; }
            if (t.Length > 2) { r.boneIndex2 = t[2].Key; r.weight2 = t[2].Value / sum; }
            if (t.Length > 3) { r.boneIndex3 = t[3].Key; r.weight3 = t[3].Value / sum; }
            return r;
        }

        /// <summary>
        /// Wunden in den Segmenten <paramref name="segments"/> schließen (Kompression/Druckverband: Wundränder aneinander, Wände
        /// verschwinden) — als Blendshape <paramref name="name"/> mit Gewicht 100. false, wenn dort keine offene Wunde ist.
        /// </summary>
        public static bool AddClosure(AnatomyRig rig, string name, ICollection<string> segments)
        {
            var h = rig?.Data?.Header; var md = rig?.Cut?.Mesh;
            if (h == null || md == null) return false;
            return AddClosure(rig, name, i => segments.Contains(h.segments[md.Weight0[i] >= 128 ? md.Bones[2 * i] : md.Bones[2 * i + 1]].name));
        }

        /// <summary>Wunden an den Ecken, für die <paramref name="include"/> gilt, schließen (z. B. Halsbereich bei Kompression).</summary>
        public static bool AddClosure(AnatomyRig rig, string name, System.Func<int, bool> include)
        {
            var c = rig?.Cut;
            if (c?.Closed == null || rig.Skin == null) return false;
            var mesh = rig.Skin.sharedMesh;
            int n = mesh.vertexCount;
            if (c.Closed.Length != 3 * n || mesh.GetBlendShapeIndex(name) >= 0) return false;
            var dv = new Vector3[n]; bool any = false;
            for (int i = 0; i < n; i++)
            {
                if (!include(i)) continue;
                var d = new Vector3(c.Closed[3 * i], c.Closed[3 * i + 1], c.Closed[3 * i + 2]);
                if (d.sqrMagnitude < 1e-12f) continue;
                dv[i] = d; any = true;
            }
            if (!any) return false;
            var weights = Enumerable.Range(0, mesh.blendShapeCount).Select(b => rig.Skin.GetBlendShapeWeight(b)).ToList();
            mesh.AddBlendShapeFrame(name, 100f, dv, null, null);
            rig.Skin.sharedMesh = mesh;
            for (int b = 0; b < weights.Count; b++) rig.Skin.SetBlendShapeWeight(b, weights[b]);
            rig.Skin.SetBlendShapeWeight(mesh.GetBlendShapeIndex(name), 100f);
            return true;
        }
    }
}

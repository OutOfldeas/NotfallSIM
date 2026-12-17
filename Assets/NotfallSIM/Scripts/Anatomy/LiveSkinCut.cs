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

            // aktueller Stand der Teilnetze (Amputation kürzt Teilnetz 0)
            var subs = new List<int[]>();
            for (int s = 0; s < mesh.subMeshCount; s++) subs.Add(mesh.GetTriangles(s));
            while (subs.Count < 2) subs.Add(new int[0]);
            var info = SkinCut.Clone(md.Info);
            info.submeshes = subs.Select(x => x.Length).ToArray();
            info.indexCount = info.submeshes.Sum();
            var cur = new AnatomyMeshData { Info = info, Positions = md.Positions, Indices = subs.SelectMany(x => x).ToArray(), Bones = md.Bones, Weight0 = md.Weight0, BlendShapes = md.BlendShapes };
            var cut = rig.Cut;
            var r = SkinCut.Apply(cur, spec, null, cut?.Depth, cut?.Sub, SkinCut.TissueFromModel(rig.Data), cut?.Kind, cut?.Color);
            if (r == null) return null;

            int n = r.Mesh.Positions.Length / 3;
            var src = r.Source;
            // Ecken: neue Ruhelage + Versatz, den das alte Netz an der Herkunftsecke hatte (Netz = Modell, ggf. verändert)
            var oldV = mesh.vertices;
            var v = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                var p = new Vector3(r.Mesh.Positions[3 * i], r.Mesh.Positions[3 * i + 1], r.Mesh.Positions[3 * i + 2]);
                int k = src[i];
                v[i] = p + (oldV[k] - new Vector3(md.Positions[3 * k], md.Positions[3 * k + 1], md.Positions[3 * k + 2]));
            }
            var uv2Old = new List<Vector3>(); mesh.GetUVs(2, uv2Old);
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
                    frames.Add((mesh.GetBlendShapeFrameWeight(b, f), dv));
                }
                shapes.Add((mesh.GetBlendShapeName(b), smr.GetBlendShapeWeight(b), frames));
            }

            mesh.Clear(false);
            mesh.ClearBlendShapes();
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.SetUVs(0, Enumerable.Range(0, n).Select(i => new Vector3(r.Mesh.Positions[3 * i], r.Mesh.Positions[3 * i + 1], r.Mesh.Positions[3 * i + 2])).ToList());
            if (uv2Old.Count == n0) mesh.SetUVs(2, Enumerable.Range(0, n).Select(i => uv2Old[src[i]]).ToList());
            var w = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                float w0 = r.Mesh.Weight0[i] / 255f;
                w[i] = new BoneWeight { boneIndex0 = r.Mesh.Bones[2 * i], weight0 = w0, boneIndex1 = r.Mesh.Bones[2 * i + 1], weight1 = 1 - w0 };
            }
            mesh.boneWeights = w;
            mesh.bindposes = bind;
            var sm = r.Mesh.Info.submeshes;
            mesh.subMeshCount = sm.Length;
            int off = 0;
            for (int s = 0; s < sm.Length; s++)
            {
                var tri = new int[sm[s]];
                System.Array.Copy(r.Mesh.Indices, off, tri, 0, sm[s]);
                mesh.SetTriangles(tri, s);
                off += sm[s];
            }
            foreach (var sh in shapes)
                foreach (var fr in sh.frames)
                {
                    var dv = new Vector3[n];
                    for (int i = 0; i < n; i++) dv[i] = fr.dv[src[i]];
                    mesh.AddBlendShapeFrame(sh.name, fr.w, dv, null, null);
                }
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            smr.sharedMesh = mesh;
            for (int b = 0; b < shapes.Count; b++) smr.SetBlendShapeWeight(b, shapes[b].weight);

            rig.Data.Meshes[si] = r.Mesh;
            rig.Cut = new SkinCutSnapshot { Mesh = r.Mesh, Depth = r.WallDepth, Sub = r.Subcutis, Kind = r.Tissue, Color = r.TissueColor };
            AnatomyBuilder.SetWoundAttributes(smr, r.WallDepth, r.Subcutis, r.Tissue, r.TissueColor);
            return r;
        }
    }
}

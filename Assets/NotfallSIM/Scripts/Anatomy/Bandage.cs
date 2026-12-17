using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Sichtbarer Verband: Ring aus der Haut eines Segments (Querschnitt um einen Punkt der Längsachse), um einige Millimeter nach
    /// außen versetzt und an dieselben Knochen gebunden — Druckverband über der Wunde (weiße Binde) bzw. Tourniquet proximal
    /// (schmaler dunkler Gurt). Aktuelle Blendshapes (Körperfett, Schwellung) werden eingerechnet, damit der Ring nicht in der Haut
    /// verschwindet.
    /// </summary>
    public static class Bandage
    {
        public static readonly Color Gauze = new Color(0.93f, 0.92f, 0.88f), Strap = new Color(0.12f, 0.13f, 0.15f);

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

        /// <summary>Ring um das Segment bei Achsenlage <paramref name="at"/> mit Breite <paramref name="width"/> (Modelleinheiten).</summary>
        public static GameObject Add(AnatomyRig rig, string segment, float at, float width, float thickness, Color color, string name)
        {
            var smr = rig?.Skin;
            var sg = rig?.Data.Header.segments.FirstOrDefault(s => s.name == segment);
            if (smr == null || sg?.joint == null || sg.end == null) return null;
            int segIndex = System.Array.IndexOf(rig.Data.Header.segments, sg);
            var md = rig.Data.Meshes.First(m => m.Info.layer == "skin");
            var mesh = smr.sharedMesh;
            int n = mesh.vertexCount;
            if (n != md.Positions.Length / 3) return null;
            Vector3 a = AnatomyBuilder.V(sg.joint), b = AnatomyBuilder.V(sg.end), ax = b - a;
            float len = ax.magnitude; ax /= len;
            float centre = at * len;

            // aktuelle Form der Haut: Ecken + gewichtete Blendshapes
            var v = mesh.vertices;
            var dv = new Vector3[n];
            for (int s = 0; s < mesh.blendShapeCount; s++)
            {
                float w = smr.GetBlendShapeWeight(s) / 100f;
                if (w <= 0 || mesh.GetBlendShapeFrameCount(s) == 0) continue;
                mesh.GetBlendShapeFrameVertices(s, mesh.GetBlendShapeFrameCount(s) - 1, dv, null, null);
                for (int i = 0; i < n; i++) v[i] += dv[i] * w;
            }
            var nrm = mesh.normals;
            bool[] inBand = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int seg = md.Weight0[i] >= 128 ? md.Bones[2 * i] : md.Bones[2 * i + 1];
                var p = new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]);
                float t = Vector3.Dot(p - a, ax);
                inBand[i] = seg == segIndex && Mathf.Abs(t - centre) <= width / 2;
            }
            var tris = mesh.GetTriangles(0);
            var map = new Dictionary<int, int>(); var outV = new List<Vector3>(); var outW = new List<BoneWeight>(); var outT = new List<int>();
            var bw = mesh.boneWeights;
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                if (!inBand[tris[k]] || !inBand[tris[k + 1]] || !inBand[tris[k + 2]]) continue;
                for (int j = 0; j < 3; j++)
                {
                    int i = tris[k + j];
                    if (!map.TryGetValue(i, out int o))
                    {
                        o = outV.Count; map[i] = o;
                        outV.Add(v[i] + (nrm.Length == n ? nrm[i] : Vector3.zero) * thickness);
                        outW.Add(bw[i]);
                    }
                    outT.Add(o);
                }
            }
            if (outT.Count == 0) return null;
            var band = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            band.SetVertices(outV);
            band.boneWeights = outW.ToArray();
            band.bindposes = mesh.bindposes;
            band.SetTriangles(outT, 0);
            band.RecalculateNormals();
            band.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(smr.transform.parent, false);
            go.transform.localPosition = smr.transform.localPosition; go.transform.localRotation = smr.transform.localRotation; go.transform.localScale = smr.transform.localScale;
            var r = go.AddComponent<SkinnedMeshRenderer>();
            r.sharedMesh = band; r.bones = smr.bones; r.rootBone = smr.rootBone;
            r.sharedMaterial = AnatomyBuilder.Lit(color, 0.15f);
            r.updateWhenOffscreen = true;
            return go;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using NotfallSIM.Crash;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Frakturen am Patienten im Schockraum: Knochen an der Bruchfläche geteilt (<see cref="BoneFracture"/>), distales Fragment
    /// samt distalen Segmenten an einem eigenen Knochen und nach den vier Dislokationsrichtungen verschoben
    /// (<see cref="FractureSpecs"/>); Haut und Muskeln distal der Bruchstelle hängen am Fragment. Offene Fraktur: das
    /// proximale Knochenende bleibt auch ohne Röntgenblick sichtbar und ragt durch die Haut.
    /// </summary>
    public static class FractureView
    {
        /// <summary>Wendet die Frakturen der Verletzungen an (nach dem Aufbau und der Lagerung, vor den Hautzeichen).</summary>
        public static int Apply(AnatomyRig rig, IEnumerable<string> injuryIds)
        {
            if (rig == null || rig.Skin == null) return 0;
            var data = rig.Data; var h = data.Header;
            int count = 0;
            foreach (var spec in FractureSpecs.For(injuryIds))
            {
                int si = data.SegmentIndex(spec.Segment);
                if (si < 0) continue;
                try { ApplyOne(rig, spec, si); count++; }
                catch (System.Exception e) { Debug.LogWarning($"[Fraktur] {spec.Label}: {e.Message}"); }
            }
            if (count > 0) Debug.Log($"[Fraktur] {count} Fraktur(en) mit Fehlstellung dargestellt");
            return count;
        }

        static void ApplyOne(AnatomyRig rig, FractureSpecs.Spec spec, int si)
        {
            var data = rig.Data; var seg = data.Header.segments[si];
            Vector3 joint = AnatomyBuilder.V(seg.joint), end = AnatomyBuilder.V(seg.end);
            Vector3 axis = end - joint, dir = axis.normalized;
            Vector3 pivotLocal = axis * spec.Fraction, pivotModel = joint + pivotLocal;
            float side = spec.Segment.EndsWith("rechts") ? 1 : -1;
            float m = 1f / Mathf.Max(1e-4f, rig.Scale);   // Meter → Modelleinheiten

            // Knochen des Fragments an der Bruchstelle; distale Segmente hängen daran
            var segBone = rig.Bones[si];
            var frag = new GameObject(spec.Segment + " (distales Fragment)").transform;
            frag.SetParent(segBone, false);
            frag.localPosition = pivotLocal;
            frag.localRotation = Quaternion.identity;
            foreach (var d in spec.Distal) { int di = data.SegmentIndex(d); if (di >= 0) rig.Bones[di].SetParent(frag, true); }

            // Haut und Muskeln distal der Bruchstelle an das Fragment (Ruhelage: Bindpose aus der des Segments)
            Reweight(rig.Skin, si, pivotLocal, dir, frag, rig.Scale);
            foreach (var p in rig.Parts) if (p.Skinned != null) Reweight(p.Skinned, si, pivotLocal, dir, frag, rig.Scale);

            // Knochen teilen
            var sideAxis = new[] { 1f, 0f, 0f };
            foreach (var name in spec.Bones ?? new string[0])
            {
                var md = data.Meshes.FirstOrDefault(x => x.Info.name == name);
                var part = rig.Parts.FirstOrDefault(x => x.Info.name == name && x.Filter != null);
                if (md == null || part == null) continue;
                var pieces = BoneFracture.Split(md.Positions, md.Indices, new[] { pivotModel.x, pivotModel.y, pivotModel.z }, new[] { dir.x, dir.y, dir.z },
                                                sideAxis, spec.Pattern, rig.Scale, 1.3f + si);
                part.Filter.sharedMesh = ToMesh(pieces.Item1, name + " (proximal)");
                // distales Stück: gleiche Darstellung, am Fragment; Ursprung wie beim Segment (Modellkoordinaten − Bruchstelle)
                var go = new GameObject(part.Renderer.gameObject.name + " (distal)");
                go.transform.SetParent(frag, false);
                go.transform.localPosition = -pivotModel + (joint - AnatomyBuilder.V(data.Header.segments[Mathf.Clamp(md.Info.segment, 0, data.Header.segments.Length - 1)].joint));
                go.layer = part.Renderer.gameObject.layer;
                var mf = go.AddComponent<MeshFilter>(); mf.sharedMesh = ToMesh(pieces.Item2, name + " (distal)");
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = part.Renderer.sharedMaterial;
                mr.shadowCastingMode = part.Renderer.shadowCastingMode;
                mr.enabled = part.Renderer.enabled;
                rig.Parts.Add(new AnatomyPart { Info = part.Info, Renderer = mr, Filter = mf });

                // offene Fraktur: proximales Tibiaende durch die Haut, immer sichtbar
                if (spec.Open && name.Contains("tibia"))
                {
                    var tip = BoneFracture.MarrowEnd(pieces.Item1, new[] { pivotModel.x, pivotModel.y, pivotModel.z }, new[] { dir.x, dir.y, dir.z }, 0.07f * m, false, 0.0045f * m);
                    var eo = new GameObject("Knochenende (offene Fraktur)");
                    eo.transform.SetParent(part.Renderer.transform.parent, false);
                    eo.transform.localPosition = part.Renderer.transform.localPosition;
                    eo.AddComponent<MeshFilter>().sharedMesh = AnatomyBuilder.TissueMesh(name + " (Ende)", tip.Positions, tip.Indices, tip.Kind, null, 0.02f, 0.003f, 0.06f);
                    eo.AddComponent<MeshRenderer>().sharedMaterial = AnatomyBuilder.TissueMaterial();
                }
            }

            // Fehlstellung: Varus (ad axim), Außenrotation (ad peripheriam), Verkürzung (ad longitudinem), Versatz (ad latus)
            // Der Achsenknick liegt in der Ebene der Liegefläche: Das Bein liegt auf, die Schwerkraft lässt keine Fehlstellung in die Luft zu.
            // (Vorher um die Achse des schon außenrotierten Oberschenkels — der Fuß schwebte 9 cm über der Matratze.)
            var ventral = frag.parent.InverseTransformDirection(rig.Root.transform.forward);
            var rot = Quaternion.AngleAxis(-side * spec.Varus_deg, ventral) * Quaternion.AngleAxis(-side * spec.ExtRotation_deg, dir);
            var shift = -dir * spec.Shortening_m + new Vector3(-side, 0, 0) * spec.ShiftMedial_m + new Vector3(0, 0, -1) * spec.ShiftPosterior_m;
            frag.localRotation = rot;
            frag.localPosition = pivotLocal + shift * m;

            // Starre Weichteile des Segments (Gefäße, Nerven): distal der Bruchstelle mit dem Fragment, gleicher Übergang wie Haut und Muskeln
            foreach (var p in rig.Parts)
            {
                if (p.Filter == null || p.Filter.sharedMesh == null || p.Info.layer == "bone" || p.Info.segment != si) continue;
                var src = p.Filter.sharedMesh; var v = src.vertices; var at = p.Filter.transform.localPosition - pivotLocal; bool any = false;
                for (int i = 0; i < v.Length; i++)
                {
                    Vector3 q = v[i] + at; float w = FractureSpecs.DistalShare(Vector3.Dot(q, dir) * rig.Scale); if (w <= 0) continue;
                    v[i] += (rot * q + shift * m - q) * w; any = true;
                }
                if (!any) continue;
                var bent = new Mesh { name = src.name, indexFormat = src.indexFormat }; bent.vertices = v; bent.triangles = src.triangles; bent.RecalculateNormals(); bent.RecalculateBounds(); p.Filter.sharedMesh = bent;
            }
        }

        /// <summary>Gewichte des Segments distal der Bruchstelle (weicher Übergang ±3 cm) auf einen neuen Knochen.</summary>
        static void Reweight(SkinnedMeshRenderer smr, int si, Vector3 pivotLocal, Vector3 dir, Transform frag, float scale)
        {
            var mesh = smr.sharedMesh;
            if (mesh == null || si >= mesh.bindposes.Length) return;
            var bones = smr.bones.ToList(); var bind = mesh.bindposes.ToList();
            var weights = mesh.boneWeights; var verts = mesh.vertices;
            int fi = bones.Count;
            bool any = false;
            for (int v = 0; v < verts.Length; v++)
            {
                var bw = weights[v];
                float wS = (bw.boneIndex0 == si ? bw.weight0 : 0) + (bw.boneIndex1 == si ? bw.weight1 : 0) + (bw.boneIndex2 == si ? bw.weight2 : 0);
                if (wS <= 0) continue;
                var local = bind[si].MultiplyPoint3x4(verts[v]);
                float share = FractureSpecs.DistalShare(Vector3.Dot(local - pivotLocal, dir) * scale);
                if (share <= 0) continue;
                float move = wS * share;
                if (bw.boneIndex0 == si) bw.weight0 -= move * (bw.weight0 / wS);
                if (bw.boneIndex1 == si) bw.weight1 -= move * (bw.weight1 / wS);
                if (bw.boneIndex2 == si) bw.weight2 -= move * (bw.weight2 / wS);
                if (bw.weight2 <= 0) { bw.boneIndex2 = fi; bw.weight2 = move; }
                else { bw.boneIndex3 = fi; bw.weight3 = move; }
                weights[v] = Sorted(bw);
                any = true;
            }
            if (!any) return;
            bones.Add(frag);
            bind.Add(Matrix4x4.Translate(-pivotLocal) * bind[si]);
            mesh.bindposes = bind.ToArray();
            mesh.boneWeights = weights;
            smr.bones = bones.ToArray();
            smr.quality = SkinQuality.Bone4;
        }

        static BoneWeight Sorted(BoneWeight b)
        {
            var w = new[] { (b.boneIndex0, b.weight0), (b.boneIndex1, b.weight1), (b.boneIndex2, b.weight2), (b.boneIndex3, b.weight3) }
                    .OrderByDescending(x => x.Item2).ToArray();
            float sum = w.Sum(x => Mathf.Max(0, x.Item2));
            if (sum <= 0) sum = 1;
            return new BoneWeight
            {
                boneIndex0 = w[0].Item1, weight0 = Mathf.Max(0, w[0].Item2) / sum, boneIndex1 = w[1].Item1, weight1 = Mathf.Max(0, w[1].Item2) / sum,
                boneIndex2 = w[2].Item1, weight2 = Mathf.Max(0, w[2].Item2) / sum, boneIndex3 = w[3].Item1, weight3 = Mathf.Max(0, w[3].Item2) / sum
            };
        }

        static Mesh ToMesh(BonePiece b, string name)
        {
            int n = b.VertexCount;
            var v = new Vector3[n];
            for (int i = 0; i < n; i++) v[i] = new Vector3(b.Positions[3 * i], b.Positions[3 * i + 1], b.Positions[3 * i + 2]);
            var mesh = new Mesh { name = name };
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.vertices = v;
            mesh.triangles = b.Indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

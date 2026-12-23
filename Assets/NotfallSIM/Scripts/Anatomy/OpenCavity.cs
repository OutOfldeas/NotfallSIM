using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Organe des Anatomiemodells, die in einer eröffneten Bauch- oder Brusthöhle zu sehen sind (Laparotomie, Clamshell-Thorakotomie):
    /// eigene Netze mit dem Gewebe-Shader an derselben Stelle wie im Röntgenblick. Das Herz schlägt im Takt der Simulation.
    /// </summary>
    public class OpenCavity : MonoBehaviour
    {
        readonly List<Renderer> _parts = new List<Renderer>(); readonly HashSet<string> _have = new HashSet<string>();
        Transform _heart; Vector3 _heartCenter, _heartHome; float _phase; double _hr; bool _arrest;

        /// <summary>Organe (und angeschnittene Rippen) in der Nähe der Schnitte zeigen.</summary>
        public static OpenCavity Show(AnatomyRig rig, IList<SkinCutResult> cuts, OpenCavity old)
        {
            var c = old != null ? old : rig.Root.AddComponent<OpenCavity>();
            foreach (var p in rig.Parts.ToList())
            {
                if (p.Info == null || p.Info.layer != "organ" || p.Renderer == null || c._have.Contains(p.Info.name)) continue;
                var md = rig.Data.Meshes.FirstOrDefault(m => m.Info == p.Info); if (md == null || !Near(md, cuts)) continue;
                // Netzkanten der Organe sind etwa 8 mm lang: an der Öffnung feiner und gewölbt vernetzen, sonst glänzen Facetten
                var fine = SkinRefine.Near(md, (x, y, z) => Dist(x, y, z, cuts), 0.0032, 0.075, 3); if (fine != null) { md = fine.Mesh; SkinRefine.Smooth(md.Positions, md.Indices, 8); }
                int n = md.Positions.Length / 3; var kind = new float[n]; var rgb = new float[3 * n]; var col = p.Info.color ?? new[] { 0.7f, 0.4f, 0.35f };
                for (int i = 0; i < n; i++) { kind[i] = (float)TissueKind.Organ; for (int j = 0; j < 3; j++) rgb[3 * i + j] = col[j]; }
                var go = new GameObject("Organ " + p.Info.label); go.transform.SetParent(p.Renderer.transform.parent, false);
                go.transform.localPosition = p.Renderer.transform.localPosition; go.transform.localRotation = p.Renderer.transform.localRotation;
                go.AddComponent<MeshFilter>().sharedMesh = AnatomyBuilder.TissueMesh(p.Info.name, md.Positions, md.Indices, kind, rgb, 0.02f, 0.003f, 0.06f);
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = AnatomyBuilder.TissueMaterial(); c._parts.Add(r); c._have.Add(p.Info.name);
                if (p.Info.name == "wall of heart") { c._heart = go.transform; c._heartHome = go.transform.localPosition; c._heartCenter = r.GetComponent<MeshFilter>().sharedMesh.bounds.center; }
            }
            return c;
        }

        static double Dist(double px, double py, double pz, IList<SkinCutResult> cuts)
        {
            double best = 9;
            foreach (var r in cuts)
            {
                var g = r.Geometry; double x = px - g.A[0], y = py - g.A[1], z = pz - g.A[2], t = x * g.U[0] + y * g.U[1] + z * g.U[2], d = x * g.M[0] + y * g.M[1] + z * g.M[2], h = -(x * g.N[0] + y * g.N[1] + z * g.N[2]);
                double along = System.Math.Max(0, System.Math.Max(-t, t - g.Length)); if (h < 0.12) best = System.Math.Min(best, System.Math.Max(System.Math.Abs(d), along));
            }
            return best;
        }

        /// <summary>Liegt ein Teil des Organs unter der Öffnung (Abstand zur Schnittebene bis Öffnung + 3 cm, Tiefe bis 12 cm)?</summary>
        static bool Near(AnatomyMeshData md, IList<SkinCutResult> cuts)
        {
            foreach (var r in cuts)
            {
                var g = r.Geometry;
                for (int i = 0; i + 2 < md.Positions.Length; i += 9)
                {
                    double x = md.Positions[i] - g.A[0], y = md.Positions[i + 1] - g.A[1], z = md.Positions[i + 2] - g.A[2];
                    double t = (x * g.U[0] + y * g.U[1] + z * g.U[2]) / g.Length, d = x * g.M[0] + y * g.M[1] + z * g.M[2], h = -(x * g.N[0] + y * g.N[1] + z * g.N[2]);
                    if (t > -0.05 && t < 1.05 && System.Math.Abs(d) < 0.07 && h > -0.02 && h < 0.13) return true;
                }
            }
            return false;
        }

        public void SetVisible(bool on) { foreach (var r in _parts) if (r != null) r.forceRenderingOff = !on; }
        public void Beat(double hr, bool arrest) { _hr = hr; _arrest = arrest; }

        void Update()
        {
            if (_heart == null) return;
            // Systole etwa ein Drittel der Herzperiode, Verkleinerung um 6 % je Richtung (≈ 17 % Volumen, Darstellung); im Stillstand schlaff
            _phase = Mathf.Repeat(_phase + Time.deltaTime * (float)(_arrest ? 0 : _hr) / 60f, 1f);
            float s = _phase < 0.36f ? Mathf.Sin(Mathf.PI * _phase / 0.36f) : 0, k = 1 - 0.06f * s;
            _heart.localScale = Vector3.one * k; _heart.localPosition = _heartHome + _heartCenter * (1 - k);
        }
    }
}

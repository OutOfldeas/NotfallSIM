using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Hautnetz einer Ragdoll mit echten Schnitten: hält das aktuelle (ggf. geschnittene) Netz und baut den
    /// SkinnedMeshRenderer nach jedem Schnitt neu auf (Teilnetz 2 = Wundwände, Material NotfallSIM/WoundWall).
    /// </summary>
    public class SkinCutState : MonoBehaviour
    {
        public AnatomyData Data { get; private set; }
        public AnatomyMeshData Mesh { get; private set; }
        /// <summary>Meter je Modelleinheit (Ecken der Ragdoll = Modell × Scale).</summary>
        public float Scale { get; private set; }
        public int Cuts { get; private set; }
        float[] _depth, _sub, _kind, _color, _closed;
        double _bmi; bool _male;
        Material _skin, _shorts;
        SkinnedMeshRenderer _smr;

        public void Init(AnatomyData data, AnatomyMeshData md, float scale, double bmi, bool male, Material skin, Material shorts)
        {
            Data = data; Mesh = md; Scale = scale; _bmi = bmi; _male = male; _skin = skin; _shorts = shorts;
            _smr = GetComponent<SkinnedMeshRenderer>();
            Rebuild();
        }

        /// <summary>
        /// Nach jedem Neuaufbau des Netzes: wer der Haut weitere Knochen angehängt hat (Fehlstellung bei Frakturen,
        /// <see cref="Crash.FractureDisplay"/>), hängt sie hier an das neue Netz. Ohne das wäre die Fehlstellung nach dem ersten Schnitt weg.
        /// </summary>
        public event System.Action<SkinnedMeshRenderer> Rebuilt;

        /// <summary>Hosen-Teilnetz nicht mehr zeichnen (die Unterhose ist ein eigenes Netz, <see cref="PatientDress"/>).</summary>
        public void HideShorts(Material hidden) { _shorts = hidden; }

        void Rebuild()
        {
            var old = _smr.sharedMesh;
            var mesh = AnatomyBuilder.RagdollSkinMesh(Data, Mesh, Scale, _depth, _sub, _kind, _color);
            _smr.sharedMesh = mesh;
            _smr.sharedMaterials = mesh.subMeshCount > 2 ? new[] { _skin, _shorts, AnatomyBuilder.WoundWallMaterial() }
                                 : mesh.subMeshCount > 1 ? new[] { _skin, _shorts } : new[] { _skin };
            BodyFatShape.Apply(_smr, Data, Mesh, _bmi, _male, 1f);   // Mesh bereits in Metern
            Rebuilt?.Invoke(_smr);
            if (old != null && old != mesh) Destroy(old);
        }

        /// <summary>
        /// Schnitt (Modellkoordinaten) in die Haut übernehmen. Anfang und Ende werden auf die Haut gelegt (sie stammen aus den
        /// Kontaktpunkten der Kollisionskörper); Tiefe in Metern. Gibt true zurück, wenn die Haut geöffnet wurde.
        /// </summary>
        public bool Cut(float[] start, float[] end, float[] inside, double depth_m)
        {
            if (Mesh == null || start == null || end == null) return false;
            System.Func<float[], float[]> Onto = p =>
            {
                if (inside == null) return p;
                var dir = new[] { inside[0] - p[0], inside[1] - p[1], inside[2] - p[2] };
                return StabChannel.SkinEntry(Data, p, dir);
            };
            var spec = new SkinCutSpec { Start = Onto(start), End = Onto(end), Inside = inside, Depth_m = depth_m / Mathf.Max(Scale, 1e-4f), Refine_m = 0.0013 };
            // Klaffen nach der Spaltlinie: quer zu ihr weiter als entlang (crash_marks.json gapeAlongLanger)
            if (inside != null)
            {
                var mid = new[] { (spec.Start[0] + spec.End[0]) / 2, (spec.Start[1] + spec.End[1]) / 2, (spec.Start[2] + spec.End[2]) / 2 };
                var dir = new[] { inside[0] - mid[0], inside[1] - mid[1], inside[2] - mid[2] };
                SkinTear.ApplyLanger(spec, TissueColumn.Sample(Data, mid, dir, 0.12), GapeAlongLanger);
            }
            return Apply(spec);
        }

        /// <summary>Klaffen entlang der Spaltlinie relativ zu quer (aus crash_marks.json, sonst 0,4).</summary>
        public static double GapeAlongLanger = 0.4;

        /// <summary>
        /// Fertige Schnittvorgabe (Modelleinheiten, z. B. Platzwunde oder Stichspalt aus <see cref="SkinTear"/>) übernehmen; Anfang und
        /// Ende werden auf die Haut gelegt.
        /// </summary>
        public bool Open(SkinCutSpec spec)
        {
            if (Mesh == null || spec?.Start == null || spec.End == null) return false;
            if (spec.Inside != null)
            {
                System.Func<float[], float[]> Onto = p => StabChannel.SkinEntry(Data, p, new[] { spec.Inside[0] - p[0], spec.Inside[1] - p[1], spec.Inside[2] - p[2] });
                var cp = spec.Copy(); cp.Start = Onto(spec.Start); cp.End = Onto(spec.End); spec = cp;
            }
            return Apply(spec);
        }

        /// <summary>Ergebnis des letzten Schnitts (Lage, durchtrennte Strukturen über <see cref="SkinCut.Severed"/>).</summary>
        public SkinCutResult Last { get; private set; }

        /// <summary>Durchtrennte Gefäße und Nerven des letzten Schnitts (Bezeichnungen).</summary>
        public List<string> SeveredLabels() =>
            Last == null ? new List<string>() : SkinCut.Severed(Data, Last.Geometry).Select(x => x.Label).Distinct().ToList();

        /// <summary>Befundzusatz zum letzten Schnitt: durchtrennte Gefäße und Nerven im Wundgrund (leer, wenn keine).</summary>
        public string SeveredText()
        {
            if (Last == null) return "";
            var sev = SkinCut.Severed(Data, Last.Geometry);
            return sev.Count == 0 ? "" : "; in der Wunde durchtrennt: " + string.Join(", ", sev.Select(x => x.Label).Distinct());
        }

        /// <summary>Haut samt Werten je Ecke für den Schockraum (null ohne Schnitt).</summary>
        public SkinCutSnapshot Snapshot() => Cuts > 0 ? new SkinCutSnapshot { Mesh = Mesh, Depth = _depth, Sub = _sub, Kind = _kind, Color = _color, Closed = _closed } : null;

        bool Apply(SkinCutSpec spec)
        {
            if (spec.Refine_m > 0)
            {
                var fine = SkinRefine.Near(Mesh, spec.Start, spec.End, spec.Refine_m);
                if (fine != null)
                {
                    int n = fine.A.Length; Mesh = fine.Mesh;
                    _depth = SkinRefine.Pad(_depth, 1, n, -1); _sub = SkinRefine.Pad(_sub, 1, n, 0); _kind = SkinRefine.Pad(_kind, 1, n, -1); _color = SkinRefine.Pad(_color, 4, n, 0); _closed = SkinRefine.Spread(_closed, 3, n, fine.A, fine.B);
                }
            }
            var r = SkinCut.Apply(Mesh, spec, null, _depth, _sub, SkinCut.TissueFromModel(Data), _kind, _color, _closed);
            if (r == null) return false;
            Last = r;
            Mesh = r.Mesh; _depth = r.WallDepth; _sub = r.Subcutis; _kind = r.Tissue; _color = r.TissueColor; _closed = r.Closed;
            Cuts++;
            Rebuild();
            return true;
        }
    }
}

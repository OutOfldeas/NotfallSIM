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
        float[] _depth, _sub, _kind, _color;
        double _bmi; bool _male;
        Material _skin, _shorts;
        SkinnedMeshRenderer _smr;

        public void Init(AnatomyData data, AnatomyMeshData md, float scale, double bmi, bool male, Material skin, Material shorts)
        {
            Data = data; Mesh = md; Scale = scale; _bmi = bmi; _male = male; _skin = skin; _shorts = shorts;
            _smr = GetComponent<SkinnedMeshRenderer>();
            Rebuild();
        }

        void Rebuild()
        {
            var old = _smr.sharedMesh;
            var mesh = AnatomyBuilder.RagdollSkinMesh(Data, Mesh, Scale, _smr.bones.Length, _depth, _sub, _kind, _color);
            _smr.sharedMesh = mesh;
            _smr.sharedMaterials = mesh.subMeshCount > 2 ? new[] { _skin, _shorts, AnatomyBuilder.WoundWallMaterial() }
                                 : mesh.subMeshCount > 1 ? new[] { _skin, _shorts } : new[] { _skin };
            BodyFatShape.Apply(_smr, Data, Mesh, _bmi, _male, 1f);   // Mesh bereits in Metern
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
            var spec = new SkinCutSpec { Start = Onto(start), End = Onto(end), Inside = inside, Depth_m = depth_m / Mathf.Max(Scale, 1e-4f) };
            var r = SkinCut.Apply(Mesh, spec, null, _depth, _sub, SkinCut.TissueFromModel(Data), _kind, _color);
            if (r == null) return false;
            Mesh = r.Mesh; _depth = r.WallDepth; _sub = r.Subcutis; _kind = r.Tissue; _color = r.TissueColor;
            Cuts++;
            Rebuild();
            return true;
        }
    }
}

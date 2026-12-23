using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Spritzspuren einer arteriellen Blutung auf Trage und Boden: Je Herzschlag fliegen einige Tropfen auf der berechneten Bahn
    /// (<see cref="BloodStains"/>, Geschwindigkeit aus dem systolischen Druck an der Wunde) und hinterlassen Flecken in physikalischer Größe.
    /// Ein Netz für alle Flecken; ist es voll, wird der älteste ersetzt.
    /// </summary>
    public partial class InjuryVisuals
    {
        const int MaxStains = 600;
        Mesh _stainMesh; Vector3[] _sv; readonly List<Vector4> _s1 = new List<Vector4>(), _s2 = new List<Vector4>(); int _stainNext, _stainCount; bool _stainsDirty; Renderer _stainRenderer; MaterialPropertyBlock _stainMpb; double _lastSpurt = -1e9;
        readonly System.Random _stainRnd = new System.Random(11);

        /// <param name="dir">Strahlrichtung (Welt)</param>
        void Spatter(Bleeding b, Vector3 dir, float speed, int count, double t)
        {
            if (_file.spurt == null || _file.bloodPool == null || BloodLook.Materials(BloodLook.Kind.Drops) == null) return;
            var o = b.Emitter.position; _lastSpurt = t;
            for (int i = 0; i < count; i++)
            {
                // Tropfenradius 0,6–2,2 mm, kleine häufiger; die Säule reißt in der Druckkurve auf: Geschwindigkeit 45–100 %, Streuung ±6°
                double u = _stainRnd.NextDouble(), r = 0.0006 + 0.0016 * u * u; float q = 0.45f + 0.55f * (float)_stainRnd.NextDouble();
                var d = (dir + new Vector3((float)_stainRnd.NextDouble() - 0.5f, (float)_stainRnd.NextDouble() - 0.5f, (float)_stainRnd.NextDouble() - 0.5f) * 0.21f).normalized * (speed * q);
                var s = BloodStains.Fly(new double[] { o.x, o.y, o.z }, new double[] { d.x, d.y, d.z }, r, _file.spurt, _file.bloodPool, _mattressTop, MattressHalfWidth, MattressHalfLength);
                if (s.HasValue) AddStain(s.Value);
            }
        }

        void AddStain(BloodStain s)
        {
            if (_stainMesh == null)
            {
                _stainMesh = new Mesh { name = "Spritzspuren" }; _sv = new Vector3[4 * MaxStains]; var n = new Vector3[4 * MaxStains]; var tri = new int[6 * MaxStains];
                for (int i = 0; i < n.Length; i++) { n[i] = Vector3.up; _s1.Add(Vector4.zero); _s2.Add(new Vector4(1e-4f, 0, 0, 0)); }
                for (int i = 0; i < MaxStains; i++) { int a = 4 * i, k = 6 * i; tri[k] = a; tri[k + 1] = a + 1; tri[k + 2] = a + 2; tri[k + 3] = a + 2; tri[k + 4] = a + 1; tri[k + 5] = a + 3; }
                _stainMesh.vertices = _sv; _stainMesh.normals = n; _stainMesh.SetTriangles(tri, 0);
                var go = new GameObject("Spritzspuren"); go.transform.SetParent(transform, false); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                go.AddComponent<MeshFilter>().sharedMesh = _stainMesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = BloodLook.Materials(BloodLook.Kind.Drops); r.shadowCastingMode = ShadowCastingMode.Off; _stainRenderer = r; _stainMpb = new MaterialPropertyBlock();
            }
            const float M = 1.45f;     // Quadrat größer als der Fleck: Platz für die Zacken
            int q = 4 * _stainNext; _stainNext = (_stainNext + 1) % MaxStains; _stainCount = Mathf.Min(MaxStains, _stainCount + 1);
            var c = new Vector3((float)s.X, (float)s.Y + 0.0012f, (float)s.Z); var d = new Vector3((float)s.DirX, 0, (float)s.DirZ); var w = new Vector3(d.z, 0, -d.x); float hl = (float)s.Length_m / 2 * M, hw = (float)s.Width_m / 2 * M, seed = (float)_stainRnd.NextDouble();
            for (int k = 0; k < 4; k++)
            {
                float a = (k & 1) == 0 ? -1 : 1, b = (k & 2) == 0 ? -1 : 1; _sv[q + k] = c + d * (a * hl) + w * (b * hw);
                _s1[q + k] = new Vector4(a * M, b * M, Mathf.Clamp((float)s.Thickness_mm, 0.03f, 0.8f), seed); _s2[q + k] = new Vector4((float)(s.Width_m / 2), s.Spines, 0, 0);
            }
            _stainsDirty = true;
        }

        void UpdateStains(double t)
        {
            if (_stainMesh == null) return;
            if (_stainsDirty)
            {
                _stainMesh.vertices = _sv; _stainMesh.SetUVs(0, _sv); _stainMesh.SetUVs(1, _s1); _stainMesh.SetUVs(2, _s2); _stainMesh.RecalculateBounds(); _stainsDirty = false;
            }
            // dünne Flecken (≈ 0,1 mm) trocknen wie der Film auf der Haut
            _stainMpb.SetFloat("_Dry", (float)SkinMarks.Dryness(_file.drying, t - _lastSpurt)); _stainMpb.SetFloat("_So2", 0.9f); _stainRenderer.SetPropertyBlock(_stainMpb);
        }
    }
}

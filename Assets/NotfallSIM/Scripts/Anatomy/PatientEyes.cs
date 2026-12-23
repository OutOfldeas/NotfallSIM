using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Augäpfel mit Hornhaut, Iris und Pupille, Wimpern und Lidschluss. Der Zustand (<see cref="EyeSigns"/>) kommt aus der Simulation:
    /// offene Augen und Blinzeln bei GCS ≥ 14, geschlossene bei Bewusstlosigkeit und Narkose, weite Pupille bei Einklemmung.
    /// </summary>
    public class PatientEyes : MonoBehaviour
    {
        /// <summary>Sichtbarer Irisdurchmesser 11,7 mm (weiß-zu-weiß-Abstand Erwachsener, 11–12,5 mm).</summary>
        public const float IrisDiameter_mm = 11.7f;

        class Eye { public Transform T; public Material M; public int Shape = -1; public float Upper = 12, Gap = 29; }
        readonly Eye[] _eye = new Eye[2];
        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Material> _lash = new List<Material>();
        static readonly Color LashColor = new Color(0.055f, 0.045f, 0.04f), LidColor = new Color(0.70f, 0.50f, 0.42f);
        const float LashWidth_m = 0.00014f;
        SkinnedMeshRenderer _skin;
        EyeState _state = new EyeState { PupilRight_mm = EyeSigns.Normal_mm, PupilLeft_mm = EyeSigns.Normal_mm, Awake = true };
        float _closure, _blinkAt = 3, _blink, _gazeAt, _pr = EyeSigns.Normal_mm, _pl = EyeSigns.Normal_mm; Vector2 _gaze, _gazeTo;

        public IEnumerable<Renderer> Renderers => _renderers;
        public void Set(EyeState s) => _state = s;
        public void SetColor(float pallor, float red) { foreach (var e in _eye) if (e != null) { e.M.SetFloat("_Pallor", pallor); e.M.SetFloat("_Red", red); } }

        public static PatientEyes Add(SkinnedMeshRenderer skin, AnatomyData data, AnatomyMeshData md, float unit)
        {
            var sh = Resources.Load<Shader>("Eye") ?? Shader.Find("NotfallSIM/Eye");
            if (sh == null || !EyeSigns.Centers(data, out var cr, out var cl, out float radius)) return null;
            int hi = data.SegmentIndex("Kopf"); if (hi < 0) return null;
            var head = skin.bones[hi]; var joint = AnatomyBuilder.V(data.Header.segments[hi].joint);
            var c = skin.gameObject.AddComponent<PatientEyes>(); c._skin = skin;
            var ball = Ball(); var names = md.Info.blendShapes ?? new string[0];
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? 1 : -1; var ctr = k == 0 ? cr : cl; int si = System.Array.IndexOf(names, k == 0 ? "LidschlussRechts" : "LidschlussLinks");
                var go = new GameObject(k == 0 ? "Auge rechts" : "Auge links");
                go.transform.SetParent(head, false);
                go.transform.localPosition = (AnatomyBuilder.V(ctr) - joint) * unit;
                go.transform.localScale = Vector3.one * (radius * 0.985f * unit);
                go.AddComponent<MeshFilter>().sharedMesh = ball;
                var m = new Material(sh) { name = go.name }; m.SetFloat("_Iris", IrisDiameter_mm * 0.0005f / radius);
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                c._renderers.Add(r);
                var e = new Eye { T = go.transform, M = m, Shape = si >= 0 ? skin.sharedMesh.GetBlendShapeIndex(names[si]) : -1 };
                if (si >= 0 && si < md.BlendShapes.Count)
                {
                    EyeSigns.LidMargin(md, si, ctr, side, out var az, out var up, out var gap);
                    int mid = 10; e.Upper = up[mid]; e.Gap = gap[mid];
                    var lash = Lashes(skin, md, hi, names[si], ctr, radius, side, unit, az, up, gap);
                    c._renderers.Add(lash); c._lash.Add(lash.sharedMaterial);
                }
                c._eye[k] = e;
            }
            c.Step(0);
            return c;
        }

        /// <summary>Kugel mit Hornhautwölbung (Radius 1), z = Blickrichtung; nur die vordere Hälfte ist je zu sehen.</summary>
        static Mesh Ball()
        {
            const int R = 40, S = 64; var v = new List<Vector3>(); var t = new List<int>();
            for (int r = 0; r <= R; r++)
                for (int s = 0; s < S; s++)
                {
                    float th = Mathf.PI * 0.62f * Mathf.Pow(r / (float)R, 1.15f), ph = 2 * Mathf.PI * s / S, x = Mathf.Sin(th);
                    float bump = 0.10f * Mathf.Pow(Mathf.Max(0, 1 - Sq(x / 0.43f)), 1.4f) * (th < 1 ? 1 : 0);
                    v.Add(new Vector3(x * Mathf.Cos(ph), x * Mathf.Sin(ph), Mathf.Cos(th)) * (1 + bump));
                }
            for (int r = 0; r < R; r++)
                for (int s = 0; s < S; s++) { int a = r * S + s, b = r * S + (s + 1) % S, c = a + S, d = b + S; t.AddRange(new[] { a, c, b, b, c, d }); }
            var m = new Mesh { name = "Augapfel" }; m.SetVertices(v); m.SetTriangles(t, 0); m.SetUVs(0, v); m.RecalculateNormals(); m.RecalculateBounds();
            // Außen soll vorn sein (Umlaufsinn prüfen)
            var n = m.normals; if (Vector3.Dot(n[S * 6], v[S * 6]) < 0) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); }
            return m;
        }

        static float Sq(float x) => x * x;

        /// <summary>Wimpern: schmale, gebogene Dreiecksstreifen am Lidrand; beim Lidschluss drehen die oberen mit dem Lid.</summary>
        static Renderer Lashes(SkinnedMeshRenderer skin, AnatomyMeshData md, int head, string shape, float[] ctr, float radius, int side, float unit, float[] az, float[] up, float[] gap)
        {
            var c = AnatomyBuilder.V(ctr); var v = new List<Vector3>(); var t = new List<int>(); var dv = new List<Vector3>(); var rnd = new System.Random(side + 5);
            System.Func<float, float, float, Vector3> P = (a, e, r) => { float ar = a * Mathf.Deg2Rad, er = e * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(er) * Mathf.Sin(ar) * side, Mathf.Sin(er), Mathf.Cos(er) * Mathf.Cos(ar)) * r; };
            foreach (bool upper in new[] { true, false })
            {
                int count = upper ? 84 : 46;
                for (int i = 0; i < count; i++)
                {
                    float f = (i + (float)rnd.NextDouble() * 0.9f) / count, a = Mathf.Lerp(-30, 40, f); int b = Mathf.Clamp((int)((a - az[0]) / 4), 0, az.Length - 2); float w = (a - az[b]) / 4;
                    float g = Mathf.Lerp(gap[b], gap[b + 1], w), e = Mathf.Lerp(up[b], up[b + 1], w) - (upper ? 0 : g); if (g < 4) continue;
                    float len = (upper ? Mathf.Lerp(0.0055f, 0.0088f, f) : 0.0042f) * (0.8f + 0.4f * (float)rnd.NextDouble()), lean = ((float)rnd.NextDouble() - 0.5f) * 14 + (f - 0.45f) * 26;
                    var root = P(a, e, radius + 0.0016f); var o = P(a, e, 1); var u = Vector3.up * (upper ? 1 : -1); var s = Vector3.Cross(Vector3.up, o).normalized * side;
                    var d1 = (o + s * Mathf.Tan(lean * Mathf.Deg2Rad) * 0.8f - u * 0.15f).normalized; int b0 = v.Count; const int K = 4;
                    for (int k = 0; k <= K; k++)
                    {
                        float q = k / (float)K; var pt = root + d1 * (len * q * 0.85f) + u * (len * q * q * 0.75f); float hw = 0.00006f * (1.2f - q);
                        foreach (int sg in new[] { -1, 1 })
                        {
                            var x = pt + s * (hw * sg); v.Add((c + x) * unit);
                            if (upper) { float an = -g * 1.0f * Mathf.Deg2Rad; var ax = Vector3.right; float cs = Mathf.Cos(an), sn = Mathf.Sin(an); var y = new Vector3(x.x, x.y * cs + x.z * sn, -x.y * sn + x.z * cs); dv.Add((y - x) * unit); }
                            else dv.Add(Vector3.zero);
                        }
                        if (k > 0) { int z = b0 + 2 * k; t.AddRange(new[] { z - 2, z - 1, z, z, z - 1, z + 1 }); }
                    }
                }
            }
            int n = v.Count, src = 0; float best = 9;     // eine Hautecke am Kopf als Träger der Gewichte
            for (int i = 0; i < md.Positions.Length / 3; i++) { float d = (new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]) - c - new Vector3(0, 0.025f, 0.015f)).sqrMagnitude; if (d < best) { best = d; src = i; } }
            var idx = new int[n]; for (int i = 0; i < n; i++) idx[i] = src;
            var mat = AnatomyBuilder.Lit(LashColor, 0.35f, true);
            return SkinOverlay.Create(skin, "Wimpern", idx, v.ToArray(), t.ToArray(), mat, mesh => mesh.AddBlendShapeFrame(shape, 100f, dv.ToArray(), null, null), false).Renderer;
        }

        void Update() { Step(Time.deltaTime); FadeLashes(); }

        /// <summary>Ab etwa 25 cm Abstand ist eine Wimper schmaler als ein Pixel: Ihre Farbe geht dann im Verhältnis Breite/Pixel in die
        /// der Lider über (gleiche mittlere Helligkeit), statt als einzelne schwarze Punkte stehen zu bleiben.</summary>
        void FadeLashes()
        {
            var cam = Camera.main; if (cam == null || _lash.Count == 0 || _eye[0] == null || _eye[0].T == null) return;
            float px = 2 * Vector3.Distance(cam.transform.position, _eye[0].T.position) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, cam.pixelHeight);
            var col = Color.Lerp(LidColor, LashColor, Mathf.Clamp01(LashWidth_m / Mathf.Max(px, 1e-6f)));
            foreach (var m in _lash) if (m != null) m.SetColor("_BaseColor", col);
        }

        void Step(float dt)
        {
            // Lider: Zustand weich einstellen, wach alle 3–6 s ein Lidschlag (~150 ms)
            _closure = Mathf.MoveTowards(_closure, _state.LidClosure, dt * 1.5f);
            if (dt <= 0) _closure = _state.LidClosure;
            if (_state.Awake) { _blinkAt -= dt; if (_blinkAt <= 0) { _blink = 0.16f; _blinkAt = Random.Range(3f, 6f); } } else _blink = 0;
            _blink = Mathf.Max(0, _blink - dt);
            float shut = Mathf.Max(_closure, _blink > 0 && dt > 0 ? Mathf.Sin(Mathf.PI * Mathf.Clamp01(_blink / 0.16f)) : 0);
            // Pupillen reagieren in etwa einer halben Sekunde
            _pr = Mathf.MoveTowards(_pr, _state.PupilRight_mm, dt * 6); _pl = Mathf.MoveTowards(_pl, _state.PupilLeft_mm, dt * 6);
            // Blick: wach kleine Sprünge, sonst geradeaus
            _gazeAt -= dt; if (_gazeAt <= 0) { _gazeTo = _state.Awake ? new Vector2(Random.Range(-9f, 9f), Random.Range(-5f, 7f)) : Vector2.zero; _gazeAt = Random.Range(0.8f, 3.5f); }
            float m = Mathf.Min(1, dt * 18); _gaze = new Vector2(Mathf.Lerp(_gaze.x, _gazeTo.x, m), Mathf.Lerp(_gaze.y, _gazeTo.y, m));
            for (int k = 0; k < 2; k++)
            {
                var e = _eye[k]; if (e == null || e.T == null) continue;
                e.T.localRotation = Quaternion.Euler(-_gaze.y, _gaze.x, 0);
                e.M.SetFloat("_Pupil", k == 0 ? _pr : _pl);
                e.M.SetVector("_Lids", new Vector4(e.Upper - e.Gap * shut - _gaze.y, e.Upper - e.Gap - _gaze.y, 0, 0));
                if (e.Shape >= 0 && _skin != null && e.Shape < _skin.sharedMesh.blendShapeCount) _skin.SetBlendShapeWeight(e.Shape, 100 * shut);
            }
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Was über der Haut liegt: Augen, Wimpern, kurzes Haar und Unterhose als eigene Netze. Lage und Dichte kommen aus den Merkmalen
    /// der Haut (<see cref="AnatomyMeshData.Detail"/>); ohne Merkmale (ältere body.bin) entsteht nichts und alles bleibt wie bisher.
    /// Haar: Schalen, die vom Wirbel aus liegen (oben 20 mm, seitlich 9 mm). Unterhose: Membran über der Haut (gespannter Stoff
    /// überbrückt Mulden und liegt auf Erhebungen auf), 2 mm stark. Schnittführung und Haarlängen sind Darstellung.
    /// </summary>
    public static class PatientDress
    {
        public class Parts
        {
            public PatientEyes Eyes; public SkinOverlay Hair, Shorts;
            /// <summary>Haar um Kopfwunden mit Blut verkleben (höchstens zwei Orte in der Ruhelage, Radius in Modelleinheiten).</summary>
            public void HairBlood(IList<Vector4> at, float dry)
            {
                var m = Hair != null ? Hair.Renderer.sharedMaterial : null; if (m == null || !m.HasProperty("_BloodA")) return;
                m.SetVector("_BloodA", at.Count > 0 ? at[0] : Vector4.zero); m.SetVector("_BloodB", at.Count > 1 ? at[1] : Vector4.zero); m.SetFloat("_BloodDry", dry);
            }
            public IEnumerable<Renderer> Renderers()
            {
                if (Hair != null) yield return Hair.Renderer;
                if (Shorts != null) yield return Shorts.Renderer;
                if (Eyes != null) foreach (var r in Eyes.Renderers) yield return r;
            }
        }

        public static readonly Color HairColor = new Color(0.17f, 0.12f, 0.085f), ShortsColor = new Color(0.20f, 0.23f, 0.31f);

        /// <param name="unit">Netzeinheiten der Haut je Modelleinheit (Schockraum 1, Ragdoll = Körpergröße/Modellhöhe)</param>
        public static Parts Add(SkinnedMeshRenderer skin, AnatomyData data, AnatomyMeshData md, float unit, int hairLayers = 16)
        {
            var p = new Parts();
            if (skin == null || md?.Detail == null || skin.sharedMesh.vertexCount * 8 > md.Detail.Length) return p;
            try { p.Eyes = PatientEyes.Add(skin, data, md, unit); } catch (System.Exception e) { Debug.LogWarning("[Augen] " + e.Message); }
            try { p.Hair = Hair(skin, md, unit, hairLayers); } catch (System.Exception e) { Debug.LogWarning("[Haar] " + e.Message); }
            try { p.Shorts = Shorts(skin, md, unit); } catch (System.Exception e) { Debug.LogWarning("[Unterhose] " + e.Message); }
            if (p.Shorts != null && skin.sharedMaterials.Length > 1)
            {
                var ms = skin.sharedMaterials; ms[1] = Hidden(); skin.sharedMaterials = ms;
                var cut = skin.GetComponent<SkinCutState>(); if (cut != null) cut.HideShorts(Hidden());     // Ragdoll: gilt auch nach dem nächsten Schnitt
            }
            return p;
        }

        static Vector3 Rest(AnatomyMeshData md, int i) => new Vector3(md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2]);

        static Material Make(string shader, string name)
        {
            var sh = Resources.Load<Shader>(shader) ?? Shader.Find("NotfallSIM/" + shader);
            return sh != null && sh.isSupported ? new Material(sh) { name = name } : null;
        }

        static AnatomyMeshData _clothFor; static Vector3[] _cloth; static bool[] _clothFree;
        static Material _hidden;
        /// <summary>Werkstoff, der nichts zeichnet: für das Hosen-Teilnetz der Haut, sobald die Unterhose ein eigenes Netz ist.</summary>
        static Material Hidden()
        {
            if (_hidden == null) { _hidden = Make("Cloth", "Verdeckt"); if (_hidden != null) _hidden.SetFloat("_Hide", 1); }
            return _hidden;
        }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

        // ---------------------------------------------------------------- Haar

        static SkinOverlay Hair(SkinnedMeshRenderer skin, AnatomyMeshData md, float unit, int layers)
        {
            var mat = Make("Hair", "Haar"); if (mat == null) return null;
            mat.SetColor("_HairColor", HairColor);
            var tris = skin.sharedMesh.GetTriangles(0); var v = skin.sharedMesh.vertices; var n = skin.sharedMesh.normals;
            var map = new Dictionary<int, int>(); var src = new List<int>(); var t0 = new List<int>();
            for (int k = 0; k + 2 < tris.Length; k += 3)
            {
                if (md.Detail[8 * tris[k] + 1] < 12 && md.Detail[8 * tris[k + 1] + 1] < 12 && md.Detail[8 * tris[k + 2] + 1] < 12) continue;
                for (int j = 0; j < 3; j++)
                {
                    int i = tris[k + j];
                    if (!map.TryGetValue(i, out int o)) { o = src.Count; map[i] = o; src.Add(i); }
                    t0.Add(o);
                }
            }
            int m = src.Count; if (m == 0) return null;
            var whorl = new Vector3(0.008f, 0.800f, -0.062f);        // Haarwirbel am Hinterkopf
            var pos = new Vector3[m * layers]; var idx = new int[m * layers]; var tri = new List<int>(t0.Count * layers);
            var uv0 = new List<Vector3>(m * layers); var uv1 = new List<Vector4>(m * layers); var tan = new Vector4[m * layers]; var nrm = new Vector3[m * layers];
            for (int l = 0; l < layers; l++)
            {
                float h = l / (float)(layers - 1);
                for (int i = 0; i < m; i++)
                {
                    int s = src[i], q = l * m + i; var p = Rest(md, s); var nn = n[s];
                    var comb = Vector3.ProjectOnPlane(p - whorl + new Vector3(0, -0.02f, 0.03f), nn).normalized;
                    float len = Mathf.Lerp(0.008f, 0.021f, Smooth(0.735f, 0.795f, p.y)) * Mathf.Lerp(0.5f, 1f, md.Detail[8 * s + 1] / 255f) * unit;
                    pos[q] = v[s] + nn * (0.0003f * unit + len * h * (1 - 0.42f * h) * 0.55f) + comb * (len * h * h * 0.8f);
                    tan[q] = (nn * (0.55f * (1 - 0.84f * h)) + comb * (1.6f * h + 0.05f)).normalized; nrm[q] = nn;
                    idx[q] = s; uv0.Add(p); uv1.Add(new Vector4(h, md.Detail[8 * s + 1] / 255f, len, l));
                }
                foreach (int t in t0) tri.Add(l * m + t);
            }
            return SkinOverlay.Create(skin, "Haar", idx, pos, tri.ToArray(), mat, mesh => { mesh.normals = nrm; mesh.tangents = tan; mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); });
        }

        /// <summary>Saumebenen (Normale nach innen, Abstand) aus den Randecken der Hose: Bund, Bein rechts, Bein links; kleinste Quadrate y = a·x + b·z + c.</summary>
        static List<Vector4> Hems(int[] tris, AnatomyMeshData md)
        {
            var cnt = new Dictionary<long, int>();
            for (int k = 0; k < tris.Length; k += 3)
                for (int j = 0; j < 3; j++) { int a = tris[k + j], b = tris[k + (j + 1) % 3]; long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; cnt.TryGetValue(key, out int c); cnt[key] = c + 1; }
            var rim = new HashSet<int>(); foreach (var e in cnt) if (e.Value == 1) { rim.Add((int)(e.Key >> 32)); rim.Add((int)(e.Key & 0xffffffff)); }
            float mid = 0; foreach (int i in rim) mid += md.Positions[3 * i + 1] / Mathf.Max(1, rim.Count);
            var res = new List<Vector4>();
            for (int part = 0; part < 3; part++)
            {
                var p = rim.Select(i => Rest(md, i)).Where(q => part == 0 ? q.y > mid : q.y <= mid && (part == 1 ? q.x > 0 : q.x <= 0)).ToList(); if (p.Count < 6) continue;
                double n = p.Count, mx = p.Average(q => q.x), my = p.Average(q => q.y), mz = p.Average(q => q.z), xx = 0, xz = 0, zz = 0, xy = 0, zy = 0;
                foreach (var q in p) { double x = q.x - mx, y = q.y - my, z = q.z - mz; xx += x * x; xz += x * z; zz += z * z; xy += x * y; zy += z * y; }
                double det = xx * zz - xz * xz; if (System.Math.Abs(det) < 1e-12) continue;
                double a = (xy * zz - zy * xz) / det, b = (zy * xx - xy * xz) / det, l = System.Math.Sqrt(1 + a * a + b * b) * (part == 0 ? 1 : -1);
                res.Add(new Vector4((float)(a / l), (float)(-1 / l), (float)(b / l), (float)((my - a * mx - b * mz) / l)));
            }
            return res;
        }

        /// <summary>Dreiecke aus <paramref name="more"/> hinzunehmen, die an die Auswahl grenzen (ringweise).</summary>
        static int[] Widen(int[] tris, int[] more, int n, int rings)
        {
            var res = new List<int>(tris); var used = new bool[more.Length / 3];
            for (int r = 0; r < rings; r++)
            {
                var at = new bool[n]; foreach (int i in res) at[i] = true;
                for (int k = 0; k + 2 < more.Length; k += 3) if (!used[k / 3] && (at[more[k]] || at[more[k + 1]] || at[more[k + 2]])) { used[k / 3] = true; res.Add(more[k]); res.Add(more[k + 1]); res.Add(more[k + 2]); }
            }
            return res.ToArray();
        }

        // ---------------------------------------------------------------- Unterhose

        static SkinOverlay Shorts(SkinnedMeshRenderer skin, AnatomyMeshData md, float unit)
        {
            var mat = Make("Cloth", "Unterhose"); var sm = skin.sharedMesh;
            if (mat == null || sm.subMeshCount < 2) return null;
            mat.SetColor("_BaseColor", ShortsColor); mat.SetFloat("_Threads", 1900); mat.SetFloat("_Folds", 0.8f);
            var v = sm.vertices; var n = sm.normals;
            // Säume: Ebene durch den Rand der Hose (Bund, Bein rechts, Bein links); das Netz geht drei Ringe weiter und wird im Shader
            // auf dieser Ebene abgeschnitten (UV1.y = Abstand nach innen) — sonst folgt der Saum den Zacken des Hautnetzes
            var own = sm.GetTriangles(1); var hems = Hems(own, md); var tris = Widen(own, sm.GetTriangles(0), v.Length, 3);
            mat.SetFloat("_Hem", 1);
            System.Func<Vector3, float> Inside = p => { float d = 1; foreach (var h in hems) d = Mathf.Min(d, h.x * p.x + h.y * p.y + h.z * p.z + h.w); return d + 0.0035f; };
            var map = new Dictionary<int, int>(); var src = new List<int>();
            var t = new int[tris.Length];
            for (int k = 0; k < tris.Length; k++) { if (!map.TryGetValue(tris[k], out int o)) { o = src.Count; map[tris[k]] = o; src.Add(tris[k]); } t[k] = o; }
            int m = src.Count; if (m == 0) return null;
            var edges = new Dictionary<long, int>(); var nb = new List<int>[m]; for (int i = 0; i < m; i++) nb[i] = new List<int>();
            for (int k = 0; k < t.Length; k += 3)
                for (int j = 0; j < 3; j++)
                {
                    int a = t[k + j], b = t[k + (j + 1) % 3]; long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    edges.TryGetValue(key, out int c); edges[key] = c + 1; if (c == 0) { nb[a].Add(b); nb[b].Add(a); }
                }
            var rim = new bool[m]; foreach (var e in edges) if (e.Value == 1) { rim[(int)(e.Key >> 32)] = true; rim[(int)(e.Key & 0xffffffff)] = true; }
            // Membran: Abstand zur Haut entlang der Normalen, nie unter 2 mm, sonst Mittel der Nachbarn (gespannter Stoff). Im Schritt
            // liegt der Stoff frei zwischen Schambein und Oberschenkeln (leichte Wölbung), die Haut darunter wird nicht gezeichnet.
            float min = 0.0022f * unit, max = 0.055f * unit; var off = new float[m]; var cl = new Vector3[m]; var free = new bool[m]; var dome = new float[m];
            // Normalen über zwei Ringe geglättet: einzelne Unebenheiten der Haut sollen den Stoff nicht knicken
            var ns = new Vector3[m]; for (int i = 0; i < m; i++) ns[i] = n[src[i]];
            for (int r = 0; r < 3; r++) { var q = new Vector3[m]; for (int i = 0; i < m; i++) { q[i] = ns[i] * 2; foreach (int j in nb[i]) q[i] += ns[j]; } for (int i = 0; i < m; i++) ns[i] = q[i].normalized; }
            var pouch = new bool[m];
            for (int i = 0; i < m; i++)
            {
                var p = Rest(md, src[i]); float g = Mathf.Clamp01((-0.028f - p.y) / 0.107f);
                free[i] = !rim[i] && Mathf.Abs(p.x) < 0.037f && p.y < -0.026f && p.y > -0.142f && p.z > Mathf.Lerp(0.070f, 0.026f, g);
                pouch[i] = free[i]; off[i] = min; cl[i] = v[src[i]] + ns[i] * min;
            }
            // Die Rechnung dauert einige Zehntelsekunden; für die unverletzte Haut einmal rechnen und behalten (Modelleinheiten)
            bool known = _clothFor == md && _cloth != null && _cloth.Length == m;
            if (known) for (int i = 0; i < m; i++) { cl[i] = _cloth[i] * unit; free[i] = _clothFree[i]; }
            if (!known)
            {
                // flache Felder statt Listen: 14 000 Ecken × 300 Durchgänge in Bruchteilen einer Sekunde
                var st = new int[m + 1]; for (int i = 0; i < m; i++) st[i + 1] = st[i] + nb[i].Count; var ni = new int[st[m]]; for (int i = 0; i < m; i++) for (int j = 0; j < nb[i].Count; j++) ni[st[i] + j] = nb[i][j];
                var x = new float[3 * m]; var o = new float[3 * m]; var q = new float[3 * m];
                for (int i = 0; i < m; i++) for (int d = 0; d < 3; d++) { x[3 * i + d] = cl[i][d]; o[3 * i + d] = v[src[i]][d]; q[3 * i + d] = ns[i][d]; }
                for (int it = 0; it < 320; it++)
                {
                    // Ecken in tiefen Falten erreichen die gespannte Fläche entlang ihrer Normale nicht: freigeben
                    bool release = it == 120 || it == 180;
                    for (int i = 0; i < m; i++)
                    {
                        int c = st[i + 1] - st[i]; if (rim[i] || c == 0) continue; float ax = 0, ay = 0, az = 0, da = 0;
                        for (int k = st[i]; k < st[i + 1]; k++) { int j = 3 * ni[k]; ax += x[j]; ay += x[j + 1]; az += x[j + 2]; da += dome[ni[k]]; }
                        int i3 = 3 * i; float inv = 1f / c; ax *= inv; ay *= inv; az *= inv;
                        if (release && !free[i]) { float ex = ax - x[i3], ey = ay - x[i3 + 1], ez = az - x[i3 + 2]; if (ex * ex + ey * ey + ez * ez > 1.2e-6f * unit * unit && off[i] > min * 1.05f || Vector3.Dot(ns[i], n[src[i]]) < 0.35f) free[i] = true; }
                        if (free[i]) { x[i3] += 1.7f * (ax - x[i3]); x[i3 + 1] += 1.7f * (ay - x[i3 + 1]); x[i3 + 2] += 1.7f * (az - x[i3 + 2]); dome[i] = pouch[i] ? da * inv + 1 : 0; continue; }
                        float h = (ax - o[i3]) * q[i3] + (ay - o[i3 + 1]) * q[i3 + 1] + (az - o[i3 + 2]) * q[i3 + 2]; h = off[i] + 1.75f * (h - off[i]); h = h < min ? min : h > max ? max : h; off[i] = h;
                        x[i3] = o[i3] + q[i3] * h; x[i3 + 1] = o[i3 + 1] + q[i3 + 1] * h; x[i3 + 2] = o[i3 + 2] + q[i3 + 2] * h;
                    }
                }
                for (int i = 0; i < m; i++) cl[i] = new Vector3(x[3 * i], x[3 * i + 1], x[3 * i + 2]);
            }
            if (!known)
            {
                float dm = 1e-6f; for (int i = 0; i < m; i++) dm = Mathf.Max(dm, dome[i]);
                for (int i = 0; i < m; i++) if (pouch[i]) cl[i] += new Vector3(0, -0.24f, 0.97f) * (0.013f * unit * dome[i] / dm);
                _clothFor = md; _cloth = cl.Select(q => q / unit).ToArray(); _clothFree = free;
            }
            // Umschlag am Rand: schließt den Spalt zur Haut und zeigt die Stoffkante
            var pos = new List<Vector3>(); var idx = new List<int>(); var uv0 = new List<Vector3>(); var uv1 = new List<Vector4>();
            for (int i = 0; i < m; i++)
            {
                var p = cl[i] / unit; float din = Inside(p), hem = 1 - Smooth(p.y > 0 ? 0.027f : 0.013f, p.y > 0 ? 0.035f : 0.021f, din);
                pos.Add(cl[i] + (free[i] ? Vector3.zero : ns[i] * (0.0008f * unit * hem))); idx.Add(src[i]); uv0.Add(p); uv1.Add(new Vector4(hem, din, 0, 0));
            }
            var tl = new List<int>(t); var inner = new Dictionary<int, int>();
            System.Func<int, int> In = i => { if (!inner.TryGetValue(i, out int o)) { o = pos.Count; inner[i] = o; pos.Add(v[src[i]] - n[src[i]] * (0.0008f * unit)); idx.Add(src[i]); uv0.Add(Rest(md, src[i])); uv1.Add(new Vector4(1, Inside(Rest(md, src[i])), 0, 0)); } return o; };
            for (int k = 0; k < t.Length; k += 3)
                for (int j = 0; j < 3; j++)
                {
                    int a = t[k + j], b = t[k + (j + 1) % 3]; long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (edges[key] != 1) continue;
                    tl.AddRange(new[] { a, In(a), b, b, In(a), In(b) });
                }
            return SkinOverlay.Create(skin, "Unterhose", idx.ToArray(), pos.ToArray(), tl.ToArray(), mat, mesh => { mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); });
        }
    }
}

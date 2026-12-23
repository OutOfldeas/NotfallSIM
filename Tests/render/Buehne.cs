// Offline-Bühne: lässt den echten Darstellungscode (Schockraum, Patient, Verletzungszeichen) mit dem Ersatz-Unity laufen und
// schreibt die fertige Szene (Netze in Pose, Materialwerte, Lichter) für den Renderer nach <Ausgabe>/scene.json + data.bin.
// Aufruf über Tests/render/render.py.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using NotfallSIM.Anatomy;
using NotfallSIM.Data;
using NotfallSIM.Simulation;
using UnityEngine;

namespace NotfallSIM.Rooms
{
    public static partial class TraumaRoom
    {
        /// <summary>Ersatz für TraumaRoomSetup.Ensure ohne UI: Raum, Kamera, Patient.</summary>
        public static void Ensure(SimulationManager sim)
        {
            BuildGeometry();
            new GameObject("Kamera").AddComponent<Camera>();
            var l = new GameObject("Directional Light").AddComponent<Light>();   // wie TraumaRoomSetup.SetupLight
            l.type = LightType.Directional; l.intensity = 0.35f; l.color = new Color(1f, 0.98f, 0.95f); l.shadows = LightShadows.Soft; l.transform.rotation = Quaternion.Euler(60, -30, 0);
            var p = new GameObject("Patient").AddComponent<AnatomyPatient>();
            p.Configure(sim, null, null);
        }
    }
}
namespace NotfallSIM.UI { public static class PauseMenu { public static void Ensure(SimulationManager sim) { } } }

namespace NotfallSIM.Offline
{
    public static class Buehne
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static void Call(object o, string m, params object[] a)
        {
            var mi = o.GetType().GetMethod(m, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (mi == null) return;
            try { mi.Invoke(o, a); } catch (TargetInvocationException e) { throw new Exception(o.GetType().Name + "." + m + ": " + e.InnerException, e.InnerException); }
        }

        public static int Main(string[] args)
        {
            var o = new Dictionary<string, string>();
            foreach (var a in args) { int i = a.IndexOf('='); if (i > 0) o[a.Substring(0, i)] = a.Substring(i + 1); }
            Func<string, string, string> S = (k, d) => o.ContainsKey(k) ? o[k] : d;
            Func<string, double, double> D = (k, d) => o.ContainsKey(k) ? double.Parse(o[k], Inv) : d;
            string repo = S("repo", "."); System.Threading.Thread.CurrentThread.CurrentCulture = Inv;
            Application.streamingAssetsPath = Path.Combine(repo, "Assets/StreamingAssets");
            Application.resources = Path.Combine(repo, "Assets/NotfallSIM/Resources");
            Application.urp = S("urp", "/opt/shadertools/Graphics/Packages/com.unity.render-pipelines.universal");
            Debug.Quiet = S("still", "0") == "1";
            Mathf.PerlinNoise(0, 0);

            if (S("unfall", "0") == "1") { Unfall.Build(D); Dump(S("aus", "/tmp/szene")); return 0; }
            var scn = InjuryDatabase.LoadScenario(S("szenario", "motorrad_beckenfraktur"));
            if (o.ContainsKey("verletzungen"))
                scn.injuries = S("verletzungen", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => { var p = x.Split(':'); return new ScenarioInjury { injuryId = p[0], severity = p.Length > 1 ? double.Parse(p[1], Inv) : 1, onsetTime_s = 0 }; }).ToArray();
            if (o.ContainsKey("bmi")) scn.patient.weight_kg = NotfallSIM.Core.BodyComposition.WeightForBmi(D("bmi", 24), scn.patient.height_cm);
            NotfallSIM.Crash.CrashHandoff.Pending = scn;

            // Hautschäden wie aus dem Crash-Simulator: schaeden=1 zeigt Gurtmarke, Schürfung, Prellung, Doppelstriemen
            if (S("schaeden", "0") == "1")
            {
                var d = AnatomyBuilder.Load(); float sc = 1.78f / d.Header.modelHeight; var l = new List<DamageStamp>(); var rules = JsonUtility.FromJson<CrashMarkRules>(File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "NotfallSIM", "crash_marks.json")));
                l.AddRange(SkinDamage.Belt(d, rules.shoulderBelt, sc, 8, 11.3f)); l.AddRange(SkinDamage.Belt(d, rules.lapBelt, sc, 6, 23.9f));
                Action<DamageKind, string, float[], float[], float, float, float> Add = (k, seg, a, b, hw, dep, inten) => l.AddRange(SkinDamage.Chain(d, a, b, new HashSet<int> { d.SegmentIndex(seg) }, sc, new DamageStamp { Kind = k, HalfWidth = hw / sc, Window = 0.025f / sc, Intensity = inten, Depth = dep, Seed = a[1] * 31, Slide = new[] { 0f, -1f, 0f } }));
                Add(DamageKind.Abrasion, "Oberarm links", new[] { -0.24f, 0.44f, 0.03f }, new[] { -0.25f, 0.33f, 0.03f }, 0.028f, 0.8f, 1); Add(DamageKind.Abrasion, "Unterschenkel links", new[] { -0.07f, -0.47f, 0.05f }, new[] { -0.075f, -0.60f, 0.05f }, 0.024f, 0.6f, 1);
                Add(DamageKind.Contusion, "Oberschenkel links", new[] { -0.09f, -0.22f, 0.09f }, new[] { -0.09f, -0.25f, 0.09f }, 0.045f, 0, 0.9f); Add(DamageKind.Tramline, "Oberschenkel rechts", new[] { 0.03f, -0.25f, 0.09f }, new[] { 0.14f, -0.28f, 0.06f }, 0.020f, 0, 1);
                InjuryVisuals.PendingDamage = l; InjuryVisuals.PendingCrashMarks = new List<CrashMark>();
            }

            var sim = new GameObject("Simulation").AddComponent<SimulationManager>();
            Call(sim, "Start");
            var patient = UnityEngine.Object.FindAnyObjectByType<AnatomyPatient>();
            var sw = System.Diagnostics.Stopwatch.StartNew(); Call(patient, "Start"); Console.WriteLine($"Aufbau Patient {sw.ElapsedMilliseconds} ms");
            var visuals = patient.GetComponent<InjuryVisuals>();
            if (S("zeiten", "0") == "1")
            {
                var data = AnatomyBuilder.Load(); var rig = AnatomyBuilder.Build(new GameObject("T").transform, 1.75f, false, AnatomyBuilder.SkinMaterial(Color.white), AnatomyBuilder.Lit(Color.white, 0)); var md = rig.Data.Meshes[0];
                foreach (var part in new[] { "Hair", "Shorts", "Shorts" })
                {
                    var mi = typeof(PatientDress).GetMethod(part, BindingFlags.Static | BindingFlags.NonPublic); sw.Restart(); mi.Invoke(null, part == "Hair" ? new object[] { rig.Skin, md, 1f, 16 } : new object[] { rig.Skin, md, 1f }); Console.WriteLine($"  {part} {sw.ElapsedMilliseconds} ms");
                }
                sw.Restart(); PatientEyes.Add(rig.Skin, rig.Data, md, 1f); Console.WriteLine($"  Augen {sw.ElapsedMilliseconds} ms"); rig.Root.SetActive(false);
            }
            // Ablauf in Schritten: Simulation, Patient, Verletzungszeichen
            double until = D("zeit", 60); float step = 0.5f;
            var acts = new Queue<(double t, string id)>(S("massnahmen", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(x => { var p = x.Split('@'); return (p.Length > 1 ? double.Parse(p[1], Inv) : 1, p[0]); }).OrderBy(x => x.Item1));
            var defs = InjuryDatabase.LoadInterventions().interventions;
            Time.deltaTime = step;
            for (double t = 0; t <= until + 1e-6; t += step)
            {
                while (acts.Count > 0 && acts.Peek().t <= t)
                {
                    var id = acts.Dequeue().id; var d = defs.FirstOrDefault(x => x.id == id);
                    if (d == null) { Console.WriteLine("  Maßnahme unbekannt: " + id); continue; }
                    InterventionController_Apply(sim, d);
                }
                Time.time += step; Time.frameCount++;
                Call(sim, "Update"); Call(patient, "Update"); if (visuals != null) Call(visuals, "LateUpdate");
                foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>()) if (!(mb is SimulationManager) && !(mb is AnatomyPatient) && !(mb is InjuryVisuals)) { Call(mb, "Update"); Call(mb, "LateUpdate"); }
            }
            // Operativer Zugang ohne Vorlaufzeit: zugang=laparotomie|thorakotomie
            if (o.ContainsKey("zugang")) { var m = typeof(AnatomyPatient).GetMethod("OpenAccess", new[] { typeof(string) }); m.Invoke(patient, new object[] { S("zugang", "") }); Call(patient, "Update"); if (visuals != null) Call(visuals, "LateUpdate"); }
            // Versuch an der Armhaltung: arme=x,z,ellbogen (Grad; z negativ = abgespreizt)
            if (o.ContainsKey("arme"))
            {
                var w = S("arme", "").Split(',').Select(x => float.Parse(x, Inv)).ToArray(); var rig2 = (AnatomyRig)typeof(AnatomyPatient).GetField("_rig", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(patient);
                foreach (int sd in new[] { 1, -1 })
                {
                    string sn = sd > 0 ? "rechts" : "links";
                    rig2.Bone("Oberarm " + sn).localRotation = Quaternion.Euler(w[0], 0, -sd * w[1]); if (w.Length > 2) rig2.Bone("Unterarm " + sn).localRotation = Quaternion.Euler(w.Length > 3 ? w[3] : 0, 0, sd * w[2]);
                }
            }
            if (S("roentgen", "0") == "1") patient.ToggleXRay();
            foreach (var ex in S("ohne", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)) foreach (var g in GameObject.All.Where(g => g.name.Contains(ex)).ToArray()) g.SetActive(false);
            Dump(S("aus", "/tmp/szene"));
            var v = sim.Vitals;
            Console.WriteLine(string.Format(Inv, "Zeit {0:0} s, RR {1:0}/{2:0}, HF {3:0}, SpO2 {4:0}, Verlust {5:0} mL", v.SimTime_s, v.SystolicBP_mmHg, v.DiastolicBP_mmHg, v.HeartRate_bpm, v.SpO2_percent, v.BloodLossFraction * 5000));
            return 0;
        }

        static void InterventionController_Apply(SimulationManager sim, InterventionDefinition d)
        {
            var ev = d.ToEvent();
            sim.ApplyIntervention(ev, d.label, 0);
        }

        // ---------------------------------------------------------------- Ausgabe

        static BinaryWriter _bin; static long _pos;
        static long Put(Vector3[] a) { long p = _pos; foreach (var v in a) { _bin.Write(v.x); _bin.Write(v.y); _bin.Write(v.z); } _pos += 12L * a.Length; return p; }
        static long Put(Vector4[] a) { long p = _pos; foreach (var v in a) { _bin.Write(v.x); _bin.Write(v.y); _bin.Write(v.z); _bin.Write(v.w); } _pos += 16L * a.Length; return p; }
        static long Put(int[] a) { long p = _pos; foreach (var v in a) _bin.Write(v); _pos += 4L * a.Length; return p; }

        static string F(float f) => float.IsNaN(f) || float.IsInfinity(f) ? "0" : f.ToString("R", Inv);
        static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        static string V(Vector3 v) => $"[{F(v.x)},{F(v.y)},{F(v.z)}]";
        static string C(Color c) { c = c.linear; return $"[{F(c.r)},{F(c.g)},{F(c.b)}]"; }
        static string M(Matrix4x4 m) => "[" + string.Join(",", Enumerable.Range(0, 16).Select(i => F(m[i / 4, i % 4]))) + "]";

        static readonly Dictionary<Texture, int> _tex = new Dictionary<Texture, int>(); static readonly List<string> _texJson = new List<string>();
        static int Tex(Texture t)
        {
            if (_tex.TryGetValue(t, out int i)) return i;
            i = _texJson.Count; _tex[t] = i;
            var t2 = t as Texture2D; long p = _pos;
            if (t2 != null) { foreach (var c in t2.Px) { _bin.Write((byte)(Mathf.Clamp01(c.r) * 255 + 0.5f)); _bin.Write((byte)(Mathf.Clamp01(c.g) * 255 + 0.5f)); _bin.Write((byte)(Mathf.Clamp01(c.b) * 255 + 0.5f)); _bin.Write((byte)(Mathf.Clamp01(c.a) * 255 + 0.5f)); } _pos += 4L * t2.Px.Length; }
            _texJson.Add($"{{\"name\":{Q(t.name)},\"w\":{t.width},\"h\":{t.height},\"pos\":{p},\"srgb\":{(t2 != null && t2.linear ? "false" : "true")},\"clamp\":{(t.wrapMode == TextureWrapMode.Clamp ? "true" : "false")},\"point\":{(t.filterMode == FilterMode.Point ? "true" : "false")}}}");
            return i;
        }

        static string Props(IDictionary<string, object> p) => "{" + string.Join(",", p.Select(k => Q(k.Key) + ":" + (
            k.Value is float f ? F(f) : k.Value is Vector4 v ? $"[{F(v.x)},{F(v.y)},{F(v.z)},{F(v.w)}]" : k.Value is Texture t && t != null ? $"{{\"tex\":{Tex(t)}}}"
            : k.Value is Vector4[] a ? "[" + string.Join(",", a.Select(q => $"[{F(q.x)},{F(q.y)},{F(q.z)},{F(q.w)}]")) + "]" : "null"))) + "}";

        public static void Dump(string dir)
        {
            Directory.CreateDirectory(dir);
            _bin = new BinaryWriter(File.Create(Path.Combine(dir, "data.bin"))); _pos = 0;
            var meshes = new Dictionary<object, int>(); var mj = new List<string>(); var rj = new List<string>(); var mats = new Dictionary<Material, int>(); var matj = new List<string>();
            foreach (var g in GameObject.All.ToArray())
            {
                if (!g.activeInHierarchy) continue;
                foreach (var r in g._comps_OfRenderer())
                {
                    if (!r.enabled || r.sharedMaterials.Length == 0) continue;
                    var smr = r as SkinnedMeshRenderer; var mesh = smr != null ? smr.sharedMesh : g.GetComponent<MeshFilter>()?.sharedMesh;
                    if (mesh == null || mesh.vertexCount == 0) continue;
                    object key = smr != null ? (object)smr : mesh;
                    if (!meshes.TryGetValue(key, out int mi))
                    {
                        mi = mj.Count; meshes[key] = mi;
                        Vector3[] v, n; if (smr != null) smr.Posed(out v, out n); else { v = mesh.vertices; n = mesh.normals; if (n.Length != v.Length) n = new Vector3[v.Length]; }
                        var sb = new StringBuilder($"{{\"name\":{Q(mesh.name)},\"n\":{v.Length},\"pos\":{Put(v)},\"nrm\":{Put(n)}");
                        for (int u = 0; u < 7; u++) { var l = new List<Vector4>(); mesh.GetUVs(u, l); if (l.Count == v.Length) sb.Append($",\"uv{u}\":{Put(l.ToArray())}"); }
                        var tg = smr != null ? smr.PosedTangents() : mesh.tangents; if (tg.Length == v.Length) sb.Append($",\"tan\":{Put(tg)}");
                        var c = mesh.colors; if (c.Length == v.Length) sb.Append($",\"col\":{Put(c.Select(x => (Vector4)x).ToArray())}");
                        sb.Append(",\"sub\":[" + string.Join(",", Enumerable.Range(0, mesh.subMeshCount).Select(s => { var t = mesh.GetTriangles(s); return $"[{Put(t)},{t.Length}]"; })) + "]}");
                        mj.Add(sb.ToString());
                    }
                    // wie Unity: überzählige Werkstoffe zeichnen das letzte Teilnetz noch einmal (Blut: Durchlass + Glanz)
                    for (int mk = 0; mk < r.sharedMaterials.Length; mk++)
                    {
                        int s = Math.Min(mk, mesh.subMeshCount - 1);
                        var m = r.sharedMaterials[mk]; if (m == null || mesh.GetTriangles(s).Length == 0) continue;
                        if (!mats.TryGetValue(m, out int ma)) { ma = matj.Count; mats[m] = ma; matj.Add($"{{\"name\":{Q(m.name)},\"shader\":{Q(m.shader.name)},\"path\":{Q(m.shader.Path)},\"queue\":{m.renderQueue},\"keywords\":[{string.Join(",", m.Keywords.Select(Q))}],\"props\":{Props(m.P)}}}"); }
                        var bl = new Dictionary<string, object>();
                        foreach (int bi in new[] { -1, mk }) if (r.Blocks.TryGetValue(bi, out var d)) foreach (var kv in d) bl[kv.Key] = kv.Value;
                        rj.Add($"{{\"name\":{Q(g.name)},\"mesh\":{mi},\"sub\":{s},\"mat\":{ma},\"order\":{r.sortingOrder},\"cast\":{(r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off ? "false" : "true")},\"m\":{M(smr != null ? Matrix4x4.identity : g.transform.localToWorldMatrix)},\"block\":{Props(bl)}}}");
                    }
                }
            }
            var lj = GameObject.All.Where(g => g.activeInHierarchy).SelectMany(g => g.GetComponents_Light()).Where(l => l.enabled).Select(l =>
                $"{{\"name\":{Q(l.gameObject.name)},\"type\":{Q(l.type.ToString())},\"pos\":{V(l.transform.position)},\"dir\":{V(l.transform.forward)},\"color\":{C(l.color)},\"intensity\":{F(l.intensity)},\"range\":{F(l.range)},\"spot\":{F(l.spotAngle)},\"inner\":{F(l.innerSpotAngle)},\"shadows\":{(l.shadows == LightShadows.None ? 0 : l.shadows == LightShadows.Hard ? 1 : 2)},\"strength\":{F(l.shadowStrength)}}}");
            var json = "{\"meshes\":[\n" + string.Join(",\n", mj) + "\n],\"materials\":[\n" + string.Join(",\n", matj) + "\n],\"renderers\":[\n" + string.Join(",\n", rj) + "\n],\"textures\":[" + string.Join(",\n", _texJson) + "],\"lights\":[" + string.Join(",\n", lj) + "],"
                + $"\"globals\":{Props(Shader.Globals)},\"ambient\":[{C(RenderSettings.ambientSkyColor)},{C(RenderSettings.ambientEquatorColor)},{C(RenderSettings.ambientGroundColor)}]}}";
            File.WriteAllText(Path.Combine(dir, "scene.json"), json); _bin.Close();
            Console.WriteLine($"Szene: {rj.Count} Zeichenaufrufe, {mj.Count} Netze, {matj.Count} Materialien, {_pos / 1e6:0.0} MB");
        }

        static IEnumerable<Renderer> _comps_OfRenderer(this GameObject g) { foreach (var c in g.transform.GetComponents<Renderer>()) if (!(c is ParticleSystemRenderer)) yield return c; }
        static IEnumerable<Light> GetComponents_Light(this GameObject g) => g.transform.GetComponents<Light>();
    }
}

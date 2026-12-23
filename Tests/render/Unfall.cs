// Standbild der Unfall-Sandbox für die Offline-Bühne (unfall=1): echte Karosserie (VehicleVisual), Innenraum wie in CrashRig, Insasse mit
// Haut und Haar. Keine Physik — Knautschweg und Haltung kommen als Zahlen von außen (knautsch=0.45, vor=…).
using System;
using System.Collections.Generic;
using System.Linq;
using NotfallSIM.Anatomy;
using NotfallSIM.Crash;
using UnityEngine;

namespace NotfallSIM.Offline
{
    public static class Unfall
    {
        static GameObject Box(Transform p, string name, Vector3 pos, Vector3 size, Color c, float tiltX = 0)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(tiltX, 0, 0); g.transform.localScale = size;
            g.GetComponent<Renderer>().material = CrashPhysics.Mat(c); InteriorLook.Apply(g, name, size); return g;
        }

        public static void Build(Func<string, double, double> D)
        {
            float H = 1.78f, lift = (float)D("boden", 0.30); var data = AnatomyBuilder.Load(); var h = data.Header; float k = H / h.modelHeight;
            Func<string, Vector3> J = n => AnatomyBuilder.V(h.segments[data.SegmentIndex(n)].joint) * k;
            float thigh = Vector3.Distance(J("Oberschenkel rechts"), J("Unterschenkel rechts")), sole = J("Unterschenkel rechts").y - h.floorY * k, hipY = sole + 0.05f + lift, dashZ = thigh + 0.2f, crush = (float)D("knautsch", 0.45);
            var car = new GameObject("Fahrzeug").transform; float sx = -0.37f;
            // Karosserie wie im Szenario (CabinProfile mit Rücksitzreihe und Rädern)
            float L = 4.6f, W = 1.8f, cz = 2.1f - L / 2, belt = hipY + 0.15f, roof = hipY + 1.05f; Func<float, float> z = v => v - cz;
            var prof = CarProfile.Make(L, W, 2.75f, Mathf.Max(0.02f, lift - 0.03f), belt, belt - 0.05f, z(-1.6f), belt + 0.05f, z(-1.05f), z(0.36f), roof, z(dashZ + 0.14f), hipY + 0.42f, Mathf.Min(0.95f, hipY + 0.05f), true);
            float road = lift < 0.05f ? -0.27f : 0; if (road < 0) prof.WheelY = prof.WheelRadius + road;      // boden=0: Schlittenmodus wie CrashRig (RoadDrop_m)
            var vis = VehicleVisual.Car(car, prof, new Color(0.10f, 0.20f, 0.42f), new Vector3(0, 0, cz), Quaternion.identity); vis.Apply(new DeformState { Front = crush });
            var dark = new Color(0.15f, 0.15f, 0.17f); float intr = Mathf.Max(0, crush - 0.5f) * 0.5f;
            Box(car, "Boden", new Vector3(0, lift - 0.025f, 0.2f), new Vector3(1.6f, 0.05f, 2f), new Color(0.2f, 0.2f, 0.22f));
            foreach (float s in new[] { sx, -sx })
            {
                Box(car, "Sitzpolster", new Vector3(s, hipY - 0.075f * k / 1.0f - 0.06f, -0.02f), new Vector3(0.5f, 0.12f, 0.52f), dark); Box(car, "Lehne", new Vector3(s, hipY + 0.3f, -0.08f * H - 0.06f), new Vector3(0.5f, 0.75f, 0.1f), dark);
                Box(car, "Kopfstütze", new Vector3(s, hipY + 0.80f, -0.08f * H - 0.07f), new Vector3(0.26f, 0.2f, 0.1f), dark);
            }
            Box(car, "Armaturenbrett", new Vector3(0, hipY + 0.08f, dashZ - intr), new Vector3(1.5f, 0.3f, 0.16f), new Color(0.25f, 0.25f, 0.28f));
            // Insasse
            var skin = AnatomyBuilder.SkinMaterial(new Color(0.86f, 0.67f, 0.55f)); var rig = AnatomyBuilder.Build(car, H, false, skin, AnatomyBuilder.Lit(new Color(0.12f, 0.15f, 0.22f), 0.15f)); var root = rig.Root.transform;
            Action<string, float, float, float, float> R = (n, x, y, zz, tw) => { var sg = h.segments[data.SegmentIndex(n)]; rig.Bone(n).localRotation = Quaternion.Euler(x, y, zz) * Quaternion.AngleAxis(tw, (AnatomyBuilder.V(sg.joint) - AnatomyBuilder.V(sg.end)).normalized); };
            root.localPosition = new Vector3(sx, hipY, 0) - (J("Oberschenkel rechts") + J("Oberschenkel links")) * 0.5f; BeltVisual gurt = null;
            float fwd = (float)D("vor", 0), sh = (float)D("schulter", -40), el = (float)D("ellbogen", -55), kn = (float)D("knie", 90);
            PatientDress.Add(rig.Skin, data, data.Meshes[0], 1f, 9);
            if (D("gurt", 1) > 0) gurt = BeltVisual.Add(rig.Skin, data, 1f, rig.Bone("Becken"), car, root);
            root.localPosition += new Vector3(0, 0, fwd);
            foreach (int s in new[] { 1, -1 }) { string q = s > 0 ? "rechts" : "links"; R("Oberschenkel " + q, -90, 0, 0, 0); R("Unterschenkel " + q, kn, 0, 0, 0); R("Oberarm " + q, sh, 0, s * 6, -s * 22); R("Unterarm " + q, el, 0, 0, -s * 50); }
            R("Abdomen", (float)D("lws", 0), 0, 0, 0); R("Thorax", (float)D("bws", 0), 0, 0, 0); R("Hals", (float)D("hals", 0), 0, 0, 0); R("Kopf", (float)D("kopf", 0), 0, 0, 0);
            if (gurt != null) gurt.Refresh();
            var tips = new[] { "Hand rechts", "Hand links" }.Select(n => { var sg = h.segments[data.SegmentIndex(n)]; return rig.Bone(n).TransformPoint((AnatomyBuilder.V(sg.end) - AnatomyBuilder.V(sg.joint)) * k / 1f); }).ToArray();
            var wheel = new Vector3(sx, (float)D("lenkrad_y", hipY + 0.33f), (float)D("lenkrad_z", dashZ - 0.18f)); Console.WriteLine($"Hüfte {hipY:0.00} Fingerspitzen {tips[0]} {tips[1]} Lenkrad {wheel}");
            Box(car, "Lenkrad", wheel, new Vector3(0.37f, 0.37f, 0.05f), new Color(0.1f, 0.1f, 0.1f), -20);
            if (D("airbag", 1) > 0) Box(car, "Airbag", wheel + new Vector3(0, 0, -0.25f), new Vector3(0.5f, 0.5f, 0.2f), new Color(0.92f, 0.92f, 0.88f));
            // Barriere, Boden, Licht
            Box(null, "Barriere", new Vector3(0, 0.75f + road, 2.1f - crush + 1f), new Vector3(3.5f, 1.5f, 2f), new Color(0.55f, 0.55f, 0.52f)); Box(null, "Fahrbahn", new Vector3(0, -0.25f + road, 0), new Vector3(88, 0.5f, 88), new Color(0.32f, 0.34f, 0.36f));
            // Himmel ungefähr wie Unitys Standard-Skybox (Verlauf über die Höhe), als leuchtende Kugel: Hintergrund und Spiegelung im Lack
            float e = (float)D("himmel", 1); var sky = new Texture2D(4, 64, TextureFormat.RGBA32, false); var px = new Color[4 * 64]; float[] hoch = { -90, -3, 1, 14, 45, 90 };
            var cols = new[] { new Color(0.37f, 0.35f, 0.34f), new Color(0.40f, 0.39f, 0.39f), new Color(0.82f, 0.87f, 0.90f), new Color(0.63f, 0.74f, 0.85f), new Color(0.42f, 0.57f, 0.76f), new Color(0.30f, 0.44f, 0.65f) };
            for (int y = 0; y < 64; y++) { float a = -90 + 180 * (y + 0.5f) / 64; int i = 0; while (i < 4 && a > hoch[i + 1]) i++; for (int x = 0; x < 4; x++) px[4 * y + x] = Color.Lerp(cols[i], cols[i + 1], (a - hoch[i]) / (hoch[i + 1] - hoch[i])) * e; }
            sky.SetPixels(px); sky.Apply(); sky.wrapMode = TextureWrapMode.Clamp;
            var sm = new Mesh { name = "Himmel" }; var sv = new List<Vector3>(); var sn = new List<Vector3>(); var su = new List<Vector2>(); var st = new List<int>(); const int NU = 32, NV = 32;
            for (int i = 0; i <= NU; i++) for (int j = 0; j <= NV; j++) { float u = 2 * Mathf.PI * i / NU, v = Mathf.PI * (j / (float)NV - 0.5f); var d = new Vector3(Mathf.Cos(v) * Mathf.Cos(u), Mathf.Sin(v), Mathf.Cos(v) * Mathf.Sin(u)); sv.Add(d * 45); sn.Add(d * -1); su.Add(new Vector2(0.5f, j / (float)NV)); }
            for (int i = 0; i < NU; i++) for (int j = 0; j < NV; j++) { int a = i * (NV + 1) + j, b = a + 1, c = a + NV + 1, d = c + 1; st.AddRange(new[] { a, b, c, b, d, c, a, c, b, b, c, d }); }
            sm.SetVertices(sv); sm.SetNormals(sn); sm.SetUVs(0, su); sm.SetTriangles(st, 0);
            var sg0 = new GameObject("Himmel"); sg0.AddComponent<MeshFilter>().sharedMesh = sm; var sr = sg0.AddComponent<MeshRenderer>(); var mat = CrashPhysics.Mat(Color.black); mat.SetFloat("_Smoothness", 0); mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", Color.white); mat.SetTexture("_EmissionMap", sky); sr.sharedMaterial = mat; sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var l = new GameObject("Sonne").AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.3f; l.color = new Color(1f, 0.96f, 0.9f); l.shadows = LightShadows.Soft; l.transform.rotation = Quaternion.Euler(42, 55, 0);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.52f, 0.58f, 0.66f); RenderSettings.ambientEquatorColor = new Color(0.38f, 0.40f, 0.43f); RenderSettings.ambientGroundColor = new Color(0.20f, 0.20f, 0.20f);
        }
    }
}

using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NotfallSIM.Rendering
{
    /// <summary>
    /// Grafikqualität in vier Stufen (gespeichert): Schatten (Auflösung, Kaskaden, Reichweite), Kantenglättung
    /// (FXAA → SMAA → SMAA hoch → TAA), Render-Skalierung, Lichtschatten und Reflexionsproben. Gilt für jede Szene; die
    /// Einstellungen gehen an eine Kopie des URP-Assets, damit der Editor das Projekt-Asset nicht verändert.
    /// Später auch Grundlage des vereinfachten Modus.
    /// </summary>
    public static class GraphicsQuality
    {
        public enum Level { Niedrig = 0, Mittel = 1, Hoch = 2, Ultra = 3 }
        public static readonly string[] Labels = { "Niedrig", "Mittel", "Hoch", "Ultra" };
        const string Key = "ns.grafik";

        public static Level Current
        {
            get => (Level)Mathf.Clamp(PlayerPrefs.GetInt(Key, (int)Level.Hoch), 0, 3);
            set { PlayerPrefs.SetInt(Key, (int)value); PlayerPrefs.Save(); Apply(); }
        }

        public static void Cycle() => Current = (Level)(((int)Current + 1) % 4);

        static UniversalRenderPipelineAsset _copy;
        static RenderPipelineAsset _original;
        static bool _hadOriginal;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded += (s, m) => Runner.Instance.ApplyNextFrame();
            // Beim Beenden (auch Play-Modus im Editor) das Projekt-Asset zurücksetzen — sonst zeigte die Qualitätsstufe auf
            // eine gelöschte Laufzeitkopie, und Unity fiele auf die eingebaute Pipeline zurück (alles pink)
            Application.quitting += Restore;
            Apply();
        }

        static void Restore()
        {
            if (_hadOriginal) QualitySettings.renderPipeline = _original;
            _copy = null;
        }

        /// <summary>Pipeline, alle Kameras, Lichter und Reflexionsproben der geladenen Szenen.</summary>
        public static void Apply()
        {
            var lv = Current;
            ApplyPipeline(lv);
            foreach (var cam in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None)) ApplyCamera(cam);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.shadows == LightShadows.None) continue;
                l.shadows = lv == Level.Niedrig ? LightShadows.Hard : LightShadows.Soft;
                l.shadowResolution = lv == Level.Niedrig ? LightShadowResolution.Low : lv == Level.Mittel ? LightShadowResolution.Medium
                                   : lv == Level.Hoch ? LightShadowResolution.High : LightShadowResolution.VeryHigh;
            }
            foreach (var p in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            {
                p.resolution = lv == Level.Niedrig ? 64 : lv == Level.Mittel ? 128 : lv == Level.Hoch ? 256 : 512;
                p.enabled = lv != Level.Niedrig;
                if (p.enabled && p.mode == ReflectionProbeMode.Realtime) p.RenderProbe();
            }
        }

        /// <summary>Kantenglättung und Nachbearbeitung einer Kamera (auch für Kameras, die erst zur Laufzeit entstehen).</summary>
        public static void ApplyCamera(Camera cam)
        {
            if (cam == null) return;
            var data = cam.GetUniversalAdditionalCameraData();
            if (data == null) return;
            var lv = Current;
            cam.allowHDR = true;
            data.renderPostProcessing = true;
            switch (lv)
            {
                case Level.Niedrig: data.antialiasing = AntialiasingMode.FastApproximateAntialiasing; break;
                case Level.Mittel: data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.Medium; break;
                case Level.Hoch: data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; data.antialiasingQuality = AntialiasingQuality.High; break;
                default: data.antialiasing = AntialiasingMode.TemporalAntiAliasing; break;
            }
        }

        static void ApplyPipeline(Level lv)
        {
            if (_copy == null)
            {
                _original = QualitySettings.renderPipeline; _hadOriginal = true;
                var source = _original as UniversalRenderPipelineAsset ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
                if (source == null) return;
                _copy = Object.Instantiate(source);
                _copy.name = source.name + " (Laufzeit)";
                QualitySettings.renderPipeline = _copy;
            }
            var a = _copy;
            a.supportsHDR = true;
            a.msaaSampleCount = 1;   // SMAA/TAA statt MSAA (TAA verträgt kein MSAA)
            a.renderScale = lv == Level.Niedrig ? 0.85f : lv == Level.Ultra ? 1.25f : 1f;
            a.shadowDistance = lv == Level.Niedrig ? 25 : lv == Level.Mittel ? 35 : lv == Level.Hoch ? 50 : 60;
            a.shadowCascadeCount = lv == Level.Niedrig ? 1 : lv == Level.Mittel ? 2 : 4;
            SetShadowRes(a, "m_MainLightShadowmapResolution", lv == Level.Niedrig ? 1024 : lv == Level.Mittel ? 2048 : 4096);
            SetShadowRes(a, "m_AdditionalLightsShadowmapResolution", lv == Level.Niedrig ? 512 : lv == Level.Mittel ? 1024 : lv == Level.Hoch ? 2048 : 4096);
        }

        // Die Schattenauflösungen haben je nach URP-Version keinen Setter: Feld setzen, wenn vorhanden
        static void SetShadowRes(UniversalRenderPipelineAsset a, string field, int value)
        {
            var f = typeof(UniversalRenderPipelineAsset).GetField(field, BindingFlags.Instance | BindingFlags.NonPublic);
            if (f == null) return;
            if (f.FieldType.IsEnum) f.SetValue(a, System.Enum.ToObject(f.FieldType, value));
            else if (f.FieldType == typeof(int)) f.SetValue(a, value);
        }

        /// <summary>Wendet die Stufe ein Bild nach dem Laden an (Kameras und Lichter entstehen oft erst in Start()).</summary>
        class Runner : MonoBehaviour
        {
            static Runner _instance;
            public static Runner Instance
            {
                get
                {
                    if (_instance == null)
                    {
                        var go = new GameObject("Grafikqualität") { hideFlags = HideFlags.HideAndDontSave };
                        DontDestroyOnLoad(go);
                        _instance = go.AddComponent<Runner>();
                    }
                    return _instance;
                }
            }
            public void ApplyNextFrame() => StartCoroutine(Later());
            IEnumerator Later() { yield return null; yield return null; Apply(); }
        }
    }
}

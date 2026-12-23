using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Werkstoffe für den Shader „NotfallSIM/Blood“. Blut wird in zwei Zügen gezeichnet: Der erste schwächt den Untergrund (Durchlass),
    /// der zweite legt Rückstreuung und Glanz darüber. Die Reihenfolge sichert die Renderqueue (2980, 2981) — zwei Passes in einem
    /// Shader sortiert die URP je nach Batching anders. Beide Werkstoffe hängen am selben Renderer (Teilnetz 0).
    /// </summary>
    public static class BloodLook
    {
        public enum Kind { Smear = 0, Rivulet = 1, Pool = 2, Drops = 3, WoundLevel = 4 }

        static readonly Dictionary<Kind, Material[]> _mats = new Dictionary<Kind, Material[]>();

        /// <summary>Werkstoffpaar einer Art (geteilt; Werte je Netz über MaterialPropertyBlock). null, wenn der Shader fehlt.</summary>
        public static Material[] Materials(Kind kind)
        {
            if (_mats.TryGetValue(kind, out var m) && m != null && m[0] != null) return m;
            var sh = Resources.Load<Shader>("Blood") ?? Shader.Find("NotfallSIM/Blood");
            if (sh == null || !sh.isSupported) return null;
            m = new Material[2];
            for (int i = 0; i < 2; i++)
            {
                m[i] = new Material(sh) { name = "Blut " + kind + (i == 0 ? " (Durchlass)" : " (Glanz)"), renderQueue = 2980 + i };
                m[i].SetFloat("_Mode", (int)kind); m[i].SetFloat("_Phase", i);
                m[i].SetFloat("_SrcBlend", i == 0 ? (float)UnityEngine.Rendering.BlendMode.DstColor : (float)UnityEngine.Rendering.BlendMode.One);
                m[i].SetFloat("_DstBlend", i == 0 ? (float)UnityEngine.Rendering.BlendMode.Zero : (float)UnityEngine.Rendering.BlendMode.One);
            }
            _mats[kind] = m;
            return m;
        }
    }
}

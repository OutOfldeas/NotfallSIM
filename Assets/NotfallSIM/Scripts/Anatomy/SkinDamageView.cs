using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>Übergibt die Hautschäden (<see cref="SkinDamage"/>) an das Haut-Material (Shader NotfallSIM/Skin).</summary>
    public static class SkinDamageView
    {
        static readonly int DamageId = Shader.PropertyToID("_Damage"), CountId = Shader.PropertyToID("_DamageCount"),
                            TimeId = Shader.PropertyToID("_DamageTime"), AgeId = Shader.PropertyToID("_DamageAgeMin");

        /// <summary>Das Material wertet Hautschäden aus (Haut-Shader, nicht der URP/Lit-Ersatz).</summary>
        public static bool Supports(Material m) => m != null && m.shader != null && m.shader.name == "NotfallSIM/Skin";

        /// <summary>Haut-Material eines Renderers (erstes Material = Haut, zweites = Unterhose).</summary>
        public static Material SkinOf(Renderer r) => r != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials[0] : null;

        public static void Apply(Material m, IList<DamageStamp> stamps)
        {
            if (!Supports(m)) return;
            var f = SkinDamage.Pack(stamps ?? new List<DamageStamp>());
            var v = new Vector4[f.Length / 4];   // immer volle Länge: Unity legt die Feldgröße beim ersten Setzen fest
            for (int i = 0; i < v.Length; i++) v[i] = new Vector4(f[4 * i], f[4 * i + 1], f[4 * i + 2], f[4 * i + 3]);
            m.SetVectorArray(DamageId, v);
            m.SetFloat(CountId, stamps == null ? 0 : Mathf.Min(stamps.Count, SkinDamage.MaxStamps));
        }

        /// <summary>Zeit der Wiedergabe (s) und Minuten seit dem Unfall (Farbe der Hämatome, Eintrocknen).</summary>
        public static void SetTime(Material m, float time_s, float ageMinutes)
        {
            if (!Supports(m)) return;
            m.SetFloat(TimeId, time_s);
            m.SetFloat(AgeId, ageMinutes);
        }
    }
}

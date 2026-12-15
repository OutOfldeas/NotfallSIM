using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Anatomy
{
    /// <summary>
    /// Übergibt die Hautschäden (<see cref="SkinDamage"/>) an den Haut-Renderer (Shader NotfallSIM/Skin). Über einen
    /// MaterialPropertyBlock am Renderer, nicht am Material: Das Feld liegt außerhalb des Material-CBUFFER, und der SRP-Batcher
    /// übernimmt solche Werte vom Material nicht (in Unity gesehen: Ragdoll der Sandbox ohne Zeichen).
    /// </summary>
    public static class SkinDamageView
    {
        static readonly int DamageId = Shader.PropertyToID("_Damage"), CountId = Shader.PropertyToID("_DamageCount"),
                            TimeId = Shader.PropertyToID("_DamageTime"), AgeId = Shader.PropertyToID("_DamageAgeMin");
        static readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();
        static Vector4[] _buffer;

        /// <summary>Der Renderer zeichnet die Haut mit dem Haut-Shader (nicht dem URP/Lit-Ersatz).</summary>
        public static bool Supports(Renderer r)
        {
            var m = r != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials[0] : null;
            return m != null && m.shader != null && m.shader.name == "NotfallSIM/Skin";
        }

        public static void Apply(Renderer r, IList<DamageStamp> stamps)
        {
            if (!Supports(r)) return;
            var f = SkinDamage.Pack(stamps ?? new List<DamageStamp>());
            if (_buffer == null || _buffer.Length != f.Length / 4) _buffer = new Vector4[f.Length / 4];   // immer volle Länge
            for (int i = 0; i < _buffer.Length; i++) _buffer[i] = new Vector4(f[4 * i], f[4 * i + 1], f[4 * i + 2], f[4 * i + 3]);
            r.GetPropertyBlock(_mpb, 0);
            _mpb.SetVectorArray(DamageId, _buffer);
            _mpb.SetFloat(CountId, stamps == null ? 0 : Mathf.Min(stamps.Count, SkinDamage.MaxStamps));
            r.SetPropertyBlock(_mpb, 0);   // nur das Haut-Material (Index 0), nicht die Unterhose
        }

        /// <summary>Zeit der Wiedergabe (s) und Minuten seit dem Unfall (Farbe der Hämatome, Eintrocknen).</summary>
        public static void SetTime(Renderer r, float time_s, float ageMinutes)
        {
            if (!Supports(r)) return;
            r.GetPropertyBlock(_mpb, 0);
            _mpb.SetFloat(TimeId, time_s);
            _mpb.SetFloat(AgeId, ageMinutes);
            r.SetPropertyBlock(_mpb, 0);
        }
    }
}

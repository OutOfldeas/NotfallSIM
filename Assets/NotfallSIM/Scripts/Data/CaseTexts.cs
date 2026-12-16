using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Data
{
    /// <summary>
    /// Fallbezogene Befundtexte: Ortsangaben, die in injuries.json als Beispiel stehen („4. ICR vordere Axillarlinie“), werden
    /// durch den in der Simulation berechneten Wundort ersetzt. Die Verletzungs-ID bleibt (Sonderregeln, Physiologie hängen daran);
    /// ersetzt wird in einer Kopie der Definition. Ohne Unity, getestet.
    /// </summary>
    public static class CaseTexts
    {
        /// <summary>Ersetzungen aus den Ortsstellen einer Verletzung und den Platzhalterwerten (ort, durch, lappen).</summary>
        public static TextReplacement[] Build(InjuryDefinition def, IDictionary<string, string> values)
        {
            if (def?.siteTexts == null || values == null) return null;
            var list = new List<TextReplacement>();
            foreach (var st in def.siteTexts)
            {
                if (string.IsNullOrEmpty(st.find)) continue;
                string text = Fill(st.template, values) ?? (string.IsNullOrEmpty(st.fallback) ? null : Fill(st.fallback, values));
                if (text != null && text != st.find) list.Add(new TextReplacement { find = st.find, replace = text });
            }
            return list.Count > 0 ? list.ToArray() : null;
        }

        /// <summary>Platzhalter füllen; null, wenn einer keinen Wert hat.</summary>
        static string Fill(string template, IDictionary<string, string> values)
        {
            if (template == null) return null;
            string s = template;
            foreach (var key in new[] { "ort", "durch", "lappen" })
            {
                string ph = "{" + key + "}";
                if (!s.Contains(ph)) continue;
                if (!values.TryGetValue(key, out var v) || string.IsNullOrEmpty(v)) return null;
                s = s.Replace(ph, v);
            }
            return s;
        }

        static string Apply(string s, TextReplacement[] r)
        {
            if (s == null) return null;
            foreach (var x in r) if (!string.IsNullOrEmpty(x.find)) s = s.Replace(x.find, x.replace ?? "");
            return s;
        }

        /// <summary>Kopie der Definition mit ersetzten Befundtexten (klinische, dynamische und Bildgebungsbefunde).</summary>
        public static InjuryDefinition Apply(InjuryDefinition def, TextReplacement[] r)
        {
            if (def == null || r == null || r.Length == 0) return def;
            var c = (InjuryDefinition)def.Clone();
            c.clinicalFindings = def.clinicalFindings?.Select(f => Apply(f, r)).ToArray();
            c.dynamicFindings = def.dynamicFindings?.Select(d => { var n = d.Clone(); n.text = Apply(d.text, r); return n; }).ToArray();
            c.imaging = def.imaging?.Select(i => { var n = i.Clone(); n.finding = Apply(i.finding, r); n.resolvedFinding = Apply(i.resolvedFinding, r); return n; }).ToArray();
            return c;
        }
    }
}

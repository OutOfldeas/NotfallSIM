using System.Collections.Generic;
using UnityEngine;

namespace NotfallSIM.Rooms
{
    /// <summary>
    /// Quader mit gerundeten Kanten für Möbel und Geräte: Harte Würfelkanten gibt es in Wirklichkeit nicht, erst die Rundung fängt an den
    /// Kanten das Licht. Das Netz ist auf den Einheitswürfel bezogen (localScale = Größe bleibt wie beim Unity-Würfel, Kollider und
    /// Kinder ändern sich nicht); die Rundung ist trotzdem in jeder Richtung gleich groß.
    /// </summary>
    public static class RoundedBox
    {
        static readonly Dictionary<string, Mesh> _cache = new Dictionary<string, Mesh>();

        /// <summary>Netz für einen Quader dieser Größe (m); null für Wände, Böden und dünne Platten (Unity-Würfel genügt).
        /// <paramref name="radius"/>: Kantenradius (m), 0 = nach der Größe.</summary>
        public static Mesh For(Vector3 size, float radius = 0)
        {
            float min = Mathf.Min(size.x, Mathf.Min(size.y, size.z)), max = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
            if (min < 0.004f || max > 2.4f || min <= 0) return null;
            string key = $"{size.x:0.0000} {size.y:0.0000} {size.z:0.0000} {radius:0.000}"; if (_cache.TryGetValue(key, out var m) && m != null) return m;
            float r = radius > 0 ? Mathf.Min(0.45f * min, radius) : Mathf.Min(0.35f * min, 0.004f + 0.05f * min); m = Build(size, r, radius > 0 ? 5 : 3); _cache[key] = m; return m;
        }

        static Mesh Build(Vector3 size, float r, int seg)
        {
            // je Fläche ein Gitter; Randzeilen liegen auf der Rundung
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>(); var h = size * 0.5f; var c = new Vector3(h.x - r, h.y - r, h.z - r);
            for (int f = 0; f < 6; f++)
            {
                int ax = f / 2; float s = f % 2 == 0 ? 1 : -1; int au = (ax + 1) % 3, av = (ax + 2) % 3; int b0 = v.Count, G = 2 * seg + 2;
                for (int i = 0; i < G; i++)
                    for (int j = 0; j < G; j++)
                    {
                        // Richtung im Eckbereich: Winkel 0…45° je Seite, dazwischen eben
                        float pu = Coord(i, seg, out float du), pv = Coord(j, seg, out float dv); var d = Vector3.zero; d[ax] = s; d[au] = du; d[av] = dv; d = d.normalized;
                        var p = Vector3.zero; p[ax] = s * c[ax]; p[au] = pu * c[au]; p[av] = pv * c[av]; p += d * r;
                        v.Add(new Vector3(p.x / size.x, p.y / size.y, p.z / size.z)); n.Add(new Vector3(d.x * size.x, d.y * size.y, d.z * size.z).normalized); uv.Add(new Vector2(p[au] / size[au] + 0.5f, p[av] / size[av] + 0.5f));
                    }
                for (int i = 0; i + 1 < G; i++)
                    for (int j = 0; j + 1 < G; j++) { int a = b0 + i * G + j, b = a + 1, e = a + G, g = e + 1; if (s > 0) t.AddRange(new[] { a, e, b, b, e, g }); else t.AddRange(new[] { a, b, e, b, g, e }); }
            }
            var m = new Mesh { name = "Quader gerundet" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }

        /// <summary>Lage (−1/+1: Mitte der Rundung) und Tangens des Winkels für Gitterzeile i.</summary>
        static float Coord(int i, int seg, out float tan)
        {
            if (i <= seg) { tan = -Mathf.Tan(Mathf.PI / 4 * (1 - i / (float)seg)); return -1; }
            tan = Mathf.Tan(Mathf.PI / 4 * ((i - seg - 1) / (float)seg)); return 1;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace NotfallSIM.Anatomy
{
    /// <summary>Art eines Hautschadens im Haut-Shader (Werte = Kennzahl im Shader).</summary>
    public enum DamageKind
    {
        Contusion = 0,   // Prellung: Rötung sofort, Hämatom (Hb unter der Haut) mit der Zeit dunkler und bläulich
        Abrasion = 1,    // Schürfung: Oberhaut abgetragen, Streifen in Gleitrichtung, Hautfetzen am Ende, punktförmige Blutungen
        Tramline = 2,    // Doppelstriemen: zwei parallele Blutungsstreifen mit blasser Mitte (Schlag mit Stab/Stange)
        Belt = 3,        // Gurtmarke: scharf begrenztes Band, an den Rändern geschürft
        Swelling = 4,    // Schwellung: gespannte, glänzende Haut (kugelförmiger Bereich); Frakturhämatom erscheint nach Stunden
    }

    /// <summary>
    /// Ein Hautschaden als Form in der Ruhelage des Anatomiemodells (Modelleinheiten): Strecke P0–P1 mit halber Breite,
    /// gemessen in der Ebene senkrecht zu <see cref="Normal"/>; nur Haut bis <see cref="Window"/> vor oder hinter der Ebene
    /// (damit ein Zeichen am Unterarm nicht auf der Gegenseite erscheint). P0 = P1 ergibt einen Kreis.
    /// </summary>
    public class DamageStamp
    {
        public DamageKind Kind;
        public float[] P0, P1, Normal;
        public float[] Slide = { 0, 0, 0 };   // Gleitrichtung (Schürfung): Streifen längs, Hautfetzen am Ende
        public float HalfWidth, Window;
        public float Intensity = 1;            // 0..1
        public float Depth;                    // Schürfung: 0 nur Oberhaut … 1 Lederhaut frei, blutend
        public float Time_s;                   // Zeitpunkt im Crash (Wiedergabe: erscheint ab hier)
        public float Seed;
        public string Segment, Region;
    }

    /// <summary>Muster je Kontaktpartner (crash_marks.json › patterns), z. B. Stange → Doppelstriemen.</summary>
    [Serializable]
    public class DamagePattern
    {
        public string surface;      // Kontaktfläche ("object:baseballschlaeger", "ground" …)
        public string pattern;      // "tramline" | "contusion" | "abrasion"
        public float width_m;       // Breite des Gegenstands (Doppelstriemen: Abstand der Streifen)
        public string sourceId, note;
    }

    /// <summary>
    /// Hautschäden aus dem Crash als Formen für den Haut-Shader (ohne Unity, getestet). Die Formen liegen auf der Haut:
    /// Endpunkte werden vom Segmentinneren aus auf die Haut projiziert, lange Formen in mehrere Stücke geteilt, damit sie der
    /// Krümmung folgen (Gurt über den Brustkorb).
    /// </summary>
    public static class SkinDamage
    {
        public const int MaxStamps = 64, Float4PerStamp = 5;
        /// <summary>Länge eines Stücks, bevor eine Form geteilt wird (m).</summary>
        public const float ChainStep_m = 0.06f;
        /// <summary>Abstand zur Ebene, bis zu dem eine Form die Haut färbt (m): flache Stellen. Gekrümmte Stellen (Gliedmaßen)
        /// bekommen weniger, damit die Gegenseite frei bleibt.</summary>
        public const float Window_m = 0.025f;

        // ---------------------------------------------------------------- Packen für den Shader

        /// <summary>Formen als float4-Folge (je Form 5): (P0, Art), (P1, halbe Breite), (Normale, Fenster), (Gleiten, Stärke),
        /// (Zeit, Tiefe, Zufall, 0). Länge immer MaxStamps·5·4 (Unity legt die Feldgröße beim ersten Setzen fest).</summary>
        public static float[] Pack(IList<DamageStamp> stamps)
        {
            var f = new float[MaxStamps * Float4PerStamp * 4];
            int n = Math.Min(MaxStamps, stamps.Count);
            for (int i = 0; i < n; i++)
            {
                var s = stamps[i]; int o = i * Float4PerStamp * 4;
                Put(f, o, s.P0, (float)s.Kind);
                Put(f, o + 4, s.P1 ?? s.P0, s.HalfWidth);
                Put(f, o + 8, s.Normal, s.Window);
                Put(f, o + 12, s.Slide ?? new float[3], s.Intensity);
                f[o + 16] = s.Time_s; f[o + 17] = s.Depth; f[o + 18] = s.Seed; f[o + 19] = 0;
            }
            return f;
        }

        static void Put(float[] f, int o, float[] v, float w) { f[o] = v[0]; f[o + 1] = v[1]; f[o + 2] = v[2]; f[o + 3] = w; }

        /// <summary>Wichtigste Formen zuerst (Gurt, dann nach Stärke), höchstens <see cref="MaxStamps"/>.</summary>
        public static List<DamageStamp> Limit(IEnumerable<DamageStamp> stamps) =>
            stamps.OrderByDescending(s => s.Kind == DamageKind.Belt || s.Kind == DamageKind.Swelling ? 2 : s.Intensity).Take(MaxStamps).ToList();

        // ---------------------------------------------------------------- Auf die Haut

        /// <summary>Punkt auf der Haut: Strahl vom nächsten Punkt der Segmentachse durch <paramref name="q"/> nach außen.</summary>
        public static bool ProjectToSkin(AnatomyData data, float[] q, HashSet<int> segs, out float[] hit, out float[] normal)
        {
            hit = normal = null;
            var skin = data.Meshes[0];
            var inside = NearestAxisPoint(data, q, segs);
            var d = Sub(q, inside); float len = Len(d);
            if (len < 1e-6f) return false;
            for (int k = 0; k < 3; k++) d[k] /= len;
            var idx = skin.Indices;
            int tri = SkinMarks.RayExit(skin.Positions, idx, idx.Length / 3, inside, d, out float t,
                                        segs == null ? (Func<int, bool>)null : x => segs.Contains(SkinMarks.DominantSegment(skin.Bones, skin.Weight0, idx[3 * x])));
            if (tri < 0) return false;
            hit = new[] { inside[0] + d[0] * t, inside[1] + d[1] * t, inside[2] + d[2] * t };
            var pos = skin.Positions; int a = idx[3 * tri], b = idx[3 * tri + 1], c = idx[3 * tri + 2];
            var e1 = new[] { pos[3 * b] - pos[3 * a], pos[3 * b + 1] - pos[3 * a + 1], pos[3 * b + 2] - pos[3 * a + 2] };
            var e2 = new[] { pos[3 * c] - pos[3 * a], pos[3 * c + 1] - pos[3 * a + 1], pos[3 * c + 2] - pos[3 * a + 2] };
            normal = Norm(Cross(e1, e2));
            return true;
        }

        static float[] NearestAxisPoint(AnatomyData data, float[] q, HashSet<int> segs)
        {
            float best = float.MaxValue; float[] res = null;
            for (int i = 0; i < data.Header.segments.Length; i++)
            {
                if (segs != null && !segs.Contains(i)) continue;
                var s = data.Header.segments[i];
                var ax = Sub(s.end, s.joint); float l2 = Dot(ax, ax);
                float t = l2 > 1e-9f ? Math.Max(0, Math.Min(1, Dot(Sub(q, s.joint), ax) / l2)) : 0;
                var p = new[] { s.joint[0] + ax[0] * t, s.joint[1] + ax[1] * t, s.joint[2] + ax[2] * t };
                float dd = Len(Sub(q, p));
                if (dd < best) { best = dd; res = p; }
            }
            return res ?? (float[])q.Clone();
        }

        /// <summary>
        /// Form von A nach B auf der Haut, in Stücke von höchstens <see cref="ChainStep_m"/> geteilt; jeder Teilpunkt wird neu
        /// auf die Haut projiziert. Liefert die Stücke (Vorlage <paramref name="proto"/> mit P0, P1, Normale).
        /// </summary>
        public static List<DamageStamp> Chain(AnatomyData data, float[] a, float[] b, HashSet<int> segs, float scale, DamageStamp proto)
        {
            var list = new List<DamageStamp>();
            float len_m = Len(Sub(b, a)) * scale;
            int n = Math.Max(1, (int)Math.Ceiling(len_m / ChainStep_m));
            var pts = new List<float[]>(); var nrm = new List<float[]>();
            // Teilpunkte vor dem Projizieren nach außen schieben (mittlere Normale der Enden): sonst liegt die Mitte einer
            // Sehne quer durch den Körper nahe der Segmentachse, und der Strahl zeigt in eine beliebige Richtung (Rücken)
            float[] push = null;
            if (ProjectToSkin(data, a, segs, out _, out var na) && ProjectToSkin(data, b, segs, out _, out var nb))
            {
                var m = new[] { na[0] + nb[0], na[1] + nb[1], na[2] + nb[2] };
                if (Len(m) > 0.2f) push = Mul(Norm(m), 0.10f / scale);
            }
            for (int i = 0; i <= n; i++)
            {
                float u = (float)i / n;
                var q = new[] { a[0] + (b[0] - a[0]) * u, a[1] + (b[1] - a[1]) * u, a[2] + (b[2] - a[2]) * u };
                if (push != null && i > 0 && i < n) q = Add(q, push, 1);
                if (ProjectToSkin(data, q, segs, out var h, out var hn)) { pts.Add(h); nrm.Add(hn); }
            }
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var s = Clone(proto);
                s.P0 = pts[i]; s.P1 = pts[i + 1];
                s.Normal = Norm(new[] { nrm[i][0] + nrm[i + 1][0], nrm[i][1] + nrm[i + 1][1], nrm[i][2] + nrm[i + 1][2] });
                s.Seed = proto.Seed + i * 0.37f;
                list.Add(s);
            }
            if (list.Count == 0 && pts.Count == 1) { var s = Clone(proto); s.P0 = s.P1 = pts[0]; s.Normal = nrm[0]; list.Add(s); }
            return list;
        }

        static DamageStamp Clone(DamageStamp p) => new DamageStamp
        {
            Kind = p.Kind, P0 = p.P0, P1 = p.P1, Normal = p.Normal, Slide = p.Slide, HalfWidth = p.HalfWidth, Window = p.Window,
            Intensity = p.Intensity, Depth = p.Depth, Time_s = p.Time_s, Seed = p.Seed, Segment = p.Segment, Region = p.Region
        };

        // ---------------------------------------------------------------- Aus dem Crash

        /// <summary>
        /// Formen aus den Kontakten: Prellung ab dem Hämatom-Impuls, Schürfung beim Gleiten über rauhe Flächen (Länge aus dem
        /// Gleitweg, Richtung aus der Gleitrichtung), Muster je Gegenstand (Doppelstriemen), Gurtbänder aus der Gurtkraft.
        /// </summary>
        public static List<DamageStamp> FromCrash(AnatomyData data, CrashMarkRules r, IEnumerable<ContactSummary> contacts,
                                                  double shoulderBeltImpulse_Ns, double lapBeltImpulse_Ns, float scale)
        {
            var list = new List<DamageStamp>();
            int k = 0;
            foreach (var c in contacts.OrderByDescending(x => x.Impulse_Ns))
            {
                if (c.ModelPoint == null) continue;
                int si = data.SegmentIndex(c.Segment);
                var segs = si >= 0 ? new HashSet<int> { si } : null;
                if (!ProjectToSkin(data, c.ModelPoint, segs, out var hit, out var n)) continue;
                float seed = 1.7f * ++k;
                // Fenster: an Gliedmaßen höchstens ein Drittel des Segmentradius, sonst färbt die Form die Gegenseite
                float window = Window_m / scale;
                if (si >= 0)
                {
                    var sg = data.Header.segments[si];
                    if (sg.radius > 0) window = Math.Min(window, 0.6f * sg.radius);
                }
                double ratio = c.Impulse_Ns / Math.Max(1e-6, r.bruiseImpulse_Ns);
                float intensity = (float)Math.Max(0.25, Math.Min(1, 0.45 + 0.3 * Math.Log10(Math.Max(1, ratio))));
                var pattern = r.patterns?.FirstOrDefault(p => p.surface == c.Surface);
                var axis = SegmentAxis(data, si);

                if (c.Impulse_Ns >= r.bruiseImpulse_Ns)
                {
                    if (pattern != null && pattern.pattern == "tramline" && pattern.width_m > 0)
                    {
                        // Richtung des Gegenstands, auf die Haut gelegt; unbekannt: quer zur Segmentachse
                        float[] across = null;
                        if (c.PartnerAxis != null)
                        {
                            var pa = Sub(c.PartnerAxis, Mul(n, Dot(c.PartnerAxis, n)));
                            if (Len(pa) > 0.2f) across = Norm(pa);
                        }
                        if (across == null) across = Norm(Cross(n, axis));
                        float half = 1.6f * pattern.width_m / scale;
                        var a = Add(hit, across, -half); var b = Add(hit, across, half);
                        list.AddRange(Chain(data, a, b, segs, scale, new DamageStamp
                        {
                            Kind = DamageKind.Tramline, HalfWidth = 0.5f * pattern.width_m / scale + 0.004f / scale, Window = window,
                            Intensity = intensity, Time_s = (float)c.Time_s, Seed = seed, Segment = c.Segment, Region = c.Region
                        }));
                    }
                    else
                    {
                        double size = Math.Max(0.6, Math.Min(1.5, 0.6 + 0.3 * Math.Log10(Math.Max(1, ratio))));
                        float rad = (float)(r.bruiseRadius_m * size) / scale;
                        // leicht länglich entlang des Segments (Weichteile weichen längs aus)
                        var a = Add(hit, axis, -0.3f * rad); var b = Add(hit, axis, 0.3f * rad);
                        list.Add(new DamageStamp
                        {
                            Kind = DamageKind.Contusion, P0 = a, P1 = b, Normal = n, HalfWidth = rad, Window = window,
                            Intensity = intensity, Time_s = (float)c.Time_s, Seed = seed, Segment = c.Segment, Region = c.Region
                        });
                    }
                }

                bool slide = c.MaxSlide_m_s >= r.abrasionSlide_m_s && r.abrasiveSurfaces != null && r.abrasiveSurfaces.Contains(c.Surface);
                if (slide)
                {
                    // Gleitrichtung auf die Haut: Spur auf dem Körper läuft entgegen der Bewegung der Fläche relativ zum Körper
                    var dir = c.SlideDir != null && Len(c.SlideDir) > 1e-6f ? Norm(c.SlideDir) : axis;
                    dir = Norm(Sub(dir, Mul(n, Dot(dir, n))));
                    if (Len(dir) < 1e-6f) dir = Norm(Cross(n, new float[] { 0, 1, 0 }));
                    double dist = c.SlideDistance_m > 0 ? c.SlideDistance_m : 0.04 + 0.02 * c.MaxSlide_m_s;
                    float len = (float)Math.Max(0.03, Math.Min(0.30, dist)) / scale;
                    float half = (float)r.abrasionRadius_m * 0.7f / scale;
                    var a = Add(hit, dir, -0.5f * len); var b = Add(hit, dir, 0.5f * len);
                    // Tiefe: schnelles Gleiten über Asphalt legt die Lederhaut frei (Darstellungsannahme)
                    float depth = (float)Math.Max(0.15, Math.Min(1, (c.MaxSlide_m_s - r.abrasionSlide_m_s) / 6.0));
                    list.AddRange(Chain(data, a, b, segs, scale, new DamageStamp
                    {
                        Kind = DamageKind.Abrasion, Slide = dir, HalfWidth = half, Window = window, Intensity = 1, Depth = depth,
                        Time_s = (float)c.Time_s, Seed = seed + 0.5f, Segment = c.Segment, Region = c.Region
                    }));
                }
            }
            if (shoulderBeltImpulse_Ns >= r.bruiseImpulse_Ns && r.shoulderBelt != null) list.AddRange(Belt(data, r.shoulderBelt, scale, shoulderBeltImpulse_Ns / r.bruiseImpulse_Ns, 11.3f));
            if (lapBeltImpulse_Ns >= r.bruiseImpulse_Ns && r.lapBelt != null) list.AddRange(Belt(data, r.lapBelt, scale, lapBeltImpulse_Ns / r.bruiseImpulse_Ns, 23.9f));
            return list;
        }

        /// <summary>Gurtband zwischen den beiden Ankerstrukturen der Vorlage (z. B. linkes Schlüsselbein → rechter Rippenbogen),
        /// 48 mm breit (Gurtband nach UN-R16 mindestens 46 mm).</summary>
        public static List<DamageStamp> Belt(AnatomyData data, BeltTemplate t, float scale, double ratio, float seed)
        {
            bool usePath = t.path != null && t.path.Length >= 2;
            var names = usePath ? t.path : t.anchor?.meshes;
            if (names == null || names.Length < 2) return new List<DamageStamp>();
            var off = t.anchor?.offset != null && t.anchor.offset.Length == 3 ? t.anchor.offset : new float[3];
            var segNames = (t.segments ?? new string[0]).ToList();
            if (usePath && !segNames.Contains("Becken")) segNames.Add("Becken");   // Schultergurt endet an der Hüfte
            var segs = new HashSet<int>(segNames.Select(data.SegmentIndex).Where(i => i >= 0));
            var use = segs.Count > 0 ? segs : null;
            // Anker liegen im Körper (Knochen): zuerst auf die Haut
            var pts = new List<float[]>();
            foreach (var name in names)
            {
                var p = SkinMarks.AnchorPoint(data, new MarkAnchor { meshes = new[] { name }, offset = usePath ? new float[3] : off }, scale);
                if (p != null && ProjectToSkin(data, p, use, out var h, out _)) pts.Add(h);
            }
            float intensity = (float)Math.Max(0.35, Math.Min(1, 0.45 + 0.3 * Math.Log10(Math.Max(1, ratio))));
            var list = new List<DamageStamp>();
            for (int i = 0; i + 1 < pts.Count; i++)
                list.AddRange(Chain(data, pts[i], pts[i + 1], use, scale, new DamageStamp
                {
                    Kind = DamageKind.Belt, HalfWidth = 0.024f / scale, Window = Window_m / scale, Intensity = intensity,
                    Depth = 0.2f, Seed = seed + 3.1f * i, Segment = t.segments?.FirstOrDefault(), Region = t.segments?.FirstOrDefault()
                }));
            return list;
        }

        /// <summary>Arten aus injury_visuals.json, die der Haut-Shader zeichnet (statt einer Auflage).</summary>
        public static bool ShaderKind(SkinMark m) => m != null && !m.wrap && !m.amputation && (m.kind == "prellmarke" || m.kind == "haematom" || m.kind == "schuerfung");

        /// <summary>
        /// Form für ein Zeichen der Verletzungsdatenbank am getroffenen Hautort: Halbachsen Radius (längs) und Radius/Streckung
        /// (quer), Achse wie die Auflage (stretchAxis oder Längsachse des Segments).
        /// </summary>
        public static DamageStamp FromPatch(AnatomyData data, SkinMark m, SkinPatch p, float scale)
        {
            if (p == null || p.HitPoint == null || p.HitTriangle < 0) return null;
            var skin = data.Meshes[0];
            int si = SkinMarks.DominantSegment(skin.Bones, skin.Weight0, skin.Indices[3 * p.HitTriangle]);
            var axis = m.stretchAxis != null && m.stretchAxis.Length == 3 ? Norm(m.stretchAxis) : SegmentAxis(data, si);
            var n = Norm(p.HitNormal);
            axis = Norm(Sub(axis, Mul(n, Dot(axis, n))));
            float r = m.radius_m / scale, st = Math.Max(1f, m.stretch);
            float w = r / st, half = Math.Max(0, r - w);
            float window = Window_m / scale;
            if (si >= 0 && data.Header.segments[si].radius > 0) window = Math.Min(window, 0.6f * data.Header.segments[si].radius);
            bool abrasion = m.kind == "schuerfung";
            return new DamageStamp
            {
                Kind = abrasion ? DamageKind.Abrasion : DamageKind.Contusion,
                P0 = Add(p.HitPoint, axis, -half), P1 = Add(p.HitPoint, axis, half), Normal = n,
                Slide = abrasion ? axis : new float[3], HalfWidth = w, Window = window,
                Intensity = 1, Depth = abrasion ? 0.4f : 0, Time_s = 0, Seed = (m.id ?? "").Length * 1.37f,
                Segment = si >= 0 ? data.Header.segments[si].name : null, Region = p.HitRegion
            };
        }

        /// <summary>
        /// Gespannte Haut über einer Schwellung (Fraktur, Galea, Bauch): Kugel um den Hautort mit dem Radius des Zeichens
        /// (Normale null = kein Fenster, die Schwellung umfasst die Gliedmaße). <paramref name="deepBruise"/>: Stärke des
        /// Frakturhämatoms, das nach Stunden durch die Haut scheint (0 = keins, z. B. Bauchdistension).
        /// </summary>
        public static DamageStamp Swelling(SkinMark m, SkinPatch p, float scale, float deepBruise)
        {
            if (p == null || p.HitPoint == null) return null;
            return new DamageStamp
            {
                Kind = DamageKind.Swelling, P0 = (float[])p.HitPoint.Clone(), P1 = (float[])p.HitPoint.Clone(), Normal = new float[3],
                HalfWidth = 0.85f * m.radius_m / scale, Window = 1e3f, Intensity = 0, Depth = deepBruise, Time_s = 0,
                Seed = (m.id ?? "").Length * 2.11f, Region = p.HitRegion
            };
        }

        /// <summary>Frakturhämatom ja/nein: Schwellung einer Fraktur (Verletzungs-ID enthält „fraktur“ oder „femur“).</summary>
        public static float DeepBruiseFor(SkinMark m)
        {
            string id = m?.injuryId ?? "";
            return id.Contains("fraktur") || id.Contains("femur") ? 0.8f : 0f;
        }

        static float[] SegmentAxis(AnatomyData data, int si)
        {
            if (si < 0) return new float[] { 0, 1, 0 };
            var s = data.Header.segments[si];
            var ax = Sub(s.end, s.joint);
            return Len(ax) > 1e-6f ? Norm(ax) : new float[] { 0, 1, 0 };
        }

        // ---------------------------------------------------------------- Farbe über die Zeit (auch für Tests)

        /// <summary>
        /// Farbstufe einer Prellung (0 frisch rot … 1 blau-violett) nach Minuten seit dem Anprall. Im Simulator geht es um
        /// Minuten bis Stunden: Gelb erscheint frühestens nach 18 h (Langlois &amp; Gresham 1991), Grün nach Tagen — hier nicht.
        /// Anstieg mit Halbwert 45 min (Annahme).
        /// </summary>
        public static double BruiseAge(double minutes) => minutes <= 0 ? 0 : 1 - Math.Exp(-minutes / 65.0);

        // ---------------------------------------------------------------- Vektoren

        static float[] Sub(float[] a, float[] b) => new[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        static float[] Add(float[] a, float[] d, float s) => new[] { a[0] + d[0] * s, a[1] + d[1] * s, a[2] + d[2] * s };
        static float[] Mul(float[] a, float s) => new[] { a[0] * s, a[1] * s, a[2] * s };
        static float Dot(float[] a, float[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        static float Len(float[] a) => (float)Math.Sqrt(Dot(a, a));
        static float[] Cross(float[] a, float[] b) => new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
        static float[] Norm(float[] a) { float l = Len(a); return l > 1e-9f ? new[] { a[0] / l, a[1] / l, a[2] / l } : new float[] { 0, 0, 1 }; }
    }
}

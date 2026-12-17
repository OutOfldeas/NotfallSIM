using System;
using System.Collections.Generic;
using System.Linq;
using NotfallSIM.Data;

namespace NotfallSIM.Anatomy
{
    // ---------- Datenmodell (crash_marks.json) ----------

    [Serializable]
    public class CrashMarkSource { public string id, citation, url, note; }

    [Serializable]
    public class BeltTemplate
    {
        public string id, label, finding;     // finding: Befundtext für die Untersuchung
        public MarkAnchor anchor;
        public string[] segments;
        public float radius_m, stretch;
        public float[] stretchAxis;
        /// <summary>Verlauf des Gurtbands über diese Strukturen (Haut-Shader); leer: die Anker-Strukturen.</summary>
        [System.Runtime.Serialization.OptionalField] public string[] path;
    }

    [Serializable]
    public class CrashMarkRules
    {
        public string version, note;
        public double bruiseImpulse_Ns; public string bruiseSourceId, bruiseNote;
        public double lacerationForce_N; public string lacerationSourceId, lacerationNote;
        public string[] thinTissueSegments;      // Haut direkt über Knochen (Platzwunde möglich) — ohne Anatomiemodell
        /// <summary>Kante: Kontaktfläche bis zu dieser Größe (cm²) gilt als Kante, dann reicht <see cref="edgeLacerationForce_N"/>.</summary>
        [System.Runtime.Serialization.OptionalField] public double edgeLacerationForce_N, edgeArea_cm2;
        [System.Runtime.Serialization.OptionalField] public string edgeLacerationSourceId, edgeLacerationNote;
        /// <summary>Knochen höchstens so tief unter der Haut (Anatomiemodell): Platzwunde möglich.</summary>
        [System.Runtime.Serialization.OptionalField] public double thinTissue_m;
        /// <summary>Länge der Platzwunde an der Schwelle und höchstens (m); Klaffen entlang der Spaltlinie relativ zu quer.</summary>
        [System.Runtime.Serialization.OptionalField] public double tearLength_m, tearMaxLength_m, gapeAlongLanger;
        [System.Runtime.Serialization.OptionalField] public string tearNote;
        /// <summary>Größte Klingenbreite für den Stichspalt (m).</summary>
        [System.Runtime.Serialization.OptionalField] public double bladeMaxWidth_m;
        public double abrasionSlide_m_s; public string abrasionNote;
        public string[] abrasiveSurfaces;        // rauhe Flächen (Straße, Fahrzeugfront)
        public double bruiseRadius_m, lacerationRadius_m, abrasionRadius_m;
        public BeltTemplate shoulderBelt, lapBelt;
        public DamagePattern[] patterns;         // Muster je Kontaktfläche (Doppelstriemen bei Stangen)
        public CrashMarkSource[] sources;
    }

    /// <summary>Zusammengefasster Kontakt eines Körpersegments mit einer Fläche während des Crashs.</summary>
    public class ContactSummary
    {
        public string Segment, Region, Surface;
        public float[] ModelPoint;       // Ort des stärksten Kontakts in Modellkoordinaten (Ruhelage)
        public float[] ModelInside;      // Punkt auf der Segmentachse darunter (Strahl von innen nach außen)
        public double Impulse_Ns, PeakForce_N, MaxSlide_m_s;
        /// <summary>Zeitpunkt des stärksten Schritts im Crash (s, Zeitachse der Wiedergabe).</summary>
        public double Time_s;
        /// <summary>Gleitweg der Fläche über die Haut (m) und mittlere Gleitrichtung (Modellkoordinaten); null = unbekannt.</summary>
        public double SlideDistance_m;
        public float[] SlideDir;
        /// <summary>Längsachse des Gegenstands (Modellkoordinaten), z. B. Stange; null = unbekannt.</summary>
        public float[] PartnerAxis;
    }

    /// <summary>Ein im Crash entstandenes Zeichen mit Befundtext und Region für die Untersuchung.</summary>
    public class CrashMark
    {
        public SkinMark Mark;
        public string Finding, Region;
        /// <summary>Haut öffnet sich wirklich (Modelleinheiten, für <see cref="SkinCut"/>), sonst null.</summary>
        public SkinCutSpec Tear;
    }

    /// <summary>
    /// Wundentstehung aus dem Crash (ohne Unity, getestet): Prellung ab einem Kontaktimpuls, Platzwunde ab einer
    /// Spitzenkraft über dünnem Weichteilmantel, Schürfung bei Gleiten über rauhe Flächen, Gurtmarken aus der Gurtkraft.
    /// Der Ort ist der Kontaktpunkt, zurückgerechnet in die Ruhelage des Anatomiemodells.
    /// </summary>
    public static class CrashMarks
    {
        static readonly DynamicFinding Always = new DynamicFinding { maxLevel = 1, maxBodyLoss = 1, requiresTag = "", untilTag = "", text = "" };

        public static string FaceLabel(float[] outward)
        {
            float ax = Math.Abs(outward[0]), ay = Math.Abs(outward[1]), az = Math.Abs(outward[2]);
            if (az >= ax && az >= ay) return outward[2] > 0 ? "ventral" : "dorsal";
            if (ax >= ay) return outward[0] > 0 ? "rechts seitlich" : "links seitlich";
            return outward[1] > 0 ? "kranial" : "kaudal";
        }

        static string SurfaceLabel(string s) =>
            s == "ground" ? "Bodenkontakt" : s == "airbag" ? "Airbag" : s == "vehicle" ? "Fahrzeug" : s == "insasse" ? "andere Person" : s == "hindernis" ? "Hindernis"
            : s != null && s.StartsWith("object:") ? "Gegenstand" : "Aufprall";

        /// <param name="tissue">Gewebesäule am Kontakt (Punkt, Richtung nach innen); mit ihr entscheidet der Abstand zum Knochen über die
        /// Platzwunde statt der Segmentliste, und die Platzwunde bekommt eine Schnittvorgabe (<see cref="CrashMark.Tear"/>).</param>
        /// <param name="area">Kontaktfläche einer Fläche (cm², 0 = unbekannt), für die Kantenschwelle.</param>
        /// <param name="segmentAxis">Längsachse eines Segments (Modell), Richtung der Platzwunde ohne Kante und Spaltlinie.</param>
        public static List<CrashMark> Generate(CrashMarkRules r, IEnumerable<ContactSummary> contacts,
                                               double shoulderBeltImpulse_Ns, double lapBeltImpulse_Ns,
                                               Func<float[], float[], TissueColumn> tissue = null, Func<string, double> area = null,
                                               Func<string, float[]> segmentAxis = null)
        {
            var list = new List<CrashMark>();
            int k = 0;
            foreach (var c in contacts.OrderByDescending(x => x.Impulse_Ns))
            {
                if (c.ModelPoint == null || c.ModelInside == null) continue;
                var outward = new[] { c.ModelPoint[0] - c.ModelInside[0], c.ModelPoint[1] - c.ModelInside[1], c.ModelPoint[2] - c.ModelInside[2] };
                string where = $"{c.Segment} {FaceLabel(outward)} ({SurfaceLabel(c.Surface)})";
                Func<string, float, string, SkinMark> make = (kind, radius, idSuffix) => new SkinMark
                {
                    id = $"crash_{k}_{idSuffix}", injuryId = "", kind = kind, region = c.Region,
                    anchor = new MarkAnchor { meshes = new string[0], point = (float[])c.ModelInside.Clone(), offset = new float[0], direction = outward },
                    segments = new[] { c.Segment }, radius_m = radius, stretch = 1, stretchAxis = new float[0], when = Always
                };
                bool slide = c.MaxSlide_m_s >= r.abrasionSlide_m_s && r.abrasiveSurfaces != null && r.abrasiveSurfaces.Contains(c.Surface);
                if (slide)
                {
                    var m = make("schuerfung", (float)r.abrasionRadius_m, "s");
                    m.stretch = 1.6f;
                    list.Add(new CrashMark { Mark = m, Region = c.Region, Finding = "Schürfwunde " + where });
                }
                double a = area != null ? area(c.Surface) : 0;
                TissueColumn col = null;
                if (tissue != null) col = tissue(c.ModelPoint, new[] { -outward[0], -outward[1], -outward[2] });
                bool thin = col != null ? SkinTear.ThinOverBone(r, col)
                                        : r.thinTissueSegments != null && r.thinTissueSegments.Contains(c.Segment);
                if (thin && c.PeakForce_N >= SkinTear.LacerationThreshold(r, a))
                {
                    var m = make("platzwunde", (float)r.lacerationRadius_m * 1.6f, "p");
                    m.stretch = 2.5f;   // Platzwunden über Knochen sind länglich-unregelmäßig, nicht rund
                    var tear = col != null ? SkinTear.Laceration(r, c, col, a, segmentAxis?.Invoke(c.Segment)) : null;
                    if (tear != null)
                    {
                        var d = new[] { tear.End[0] - tear.Start[0], tear.End[1] - tear.Start[1], tear.End[2] - tear.Start[2] };
                        m.stretchAxis = d; m.radius_m = (float)Math.Sqrt(d[0] * d[0] + d[1] * d[1] + d[2] * d[2]) / 2 + 0.004f;
                        m.stretch = Math.Max(2.5f, m.radius_m / 0.004f);
                    }
                    string len = tear != null ? $"{Math.Sqrt(Math.Pow(tear.End[0] - tear.Start[0], 2) + Math.Pow(tear.End[1] - tear.Start[1], 2) + Math.Pow(tear.End[2] - tear.Start[2], 2)) * 100:0} cm lange " : "";
                    list.Add(new CrashMark { Mark = m, Region = c.Region, Finding = $"{len}Platzwunde{(tear != null ? " bis auf den Knochen" : "")} " + where, Tear = tear });
                }
                if (c.Impulse_Ns >= r.bruiseImpulse_Ns)
                {
                    // Größe wächst schwach (logarithmisch) mit dem Impuls (Darstellungsannahme)
                    double scale = Math.Max(0.6, Math.Min(1.4, 0.6 + 0.25 * Math.Log10(c.Impulse_Ns / r.bruiseImpulse_Ns)));
                    list.Add(new CrashMark { Mark = make("prellmarke", (float)(r.bruiseRadius_m * scale), "b"), Region = c.Region, Finding = "Prellmarke " + where });
                }
                k++;
            }
            if (shoulderBeltImpulse_Ns >= r.bruiseImpulse_Ns && r.shoulderBelt != null) list.Add(Belt(r.shoulderBelt));
            if (lapBeltImpulse_Ns >= r.bruiseImpulse_Ns && r.lapBelt != null) list.Add(Belt(r.lapBelt));
            return list;
        }

        /// <summary>Stich- bzw. Pfählungswunde am Einstich (Modellraum); <paramref name="k"/> macht die Id eindeutig.</summary>
        public static CrashMark Stab(string segment, string region, float[] modelPoint, float[] modelInside, string objectLabel,
                                     double depth_m, bool embedded, int k)
        {
            if (modelPoint == null || modelInside == null) return null;
            var outward = new[] { modelPoint[0] - modelInside[0], modelPoint[1] - modelInside[1], modelPoint[2] - modelInside[2] };
            string finding = (embedded ? "Pfählungs-/Stichwunde mit steckendem Fremdkörper " : "Stichwunde ") +
                             $"{segment} {FaceLabel(outward)} ({objectLabel}, Stichkanal ca. {depth_m * 100:0} cm)";
            return new CrashMark
            {
                Region = region, Finding = finding,
                Mark = new SkinMark
                {
                    id = $"crash_stich_{k}", injuryId = "", kind = "stichwunde", region = region,
                    anchor = new MarkAnchor { meshes = new string[0], point = (float[])modelInside.Clone(), offset = new float[0], direction = outward },
                    segments = new[] { segment }, radius_m = 0.012f, stretch = 2.2f, stretchAxis = new float[0], when = Always
                }
            };
        }

        /// <summary>Schnittwunde von Anfang bis Ende des Gleitwegs (Modellraum): länglich, glattrandig, in Schnittrichtung gestreckt.</summary>
        public static CrashMark Cut(string segment, string region, float[] start, float[] end, float[] inside, string objectLabel,
                                    double length_m, double depth_m, int k)
        {
            if (start == null || end == null || inside == null) return null;
            var mid = new[] { (start[0] + end[0]) / 2, (start[1] + end[1]) / 2, (start[2] + end[2]) / 2 };
            var outward = new[] { mid[0] - inside[0], mid[1] - inside[1], mid[2] - inside[2] };
            var axis = new[] { end[0] - start[0], end[1] - start[1], end[2] - start[2] };
            float half = (float)Math.Max(0.004, length_m / 2);
            string finding = $"Etwa {length_m * 100:0} cm lange, glattrandige Schnittwunde {segment} {FaceLabel(outward)} ({objectLabel}" +
                             (depth_m >= 0.004 ? $", klaffend, ca. {depth_m * 1000:0} mm tief)" : ", oberflächlich)");
            return new CrashMark
            {
                Region = region, Finding = finding,
                Mark = new SkinMark
                {
                    id = $"crash_schnitt_{k}", injuryId = "", kind = "schnitt", region = region,
                    anchor = new MarkAnchor { meshes = new string[0], point = (float[])inside.Clone(), offset = new float[0], direction = outward },
                    segments = new[] { segment }, radius_m = half, stretch = Math.Max(2f, half / 0.003f), stretchAxis = axis, when = Always
                }
            };
        }

        /// <summary>
        /// Viele kleine, oberflächliche Schnittwunden durch Glaswürfel einer zerfallenen Seitenscheibe (ESG) — typisch an Gesicht,
        /// Hals und Arm auf der Anprallseite. Fläche: Kopf 4 cm, Arm 5 cm Radius (Annahme, Darstellung).
        /// </summary>
        public static CrashMark GlassDicing(string segment, string region, float[] modelPoint, float[] modelInside, string paneLabel, int k)
        {
            if (modelPoint == null || modelInside == null) return null;
            var outward = new[] { modelPoint[0] - modelInside[0], modelPoint[1] - modelInside[1], modelPoint[2] - modelInside[2] };
            return new CrashMark
            {
                Region = region,
                Finding = $"Viele kleine, oberflächliche Schnittwunden mit Glassplittern {segment} {FaceLabel(outward)} ({paneLabel} zerfallen)",
                Mark = new SkinMark
                {
                    id = $"crash_glas_{k}", injuryId = "", kind = "glassplitter", region = region,
                    anchor = new MarkAnchor { meshes = new string[0], point = (float[])modelInside.Clone(), offset = new float[0], direction = outward },
                    segments = new[] { segment }, radius_m = segment == "Kopf" ? 0.04f : 0.05f, stretch = 1.3f, stretchAxis = new float[0], when = Always
                }
            };
        }

        static CrashMark Belt(BeltTemplate t) => new CrashMark
        {
            Region = t.segments != null && t.segments.Length > 0 ? t.segments[0] : "",
            Finding = t.finding,
            Mark = new SkinMark
            {
                id = "crash_" + t.id, injuryId = "", kind = "prellmarke", anchor = t.anchor, segments = t.segments,
                radius_m = t.radius_m, stretch = t.stretch, stretchAxis = t.stretchAxis, wrap = true, when = Always
            }
        };
    }
}

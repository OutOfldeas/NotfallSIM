using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace NotfallSIM.Crash
{
    // ---------- impact_model.json ----------
    [Serializable] public class AreaStiffness { public double area_cm2, k_N_m; }

    /// <summary>Kontaktparameter einer Körperregion (nachgiebiger Kontakt statt starrer Kollision).</summary>
    [Serializable]
    public class RegionContact
    {
        public string region;            // "Kopf", "Thorax", "Abdomen", "Becken", "Oberschenkel", "Unterschenkel", "Arm"
        public double k1_N_m, k2_N_m, knee1_m, knee2_m;
        public AreaStiffness[] areaStiffness;
        public double restitution, effectiveMass_kg, depth_m, maxArea_cm2;
        /// <summary>
        /// true: k1 und k2 sind die Steigungen der Kraft-Weg-Kurve (Weichteile, dann Knochen), dazwischen wächst die Steigung linear.
        /// false: Sekanten, F = k(δ)·δ — so sind Thorax und Bauch an den Pendelversuchen abgeglichen. Als Sekante gelesen ergaben die
        /// Knochenwerte von Becken und Bein 40 kN bei 4 cm Eindrückung.
        /// </summary>
        [System.Runtime.Serialization.OptionalField] public bool incremental;
        /// <summary>
        /// Nachgiebigkeit des Knochens als Steifigkeit in Reihe (N/m, 0 = starr): Biegung von Femur, Tibia und Humerus, wenn nur ein Teil
        /// getroffen wird (Stoßfänger, Kante, Schläger); beim Becken der Ring bei jeder Last quer zur Längsachse.
        /// </summary>
        [System.Runtime.Serialization.OptionalField] public double bend_N_m;
        public string evidence, sourceId, note;
    }

    [Serializable] public class SkullPoint { public double area_cm2, force50_N; }
    [Serializable] public class SkullFracture { public SkullPoint[] points; public double cv; public string injuryId, sourceId, note; }
    [Serializable] public class LongBone { public string segment; public double moment50_Nm, cv; public string injuryRight, injuryLeft, sourceId, note; }
    [Serializable] public class RibFracture { public double aisIntercept, aisSlope; public string injuryRight, injuryLeft, sourceId, note; }
    [Serializable] public class FractureModel { public SkullFracture skull; public LongBone[] longBones; public RibFracture ribs; }

    [Serializable] public class SkinPenetration { public double intercept_N, perTipRadius_um, perTipAngle_deg, perCuttingAngle_deg, minimum_N, clothingFactor; public string sourceId, note; }
    [Serializable] public class TissueResistance { public string id; public double resistance_N; public string evidence, note; }
    [Serializable] public class PenetrationRegion
    {
        public string region; public double wall_m, boneHitProbability; public string deep, deepRight, deepLeft; public double probability; public string note;
        public string boneTissue;        // Gewebe der knöchernen Wand ("rippe", "schaedel"); leer = "knochen"
        public double boneThickness_m;   // Dicke der knöchernen Schicht vor dem Ende der Wand (0 = 1 cm)
    }
    /// <summary>Verletzung je erreichter Struktur (Stichkanal mit Anatomiemodell): Name in body.bin (regulärer Ausdruck) → Verletzung.
    /// Seitenabhängig (Mittellinie, z. B. Aorta): injuryRight/injuryLeft nach der Seite des Einstichs. regions: nur für diese
    /// Kontaktregionen (kommagetrennt, leer = alle), z. B. Aorta descendens im Thorax anders als im Bauch.</summary>
    [Serializable] public class StructureRule
    {
        public string pattern, note;
        [System.Runtime.Serialization.OptionalField] public string injury;
        [System.Runtime.Serialization.OptionalField] public string injuryRight;
        [System.Runtime.Serialization.OptionalField] public string injuryLeft;
        [System.Runtime.Serialization.OptionalField] public string regions;
    }
    [Serializable] public class PenetrationModel { public SkinPenetration skin; public TissueResistance[] tissues; public PenetrationRegion[] regions; public StructureRule[] structures; }

    /// <summary>Schnitt: Klinge gleitet unter Andruck über die Haut.</summary>
    [Serializable] public class CutRule { public string segmentPrefix; public double vesselDepth_m, minLength_m; public string injuryRight, injuryLeft, note; }
    [Serializable]
    public class CuttingModel
    {
        public double smoothLoad_N, serratedLoad_N;   // Andruck, ab dem die Haut beim Ziehen durchtrennt wird
        public double depthPerN_m, maxDepth_m;       // Schnitttiefe je N über der Schwelle (Annahme), Obergrenze
        public double minSlide_m_s;                  // Mindestgleiten der Klinge
        public CutRule[] rules;
        public string sourceId, note;
    }

    [Serializable] public class ImpactSource { public string id, citation, url, note; }

    // ---------- vehicle_model.json ----------
    /// <summary>Nachgiebiges Fahrzeugteil (Fußgängerfront): Steifigkeit in Reihe zum Körper, Federweg bis zum Anschlag.</summary>
    [Serializable]
    public class VehiclePart
    {
        public string part;
        public double stiffness_N_m, clearance_m;
        public string evidence, sourceId, note;
        /// <summary>Kante oder Rohr: trifft Arm und Bein nur an einer Stelle, der Knochen biegt sich (<see cref="RegionContact.bend_N_m"/>).</summary>
        [System.Runtime.Serialization.OptionalField] public bool narrow;
        /// <summary>Gemessene Kennlinie statt Steifigkeit und Federweg: Das Teil verbeult bleibend.</summary>
        [System.Runtime.Serialization.OptionalField] public CrushCurve crush;
        /// <summary>Eindrückung des Teils (m) bei der größten Kraft.</summary>
        public double Depth_m(double force_N) => crush != null && crush.Valid ? crush.Depth_m(force_N) : Math.Min(clearance_m, stiffness_N_m > 0 ? force_N / stiffness_N_m : 0);
    }

    [Serializable] public class CrushPoint { public double x_m, F_N; }

    /// <summary>
    /// Kraft-Weg-Kennlinie eines Blech- oder Schaumteils: Belastung entlang der Punkte (stetig steigend), danach mit <see cref="end_N_m"/>
    /// steifer; Entlastung steil mit <see cref="unload_N_m"/>, die Beule bleibt.
    /// </summary>
    [Serializable]
    public class CrushCurve
    {
        public CrushPoint[] points;
        public double unload_N_m, end_N_m;
        // JsonUtility legt für fehlende Felder leere Objekte an
        public bool Valid => points != null && points.Length >= 2 && unload_N_m > 0;

        public double Load_N(double x_m)
        {
            if (x_m <= 0) return 0;
            for (int i = 1; i < points.Length; i++)
                if (x_m <= points[i].x_m)
                    return points[i - 1].F_N + (points[i].F_N - points[i - 1].F_N) * (x_m - points[i - 1].x_m) / (points[i].x_m - points[i - 1].x_m);
            var e = points[points.Length - 1];
            return e.F_N + end_N_m * (x_m - e.x_m);
        }

        public double Depth_m(double force_N)
        {
            for (int i = 1; i < points.Length; i++)
                if (force_N <= points[i].F_N)
                    return points[i].F_N > points[i - 1].F_N ? points[i - 1].x_m + (points[i].x_m - points[i - 1].x_m) * Math.Max(0, force_N - points[i - 1].F_N) / (points[i].F_N - points[i - 1].F_N) : points[i - 1].x_m;
            var e = points[points.Length - 1];
            return e.x_m + (force_N - e.F_N) / end_N_m;
        }

        /// <summary>Kraft bei der Eindrückung x mit der bleibenden Beule <paramref name="dent_m"/> (m).</summary>
        public double Force_N(double x_m, double dent_m) => Math.Min(Load_N(x_m), unload_N_m * Math.Max(0, x_m - dent_m));
        /// <summary>Bleibende Beule, nachdem das Teil bei der Eindrückung x die Kraft F trägt.</summary>
        public double Dent_m(double x_m, double force_N, double dent_m) => Math.Max(dent_m, x_m - force_N / unload_N_m);
    }
    /// <summary>Seitenaufprall als Feder-Masse-Modell: stoßendes und getroffenes Fahrzeug, Front und Seite in Reihe.</summary>
    [Serializable]
    public class SideImpactModel
    {
        public double bulletMass_kg, struckMass_kg, frontStiffness_N_m, sideStiffness_N_m, unloadFactor, doorLag_s, maxIntrusion_m;
        public string sourceId, note;
    }
    /// <summary>Frontalaufprall: Masse und Frontsteifigkeit (Halbsinus-Puls), Knautschlänge, ab der der Innenraum eindrückt.</summary>
    [Serializable]
    public class FrontalImpactModel
    {
        public double mass_kg, stiffness_N_m, crushZone_m, intrusionPerCrush, maxIntrusion_m;
        public string sourceId, note;
    }
    /// <summary>Frontalaufprall gegen die Barriere: Pulsdauer und Eindringen des Innenraums (reines C#).</summary>
    public static class FrontalImpact
    {
        /// <summary>Pulsdauer T = π·√(m/k) (s).</summary>
        public static double Pulse_s(FrontalImpactModel m) => Math.PI * Math.Sqrt(m.mass_kg / m.stiffness_N_m);
        /// <summary>Knautschweg am Ende des Halbsinus-Pulses: v·T/2 (m).</summary>
        public static double Crush_m(FrontalImpactModel m, double v_m_s) => v_m_s * Pulse_s(m) / 2;
        /// <summary>Eindringen von Fußraum/Armaturenbrett (m) bei einem Knautschweg: über die Knautschzone hinaus anteilig, gedeckelt.</summary>
        public static double Intrusion_m(FrontalImpactModel m, double crush_m) =>
            Math.Min(m.maxIntrusion_m, Math.Max(0, crush_m - m.crushZone_m) * m.intrusionPerCrush);
    }

    /// <summary>
    /// Zustand des Seitenaufprall-Modells (reines C#, im Crash-Rig und im Test gleich): Kraft F = k·c beim Belasten
    /// (k = Front und Seite in Reihe), Entlastung unloadFactor-fach steifer bis zur bleibenden Verformung.
    /// Die Tür folgt dem Anteil der Seitenstruktur am größten Knautschweg (verzögert um doorLag_s, höchstens maxIntrusion_m).
    /// </summary>
    public class SideImpactState
    {
        readonly SideImpactModel _m;
        readonly double _k, _share;
        public double BulletVelocity, StruckVelocity, Crush, MaxCrush, Force, Door, DoorVelocity, MaxDoorVelocity;
        /// <summary>Anteil der Seitenstruktur am Knautschweg (Rest: Front des Gegners).</summary>
        public double SideShare => _share;
        double _fMax;
        public SideImpactState(SideImpactModel m, double impactSpeed_m_s)
        {
            _m = m;
            double kf = m.frontStiffness_N_m, ks = m.sideStiffness_N_m;
            _k = kf * ks / (kf + ks); _share = kf / (kf + ks);
            BulletVelocity = impactSpeed_m_s;
        }
        public void Step(double dt)
        {
            if (Crush >= MaxCrush) { Force = _k * Crush; MaxCrush = Crush; _fMax = Force; }
            else
            {
                double kU = _k * Math.Max(1, _m.unloadFactor), cPerm = MaxCrush - _fMax / kU;
                Force = Math.Max(0, kU * (Crush - cPerm));
            }
            BulletVelocity -= Force / _m.bulletMass_kg * dt;
            StruckVelocity += Force / _m.struckMass_kg * dt;
            Crush += (BulletVelocity - StruckVelocity) * dt;
            double target = Math.Min(_m.maxIntrusion_m, _share * MaxCrush);
            double prev = Door;
            Door += (target - Door) * Math.Min(1, dt / Math.Max(1e-6, _m.doorLag_s));
            DoorVelocity = (Door - prev) / dt + StruckVelocity;   // Tür gegenüber dem Boden (Insasse steht anfangs)
            MaxDoorVelocity = Math.Max(MaxDoorVelocity, DoorVelocity);
        }
    }

    [Serializable]
    public class MotorcycleModel
    {
        public double mass_kg, pitchInertia_kgm2, wheelbase_m, wheelRadius_m, comForward_m, comHeight_m;
        public FaceCurve fork;
        public double unloadFactor, tyreStiffness_N_m, tyreDamping_Ns_m, slideFriction;
        public string sourceId, evidence, note;
    }

    /// <summary>Anprallkonfiguration (ISO 13232-2, Tabelle 1, bzw. Alleinsturz).</summary>
    [Serializable]
    public class MotorcycleConfig
    {
        public string id, label;
        public double carSpeed_m_s, bikeSpeed_m_s, heading_deg, offset_m;
        /// <summary>side: Motorrad trifft PKW-Seite; front: PKW-Front; bikeside: PKW-Front trifft Motorradseite; none: Alleinsturz.</summary>
        public string contact;
    }

    [Serializable]
    public class VehicleModelFile
    {
        public string version, note;
        public FrontalImpactModel frontal;
        public SideImpactModel side;
        public VehiclePart[] pedestrianFront;
        /// <summary>Nachgiebigkeit der Innenraumteile und der Außenhaut des Unfallgegners (Name des Teils bzw. Namensanfang).</summary>
        [System.Runtime.Serialization.OptionalField] public VehiclePart[] interior;
        /// <summary>Fahrzeugtypen für frei gestellte Unfälle (<see cref="TrafficSim"/>).</summary>
        [System.Runtime.Serialization.OptionalField] public VehicleType[] vehicleTypes;
        [System.Runtime.Serialization.OptionalField] public MotorcycleModel motorcycle;
        [System.Runtime.Serialization.OptionalField] public MotorcycleConfig[] motorcycleConfigs;
        public ImpactSource[] sources;
    }

    /// <summary>Unterhautfett einer Region: Dicke beim Bezugs-BMI (Mann), Zunahme je BMI-Punkt, Zuschlag für Frauen.</summary>
    [Serializable] public class FatRegion { public string region; public double ref_mm, perBmi_mm, female_mm; public string sourceId, note; }
    /// <summary>Fettgewebe: Dicke je Region, dehnratenabhängiger Elastizitätsmodul (Potenzgesetz durch zwei Messpunkte), Stichwiderstand.</summary>
    [Serializable]
    public class FatModel
    {
        public double refBmi;
        public double rate1_per_s, modulus1_Pa, rate2_per_s, modulus2_Pa, minModulus_Pa, maxModulus_Pa;
        public FatRegion[] regions;
        public string modulusSourceId, note;
    }

    [Serializable]
    public class ImpactModelFile
    {
        public string version, note;
        public RegionContact[] regions;
        public FractureModel fractures;
        public PenetrationModel penetration;
        public CuttingModel cutting;
        public FatModel fat;
        public ImpactSource[] sources;
        /// <summary>Blutung aus Gefäßen, die eine Wunde im Anatomiemodell durchtrennt (siehe <see cref="ImpactModel.FromSeveredVessels"/>).</summary>
        [System.Runtime.Serialization.OptionalField] public WoundVesselRule[] woundVessels;
        [System.Runtime.Serialization.OptionalField] public string woundVesselNote;
    }

    [Serializable] public class WoundVesselRule { public string vessel; public double restFlow_mL_min; public string sourceId, injuryRight, injuryLeft, note; }

    // ---------- objects.json ----------
    [Serializable]
    public class SandboxObject
    {
        public string id, label, kind, mode, shape;   // kind: stumpf | spitz; mode: werfen | gefuehrt | statisch
        public float[] size_m;
        public double mass_kg, contactArea_cm2, stiffness_N_m, tipRadius_um, tipAngle_deg, cuttingAngle_deg, bladeLength_m;
        public double defaultSpeed_m_s, minSpeed_m_s, maxSpeed_m_s;
        public float[] color;
        public string evidence, sourceId, note;
        public string edge;               // Schneide: "glatt", "wellen" oder leer (keine)
        public double supportHeight_m;    // statisch: Höhe der Oberseite über dem Boden, mit Beinen (Tisch); 0 = liegt auf
        public bool Sharp => kind == "spitz";
        public bool HasEdge => !string.IsNullOrEmpty(edge);
        [System.Runtime.Serialization.OptionalField] public double clearance_m;   // Federweg bis zum starren Anschlag (0 = keiner)
        [System.Runtime.Serialization.OptionalField] public bool narrow;          // Kante oder Rohr (VehiclePart.narrow)
        [NonSerialized] public CrushCurve crush;                                  // verbeulendes Fahrzeugteil (VehiclePart.crush)
    }

    [Serializable] public class SandboxObjectFile { public string version, note; public SandboxObject[] objects; public ImpactSource[] sources; }

    /// <summary>Verletzung, die direkt aus einem Aufprall folgt (Fraktur, Stichkanal), mit Wahrscheinlichkeit und Schweregrad.</summary>
    public class DirectInjury
    {
        public string InjuryId;
        public double Probability, Severity;
        public string Reason;
        /// <summary>Stich, aus dem die Verletzung folgt (Wundort), sonst null.</summary>
        public PenetrationResult Source;
        /// <summary>Fallbezogene Befundtexte (Wundort statt Beispielort), siehe <see cref="AnnotateStabSites"/>.</summary>
        public Data.TextReplacement[] Texts;
        public override string ToString() => $"{InjuryId} {Probability:P0} ({Reason})";
    }

    /// <summary>Stärkster stumpfer Kontakt einer Region (aus den Messaufnehmern).</summary>
    public class BluntContact
    {
        public string Region;          // Region wie in der Anatomie ("Kopf", "Oberschenkel rechts" …)
        public string Segment;         // Segmentname ("Oberschenkel rechts", "Unterarm links" …)
        public double PeakForce_N, Area_cm2, MaxIndentation_m, SegmentLength_m;
        public int Side;               // −1 links, +1 rechts, 0 Mitte
        public string Surface;         // Fläche ("ground", "object:hammer" …), nur zur Anzeige
        /// <summary>Gemessenes Biegemoment im Schaft und seine Toleranz (Nm; Moment −1 = nicht gemessen, dann aus der Kraft geschätzt).</summary>
        public double Moment_Nm = -1, Tolerance_Nm;
        public bool Broken;            // in der Rechnung gebrochen
    }

    /// <summary>Ergebnis eines eingedrungenen spitzen Gegenstands.</summary>
    public class PenetrationResult
    {
        public string Region, Segment;
        public int Side;
        public double Depth_m;
        public bool HitBone;
        public string ObjectId;
        public bool Embedded;          // steckt noch (Pfählung, Messer nicht zurückgezogen)
        public bool BonePierced;       // Knochen getroffen und durchstoßen (z. B. Rippe)
        public double FatExtra_m;      // Unterhautfett über dem Bezugs-BMI: verlängert den Weg bis hinter die Wand
        public float[] ModelPoint, ModelInside;   // Einstich im Modellraum (für die Wundmarke), sonst null
        public float[] ModelDir;                  // Stichrichtung im Modellraum (für die getroffenen Strukturen), sonst null
        public float ModelScale = 1;              // Körper / Anatomiemodell
        /// <summary>Strukturen in der Bahn bis zur Klingenlänge (Tiefe in Metern am Körper ab Modellhaut, ohne Fett über dem
        /// Modell); null = ohne Anatomiemodell (dann gelten Wanddicke und Knochenwahrscheinlichkeit der Region).</summary>
        public List<Anatomy.ChannelHit> Channel;
        /// <summary>Erreichte Strukturen: Kanal bis zur erreichten Tiefe.</summary>
        public IEnumerable<Anatomy.ChannelHit> Reached => Channel == null ? Enumerable.Empty<Anatomy.ChannelHit>()
            : Channel.Where(h => h.Depth_m <= Depth_m - Math.Max(0, FatExtra_m));
    }

    /// <summary>Schnitt einer Klinge über die Haut (Länge des Gleitwegs unter Andruck, geschätzte Tiefe).</summary>
    public class CutResult
    {
        public string Region, Segment, ObjectId;
        public int Side;
        public double Length_m, Depth_m, PeakLoad_N;
        public float[] ModelStart, ModelEnd, ModelInside;   // Anfang/Ende im Modellraum (für die Wundmarke), sonst null
    }

    /// <summary>
    /// Kontaktgesetz und Verletzungsschwellen für stumpfe und spitze Gewalt. Reines C#, testbar.
    /// </summary>
    public static class ImpactModel
    {
        /// <summary>Region des Kontaktmodells zu einer Körperregion bzw. einem Segment.</summary>
        public static string ContactRegion(string region)
        {
            if (string.IsNullOrEmpty(region)) return "Thorax";
            if (region.StartsWith("Oberschenkel")) return "Oberschenkel";
            if (region.StartsWith("Unterschenkel")) return "Unterschenkel";
            if (region.StartsWith("Arm") || region.StartsWith("Oberarm") || region.StartsWith("Unterarm")) return "Arm";
            return region;
        }

        public static RegionContact Region(ImpactModelFile m, string region)
        {
            string key = ContactRegion(region);
            return m.regions.FirstOrDefault(r => r.region == key) ?? m.regions.First(r => r.region == "Thorax");
        }

        static double LogInterp(double x, double x0, double y0, double x1, double y1)
        {
            x = Math.Max(x0, Math.Min(x1, x));
            double t = Math.Log(x / x0) / Math.Log(x1 / x0);
            return y0 * Math.Pow(y1 / y0, t);
        }

        /// <summary>Sekantensteifigkeit F/δ der Region bei Eindrücktiefe δ und Kontaktfläche (nur Kopf); siehe <see cref="RegionContact.incremental"/>.</summary>
        public static double Stiffness(RegionContact r, double delta_m, double area_cm2)
        {
            if (r.incremental)
            {
                if (delta_m <= r.knee1_m) return r.k1_N_m;
                double u = Math.Min(delta_m, r.knee2_m) - r.knee1_m;
                double f = r.k1_N_m * (r.knee1_m + u) + 0.5 * (r.k2_N_m - r.k1_N_m) / (r.knee2_m - r.knee1_m) * u * u;
                return (f + r.k2_N_m * Math.Max(0, delta_m - r.knee2_m)) / delta_m;
            }
            double k1 = r.k1_N_m, k2 = r.k2_N_m;
            if (r.areaStiffness != null && r.areaStiffness.Length >= 2)
            {
                // ohne LINQ: läuft pro Kontaktpunkt auf den Physik-Threads (Stützstellen aufsteigend nach Fläche, im Test geprüft)
                var a = r.areaStiffness;
                double area = Math.Min(area_cm2 > 0 ? area_cm2 : r.maxArea_cm2, r.maxArea_cm2);
                double k = LogInterp(area, a[0].area_cm2, a[0].k_N_m, a[a.Length - 1].area_cm2, a[a.Length - 1].k_N_m);
                k2 *= k / k1; k1 = k;
            }
            if (delta_m <= r.knee1_m) return k1;
            if (delta_m >= r.knee2_m) return k2;
            return k1 + (k2 - k1) * (delta_m - r.knee1_m) / (r.knee2_m - r.knee1_m);
        }

        /// <summary>Dämpfungsgrad aus der Restitution (Feder-Dämpfer-Stoß): ζ = −ln e / √(π² + ln² e).</summary>
        public static double DampingRatio(double restitution)
        {
            double e = Math.Max(0.01, Math.Min(0.99, restitution)), l = Math.Log(e);
            return -l / Math.Sqrt(Math.PI * Math.PI + l * l);
        }

        /// <summary>Zeitkonstante c/k des Feder-Dämpfer-Kontakts (s): So weit eilt die Kraft der Eindrückung voraus.</summary>
        public static double Relaxation_s(RegionContact r) => r == null || r.k1_N_m <= 0 ? 0 : 2 * DampingRatio(r.restitution) * Math.Sqrt(r.effectiveMass_kg / r.k1_N_m);

        /// <summary>
        /// Kontaktkraft (nur Druck): F = k·δ + c·δ̇, k = Körper in Reihe mit dem Gegenstand (0 = starr), c = 2ζ√(k·m).
        /// m = reduzierte Masse aus Region und Gegenstand (0 = unendlich schwer, z. B. Boden).
        /// </summary>
        public static double Force(RegionContact r, double delta_m, double closing_m_s, double area_cm2, double objectStiffness_N_m, double objectMass_kg) =>
            Contact(null, r, delta_m, closing_m_s, 0, area_cm2, objectStiffness_N_m, objectMass_kg, 0, false, out _);

        /// <summary>
        /// Größte Stauchung der Fettschicht (Anteil der Dicke): Dann ist das Fett verdrängt, weiter geben nur Gewebe und Gegenstand nach
        /// (Annahme). Ohne diese Grenze nahm eine 11 mm dicke Fettschicht am Oberarm 50 mm Weg auf.
        /// </summary>
        public const double FatMaxStrain = 0.7;

        /// <summary>
        /// Eindrückung x des Gewebes, wenn vor ihm Fett und Gegenstand mit der Nachgiebigkeit κ (m/N) in Reihe liegen und alles zusammen um δ
        /// eingedrückt ist: x + κ·k(x)·x = δ. k(x) ist stückweise linear (<see cref="Stiffness"/>), je Abschnitt eine quadratische Gleichung.
        /// </summary>
        static double TissueDelta(RegionContact r, double area_cm2, double kappa, double delta_m)
        {
            if (delta_m <= 0) return 0;
            if (kappa <= 0) return delta_m;
            if (r.incremental)
            {
                double p = 1 + kappa * r.k1_N_m, y = delta_m / p;
                if (y <= r.knee1_m) return y;
                double g = kappa * (r.k2_N_m - r.k1_N_m) / (r.knee2_m - r.knee1_m), rest = delta_m - p * r.knee1_m;
                double u = g > 0 ? (Math.Sqrt(p * p + 2 * g * rest) - p) / g : rest / p;   // g/2·u² + p·u = Rest
                if (r.knee1_m + u <= r.knee2_m) return r.knee1_m + u;
                double f2 = Stiffness(r, r.knee2_m, area_cm2) * r.knee2_m;
                return r.knee2_m + (delta_m - r.knee2_m - kappa * f2) / (1 + kappa * r.k2_N_m);
            }
            double k1 = Stiffness(r, 0, area_cm2), k2 = Stiffness(r, 1, area_cm2), x = delta_m / (1 + kappa * k1);
            if (x <= r.knee1_m) return x;
            double b = r.knee2_m > r.knee1_m ? (k2 - k1) / (r.knee2_m - r.knee1_m) : 0;   // k = a + b·x zwischen den Knicken
            if (b > 0)
            {
                double q = kappa * b, h = 1 + kappa * (k1 - b * r.knee1_m);
                x = (-h + Math.Sqrt(h * h + 4 * q * delta_m)) / (2 * q);
                if (x <= r.knee2_m) return x;
            }
            return delta_m / (1 + kappa * k2);
        }

        /// <summary>
        /// Das Kontaktgesetz: Gewebe, Fett (k = E·A/Dicke) und Gegenstand in Reihe, dazu Dämpfung c = 2ζ√(k·m). E des Fetts gilt für die
        /// Dehnrate des Aufpralls (<paramref name="impact_m_s"/> / Dicke), so wie es gemessen ist (Fallwerk, Seifert 2022). Mit der
        /// augenblicklichen Geschwindigkeit wurde das Fett am Ende der Eindrückung 200-mal weicher und die Kraft brach ein.
        /// <paramref name="bends"/>: Der Knochen gibt nach (<see cref="RegionContact.bend_N_m"/>).
        /// </summary>
        static double Contact(ImpactModelFile m, RegionContact r, double delta_m, double closing_m_s, double impact_m_s, double area_cm2,
                              double objectStiffness_N_m, double objectMass_kg, double fat_m, bool bends, out double tissue_m)
        {
            tissue_m = 0;
            if (delta_m <= 0 && closing_m_s <= 0) return 0;
            double d = Math.Max(0, delta_m), obj = (objectStiffness_N_m > 0 ? 1 / objectStiffness_N_m : 0) + (bends && r.bend_N_m > 0 ? 1 / r.bend_N_m : 0);
            double kFat = fat_m > 0 && m?.fat != null ? FatModulus_Pa(m, impact_m_s / fat_m) * area_cm2 * 1e-4 / fat_m : 0, kappa = obj + (kFat > 0 ? 1 / kFat : 0);
            double x = TissueDelta(r, area_cm2, kappa, d), f = Stiffness(r, x, area_cm2) * x;
            if (kFat > 0 && f > FatMaxStrain * fat_m * kFat)
            {
                x = TissueDelta(r, area_cm2, obj, d - FatMaxStrain * fat_m);
                f = Stiffness(r, x, area_cm2) * x;
            }
            tissue_m = x;
            double k = d > 1e-9 ? f / d : 1 / (1 / Stiffness(r, 0, area_cm2) + kappa);
            double mb = r.effectiveMass_kg, mm = objectMass_kg > 0 ? mb * objectMass_kg / (mb + objectMass_kg) : mb;
            return Math.Max(0, f + 2 * DampingRatio(r.restitution) * Math.Sqrt(k * mm) * closing_m_s);
        }

        /// <summary>
        /// Stoß eines Gegenstands (Masse m, Geschwindigkeit v) auf die Region, eindimensional, Körperseite mit der wirksamen
        /// Masse der Region (frei beweglich). Liefert Spitzenkraft, größte Eindrückung und Kontaktdauer. Für Tests und Doku.
        /// </summary>
        public static (double peakForce_N, double maxDelta_m, double duration_s) Simulate(RegionContact r, double objectMass_kg, double v0, double area_cm2, double objectStiffness_N_m = 0, double dt = 1e-6)
        {
            double mo = objectMass_kg, mb = r.effectiveMass_kg;
            double xo = 0, vo = v0, xb = 0, vb = 0, peak = 0, maxD = 0, t = 0;
            bool started = false;
            while (t < 0.5)
            {
                double d = xo - xb, closing = vo - vb;
                double f = d > 0 || closing > 0 ? Force(r, d, closing, area_cm2, objectStiffness_N_m, mo) : 0;
                if (d <= 0 && started && closing <= 0) break;
                if (d > 0) started = true;
                peak = Math.Max(peak, f); maxD = Math.Max(maxD, d);
                vo -= f / mo * dt; vb += f / mb * dt;
                xo += vo * dt; xb += vb * dt;
                t += dt;
            }
            return (peak, maxD, t);
        }

        // ---------- Frakturen

        static double Phi(double z) => Biomechanics.NormalCdf(z);

        /// <summary>Schädelfraktur: Bruchkraft wächst mit der Kontaktfläche (Allsop 1991), normalverteilt mit CV.</summary>
        public static double SkullFractureProbability(ImpactModelFile m, double force_N, double area_cm2)
        {
            var s = m.fractures.skull;
            var p = s.points.OrderBy(x => x.area_cm2).ToArray();
            double f50 = LogInterp(Math.Max(1, area_cm2), p[0].area_cm2, p[0].force50_N, p[p.Length - 1].area_cm2, p[p.Length - 1].force50_N);
            return force_N <= 0 ? 0 : Phi((force_N - f50) / (s.cv * f50));
        }

        /// <summary>Bruchkraft des Schädels für die Kontaktfläche (Median, Allsop 1991), N; 0 = kein Bruchmodell.</summary>
        public static double SkullFractureForce(ImpactModelFile m, double area_cm2)
        {
            var s = m?.fractures?.skull;
            if (s?.points == null || s.points.Length == 0) return 0;
            var p = s.points.OrderBy(x => x.area_cm2).ToArray();
            return LogInterp(Math.Max(1, area_cm2), p[0].area_cm2, p[0].force50_N, p[p.Length - 1].area_cm2, p[p.Length - 1].force50_N);
        }

        /// <summary>
        /// Kraft am Kopf nach Schädelbruch: Übersteigt die Kontaktkraft die Bruchkraft, bricht die Kalotte ein und trägt
        /// nicht mehr als diese Kraft (Plateau, Annahme: kein Wiederanstieg innerhalb der Impressionstiefe). Ohne Plateau stieg
        /// die Kraft beim Kopfaufschlag auf Asphalt auf 40–80 kN, gemessen brechen Schädel bei 5–12,5 kN (Allsop 1991).
        /// Gibt die physikalisch wirkende Kraft zurück; <paramref name="broken"/> sagt, ob die Grenze erreicht wurde.
        /// </summary>
        public static double SkullPlateau(ImpactModelFile m, string region, double force_N, double area_cm2, out bool broken)
        {
            broken = false;
            if (region != "Kopf") return force_N;
            double fb = SkullFractureForce(m, area_cm2);
            if (fb <= 0 || force_N <= fb) return force_N;
            broken = true;
            return fb;
        }

        /// <summary>Biegebruch eines Röhrenknochens bei Querkraft F mittig: M = F·L/4 gegen das 50-%-Moment (Kerrigan 2004).</summary>
        public static double LongBoneProbability(LongBone b, double force_N, double length_m)
        {
            double moment = force_N * length_m / 4;
            return force_N <= 0 ? 0 : Phi((moment - b.moment50_Nm) / (b.cv * b.moment50_Nm));
        }

        /// <summary>AIS des Thorax aus der Kompression (Kroell).</summary>
        public static double RibAis(ImpactModelFile m, double compression) => m.fractures.ribs.aisIntercept + m.fractures.ribs.aisSlope * compression;

        // ---------- Spitze Gewalt

        /// <summary>Kraft zum Durchstechen der Haut aus der Klingengeometrie (Ní Annaidh 2015), mit Kleidung höher.</summary>
        // ---------- Fettgewebe

        static FatRegion FatRule(ImpactModelFile m, string region)
        {
            if (m?.fat?.regions == null) return null;
            // Hals: wie bisher die Brustwand (die Halshaut hing vor dem Halssegment am Thorax); eigene Messung fehlt
            string key = region == "Hals" ? "Thorax" : ContactRegion(region);
            foreach (var f in m.fat.regions) if (f.region == key) return f;
            return null;
        }

        /// <summary>Dicke des Unterhautfetts (m) einer Region bei BMI und Geschlecht (mind. 1 mm; Kopf: 0).</summary>
        public static double FatThickness_m(ImpactModelFile m, string region, double bmi, bool male)
        {
            var f = FatRule(m, region);
            if (f == null) return 0;
            return Math.Max(1, f.ref_mm + f.perBmi_mm * (bmi - m.fat.refBmi) + (male ? 0 : f.female_mm)) / 1000;
        }

        /// <summary>Zusätzliches Fett gegenüber dem Bezugs-BMI (gleiches Geschlecht, m): verlängert die Körperwand im Stichkanal.</summary>
        public static double FatExtra_m(ImpactModelFile m, string region, double bmi, bool male) =>
            FatRule(m, region) == null ? 0 : FatThickness_m(m, region, bmi, male) - FatThickness_m(m, region, m.fat.refBmi, male);

        /// <summary>Elastizitätsmodul von Fettgewebe bei der Dehnrate (1/s): Potenzgesetz durch die beiden Messpunkte, begrenzt.</summary>
        public static double FatModulus_Pa(ImpactModelFile m, double strainRate_per_s)
        {
            var f = m.fat;
            if (f == null) return 0;
            double rate = Math.Max(1e-3, strainRate_per_s);
            double n = Math.Log(f.modulus2_Pa / f.modulus1_Pa) / Math.Log(f.rate2_per_s / f.rate1_per_s);
            double e = f.modulus1_Pa * Math.Pow(rate / f.rate1_per_s, n);
            return Math.Max(f.minModulus_Pa, Math.Min(f.maxModulus_Pa, e));
        }

        /// <summary>
        /// Kontaktkraft mit Fettschicht (<see cref="Contact"/>). <paramref name="tissueDelta_m"/>: Anteil der Eindrückung, der auf das Gewebe
        /// unter dem Fett entfällt (für Thoraxkompression und Rippen). <paramref name="impact_m_s"/>: Geschwindigkeit, mit der dieser Kontakt
        /// begann; ohne Angabe die augenblickliche.
        /// </summary>
        public static double Force(ImpactModelFile m, RegionContact r, double delta_m, double closing_m_s, double area_cm2,
                                   double objectStiffness_N_m, double objectMass_kg, double fat_m, out double tissueDelta_m, double impact_m_s = -1, bool bends = false) =>
            Contact(m, r, delta_m, closing_m_s, Math.Max(impact_m_s, Math.Abs(closing_m_s)), area_cm2, objectStiffness_N_m, objectMass_kg, fat_m, bends, out tissueDelta_m);

        /// <summary>
        /// Wie oben, dazu ein Gegenstand mit begrenztem Federweg (<paramref name="objectClearance_m"/>, z. B. Motorhaube bis
        /// zum Motorblock): Ist der Federweg aufgebraucht, wirkt der Gegenstand starr, die Kraft steigt dann mit dem Gewebe.
        /// </summary>
        public static double Force(ImpactModelFile m, RegionContact r, double delta_m, double closing_m_s, double area_cm2,
                                   double objectStiffness_N_m, double objectMass_kg, double fat_m, double objectClearance_m, out double tissueDelta_m, double impact_m_s = -1, bool bends = false)
        {
            double f = Force(m, r, delta_m, closing_m_s, area_cm2, objectStiffness_N_m, objectMass_kg, fat_m, out tissueDelta_m, impact_m_s, bends);
            if (objectClearance_m <= 0 || objectStiffness_N_m <= 0) return f;
            // Weg des Gegenstands = Kraft der Federn / seine Steifigkeit
            double fStop = objectStiffness_N_m * objectClearance_m;
            if (Stiffness(r, tissueDelta_m, area_cm2) * tissueDelta_m <= fStop) return f;
            double fRigid = Force(m, r, delta_m - objectClearance_m, closing_m_s, area_cm2, 0, objectMass_kg, fat_m, out double td, impact_m_s, bends);
            tissueDelta_m = td;
            return Math.Max(fStop, fRigid);
        }

        /// <summary>
        /// Körperteil gegen ein verbeulendes Fahrzeugteil (<see cref="CrushCurve"/>): Gewebe und Teil liegen in Reihe, die Kraft ist auf beiden
        /// Seiten gleich. <paramref name="dent_m"/> ist die bleibende Beule dieses Kontakts und wächst mit.
        /// </summary>
        public static double ForceCrush(ImpactModelFile m, RegionContact r, double delta_m, double closing_m_s, double area_cm2, CrushCurve part,
                                        double fat_m, ref double dent_m, out double tissueDelta_m, double impact_m_s = -1)
        {
            tissueDelta_m = 0;
            if (delta_m <= 0) return 0;
            double v0 = Math.Max(impact_m_s, Math.Abs(closing_m_s)), lo = 0, hi = delta_m, f = 0, damp = 2 * DampingRatio(r.restitution);
            for (int i = 0; i < 24; i++)
            {
                double x = 0.5 * (lo + hi), w = delta_m - x, body = Contact(m, r, w, 0, v0, area_cm2, 0, 0, fat_m, false, out tissueDelta_m), obj = part.Force_N(x, dent_m);
                // Dämpfung nur für den Anteil der Geschwindigkeit, mit dem das Gewebe selbst zusammengedrückt wird
                body = Math.Max(0, body + damp * Math.Sqrt(body / w * r.effectiveMass_kg) * closing_m_s * w / delta_m);
                f = 0.5 * (body + obj);
                if (obj < body) lo = x; else hi = x;
            }
            dent_m = part.Dent_m(0.5 * (lo + hi), f, dent_m);
            return f;
        }

        /// <summary>
        /// Körperteil auf Körperteil: beide Gewebe liegen in Reihe, die Kraft ist auf beiden Seiten gleich. Gesucht ist die Aufteilung
        /// der Eindrückung (und der Schließgeschwindigkeit), bei der das stimmt; das weichere Teil gibt entsprechend mehr nach.
        /// Vorher nahm jede Seite die Hälfte und es zählte nur die Steifigkeit des zuerst gefundenen Teils: Kopf auf Schulter war so hart
        /// wie Schädel auf Schädel (12 kN und 227 g beim Fußgänger, in Unity gemessen).
        /// </summary>
        public static double ForcePair(ImpactModelFile m, RegionContact a, double fatA_m, RegionContact b, double fatB_m,
                                       double delta_m, double closing_m_s, double area_cm2, out double tissueA_m, out double tissueB_m, double impact_m_s = -1)
        {
            double lo = 0, hi = 1, fa = 0, fb = 0;
            tissueA_m = tissueB_m = 0;
            if (delta_m <= 0 && closing_m_s <= 0) return 0;
            double v0 = Math.Max(impact_m_s, Math.Abs(closing_m_s));
            for (int i = 0; i < 16; i++)
            {
                double s = 0.5 * (lo + hi);
                fa = Force(m, a, s * delta_m, s * closing_m_s, area_cm2, 0, b.effectiveMass_kg, fatA_m, out tissueA_m, s * v0);
                fb = Force(m, b, (1 - s) * delta_m, (1 - s) * closing_m_s, area_cm2, 0, a.effectiveMass_kg, fatB_m, out tissueB_m, (1 - s) * v0);
                if (fa < fb) lo = s; else hi = s;
            }
            return 0.5 * (fa + fb);
        }

        public static double BoneThickness(PenetrationRegion rule) => rule != null && rule.boneThickness_m > 0 ? rule.boneThickness_m : 0.01;
        public static string BoneTissue(PenetrationRegion rule) => rule != null && !string.IsNullOrEmpty(rule.boneTissue) ? rule.boneTissue : "knochen";

        /// <summary>
        /// Trifft der Gegenstand einen Arm oder ein Bein nur an einer Stelle, sodass sich der Knochen biegt? Rohr und Kugel immer, ein Quader,
        /// wenn er mit Kante oder Ecke oder mit einer schmalen Seite (unter 15 cm) trifft. Normale wie bei <see cref="GeometricArea"/>.
        /// </summary>
        public static bool Narrow(string shape, double sx, double sy, double sz, double nx, double ny, double nz)
        {
            if (shape == "capsule" || shape == "sphere") return true;
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz), ax = Math.Abs(nx), ay = Math.Abs(ny), az = Math.Abs(nz), top = Math.Max(ax, Math.Max(ay, az));
            if (len < 1e-9 || top < 0.95 * len) return true;   // Kante, Ecke
            double a = top == ax ? sy : sx, b = top == az ? sy : sz;   // Seiten der getroffenen Fläche
            return Math.Min(a, b) < 0.15;
        }

        /// <summary>
        /// Kontaktfläche aus der Geometrie des Gegenstands (cm²), statt einer festen Fläche je Gegenstand.
        /// <paramref name="localNormal"/>: Kontaktnormale im Koordinatensystem des Gegenstands (Längsachse z), Betrag egal.
        /// Kugel und Kapselende: Kugelkappe A = 2πrδ. Quader: Fläche, Kante (Länge × Breite) oder Ecke je nach Lage.
        /// Kapsel quer: Linienkontakt (Länge × Sehne 2√(2rδ)). Die Breite einer Kante wächst mit der Eindrücktiefe (Annahme).
        /// </summary>
        public static double GeometricArea(string shape, double sx, double sy, double sz, double nx, double ny, double nz, double delta_m)
        {
            double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 1e-9) { nx = 0; ny = 0; nz = 1; len = 1; }
            double ax = Math.Abs(nx / len), ay = Math.Abs(ny / len), az = Math.Abs(nz / len);
            double d = Math.Max(0.002, delta_m);
            const double maxLine = 0.15;   // tragende Länge höchstens etwa eine Segmentbreite
            double a;
            switch (shape)
            {
                case "sphere":
                {
                    double r = sx / 2;
                    a = Math.Min(Math.PI * r * r, 2 * Math.PI * r * d);
                    break;
                }
                case "capsule":
                {
                    double r = Math.Max(sx, sy) / 2, h = Math.Max(sz - 2 * r, 0);
                    double chord = 2 * Math.Sqrt(Math.Max(0, 2 * r * d - d * d));
                    if (az < 0.3 && h > 0) a = Math.Min(h, maxLine) * Math.Max(chord, 0.003);
                    else a = Math.Min(Math.PI * r * r, 2 * Math.PI * r * d);
                    break;
                }
                default: // box
                {
                    double w = 0.003 + 2 * d;   // Kante: Breite wächst mit der Eindrückung (Annahme)
                    var dims = new[] { sx, sy, sz }; var al = new[] { ax, ay, az };
                    int iMax = al[0] >= al[1] && al[0] >= al[2] ? 0 : al[1] >= al[2] ? 1 : 2;
                    int iMin = al[0] <= al[1] && al[0] <= al[2] ? 0 : al[1] <= al[2] ? 1 : 2;
                    if (al[iMax] > 0.95)
                    {
                        double f1 = dims[(iMax + 1) % 3], f2 = dims[(iMax + 2) % 3];
                        a = Math.Min(f1, maxLine) * Math.Min(f2, maxLine);       // Fläche
                    }
                    else if (al[iMin] < 0.2) a = Math.Min(dims[iMin], maxLine) * w;   // Kante entlang der Achse iMin
                    else a = w * w;                                                    // Ecke
                    break;
                }
            }
            return Math.Max(0.1, a * 1e4);
        }

        /// <summary>Andruck, ab dem eine Schneide beim Ziehen die Haut durchtrennt (N); 0 = keine Schneide.</summary>
        public static double CutLoad(ImpactModelFile m, SandboxObject o)
        {
            if (m.cutting == null || o == null || !o.HasEdge) return 0;
            return o.edge == "wellen" ? m.cutting.serratedLoad_N : m.cutting.smoothLoad_N;
        }

        /// <summary>Schnitttiefe aus dem größten Andruck über der Schwelle (Annahme: linear, begrenzt).</summary>
        public static double CutDepth(ImpactModelFile m, double peakLoad_N, double threshold_N)
        {
            if (m.cutting == null || peakLoad_N < threshold_N) return 0;
            return Math.Min(m.cutting.maxDepth_m, 0.001 + (peakLoad_N - threshold_N) * m.cutting.depthPerN_m);
        }

        public static double SkinPenetrationForce(ImpactModelFile m, SandboxObject o, bool clothed)
        {
            var s = m.penetration.skin;
            double f = s.intercept_N + s.perTipRadius_um * o.tipRadius_um + s.perTipAngle_deg * o.tipAngle_deg + s.perCuttingAngle_deg * o.cuttingAngle_deg;
            f = Math.Max(s.minimum_N, f);
            return clothed ? f * s.clothingFactor : f;
        }

        public static double TissueResistance(ImpactModelFile m, string tissue) =>
            m.penetration.tissues.FirstOrDefault(t => t.id == tissue)?.resistance_N ?? 25;

        public static PenetrationRegion PenetrationRule(ImpactModelFile m, string region)
        {
            string key = ContactRegion(region);
            return m.penetration.regions.FirstOrDefault(r => r.region == key);
        }

        /// <summary>
        /// Widerstand gegen die Klinge in Tiefe d (nach dem Hautdurchstich): Weichteil bis zur Wand, dort ggf. Knochen
        /// (wenn <paramref name="boneHit"/>), dahinter Organ.
        /// </summary>
        /// <summary>Widerstand mit zusätzlichem Unterhautfett (<paramref name="fatExtra_m"/>): erst Fett, dann die Wand wie beim Bezugs-BMI.</summary>
        public static double ResistanceAt(ImpactModelFile m, string region, double depth_m, bool boneHit, double fatExtra_m)
        {
            if (fatExtra_m > 0 && depth_m < fatExtra_m) return TissueResistance(m, "fett");
            return ResistanceAt(m, region, depth_m - Math.Max(0, fatExtra_m), boneHit);
        }

        public static double ResistanceAt(ImpactModelFile m, string region, double depth_m, bool boneHit)
        {
            var rule = PenetrationRule(m, region);
            double wall = rule != null ? rule.wall_m : 0.03;
            double bone = BoneThickness(rule);
            if (depth_m < wall - bone) return TissueResistance(m, "weichteil");
            if (depth_m < wall && boneHit) return TissueResistance(m, BoneTissue(rule));
            return depth_m < wall ? TissueResistance(m, "weichteil") : TissueResistance(m, "organ");
        }

        // ---------- Verletzungen aus den Aufprallen

        /// <summary>
        /// Direkte Verletzungen: Schädelfraktur (Kraft und Fläche), Röhrenknochen (Biegemoment), Rippen (Kompression nach Kroell),
        /// Stichkanäle (Tiefe hinter der Körperwand). <paramref name="draw"/> liefert Zufallszahlen 0..1 (reproduzierbar).
        /// </summary>
        /// <summary>
        /// Wundort je Stichverletzung aus dem Einstich (Anatomiemodell): Befundtexte des Falls bekommen den berechneten Ort statt des
        /// Beispielorts aus injuries.json (siteTexts), der Grund nennt ihn. Ohne Modell oder Einstich bleibt alles, wie es ist.
        /// </summary>
        public static void AnnotateStabSites(IEnumerable<DirectInjury> direct, Anatomy.AnatomyData anatomy, Func<string, Data.InjuryDefinition> getDef)
        {
            if (direct == null || anatomy == null) return;
            foreach (var d in direct)
            {
                var pen = d.Source;
                if (pen?.ModelPoint == null) continue;
                var entry = Anatomy.StabChannel.SkinEntry(anatomy, pen.ModelPoint, pen.ModelDir);
                var site = Anatomy.WoundSite.Describe(anatomy, entry, pen.Region, pen.Reached);
                if (site == null) continue;
                Data.InjuryDefinition def = null;
                try { def = getDef?.Invoke(d.InjuryId); } catch (KeyNotFoundException) { }
                d.Texts = Data.CaseTexts.Build(def, new Dictionary<string, string> { { "ort", site.Ort }, { "durch", site.Durch }, { "lappen", site.Lappen } });
                if (!d.Reason.Contains("Einstich ")) d.Reason += $", Einstich {site.Ort}";
            }
        }

        /// <summary>
        /// Verletzungen aus Gefäßen, die eine Wunde durchtrennt (Bezeichnungen wie „A. radialis rechts“): Regel nach Gefäßname,
        /// Seite aus der Bezeichnung, Schweregrad = Ruhedurchfluss / Grundrate der Verletzung (<paramref name="baseRate"/>), höchstens 1.
        /// Mehrere Gefäße derselben Verletzung addieren ihren Durchfluss.
        /// </summary>
        public static List<DirectInjury> FromSeveredVessels(ImpactModelFile m, IEnumerable<string> severed, Func<string, double> baseRate)
        {
            var flow = new Dictionary<string, double>(); var why = new Dictionary<string, List<string>>();
            if (m?.woundVessels == null || severed == null) return new List<DirectInjury>();
            foreach (var label in severed.Distinct())
            {
                var rule = m.woundVessels.FirstOrDefault(r => label.StartsWith(r.vessel));
                if (rule == null) continue;
                bool right = label.EndsWith("rechts"), left = label.EndsWith("links");
                string id = right ? rule.injuryRight : left ? rule.injuryLeft : null;
                if (string.IsNullOrEmpty(id)) continue;
                flow[id] = (flow.TryGetValue(id, out var f) ? f : 0) + rule.restFlow_mL_min;
                if (!why.TryGetValue(id, out var l)) why[id] = l = new List<string>();
                l.Add($"{label} ({rule.restFlow_mL_min:0} mL/min in Ruhe)");
            }
            return flow.Select(kv =>
            {
                double b = baseRate(kv.Key);
                return new DirectInjury
                {
                    InjuryId = kv.Key, Probability = 1, Severity = b > 0 ? Math.Min(1, kv.Value / b) : 1,
                    Reason = "in der Wunde durchtrennt (Anatomiemodell): " + string.Join(", ", why[kv.Key]),
                };
            }).ToList();
        }

        public static List<DirectInjury> Evaluate(ImpactModelFile m, IEnumerable<BluntContact> blunt, IEnumerable<PenetrationResult> penetrations, Func<double> draw)
            => Evaluate(m, blunt, penetrations, null, draw);

        public static List<DirectInjury> Evaluate(ImpactModelFile m, IEnumerable<BluntContact> blunt, IEnumerable<PenetrationResult> penetrations,
                                                  IEnumerable<CutResult> cuts, Func<double> draw)
        {
            var result = new List<DirectInjury>();
            PenetrationResult source = null;   // gesetzt, solange ein Stich ausgewertet wird
            Action<string, double, double, string> add = (id, p, sev, why) =>
            {
                if (string.IsNullOrEmpty(id) || p <= 0.005) return;
                var old = result.FirstOrDefault(x => x.InjuryId == id);
                if (old == null) result.Add(new DirectInjury { InjuryId = id, Probability = Math.Min(1, p), Severity = sev, Reason = why, Source = source });
                else
                {
                    old.Probability = 1 - (1 - old.Probability) * (1 - Math.Min(1, p)); old.Severity = Math.Max(old.Severity, sev); old.Reason += "; " + why;
                    if (old.Source == null) old.Source = source;
                }
            };
            foreach (var b in blunt ?? new BluntContact[0])
            {
                string key = ContactRegion(b.Region);
                if (key == "Kopf")
                {
                    double p = SkullFractureProbability(m, b.PeakForce_N, b.Area_cm2);
                    add(m.fractures.skull.injuryId, p, 0.4 + 0.5 * p, $"Kopf {b.PeakForce_N / 1000:0.0} kN auf {b.Area_cm2:0} cm²");
                }
                else if (key == "Thorax")
                {
                    var reg = Region(m, "Thorax");
                    double comp = b.MaxIndentation_m / reg.depth_m, ais = RibAis(m, comp);
                    double p = Math.Max(0, Math.Min(1, (ais - 2) / 2));   // AIS 2 → 0, AIS 4 → 1 (linear, Annahme)
                    add(b.Side > 0 ? m.fractures.ribs.injuryRight : m.fractures.ribs.injuryLeft, p, 0.5 + 0.4 * p, $"Thoraxkompression {comp:P0}");
                }
                else
                {
                    var bone = m.fractures.longBones.FirstOrDefault(x => x.segment == key && b.Segment != null && b.Segment.StartsWith(key));
                    if (bone == null) continue;
                    bool measured = b.Moment_Nm >= 0 && b.Tolerance_Nm > 0;
                    double p = b.Broken ? 1 : !measured ? LongBoneProbability(bone, b.PeakForce_N, b.SegmentLength_m) : b.Moment_Nm > 0 ? Phi((b.Moment_Nm / b.Tolerance_Nm - 1) / bone.cv) : 0;
                    add(b.Side > 0 ? bone.injuryRight : bone.injuryLeft, p, 0.5 + 0.4 * p, b.Broken ? $"{b.Segment} gebrochen bei {b.Tolerance_Nm:0} Nm"
                        : measured ? $"{b.Segment} Biegemoment {b.Moment_Nm:0} von {b.Tolerance_Nm:0} Nm" : $"{b.Segment} {b.PeakForce_N / 1000:0.0} kN quer");
                }
            }
            foreach (var pen in penetrations ?? new PenetrationResult[0])
            {
                source = pen;
                var rule = PenetrationRule(m, pen.Region);
                if (pen.Channel != null)
                {
                    // Mit Anatomiemodell: tiefe Verletzung nur, wenn die Klinge ein Organ oder Gefäß erreicht hat.
                    // Strukturen mit eigener Verletzung (Herz, Niere: penetration.structures) zuerst, unabhängig von der Region;
                    // die übrigen erreichten Strukturen ergeben die Verletzung der Region (Lunge → Hämatopneumothorax usw.).
                    var deep = pen.Reached.Where(Anatomy.StabChannel.IsDeep).ToList();
                    if (deep.Count == 0) continue;
                    double fatX = Math.Max(0, pen.FatExtra_m);
                    string tail = pen.Embedded ? " (Fremdkörper steckt)" : "";
                    var rest = new List<Anatomy.ChannelHit>();
                    foreach (var h in deep)
                    {
                        string key = ContactRegion(pen.Region);
                        var sr = m.penetration?.structures?.FirstOrDefault(r => !string.IsNullOrEmpty(r.pattern) && Regex.IsMatch(h.Name ?? "", r.pattern)
                            && (string.IsNullOrEmpty(r.regions) || r.regions.Split(',').Any(x => x.Trim() == key)));
                        string sid = sr == null ? null : !string.IsNullOrEmpty(sr.injury) ? sr.injury : pen.Side > 0 ? sr.injuryRight : sr.injuryLeft;
                        if (string.IsNullOrEmpty(sid)) { rest.Add(h); continue; }
                        double intoS = pen.Depth_m - fatX - h.Depth_m;
                        add(sid, 1, 0.5 + 0.4 * Math.Min(1, intoS / 0.03), $"Stichkanal {pen.Region} {pen.Depth_m * 100:0} cm tief, erreicht {h.Label}" + tail);
                    }
                    if (rest.Count == 0 || rule == null) continue;
                    if (ContactRegion(pen.Region) == "Arm" && (pen.Segment == null || !pen.Segment.StartsWith("Unterarm"))) continue;
                    string idA = !string.IsNullOrEmpty(rule.deep) ? rule.deep : pen.Side > 0 ? rule.deepRight : rule.deepLeft;
                    if (string.IsNullOrEmpty(idA)) continue;
                    double into = pen.Depth_m - fatX - rest[0].Depth_m;
                    add(idA, 1, 0.5 + 0.4 * Math.Min(1, into / 0.05),
                        $"Stichkanal {pen.Region} {pen.Depth_m * 100:0} cm tief, erreicht {string.Join(", ", rest.Select(h => h.Label).Distinct())}" + tail);
                    continue;
                }
                if (rule == null || pen.Depth_m < rule.wall_m + Math.Max(0, pen.FatExtra_m)) continue;   // in der Wand geblieben (auch: Rippe, dickes Fett)
                if (ContactRegion(pen.Region) == "Arm" && (pen.Segment == null || !pen.Segment.StartsWith("Unterarm"))) continue;
                string id = !string.IsNullOrEmpty(rule.deep) ? rule.deep : pen.Side > 0 ? rule.deepRight : rule.deepLeft;
                double p = draw() < rule.probability ? 1 : 0;
                double extra = Math.Min(1, (pen.Depth_m - rule.wall_m - Math.Max(0, pen.FatExtra_m)) / 0.08);
                add(id, p, 0.5 + 0.4 * extra, $"Stichkanal {pen.Region} {pen.Depth_m * 100:0} cm tief" + (pen.BonePierced ? " durch die Rippe" : "") + (pen.Embedded ? " (Fremdkörper steckt)" : ""));
            }
            source = null;
            foreach (var c in cuts ?? new CutResult[0])
            {
                var rule = m.cutting?.rules?.FirstOrDefault(r => c.Segment != null && c.Segment.StartsWith(r.segmentPrefix));
                if (rule == null || c.Length_m < rule.minLength_m || c.Depth_m < rule.vesselDepth_m) continue;
                string id = c.Side > 0 ? rule.injuryRight : rule.injuryLeft;
                add(id, 1, 0.5 + 0.4 * Math.Min(1, (c.Depth_m - rule.vesselDepth_m) / 0.01), $"Schnitt {c.Segment} {c.Length_m * 100:0} cm lang, ca. {c.Depth_m * 1000:0} mm tief");
            }
            return result;
        }
    }
}

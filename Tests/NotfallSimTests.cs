// Testsuite außerhalb von Unity. Prüft Datenkonsistenz, Mock-Physiologie und Bewertung.
// Ausführen: Tests/run_tests.sh (braucht mono bzw. mcs). Läuft auch in GitHub Actions.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using NotfallSIM.Anatomy;
using NotfallSIM.Core;
using NotfallSIM.Crash;
using NotfallSIM.Data;
using NotfallSIM.Engines;

static class Tests
{
    static string DataRoot;
    static int _passed, _failed;

    static int Main(string[] args)
    {
        DataRoot = args.Length > 0 ? args[0] : "Assets/StreamingAssets/NotfallSIM";

        Run("JSON: alle Dateien lesbar", JsonLoads);
        Run("Szenarien: Verletzungen existieren in der Datenbank", ScenarioInjuriesExist);
        Run("Datenbank: Effekttypen und Maßnahmentypen gültig", TypesValid);
        Run("Bewertung: jedes Kriterium ist im Spiel erreichbar", CriteriaReachable);
        Run("Datenbank: jede Verletzung hat Quelle und Status", SourcesPresent);
        Run("Mock Becken: unbehandelt Klasse III vor 30 min", PelvisUntreated);
        Run("Mock Becken: Gurt + Blut verbessern den Verlauf", PelvisTreatedBetter);
        Run("Mock Spannungspneu: Hypoxie vor Hypotonie, Stillstand 15–30 min", TensionCourse);
        Run("Mock Spannungspneu: Drainage entlastet vollständig", TensionDrain);
        Run("Mock Nadel: Versagerrate ca. 43 %", NeedleFailureRate);
        Run("Bewertung: relatives Zeitziel und Status", AssessmentLogic);
        Run("Mock SHT: luzides Intervall, Anisokorie, Einklemmung 15–30 min", TbiUntreated);
        Run("Mock SHT: frühe Kraniotomie verhindert Einklemmung", TbiEarlySurgery);
        Run("Mock SHT: ungesicherter Atemweg beschleunigt den Verlauf", TbiAirwayMatters);
        Run("Mock: Beatmung verschärft unentlasteten Spannungspneu", VentilationWorsensTension);
        Run("Mock große Gefäße: massiver Hämatothorax, Thorakotomie stillt; Halsblutung und Lagerung", GreatVesselBleeding);
        Run("Mock Perikardtamponade: Druckkurve, Schock ohne Hb-Abfall, Punktion überbrückt, Thorakotomie entlastet", TamponadeCourse);
        Run("Gefäßverletzungen Oberarm und Kniekehle: Rate = Ruhedurchfluss, Tourniquet stoppt, Hochlagern senkt", LimbArteryCourse);
        Run("Zustandsereignisse: Episoden mit Hysterese, Schwellen einmalig", StateWatcherLogic);
        Run("Maßnahmen: Verzögerung nur bei Kraniotomie, nicht negativ", InterventionDelays);
        Run("Realitätsmodus: deutlich weniger Tachykardie als Lehrbuch", RegistryLessTachycardia);
        Run("Base Excess: Grenzen der ATLS-Klassen", BaseExcessClasses);
        Run("Realitätsmodus: Streuung zwischen Patienten, Lehrbuch identisch", RegistryVariability);
        Run("Betablocker: Tachykardie stark gedämpft", BetaBlockerDampens);
        Run("Debriefing: Modusvergleich ab Klasse II", DebriefComparison);
        Run("Bildgebung: jeder Befund gehört zu einem Verfahren", ImagingFindingsCovered);
        Run("Bildgebung: Normalbefund, Verletzungsbefund, Befund nach Therapie", ImagingReportLogic);
        Run("Maßnahmen: Beckengurt und Not-OP haben unterscheidbare Tags", DistinctPelvisTags);
        Run("BGA: Normalwerte beim unverletzten Patienten", BgaBaseline);
        Run("BGA: Hb bleibt bei akuter Blutung gleich, Kristalloide verdünnen, EK hebt", BgaHemoglobin);
        Run("BGA: metabolische Azidose im Schock, Hyperkapnie bei ungeschütztem Atemweg", BgaAcidBase);
        Run("Noradrenalin: hebt den MAD, erhöht aber den Blutverlust", VasopressorTradeOff);
        Run("Polytrauma: präklinischer Blutverlust und akutes SDH bei Ankunft", PolytraumaArrival);
        Run("Körperbau: BMI, Fett, Magergewicht, Blutvolumen, Dosis, Auskühlung, Brustwand und Nadel", BodyCompositionChecks);
        Run("Zustandsereignis: MAD < 80 nur bei schwerem SHT", MapLowTbiState);
        Run("Laparotomie: stillt Milz- und Leberblutung (mehrere Ziele)", MultiTargetControl);
        Run("Generator: gleicher Seed gleiches Szenario, Ausschlussgruppen, nie leer", GeneratorConsistency);
        Run("Generator: Häufigkeiten folgen den Wahrscheinlichkeiten", GeneratorDistribution);
        Run("Generator: gute Versorgung überlebt, keine Versorgung oft nicht", GeneratorPlayable);
        Run("Untersuchung: Normalbefund ohne Verletzung, Verletzungsbefund erst ab Beginn", ExaminationFindings);
        Run("Normalbefunde: jede Region der Datenbank abgedeckt", NormalFindingsComplete);
        Run("Diagnosen: erkannt, übersehen, falscher Verdacht, verworfen", DiagnosisLogic);
        Run("Dynamische Befunde: Spätzeichen, Hypovolämie, nach Drainage und OP", DynamicFindings);
        Run("Dynamische Befunde: Bedingungen gültig, Tags erreichbar", DynamicFindingsValid);
        Run("Differenzialdiagnosen: eindeutige IDs, Argumente gültig, spezifisches Argument bevorzugt", Differentials);
        Run("Anatomie: body.bin vollständig lesbar, Skelett plausibel", AnatomyFileReads);
        Run("Feine Haut: Merkmale, wasserdicht, Lidschluss, Übergabe beim Schnitt", SkinDetailData);
        Run("Offene Wunden: feines Netz am Rand, gezackt bis auf den Knochen, Gewebebrücken, Blutspiegel", OpenWoundMeshes);
        Run("Amputationsstumpf: Querschnitt aus dem Modell, Fläche nach distal, Knochenende mit Rinde und Mark", StumpFromModel);
        Run("Tropfspuren: Fleckgröße nach Laan 2014, Flugbahn mit Luftwiderstand, Landung auf Trage oder Boden", BloodStainPhysics);
        Run("Augen: Lidschluss nach GCS, Pupillen (Einklemmung, Opioid, Stillstand), Lidrand aus dem Modell", EyeSignsState);
        Run("Hals: eigenes Segment zwischen Thorax und Kopf, Gelenke C7/T1 und C0/C1, Halshaut am Hals", NeckSegmentChecks);
        Run("Hand und Fuß: eigene Segmente am Hand- und Sprunggelenk, Massen nach de Leva, Haut und Knochen zugeordnet", HandFootSegmentChecks);
        Run("Nachträgliche Verletzungen: Kriterien und präklinischer Blutverlust für die Rettungszeit", LateInjuryChecks);
        Run("Bänder und Gelenke: Hüftluxation (Rupp), Supinationstrauma, HWS-Distorsion (NIC)", LigamentInjuryChecks);
        Run("Gelenkanschläge: gemessene Steifigkeit jenseits des Bewegungsumfangs (Knie seitlich, Sprunggelenk)", MeasuredJointStopChecks);
        Run("Hals: Pendelprüfung des Hybrid III (49 CFR 572.33)", NeckPendulumChecks);
        Run("Airbag: Gasmodell (Druck, Kraft, Abströmen); NIC nur beim Heckanprall", AirbagGasChecks);
        Run("Trägheit: Schwerpunkt und Trägheitsmomente der Segmente nach de Leva 1996", SegmentInertiaChecks);
        Run("Brustkorb: Gurttempo (Kent 2004) und Pendelstöße (Lobdell 1973) mit einem Parametersatz", ThoraxModelChecks);
        Run("Bandkraft: Kennlinie, Bruchlast je Band mit Quelle, Geometrie um die Epikondylenachse, Kniewinkel nur als Ersatz", LigamentForceChecks);
        Run("Gelenke: Bewegungsumfang mit Quellen, Grenzen ab Neutral-0, passive Momente (Silder 2007, McGill 1994)", JointRangeChecks);
        Run("Gewebe: jedes Anatomieteil zugeordnet, jede Zahl mit Quelle, Werte plausibel", TissueData);
        Run("Biomechanik: HIC und 3-ms-Clip an bekannten Pulsen", BiomechanicsMath);
        Run("Risikokurven: HIC 700/1000, log-logistisch bei x50", RiskCurves);
        Run("Crash: Risikodaten konsistent", RiskDataConsistent);
        Run("Biomechanik: CFC-Filter (SAE J211), Viscous Criterion, Nij", FiltersAndCriteria);
        Run("Kalibrierung: Faktoren aus Referenz, begrenzt, angewandt", CalibrationLogic);
        Run("Organmodell: Versagensdehnung je Dehnrate, Seite, Kontrollfälle Viano/Hardy, Daten konsistent", OrganModel);
        Run("Crash: harter Aufprall verletzt, leichter nicht, Seite bestimmt Milz/Leber", CrashScenario);
        Run("Muskeltonus: Daten mit Quellen, Aktivierung je Zustand, Kniemoment plausibel", MuscleToneData);
        Run("Blutungsphysik: Bauchdruck nach Malbrain, Gerinnsel unter 64 mmHg, Nachblutung nach Volumen, Tamponade", BleedingPhysics);
        Run("Lagerung und Hydrostatik: Höhe über dem Herzen, Druck −78 mmHg/m, venöse Blutung steht hochgelagert, Autotransfusion", PositioningPhysics);
        Run("Haut: Daten mit Quellen, Blässe/Schweiß nach Schockklasse, Zyanose aus Desoxy-Hb (Anämie maskiert)", SkinData);
        Run("Crash-Zeichen: Prellung/Platzwunde/Schürfung nach Schwellen, Ort an der Haut, Gurtmarken", CrashMarksData);
        Run("Hautschäden im Shader: Formen auf der Haut, Gurtband, Schürfspur, Doppelstriemen, keine Gegenseite", SkinDamageChecks);
        Run("Körpervielfalt: Altersstufen, Referenzmaße, Vitalnormen, Hypotonie, Blutvolumen, APLS-Gewicht, Verletzungsgrenzen", BodyVariantChecks);
        Run("Frakturen: Knochen an der Bruchfläche geteilt, Enden geschlossen, Fehlstellung je Bruch", BoneFractureChecks);
        Run("Verletzungszeichen: Ort an der Haut, Region, Befund, Schwellungsvolumen, Amputation, Blutlache", InjuryVisualsData);
        Run("Temperatur: kaltes EK kühlt, Wärmer verhindert das, Auskühlung entkleidet und in Narkose, Wärmeerhalt", TemperaturePhysics);
        Run("Gerinnung: Verdünnung durch Kristalloid, FFP und Fibrinogen, Hyperfibrinolyse ohne TXA, Kälte/Azidose/Calcium", CoagulationPhysics);
        Run("Medikamente: Propofol im Schock, Fentanyl-Atemdepression nur spontan atmend, Ketamin, Calcium", DrugEffects);
        Run("Maßnahmen: Kontraindikationen gültig, Gerinnungslabor, Medikamente bekannt", NewInterventionData);
        Run("Dosierung: Angaben gültig, Wirkung skaliert, Überdosis, Perfusor verstellen und stoppen", Dosing);
        Run("Patientenmonitor: NIBP-Zyklus, Fehlmessung, Alarme mit Prioritäten, Pulsoxymetrie ohne Signal", PatientMonitorChecks);
        Run("Coach: Tipp nach xABCDE ohne Spoiler, spezifische Maßnahme erst nach Befund, Strategie vollständig", CoachChecks);
        Run("Aufprallmodell: Kontakt gegen Versuche (Faust, Thoraxpendel), Frakturschwellen, Durchstich, Stichkanal → Verletzung", ImpactModelChecks);
        Run("Knochen geben nach: Stauchgesetz von Wirbeln und Rückfuß, Biegebruch, Teilung nach de Leva, Verknüpfung", BoneModelChecks);
        Run("Fahrzeugmodelle: Seitenaufprall mit Türeindrückung, Frontpuls, nachgiebige Fußgängerfront (Kopftest)", VehicleModelChecks);
        Run("MANV: Vorsichtung nach mSTaRT aus den Befunden beim Eintreffen", TriageChecks);
        Run("Rettung: eingeklemmt/eingeschlossen aus der Verformung am Sitz, Rettungsart und Zeit bis zum Schockraum", RescueChecks);
        Run("Fahrzeugmodelle aus Code: Flächen nach außen, Knautschen, Seitendelle, Gabel", VehicleShapeChecks);
        Run("Scheiben: Flächen je Scheibe, Bruchkriterien, Rissbild, Wölbung, Glassplitter-Zeichen", GlassChecks);
        Run("Sichtbare Frakturen: Zuordnung, Reihenfolge, Hautübergang, Knick über die Zeit", FractureChecks);
        Run("Verformbares Fahrzeug (Punkte und Balken): Fließen, Energie, Kennlinie, Zelle, versetzter Anprall, Haut", SoftBodyChecks);
        Run("Zielen auf die Haut (Strahl gegen Dreiecksnetz)", MeshPickChecks);
        Run("Stichkanal: getroffene Strukturen aus dem Anatomiemodell", StabChannelChecks);
        Run("Wundort aus dem Einstich: Zwischenrippenraum, Orientierungslinie, Bauchregion, Oberschenkel", WoundSiteChecks);
        Run("Hautschnitt: Haut geöffnet, Ränder klaffen, Wundwände mit Schichten", SkinCutChecks);
        Run("Tiefer Schnitt: Muskeln aus dem Modell, Retraktion quer zur Faser, Grund am Knochen", MuscleCutChecks);
        Run("Haut reißt: Platzwunde über Knochen (stumpf/Kante), Stichspalt, Spaltlinien", SkinTearChecks);
        Run("OP-Zugänge: Laparotomie und Clamshell-Thorakotomie, durchtrennte Gefäße", IncisionChecks);
        Run("Kugelgelenk: Zerlegung in Beugung und Kippen wie in PhysX, ohne Sprung bei gehobenem Arm", SwingTwistChecks);
        Run("Gelenkanschläge: Winkel aus der Drehung, Überschreitung, Überstreckung; Risiko Knie/Schulter", JointStopChecks);
        Run("Verformbares Fahrzeug in allen Modi: Dellen aus dem Knautschweg (Seite, Front, Haube), Seitenaufprall zweier Gerüste", SoftImpactChecks);
        Run("Motorrad: Gabel, Nicken über das Vorderrad, PKW-Delle in Reihe; ISO-13232-Konfigurationen", MotorcycleChecks);
        Run("Verkehrsunfall: Fahrdynamik, Bremsen, Ausweichen, Fahrzeug-Kollision mit Kennlinien (TrafficSim)", TrafficChecks);

        Console.WriteLine($"\n{_passed} bestanden, {_failed} fehlgeschlagen");
        return _failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------ Daten

    static T Load<T>(string relPath)
    {
        var ser = new DataContractJsonSerializer(typeof(T));
        using (var s = new MemoryStream(Encoding.UTF8.GetBytes(File.ReadAllText(Path.Combine(DataRoot, relPath)))))
            return (T)ser.ReadObject(s);
    }

    static InjuryDatabaseFile Injuries => Load<InjuryDatabaseFile>("injuries.json");
    static InterventionDatabaseFile Interventions => Load<InterventionDatabaseFile>("interventions.json");
    static ImagingDatabaseFile Imaging => Load<ImagingDatabaseFile>("imaging.json");
    static MechanismDatabaseFile Mechanisms => Load<MechanismDatabaseFile>("mechanisms.json");
    static IEnumerable<ScenarioDefinition> Scenarios =>
        Directory.GetFiles(Path.Combine(DataRoot, "scenarios"), "*.json")
                 .Select(f => Load<ScenarioDefinition>(Path.Combine("scenarios", Path.GetFileName(f))));

    static void JsonLoads()
    {
        Check(Injuries.injuries.Length > 0, "keine Verletzungen");
        Check(Interventions.interventions.Length > 0, "keine Maßnahmen");
        Check(Scenarios.Any(), "keine Szenarien");
    }

    static void ScenarioInjuriesExist()
    {
        var ids = new HashSet<string>(Injuries.injuries.Select(i => i.id));
        foreach (var s in Scenarios)
            foreach (var si in s.injuries)
                Check(ids.Contains(si.injuryId), $"{s.id}: unbekannte Verletzung {si.injuryId}");
    }

    static void TypesValid()
    {
        foreach (var inj in Injuries.injuries)
            foreach (var e in inj.effects)
                Check(Enum.TryParse(e.effectType, out InjuryEffectType _), $"{inj.id}: Effekttyp {e.effectType}");
        foreach (var iv in Interventions.interventions)
            Check(iv.ToEvent() != null, $"{iv.id}: Maßnahmentyp {iv.type}");
        var ids = Interventions.interventions.Select(i => i.id).ToList();
        Check(ids.Count == ids.Distinct().Count(), "doppelte Maßnahmen-IDs");
    }

    /// <summary>Jeder Tag eines Kriteriums muss von einer Maßnahme, Untersuchung oder Verletzung erzeugt werden können.</summary>
    static void CriteriaReachable()
    {
        var possible = new HashSet<string>();
        foreach (var iv in Interventions.interventions)
        {
            var ev = iv.ToEvent();
            possible.Add($"intervention:{ev.Type}:{ev.TargetCompartment ?? ev.Compound ?? ""}:{ev.Id}");
            possible.Add("effect:" + ev.Type);
        }
        foreach (var inj in Injuries.injuries)
        {
            possible.Add("injury:" + inj.id);
            possible.Add("exam:" + inj.region);
        }
        foreach (var st in StateTags.All) possible.Add(st);
        foreach (var m in Imaging.modalities) { possible.Add("imaging:" + m.id); possible.Add("result:Imaging:" + m.id); }
        possible.Add("warning:unstable-transport");
        foreach (var iv in Interventions.interventions)
            if (iv.contraindicatedBy != null && iv.contraindicatedBy.Length > 0) possible.Add("warning:contraindicated:" + iv.id);
        var lists = Scenarios.Select(x => new { id = x.id, crit = x.assessment ?? new AssessmentCriterion[0] })
            .Concat(Injuries.injuries.Select(x => new { id = "injury/" + x.id, crit = x.criteria ?? new AssessmentCriterion[0] }))
            .Concat(new[] { new { id = "mechanisms/base", crit = Mechanisms.baseCriteria } });
        foreach (var s in lists)
            foreach (var c in s.crit)
            {
                Check(c.type == "deadline" || c.type == "maxCount", $"{s.id}/{c.id}: Typ {c.type}");
                Check(c.tags.Any(t => possible.Any(p => p.StartsWith(t, StringComparison.Ordinal))),
                      $"{s.id}/{c.id}: kein erreichbarer Tag ({string.Join(", ", c.tags)})");
                if (!string.IsNullOrEmpty(c.relativeTo))
                    Check(possible.Any(p => p.StartsWith(c.relativeTo, StringComparison.Ordinal)),
                          $"{s.id}/{c.id}: relativeTo {c.relativeTo} nie erzeugt");
            }
    }

    static void SourcesPresent()
    {
        foreach (var inj in Injuries.injuries)
        {
            Check(inj.sources != null && inj.sources.Length > 0, $"{inj.id}: keine Quelle");
            Check(new[] { "draft", "reviewed", "validated" }.Contains(inj.evidenceStatus), $"{inj.id}: Status {inj.evidenceStatus}");
        }
    }

    // ------------------------------------------------------------ Mock

    static InjuryEvent Bleed(string cmpt, double sev, double rate, double max) => new InjuryEvent
    { Effect = InjuryEffectType.Hemorrhage, Compartment = cmpt, Severity = sev, BaseRate_mL_min = rate, MaxTotalLoss_mL = max };

    static InjuryEvent Tension(double sev) => new InjuryEvent
    { Effect = InjuryEffectType.TensionPneumothorax, Compartment = "LeftLung", Severity = sev, ProgressionRate_per_min = 0.06 };

    static MockPhysiologyEngine PelvisPatient()
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 80 });
        e.ApplyInjury(Bleed("Pelvis", 0.8, 150, 3000));
        e.ApplyInjury(Bleed("RightThigh", 0.6, 20, 1000));
        return e;
    }

    static void Advance(IPhysiologyEngine e, double seconds) { for (double t = 0; t < seconds; t += 0.1) e.Advance(0.1); }

    static void PelvisUntreated()
    {
        var e = PelvisPatient();
        Advance(e, 30 * 60);
        Check(e.Current.BloodLossFraction >= 0.30, $"Verlust nach 30 min nur {e.Current.BloodLossFraction:P0}");
    }

    static void PelvisTreatedBetter()
    {
        var untreated = PelvisPatient(); Advance(untreated, 30 * 60);
        var treated = PelvisPatient();
        Advance(treated, 180);
        treated.ApplyIntervention(new InterventionEvent { Type = InterventionType.HemorrhageControl, TargetCompartment = "Pelvis", RateMultiplier = 0.5 });
        Advance(treated, 120);
        treated.ApplyIntervention(new InterventionEvent { Type = InterventionType.FluidInfusion, Compound = "Blood", Volume_mL = 600, Rate_mL_min = 50 });
        Advance(treated, 30 * 60 - 300);
        Check(treated.Current.BloodLossFraction < untreated.Current.BloodLossFraction - 0.1,
              $"behandelt {treated.Current.BloodLossFraction:P0} vs. unbehandelt {untreated.Current.BloodLossFraction:P0}");
        Check(treated.Current.SystolicBP_mmHg > untreated.Current.SystolicBP_mmHg, "Blutdruck nicht besser");
    }

    static void TensionCourse()
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 85 });
        e.ApplyInjury(Tension(0.8));
        double? hypoxia = null, hypotension = null, arrest = null;
        for (double t = 0; t < 40 * 60 && arrest == null; t += 0.1)
        {
            e.Advance(0.1);
            var v = e.Current;
            if (v.CardiacArrest) arrest = v.SimTime_s;
            else
            {
                if (hypoxia == null && v.SpO2_percent < 90) hypoxia = v.SimTime_s;
                if (hypotension == null && v.SystolicBP_mmHg < 90) hypotension = v.SimTime_s;
            }
        }
        Check(hypoxia != null && hypotension != null && hypoxia < hypotension, $"Hypoxie {hypoxia}s, Hypotonie {hypotension}s");
        Check(arrest != null && arrest > 15 * 60 && arrest < 30 * 60, $"Stillstand bei {arrest}s");
    }

    static void LimbArteryCourse()
    {
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var tq = Interventions.interventions.First(i => i.id == "tourniquet");
        foreach (var id in new[] { "schnittverletzung_oberarm_rechts", "schnittverletzung_oberarm_links", "gefaessverletzung_kniekehle_rechts", "gefaessverletzung_kniekehle_links" })
        {
            Check(defs.ContainsKey(id), id + " in der Datenbank");
            var eff = defs[id].effects.First(x => x.effectType == "Hemorrhage");
            Check(tq.target.Split(',').Contains(eff.compartment), id + ": Tourniquet wirkt auf " + eff.compartment);
            Func<MockPhysiologyEngine> make = () =>
            {
                var e = new MockPhysiologyEngine(1);
                e.Initialize(new PatientProfile { weight_kg = 80 });
                e.ApplyInjury(new InjuryEvent { InjuryId = id, Effect = InjuryEffectType.Hemorrhage, Compartment = eff.compartment, Severity = 1, BaseRate_mL_min = eff.baseRate_mL_min, Lesion = eff.lesion });
                return e;
            };
            var a = make();
            Advance(a, 120);
            double first = a.InjuryBloodLoss_mL(id);
            a.ApplyIntervention(tq.ToEvent());
            Advance(a, 300);
            double after = a.InjuryBloodLoss_mL(id) - first;
            Console.WriteLine($"        {id}: {first:0} mL in 2 min (Grundrate {eff.baseRate_mL_min:0} mL/min), nach Tourniquet +{after:0.0} mL in 5 min");
            Check(first > 1.6 * eff.baseRate_mL_min && first < 2.4 * eff.baseRate_mL_min, id + ": Blutung in der Größenordnung des Ruhedurchflusses");
            Check(after < 1, id + ": Tourniquet stoppt die Blutung");
        }
        // Lagerung: Arm hoch senkt die Blutung am linken Oberarm (hydrostatisch)
        var flat = new MockPhysiologyEngine(1); flat.Initialize(new PatientProfile { weight_kg = 80 });
        var up = new MockPhysiologyEngine(1); up.Initialize(new PatientProfile { weight_kg = 80 });
        foreach (var e in new[] { flat, up })
            e.ApplyInjury(new InjuryEvent { InjuryId = "x", Effect = InjuryEffectType.Hemorrhage, Compartment = "LeftUpperArmArtery", Severity = 1, BaseRate_mL_min = 75, Lesion = "partial" });
        up.ApplyIntervention(Interventions.interventions.First(i => i.id == "lagerung_arm_li_hoch").ToEvent());
        Advance(flat, 120); Advance(up, 120);
        Check(up.InjuryBloodLoss_mL("x") < flat.InjuryBloodLoss_mL("x"), $"Arm hoch: {up.InjuryBloodLoss_mL("x"):0} statt {flat.InjuryBloodLoss_mL("x"):0} mL");
    }

    static void TamponadeCourse()
    {
        Check(Math.Abs(MockPhysiologyEngine.PericardialPressure_mmHg(150) - 22.4) < 0.5 && MockPhysiologyEngine.PericardialPressure_mmHg(50) < 5,
              $"Perikarddruck 50/150 mL: {MockPhysiologyEngine.PericardialPressure_mmHg(50):0.0}/{MockPhysiologyEngine.PericardialPressure_mmHg(150):0.0} mmHg");
        Func<MockPhysiologyEngine> make = () =>
        {
            var e = new MockPhysiologyEngine(1);
            e.Initialize(new PatientProfile { weight_kg = 80 });
            e.ApplyInjury(new InjuryEvent { InjuryId = "stichverletzung_herz", Effect = InjuryEffectType.Hemorrhage, Compartment = "Pericardium", Severity = 0.7, BaseRate_mL_min = 20, Lesion = "partial" });
            return e;
        };
        var u = make();
        double? shock = null, arrest = null; double hbAtShock = 0, spo2AtShock = 0;
        for (double t = 0; t < 40 * 60 && arrest == null; t += 1)
        {
            u.Advance(1);
            if (u.Current.CardiacArrest) arrest = t;
            else if (shock == null && u.Current.SystolicBP_mmHg < 90) { shock = t; hbAtShock = u.Current.Hb; spo2AtShock = u.Current.SpO2_percent; }
        }
        Check(shock != null && arrest != null && arrest > 8 * 60 && arrest < 20 * 60 && arrest - shock > 120,
              $"unbehandelt: Hypotonie {shock / 60:0.0} min, Stillstand {arrest / 60:0.0} min");
        Check(hbAtShock > 13.5 && spo2AtShock >= 93, $"obstruktiver Schock: Hb {hbAtShock:0.0}, SpO2 {spo2AtShock:0} bei Hypotonie");
        Check(u.InjuryLevel("stichverletzung_herz") >= 1, "Level der Verletzung = Tamponadegrad (für Befunde)");

        var p = make();
        Advance(p, 9 * 60);
        double before = p.TamponadeLevel;
        p.ApplyIntervention(new InterventionEvent { Type = InterventionType.Pericardiocentesis, TargetCompartment = "Pericardium", SuccessProbability = 1 });
        Check(p.TamponadeLevel < 0.2 * before && p.Current.SystolicBP_mmHg > 110, $"Punktion: Grad {before:0.00} → {p.TamponadeLevel:0.00}, RR {p.Current.SystolicBP_mmHg:0}");
        Advance(p, 6 * 60);
        Check(p.TamponadeLevel > 0.3, $"Blutung läuft weiter: nach 6 min erneut Grad {p.TamponadeLevel:0.00}");

        var th = make();
        Advance(th, 9 * 60);
        th.ApplyIntervention(new InterventionEvent { Type = InterventionType.Thoracotomy, TargetCompartment = "Pericardium", RateMultiplier = 0.05 });
        Advance(th, 30 * 60);
        Check(th.TamponadeLevel == 0 && !th.Current.CardiacArrest && th.Current.SystolicBP_mmHg > 110, $"Thorakotomie: Grad {th.TamponadeLevel:0.00}, RR {th.Current.SystolicBP_mmHg:0}");
        // Stillstand durch die Tamponade: Reanimationsthorakotomie kann den Kreislauf wiederherstellen (50 %)
        int rosc = 0;
        for (int seed = 1; seed <= 40; seed++)
        {
            var r = new MockPhysiologyEngine(seed);
            r.Initialize(new PatientProfile { weight_kg = 80 });
            r.ApplyInjury(new InjuryEvent { InjuryId = "stichverletzung_herz", Effect = InjuryEffectType.Hemorrhage, Compartment = "Pericardium", Severity = 0.9, BaseRate_mL_min = 20, Lesion = "partial" });
            for (int k = 0; k < 40 * 60 && !r.Current.CardiacArrest; k++) r.Advance(1);
            if (seed == 1) Check(r.ArrestFromTamponade, "Stillstand durch die Tamponade erkannt");
            r.ApplyIntervention(new InterventionEvent { Type = InterventionType.Thoracotomy, TargetCompartment = "Pericardium", RateMultiplier = 0.05 });
            if (!r.Current.CardiacArrest) { rosc++; r.Advance(600); Check(!r.Current.CardiacArrest && r.Current.SystolicBP_mmHg > 90, $"nach ROSC stabil: RR {r.Current.SystolicBP_mmHg:0}"); }
        }
        Check(rosc > 10 && rosc < 30, $"ROSC nach Reanimationsthorakotomie: {rosc}/40");
        var bled = new MockPhysiologyEngine(1); bled.Initialize(new PatientProfile());
        bled.ApplyInjury(Bleed("Pelvis", 1, 400, 0));
        for (int k = 0; k < 60 * 60 && !bled.Current.CardiacArrest; k++) bled.Advance(1);
        Check(bled.Current.CardiacArrest && !bled.ArrestFromTamponade, "Verblutung ist kein Tamponade-Stillstand");
    }

    static void GreatVesselBleeding()
    {
        // Massiver Hämatothorax aus einem großen Gefäß: ohne Thorakotomie Stillstand, mit Thorakotomie nach 5 min gestillt
        Func<MockPhysiologyEngine> make = () =>
        {
            var e = new MockPhysiologyEngine(1);
            e.Initialize(new PatientProfile { weight_kg = 80 });
            e.ApplyInjury(new InjuryEvent { InjuryId = "g", Effect = InjuryEffectType.Hemorrhage, Compartment = "LeftChestVessel", Severity = 0.6, BaseRate_mL_min = 300, MaxTotalLoss_mL = 4500, Lesion = "partial" });
            e.ApplyInjury(new InjuryEvent { InjuryId = "l", Effect = InjuryEffectType.Hemorrhage, Compartment = "LeftChest", Severity = 0.6, BaseRate_mL_min = 35, MaxTotalLoss_mL = 2500, Lesion = "parenchymal" });
            return e;
        };
        var u = make(); Advance(u, 30 * 60);
        var t = make(); Advance(t, 4 * 60);
        t.ApplyIntervention(new InterventionEvent { Type = InterventionType.Thoracotomy, TargetCompartment = "Pericardium,LeftChestVessel,RightChestVessel,LeftChest,RightChest", RateMultiplier = 0.05 });
        double lost4 = t.InjuryBloodLoss_mL("g");
        Advance(t, 10 * 60);
        Check(u.Current.CardiacArrest, $"unbehandelt nach 30 min: Stillstand ({u.InjuryBloodLoss_mL("g"):0} mL)");
        Check(lost4 > 500 && t.InjuryBloodLoss_mL("g") - lost4 < 150 && t.InjuryBloodLoss_mL("l") > 0, $"Thorakotomie: {lost4:0} mL bis dahin, danach {t.InjuryBloodLoss_mL("g") - lost4:0} mL");
        // Halsblutung nach außen: kein Gegendruck, Oberkörperhochlage senkt den Druck an der Wunde
        var flat = new MockPhysiologyEngine(1); flat.Initialize(new PatientProfile());
        var up = new MockPhysiologyEngine(1); up.Initialize(new PatientProfile());
        up.ApplyIntervention(new InterventionEvent { Type = InterventionType.Positioning, TargetCompartment = "oberkoerper_30" });
        Check(up.SiteHeight_m("RightNeck") > 0.1 && flat.SiteHeight_m("RightNeck") == 0, $"Hals über dem Herzen bei 30°: {up.SiteHeight_m("RightNeck"):0.00} m");
    }

    static void TensionDrain()
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile());
        e.ApplyInjury(Tension(0.8));
        Advance(e, 600);
        Check(e.Current.SpO2_percent < 90, "vor Drainage keine Hypoxie");
        e.ApplyIntervention(new InterventionEvent { Type = InterventionType.ChestDrain, TargetCompartment = "LeftLung" });
        Advance(e, 600);
        Check(e.Current.SpO2_percent >= 96 && !e.Current.CardiacArrest, $"nach Drainage SpO2 {e.Current.SpO2_percent:F0}");
    }

    static void NeedleFailureRate()
    {
        int fails = 0, n = 2000;
        for (int seed = 0; seed < n; seed++)
        {
            var e = new MockPhysiologyEngine(seed);
            e.Initialize(new PatientProfile { weight_kg = 85, height_cm = 180 });   // BMI 26 wie im Mittel der Metaanalyse
            e.ApplyInjury(Tension(1));
            e.Advance(300);
            e.ApplyIntervention(new InterventionEvent { Type = InterventionType.NeedleDecompression, TargetCompartment = "LeftLung", SuccessProbability = 0.71 });
            e.Advance(0.1);
            if (e.Current.SpO2_percent < 90) fails++;
        }
        double rate = fails / (double)n;
        Check(Math.Abs(rate - 0.43) < 0.04, $"Versagerrate {rate:P1}");
    }

    // ------------------------------------------------------------ Bewertung

    static void AssessmentLogic()
    {
        var criteria = new[]
        {
            new AssessmentCriterion { id = "a", type = "deadline", tags = new[] { "intervention:ChestDrain" }, limit = 300, relativeTo = "injury:tp" },
            new AssessmentCriterion { id = "b", type = "deadline", tags = new[] { "exam:Thorax" }, limit = 60 },
            new AssessmentCriterion { id = "c", type = "maxCount", tags = new[] { "intervention:FluidInfusion:BalancedCrystalloid" }, limit = 2 },
            new AssessmentCriterion { id = "d", type = "deadline", tags = new[] { "x" }, limit = 10, relativeTo = "injury:nie" },
            new AssessmentCriterion { id = "e", type = "deadline", tags = new[] { "exam:Thorax" }, limit = 60, relativeTo = "injury:tp", onlyAfterReference = true },
            new AssessmentCriterion { id = "f", type = "deadline", tags = new[] { "exam:Thorax" }, limit = 60, relativeTo = "injury:tp" },
        };
        var events = new List<LogEntry>
        {
            new LogEntry { Time_s = 100, Tag = "injury:tp" },
            new LogEntry { Time_s = 50, Tag = "exam:Thorax" },
            new LogEntry { Time_s = 200, Tag = "exam:Thorax" },
            new LogEntry { Time_s = 350, Tag = "intervention:ChestDrain:LeftLung" },
            new LogEntry { Time_s = 10, Tag = "intervention:FluidInfusion:BalancedCrystalloid" },
            new LogEntry { Time_s = 20, Tag = "intervention:FluidInfusion:BalancedCrystalloid" },
            new LogEntry { Time_s = 30, Tag = "intervention:FluidInfusion:BalancedCrystalloid" },
        };
        var r = Assessment.Evaluate(criteria, events).ToDictionary(x => x.Criterion.id);
        Check(r["a"].Outcome == CriterionOutcome.Met && r["a"].Deadline_s == 400, $"a: {r["a"].Outcome}, Ziel {r["a"].Deadline_s}");
        Check(r["b"].Outcome == CriterionOutcome.Met, $"b: {r["b"].Outcome}");
        Check(r["e"].Outcome == CriterionOutcome.Late && r["e"].Time_s == 200, $"e: {r["e"].Outcome} bei {r["e"].Time_s}");
        Check(r["f"].Outcome == CriterionOutcome.Met && r["f"].Time_s == 50, $"f: {r["f"].Outcome} bei {r["f"].Time_s}");
        Check(r["c"].Outcome == CriterionOutcome.Exceeded && r["c"].Count == 3, $"c: {r["c"].Outcome}");
        Check(r["d"].Outcome == CriterionOutcome.NotApplicable, $"d: {r["d"].Outcome}");
    }

    // ------------------------------------------------------------ SHT und Zustände

    static InjuryEvent Tbi(double sev) => new InjuryEvent
    { Effect = InjuryEffectType.TraumaticBrainInjury, Compartment = "Brain", Severity = sev, ProgressionRate_per_min = 0.05 };

    static MockPhysiologyEngine TbiPatient()
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 78 });
        e.ApplyInjury(Tbi(0.9));
        return e;
    }

    /// <summary>Simuliert bis zum Stillstand oder Zeitende; optional Intubation automatisch bei GCS ≤ 8.</summary>
    static double? RunUntilArrest(MockPhysiologyEngine e, double maxSeconds, bool intubateAtGcs8 = false)
    {
        bool done = false;
        for (double t = 0; t < maxSeconds; t += 0.1)
        {
            e.Advance(0.1);
            if (intubateAtGcs8 && !done && e.Current.GCS <= 8)
            {
                e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Intubation });
                done = true;
            }
            if (e.Current.CardiacArrest) return e.Current.SimTime_s;
        }
        return null;
    }

    static void TbiUntreated()
    {
        var e = TbiPatient();
        Advance(e, 300);
        Check(e.Current.GCS >= 14, $"GCS nach 5 min {e.Current.GCS}");
        bool anisoBeforeArrest = false;
        double? arrest = null;
        for (double t = 0; t < 40 * 60; t += 0.1)
        {
            e.Advance(0.1);
            if (e.Current.CardiacArrest) { arrest = e.Current.SimTime_s; break; }
            if (e.Current.Anisocoria) anisoBeforeArrest = true;
        }
        Check(anisoBeforeArrest, "keine Anisokorie vor der Einklemmung");
        Check(arrest != null && arrest > 15 * 60 && arrest < 30 * 60, $"Einklemmung bei {arrest}s");
    }

    static void TbiEarlySurgery()
    {
        var e = TbiPatient();
        e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Oxygen });
        Advance(e, 13 * 60); // Anordnung nach 3 min + 10 min Verzögerung
        e.ApplyIntervention(new InterventionEvent { Type = InterventionType.NeurosurgicalDecompression });
        var arrest = RunUntilArrest(e, 40 * 60, intubateAtGcs8: true);
        Check(arrest == null, $"trotz Kraniotomie Stillstand bei {arrest}s");
        Check(e.Current.GCS >= 9, $"GCS nach OP {e.Current.GCS}");
    }

    static void TbiAirwayMatters()
    {
        var without = RunUntilArrest(TbiPatient(), 60 * 60);
        var with = RunUntilArrest(TbiPatient(), 60 * 60, intubateAtGcs8: true);
        Check(without != null && with != null && without < with - 60,
              $"ohne Atemwegssicherung {without}s, mit {with}s");
    }

    static void VentilationWorsensTension()
    {
        Func<bool, MockPhysiologyEngine> Make = intubate =>
        {
            var e = new MockPhysiologyEngine(1);
            e.Initialize(new PatientProfile());
            e.ApplyInjury(Tension(0.8));
            if (intubate) e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Intubation });
            return e;
        };
        var spont = RunUntilArrest(Make(false), 60 * 60);
        var vent = RunUntilArrest(Make(true), 60 * 60);
        Check(spont != null && vent != null && vent < spont / 2, $"spontan {spont}s, beatmet {vent}s");
    }

    static void StateWatcherLogic()
    {
        var w = new StateWatcher();
        var tags = new List<string>();
        Action<double, double, double, bool> Step = (sbp, spo2, gcs, aniso) =>
            tags.AddRange(w.Check(new VitalSigns { SystolicBP_mmHg = sbp, SpO2_percent = spo2, GCS = gcs, Anisocoria = aniso }).Select(x => x.tag));
        Step(120, 97, 15, false);
        Step(85, 97, 15, false);    // Hypotonie 1
        Step(92, 97, 15, false);    // noch keine Erholung (Hysterese)
        Step(80, 97, 13, false);    // keine neue Episode, aber GCS <= 13
        Step(100, 97, 12, false);   // erholt
        Step(85, 88, 8, true);      // Hypotonie 2, Hypoxie, GCS 8, Anisokorie
        Step(85, 88, 7, true);
        Check(tags.Count(t => t == StateTags.Hypotension) == 2, "Hypotonie-Episoden: " + tags.Count(t => t == StateTags.Hypotension));
        Check(tags.Count(t => t == StateTags.Hypoxia) == 1, "Hypoxie-Episoden");
        Check(tags.Count(t => t == StateTags.GcsDrop) == 1 && tags.Count(t => t == StateTags.Gcs8) == 1, "GCS-Schwellen");
        Check(tags.Count(t => t == StateTags.Anisocoria) == 1, "Anisokorie");
    }

    static void InterventionDelays()
    {
        foreach (var iv in Interventions.interventions)
        {
            Check(iv.effectDelay_s >= 0, $"{iv.id}: negative Verzögerung");
            if (iv.type == "NeurosurgicalDecompression") Check(iv.effectDelay_s > 0, "Kraniotomie ohne Verzögerung");
        }
    }

    // ------------------------------------------------------------ Realitätsmodus

    static MockPhysiologyEngine Bleeding(PhysiologyMode mode, int seed, bool betaBlocker = false)
    {
        var e = new MockPhysiologyEngine(seed, mode);
        e.Initialize(new PatientProfile { weight_kg = 80, age = 40, betaBlocker = betaBlocker });
        e.ApplyInjury(Bleed("Pelvis", 1.0, 150, 0));
        return e;
    }

    static VitalSigns AtLoss(MockPhysiologyEngine e, double loss)
    {
        while (e.Current.BloodLossFraction < loss && !e.Current.CardiacArrest) e.Advance(0.5);
        return e.Current;
    }

    static void RegistryLessTachycardia()
    {
        var tb = AtLoss(Bleeding(PhysiologyMode.Textbook, 1), 0.35);
        double mean = Enumerable.Range(0, 50).Select(s => AtLoss(Bleeding(PhysiologyMode.Registry, s), 0.35).HeartRate_bpm).Average();
        Check(tb.HeartRate_bpm - mean > 25, $"Lehrbuch HF {tb.HeartRate_bpm:F0}, Register Ø {mean:F0}");
        Check(mean < 100, $"Register Ø HF {mean:F0} bei 35 % Verlust");
    }

    static void BaseExcessClasses()
    {
        Func<double, double> be = f => ShockTables.Interp(f, ShockTables.BaseExcess);
        Check(be(0.10) > -2, "Klasse I");
        Check(be(0.20) <= -2 && be(0.20) > -6, "Klasse II");
        Check(be(0.35) <= -6 && be(0.35) > -10, "Klasse III");
        Check(be(0.45) <= -10, "Klasse IV");
        var v = AtLoss(Bleeding(PhysiologyMode.Textbook, 1), 0.35);
        Check(v.BaseExcess <= -6 && v.Lactate > 2, $"Engine: BE {v.BaseExcess:F1}, Laktat {v.Lactate:F1}");
    }

    static void RegistryVariability()
    {
        var reg = Enumerable.Range(0, 20).Select(s => Bleeding(PhysiologyMode.Registry, s).Current.HeartRate_bpm).Distinct().Count();
        var tb = Enumerable.Range(0, 20).Select(s => Bleeding(PhysiologyMode.Textbook, s).Current.HeartRate_bpm).Distinct().Count();
        Check(reg > 10, $"Register: nur {reg} verschiedene Ausgangs-HF");
        Check(tb == 1, $"Lehrbuch: {tb} verschiedene Ausgangs-HF");
        var a = Bleeding(PhysiologyMode.Registry, 7).Current.HeartRate_bpm;
        var b = Bleeding(PhysiologyMode.Registry, 7).Current.HeartRate_bpm;
        Check(a == b, "gleicher Seed, unterschiedliche Werte");
    }

    static void BetaBlockerDampens()
    {
        var normal = Bleeding(PhysiologyMode.Textbook, 1);
        double hr0 = normal.Current.HeartRate_bpm, rise = AtLoss(normal, 0.30).HeartRate_bpm - hr0;
        var bb = Bleeding(PhysiologyMode.Textbook, 1, betaBlocker: true);
        double hrB0 = bb.Current.HeartRate_bpm, riseB = AtLoss(bb, 0.30).HeartRate_bpm - hrB0;
        Check(riseB < rise * 0.3, $"Anstieg ohne {rise:F0}, mit Betablocker {riseB:F0}");
        Check(bb.Current.BaseExcess <= -5, "BE trotz Betablocker nicht pathologisch");
    }

    static void DebriefComparison()
    {
        var log = new SessionLog { Mode = PhysiologyMode.Registry };
        log.AddSample(new VitalSigns { SimTime_s = 600, BloodLossFraction = 0.35, HeartRate_bpm = 95, SystolicBP_mmHg = 112, GCS = 15 });
        string text = log.BuildDebrief("Test");
        Check(text.Contains("Lehrbuch vs. Realität") && text.Contains("Modus: Realität"), "Vergleich fehlt");
        var small = new SessionLog();
        small.AddSample(new VitalSigns { SimTime_s = 60, BloodLossFraction = 0.05, GCS = 15 });
        Check(!small.BuildDebrief("Test").Contains("Lehrbuch vs. Realität"), "Vergleich trotz Klasse I");
    }

    // ------------------------------------------------------------ Bildgebung

    static void ImagingFindingsCovered()
    {
        var covered = new HashSet<string>(Imaging.modalities.SelectMany(m => m.covers));
        foreach (var inj in Injuries.injuries)
            foreach (var f in inj.imaging)
            {
                Check(covered.Contains(f.modality), $"{inj.id}: Kategorie {f.modality} von keinem Verfahren abgedeckt");
                Check(!string.IsNullOrEmpty(f.finding), $"{inj.id}/{f.modality}: leerer Befund");
            }
        foreach (var m in Imaging.modalities)
            Check(!string.IsNullOrEmpty(m.normalFinding) && m.duration_s > 0 && m.transport_s >= 0, $"{m.id}: unvollständig");
    }

    static void ImagingReportLogic()
    {
        var mods = Imaging.modalities.ToDictionary(m => m.id);
        var inj = Injuries.injuries.ToDictionary(i => i.id);
        var none = ImagingReport.Build(mods["rx_thorax"], new InjuryDefinition[0], new string[0]);
        Check(none.Count == 1 && none[0] == mods["rx_thorax"].normalFinding, "Normalbefund");
        var tp = ImagingReport.Build(mods["rx_thorax"], new[] { inj["spannungspneu_links"] }, new string[0]);
        Check(tp.Count == 1 && tp[0].Contains("Pneumothorax links"), "Spannungspneu im Röntgen: " + string.Join(" ", tp));
        var after = ImagingReport.Build(mods["rx_thorax"], new[] { inj["spannungspneu_links"] }, new[] { "intervention:ChestDrain:LeftLung:drainage_li" });
        Check(after[0].Contains("Thoraxdrainage"), "nach Drainage: " + after[0]);
        var withFluid = Injuries.injuries.First(i => i.imaging != null && i.imaging.Any(f => f.modality == "eFAST"));
        var seen = ImagingReport.Build(mods["efast"], new[] { withFluid }, new string[0], 22, () => 0.99);
        var missed = ImagingReport.Build(mods["efast"], new[] { withFluid }, new string[0], 40, () => 0.0);
        Check(!seen.Contains(mods["efast"].normalFinding) && seen.Count == 1, "eFAST schlank: Befund gesehen");
        Check(missed[0] == mods["efast"].normalFinding && missed.Any(l => l.Contains("Schallbedingungen")), "eFAST adipös: übersehen, Hinweis auf Schallbedingungen: " + string.Join(" ", missed));
        var ct = ImagingReport.Build(mods["ct_ganzkoerper"], new[] { inj["becken_instabil"], inj["epiduralhaematom_rechts"] }, new string[0]);
        Check(ct.Count == 2, "Ganzkörper-CT sollte Becken und Kopf zeigen: " + ct.Count);
        var cct = ImagingReport.Build(mods["cct"], new[] { inj["becken_instabil"] }, new string[0]);
        Check(cct[0] == mods["cct"].normalFinding, "CCT zeigt keine Beckenverletzung");
    }

    static void DistinctPelvisTags()
    {
        var tags = Interventions.interventions.Select(d => d.ToEvent()).Where(e => e.TargetCompartment == "Pelvis")
            .Select(e => $"intervention:{e.Type}:{e.TargetCompartment}:{e.Id}").ToList();
        var crit = Scenarios.SelectMany(s => s.assessment).Where(c => c.id == "beckengurt").SelectMany(c => c.tags).Distinct().ToList();
        foreach (var c in crit)
            Check(tags.Count(x => x.StartsWith(c, StringComparison.Ordinal)) == 1, $"Tag {c} trifft {tags.Count(x => x.StartsWith(c, StringComparison.Ordinal))} Maßnahmen");
    }

    // ------------------------------------------------------------ BGA

    static void BgaBaseline()
    {
        var e = new MockPhysiologyEngine(1); e.Initialize(new PatientProfile { weight_kg = 80 });
        var v = e.Current;
        Check(Math.Abs(v.pH - 7.40) < 0.01 && Math.Abs(v.PaCO2 - 40) < 0.5 && Math.Abs(v.HCO3 - 24) < 0.1, $"pH {v.pH:F2}, pCO2 {v.PaCO2:F0}, HCO3 {v.HCO3:F1}");
        Check(Math.Abs(v.Hb - 14.5) < 0.05 && Math.Abs(v.IonizedCalcium - 1.20) < 0.001 && Math.Abs(v.Potassium - 4.0) < 0.05, $"Hb {v.Hb:F1}, Ca {v.IonizedCalcium:F2}, K {v.Potassium:F1}");
        var w = new MockPhysiologyEngine(1); w.Initialize(new PatientProfile { weight_kg = 60, sex = "female" });
        Check(Math.Abs(w.Current.Hb - 13.0) < 0.05, $"Hb Frau {w.Current.Hb:F1}");
        Check(BloodGas.Report(v).Contains("pH 7,40") && BloodGas.Report(v).Contains("Hb 14,5"), BloodGas.Report(v));
    }

    static void BgaHemoglobin()
    {
        var e = Bleeding(PhysiologyMode.Textbook, 1);
        double hb0 = e.Current.Hb;
        var v = AtLoss(e, 0.35);
        Check(Math.Abs(v.Hb - hb0) < 0.1, $"Hb nach 35 % Verlust {v.Hb:F1} statt {hb0:F1}");
        var c = new MockPhysiologyEngine(1); c.Initialize(new PatientProfile { weight_kg = 80 });
        c.ApplyIntervention(new InterventionEvent { Type = InterventionType.FluidInfusion, Compound = "BalancedCrystalloid", Volume_mL = 1000, Rate_mL_min = 100 });
        Advance(c, 900);
        double diluted = c.Current.Hb;
        Check(diluted < hb0 - 0.3, $"Verdünnung: {diluted:F1}");
        c.ApplyIntervention(new InterventionEvent { Type = InterventionType.FluidInfusion, Compound = "Blood", Volume_mL = 600, Rate_mL_min = 50 });
        Advance(c, 900);
        Check(c.Current.Hb > diluted, $"nach 2 EK {c.Current.Hb:F1} (vorher {diluted:F1})");
        Check(c.Current.IonizedCalcium < 1.10, $"Ca++ nach 2 EK {c.Current.IonizedCalcium:F2}");
    }

    static void BgaAcidBase()
    {
        var v = AtLoss(Bleeding(PhysiologyMode.Textbook, 1), 0.35);
        Check(v.pH < 7.35 && v.HCO3 < 20 && v.PaCO2 < 40, $"Schock: pH {v.pH:F2}, HCO3 {v.HCO3:F1}, pCO2 {v.PaCO2:F0}");
        Check(v.Potassium > 4.2, $"K {v.Potassium:F1}");
        var t = TbiPatient();
        while (t.Current.GCS > 6 && !t.Current.CardiacArrest) t.Advance(0.5);
        Check(t.Current.PaCO2 > 45, $"SHT ohne Atemwegssicherung: pCO2 {t.Current.PaCO2:F0}");
        t.ApplyIntervention(new InterventionEvent { Type = InterventionType.Intubation });
        t.Advance(0.1);
        Check(Math.Abs(t.Current.PaCO2 - 38) < 0.5 && t.Current.PaO2 > 200, $"beatmet: pCO2 {t.Current.PaCO2:F0}, pO2 {t.Current.PaO2:F0}");
    }

    // ------------------------------------------------------------ Polytrauma

    static void VasopressorTradeOff()
    {
        Func<bool, MockPhysiologyEngine> make = na =>
        {
            var e = Bleeding(PhysiologyMode.Textbook, 1);
            Advance(e, 300);
            if (na) e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Vasopressor });
            e.Advance(0.1);
            return e;
        };
        var without = make(false); var with = make(true);
        Check(with.Current.MeanArterialPressure_mmHg > without.Current.MeanArterialPressure_mmHg + 10, "MAD steigt nicht");
        Advance(without, 300); Advance(with, 300);
        Check(with.Current.BloodLossFraction > without.Current.BloodLossFraction, $"Verlust mit {with.Current.BloodLossFraction:P1}, ohne {without.Current.BloodLossFraction:P1}");
    }

    static void BodyCompositionChecks()
    {
        // Formeln
        Check(Math.Abs(BodyComposition.Bmi(80, 180) - 24.69) < 0.01, "BMI");
        Check(Math.Abs(BodyComposition.BodyFat_percent(24.69, 35, true) - 21.47) < 0.05, "Körperfett Deurenberg (Mann 35 J., BMI 24,7 → 21,5 %)");
        Check(Math.Abs(BodyComposition.LeanBodyWeight_kg(70, 22.9, true) - 55.8) < 0.2, "Magergewicht Janmahasatian (70 kg, BMI 22,9 → 55,8 kg)");
        Check(Math.Abs(BodyComposition.BodySurfaceArea_m2(75, 180) - 1.936) < 0.002, "Körperoberfläche Mosteller");
        Check(Math.Abs(BodyComposition.BloodVolume_mL(70, 22, true) - 4900) < 1e-6 && BodyComposition.BloodVolume_mL(70, 20, true) == 4900, "Blutvolumen bis BMI 22 = 70 mL/kg");
        Check(Math.Abs(BodyComposition.BloodVolume_mL(130, 40, true) / 130 - 70 * Math.Sqrt(22 / 40.0)) < 1e-9, "Lemmens: 130 kg, BMI 40 → 52 mL/kg");
        Check(Math.Abs(BodyComposition.LeanDoseFactor(22, true) - 1) < 1e-12 && BodyComposition.LeanDoseFactor(40, true) > 1.3, "Dosiswirkung je kg Gesamtgewicht bei BMI 40 um > 30 % stärker");
        Check(Math.Abs(BodyComposition.CoolingFactor(75, 180) - 1) < 1e-12 && BodyComposition.CoolingFactor(130, 175) < 0.8 && BodyComposition.CoolingFactor(50, 165) > 1.1, "Auskühlung: adipös langsamer, schlank schneller");
        // Brustwand nach Inaba 2012 (Mittel je BMI-Quartil): Anpassung trifft die Quartile auf ±3 mm
        var q = new[] { (21.4, 33.0, 20.5), (25.7, 40.8, 26.5), (29.1, 50.5, 33.2), (35.5, 59.6, 51.6) };
        foreach (var x in q)
        {
            Check(Math.Abs(BodyComposition.ChestWall_mm(x.Item1, false) - x.Item2) < 3, $"Brustwand MCL bei BMI {x.Item1}: {BodyComposition.ChestWall_mm(x.Item1, false):0} mm (Inaba {x.Item2})");
            Check(Math.Abs(BodyComposition.ChestWall_mm(x.Item1, true) - x.Item3) < 7, $"Brustwand AAL bei BMI {x.Item1}: {BodyComposition.ChestWall_mm(x.Item1, true):0} mm (Inaba {x.Item3})");
        }
        double slim5 = BodyComposition.NeedleReachProbability(21, false, 5), obese5 = BodyComposition.NeedleReachProbability(38, false, 5), obese8 = BodyComposition.NeedleReachProbability(38, false, 8);
        Check(slim5 > 0.9 && obese5 < 0.15 && obese8 > 0.85, $"Nadel 5 cm: schlank {slim5:P0}, adipös {obese5:P0}; 8 cm adipös {obese8:P0}");
        Check(BodyComposition.NeedleReachProbability(30, true, 5) > BodyComposition.NeedleReachProbability(30, false, 5), "vordere Axillarlinie dünner als 2. ICR MCL");
        Check(Math.Abs(BodyComposition.NormalCdf(1.96) - 0.975) < 1e-4 && Math.Abs(BodyComposition.NormalCdf(0) - 0.5) < 1e-9, "Normalverteilung");

        // Engine: Nadel bei Adipositas, Medikament, Auskühlung, Blutvolumen
        Func<double, double, double, string, double> needleFail = (w, h, len, site) =>
        {
            int fails = 0;
            for (int seed = 0; seed < 600; seed++)
            {
                var e = new MockPhysiologyEngine(seed);
                e.Initialize(new PatientProfile { weight_kg = w, height_cm = h });
                e.ApplyInjury(Tension(1)); e.Advance(300);
                e.ApplyIntervention(new InterventionEvent { Type = InterventionType.NeedleDecompression, TargetCompartment = "LeftLung", SuccessProbability = 0.71, DoseValue = len, Site = site });
                e.Advance(0.1);
                if (e.Current.SpO2_percent < 90) fails++;
            }
            return fails / 600.0;
        };
        double fSlim = needleFail(65, 180, 5, null), fObese = needleFail(125, 175, 5, null), fObese8 = needleFail(125, 175, 8, null), fObeseAal = needleFail(125, 175, 5, "aal");
        Check(fObese > fSlim + 0.4 && fObese8 < fObese - 0.4 && fObeseAal < fObese, $"Nadelversagen: schlank {fSlim:P0}, adipös 5 cm {fObese:P0}, 8 cm {fObese8:P0}, AAL 5 cm {fObeseAal:P0}");
        Func<double, double> propofolSbp = w =>
        {
            var e = new MockPhysiologyEngine(1);
            e.Initialize(new PatientProfile { weight_kg = w, height_cm = 175 });
            e.Advance(1);
            double before = e.Current.SystolicBP_mmHg;
            e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Medication, Compound = "Propofol", DoseFactor = 1 });
            e.Advance(60);
            return e.Current.SystolicBP_mmHg / before;
        };
        Check(propofolSbp(130) < propofolSbp(67), $"Propofol je kg Gesamtgewicht: adipös stärkerer RR-Abfall ({propofolSbp(130):P0} vs {propofolSbp(67):P0} des Ausgangswerts)");
        Func<double, double, double> cool = (w, h) =>
        {
            var e = new MockPhysiologyEngine(1);
            e.Initialize(new PatientProfile { weight_kg = w, height_cm = h });
            Advance(e, 3600);
            return 36.5 - e.Current.Temperature_C;
        };
        Check(cool(130, 175) < cool(75, 180) && cool(55, 170) > cool(75, 180), $"Auskühlung in 1 h: adipös {cool(130, 175):0.00} °C, Bezug {cool(75, 180):0.00} °C, schlank {cool(55, 170):0.00} °C");
        // Intubation: Erfolg im ersten Versuch nach BMI (Yakushiji 2018), Entsättigung in Apnoe (Jense 1991)
        Check(BodyComposition.IntubationFirstPass(22) == 0.709 && BodyComposition.IntubationFirstPass(27) == 0.664 && BodyComposition.IntubationFirstPass(35) == 0.593, "Erstversuch nach BMI");
        Check(BodyComposition.ApneaTimeTo90_s(22) == 364 && BodyComposition.ApneaTimeTo90_s(31) == 247 && BodyComposition.ApneaTimeTo90_s(50) == 163, "Zeit bis SpO2 90 %");
        Func<double, bool, (double attempts, double minSpO2)> intub = (w, o2) =>
        {
            double att = 0, minS = 0;
            for (int seed = 0; seed < 300; seed++)
            {
                var e = new MockPhysiologyEngine(seed);
                e.Initialize(new PatientProfile { weight_kg = w, height_cm = 175 });
                if (o2) e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Oxygen });
                e.Advance(10);
                double before = e.Current.SpO2_percent, low = before;
                e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Intubation });
                att += e.LastIntubationAttempts;
                for (int k = 0; k < 160; k++) { e.Advance(1); low = Math.Min(low, e.Current.SpO2_percent); }
                minS += before - low;
            }
            return (att / 300, minS / 300);
        };
        var lean = intub(65, true); var obese = intub(130, true); var noO2 = intub(65, false);
        Check(obese.attempts > lean.attempts && lean.attempts > 1.2 && lean.attempts < 1.5, $"Versuche im Mittel: schlank {lean.attempts:0.00}, adipös {obese.attempts:0.00}");
        Check(obese.minSpO2 > 2 * lean.minSpO2 && noO2.minSpO2 > 3 * lean.minSpO2, $"Sättigungsabfall: schlank {lean.minSpO2:0.0}, adipös {obese.minSpO2:0.0}, ohne O2 {noO2.minSpO2:0.0} Punkte");
        // eFAST übersieht bei Adipositas häufiger (Armstrong 2023)
        Check(Math.Abs(BodyComposition.EfastMissProbability(25) - 0.10) < 1e-9 && BodyComposition.EfastMissProbability(40) > 0.18 && BodyComposition.EfastMissProbability(40) < 0.25, $"eFAST übersieht: BMI 25 10 %, BMI 40 {BodyComposition.EfastMissProbability(40):P0}");
        // Venenzugang (Sebbane): Misserfolg je Versuch 18 % normal, ab BMI 30 und unter 18,5 häufiger
        Check(Math.Abs(BodyComposition.VenousAccessFailure(24) - 0.18) < 1e-9 && Math.Abs(BodyComposition.VenousAccessFailure(35) - 0.303) < 0.002 && Math.Abs(BodyComposition.VenousAccessFailure(17) - 0.330) < 0.002,
              $"Venenzugang scheitert: normal 18 %, adipös {BodyComposition.VenousAccessFailure(35):P0}, untergewichtig {BodyComposition.VenousAccessFailure(17):P0}");
        var big = new PatientProfile { weight_kg = 130, height_cm = 175 };
        Check(big.EstimatedBloodVolume_mL < 130 * 70 * 0.8, $"130 kg: Blutvolumen {big.EstimatedBloodVolume_mL:0} mL statt {130 * 70} mL");
    }

    static void PolytraumaArrival()
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 85, age = 42, initialBloodLoss_mL = 1500 });
        // 85 kg bei 180 cm (BMI 26,2): Blutvolumen nach Lemmens 70 mL/kg · √(22/26,2) ≈ 5450 mL → 1500 mL ≈ 27,5 %
        Check(e.Current.BloodLossFraction > 0.26 && e.Current.BloodLossFraction < 0.29, $"Verlust bei Ankunft {e.Current.BloodLossFraction:P0}");
        Check(Math.Abs(e.Current.Hb - 14.5) < 0.05 && e.Current.BaseExcess < -3, $"Hb {e.Current.Hb:F1}, BE {e.Current.BaseExcess:F1}");
        e.ApplyInjury(new InjuryEvent { Effect = InjuryEffectType.TraumaticBrainInjury, Compartment = "Brain", Severity = 1, ProgressionRate_per_min = 0.018, InitialLevel = 0.45 });
        e.Advance(0.1);
        Check(e.Current.GCS == 12, $"GCS bei Ankunft {e.Current.GCS}");
        var s = Scenarios.First(x => x.id == "pkw_polytrauma");
        Check(s.patient.initialBloodLoss_mL > 0 && s.injuries.Length >= 3, "Szenario unvollständig");
    }

    static void MapLowTbiState()
    {
        var w = new StateWatcher();
        Func<double, double, int> count = (map, gcs) => w.Check(new VitalSigns { SystolicBP_mmHg = 120, MeanArterialPressure_mmHg = map, SpO2_percent = 97, GCS = gcs })
            .Count(x => x.tag == StateTags.MapLowTbi);
        Check(count(70, 12) == 0, "ohne schweres SHT ausgelöst");
        Check(count(70, 7) == 1, "bei GCS 7 und MAD 70 nicht ausgelöst");
        Check(count(78, 7) == 0, "doppelt ausgelöst");
        Check(count(86, 7) == 0 && count(75, 7) == 1, "Hysterese");
    }

    // ------------------------------------------------------------ Unfallmechanismen

    static void MultiTargetControl()
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 80 });
        e.ApplyInjury(new InjuryEvent { Effect = InjuryEffectType.Hemorrhage, Compartment = "Spleen", Severity = 1, BaseRate_mL_min = 100, MaxTotalLoss_mL = 2500 });
        e.ApplyInjury(new InjuryEvent { Effect = InjuryEffectType.Hemorrhage, Compartment = "Liver", Severity = 1, BaseRate_mL_min = 90, MaxTotalLoss_mL = 2500 });
        Advance(e, 60);
        var lap = Interventions.interventions.First(i => i.id == "laparotomie").ToEvent();
        e.ApplyIntervention(lap);
        double before = e.Current.BloodVolume_mL;
        Advance(e, 60);
        Check(before - e.Current.BloodVolume_mL < 15, $"Verlust nach Laparotomie {before - e.Current.BloodVolume_mL:F0} mL/min");
    }

    static void GeneratorConsistency()
    {
        var db = Mechanisms; var inj = Injuries.injuries;
        var ids = new HashSet<string>(inj.Select(i => i.id));
        foreach (var m in db.mechanisms)
        {
            foreach (var c in m.injuries) Check(ids.Contains(c.injuryId), $"{m.id}: unbekannte Verletzung {c.injuryId}");
            Check(m.sources.Length > 0, $"{m.id}: keine Quelle");
            for (uint seed = 1; seed <= 300; seed++)
            {
                var a = ScenarioGenerator.Generate(db, m.id, inj, seed);
                var b = ScenarioGenerator.Generate(db, m.id, inj, seed);
                Check(a.description == b.description && a.injuries.Length == b.injuries.Length, $"{m.id}/{seed}: nicht deterministisch");
                Check(a.injuries.Any(si => inj.First(d => d.id == si.injuryId).effects.Length > 0), $"{m.id}/{seed}: ohne relevante Verletzung");
                foreach (var g in db.exclusiveGroups)
                    Check(a.injuries.Count(si => g.injuryIds.Contains(si.injuryId)) <= 1, $"{m.id}/{seed}: Ausschlussgruppe verletzt");
                Check(a.assessment.Select(c => c.id).Distinct().Count() == a.assessment.Length, $"{m.id}/{seed}: doppelte Kriterien");
                Check(a.patient.initialBloodLoss_mL >= 0 && a.patient.initialBloodLoss_mL <= db.prehospital.maxLoss_mL, $"{m.id}/{seed}: Verlust {a.patient.initialBloodLoss_mL}");
                Check(!a.description.Contains("{"), $"{m.id}: Platzhalter übrig: {a.description}");
            }
        }
    }

    static void GeneratorDistribution()
    {
        var db = Mechanisms; var inj = Injuries.injuries;
        var m = db.mechanisms.First(x => x.id == "motorrad"); // keine Gurt-Multiplikatoren
        const int n = 2000;
        var count = new Dictionary<string, int>();
        for (uint seed = 1; seed <= n; seed++)
            foreach (var si in ScenarioGenerator.Generate(db, m.id, inj, seed).injuries)
                count[si.injuryId] = (count.TryGetValue(si.injuryId, out var c) ? c : 0) + 1;
        // Szenarien ohne relevante Verletzung werden neu gezogen: P(X | nicht leer) = p / (1 − P(leer)).
        Func<string, bool> relevant = id => inj.First(d => d.id == id).effects.Length > 0;
        double pEmpty = m.injuries.Where(x => relevant(x.injuryId)).Aggregate(1.0, (acc, x) => acc * (1 - x.probability));
        foreach (var c in m.injuries.Where(x => !db.exclusiveGroups.Any(g => g.injuryIds.Contains(x.injuryId))))
        {
            double f = (count.TryGetValue(c.injuryId, out var k) ? k : 0) / (double)n;
            double expected = relevant(c.injuryId) ? c.probability / (1 - pEmpty) : c.probability;
            Check(Math.Abs(f - expected) < 0.04, $"{c.injuryId}: {f:P0} statt {expected:P0}");
        }
    }

    /// <summary>Spielt ein generiertes Szenario mit einer Musterversorgung (oder ohne) durch. Rückgabe: überlebt?</summary>
    static bool PlayGenerated(ScenarioDefinition s, bool treat, out string why)
    {
        var ivs = Interventions.interventions.ToDictionary(i => i.id);
        var e = new MockPhysiologyEngine(7);
        e.Initialize(s.patient);
        var has = new HashSet<string>(s.injuries.Select(i => i.injuryId));
        var pending = s.injuries.OrderBy(i => i.onsetTime_s).ToList();
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var plan = new List<KeyValuePair<double, string>>();
        Action<double, string> at = (t, id) => plan.Add(new KeyValuePair<double, string>(t, id));
        bool bleed = s.injuries.Any(si => defs[si.injuryId].effects.Any(x => x.effectType == "Hemorrhage"));
        bool tbi = has.Contains("sdh_akut_links") || has.Contains("epiduralhaematom_rechts");
        if (treat)
        {
            if (has.Contains("unterschenkel_offen_rechts") || has.Contains("amputation_unterschenkel_rechts")) at(20, "tourniquet");
            if (has.Contains("schnittverletzung_unterarm_links")) at(40, "druckverband_arm_li");
            at(30, "o2");
            if (has.Contains("becken_instabil")) { at(60, "beckengurt"); at(600, "angio_op"); }
            if (has.Contains("femur_schaft_rechts")) at(90, "femur_schiene");
            at(40, "waerme"); at(45, "infusionswaermer");
            if (bleed)
            {
                at(90, "txa");
                for (int k = 0; k < 5; k++) { at(90 + 360 * k, "ek"); at(100 + 360 * k, "ffp"); }
                at(800, "calcium"); at(1500, "calcium");
            }
            if (has.Contains("milzruptur") || has.Contains("leberlazeration") || has.Contains("stichverletzung_abdomen_links")) at(300, "laparotomie");
            var tp = s.injuries.FirstOrDefault(i => i.injuryId == "spannungspneu_links");
            if (tp != null) at(tp.onsetTime_s + 90, "drainage_li");
            if (tbi) at(480, "kraniotomie");
        }
        plan.Sort((x, y) => x.Key.CompareTo(y.Key));
        var delayed = new List<KeyValuePair<double, InterventionEvent>>();
        Action<string, double> apply = (id, now) =>
        {
            var d = ivs[id];
            if (d.effectDelay_s > 0) delayed.Add(new KeyValuePair<double, InterventionEvent>(now + d.effectDelay_s, d.ToEvent()));
            else e.ApplyIntervention(d.ToEvent());
        };
        bool intubated = false, pressor = false;
        int next = 0;
        for (double t = 0; t < 2700; t += 0.1)
        {
            while (pending.Count > 0 && pending[0].onsetTime_s <= t)
            {
                var si = pending[0]; pending.RemoveAt(0);
                foreach (var ev in ToEvents(defs[si.injuryId], si)) e.ApplyInjury(ev);
            }
            while (next < plan.Count && plan[next].Key <= t) apply(plan[next++].Value, t);
            for (int k = delayed.Count - 1; k >= 0; k--)
                if (delayed[k].Key <= t) { e.ApplyIntervention(delayed[k].Value); delayed.RemoveAt(k); }
            if (treat && !intubated && e.Current.GCS <= 8 && t > 1) { apply("intubation", t); intubated = true; }
            if (treat && intubated && !pressor && e.Current.MeanArterialPressure_mmHg < 80) { apply("noradrenalin", t); pressor = true; }
            e.Advance(0.1);
            if (e.Current.CardiacArrest)
            {
                why = $"Stillstand nach {t / 60:F0} min, Verlust {e.Current.BloodLossFraction:P0}, GCS {e.Current.GCS}";
                return false;
            }
        }
        why = "";
        return true;
    }

    static IEnumerable<InjuryEvent> ToEvents(InjuryDefinition def, ScenarioInjury si)
    {
        foreach (var x in def.effects)
            yield return new InjuryEvent
            {
                InjuryId = def.id, Effect = (InjuryEffectType)Enum.Parse(typeof(InjuryEffectType), x.effectType),
                Compartment = x.compartment, Severity = si.severity, BaseRate_mL_min = x.baseRate_mL_min,
                MaxTotalLoss_mL = x.maxTotalLoss_mL, Lesion = x.lesion, ProgressionRate_per_min = x.progressionRate_per_min, InitialLevel = x.initialLevel
            };
    }

    static void GeneratorPlayable()
    {
        var db = Mechanisms; var inj = Injuries.injuries;
        foreach (var m in db.mechanisms)
        {
            int n = 40, survivedTreated = 0, survivedUntreated = 0;
            var fails = new List<string>();
            for (uint seed = 1; seed <= n; seed++)
            {
                var s = ScenarioGenerator.Generate(db, m.id, inj, seed);
                string why;
                if (PlayGenerated(s, true, out why)) survivedTreated++;
                else fails.Add($"{seed} [{string.Join(",", s.injuries.Select(i => i.injuryId + ":" + i.severity))}; {s.patient.initialBloodLoss_mL} mL] {why}");
                if (PlayGenerated(s, false, out why)) survivedUntreated++;
            }
            Console.WriteLine($"        {m.id}: behandelt {survivedTreated}/{n}, unbehandelt {survivedUntreated}/{n} überleben" + (fails.Count > 0 ? " — z. B. " + fails[0] : ""));
            Check(survivedTreated >= n * 0.9, $"{m.id}: nur {survivedTreated}/{n} überleben mit Versorgung. " + string.Join(" | ", fails.Take(3)));
            Check(survivedUntreated <= n * 0.7, $"{m.id}: {survivedUntreated}/{n} überleben ohne Versorgung — zu harmlos");
        }
    }

    // ------------------------------------------------------------ Diagnose-Modus

    static FindingsDatabaseFile Findings => Load<FindingsDatabaseFile>("findings.json");

    static void ExaminationFindings()
    {
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var sc = new ScenarioDefinition { injuries = new[] {
            new ScenarioInjury { injuryId = "becken_instabil", severity = 1 },
            new ScenarioInjury { injuryId = "spannungspneu_links", severity = 1, onsetTime_s = 300 } } };
        var normal = Findings;
        Func<double, ExamContext> ctx = t => new ExamContext { Time_s = t, Events = new List<LogEntry>() };
        var becken = Examination.Findings("Becken", sc, id => defs[id], normal, ctx(0));
        Check(becken.Contains("Beinlängendifferenz und Außenrotation") && becken.Any(x => x.StartsWith("Instabilität")), "Becken zeigt nicht die Verletzungsbefunde");
        var thoraxEarly = Examination.Findings("Thorax", sc, id => defs[id], normal, ctx(100));
        Check(thoraxEarly.SequenceEqual(normal.regions.First(r => r.region == "Thorax").normal), "Thorax vor Beginn nicht normal");
        Check(!Examination.HasInjury("Thorax", sc, 100, id => defs[id]) && Examination.HasInjury("Thorax", sc, 300, id => defs[id]), "HasInjury");
        Check(Examination.Findings("Thorax", sc, id => defs[id], normal, ctx(300)).Contains("Hypersonorer Klopfschall links"), "Thorax nach Beginn ohne Befund");
    }

    /// <summary>Spannungspneu: Spätzeichen erst spät, Halsvenen bei Hypovolämie flach, nach Drainage andere Befunde.</summary>
    static void DynamicFindings()
    {
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var tpDef = defs["spannungspneu_links"];
        var sc = new ScenarioDefinition { injuries = new[] { new ScenarioInjury { injuryId = tpDef.id, severity = 0.8 } } };
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 80 });
        foreach (var ev in ToEvents(tpDef, sc.injuries[0])) e.ApplyInjury(ev);
        var log = new List<LogEntry>();
        Func<List<string>> exam = () => Examination.Findings("Thorax", sc, id => defs[id], Findings, new ExamContext
        {
            Time_s = e.Current.SimTime_s, BodyLossFraction = e.Current.BloodLossFraction,
            Level = e.InjuryLevel, Lost_mL = e.InjuryBloodLoss_mL, Events = log
        });
        e.Advance(0.1);
        var early = exam();
        Check(early.Contains("Hypersonorer Klopfschall links") && !early.Any(x => x.StartsWith("Trachea")) && !early.Contains("Gestaute Halsvenen"), "früh: " + string.Join(" | ", early));
        Advance(e, 1200);
        var late = exam();
        Check(e.InjuryLevel(tpDef.id) > 0.8 && late.Any(x => x.StartsWith("Trachea")) && late.Contains("Gestaute Halsvenen"), $"spät (Level {e.InjuryLevel(tpDef.id):F2}): " + string.Join(" | ", late));
        log.Add(new LogEntry { Time_s = e.Current.SimTime_s, Tag = "intervention:ChestDrain:LeftLung:drainage_li" });
        e.ApplyIntervention(Interventions.interventions.First(i => i.id == "drainage_li").ToEvent());
        e.Advance(0.1);
        var drained = exam();
        Check(drained.Count == 1 && drained[0].StartsWith("Thoraxdrainage links liegt"), "nach Drainage: " + string.Join(" | ", drained));

        // Hypovolämie: Halsvenen flach statt gestaut
        var flat = Examination.Findings("Thorax", sc, id => defs[id], Findings, new ExamContext
            { Time_s = 1200, BodyLossFraction = 0.3, Level = id => 0.9, Events = new List<LogEntry>() });
        Check(flat.Contains("Halsvenen flach") && !flat.Contains("Gestaute Halsvenen"), "Hypovolämie");
        // Blutung: Distension erst ab Verlust, OP-Befund erst nach Wirkzeit
        var mz = new ScenarioDefinition { injuries = new[] { new ScenarioInjury { injuryId = "milzruptur", severity = 1 } } };
        var lap = new List<LogEntry> { new LogEntry { Time_s = 100, Tag = "intervention:HemorrhageControl:Spleen,Liver:laparotomie" } };
        Func<double, double, List<string>> abd = (t, lost) => Examination.Findings("Abdomen", mz, id => defs[id], Findings,
            new ExamContext { Time_s = t, Lost_mL = id => lost, Events = lap });
        Check(!abd(200, 300).Contains("Zunehmende Distension des Abdomens") && abd(200, 900).Contains("Zunehmende Distension des Abdomens"), "Distension");
        Check(!abd(500, 0).Any(x => x.StartsWith("Z. n.")) && abd(1000, 0).Any(x => x.StartsWith("Z. n.")), "OP-Befund");
    }

    static void DynamicFindingsValid()
    {
        var tags = new HashSet<string>();
        foreach (var iv in Interventions.interventions)
        {
            var ev = iv.ToEvent();
            tags.Add($"intervention:{ev.Type}:{ev.TargetCompartment ?? ev.Compound ?? ""}:{ev.Id}");
        }
        foreach (var inj in Injuries.injuries)
            foreach (var d in inj.dynamicFindings)
            {
                Check(!string.IsNullOrEmpty(d.text) && d.minLevel <= d.maxLevel && d.minBodyLoss <= d.maxBodyLoss, $"{inj.id}: ungültige Bedingung '{d.text}'");
                foreach (var t in new[] { d.requiresTag, d.untilTag }.Where(x => !string.IsNullOrEmpty(x)))
                    Check(tags.Any(x => x.StartsWith(t, StringComparison.Ordinal)), $"{inj.id}: Tag {t} wird nie erzeugt");
            }
    }

    static void NormalFindingsComplete()
    {
        var regions = new HashSet<string>(Findings.regions.Select(r => r.region));
        foreach (var inj in Injuries.injuries) Check(regions.Contains(inj.region), $"kein Normalbefund für {inj.region}");
        foreach (var r in new[] { "Kopf", "Thorax", "Abdomen", "Becken", "Oberschenkel rechts", "Oberschenkel links", "Unterschenkel rechts", "Unterschenkel links", "Arm rechts", "Arm links" })
            Check(regions.Contains(r), $"kein Normalbefund für {r}");
        Check(Findings.regions.All(r => r.normal.Length > 0), "leerer Normalbefund");
    }

    static void DiagnosisLogic()
    {
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var actual = new[] { new ScenarioInjury { injuryId = "milzruptur" }, new ScenarioInjury { injuryId = "becken_instabil" }, new ScenarioInjury { injuryId = "unterschenkel_offen_rechts" } };
        Func<double, string, LogEntry> ev = (t, tag) => new LogEntry { Time_s = t, Message = tag, Tag = tag };
        var events = new List<LogEntry> {
            ev(10, "exam:Abdomen"), ev(20, "diagnosis:milzruptur"),
            ev(30, "diagnosis:leberlazeration"),
            ev(40, "diagnosis:becken_instabil"), ev(50, "diagnosis-retracted:becken_instabil"),
            ev(60, "diagnosis:spannungspneu_links"), ev(70, "diagnosis-retracted:spannungspneu_links"),
            ev(80, "result:Imaging:efast") };
        var r = DiagnosisEvaluation.Evaluate(actual, events, id => defs[id], Imaging.modalities).ToDictionary(x => x.InjuryId);
        Check(r.Count == 4, $"{r.Count} Ergebnisse statt 4");
        Check(r["milzruptur"].Outcome == DiagnosisOutcome.Correct && r["milzruptur"].Time_s == 20 && r["milzruptur"].Examined && r["milzruptur"].ImagingShown, "Milz");
        Check(r["becken_instabil"].Outcome == DiagnosisOutcome.Missed && !r["becken_instabil"].Examined && r["becken_instabil"].ImagingShown, "Becken (verworfen = übersehen, eFAST zeigt es)");
        Check(r["unterschenkel_offen_rechts"].Outcome == DiagnosisOutcome.Missed && r["unterschenkel_offen_rechts"].ClinicalOnly, "Unterschenkel nur klinisch");
        Check(r["leberlazeration"].Outcome == DiagnosisOutcome.FalsePositive, "Leber falscher Verdacht");
        Check(!r.ContainsKey("spannungspneu_links"), "verworfener Fehlverdacht zählt");
    }

    static void Differentials()
    {
        var diffs = Load<DifferentialDatabaseFile>("differentials.json");
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var ids = diffs.differentials.Select(d => d.id).Concat(defs.Keys).ToList();
        Check(ids.Count == ids.Distinct().Count(), "ID doppelt zwischen Verletzungen und Differenzialdiagnosen");
        foreach (var d in diffs.differentials)
        {
            Check(d.against.Any(a => string.IsNullOrEmpty(a.injuryId)), $"{d.id}: kein allgemeines Gegenargument");
            foreach (var a in d.against.Where(a => !string.IsNullOrEmpty(a.injuryId)))
                Check(defs.ContainsKey(a.injuryId), $"{d.id}: unbekannte Verletzung {a.injuryId}");
            Check(d.sources.Length > 0, $"{d.id}: keine Quelle");
        }
        var actual = new[] { new ScenarioInjury { injuryId = "spannungspneu_links" } };
        var events = new List<LogEntry> { new LogEntry { Time_s = 5, Tag = "diagnosis:haematothorax_links" }, new LogEntry { Time_s = 6, Tag = "diagnosis:hohlorganverletzung" },
                                          new LogEntry { Time_s = 7, Tag = "diagnosis:milzruptur" } };
        var r = DiagnosisEvaluation.Evaluate(actual, events, id => defs[id], Imaging.modalities, diffs).ToDictionary(x => x.InjuryId);
        Check(r["haematothorax_links"].IsDifferential && r["haematothorax_links"].Against.Length == 1 && r["haematothorax_links"].Against[0].Contains("hypersonor"), "spezifisches Argument fehlt");
        Check(r["hohlorganverletzung"].Against[0].Contains("Gurtzeichen"), "allgemeines Argument fehlt");
        Check(!r["milzruptur"].IsDifferential && r["milzruptur"].Against[0].StartsWith("Typische Befunde fehlten"), "Fehlverdacht auf Verletzung ohne Hinweis");
    }

    // ------------------------------------------------------------ Unfall-Sandbox

    static InjuryRiskDatabaseFile Risk => Load<InjuryRiskDatabaseFile>("injury_risk.json");

    static void JointRangeChecks()
    {
        var f = Load<JointRangeFile>("joint_ranges.json");
        var src = new HashSet<string>(f.sources.Select(x => x.id));
        var bytes = File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin"));
        var data = AnatomyFile.Read(bytes, json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        // Jedes Gelenk des Ragdolls hat einen Bewegungsumfang; Beugung/Streckung immer mit Quelle
        foreach (var sg in data.Header.segments.Where(x => x.parent != ""))
        {
            var e = JointRange.Entry(f, sg.name);
            Check(e != null, "Gelenk ohne Bewegungsumfang: " + sg.name);
            Check(src.Contains(e.flexSourceId) && src.Contains(e.extSourceId), e.name + ": Quelle Beugung/Streckung");
            Check(e.flex_male > 0 && e.flex_female > 0 && e.ext_male >= 0 && e.abd > 0 && e.add > 0 && e.rot > 0, e.name + ": Werte");
            Check(e.kind == "kugel" || e.kind == "scharnier" || e.kind == "wirbelsaeule" || e.kind == "ruhelage", e.name + ": Art");
            if (!string.IsNullOrEmpty(e.abdSourceId)) Check(src.Contains(e.abdSourceId), e.name + ": Quelle Abduktion");
            if (e.passive != null) foreach (var s in e.passive) Check(src.Contains(s.sourceId) && s.k2_Nm_deg > s.k1_Nm_deg && s.a2_deg > s.a1_deg, e.name + ": " + s.label);
        }
        foreach (var c in f.coupled) Check(src.Contains(c.sourceId), c.label + ": Quelle");
        var elbow = JointRange.Entry(f, "Unterarm rechts");
        var knee = JointRange.Entry(f, "Unterschenkel links");
        var hip = JointRange.Entry(f, "Oberschenkel rechts");
        var shoulder = JointRange.Entry(f, "Oberarm links");
        var lws = JointRange.Entry(f, "Abdomen");
        // Ellbogen anatomisch (Soucie 2011): Beugung 140–155°, Überstreckung höchstens 5° — vorher ±130°
        Check(elbow.flex_male > 140 && elbow.flex_female < 155 && elbow.ext_male <= 5 && elbow.ext_female <= 5, "Ellbogen");
        Check(knee.ext_male <= 2 && knee.flex_male > 130, "Knie");

        // Geometrie der Ausgangshaltung (Körperachsen: x rechts, y oben, z vorn)
        double[] R = { 1, 0, 0 }, U = { 0, 1, 0 }, F = { 0, 0, 1 }, D = { 0, -1, 0 };
        // Knie sitzend: Oberschenkel nach vorn, Unterschenkel nach unten → 90° gebeugt (Drehsinn +1)
        var kRest = JointRange.RestHinge(F, D, R, JointRange.Sense(knee));
        Check(Math.Abs(kRest.Flex - 90) < 1e-6, $"Knie sitzend {kRest.Flex:F1}°");
        // Ellbogen: Oberarm hängt, Unterarm nach vorn → 90° gebeugt (Drehsinn −1); Überstreckung negativ
        var eRest = JointRange.RestHinge(D, F, R, JointRange.Sense(elbow));
        Check(Math.Abs(eRest.Flex - 90) < 1e-6, $"Ellbogen gebeugt {eRest.Flex:F1}°");
        var eHyper = JointRange.RestHinge(D, new[] { 0, -1, -0.1 }, R, JointRange.Sense(elbow));
        Check(eHyper.Flex < 0 && eHyper.Flex > -7, $"Ellbogen überstreckt {eHyper.Flex:F1}°");
        Check(Math.Abs(JointRange.RestHinge(D, D, R, 1).Flex) < 1e-6, "gestreckt = 0");
        // Hüfte sitzend: Oberschenkel nach vorn → 90° Beugung; Bein 20° seitlich → Abduktion +20 rechts, links gespiegelt
        var hRest = JointRange.RestBall(F, U, F, R, 1, JointRange.Sense(hip));
        Check(Math.Abs(hRest.Flex - 90) < 1e-6 && Math.Abs(hRest.Abd) < 1e-6, $"Hüfte sitzend {hRest.Flex:F1}°");
        double s20 = Math.Sin(20 * Math.PI / 180), c20 = Math.Cos(20 * Math.PI / 180);
        Check(Math.Abs(JointRange.RestBall(new[] { s20, -c20, 0 }, U, F, R, 1, -1).Abd - 20) < 1e-6, "Abduktion rechts");
        Check(Math.Abs(JointRange.RestBall(new[] { -s20, -c20, 0 }, U, F, R, -1, -1).Abd - 20) < 1e-6, "Abduktion links");
        Check(Math.Abs(JointRange.RestBall(new[] { 0, -c20, -s20 }, U, F, R, 1, -1).Flex + 20) < 1e-6, "Hüfte gestreckt = negativ");

        // Unity-Grenzen ab Neutral-0: sitzendes Knie (86° gebeugt) — Beugung auf −X wie bisher aus der Geometrie (in Unity geprüft)
        var kl = JointRange.UnityLimits(knee, true, new JointAngles(86, 0, 0));
        Check(Math.Abs(kl.LowX - (knee.flex_male - 86)) < 1e-9 && Math.Abs(kl.HighX - (knee.ext_male + 86)) < 1e-9, $"Knie sitzend {kl.LowX:F1}/{kl.HighX:F1}");
        // Ellbogen am Lenkrad (76°): Beugung +X bis 68,6°, Streckung bis 76,8° — nicht mehr 130° in beide Richtungen
        var el = JointRange.UnityLimits(elbow, true, new JointAngles(76, 0, 0));
        Check(Math.Abs(el.HighX - 68.6) < 0.05 && Math.Abs(el.LowX - 76.8) < 0.05, $"Ellbogen {el.LowX:F1}/{el.HighX:F1}");
        // Knopf „Knie umkehren“ tauscht die Seiten
        var kli = JointRange.UnityLimits(knee, true, new JointAngles(86, 0, 0), invert: true);
        Check(kli.HighX == kl.LowX && kli.LowX == kl.HighX, "Knie umgekehrt");
        // Schulter mit 10° Abduktion: Unity-Grenze seitlich = weitere Seite (165,7 − 10), die engere (52,5 + 10) übernimmt der Treiber
        var sl = JointRange.UnityLimits(shoulder, true, new JointAngles(0, 10, 0));
        Check(Math.Abs(sl.Y - 155.7) < 1e-9, $"Schulter seitlich {sl.Y:F1}");
        // Ausgangshaltung jenseits des Umfangs: mindestens 1°
        Check(JointRange.UnityLimits(elbow, true, new JointAngles(160, 0, 0)).HighX == 1, "mindestens 1°");

        // Anatomische Stellung aus den Unity-Winkeln: Knie (Drehsinn +1) sitzend 86°, twist +86 = gestreckt
        var ka = JointRange.Anatomical(knee, new JointAngles(86, 0, 0), 86, 0, 0, 1);
        Check(Math.Abs(ka.Flex) < 1e-9, "Knie gestreckt");
        Check(JointStops.Hyperextension(90, JointRange.Sense(knee), 86) == 4, "Überstreckung wie JointStops");
        Check(Math.Abs(JointRange.Exceedance(knee, true, new JointAngles(-5, 0, 0)) - 4) < 1e-9, "Überschreitung Streckung");
        Check(Math.Abs(JointRange.Exceedance(shoulder, true, new JointAngles(0, -60, 0)) - 7.5) < 1e-9, "Überschreitung Adduktion");
        Check(JointRange.Exceedance(shoulder, true, new JointAngles(90, 90, 30)) == 0, "im Umfang: 0");

        // Passive Momente Hüfte/Knie (Silder 2007), positiv = beugend
        var segs = new List<string> { "Oberschenkel rechts", "Unterschenkel rechts", "Abdomen", "Oberschenkel links", "Unterschenkel links", "Fuß rechts", "Fuß links" };
        var model = new PassiveJointModel(f, segs);
        Check(model.Terms == 8 * 2 + 4, $"Terme {model.Terms}");
        // ohne Fuß (Grundkörper-Ragdoll) entfallen Gastrocnemius und Plantarflexoren
        Check(new PassiveJointModel(f, segs.Take(5).ToList()).Terms == 6 * 2 + 4, "ohne Fuß");
        var ang = new JointAngles[segs.Count];
        var mom = new JointAngles[segs.Count];
        Func<double, double, JointAngles[]> eval = (h, k) =>
        {
            ang[0] = new JointAngles(h, 0, 0); ang[1] = new JointAngles(k, 0, 0);
            model.Evaluate(ang, mom);
            return mom;
        };
        // Stehen (Hüfte, Knie 0): Knie wird gebeugt (Gastrocnemius, Kniebeuger), 5–15 Nm
        double k0 = eval(0, 0)[1].Flex;
        Check(k0 > 5 && k0 < 15, $"Knie gestreckt {k0:F1} Nm");
        // Hüfte am Ende der Streckung (−17,4°): Hüftbeuger und Rectus femoris ziehen nach vorn, 20–60 Nm
        double hExt = eval(-17.4, 0)[0].Flex;
        Check(hExt > 20 && hExt < 60, $"Hüfte gestreckt {hExt:F1} Nm");
        // Knie 130° gebeugt: Kniestrecker und Rectus femoris strecken
        Check(eval(0, 130)[1].Flex < -5, $"Knie gebeugt {mom[1].Flex:F1} Nm");
        // Hüfte 60° bei gestrecktem Knie (Ischiokrurale gedehnt) streckt stärker als bei 90° gebeugtem Knie
        double slr = eval(60, 0)[0].Flex, bent = eval(60, 90)[0].Flex;
        Check(slr < bent && slr < -10, $"Hüfte 60°: Knie gestreckt {slr:F1}, gebeugt {bent:F1} Nm");
        // Sprunggelenk (Silder 2007), Dorsalextension positiv: in Neutralstellung zieht der Fuß in die Plantarflexion;
        // am Ende der Dorsalextension (12,7°) bei gestrecktem Knie deutlich mehr; bei gebeugtem Knie ist der Gastrocnemius entspannt
        ang[0] = new JointAngles(0, 0, 0); ang[1] = new JointAngles(0, 0, 0); ang[5] = new JointAngles(0, 0, 0);
        model.Evaluate(ang, mom);
        double a0 = mom[5].Flex;
        Check(a0 < -5 && a0 > -15, $"Sprunggelenk neutral {a0:F1} Nm");
        ang[5] = new JointAngles(12.7, 0, 0);
        model.Evaluate(ang, mom);
        double aDf = mom[5].Flex, kDf = mom[1].Flex;
        Check(aDf < -15 && aDf > -40, $"Dorsalextension 12,7° {aDf:F1} Nm");
        Check(kDf > k0, "gedehnter Gastrocnemius beugt das Knie stärker");
        ang[1] = new JointAngles(90, 0, 0);
        model.Evaluate(ang, mom);
        Check(mom[5].Flex > aDf + 10, $"Knie 90°: Sprunggelenk {mom[5].Flex:F1} Nm (Gastrocnemius entspannt)");
        var ankle = JointRange.Entry(f, "Fuß links");
        var al = JointRange.UnityLimits(ankle, true, new JointAngles(0, 0, 0));
        Check(Math.Abs(al.HighX - ankle.flex_male) < 1e-9 && Math.Abs(al.LowX - ankle.ext_male) < 1e-9 && al.Y == ankle.abd, "Sprunggelenk: Grenzen");
        Check(ankle.abd > ankle.add, "Inversion > Eversion (engere Seite über den Treiber)");
        var wrist = JointRange.Entry(f, "Hand rechts");
        Check(wrist.flex_male > 60 && wrist.ext_male > 55 && wrist.add > wrist.abd, "Handgelenk");
        // Ruhelage mit Seite: Seitwärts mit dem Vorzeichen der Seite, Wirbelsäule ohne
        Check(JointRange.RestSpine(0, 5, 0, -1, -1).Abd == -5 && JointRange.AbdSign(lws, -1) == 1 && JointRange.AbdSign(ankle, -1) == -1, "Seitenvorzeichen");
        // Linke Seite unabhängig, gleich gerechnet
        ang[0] = new JointAngles(-17.4, 0, 0); ang[1] = new JointAngles(0, 0, 0); ang[5] = new JointAngles(0, 0, 0);
        ang[3] = new JointAngles(-17.4, 0, 0); ang[4] = new JointAngles(0, 0, 0); ang[6] = new JointAngles(0, 0, 0);
        model.Evaluate(ang, mom);
        Check(Math.Abs(mom[3].Flex - mom[0].Flex) < 1e-9 && Math.Abs(mom[3].Flex - hExt) < 1e-9, "links wie rechts");
        // Begrenzung: stetig, oberhalb linear
        Check(Math.Abs(JointRange.CappedExp(Math.Log(100) - 1e-9, 100) - JointRange.CappedExp(Math.Log(100) + 1e-9, 100)) < 1e-5, "Begrenzung stetig");
        Check(JointRange.CappedExp(Math.Log(100) + 2, 100) == 300, "oberhalb linear");

        // LWS (McGill 1994): Rückstellmoment gegen die Auslenkung, Steifigkeit wie gemessen
        var flexS = lws.passive.First(p => p.axis == "flex" && p.direction == 1);
        double m16 = JointRange.StiffnessMoment(flexS, 16);
        Check(m16 < -8 && m16 > -14, $"LWS Beugung 16°: {m16:F1} Nm");
        double kAt = (JointRange.StiffnessMoment(flexS, 2.01) - JointRange.StiffnessMoment(flexS, 1.99)) / 0.02;
        Check(Math.Abs(kAt + 0.29) < 1e-3, $"Steifigkeit bei 2°: {-kAt:F3} Nm/°");
        Check(JointRange.StiffnessMoment(flexS, -10) == 0, "Beugekurve wirkt nicht bei Streckung");
        var lat = lws.passive.First(p => p.axis == "abd");
        Check(JointRange.StiffnessMoment(lat, 10) == -JointRange.StiffnessMoment(lat, -10), "Seitneigung symmetrisch");
        double k30 = (JointRange.StiffnessMoment(lat, 30.01) - JointRange.StiffnessMoment(lat, 29.99)) / 0.02;
        Check(Math.Abs(k30 + lat.k2_Nm_deg) < 1e-6, "jenseits der Messung linear");
        ang[2] = new JointAngles(16, 0, 0);
        model.Evaluate(ang, mom);
        Check(Math.Abs(mom[2].Flex - m16) < 1e-9, "Modell rechnet LWS-Kurve");
    }

    static void LateInjuryChecks()
    {
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var mech = Load<MechanismDatabaseFile>("mechanisms.json");
        var ph = mech.prehospital;
        var sc = new ScenarioDefinition
        {
            description = "Testfall. Kaum Beschwerden.", patient = new PatientProfile { initialBloodLoss_mL = 0 },
            injuries = new[] { new ScenarioInjury { injuryId = "kniebandverletzung_rechts", severity = 0.5 } },
            assessment = new AssessmentCriterion[0]
        };
        // Oberschenkelarterie im Unfall durchtrennt, 30 min Rettungszeit: Verlust wie bei einer von Anfang an gewählten Verletzung
        var add = new[] { new ScenarioInjury { injuryId = "schnittverletzung_oberarm_rechts", severity = 1 } };
        int n = ScenarioGenerator.AddInjuries(sc, add, defs, mech, 30);
        double expected = ScenarioGenerator.PrehospitalLoss(sc.injuries, defs, 30, ph);
        Check(n == 1 && sc.injuries.Length == 2, "aufgenommen");
        Check(Math.Abs(sc.patient.initialBloodLoss_mL - expected) < 1e-9 && expected > 0, $"Blutverlust {sc.patient.initialBloodLoss_mL} statt {expected}");
        Check(sc.assessment.Any(c => c.tags.Any(t => t.Contains("tourniquet"))), "Kriterium Tourniquet übernommen");
        Check(!sc.description.Contains("Kaum Beschwerden") && (expected < ph.reportThreshold_mL || sc.description.Contains($"ca. {expected} mL")), "Übergabetext: " + sc.description);
        // Zweimal dieselbe Verletzung: nichts doppelt; vorhandener Satz wird ersetzt, nicht wiederholt
        Check(ScenarioGenerator.AddInjuries(sc, add, defs, mech, 30) == 0, "keine Dopplung");
        sc.patient.initialBloodLoss_mL = 400; sc.description = "Fall. Präklinisch geschätzter Blutverlust ca. 400 mL. Weiter.";
        sc.injuries = new[] { new ScenarioInjury { injuryId = "schnittverletzung_unterarm_links", severity = 1 } };
        ScenarioGenerator.AddInjuries(sc, new[] { new ScenarioInjury { injuryId = "schnittverletzung_unterarm_rechts", severity = 1 } }, defs, mech, 30);
        Check(sc.description.Split(new[] { "Präklinisch" }, StringSplitOptions.None).Length == 2 && sc.description.EndsWith("Weiter."), "Satz ersetzt: " + sc.description);
    }

    static void LigamentInjuryChecks()
    {
        // Hüfte: 5,70 kN neutral, −34 % bei +30° Beugung, −18 % bei 10° Adduktion, keine Erhöhung bei Abduktion
        Check(Math.Abs(Biomechanics.HipTolerance(90, 0) - 5700) < 1e-6, "Hüfte neutral 5,70 kN");
        Check(Math.Abs(Biomechanics.HipTolerance(120, 0) - 5700 * 0.66) < 1e-6 && Math.Abs(Biomechanics.HipTolerance(90, 10) - 5700 * 0.82) < 1e-6, "Hüfte Haltung");
        Check(Biomechanics.HipTolerance(60, -10) == 5700 && Biomechanics.HipTolerance(200, 60) == 5700 * 0.3 * 0.3, "Hüfte Grenzen");
        int idx;
        double ratio = Biomechanics.MaxRatio(new List<double> { 1000, -4000, 3000 }, new List<double> { 5700, 5700, 2000 }, out idx);
        Check(idx == 2 && Math.Abs(ratio - 1.5) < 1e-9, "größtes Verhältnis");
        // Zug längs des Femurs luxiert die Hüfte nicht nach hinten, und gestreckt (Sturz auf die Füße) gilt das Kriterium nicht
        Check(Biomechanics.MaxRatio(new List<double> { -9000, -4000 }, new List<double> { 5700, 5700 }, out idx) == 0 && idx == -1, "Zug zählt nicht");
        Check(Biomechanics.HipTolerance(30, 0) == 0 && Biomechanics.MaxRatio(new List<double> { 20000 }, new List<double> { Biomechanics.HipTolerance(30, 0) }, out idx) == 0, "Hüfte gestreckt: kein Kriterium");
        Check(Biomechanics.MaxPos(new List<double> { -9, 4, 2 }) == 4 && Biomechanics.MaxPos(new List<double> { -9 }) == 0, "größter Druck");
        // NIC: konstante Relativbeschleunigung 10 m/s² über 150 ms → 0,2·10 + 1,5² = 4,25; Vorverlagerung (frontal) zählt nicht
        double dt = 1e-4; var lin = new List<double>(); var neg = new List<double>();
        for (int i = 0; i <= 1500; i++) { lin.Add(10 * i * dt); neg.Add(-10 * i * dt); }
        double nic = Biomechanics.Nic(lin, dt);
        Check(Math.Abs(nic - 4.25) < 0.3, $"NIC linear {nic:F2}");
        Check(Biomechanics.Nic(neg, dt) < 0.5, "Protraktion ohne NIC");
        // Heckanprall-ähnlich: T1 Halbsinus 5 g über 100 ms, Kopf 40 ms später → Größenordnung der Schlittenversuche (NIC 5–25)
        Func<double, double> vT1 = t => t <= 0 ? 0 : t >= 0.1 ? 2 * 49.05 * 0.1 / Math.PI : 49.05 * 0.1 / Math.PI * (1 - Math.Cos(Math.PI * t / 0.1));
        var rear = new List<double>();
        for (int i = 0; i <= 1500; i++) rear.Add(vT1(i * dt) - vT1(i * dt - 0.04));
        double nicRear = Biomechanics.Nic(rear, dt);
        Check(nicRear > 5 && nicRear < 25, $"NIC Heckanprall {nicRear:F1}");
        // Heckanprall-Puls: Euro-NCAP-Pulse „mittel“ und „hoch“ getroffen (Δv / mittlere Beschleunigung = 91 bzw. 108 ms)
        double T1p, a1p, T2p, a2p;
        Biomechanics.RearPulse(15.65, out T1p, out a1p); Biomechanics.RearPulse(24.45, out T2p, out a2p);
        Check(Math.Abs(a1p - 47.85) < 1e-9 && Math.Abs(a2p - 63.15) < 1e-9 && Math.Abs(T1p - 0.0909) < 0.001 && Math.Abs(T2p - 0.1075) < 0.001, $"Heckpuls {T1p * 1000:F0}/{T2p * 1000:F0} ms");
        // NIC für den Halbsinus des mittleren Pulses, Kopf 40 ms verzögert: im Bereich der Schlittenversuche
        double Tm = T1p, dvm = 15.65 / 3.6;
        Func<double, double> vSled = t => t <= 0 ? 0 : t >= Tm ? dvm : dvm * (1 - Math.Cos(Math.PI * t / Tm)) / 2;
        var rearM = new List<double>();
        for (int i = 0; i <= 1500; i++) rearM.Add(vSled(i * dt) - vSled(i * dt - 0.04));
        double nicM2 = Biomechanics.Nic(rearM, dt);
        Check(nicM2 > 5 && nicM2 < 40, $"NIC mittlerer Heckpuls {nicM2:F1}");
        // Daten: Messgrößen mit Kurve und Quellen, Verletzungen in der Datenbank
        var risk = Risk;
        var db = Injuries;
        foreach (var id in new[] { "Hüfte rechts.Belastung", "Hüfte links.Belastung", "Sprunggelenk rechts.Inversion", "Sprunggelenk links.Inversion", "HWS.NIC" })
        {
            var m = risk.metrics.FirstOrDefault(x => x.id == id);
            Check(m != null && m.sources.Length > 0 && m.curve.type != "none", id);
        }
        var nicM = risk.metrics.First(x => x.id == "HWS.NIC");
        Check(Math.Abs(InjuryRisk.Probability(nicM.curve, 16.7) - 0.10) < 0.01 && Math.Abs(InjuryRisk.Probability(nicM.curve, 23.3) - 0.30) < 0.01, "NIC-Kurve durch Linders Punkte");
        var hip = risk.metrics.First(x => x.id == "Hüfte rechts.Belastung");
        Check(Math.Abs(InjuryRisk.Probability(hip.curve, 1.0) - 0.5) < 1e-6 && InjuryRisk.Probability(hip.curve, 0.75) < 0.2, "Hüftkurve");
        var ank = risk.metrics.First(x => x.id == "Sprunggelenk rechts.Inversion");
        Check(InjuryRisk.Probability(ank.curve, 20.5) < 0.01 && Math.Abs(InjuryRisk.Probability(ank.curve, 48) - 0.5) < 1e-6, "Inversionskurve");
        foreach (var l in risk.injuries.Where(x => x.injuryId.StartsWith("hueft") || x.injuryId.StartsWith("aussenband") || x.injuryId == "hws_distorsion"))
        {
            Check(db.injuries.Any(x => x.id == l.injuryId), "Verletzung fehlt: " + l.injuryId);
            Check(risk.metrics.Any(x => x.id == l.metric) && (l.conditionMetric == "" || risk.metrics.Any(x => x.id == l.conditionMetric)), l.injuryId + ": Messgröße");
        }
        // Adduktion trennt reine Luxation (adduziert) und Luxationsfraktur (neutral/abduziert)
        var lux = risk.injuries.First(x => x.injuryId == "hueftluxation_hinten_rechts"); var frac = risk.injuries.First(x => x.injuryId == "hueftluxationsfraktur_rechts");
        Check(lux.conditionMin >= 0 && frac.conditionMax < 0, "Adduktion trennt Luxation und Luxationsfraktur");
        // Reposition: Fehlstellung verschwindet aus dem Befund, Kriterium erreichbar
        var defs = db.injuries.ToDictionary(d => d.id);
        var sc = new ScenarioDefinition { injuries = new[] { new ScenarioInjury { injuryId = "hueftluxation_hinten_rechts", severity = 0.6 },
                                                               new ScenarioInjury { injuryId = "schulterluxation_links", severity = 0.6 } } };
        var log = new List<LogEntry>();
        Func<string, List<string>> ex = region => Examination.Findings(region, sc, id => defs[id], Findings, new ExamContext { Time_s = 600, Events = log });
        Check(ex("Oberschenkel rechts").Any(x => x.Contains("verkürzt")) && ex("Arm links").Any(x => x.Contains("Epaulette")), "vor der Reposition: Fehlstellung");
        foreach (var id in new[] { "reposition_huefte", "reposition_schulter" })
        {
            var iv = Interventions.interventions.First(i => i.id == id).ToEvent();
            log.Add(new LogEntry { Time_s = 300, Tag = $"intervention:{iv.Type}:{iv.TargetCompartment ?? iv.Compound ?? ""}:{iv.Id}" });
        }
        var hipAfter = ex("Oberschenkel rechts"); var shAfter = ex("Arm links");
        Check(!hipAfter.Any(x => x.Contains("verkürzt")) && hipAfter.Any(x => x.StartsWith("Nach Reposition")), "Hüfte nach Reposition: " + string.Join(" | ", hipAfter));
        Check(!shAfter.Any(x => x.Contains("Epaulette")) && shAfter.Any(x => x.StartsWith("Nach Reposition")), "Schulter nach Reposition: " + string.Join(" | ", shAfter));
        Check(defs["hueftluxation_hinten_rechts"].criteria.Any(c => c.tags.Contains(log[0].Tag)), "Kriterium Reposition Hüfte passt zum Tag der Maßnahme");
    }

    /// <summary>Kugelgelenk: Zerlegung wie in PhysX, ohne Sprung bei gehobenem und gedrehtem Arm.</summary>
    static void SwingTwistChecks()
    {
        Func<double[], double, double[]> rot = (ax, deg) => { double h = deg * Math.PI / 360, s = Math.Sin(h); return new[] { ax[0] * s, ax[1] * s, ax[2] * s, Math.Cos(h) }; };
        Func<double[], double[], double[]> mul = (p, q) => new[] {
            p[3] * q[0] + p[0] * q[3] + p[1] * q[2] - p[2] * q[1], p[3] * q[1] - p[0] * q[2] + p[1] * q[3] + p[2] * q[0],
            p[3] * q[2] + p[0] * q[1] - p[1] * q[0] + p[2] * q[3], p[3] * q[3] - p[0] * q[0] - p[1] * q[1] - p[2] * q[2] };
        double[] X = { 1, 0, 0 }, Y = { 0, 1, 0 }, Z = { 0, 0, 1 }; double t, y, z, rx, ry, rz, t2, y2, z2;
        foreach (double a in new[] { -170.0, -90, -5, 0, 5, 90, 170 })
        {
            var q = rot(X, a); JointStops.SwingTwist(q[0], q[1], q[2], q[3], X, Y, out t, out y, out z);
            Check(Math.Abs(t + a) < 1e-9 && Math.Abs(y) < 1e-9 && Math.Abs(z) < 1e-9, $"reine Beugung {a}°: {t:0.0}°");
            q = rot(Y, a); JointStops.SwingTwist(q[0], q[1], q[2], q[3], X, Y, out t, out y, out z);
            Check(Math.Abs(y - a) < 1e-9 && Math.Abs(z) < 1e-9 && Math.Abs(t) < 1e-9, $"reine Seitwärtsdrehung {a}°: {y:0.0}°");
            q = rot(Z, a); JointStops.SwingTwist(q[0], q[1], q[2], q[3], X, Y, out t, out y, out z);
            Check(Math.Abs(z - a) < 1e-9 && Math.Abs(y) < 1e-9 && Math.Abs(t) < 1e-9, $"reine Drehung um die dritte Achse {a}°: {z:0.0}°");
        }
        // kleine Winkel: wie der Drehvektor
        var k = mul(rot(Y, 3), mul(rot(Z, -2), rot(X, 4)));
        JointStops.SwingTwist(k[0], k[1], k[2], k[3], X, Y, out t, out y, out z);
        JointStops.RotationVector(k[0], k[1], k[2], k[3], out rx, out ry, out rz); JointStops.Components(rx, ry, rz, X, Y, out t2, out y2, out z2);
        Check(Math.Abs(t - t2) < 0.15 && Math.Abs(y - y2) < 0.15 && Math.Abs(z - z2) < 0.15, $"kleine Winkel wie der Drehvektor: {t:0.00}/{t2:0.00}, {y:0.00}/{y2:0.00}, {z:0.00}/{z2:0.00}");
        // Arm 165° gebeugt und dabei zunehmend gedreht: Der Drehvektor springt, die Zerlegung bleibt stetig; Beugung 165° erhalten
        double jumpRv = 0, jumpSt = 0, lastRv = 0, lastSt = 0; bool first = true;
        for (double r = 0; r <= 85; r += 1)
        {
            var q = mul(rot(X, 165), rot(Z, r));   // q = Twist · Swing (Kind zuerst, wie Unity das Gelenk anlegt)
            JointStops.SwingTwist(q[0], q[1], q[2], q[3], X, Y, out t, out y, out z);
            JointStops.RotationVector(q[0], q[1], q[2], q[3], out rx, out ry, out rz); JointStops.Components(rx, ry, rz, X, Y, out t2, out y2, out z2);
            Check(Math.Abs(t + 165) < 1e-6 && Math.Abs(Math.Sqrt(y * y + z * z) - r) < 1e-6, $"165° gebeugt, {r}° gedreht → {t:0.0}°, gekippt {Math.Sqrt(y * y + z * z):0.0}°");
            if (!first) { jumpSt = Math.Max(jumpSt, Math.Abs(t - lastSt)); jumpRv = Math.Max(jumpRv, Math.Abs(t2 - lastRv)); }
            first = false; lastSt = t; lastRv = t2;
        }
        Check(jumpSt < 1e-6, "Zerlegung stetig");
        var up = mul(rot(X, 165), rot(new[] { 0, 0.8, 0.6 }, 72));   // gehobener Arm, 72° um eine schräge Achse gekippt
        JointStops.RotationVector(up[0], up[1], up[2], up[3], out rx, out ry, out rz); JointStops.Components(rx, ry, rz, X, Y, out t2, out y2, out z2);
        JointStops.SwingTwist(up[0], up[1], up[2], up[3], X, Y, out t, out y, out z);
        Console.WriteLine($"        Arm 165° gebeugt, 72° schräg gekippt: Drehvektor {t2:0}/{y2:0}/{z2:0}°, PhysX {t:0}/{y:0}/{z:0}°");
        Check(Math.Abs(t + 165) < 1e-6 && Math.Abs(t2 + 165) > 20, "Beugung bleibt erhalten, im Drehvektor nicht");
        // durchgehender Winkel über ±180° hinweg
        double run = 0; bool smooth = true;
        for (double w = 0; w <= 400; w += 7) { var q = rot(X, w); JointStops.SwingTwist(q[0], q[1], q[2], q[3], X, Y, out t, out y, out z); double next = JointStops.Unwrap(t, run); if (Math.Abs(next - run) > 7.001) smooth = false; run = next; }
        Check(smooth && run < -395, $"Beugung läuft über 180° durch ({run:0}°)");
    }

    static void JointStopChecks()
    {
        var f = Load<JointRangeFile>("joint_ranges.json");
        var knee = f.joints.First(e => e.name == "Knie"); var ankle = f.joints.First(e => e.name == "Sprunggelenk");
        Check(knee.stops != null && ankle.stops != null, "Anschlagsdaten für Knie und Sprunggelenk");
        foreach (var e in f.joints.Where(x => x.stops != null))
            Check(f.sources.Any(s => s.id == e.stops.sourceId) && !string.IsNullOrEmpty(e.stops.note), e.name + ": Quelle der Anschlagsteifigkeit");
        // Zahlen aus den Versuchen nachrechnen: Knie 112 Nm bei 10° Biegung, Rand 5°; Inversion 21 Nm bei 38°, Rand 20,5° (4 Nm)
        Check(Math.Abs(knee.stops.abd - 112 / (5 * Math.PI / 180)) < 1, $"Knie seitlich {knee.stops.abd} Nm/rad");
        Check(Math.Abs(ankle.stops.abd - 17 / (17.5 * Math.PI / 180)) < 0.2, $"Inversion {ankle.stops.abd} Nm/rad");
        Check(ankle.stops.add > ankle.stops.abd && ankle.stops.ext > ankle.stops.flex, "Eversion steifer als Inversion, Plantarflexion steifer als Dorsalextension");
        // Moment am Versagenspunkt aus der Steifigkeit: Inversion 4 Nm + k·(38° − 20,5°) ≈ 21 Nm
        Check(Math.Abs(4 + ankle.stops.abd * 17.5 * Math.PI / 180 - 21) < 0.2, "Inversion: 21 Nm bei 38°");

        // Aufteilung Unity/Treiber: Unity die weichere Seite, Standard dort, wo nichts gemessen ist
        var st = JointRange.StopSet(ankle, 100, 0.01);
        Check(st.Measured && Math.Abs(st.KUnityX - ankle.stops.flex) < 1e-9 && Math.Abs(st.KUnityYZ - ankle.stops.abd) < 1e-9, "Unity: weichere Seite je Achse");
        var hip = JointRange.StopSet(f.joints.First(e => e.name == "Hüfte"), 500, 0.3);
        Check(!hip.Measured && hip.KFlex == 500 && hip.KUnityYZ == 500, "Hüfte ohne Messung: Standard");
        Check(Math.Abs(st.C(100) - Math.Sqrt(100 * 0.01)) < 1e-12, "Dämpfung bei Dämpfungsgrad 0,5");
        // Treibermoment: steifere Seite ergänzt Unity genau auf ihre Steifigkeit; ohne Überschreitung nichts
        double over = 5;   // Grad jenseits der Grenze, Unity-Grenze = anatomische Grenze
        double extra = JointRange.ExtraStopMoment(st.KAdd, st.KUnityYZ, 0, 0, over, over, 0);
        Check(Math.Abs(extra + st.KUnityYZ * over * Math.PI / 180 - st.KAdd * over * Math.PI / 180) < 1e-9, "Eversion: Unity + Treiber = gemessene Steifigkeit");
        Check(JointRange.ExtraStopMoment(st.KAbd, st.KUnityYZ, 1, 1, 0, 0, 3) == 0, "im Umfang kein Anschlagmoment");
        // engere Seite vor der Unity-Grenze: volle Steifigkeit der Seite
        Check(Math.Abs(JointRange.ExtraStopMoment(200, 100, 0, 0, 2, 0, 0) - 200 * 2 * Math.PI / 180) < 1e-9, "engere Seite vor der Unity-Grenze");

        // Knie: Überstreckung reißt beide Kreuzbänder bei 33,6° / 108 Nm (Rand 1,0°); Drehung 11,3° je Richtung (Ahrens 2011)
        Check(Math.Abs(knee.stops.ext * (33.6 - knee.ext_male) * Math.PI / 180 - 108) < 0.5, $"Knie Überstreckung: 108 Nm bei 33,6° ({knee.stops.ext} Nm/rad)");
        Check(Math.Abs(knee.rot - 11.3) < 1e-9 && knee.stops.rot > 0 && knee.stops.rot < knee.stops.abd / 10, $"Knie Drehung 11,3°, viel weicher als seitlich ({knee.stops.rot} Nm/rad)");
        var ks = JointRange.StopSet(knee, 5000, 0.05, 0.02);
        Check(ks.KRot == knee.stops.rot && ks.KUnityYZ == knee.stops.rot && ks.KUnityX == knee.stops.ext && ks.KFlex == 5000,
              "Knie: Unity bekommt die Drehung (weichste Seite), Beugung ohne Messung = Standard");
        Check(Math.Abs(ks.CRot(70) - Math.Sqrt(70 * 0.02)) < 1e-12 && Math.Abs(ks.C(70) - Math.Sqrt(70 * 0.05)) < 1e-12, "Dämpfung der Drehung mit eigenem Trägheitsmoment");
        // Sprunggelenk unter Axiallast: 0 N wie ohne, 2 kN = Funk-Wert (77 Nm bei 40°), dazwischen linear, darüber gleich
        Check(Math.Abs(ankle.stops.abdLoaded * (40 - 20.5) * Math.PI / 180 - 77) < 0.2 && Math.Abs(ankle.stops.addLoaded * (41 - 13.6) * Math.PI / 180 - 142) < 0.2,
              "Sprunggelenk mit 2 kN: Inversion 77 Nm bei 40°, Eversion 142 Nm bei 41°");
        Check(st.KAbdAt(0) == st.KAbd && Math.Abs(st.KAbdAt(1000) - (st.KAbd + ankle.stops.abdLoaded) / 2) < 1e-9
              && st.KAbdAt(5000) == ankle.stops.abdLoaded && st.KAddAt(2000) == ankle.stops.addLoaded, "Axiallast: linear bis 2 kN, darüber konstant");
        Check(hip.KAbdAt(3000) == hip.KAbd && hip.KRot == 0 && hip.KUnityYZ == 500, "Hüfte: keine Lastabhängigkeit, keine eigene Drehsteifigkeit");
    }

    /// <summary>Gasmodell des Airbags: Druckspitze ohne Insassen, Auffangen eines Oberkörpers, kaum Rückprall; Volumen und Fläche passen zusammen.</summary>
    static void AirbagGasChecks()
    {
        const double dt = 1e-4;
        var empty = AirbagGas.Driver();
        for (int i = 0; i < 1500; i++) empty.Step(dt, 0);
        Check(empty.PeakOverpressure_Pa > 30e3 && empty.PeakOverpressure_Pa < 60e3 && empty.Overpressure_Pa < 500, $"Fahrerairbag ohne Insassen: Spitze {empty.PeakOverpressure_Pa / 1000:0} kPa, nach 150 ms leer");
        foreach (bool driver in new[] { true, false })
        {
            // Oberkörper (25 kg wirksam) mit 6 m/s ab 45 ms nach der Zündung
            var g = driver ? AirbagGas.Driver() : AirbagGas.Passenger();
            double x = 0, v = 6, peak = 0, deep = 0; string n = driver ? "Fahrer" : "Beifahrer";
            for (int i = 0; i < 2500; i++)
            {
                double f = g.Step(dt, x); if (i * dt < 0.045) continue;
                v -= f / 25 * dt; x += v * dt; peak = Math.Max(peak, f); deep = Math.Max(deep, x);
            }
            Check(peak > 2500 && peak < 7000, $"{n}: Kraft auf den Oberkörper {peak:0} N");
            Check(deep > 0.08 && deep < (driver ? 0.25 : 0.40), $"{n}: Weg {deep * 100:0} cm, kein Durchschlagen");
            Check(Math.Abs(v) < 0.45 * 6, $"{n}: Restgeschwindigkeit {v:0.0} m/s (das Gas ist entwichen, kein Ball)");
        }
        // Verdrängtes Volumen = Summe der Fläche über den Weg
        var d = AirbagGas.Driver(); double sum = 0; for (int i = 0; i < 2000; i++) sum += d.Contact_m2((i + 0.5) * 1e-4) * 1e-4;
        Check(Math.Abs(sum - d.Displaced_m3(0.2)) < 1e-5 && d.Contact_m2(0) == 0 && d.Contact_m2(0.2) == AirbagGas.MaxContact_m2, "Volumen passt zur Auflagefläche");
        // Heckanprall: T1 nach vorn beschleunigt; frontal nach hinten; seitlich quer
        Func<double, double, bool> rear = (fwd, all) => { var f = new List<double>(); var c = new List<double>(); for (int i = 0; i <= 1000; i++) { f.Add(fwd * i / 1000); c.Add(all * i / 1000); } return Biomechanics.RearImpact(f, c, dt); };
        Check(rear(4, 4.2) && !rear(-12, 12) && !rear(1, 7) && !rear(0.4, 0.4), "Heckanprall erkannt, frontal, seitlich und langsam nicht");
    }

    /// <summary>
    /// Halsprüfung des Hybrid III nach 49 CFR 572.33 mit den Halswerten aus joint_ranges.json: Kopf und Hals hängen kopfüber am Pendel
    /// (1,79 m), das mit 7,01 m/s (Beugung) bzw. 6,07 m/s (Streckung) auftrifft und in der Mitte der vorgegebenen Kurve verzögert wird.
    /// Ebene Rechnung mit zwei Gelenken (C7/T1, Kondylen), 0,1 ms. In Unity dieselbe Prüfung mit dem Ragdoll: Testlauf „halsprobe“.
    /// </summary>
    static void NeckPendulumChecks()
    {
        var f = Load<JointRangeFile>("joint_ranges.json");
        JointRangeEntry lo = f.joints.First(e => e.segments.Contains("Hals")), hi = f.joints.First(e => e.segments.Contains("Kopf"));
        Check(lo.tone > 0 && hi.tone > 0 && lo.toneDamping > 0 && hi.toneDamping > 0 && lo.stops.damping > 0 && hi.stops.damping > 0, "Hals: Tonus und Dämpfung hinterlegt");
        Check(Math.Abs(hi.stops.ext * (42.4 - hi.ext_male) * Math.PI / 180 - 49.5) < 0.3, $"Kopfgelenke: 49,5 Nm bei 42,4° Streckung (Nightingale 2007; {hi.stops.ext} Nm/rad)");
        var names = new[] { "Winkel (°)", "Zeit des Winkels (ms)", "Moment (Nm)", "Zeit des Moments (ms)", "Moment wieder 0 (ms)", "Winkel wieder 0 (ms)" };
        var min = new[] { new[] { 64, 57, 88.1, 47, 97, 113 }, new[] { 81, 72, 52.9, 65, 120, 147 } };
        var max = new[] { new[] { 78, 64, 108.5, 58, 107, 128 }, new[] { 106, 82, 80.0, 79, 148, 174 } };
        for (int e = 0; e < 2; e++)
        {
            var o = NeckPendulum(lo, hi, e == 1);
            for (int i = 0; i < 6; i++) Check(o[i] >= min[e][i] && o[i] <= max[e][i], $"{(e == 0 ? "Beugung" : "Streckung")}: {names[i]} {o[i]:0.0}, Vorgabe {min[e][i]}–{max[e][i]}");
        }
    }

    static double NeckStop(JointStopSet k, double q, double w, double flex_deg, double ext_deg)
    {
        double a = flex_deg * Math.PI / 180, b = ext_deg * Math.PI / 180;
        return q > a ? k.KFlex * (q - a) + k.C(k.KFlex) * w : q < -b ? k.KExt * (q + b) + k.C(k.KExt) * w : 0;
    }

    /// <summary>Ergebnis: größter Winkel (°), Zeit (ms), größtes Moment an den Kondylen (Nm), Zeit, Nulldurchgang von Moment und Winkel (ms).</summary>
    static double[] NeckPendulum(JointRangeEntry lo, JointRangeEntry hi, bool ext)
    {
        // Maße des Ragdolls (1,80 m, 78 kg) in Unity ausgelesen: Halslänge, Massen, Kopfschwerpunkt vor und über den Kondylen (in
        // Richtung der Halsachse, die am Pendel ausgerichtet ist), Trägheit um den Schwerpunkt
        const double L = 0.109, m1 = 1.29, m2 = 4.12, I1 = 0.00327, I2 = 0.0257, hx = 0.0171, hy = 0.0461, R = 1.79, dt = 1e-4, g = 9.81;
        double[] tp = ext ? new double[] { 0, 3, 10, 20, 30, 42, 46, 999 } : new double[] { 0, 3, 10, 20, 30, 38, 42, 999 };
        double[] gp = ext ? new[] { 0, 18.5, 19.2, 16.5, 13.5, 5, 0, 0 } : new[] { 0, 24, 25, 20, 15.5, 5, 0, 0 };
        JointStopSet k1 = JointRange.StopSet(lo, 0, I1 + m1 * L * L / 4), k2 = JointRange.StopSet(hi, 0, I2 + m2 * (hx * hx + hy * hy));
        double s = ext ? -1 : 1, v = ext ? 6.07 : 7.01, wb = s * v / R, tb = 0, qa = 0, qb = 0, wa = wb, wc = wb;
        double am = 0, at = 0, mm = 0, mt = 0, m0 = 0, a0 = 0; bool md = false, ad = false;
        for (int i = 0; i < 2300; i++)
        {
            double ms = i * dt * 1000; int n = 0; while (tp[n + 1] < ms) n++;
            double a = v <= 0 ? 0 : (gp[n] + (gp[n + 1] - gp[n]) * (ms - tp[n]) / (tp[n + 1] - tp[n])) * g; v -= a * dt; wb -= s * a / R * dt; tb += wb * dt;
            double q1 = qa - tb, q2 = qb - qa, r1 = wa - wb, r2 = wc - wa;
            // Haltetonus wie in Unity (SlerpTone): k · sin θ, c · cos²(θ/2) · ω
            double h1 = Math.Cos(q1 / 2), h2 = Math.Cos(q2 / 2);
            double M1 = -(lo.tone * Math.Sin(q1) + lo.toneDamping * h1 * h1 * r1 + NeckStop(k1, q1, r1, lo.flex_male, lo.ext_male));
            double M2 = -(hi.tone * Math.Sin(q2) + hi.toneDamping * h2 * h2 * r2 + NeckStop(k2, q2, r2, hi.flex_male, hi.ext_male));
            double sa = Math.Sin(qa), ca = Math.Cos(qa), sb = Math.Sin(qb), cb = Math.Cos(qb);
            double ax = L * ca, ay = -L * sa, bx = -hx * sb + hy * cb, by = -hy * sb - hx * cb;      // Weg der Punkte je Winkel
            double A11 = I1 + m1 * L * L / 4 + m2 * L * L, A12 = m2 * (ax * bx + ay * by), A22 = I2 + m2 * (hx * hx + hy * hy);
            double cx = -L * sa * wa * wa, cy = -L * ca * wa * wa, dx = (-hx * cb - hy * sb) * wc * wc, dy = (-hy * cb + hx * sb) * wc * wc, gx = -s * a, gy = -g;
            double b1 = -(m1 * (ax / 2 * (gx + cx / 2) + ay / 2 * (gy + cy / 2)) + m2 * (ax * (gx + cx + dx) + ay * (gy + cy + dy))) + M1 - M2;
            double b2 = -m2 * (bx * (gx + cx + dx) + by * (gy + cy + dy)) + M2, det = A11 * A22 - A12 * A12;
            wa += (b1 * A22 - b2 * A12) / det * dt; wc += (A11 * b2 - A12 * b1) / det * dt; qa += wa * dt; qb += wc * dt;
            double ang = s * (qb - tb) * 180 / Math.PI, m = -s * M2;
            if (ang > am) { am = ang; at = ms; ad = false; } else if (!ad && ang <= 0) { ad = true; a0 = ms; }
            if (m > mm) { mm = m; mt = ms; md = false; } else if (!md && m <= 0) { md = true; m0 = ms; }
        }
        return new[] { am, at, mm, mt, m0, a0 };
    }

    static void ThoraxModelChecks()
    {
        // Kennlinie: zweite Feder erst ab dem Einsatzpunkt; Dämpfung wächst stärker als das Tempo, Entlasten stärker als Eindrücken
        Check(ThoraxModel.Secondary(0.04) == 0 && Math.Abs(ThoraxModel.Elastic(0.05) - (6.2e3 * 0.05 + 115e3 * 0.0074)) < 1e-6, $"Federkraft 50 mm {ThoraxModel.Elastic(0.05):0} N");
        Check(ThoraxModel.Damping(0) == 0 && ThoraxModel.Damping(5) > 3 * ThoraxModel.Damping(1)
              && Math.Abs(ThoraxModel.Damping(-2) / ThoraxModel.Damping(2) - 1230.0 / 525) < 1e-9, "Dämpfung je Tempo und Richtung");
        // Kent 2004: Stempel mit ≈ 1 m/s, 1,14 kN bei 4,6 cm; Sekante etwa gerade (halbe Eindrückung, halbe Kraft)
        double k46 = ThoraxModel.RampForce(1, 0.046), k23 = ThoraxModel.RampForce(1, 0.023);
        Console.WriteLine($"        Kent, Stempel 1 m/s: 23 mm {k23:0} N, 46 mm {k46:0} N (gemessen 1140 N)");
        Check(Math.Abs(k46 / ThoraxModel.KentHubForce_N - 1) < 0.1 && Math.Abs(k23 / 570 - 1) < 0.15, "Gurttempo: Kraft wie bei Kent");
        // Anteil der Feder nach Relaxation bei 23 mm: Kent 2003 fand 0,1–0,3
        double rest = ThoraxModel.Elastic(0.023) / k23;
        Check(rest > 0.1 && rest < 0.3, $"Restkraft nach Relaxation {rest:0.00}");
        // Maxwell-Glied: bei konstanter Geschwindigkeit gegen c·v, Zeitkonstante c/k = 13,6 ms; implizit auch bei 1 ms stabil
        double fm = 0; for (int i = 0; i < 1000; i++) fm = ThoraxModel.MaxwellStep(fm, 1, 1e-4);
        Check(Math.Abs(fm - 180) < 1, $"Maxwell nach 100 ms bei 1 m/s: {fm:0} N (→ 180)");
        fm = 1000; for (int i = 0; i < 20; i++) fm = ThoraxModel.MaxwellStep(fm, 0, 1e-3);
        Check(fm > 0 && fm < 1000 * Math.Exp(-20e-3 / 0.0136) * 1.3, $"Maxwell entspannt bei 1 ms ohne Schwingen: {fm:0} N");

        // Hybrid III 50 % (49 CFR 572.34): Pendel 6,71 m/s (22 ft/s) — Brustbein 68,1 ± 4,6 mm, Kraft 5,53 ± 0,37 kN,
        // Hysterese 69–85 %. Pendelmasse 23,4 kg (572.36, Annahme der Umrechnung). Die Norm beschreibt den Dummy, abgeleitet
        // aus Kroells Leichenversuchen; als Plausibilitätsband für das Modell
        ThoraxModel.SimulateImpact(23.4, 6.71, out double f, out double d, out double hyst);
        Console.WriteLine($"        Pendel 23,4 kg / 6,71 m/s: {f / 1000:0.00} kN, {d * 1000:0.0} mm, Hysterese {hyst:P0}");
        Check(d > 0.0635 && d < 0.0727, $"Eindrückung im Prüffenster 63,5–72,7 mm: {d * 1000:0.0} mm");
        Check(f > 4.6e3 && f < 5.9e3, $"Kraft nahe 5,16–5,90 kN: {f / 1000:0.00} kN");
        // Menschliche Brust dämpft stärker als der Dummy (Patrick 1981: Kraft schon null bei noch großer Eindrückung)
        Check(hyst > 0.69 && hyst < 0.96, $"Hysterese {hyst:P0} (Dummy 69–85 %, Leiche darüber)");
        // Lobdells Versuchsbedingungen: 19,5 kg / 4,92 m/s und 23,1 kg / 7,15 m/s — schneller tiefer und kräftiger
        ThoraxModel.SimulateImpact(19.5, 4.92, out double fL, out double dL, out _);
        ThoraxModel.SimulateImpact(23.1, 7.15, out double fH, out double dH, out _);
        Console.WriteLine($"        19,5 kg / 4,92 m/s: {fL / 1000:0.00} kN, {dL * 1000:0.0} mm · 23,1 kg / 7,15 m/s: {fH / 1000:0.00} kN, {dH * 1000:0.0} mm");
        // Lobdells eigenes Modell gibt hier 3,04 kN / 47,8 mm und 5,34 kN / 67,2 mm; das angepasste soll dabei bleiben (≤ 12 %)
        Check(Math.Abs(fL / 3040 - 1) < 0.12 && Math.Abs(dL / 0.0478 - 1) < 0.12 && Math.Abs(fH / 5340 - 1) < 0.12 && Math.Abs(dH / 0.0672 - 1) < 0.12, "Stöße wie im Lobdell-Modell");
        Check(fH > fL && dH > dL && dH < RagdollBuilder_MaxChest, "schnellerer Stoß: mehr Kraft und Eindrückung, unter dem harten Anschlag 12 cm");
        // Gurt: Kent 2004 am selben Brustkorb — Stempel 1,14 kN, Schräggurt 2,28 kN für 4,6 cm → halbe Gurtkraft am Brustbein.
        // Risiko: Kent & Patrie 2005 — 50 % schwere Verletzung bei 41,7 % Eindrückung mit 35 J. (43 % mit 30, 33 % mit 70 J.)
        var cd = Risk.metrics.First(m => m.id == "Thorax.D").curve;
        Func<double, double, double> kp = (age, pct) => 1 / (1 + Math.Exp(9.3189 - 0.0474 * age - 0.1838 * pct));
        foreach (var mm in new[] { 40.0, 60, 80, 100 })
            Check(Math.Abs(InjuryRisk.Probability(cd, mm) - kp(35, mm / 2.29)) < 0.003, $"Eindrückung {mm} mm: {InjuryRisk.Probability(cd, mm):P1} (Kent & Patrie {kp(35, mm / 2.29):P1})");
        Check(Math.Abs(kp(30, 43) - 0.5) < 0.02 && Math.Abs(kp(70, 33) - 0.5) < 0.03, "Koeffizienten geben die veröffentlichten 50-%-Punkte");
        Check(Math.Abs(ThoraxModel.BeltSternumShare - 0.5) < 1e-12, $"Gurtanteil am Brustbein {ThoraxModel.BeltSternumShare:0.00}");
    }
    const double RagdollBuilder_MaxChest = 0.12;   // RagdollBuilder.MaxChestDeflection_m (Unity-Code, hier nicht kompiliert)

    static void SegmentInertiaChecks()
    {
        var f = Load<SegmentInertiaFile>("segment_inertia.json");
        var bytes = File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin"));
        var data = AnatomyFile.Read(bytes, json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var h = data.Header;
        Check(Math.Abs(f.modelHeight - h.modelHeight) < 1e-4, "segment_inertia.json passt zur body.bin (Modellhöhe)");
        Check(f.source != null && f.source.citation.Contains("de Leva"), "Quelle de Leva 1996");
        // jedes Segment außer dem Hals (keine Tabellenwerte) hat einen Eintrag
        foreach (var sg in h.segments)
            Check((f.Get(sg.name) != null) == (sg.name != "Hals"), sg.name + ": Eintrag " + (f.Get(sg.name) != null));
        foreach (var e in f.segments)
        {
            var t = e.axisTransverse; var l = e.axisLongitudinal;
            double nt = Math.Sqrt(t[0] * t[0] + t[1] * t[1] + t[2] * t[2]), nl = Math.Sqrt(l[0] * l[0] + l[1] * l[1] + l[2] * l[2]);
            Check(Math.Abs(nt - 1) < 1e-3 && Math.Abs(nl - 1) < 1e-3 && Math.Abs(t[0] * l[0] + t[1] * l[1] + t[2] * l[2]) < 1e-3, e.segment + ": Achsen orthonormal");
            Check(e.male.radiusLongitudinal > 0 && e.female.radiusTransverse > 0, e.segment + ": Radien");
        }
        // Zahlenprobe gegen die Tabelle: Oberschenkel Mann 73 kg, 1,741 m → m = 0,1416·73 kg, r = 0,329·422,2 mm
        double sc = 1.741 / f.modelHeight;
        var th = f.Get("Oberschenkel rechts");
        double m = 0.1416 * 73, Iref = m * Math.Pow(0.329 * 0.4222, 2);
        var p = SegmentInertia.Principal(th, true, m, sc);
        Check(Math.Abs(p[0] / Iref - 1) < 0.01 && Math.Abs(p[2] / Iref - 1) < 0.01, $"Oberschenkel quer {p[0]:0.000} kg·m² (Tabelle {Iref:0.000})");
        Check(Math.Abs(p[1] / (m * Math.Pow(0.149 * 0.4222, 2)) - 1) < 0.01, "Oberschenkel längs");
        // Schwerpunkt Oberschenkel bei 40,95 % von der Hüfte zum Knie
        var ts = h.segments[data.SegmentIndex("Oberschenkel rechts")];
        double fr = (th.male.com[1] - ts.joint[1]) / (ts.end[1] - ts.joint[1]);
        Check(Math.Abs(fr - 0.4095) < 0.002, $"Schwerpunkt Oberschenkel bei {fr:P1}");
        // Kopf: Schwerpunkt über den Kopfgelenken und vor ihnen; Fuß: vor und unter dem Sprunggelenk
        var hd = f.Get("Kopf"); var hs = h.segments[data.SegmentIndex("Kopf")];
        Check(hd.male.com[1] > hs.joint[1] + 0.01 && hd.male.com[2] > hs.joint[2], "Kopfschwerpunkt über und vor C0/C1");
        var ft = f.Get("Fuß rechts"); var fs = h.segments[data.SegmentIndex("Fuß rechts")];
        Check(ft.male.com[1] < fs.joint[1] && ft.male.com[2] > fs.joint[2] + 0.02, "Fußschwerpunkt vor und unter dem Sprunggelenk");
        // Fuß: Längsachse nach vorn (Ferse → Zehe), Trägheit um die Längsachse am kleinsten
        var pf = SegmentInertia.Principal(ft, true, 1, 1);
        Check(ft.axisLongitudinal[2] > 0.9 && pf[1] < pf[0] && pf[1] < pf[2], "Fuß: Längsachse nach vorn, längs am kleinsten");
        // Becken breiter als tief: um die sagittale Achse größer als um die Querachse (Zuordnung der Achsen)
        var pb = SegmentInertia.Principal(f.Get("Becken"), true, 1, 1);
        Check(pb[2] > pb[0], "Becken: sagittal > quer");
        Check(Math.Abs(SegmentInertia.AboutAxis(f.Get("Becken"), true, 1, 1, new double[] { 1, 0, 0 }) - pb[0]) < 1e-9, "Trägheit um die Querachse");
        // Körperschwerpunkt im Stand bei 54–58 % der Körperhöhe (Erwachsene ca. 55–56 %)
        foreach (var male in new[] { true, false })
        {
            double tot = 0, y = 0;
            foreach (var sg in h.segments)
            {
                double ms = male ? sg.massMale : sg.massFemale;
                var e = f.Get(sg.name);
                double cy = e != null ? (male ? e.male : e.female).com[1] : (sg.joint[1] + sg.end[1]) / 2;
                tot += ms; y += ms * cy;
            }
            double rel = (y / tot - h.floorY) / h.modelHeight;
            Check(rel > 0.53 && rel < 0.58, $"Körperschwerpunkt {(male ? "Mann" : "Frau")} bei {rel:P1} der Höhe");
        }
    }

    static void LigamentForceChecks()
    {
        // Kennlinie (Blankevoort 1991): schlaff 0, stetig am Ende des Fußbereichs, danach linear mit k·L0
        double k = 300e3, L0 = 0.035, e2 = 2 * LigamentMechanics.SpreadStrain;
        Check(LigamentMechanics.Force(-0.1, k, L0) == 0 && LigamentMechanics.Force(0, k, L0) == 0, "schlaffes Band ohne Kraft");
        Check(Math.Abs(LigamentMechanics.Force(e2 - 1e-9, k, L0) - LigamentMechanics.Force(e2 + 1e-9, k, L0)) < 1e-3, "Kennlinie stetig");
        Check(Math.Abs(LigamentMechanics.Force(0.15, k, L0) - LigamentMechanics.Force(0.10, k, L0) - k * L0 * 0.05) < 1e-6, "linearer Bereich mit k·L0");
        Check(Math.Abs(LigamentMechanics.Strain(0.11, 0.10) - 0.1) < 1e-12, "Dehnung");

        // Bänder mit Kriterium: je Seite VKB, HKB, Innen- und Außenband, ATFL, CFL (Deltaband und Lig. iliofemorale ohne Steifigkeit)
        var geo = Load<LigamentGeometryFile>("ligaments.json");
        var specs = LigamentMechanics.Specs(geo, Tissues);
        Check(specs.Count == 12, "12 Bänder mit Kraftkriterium, gefunden " + specs.Count);
        Check(!specs.Any(x => x.Geometry.tissueId == "band_deltoid" || x.Geometry.tissueId == "band_iliofemoral"), "Bänder ohne Steifigkeit ausgelassen");
        var risk = Risk;
        foreach (var sp in specs)
        {
            string w = sp.Metric;
            // Bruchdehnung aus Bruchlast und Steifigkeit: Größenordnung der Versuche (10–45 %)
            double ef = LigamentMechanics.FailureStrain(sp, sp.Geometry.referenceLength * 1.0);
            Check(ef > 0.08 && ef < 0.45, $"{w}: Bruchdehnung {ef:P0}");
            Check(Math.Abs(LigamentMechanics.Force(ef, sp.Stiffness_N_per_m, sp.Geometry.referenceLength) - sp.FailureLoad_N) < 1e-6 * sp.FailureLoad_N, w + ": Bruchlast bei der Bruchdehnung");
            // Bezugslänge: Ruhelage liegt im Bewegungsumfang, also nicht länger
            Check(sp.Geometry.referenceLength >= sp.Geometry.restLength - 1e-6, w + ": Ruhelage länger als die Bezugslänge");
            var m = risk.metrics.FirstOrDefault(x => x.id == w);
            Check(m != null && m.curve.type == "normal" && m.curve.mu == 1 && m.sources.Length >= 2, w + ": Messgröße mit Kurve und Quellen");
            if (m != null && sp.FailureLoadSd_N > 0) Check(Math.Abs(m.curve.sigma - sp.FailureLoadSd_N / sp.FailureLoad_N) < 0.002, w + ": Streuung = SD der Bruchlast");
            Check(risk.injuries.Any(l => l.metric == w && (l.injuryId.StartsWith("kniebandverletzung_") || l.injuryId.StartsWith("aussenbandruptur_osg_"))), w + ": Verletzung verknüpft");
        }
        var vkb = specs.First(x => x.Metric == "Knie rechts.VKB"); var hkb = specs.First(x => x.Metric == "Knie rechts.HKB");
        Check(vkb.ShearSign == 1 && hkb.ShearSign == -1 && specs.Count(x => x.ShearSign != 0) == 4, "nur Kreuzbänder tragen Scherkraft");
        // Kraft des Gelenks auf die Tibia nach vorn (Armaturenbrett schiebt sie nach hinten) belastet das HKB, nach hinten das VKB
        Check(Math.Abs(LigamentMechanics.ShearForce(hkb, 1000) - 950) < 1e-9 && LigamentMechanics.ShearForce(vkb, 1000) == 0, "Schub nach hinten → HKB 95 %");
        Check(Math.Abs(LigamentMechanics.ShearForce(vkb, -1000) - 860) < 1e-9 && LigamentMechanics.ShearForce(hkb, -1000) == 0, "Schub nach vorn → VKB 86 %");
        // schwächstes Band am Sprunggelenk ist das ATFL (Attarian 1985, Siegler 1988)
        Check(specs.First(x => x.Metric == "Sprunggelenk rechts.ATFL").FailureLoad_N < specs.First(x => x.Metric == "Sprunggelenk rechts.CFL").FailureLoad_N, "ATFL schwächer als CFL");

        // Geometrie: Knie dreht um die Epikondylenachse (2–4 cm über dem Gelenkspalt)
        var bytes = File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin"));
        var data = AnatomyFile.Read(bytes, json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        foreach (var side in new[] { "rechts", "links" })
        {
            var sh = data.Header.segments[data.SegmentIndex("Unterschenkel " + side)];
            Check(sh.pivot != null && sh.pivot.Length == 3 && sh.pivot[1] - sh.joint[1] > 0.02 && sh.pivot[1] - sh.joint[1] < 0.04, "Knie " + side + ": Drehpunkt über dem Gelenkspalt");
            foreach (var g in geo.ligaments.Where(x => x.childSegment == "Unterschenkel " + side))
                Check(Math.Abs(g.pivot[1] - sh.pivot[1]) < 1e-4, g.mesh + ": Geometrie mit dem Knie-Drehpunkt erzeugt");
        }
        // Dehnung bei Beugung um die Querachse (Kniebeugung +, rechtshändig um +x): VKB spannt sich bei Überstreckung, das HKB
        // nicht; Kollateralbänder bleiben beim normalen Beugen schlaff (keine Verletzung durch Hinsetzen)
        Func<string, double, double> strainAt = (mesh, flex) =>
        {
            var g = geo.ligaments.First(x => x.mesh == mesh);
            double a = flex * Math.PI / 180, c = Math.Cos(a), s = Math.Sin(a);
            double py = g.childPoint[1] - g.pivot[1], pz = g.childPoint[2] - g.pivot[2];
            double bx = g.childPoint[0], by = g.pivot[1] + py * c - pz * s, bz = g.pivot[2] + py * s + pz * c;
            double dx = bx - g.parentPoint[0], dy = by - g.parentPoint[1], dz = bz - g.parentPoint[2];
            return LigamentMechanics.Strain(Math.Sqrt(dx * dx + dy * dy + dz * dz), g.referenceLength);
        };
        Check(strainAt("right anterior cruciate ligament", -25) > 0.03, $"VKB bei 25° Überstreckung gespannt ({strainAt("right anterior cruciate ligament", -25):P1})");
        Check(strainAt("right posterior cruciate ligament", -25) < 0, "HKB bei Überstreckung schlaff");
        Check(strainAt("right posterior cruciate ligament", 90) > strainAt("right posterior cruciate ligament", 0), "HKB in Beugung straffer als in Streckung");
        foreach (var f in new[] { 0.0, 30, 60, 90 })
            Check(strainAt("right tibial collateral ligament", f) <= 0 && strainAt("right fibular collateral ligament", f) <= 0, $"Kollateralbänder bei {f}° Beugung nicht gedehnt");

        // Kniewinkel und Inversion sind nur Ersatz: mit Bandkraft entfällt die Verknüpfung (sonst doppelt gezählt)
        foreach (var l in risk.injuries.Where(x => (x.injuryId.StartsWith("kniebandverletzung_") && x.metric.StartsWith("Knie") && !specs.Any(sp => sp.Metric == x.metric))
                                                || (x.injuryId.StartsWith("aussenbandruptur_osg_") && x.metric.EndsWith("Inversion"))))
            Check(!string.IsNullOrEmpty(l.unlessMetric) && specs.Any(sp => sp.Metric == l.unlessMetric), l.injuryId + "/" + l.metric + ": Ersatzkriterium ohne unlessMetric");
        var setup = new CrashSetup { MechanismId = "pkw_frontal", Rescue_min = 15 };
        Func<List<CrashMeasurement>, double> pKnee = meas => { double q; return InjuryRisk.BuildScenario(Risk, Mechanisms, Injuries.injuries, meas, setup, 3).InjuryProbability.TryGetValue("kniebandverletzung_rechts", out q) ? q : 0; };
        var bend = new CrashMeasurement { metric = "Knie rechts.Biegung", value = 40 };
        double onlyAngle = pKnee(new List<CrashMeasurement> { bend });
        double withForce = pKnee(new List<CrashMeasurement> { bend, new CrashMeasurement { metric = "Knie rechts.VKB", value = 0.2 } });
        Check(onlyAngle > 0.5 && withForce < 0.01, $"Kniewinkel nur ohne Bandkraft ({onlyAngle:P0} → {withForce:P1})");
        double rupture = pKnee(new List<CrashMeasurement> { new CrashMeasurement { metric = "Knie rechts.VKB", value = 1.3 } });
        Check(rupture > 0.9, $"VKB über der Bruchlast → Knieverletzung ({rupture:P0})");
        // Röntgenblick: Bruchlast im Text
        Check(TissueDatabase.Summary(Tissues.Get("band_vkb")).Contains("reißt bei ≈ 1810 N"), "Text: " + TissueDatabase.Summary(Tissues.Get("band_vkb")));
    }

    static void HandFootSegmentChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var h = data.Header;
        var J = h.joints.ToDictionary(j => j.name, j => j.pos);
        var skin = data.Meshes[0]; int n = skin.Positions.Length / 3;
        // Summe der Massenanteile unverändert (de Leva: Mann 100 %, Frau 100 %)
        Check(Math.Abs(h.segments.Sum(x => x.massMale) - 1) < 0.002 && Math.Abs(h.segments.Sum(x => x.massFemale) - 1) < 0.002,
              $"Massen {h.segments.Sum(x => x.massMale):P2} / {h.segments.Sum(x => x.massFemale):P2}");
        foreach (var side in new[] { "rechts", "links" })
        {
            int iUA = data.SegmentIndex("Unterarm " + side), iH = data.SegmentIndex("Hand " + side);
            int iUS = data.SegmentIndex("Unterschenkel " + side), iF = data.SegmentIndex("Fuß " + side);
            Check(iH > iUA && iF > iUS, side + ": Hand/Fuß nach ihren Eltern");
            var hand = h.segments[iH]; var fuss = h.segments[iF];
            Check(hand.parent == "Unterarm " + side && fuss.parent == "Unterschenkel " + side, side + ": Eltern");
            Check(hand.region == h.segments[iUA].region && fuss.region == h.segments[iUS].region, side + ": Region wie das Elternsegment");
            Check(Math.Abs(hand.massMale - 0.0061) < 1e-6 && Math.Abs(fuss.massMale - 0.0137) < 1e-6 && Math.Abs(h.segments[iUA].massMale + hand.massMale - 0.0223) < 1e-4
                  && Math.Abs(h.segments[iUS].massMale + fuss.massMale - 0.057) < 1e-4, side + ": Massen de Leva");
            Check(h.segments[iUA].end.SequenceEqual(J["Handgelenk " + side]), side + ": Unterarm endet am Handgelenk");
            // Achsen des Handgelenks: senkrecht zueinander, Handfläche zeigt in der Ruhelage nach vorn, Daumen außen
            var fa = hand.flexAxis; var sa = hand.secondAxis; var ra = hand.radialAxis;
            Check(fa != null && fa.Length == 3 && sa != null && ra != null, side + ": Achsen des Handgelenks");
            Check(Math.Abs(fa[0] * sa[0] + fa[1] * sa[1] + fa[2] * sa[2]) < 1e-4 && sa[2] > 0.5 && ra[0] * (side == "rechts" ? 1 : -1) > 0.5, side + ": Achsenlage");
            // Haut: Fingerspitze → Hand, Unterarmmitte → Unterarm; Ferse/Sohle → Fuß, Wade → Unterschenkel
            Func<float[], int> nearestDom = pt =>
            {
                int best = -1; double bd = 1e9;
                for (int i = 0; i < n; i++)
                {
                    double dx = skin.Positions[3 * i] - pt[0], dy = skin.Positions[3 * i + 1] - pt[1], dz = skin.Positions[3 * i + 2] - pt[2], d = dx * dx + dy * dy + dz * dz;
                    if (d < bd) { bd = d; best = i; }
                }
                return SkinMarks.DominantSegment(skin.Bones, skin.Weight0, best);
            };
            float[] el = J["Ellbogen " + side], wr = J["Handgelenk " + side];
            Check(nearestDom(J["Fingerspitze " + side]) == iH && nearestDom(J["Ferse " + side]) == iF && nearestDom(J["Zehe " + side]) == iF, side + ": Haut an Hand/Fuß");
            Check(nearestDom(new[] { (el[0] + wr[0]) / 2, (el[1] + wr[1]) / 2, (el[2] + wr[2]) / 2 }) == iUA, side + ": Unterarmmitte");
            float[] kn = J["Knie " + side], an = J["Sprunggelenk " + side];
            Check(nearestDom(new[] { (kn[0] + an[0]) / 2, (kn[1] + an[1]) / 2, (kn[2] + an[2]) / 2 }) == iUS, side + ": Wade");
            string en = side == "rechts" ? "right" : "left";
            Check(data.Meshes.First(m => m.Info.name == en + " calcaneus").Info.segment == iF && data.Meshes.First(m => m.Info.name == en + " talus").Info.segment == iF, side + ": Fußwurzel am Fuß");
            Check(data.Meshes.First(m => m.Info.name == en + " tibia").Info.segment == iUS && data.Meshes.First(m => m.Info.name == en + " radius").Info.segment == iUA, side + ": Tibia, Radius bleiben");
            Check(data.Meshes.First(m => m.Info.name == en + " scaphoid").Info.segment == iH, side + ": Handwurzel an der Hand");
            // Schematische Bänder: jedes verbindet die beiden Segmente seines Gelenks und gehört zur Ebene „ligament“
            foreach (var lig in new[] { ("tibial collateral ligament", "Oberschenkel", "Unterschenkel"), ("anterior cruciate ligament", "Oberschenkel", "Unterschenkel"),
                                        ("anterior talofibular ligament", "Unterschenkel", "Fuß"), ("calcaneofibular ligament", "Unterschenkel", "Fuß"), ("iliofemoral ligament", "Becken", "Oberschenkel") })
            {
                var m = data.Meshes.FirstOrDefault(x => x.Info.name == en + " " + lig.Item1);
                Check(m != null && m.Info.layer == "ligament" && m.Bones != null, side + ": Band " + lig.Item1);
                int a = data.SegmentIndex(lig.Item2 == "Becken" ? "Becken" : lig.Item2 + " " + side), b = data.SegmentIndex(lig.Item3 + " " + side);
                var used = new HashSet<int>();
                for (int v = 0; v < m.Bones.Length / 2; v++) used.Add(SkinMarks.DominantSegment(m.Bones, m.Weight0, v));
                Check(used.SetEquals(new[] { a, b }), side + ": " + lig.Item1 + " verbindet " + lig.Item2 + " und " + lig.Item3);
            }
        }
    }

    static void NeckSegmentChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var h = data.Header;
        int iT = data.SegmentIndex("Thorax"), iH = data.SegmentIndex("Hals"), iK = data.SegmentIndex("Kopf");
        Check(iH >= 0 && iT < iH && iH < iK, "Reihenfolge Thorax → Hals → Kopf (Eltern vor Kindern)");
        var hals = h.segments[iH]; var kopf = h.segments[iK];
        Check(hals.parent == "Thorax" && kopf.parent == "Hals", "Eltern: Hals am Thorax, Kopf am Hals");
        var c7 = h.joints.First(j => j.name == "C7/T1").pos; var c0 = h.joints.First(j => j.name == "C0/C1").pos;
        double len = c0[1] - c7[1];
        Console.WriteLine($"        Hals {len * 100:0.0} cm (C7/T1 → C0/C1), Massen Kopf {kopf.massMale:P2} + Hals {hals.massMale:P2} = {kopf.massMale + hals.massMale:P2}");
        Check(len > 0.07 && len < 0.13, "Halslänge 7–13 cm");
        Check(Math.Abs(kopf.massMale + hals.massMale - 0.0694) < 0.0002 && Math.Abs(kopf.massFemale + hals.massFemale - 0.0668) < 0.0002, "Kopf + Hals = Kopf mit Hals nach de Leva");
        Check(hals.massMale / (kopf.massMale + hals.massMale) > 0.2 && hals.massMale / (kopf.massMale + hals.massMale) < 0.27, "Halsanteil wie Hybrid III (1,54 von 6,44 kg)");
        // Haut in Halsmitte gehört dem Hals
        var skin = data.Meshes[0]; int n = skin.Positions.Length / 3, inMid = 0, halsDom = 0;
        float ym = (c7[1] + c0[1]) / 2;
        for (int i = 0; i < n; i++)
        {
            // Seiten und Nacken; vorn unter dem Kinn (Mundboden) bewegt sich die Haut mit dem Unterkiefer und bleibt am Kopf
            if (Math.Abs(skin.Positions[3 * i + 1] - ym) > 0.015 || Math.Abs(skin.Positions[3 * i]) > 0.07 || skin.Positions[3 * i + 2] - c7[2] > 0.05 || c7[2] - skin.Positions[3 * i + 2] > 0.09) continue;
            inMid++;
            if (SkinMarks.DominantSegment(skin.Bones, skin.Weight0, i) == iH) halsDom++;
        }
        Console.WriteLine($"        Halsmitte: {halsDom} von {inMid} Hautecken am Hals");
        Check(inMid > 50 && halsDom > 0.9 * inMid, "Haut an Seiten und Nacken der Halsmitte hängt am Hals");
        foreach (var name in new[] { "atlas", "axis", "fifth cervical vertebra" })
            Check(data.Meshes.First(m => m.Info.name == name).Info.segment == iH, name + " gehört zum Hals");
        Check(data.Meshes.First(m => m.Info.name == "mandible").Info.segment == iK, "Unterkiefer bleibt am Kopf");
        Check(SkinMarks.ExamRegion("Hals") == "Kopf", "Hals wird mit dem Kopf untersucht");
    }

    static AnatomyData _body;
    static AnatomyData Body()
    {
        if (_body == null)
            _body = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
            {
                var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
                using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
            });
        return new AnatomyData { Header = _body.Header, Meshes = new List<AnatomyMeshData>(_body.Meshes) };
    }

    static int OpenEdges(int[] idx)
    {
        var c = new Dictionary<long, int>();
        for (int k = 0; k < idx.Length; k += 3) for (int j = 0; j < 3; j++) { int a = idx[k + j], b = idx[k + (j + 1) % 3]; long e = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; c.TryGetValue(e, out int n); c[e] = n + 1; }
        return c.Values.Count(v => v == 1);
    }

    static void OpenWoundMeshes()
    {
        var data = Body(); var skin = data.Meshes[0]; float scale = 1.75f / data.Header.modelHeight; var f = Load<InjuryVisualsFile>("injury_visuals.json");
        int all = (skin.Info.submeshes[0] + skin.Info.submeshes[1]) / 3, tc = skin.Info.submeshes[0] / 3;
        var nrm = SkinMarks.VertexNormals(skin.Positions, skin.Indices, all); var adj = SkinMarks.Adjacency(skin.Info.vertexCount, skin.Indices, tc);
        var tissue = SkinCut.TissueFromModel(data); int done = 0;
        foreach (var m in f.marks.Where(OpenWounds.IsOpen))
        {
            var p = SkinMarks.Select(data, m, scale, tc, nrm, adj); var spec = OpenWounds.Plan(data, m, p, scale);
            Check(spec != null, m.id + ": keine Schnittvorgabe"); if (spec == null) continue; done++;
            // Netz am Rand fein und weiter wasserdicht, alte Ecken unverändert, neue zwischen ihren Eltern
            var r = SkinRefine.Near(skin, spec.Start, spec.End, spec.Refine_m); Check(r != null, m.id + ": Haut nicht verfeinert"); if (r == null) continue;
            int n0 = skin.Info.vertexCount, n = r.Mesh.Info.vertexCount; Check(n > n0 && r.Mesh.Positions.Length == 3 * n && r.Mesh.Weight0.Length == n && r.Mesh.Detail.Length == 8 * n && r.Mesh.BlendShapes.All(b => b.Length == 3 * n), m.id + ": Werte je Ecke");
            if (done <= 2) Check(OpenEdges(r.Mesh.Indices) == OpenEdges(skin.Indices), m.id + ": Verfeinern hat die Haut geöffnet");
            Check(Enumerable.Range(0, 3 * n0).All(i => r.Mesh.Positions[i] == skin.Positions[i]) && Enumerable.Range(n0, n - n0).All(i => r.A[i] < i && r.B[i] < i), m.id + ": alte Ecken verschoben oder Eltern nach dem Kind");
            var mid = new[] { (spec.Start[0] + spec.End[0]) / 2, (spec.Start[1] + spec.End[1]) / 2, (spec.Start[2] + spec.End[2]) / 2 }; double longest = 0;
            for (int k = 0; k < r.Mesh.Info.submeshes[0]; k += 3) for (int j = 0; j < 3; j++) { int a = r.Mesh.Indices[k + j], b = r.Mesh.Indices[k + (j + 1) % 3]; if (Dist3(r.Mesh.Positions, a, mid) < 0.005) longest = Math.Max(longest, Dist3(r.Mesh.Positions, a, new[] { r.Mesh.Positions[3 * b], r.Mesh.Positions[3 * b + 1], r.Mesh.Positions[3 * b + 2] })); }
            Check(longest < 1.6 * spec.Refine_m, $"{m.id}: Kante am Rand {longest * 1000:F2} mm");
            var c = SkinCut.Apply(r.Mesh, spec, null, null, null, tissue); Check(c != null, m.id + ": nicht geschnitten"); if (c == null) continue;
            bool blunt = OpenWounds.Blunt(m); double dep = c.Geometry.Depth * scale;
            if (blunt && m.kind != "offene_fraktur") Check(c.Tissue.Contains((float)TissueKind.Bone), m.id + ": Platzwunde reicht nicht bis zum Knochen");
            if (m.kind == "stichwunde") Check(dep > 0.02 && spec.Bridges == 0 && spec.Ragged_m == 0, m.id + $": Stich {dep * 1000:F0} mm, glatte Ränder");
            Check(blunt == (spec.Bridges > 0 && spec.Ragged_m > 0), m.id + ": Zeichen stumpfer Gewalt");
            // Faserrichtung bzw. Farbe und Tiefe des Grunds je Wandecke
            for (int i = c.WallStart; i < c.Mesh.Info.vertexCount; i += 37) Check(c.TissueColor[4 * i + 3] >= c.WallDepth[i] - 1e-5f, m.id + ": Tiefe des Wundgrunds kleiner als die Wandecke");
            // Blutspiegel liegt zwischen Rand und Grund, Volumen plausibel
            var l = OpenWounds.Level(c, 0.5); Check(l != null && l.Thickness.Max() > 0 && l.Thickness.Max() <= c.Geometry.Depth * 0.52 && l.Tris.Length > 0, m.id + ": Blutspiegel");
            double mL = l.Volume_mL * scale * scale * scale; Check(mL > 0.02 && mL < 40, $"{m.id}: {mL:F2} mL in der Wunde");
            Check(OpenWounds.Margin(c, m, scale).Count == (blunt ? 2 : 1), m.id + ": Wundsaum");
            if (done <= 3) Console.WriteLine($"        {m.id}: {c.Length_m * scale * 100:F1} cm lang, {dep * 1000:F0} mm tief, {n - n0} neue Ecken, {c.WallTriangles} Wanddreiecke, {spec.Bridges} Brücken, halb voll {mL:F1} mL");
        }
        Check(done >= 6, $"nur {done} offene Wunden geprüft");
        // glätten ohne Schrumpfen: Kugelähnliches Organ behält sein Volumen
        var org = data.Meshes.First(x => x.Info.name == "left kidney"); var q = (float[])org.Positions.Clone(); SkinRefine.Smooth(q, org.Indices, 8);
        double v0 = BoneFracture.Volume(new BonePiece { Positions = org.Positions, Indices = org.Indices }), v1 = BoneFracture.Volume(new BonePiece { Positions = q, Indices = org.Indices }); Check(Math.Abs(v1 / v0 - 1) < 0.03, $"Glätten ändert das Volumen um {(v1 / v0 - 1) * 100:F1} %");
    }

    static double Dist3(float[] p, int i, float[] q) => Math.Sqrt((p[3 * i] - q[0]) * (p[3 * i] - q[0]) + (p[3 * i + 1] - q[1]) * (p[3 * i + 1] - q[1]) + (p[3 * i + 2] - q[2]) * (p[3 * i + 2] - q[2]));

    static void StumpFromModel()
    {
        var data = Body(); var skin = data.Meshes[0]; float scale = 1.75f / data.Header.modelHeight; var f = Load<InjuryVisualsFile>("injury_visuals.json"); var m = f.marks.First(x => x.amputation);
        int tc = skin.Info.submeshes[0] / 3; var a = SkinMarks.Amputate(data, m, scale, tc, 0.0055f / scale); var rim = StumpBuilder.Rim(a.RimEdges); Check(rim.Count > 40, $"Hautrand mit {rim.Count} Ecken");
        var o = a.PlanePoint.Select(x => (double)x).ToArray(); var n = a.PlaneNormal.Select(x => (double)x).ToArray(); var pts = rim.Select(v => new double[] { skin.Positions[3 * v], skin.Positions[3 * v + 1], skin.Positions[3 * v + 2] }).ToList();
        var segs = SkinMarks.AmputationSegments(data, m.segments); var map = StumpBuilder.Section(data, o, n, pts, segs);
        double cm2 = map.Pixel * map.Pixel * scale * scale * 1e4; Func<SectionKind, double> A = k => map.Kind.Count(x => x == (byte)k) * cm2;
        Console.WriteLine($"        Querschnitt: Muskel {A(SectionKind.Muscle):F0} cm² ({map.Muscles.Length} Muskeln), Knochen {A(SectionKind.Bone):F1} cm², Gefäße/Nerven: {string.Join(", ", map.Vessels.Select(v => v.Label + $" Ø {2000 * v.Radius * scale:F1} mm"))}");
        Check(A(SectionKind.Bone) > 3 && A(SectionKind.Bone) < 12 && A(SectionKind.Muscle) > 25 && map.Muscles.Length >= 9, "Tibia, Fibula und die Wadenmuskeln im Querschnitt");
        Check(map.Vessels.Any(v => v.Layer == "artery") && map.Vessels.Any(v => v.Layer == "nerve"), "A. tibialis posterior und N. tibialis im Querschnitt");
        var tib = StumpBuilder.Slice(data.Meshes.First(x => x.Info.name == "right tibia").Positions, data.Meshes.First(x => x.Info.name == "right tibia").Indices, o, n); Check(tib.Count >= 1, "Tibia geschnitten");
        var c = new double[3]; foreach (var p in tib[0]) for (int j = 0; j < 3; j++) c[j] += p[j] / tib[0].Count; Check(StumpBuilder.At(map, c, out _, out double edge) == SectionKind.Bone && edge > 0, "Mitte der Tibia ist Knochen");
        var s = StumpBuilder.Surface(map, skin.Positions, rim, scale); double nx = 0;
        for (int t = 0; t < s.Tris.Length; t += 3)
        {
            Func<int, int, double> P = (k, j) => s.Pos[3 * s.Tris[t + k] + j]; double ux = P(1, 0) - P(0, 0), uy = P(1, 1) - P(0, 1), uz = P(1, 2) - P(0, 2), vx = P(2, 0) - P(0, 0), vy = P(2, 1) - P(0, 1), vz = P(2, 2) - P(0, 2);
            nx += (uy * vz - uz * vy) * n[0] + (uz * vx - ux * vz) * n[1] + (ux * vy - uy * vx) * n[2];
        }
        Check(nx > 0, "Stumpf zeigt nach distal"); for (int i = 0; i < rim.Count; i++) for (int j = 0; j < 3; j++) Check(Math.Abs(s.Pos[3 * i + j] - skin.Positions[3 * rim[i] + j]) < 1e-4, "erster Ring liegt auf dem Hautrand");
        double hi = 0; for (int i = 0; i < s.Pos.Length / 3; i++) { double h = 0; for (int j = 0; j < 3; j++) h += (s.Pos[3 * i + j] - o[j]) * n[j]; hi = Math.Max(hi, Math.Abs(h) * scale); } Check(hi < 0.03, $"Relief {hi * 1000:F0} mm");
        // Knochenende: Rinde außen, Mark innen, Rinde dicker als 3 mm
        var bone = data.Meshes.First(x => x.Info.name == "right tibia"); var pv = new[] { (float)c[0], (float)c[1], (float)c[2] }; var parts = BoneFracture.Split(bone.Positions, bone.Indices, pv, a.PlaneNormal, new float[] { 1, 0, 0 }, FracturePattern.Transverse, scale, 2);
        var tip = BoneFracture.MarrowEnd(parts.Item1, pv, a.PlaneNormal, 0.05f / scale, false, 0.0048f / scale); Check(tip.Kind.Contains(3f) && tip.Kind.Contains(5f) && tip.Kind.Length == tip.Positions.Length / 3 && tip.Indices.Max() < tip.Kind.Length, "Rinde und Mark");
        double deep = 0; for (int i = 0; i < tip.Kind.Length; i++) if (tip.Kind[i] == 5) { double h = 0; for (int j = 0; j < 3; j++) h += (tip.Positions[3 * i + j] - pv[j]) * n[j]; deep = Math.Min(deep, h * scale); } Check(deep < -0.002 && deep > -0.02, $"Markhöhle {deep * 1000:F1} mm eingesunken");
    }

    static void BloodStainPhysics()
    {
        var f = Load<InjuryVisualsFile>("injury_visuals.json"); double rho = f.bloodPool.density_kg_m3, sig = f.bloodPool.surfaceTension_N_m;
        // Laan 2014: D/D0 für Blut bei 2–5 m/s etwa 2,5–4,5; wächst mit Geschwindigkeit, höchstens Re^(1/5)
        double w2 = BloodStains.Width(0.003, 2, Math.PI / 2, rho, sig) / 0.003, w5 = BloodStains.Width(0.003, 5, Math.PI / 2, rho, sig) / 0.003; Check(w2 > 2 && w5 > w2 && w5 < Math.Pow(rho * 0.003 * 5 / BloodStains.HighShearViscosity_Pa_s, 0.2), $"Ausbreitung {w2:F2} / {w5:F2}");
        Check(BloodStains.Width(0.003, 4, Math.PI / 6, rho, sig) < 0.85 * BloodStains.Width(0.003, 4, Math.PI / 2, rho, sig), "schräger Aufprall: schmaler Fleck");
        Check(BloodStains.Spines(0.004, 1, rho, sig) == 0 && BloodStains.Spines(0.004, 5, rho, sig) > BloodStains.Spines(0.003, 3, rho, sig), "Zacken nehmen mit Geschwindigkeit und Größe zu");
        // senkrecht aus 1 m Höhe: rund, Geschwindigkeit nahe √(2gh)
        var a = BloodStains.Fly(new[] { 0.1, 1.84, 0.1 }, new[] { 0.0, 0, 0 }, 0.0015, f.spurt, f.bloodPool, 0.84, 0.34, 1.025).Value; Check(!a.OnFloor && Math.Abs(a.Y - 0.84) < 1e-9 && a.Speed_m_s > 3.9 && a.Speed_m_s < Math.Sqrt(2 * 9.81), $"Fall 1 m: {a.Speed_m_s:F2} m/s"); Check(a.Length_m / a.Width_m < 1.001, "senkrechter Fleck ist rund");
        // Strahl bei 120 mmHg waagrecht aus 0,95 m: landet auf dem Boden, länglich mit W/L = sin α
        double v = SkinMarks.JetSpeed_m_s(120, rho, f.spurt.velocityCoefficient); var b = BloodStains.Fly(new[] { 0.3, 0.95, 0.0 }, new[] { v, 0, 0 }, 0.0015, f.spurt, f.bloodPool, 0.84, 0.34, 1.025).Value;
        Check(b.OnFloor && b.X > 1.5 && b.X < 0.3 + v * Math.Sqrt(2 * 0.95 / 9.81), $"Strahl landet bei {b.X:F2} m"); Check(Math.Abs(b.Width_m / b.Length_m - Math.Sin(b.Angle_deg * Math.PI / 180)) < 1e-6 && b.Angle_deg < 60, "W/L = sin α");
        double vol = Math.PI / 4 * b.Width_m * b.Length_m * b.Thickness_mm / 1000; Check(Math.Abs(vol / (4.0 / 3 * Math.PI * Math.Pow(0.0015, 3)) - 1) < 1e-6, "Fleck enthält das Volumen des Tropfens");
        Check(BloodStains.Fly(new[] { 0.0, 0.5, 0.0 }, new[] { 0.0, 0, 0 }, 0.0015, f.spurt, f.bloodPool, 0.84, 0.34, 1.025) == null, "unter der Trage: kein sichtbarer Fleck");
        Console.WriteLine($"        3-mm-Tropfen: Fleck {w2 * 3:F1} mm bei 2 m/s, {w5 * 3:F1} mm bei 5 m/s; Strahl 120 mmHg ({v:F1} m/s) landet {b.X - 0.3:F2} m weit, {b.Width_m * 1000:F1} × {b.Length_m * 1000:F1} mm, {b.Angle_deg:F0}°");
    }

    static void EyeSignsState()
    {
        Func<double, bool, bool, bool, int, bool, EyeState> E = (gcs, tube, arrest, anis, side, opi) => EyeSigns.Evaluate(gcs, tube, arrest, arrest ? 90 : 0, anis, side, opi, 0);
        Check(E(15, false, false, false, 0, false).LidClosure == 0 && E(15, false, false, false, 0, false).Awake && E(12, false, false, false, 0, false).LidClosure > 0.2f && E(7, false, false, false, 0, false).LidClosure == 1, "Lider nach GCS");
        Check(E(15, true, false, false, 0, false).LidClosure == 1 && !E(15, true, false, false, 0, false).Awake, "Narkose: Augen geschlossen");
        var r = E(6, false, false, true, 1, false); var l = E(6, false, false, true, -1, false); Check(r.PupilRight_mm > 6 && r.PupilLeft_mm < 4 && l.PupilLeft_mm > 6 && l.PupilRight_mm < 4, "Einklemmung weitet die Pupille der betroffenen Seite");
        var o = E(14, false, false, false, 0, true); Check(o.PupilRight_mm < 2.5f && o.PupilLeft_mm < 2.5f, "Opioid: enge Pupillen"); var x = E(3, false, true, false, 0, false); Check(x.PupilRight_mm >= 6 && x.PupilLeft_mm >= 6, "Stillstand: weite Pupillen nach einer Minute");
        var data = Body(); Check(EyeSigns.Centers(data, out var cr, out var cl, out float rad) && Math.Abs(cr[0] + cl[0]) < 0.004 && rad > 0.010 && rad < 0.018, "Augapfelmitten symmetrisch");
        int si = Array.IndexOf(data.Meshes[0].Info.blendShapes, "LidschlussRechts"); Check(si >= 0, "Form Lidschluss"); EyeSigns.LidMargin(data.Meshes[0], si, cr, 1, out var az, out var up, out var gap); float g = gap[10];
        Check(up[10] > 0 && g > 12 && g < 50, $"Lidspalte {g:F0}° in der Mitte"); Console.WriteLine($"        Augen {cr[0] * 1000:F1} / {cl[0] * 1000:F1} mm seitlich, Radius {rad * 1000:F1} mm, Lidspalte {g:F0}°, Oberlid bei {up[10]:F0}°");
    }

    /// <summary>Feine Haut (tools/anatomy/detail_skin.py): Merkmale je Ecke, Lidschluss, Übergabe an geschnittene Haut.</summary>
    static void SkinDetailData()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0]; int n = skin.Info.vertexCount; var d = skin.Detail; var p = skin.Positions;
        Check(data.Header.version == 2 && d != null && d.Length == 8 * n, "Merkmale fehlen");
        Func<int, string> seg = i => data.Header.segments[SkinMarks.DominantSegment(skin.Bones, skin.Weight0, i)].name;
        // Merkmale liegen, wo sie hingehören
        int lips = 0, hair = 0, nails = 0;
        for (int i = 0; i < n; i++)
        {
            if (d[8 * i] > 128) { lips++; Check(seg(i) == "Kopf" || seg(i) == "Thorax", "Lippen/Warzenhof an " + seg(i)); }
            if (d[8 * i + 1] > 128) { hair++; Check(seg(i) == "Kopf" || seg(i) == "Hals", "Kopfhaar an " + seg(i)); }
            if (d[8 * i + 3] > 128) { nails++; Check(seg(i).StartsWith("Hand") || seg(i).StartsWith("Fuß"), "Nagel an " + seg(i)); }
        }
        Check(lips > 300 && hair > 2000 && nails > 200, $"Merkmale: Lippen {lips}, Haar {hair}, Nägel {nails}");
        // Wasserdicht: jede Kante gehört zu genau zwei Dreiecken
        var edges = new Dictionary<long, int>();
        for (int t = 0; t < skin.Indices.Length; t += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = skin.Indices[t + k], b = skin.Indices[t + (k + 1) % 3]; long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                edges.TryGetValue(key, out int c); edges[key] = c + 1;
            }
        Check(edges.Values.All(c => c == 2), $"{edges.Values.Count(c => c != 2)} offene oder mehrfache Hautkanten");
        // Lidschluss: Oberlid senkt sich 5–16 mm, sonst bewegt sich nichts
        for (int k = 3; k < 5; k++)
        {
            var s = skin.BlendShapes[k]; float down = 0; int moved = 0;
            for (int i = 0; i < n; i++)
            {
                if (Math.Abs(s[3 * i]) + Math.Abs(s[3 * i + 1]) + Math.Abs(s[3 * i + 2]) < 1e-6f) continue;
                moved++; down = Math.Min(down, s[3 * i + 1]);
                Check(p[3 * i + 1] > 0.69f && p[3 * i + 1] < 0.735f && (p[3 * i] > 0) == (k == 3), "Lidschluss bewegt Haut außerhalb des Auges");
            }
            Check(down < -0.005f && down > -0.016f && moved > 150, $"Lidschluss {down * 1000:0.0} mm, {moved} Ecken");
        }
        // Schnitt übernimmt die Merkmale von der Herkunftsecke
        var spec = Incisions.Laparotomy(data)[0];
        var cut = SkinCut.Apply(skin, spec, null, null, null, SkinCut.TissueFromModel(data));
        Check(cut.Mesh.Detail != null && cut.Mesh.Detail.Length == 8 * (cut.Mesh.Positions.Length / 3), "Merkmale nach dem Schnitt");
        for (int i = 0; i < cut.Source.Length; i += 97) Check(cut.Mesh.Detail[8 * i + 5] == d[8 * cut.Source[i] + 5], "Merkmal der Schnittecke");
        Console.WriteLine($"        {n} Ecken, wasserdicht; Lippen/Warzenhof {lips}, Kopfhaar {hair}, Nägel {nails} Ecken");
    }

    static void AnatomyFileReads()
    {
        var bytes = File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin"));
        var data = AnatomyFile.Read(bytes, json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        Check(data.Meshes.Count > 300, $"{data.Meshes.Count} Meshes");
        var skin = data.Meshes[0];
        Check(skin.Info.layer == "skin" && skin.Bones != null && skin.BlendShapes.Count == 5, "Haut ohne Gewichte/Blendshapes (3 Atmung, 2 Lidschluss)");
        Check(skin.Info.submeshes.Sum() == skin.Indices.Length, "Teilmeshes passen nicht");
        foreach (var m in data.Meshes)
        {
            Check(m.Indices.All(i => i >= 0 && i < m.Info.vertexCount), m.Info.name + ": Index außerhalb");
            Check(m.Info.segment < data.Header.segments.Length, m.Info.name + ": Segment");
        }
        Check(skin.Bones.All(b => b < data.Header.segments.Length), "Knochenindex außerhalb");
        Check(data.Header.modelHeight > 1.5f && data.Header.modelHeight < 1.9f, $"Modellhöhe {data.Header.modelHeight}");
        var names = new HashSet<string>(data.Header.segments.Select(x => x.name));
        foreach (var r in new[] { "Becken", "Abdomen", "Thorax", "Kopf", "Oberschenkel rechts", "Unterschenkel links", "Oberarm rechts", "Unterarm links" })
            Check(names.Contains(r), "Segment fehlt: " + r);
        foreach (var sg in data.Header.segments)
            Check(sg.parent == "" || names.Contains(sg.parent), sg.name + ": Elternsegment");

        // Umlaufrichtung wie Unity sie erwartet: (b−a)×(c−a) zeigt nach außen ⇒ eingeschlossenes Volumen positiv.
        // (Die Abbildung BodyParts3D → Unity spiegelt; ohne Umdrehen sähe man in Unity die Innenseiten.)
        foreach (var m in data.Meshes)
        {
            double cx = 0, cy = 0, cz = 0; int n = m.Info.vertexCount;
            for (int i = 0; i < n; i++) { cx += m.Positions[3 * i]; cy += m.Positions[3 * i + 1]; cz += m.Positions[3 * i + 2]; }
            cx /= n; cy /= n; cz /= n;
            double vol = 0;
            for (int t = 0; t < m.Indices.Length; t += 3)
            {
                int a = 3 * m.Indices[t], b = 3 * m.Indices[t + 1], c = 3 * m.Indices[t + 2];
                double ax = m.Positions[a] - cx, ay = m.Positions[a + 1] - cy, az = m.Positions[a + 2] - cz;
                double bx = m.Positions[b] - cx, by = m.Positions[b + 1] - cy, bz = m.Positions[b + 2] - cz;
                double qx = m.Positions[c] - cx, qy = m.Positions[c + 1] - cy, qz = m.Positions[c + 2] - cz;
                vol += ax * (by * qz - bz * qy) - ay * (bx * qz - bz * qx) + az * (bx * qy - by * qx);
            }
            Check(vol > 0, m.Info.name + ": Dreiecke nach innen orientiert");
        }
        // Hautgewichte nur zwischen benachbarten Segmenten (sonst hängt z. B. die Hand am Becken)
        var segIdx = data.Header.segments.Select((x, i) => new { x.name, i }).ToDictionary(x => x.name, x => x.i);
        Func<int, int, bool> adjacent = (a, b) => a == b
            || data.Header.segments[a].parent != "" && segIdx[data.Header.segments[a].parent] == b
            || data.Header.segments[b].parent != "" && segIdx[data.Header.segments[b].parent] == a;
        int foreign = 0;
        for (int i = 0; i < skin.Info.vertexCount; i++)
            if (skin.Weight0[i] < 250 && !adjacent(skin.Bones[2 * i], skin.Bones[2 * i + 1])) foreign++;
        Check(foreign == 0, $"{foreign} Hautecken mischen nicht benachbarte Segmente");
        // Muskeln (BodyParts3D): gewichtet wie die Haut, nur zwischen benachbarten Segmenten
        var muscles = data.Meshes.Where(m => m.Info.layer == "muscle").ToList();
        Check(muscles.Count >= 200, $"nur {muscles.Count} Muskeln");
        foreach (var mu in muscles)
        {
            Check(mu.Info.weights && mu.Bones != null && mu.Weight0 != null, mu.Info.name + ": ohne Gewichte");
            int bad = 0;
            for (int i = 0; i < mu.Info.vertexCount; i++)
                if (mu.Weight0[i] < 250 && !adjacent(mu.Bones[2 * i], mu.Bones[2 * i + 1])) bad++;
            Check(bad == 0, $"{mu.Info.name}: {bad} Ecken mischen nicht benachbarte Segmente");
            Check(mu.Info.label.StartsWith("M. ") || mu.Info.label.StartsWith("Mm. "), "Muskelname: " + mu.Info.label);
        }
        Check(muscles.Any(m => m.Bones.Where((b, i) => i % 2 == 0).Distinct().Count() > 1), "kein Muskel über ein Gelenk gewichtet");
        // Einatmung hebt die Vorderseite (Blendshape-Deltas entlang der äußeren Normalen)
        for (int s = 0; s < skin.BlendShapes.Count; s++)
        {
            double dz = 0; var d = skin.BlendShapes[s];
            for (int i = 0; i < skin.Info.vertexCount; i++) dz += d[3 * i + 2];
            Check(dz > 0, skin.Info.blendShapes[s] + ": bewegt die Haut nach innen");
        }
        // Deutsche Bezeichnungen für den Röntgenblick
        foreach (var m in data.Meshes)
            Check(!System.Text.RegularExpressions.Regex.IsMatch(m.Info.label, @"\b(of|left|right|bone|phalanx|metacarpal|metatarsal|nsn)\b"), "englische Bezeichnung: " + m.Info.label);

        // Anatomie-Zuordnung der Verletzungen: jedes Muster trifft mindestens ein Mesh
        var map = Load<AnatomyInjuryMapFile>("anatomy/anatomy.json");
        foreach (var e in map.injuries)
            foreach (var pat in e.meshes)
                Check(data.Meshes.Any(m => System.Text.RegularExpressions.Regex.IsMatch(m.Info.name, pat)), $"{e.injuryId}: kein Mesh für '{pat}'");
        var ids = new HashSet<string>(Injuries.injuries.Select(i => i.id));
        foreach (var e in map.injuries) Check(ids.Contains(e.injuryId), "unbekannte Verletzung " + e.injuryId);
    }

    static void TissueData()
    {
        var file = Load<TissueDatabaseFile>("tissues.json");
        var db = new TissueDatabase(file);
        var sources = new HashSet<string>(file.sources.Select(x => x.id));
        Check(file.sources.All(x => !string.IsNullOrEmpty(x.citation)), "Quelle ohne Zitat");
        Check(file.tissues.Select(x => x.id).Distinct().Count() == file.tissues.Length, "doppelte Gewebe-ID");
        var evidence = new[] { "human", "human_eingeschraenkt", "tierdaten", "keine_daten" };
        var props = new[] { "E", "shearModulus", "failureStress", "failureStrain", "failureStretch", "yieldStress", "yieldStrain", "failureStressCompression", "failureStrainCompression",
                            "failureLoad", "structuralStiffness" };
        var stressUnits = new[] { "Pa", "kPa", "MPa", "GPa" };
        foreach (var t in file.tissues)
        {
            Check(evidence.Contains(t.evidence), t.id + ": evidence " + t.evidence);
            Check(!string.IsNullOrEmpty(t.name) && !string.IsNullOrEmpty(t.description), t.id + ": Name/Beschreibung");
            Check(t.density_g_cm3 == 0 || sources.Contains(t.densitySourceId), t.id + ": Dichte ohne Quelle");
            Check(t.density_g_cm3 == 0 || t.density_g_cm3 > 0.2f && t.density_g_cm3 < 2.1f, t.id + ": Dichte");
            Check(t.measurements.Select(x => x.id).Distinct().Count() == t.measurements.Length, t.id + ": doppelte Mess-ID");
            foreach (var m in t.measurements)
            {
                string w = t.id + "/" + m.id;
                Check(sources.Contains(m.sourceId), w + ": unbekannte Quelle " + m.sourceId);
                Check(props.Contains(m.property), w + ": Größe " + m.property);
                bool strain = m.property.Contains("Strain") || m.property == "failureStretch";
                Check(m.property == "failureLoad" ? m.unit == "N" : m.property == "structuralStiffness" ? m.unit == "N/mm" : strain ? m.unit == "1" : stressUnits.Contains(m.unit), w + ": Einheit " + m.unit);
                Check(m.value > 0 && m.sd >= 0, w + ": Wert/SD");
                Check(m.min == 0 && m.max == 0 || m.min <= m.value && m.value <= m.max, w + ": Wert außerhalb der Spanne");
                Check(m.property != "failureStretch" || m.value > 1, w + ": Streckung ≤ 1");
                Check(!strain || m.property == "failureStretch" || m.value < 1.5, w + ": Dehnung als Prozent statt Bruchteil?");
                Check(!string.IsNullOrEmpty(m.species), w + ": Spezies");
                Check(m.species == "human" || t.evidence == "tierdaten", w + ": Tierdaten bei evidence " + t.evidence);
            }
            Check(string.IsNullOrEmpty(t.failureLoadFrom) || TissueDatabase.FailureLoad_N(t) > 0, t.id + ": Bruchlast nicht lesbar");
            Check(string.IsNullOrEmpty(t.structuralStiffnessFrom) || TissueDatabase.StructuralStiffness_N_per_m(t) > 0, t.id + ": Bandsteifigkeit nicht lesbar");
            foreach (var r in new[] { t.stiffnessFrom, t.failureStrainFrom, t.failureStressFrom, t.failureLoadFrom, t.structuralStiffnessFrom })
                Check(string.IsNullOrEmpty(r) || TissueDatabase.Measurement(t, r) != null, t.id + ": Verweis auf fehlende Messung " + r);
            Check(string.IsNullOrEmpty(t.stiffnessFrom) || TissueDatabase.YoungsModulus_Pa(t) > 0, t.id + ": Steifigkeit nicht umrechenbar");
            Check(string.IsNullOrEmpty(t.failureStrainFrom) || TissueDatabase.FailureStrain(t) > 0, t.id + ": Dehnung nicht umrechenbar");
            Check(string.IsNullOrEmpty(t.failureStressFrom) || TissueDatabase.FailureStress_Pa(t) > 0, t.id + ": Spannung nicht umrechenbar");
            if (t.evidence == "keine_daten")
                Check(t.measurements.Length == 0 && string.IsNullOrEmpty(t.stiffnessFrom + t.failureStrainFrom + t.failureStressFrom), t.id + ": keine_daten, aber Werte");
            else
                Check(t.measurements.Length > 0 && !string.IsNullOrEmpty(t.stiffnessFrom + t.failureStrainFrom + t.failureStressFrom + t.failureLoadFrom), t.id + ": ohne repräsentativen Wert");
            Check(TissueDatabase.Summary(t).StartsWith(t.name), t.id + ": Kurzbeschreibung");
        }

        // Zuordnung: jede Regel trifft etwas, jedes Anatomieteil bekommt ein Gewebe
        var bytes = File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin"));
        var data = AnatomyFile.Read(bytes, json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        foreach (var r in file.mapping)
        {
            Check(db.Get(r.tissueId) != null, "Zuordnung auf unbekanntes Gewebe " + r.tissueId);
            Check(r.meshes.Length > 0 || !string.IsNullOrEmpty(r.layer), r.tissueId + ": Regel ohne Muster und Ebene");
            foreach (var pat in r.meshes)
                Check(data.Meshes.Any(m => (string.IsNullOrEmpty(r.layer) || m.Info.layer == r.layer)
                                           && System.Text.RegularExpressions.Regex.IsMatch(m.Info.name, pat)), $"{r.tissueId}: kein Mesh für '{pat}'");
        }
        foreach (var m in data.Meshes) Check(db.For(m.Info.name, m.Info.layer) != null, "ohne Gewebe: " + m.Info.name);
        Func<string, string> of = n => db.For(n, data.Meshes.First(x => x.Info.name == n).Info.layer).id;
        Check(of("liver") == "leber" && of("spleen") == "milz" && of("left kidney") == "niere", "Bauchorgane");
        Check(of("left femur") == "knochen_kortikal" && of("right fifth rib") == "knochen_kortikal", "Kortikalis");
        Check(of("third lumbar vertebra") == "knochen_spongios" && of("right hip bone") == "knochen_spongios", "Spongiosa");
        Check(of("left costal cartilage") == "knorpel" && of("Rückenmark") == "rueckenmark" && of("Haut") == "haut", "Knorpel/Rückenmark/Haut");
        Check(of("descending aorta") == "arterie" && of("inferior vena cava") == "vene" && of("middle lobe of lung") == "lunge", "Gefäße/Lunge");
        if (data.Meshes.Any(m => m.Info.layer == "muscle"))
            Check(of("right gluteus maximus") == "skelettmuskel" && of("long head of left biceps femoris") == "skelettmuskel", "Muskeln → Skelettmuskel");

        // Plausibilität (Größenordnungen, die in allen Quellen gleich liegen)
        Func<string, TissueEntry> T = db.Get;
        Check(TissueDatabase.YoungsModulus_Pa(T("knochen_kortikal")) > 10 * TissueDatabase.YoungsModulus_Pa(T("knochen_spongios")), "Kortikalis nicht steifer als Spongiosa");
        Check(TissueDatabase.YoungsModulus_Pa(T("knochen_spongios")) > 10 * TissueDatabase.YoungsModulus_Pa(T("knorpel")), "Spongiosa nicht steifer als Knorpel");
        Check(TissueDatabase.YoungsModulus_Pa(T("haut")) > 1000 * TissueDatabase.YoungsModulus_Pa(T("leber")), "Haut nicht viel steifer als Leber");
        Check(TissueDatabase.FailureStrain(T("knochen_kortikal")) < 0.05, "Knochen bricht nicht spröde");
        foreach (var soft in new[] { "haut", "leber", "milz", "niere", "arterie", "vene", "gi_wand", "zwerchfell" })
            Check(TissueDatabase.FailureStrain(T(soft)) > 0.1, soft + ": Bruchdehnung unter 10 %");
        Check(TissueDatabase.FailureStress_Pa(T("leber")) > TissueDatabase.FailureStress_Pa(T("milz")), "Milz nicht weniger fest als Leber");
        Check(T("lunge").density_g_cm3 < 0.5f && T("knochen_kortikal").density_g_cm3 > 1.8f, "Dichten");
        // Dehnrate: Leber und Milz werden bei schneller Belastung fester, reißen aber früher (Kemper 2010/2012)
        foreach (var id in new[] { "leber", "milz" })
        {
            var tens = T(id).measurements.Where(x => x.loading == "Zug, Parenchym").OrderBy(x => x.strainRate_per_s).ToList();
            var s = tens.Where(x => x.property == "failureStress").Select(x => x.value).ToList();
            var e = tens.Where(x => x.property == "failureStrain").Select(x => x.value).ToList();
            Check(s.Count == 4 && e.Count == 4, id + ": vier Dehnraten");
            for (int i = 1; i < 4; i++) Check(s[i] > s[i - 1] && e[i] <= e[i - 1], id + ": Dehnrateneffekt");
        }
        Check(TissueDatabase.Summary(T("leber")) == "Leber: E ≈ 6 kPa · reißt ab ≈ 30 % Dehnung (52,6 kPa bei 1/s)", "Text: " + TissueDatabase.Summary(T("leber")));
        Check(TissueDatabase.Summary(T("myokard")) == "Herzmuskel: keine belegten Werte", "Text ohne Daten");
    }

    static void BiomechanicsMath()
    {
        const double dt = 0.0005;
        Func<double, double, List<double>> pulse = (g, ms) =>
        {
            var l = new List<double>();
            for (int i = 0; i < 40; i++) l.Add(0);
            for (int i = 0; i < (int)Math.Round(ms / 1000 / dt); i++) l.Add(g);
            for (int i = 0; i < 40; i++) l.Add(0);
            return l;
        };
        double h10 = Biomechanics.Hic(pulse(100, 10), dt), h20 = Biomechanics.Hic(pulse(100, 20), dt);
        Check(Math.Abs(h10 - 1000) < 10, $"HIC 100 g/10 ms = {h10:F0} statt 1000");
        Check(Math.Abs(h20 - 1500) < 15, $"HIC15 100 g/20 ms = {h20:F0} statt 1500 (Fenster 15 ms)");
        var plateau = pulse(50, 10);
        for (int i = 50; i < 52; i++) plateau[i] = 200; // 1-ms-Spitze
        Check(Math.Abs(Biomechanics.Clip(plateau, dt) - 50) < 1e-9, $"3-ms-Clip {Biomechanics.Clip(plateau, dt)} statt 50");
        Check(Math.Abs(Biomechanics.NormalCdf(1.96) - 0.975) < 0.001 && Math.Abs(Biomechanics.NormalCdf(-1) - 0.1587) < 0.001, "Normalverteilung");
    }

    static void RiskCurves()
    {
        var head = Risk.metrics.First(m => m.id == "HIC15").curve;
        double p700 = InjuryRisk.Probability(head, 700), p1000 = InjuryRisk.Probability(head, 1000);
        Check(Math.Abs(p700 - 0.112) < 0.01 && Math.Abs(p1000 - 0.231) < 0.01, $"HIC 700 → {p700:P1}, 1000 → {p1000:P1}");
        Check(InjuryRisk.Probability(head, 0) == 0, "HIC 0");
        foreach (var m in Risk.metrics.Where(x => x.curve.type == "loglogistic"))
            Check(Math.Abs(InjuryRisk.Probability(m.curve, m.curve.x50) - 0.5) < 1e-9, m.id);
    }

    static void FiltersAndCriteria()
    {
        const double dt = 0.0001;
        Func<double, double, double> amp = (f, cfc) =>
        {
            var x = new List<double>();
            for (int i = 0; i < 20000; i++) x.Add(Math.Sin(2 * Math.PI * f * i * dt));
            var y = Biomechanics.Cfc(x, dt, cfc);
            double m = 0;
            for (int i = 5000; i < 15000; i++) m = Math.Max(m, Math.Abs(y[i]));
            return m;
        };
        Check(Math.Abs(amp(100, 1000) - 1) < 0.01, "CFC 1000 dämpft 100 Hz");
        Check(Math.Abs(amp(1650, 1000) - 0.75) < 0.05, $"CFC 1000 bei 1650 Hz: {amp(1650, 1000):F2} statt ≈ 0,71–0,76 (−3 dB)");
        Check(amp(3000, 600) < 0.05, "CFC 600 lässt 3 kHz durch");
        var step = new List<double>(); for (int i = 0; i < 2000; i++) step.Add(5);
        Check(Biomechanics.Cfc(step, dt, 180).All(v => Math.Abs(v - 5) < 1e-9), "Gleichanteil verändert");

        // VC: lineare Eindrückung 0 → 50 mm in 25 ms bei 0,229 m Tiefe: V = 2 m/s, C max ≈ 0,218 → VC ≈ 0,437 m/s
        var d = new List<double>(); for (int i = 0; i <= 250; i++) d.Add(0.05 * i / 250.0); for (int i = 0; i < 50; i++) d.Add(0.05);
        double vc = Biomechanics.ViscousCriterion(d, dt, 0.229);
        Check(Math.Abs(vc - 2 * 0.05 / 0.229) < 0.01, $"VC {vc:F3} statt 0,437");

        // Nij: Zug an der Grenze allein = 1; Extension 67,5 Nm allein = 0,5; Kombination
        Check(Math.Abs(Biomechanics.Nij(new[] { 6806.0 }, new[] { 0.0 }) - 1) < 1e-9, "Nij Zug");
        Check(Math.Abs(Biomechanics.Nij(new[] { 0.0 }, new[] { -67.5 }) - 0.5) < 1e-9, "Nij Extension");
        Check(Math.Abs(Biomechanics.Nij(new[] { -3080.0, 0 }, new[] { 155.0, 0 }) - 1.0) < 1e-9, "Nij Druck + Flexion");
    }

    static void CalibrationLogic()
    {
        var cal = Load<CalibrationFile>("calibration.json");
        Check(cal.references.Length > 0 && cal.references.All(r => r.values.Length > 0 && r.sources.Length > 0), "Referenzen unvollständig");
        var metrics = new HashSet<string>(Risk.metrics.Select(m => m.id));
        foreach (var r in cal.references) foreach (var v in r.values) Check(metrics.Contains(v.metric), $"Referenz {r.id}: unbekannter Messwert {v.metric}");
        var refTest = cal.references[0];
        var runs = new List<IList<CrashMeasurement>> {
            new List<CrashMeasurement> { new CrashMeasurement { metric = "HIC15", value = 1000 }, new CrashMeasurement { metric = "Thorax.D", value = 1 } },
            new List<CrashMeasurement> { new CrashMeasurement { metric = "HIC15", value = 1300 }, new CrashMeasurement { metric = "Thorax.D", value = 1 } } };
        var f = InjuryRisk.ComputeFactors(cal, refTest, runs).ToDictionary(x => x.metric);
        double hicRef = refTest.values.First(v => v.metric == "HIC15").value;
        Check(Math.Abs(f["HIC15"].factor - Math.Round(hicRef / 1150, 3)) < 1e-9, $"HIC-Faktor {f["HIC15"].factor}");
        Check(!f.ContainsKey("Thorax.D"), "menschliche Brustkorbeindrückung an den Dummy angeglichen");
        cal.references[0].values.First(v => v.metric == "HIC15").value = 1e6;
        Check(InjuryRisk.ComputeFactors(cal, refTest, runs).First(x => x.metric == "HIC15").factor == cal.maxFactor, "Faktor nicht begrenzt");
        refTest.values.First(v => v.metric == "HIC15").value = hicRef;
        Check(!f.ContainsKey("Nij"), "Faktor ohne Simulationswert");
        cal.factors = f.Values.ToArray();
        var c = InjuryRisk.Calibrate(new[] { new CrashMeasurement { metric = "HIC15", value = 1150 }, new CrashMeasurement { metric = "Becken.F", value = 3 } }, cal);
        Check(Math.Abs(c[0].value - hicRef) < 1 && c[1].value == 3, "Anwendung der Faktoren");
        // Faktoren gelten nur für den Modellstand, mit dem sie bestimmt wurden, und für die Unfallart der Referenztests
        cal.calibratedAt = "2026-12-16 05:51"; cal.modelVersion = 0;
        Check(InjuryRisk.Usable(cal, "pkw_frontal") == null, "Kalibrierung eines alten Modellstands verwendet");
        cal.modelVersion = InjuryRisk.ModelVersion;
        Check(InjuryRisk.Usable(cal, "pkw_frontal") == cal && InjuryRisk.Usable(cal, "fussgaenger") == null, "Kalibrierung falsch zugeordnet");
    }

    static void RiskDataConsistent()
    {
        var r = Risk; var ids = new HashSet<string>(Injuries.injuries.Select(i => i.id));
        var metrics = new HashSet<string>(r.metrics.Select(m => m.id));
        foreach (var m in r.metrics)
        {
            Check(m.curve.type == "lognormal" || m.curve.type == "loglogistic" || (m.curve.type == "normal" || m.curve.type == "logistic") && m.curve.sigma > 0 || m.curve.type == "weibull" && m.curve.x50 > 0 && m.curve.shape > 0 || m.curve.type == "none", $"{m.id}: Kurve {m.curve.type}");
            if (m.id == "Unterschenkel rechts.Fax")
            {
                // Yoganandan 2015, 45 Jahre: 10 % bei 5,03 kN, 25 % bei 6,30 kN, 50 % bei 7,67 kN
                double p10 = NotfallSIM.Crash.InjuryRisk.Probability(m.curve, 5.031), p25 = NotfallSIM.Crash.InjuryRisk.Probability(m.curve, 6.299), p50 = NotfallSIM.Crash.InjuryRisk.Probability(m.curve, 7.669);
                Check(Math.Abs(p10 - 0.10) < 0.01 && Math.Abs(p25 - 0.25) < 0.01 && Math.Abs(p50 - 0.5) < 0.01, $"Kalkaneus/Pilon Weibull: {p10:P1} / {p25:P1} / {p50:P1} (Ziel 10/25/50 %)");
            }
            Check(m.sources.Length > 0, $"{m.id}: keine Quelle");
        }
        foreach (var l in r.injuries)
        {
            Check(ids.Contains(l.injuryId), $"unbekannte Verletzung {l.injuryId}");
            Check(metrics.Contains(l.metric), $"unbekannter Messwert {l.metric}");
            Check(r.metrics.First(m => m.id == l.metric).curve.type != "none", $"{l.injuryId}: Messwert {l.metric} ist nur Anzeige");
            Check(l.share > 0 && l.share <= 1 && l.severityMin <= l.severityMax, $"{l.injuryId}/{l.metric}: Werte");
        }
    }

    static OrganModelFile Organs => Load<OrganModelFile>("organ_model.json");
    static TissueDatabase Tissues => new TissueDatabase(Load<TissueDatabaseFile>("tissues.json"));

    /// <summary>Kompressionsverlauf: Rampe in 10 ms auf <paramref name="c"/>, 10 ms halten, 10 ms zurück (dt 0,1 ms).</summary>
    static List<double> Ramp(double c)
    {
        var l = new List<double>();
        for (int i = 0; i < 100; i++) l.Add(c * i / 100.0);
        for (int i = 0; i < 100; i++) l.Add(c);
        for (int i = 100; i >= 0; i--) l.Add(c * i / 100.0);
        return l;
    }

    static void OrganModel()
    {
        var model = Organs; var tissues = Tissues; var risk = Risk;
        var sources = new HashSet<string>(model.sources.Select(x => x.id));
        Check(sources.Contains(model.abdomen.stiffnessSourceId) && sources.Contains(model.abdomen.geometrySourceId), "Quelle Bauchmodell");
        Check(model.abdomen.stiffness_N_per_m > 1e4 && model.abdomen.depthFrontal_m > 0.15 && model.abdomen.widthLateral_m > model.abdomen.depthFrontal_m, "Bauchmaße/Steifigkeit");
        foreach (var o in model.organs)
        {
            var t = tissues.Get(o.tissueId);
            Check(t != null, o.id + ": Gewebe " + o.tissueId);
            string prop = o.criterion == "compression" ? "failureStrainCompression" : "failureStrain";
            Check(OrganMechanics.FailureStrainAtRate(t, prop, 1) > 0, o.id + ": keine Versagensdehnung");
            Check(o.side == -1 || o.side == 1, o.id + ": Seite");
            var metric = risk.metrics.FirstOrDefault(m => m.id == o.metric);
            Check(metric != null && metric.curve.type == "normal" && metric.curve.mu == 100, o.id + ": Messwert/Kurve in injury_risk.json");
            var load = OrganMechanics.FromCompression(model, tissues, Ramp(0.3), 1e-4, 0, 0.25).Organs.First(x => x.Organ.id == o.id);
            Check(load.Cv > 0.1 && load.Cv < 0.6, o.id + $": CV {load.Cv}");
            Check(Math.Abs(metric.curve.sigma - Math.Round(load.Cv * 100, 1)) < 0.051, o.id + $": sigma {metric.curve.sigma} passt nicht zu CV {load.Cv:F3}");
        }
        // Dehnrate: Mittelwerte bei 0,01/0,1/1/10 s⁻¹, dazwischen log-linear, außerhalb der nächste Wert
        var liver = tissues.Get("leber");
        Func<double, double> ef = r => OrganMechanics.FailureStrainAtRate(liver, "failureStrainCompression", r);
        Check(Math.Abs(ef(1) - 0.61) < 1e-6 && Math.Abs(ef(10) - 0.60) < 1e-6 && Math.Abs(ef(500) - 0.60) < 1e-6 && Math.Abs(ef(0.001) - 0.94) < 1e-6, "Stützstellen Leber");
        Check(Math.Abs(ef(Math.Sqrt(0.1)) - 0.67) < 1e-6, $"Interpolation {ef(Math.Sqrt(0.1))}");
        Check(Math.Abs(OrganMechanics.FailureStrainAtRate(tissues.Get("milz"), "failureStrain", 1) - 0.19) < 1e-6, "Milz Zug: Kapselproben dürfen nicht mitzählen");
        Check(Math.Abs(OrganMechanics.TrueStrain(0.5) - Math.Log(2)) < 1e-12, "wahre Dehnung");

        // Kontrollfälle aus Leichenversuchen
        foreach (var v in model.validation)
        {
            Check(sources.Contains(v.sourceId), v.description + ": Quelle");
            var load = OrganMechanics.FromCompression(model, tissues, Ramp(v.compression), 1e-4, v.lateral, 0.289);
            double pr = load.Organs.First(o => o.Organ.id == v.organ).Probability;
            Check(pr >= v.minProbability && pr <= v.maxProbability, $"{v.description} → {pr:P0}");
            Console.WriteLine($"        Organmodell {v.organ} bei {v.compression:P0} (seitlich {v.lateral}): {pr:P0}, Ausnutzung {load.Organs.First(o => o.Organ.id == v.organ).Utilization:P0}, Dehnrate {load.StrainRate_per_s:0}/s");
        }
        // Seite: Anprall von links trifft die Milz, nicht die Leber; frontal beide
        var left = OrganMechanics.FromCompression(model, tissues, Ramp(0.45), 1e-4, -1, 0.289);
        Func<AbdomenLoad, string, OrganLoad> org = (l, id) => l.Organs.First(o => o.Organ.id == id);
        Check(org(left, "leber").Probability == 0 && org(left, "milz").Probability > 0.5 && org(left, "niere_links").Exposure == 1, "links");
        var front = OrganMechanics.FromCompression(model, tissues, Ramp(0.45), 1e-4, 0, 0.226);
        Check(org(front, "leber").Exposure == 1 && org(front, "milz").Exposure == 1, "frontal");
        // Milz versagt früher als Leber (Kemper 2011/2013), Risiko wächst mit der Kompression
        Check(org(front, "milz").Probability > org(front, "leber").Probability, "Milz nicht empfindlicher als Leber");
        double prev = -1;
        foreach (var c in new[] { 0.05, 0.15, 0.25, 0.35, 0.45, 0.55 })
        {
            double pr = org(OrganMechanics.FromCompression(model, tissues, Ramp(c), 1e-4, 0, 0.226), "leber").Probability;
            Check(pr > prev || pr == 1, $"nicht monoton bei {c}"); prev = pr;
        }
        // Belastungsbeginn bei 5 % der Spitze (Probe 6), Spitze bei Probe 100
        Check(Math.Abs(front.StrainRate_per_s - OrganMechanics.TrueStrain(0.45) / (94 * 1e-4)) < 0.01, $"Dehnrate {front.StrainRate_per_s}");
        // Kraft → Kompression: 3,5 kN seitlich am Modellkörper = 3500 / 27000 / 0,289
        var force = Ramp(3500);
        var ev = OrganMechanics.Evaluate(model, tissues, force, 1e-4, -1, model.abdomen.modelHeight_m);
        Check(ev.Lateral && Math.Abs(ev.PeakCompression - 3500 / 27000.0 / 0.289) < 1e-6, $"Kompression {ev.PeakCompression}");
        // Mit der Eindrückung aus dem Kontaktmodell: Spitze = Eindrückung / Länge, Verlauf wie die Kraft
        var withIndent = OrganMechanics.Evaluate(model, tissues, force, 1e-4, -1, model.abdomen.modelHeight_m, 0.0867);
        Check(Math.Abs(withIndent.PeakCompression - 0.3) < 1e-3, $"Eindrückung 86,7 mm seitlich = 30 % ({withIndent.PeakCompression:P1})");
        {
            // Seitlicher Pendelstoß wie bei Viano 1989 (23,4 kg) gegen das Kontaktmodell des Bauchs (Hardy 2001)
            var im = Load<NotfallSIM.Crash.ImpactModelFile>("impact_model.json");
            var abdReg = NotfallSIM.Crash.ImpactModel.Region(im, "Abdomen");
            foreach (var vv in new[] { 4.5, 6.5, 9.4 })
            {
                var sim = NotfallSIM.Crash.ImpactModel.Simulate(abdReg, 23.4, vv, 150);
                var ld = OrganMechanics.Evaluate(model, tissues, Ramp(sim.peakForce_N), sim.duration_s / 200, -1, model.abdomen.modelHeight_m, sim.maxDelta_m);
                var old = OrganMechanics.Evaluate(model, tissues, Ramp(sim.peakForce_N), sim.duration_s / 200, -1, model.abdomen.modelHeight_m);
                // Viano 1989: bei 4,5 und 6,7 m/s vor allem Rippenbrüche, Leber-/Lungenrisse nur vereinzelt bei 9,4 m/s
                double pm = org(ld, "milz").Probability;
                if (vv < 7) Check(pm < 0.25, $"Pendel {vv} m/s: Milz {pm:P0} (Viano 1989: keine Organrisse in dieser Stufe)");
                else Check(pm > 0.1 && pm < 0.7, $"Pendel {vv} m/s: Milz {pm:P0} (Viano 1989: vereinzelt Organrisse)");
                Console.WriteLine($"        Pendel 23,4 kg seitlich {vv} m/s: {sim.peakForce_N / 1000:0.0} kN, Eindrückung {sim.maxDelta_m * 1000:0} mm = {ld.PeakCompression:P0} (statisch {old.PeakCompression:P0}); Milz {org(ld, "milz").Probability:P0} (statisch {org(old, "milz").Probability:P0})");
            }
        }
        var big = OrganMechanics.Evaluate(model, tissues, Ramp(1e5), 1e-4, 0, 1.8);
        Check(big.PeakCompression == model.abdomen.maxCompression, "Begrenzung");
        var ms = OrganMechanics.Measurements(ev);
        Check(ms.Any(m => m.metric == "Abdomen.C") && model.organs.All(o => ms.Any(m => m.metric == o.metric)), "Messwerte");
        // Über injury_risk.json: Kurve liefert dasselbe Risiko wie das Organmodell
        var sp = org(ev, "milz");
        double viaCurve = InjuryRisk.Probability(risk.metrics.First(m => m.id == "Milz.Kompression").curve, sp.Utilization * 100);
        Check(Math.Abs(viaCurve - sp.Probability) < 0.002, $"Kurve {viaCurve:P1} vs Modell {sp.Probability:P1}");
    }

    static void MuscleToneData()
    {
        var f = Load<MuscleToneFile>("muscle_tone.json");
        var src = new HashSet<string>(f.sources.Select(x => x.id));
        var a = f.activation;
        foreach (var id in new[] { a.baselineSourceId, a.reflexLatencySourceId, a.reflexLevelSourceId, a.bracedLevelSourceId })
            Check(src.Contains(id), "Quelle fehlt: " + id);
        Check(a.baseline >= 0 && a.baseline < a.reflexLevel && a.reflexLevel <= 1 && a.bracedLevel <= 1, "Aktivierungswerte");
        Check(a.reflexLatency_s >= 0.05 && a.reflexLatency_s <= 0.3, "Reflexlatenz außerhalb 50–300 ms");
        var bytes = File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin"));
        var data = AnatomyFile.Read(bytes, json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var segs = new HashSet<string>(data.Header.segments.Select(x => x.name));
        foreach (var j in f.joints)
        {
            Check(segs.Contains(j.segment), "unbekanntes Segment " + j.segment);
            Check(src.Contains(j.sourceId), j.segment + ": Quelle");
            Check(j.male_Nm > j.female_Nm && j.female_Nm > 0, j.segment + ": Werte");
        }
        foreach (var sg in data.Header.segments.Where(x => x.parent != ""))
            Check(f.joints.Any(j => j.segment == sg.name), "Gelenk ohne Muskeltonus: " + sg.name);
        // Aktivierung
        Check(MuscleTone.Activation(a, OccupantState.Bewusstlos, 0.3) == 0, "bewusstlos");
        Check(MuscleTone.Activation(a, OccupantState.Angespannt, 0) == a.bracedLevel, "angespannt von Beginn an");
        Check(MuscleTone.Activation(a, OccupantState.Entspannt, 0.05) == a.baseline, "entspannt vor dem Reflex");
        double mid = MuscleTone.Activation(a, OccupantState.Entspannt, a.reflexLatency_s + a.reflexRise_s / 2);
        Check(mid > a.baseline && mid < a.reflexLevel, "Reflexanstieg");
        Check(Math.Abs(MuscleTone.Activation(a, OccupantState.Entspannt, 1) - a.reflexLevel) < 1e-12, "Reflexniveau");
        // Stehen: Haltetonus des ruhigen Stands, Haltungsantwort nach 70–120 ms (Quellen in der Datei)
        Check(a.standingBaseline > 0.05 && a.standingBaseline < 0.3 && f.sources.Any(x => x.id == a.standingBaselineSourceId), "Haltetonus im Stand mit Quelle");
        Check(a.postureLatency_s >= 0.07 && a.postureLatency_s <= 0.12 && f.sources.Any(x => x.id == a.postureLatencySourceId), "Haltungsantwort 70–120 ms mit Quelle");
        Check(MuscleTone.StandingActivation(a, OccupantState.Entspannt, 0.05) == a.standingBaseline, "stehend vor der Haltungsantwort: Haltetonus");
        Check(Math.Abs(MuscleTone.StandingActivation(a, OccupantState.Entspannt, 1) - a.reflexLevel) < 1e-12, "stehend danach: Reflexniveau");
        Check(MuscleTone.StandingActivation(a, OccupantState.Bewusstlos, 0.5) == 0, "bewusstlos steht nicht");
        Check(MuscleTone.StandingActivation(a, OccupantState.Angespannt, 0) >= a.standingBaseline, "angespannt mindestens Haltetonus");
        // Landung: Hüfte mit dem Moment der Streckung (aus Harbo 2012 umgerechnet), sonst wie bisher
        Check(MuscleTone.MaxTorque(f, "Oberschenkel rechts", true, true) > MuscleTone.MaxTorque(f, "Oberschenkel rechts", true), "Landung: Hüftstreckung stärker als Hüftbeugung");
        Check(MuscleTone.MaxTorque(f, "Unterschenkel rechts", true, true) == MuscleTone.MaxTorque(f, "Unterschenkel rechts", true), "Landung: Knie unverändert (Streckung)");
        Check(f.sources.Any(x => x.id == "beltman2004"), "Quelle exzentrisch ≈ isometrisch");
        // Kniestrecker: Harbo 2012 gegen Anderson 2007 (0,163 × Körpergewicht × Größe, Männer) — gleiche Größenordnung
        double harbo = MuscleTone.MaxTorque(f, "Unterschenkel rechts", true), anderson = 0.163 * 80 * 9.81 * 1.80;
        Check(Math.Abs(harbo / anderson - 1) < 0.3, $"Knie: Harbo {harbo:F0} Nm vs. Anderson {anderson:F0} Nm");
        // Stehen: innere Sprunggelenksteifigkeit (Loram & Lakie 2002) je Fuß die Hälfte von 91 % m·g·h; mit der Haltungsantwort
        // (Reflexniveau) zusammen über der kritischen Steifigkeit m·g·h, allein knapp darunter (wie gemessen)
        Check(f.sources.Any(x => x.id == a.standingAnkleStiffnessSourceId) && Math.Abs(a.standingAnkleStiffness_mgh - 0.91) < 1e-9, "Sprunggelenk im Stand mit Quelle");
        double kIn = MuscleTone.StandingAnkleStiffness(a, OccupantState.Entspannt, 80, 1.0), crit = 80 * 9.81 * 1.0 / 2;
        double kRefl = MuscleTone.Drive(f, "Fuß rechts", true, a.reflexLevel).Item2;
        Check(kIn < crit && kIn + kRefl > crit, $"Sprunggelenk: innen {kIn:F0} + Reflex {kRefl:F0} gegen kritisch {crit:F0} Nm/rad");
        Check(MuscleTone.StandingAnkleStiffness(a, OccupantState.Bewusstlos, 80, 1.0) == 0, "bewusstlos ohne Haltesteifigkeit");
        var d = MuscleTone.Drive(f, "Unterschenkel rechts", true, a.bracedLevel);
        Check(Math.Abs(d.Item2 * f.angleAtMaxTorque_deg * Math.PI / 180 - d.Item1) < 1e-9, "Steifigkeit × Winkel = Moment");
    }

    static void BleedingPhysics()
    {
        // Bauchraum: +2 L ≈ 12–14 mmHg, Compliance bei +4 L im Bereich 60–133 mL/mmHg (Malbrain 2016)
        double p2 = MockPhysiologyEngine.AbdominalPressure_mmHg(2000);
        Check(p2 > 10 && p2 < 16, $"IAP bei +2 L {p2:F1} mmHg");
        double c4 = 100 / (MockPhysiologyEngine.AbdominalPressure_mmHg(4050) - MockPhysiologyEngine.AbdominalPressure_mmHg(3950));
        Check(c4 > 60 && c4 < 133, $"Compliance bei +4 L {c4:F0} mL/mmHg");

        Func<string, InjuryEvent> spleen = lesion => new InjuryEvent { InjuryId = "m", Effect = InjuryEffectType.Hemorrhage, Compartment = "Spleen", Severity = 1, BaseRate_mL_min = 100, MaxTotalLoss_mL = 2500, Lesion = lesion };
        // Parenchym: Gerinnsel, sobald der MAD lange genug unter 64 mmHg liegt
        var e = new MockPhysiologyEngine(1); e.Initialize(new PatientProfile { weight_kg = 80 });
        e.ApplyInjury(spleen("parenchymal"));
        double tLow = -1;
        for (double t = 0; t < 3600 && !e.InjuryClotted("m"); t += 0.1) { if (tLow < 0 && e.Current.MeanArterialPressure_mmHg < 64) tLow = t; e.Advance(0.1); }
        Check(e.InjuryClotted("m"), "kein Gerinnsel trotz Hypotonie");
        double lost0 = e.InjuryBloodLoss_mL("m"); Advance(e, 60); double clottedRate = e.InjuryBloodLoss_mL("m") - lost0;
        Check(clottedRate < 15, $"mit Gerinnsel noch {clottedRate:F0} mL/min");
        // Volumen hebt den MAD über die Schwelle: Gerinnsel löst sich, Blutung nimmt wieder zu
        e.ApplyIntervention(new InterventionEvent { Type = InterventionType.FluidInfusion, Compound = "Blood", Volume_mL = 2000, Rate_mL_min = 400 });
        for (int k = 0; k < 6000 && e.InjuryClotted("m"); k++) e.Advance(0.1);
        Check(!e.InjuryClotted("m") && e.Current.MeanArterialPressure_mmHg >= 64, "keine Nachblutung nach Volumengabe");
        lost0 = e.InjuryBloodLoss_mL("m"); Advance(e, 60);
        Check(e.InjuryBloodLoss_mL("m") - lost0 > 3 * clottedRate, "Nachblutung nicht stärker als mit Gerinnsel");
        // Seitlicher Einriss: nie Gerinnsel
        var p = new MockPhysiologyEngine(1); p.Initialize(new PatientProfile { weight_kg = 80 });
        p.ApplyInjury(new InjuryEvent { InjuryId = "a", Effect = InjuryEffectType.Hemorrhage, Compartment = "LeftArm", Severity = 1, BaseRate_mL_min = 60, Lesion = "partial" });
        Advance(p, 1800);
        Check(!p.InjuryClotted("a"), "seitlicher Einriss mit Gerinnsel");
        // Becken: Tamponade beim Tamponadevolumen (Gegendruck = Ausgangs-MAD), bei Hypotonie früher
        var b = new MockPhysiologyEngine(1); b.Initialize(new PatientProfile { weight_kg = 80 });
        b.ApplyInjury(new InjuryEvent { InjuryId = "b", Effect = InjuryEffectType.Hemorrhage, Compartment = "Pelvis", Severity = 1, BaseRate_mL_min = 150, MaxTotalLoss_mL = 1200 });
        Advance(b, 3000); double vb = b.InjuryBloodLoss_mL("b"); Advance(b, 600);
        // Gegendruck = MAD beim Tamponadevolumen; liegt der MAD (Kompensation) etwas über dem Ausgangswert, etwas darüber
        Check(b.InjuryBloodLoss_mL("b") <= 1.05 * 1200 && b.InjuryBloodLoss_mL("b") - vb < 10, $"Becken: {b.InjuryBloodLoss_mL("b"):F0} mL, letzte 10 min {b.InjuryBloodLoss_mL("b") - vb:F0} mL");
        // Geteilter Bauchraum: Leber blutet langsamer, wenn die Milz schon Blut in den Bauch gebracht hat
        Func<bool, double> liverFirstMinute = withSpleen =>
        {
            var x = new MockPhysiologyEngine(1); x.Initialize(new PatientProfile { weight_kg = 80 });
            if (withSpleen) { x.ApplyInjury(spleen("")); Advance(x, 1200); x.ApplyIntervention(new InterventionEvent { Type = InterventionType.HemorrhageControl, TargetCompartment = "Spleen", RateMultiplier = 0 }); }
            x.ApplyIntervention(new InterventionEvent { Type = InterventionType.FluidInfusion, Compound = "Blood", Volume_mL = 5000, Rate_mL_min = 5000 });
            Advance(x, 60);
            x.ApplyInjury(new InjuryEvent { InjuryId = "l", Effect = InjuryEffectType.Hemorrhage, Compartment = "Liver", Severity = 1, BaseRate_mL_min = 90, MaxTotalLoss_mL = 2500 });
            Advance(x, 60);
            return x.InjuryBloodLoss_mL("l");
        };
        Check(liverFirstMinute(true) < liverFirstMinute(false), "Bauchraum nicht geteilt");
    }

    static MockPhysiologyEngine Trias(double loss_mL = 0, double temp = 0)
    {
        var e = new MockPhysiologyEngine(1);
        e.Initialize(new PatientProfile { weight_kg = 75, age = 40, sex = "male", initialBloodLoss_mL = loss_mL, initialTemperature_C = temp });
        return e;
    }
    static void Give(MockPhysiologyEngine e, InterventionType t, string compound, double vol = 0, double rate = 0) =>
        e.ApplyIntervention(new InterventionEvent { Type = t, Compound = compound, Volume_mL = vol, Rate_mL_min = rate });

    static void TemperaturePhysics()
    {
        var e = Trias(); double t0 = e.Current.Temperature_C;
        Check(Math.Abs(t0 - 36.5) < 1e-9, $"Ausgangstemperatur {t0}");
        Advance(e, 3600);
        Check(Math.Abs(e.Current.Temperature_C - 36.0) < 0.01, $"entkleidet 1 h: {e.Current.Temperature_C:F2} °C (−0,5 °C/h)");
        var n = Trias(); Give(n, InterventionType.Intubation, null); Advance(n, 3600);
        Check(Math.Abs(n.Current.Temperature_C - 35.5) < 0.01, $"in Narkose 1 h: {n.Current.Temperature_C:F2} °C");
        // 1 EK (300 mL, 4 °C) bei 75 kg: ΔT = 0,3·1,06·3,6·(36,5−4) / (75·2,98) ≈ 0,17 °C (plus 6 min Auskühlung 0,05 °C)
        var cold = Trias(); Give(cold, InterventionType.FluidInfusion, "Blood", 300, 50); Advance(cold, 360);
        double dCold = 36.5 - cold.Current.Temperature_C;
        Check(dCold > 0.19 && dCold < 0.24, $"kaltes EK: −{dCold:F3} °C");
        var warm = Trias(); Give(warm, InterventionType.Supportive, "FluidWarmer"); Give(warm, InterventionType.FluidInfusion, "Blood", 300, 50); Advance(warm, 360);
        Check(warm.Current.Temperature_C > 36.45, $"gewärmtes EK: {warm.Current.Temperature_C:F3} °C");
        var w = Trias(temp: 34.5); Give(w, InterventionType.Supportive, "Warming"); Advance(w, 3600);
        Check(Math.Abs(w.Current.Temperature_C - 35.0) < 0.01, $"Wärmeerhalt 1 h: {w.Current.Temperature_C:F2} °C");
        var full = Trias(temp: 36.9); Give(full, InterventionType.Supportive, "Warming"); Advance(full, 3600);
        Check(full.Current.Temperature_C <= 37 + 1e-9, "Wärmeerhalt nicht über 37 °C");
    }

    static void CoagulationPhysics()
    {
        var e = Trias();
        Check(e.Current.FactorActivity == 1 && Math.Abs(e.Current.Fibrinogen_g_L - 2.5) < 1e-9 && e.Current.Coagulation > 0.97, "normale Gerinnung");
        // 3 L Kristalloid (30 % bleiben intravasal) verdünnen das Plasma (~3,1 L) um ca. 22 %
        var d = Trias(); Give(d, InterventionType.FluidInfusion, "BalancedCrystalloid", 3000, 300); Advance(d, 600);
        Check(d.Current.FactorActivity > 0.7 && d.Current.FactorActivity < 0.85, $"Verdünnung: Faktoren {d.Current.FactorActivity:P0}");
        // Massivtransfusion nur mit EK: Faktoren fallen deutlich, Plasma hält sie
        Func<string, VitalSigns> mt = plasma =>
        {
            var x = Trias(1500);
            x.ApplyInjury(new InjuryEvent { InjuryId = "x", Effect = InjuryEffectType.Hemorrhage, Compartment = "Liver", Severity = 1, BaseRate_mL_min = 60, MaxTotalLoss_mL = 8000, Lesion = "parenchymal" });
            Give(x, InterventionType.Medication, "TXA");
            Give(x, InterventionType.FluidInfusion, "Blood", 3000, 100);
            if (plasma != null) Give(x, InterventionType.FluidInfusion, plasma, 2000, 70);
            Advance(x, 1800);
            return x.Current;
        };
        var ekOnly = mt(null); var withFfp = mt("Plasma");
        Check(ekOnly.FactorActivity < 0.6, $"nur EK: Faktoren {ekOnly.FactorActivity:P0}");
        Check(withFfp.FactorActivity > ekOnly.FactorActivity + 0.15, $"EK + FFP: Faktoren {withFfp.FactorActivity:P0} statt {ekOnly.FactorActivity:P0}");
        // Fibrinogen 2 g hebt um ca. 0,6 g/L (Plasma ~3,1 L)
        var f = Trias(); Give(f, InterventionType.Medication, "Fibrinogen");
        Check(f.Current.Fibrinogen_g_L > 3.0 && f.Current.Fibrinogen_g_L < 3.3, $"Fibrinogen nach 2 g: {f.Current.Fibrinogen_g_L:F2} g/L");
        // Hyperfibrinolyse im Schock ohne TXA, mit TXA nicht
        Func<bool, double> lysis = txa => { var x = Trias(1400); if (txa) Give(x, InterventionType.Medication, "TXA"); Advance(x, 1200); return x.Current.Fibrinogen_g_L; };
        double noTxa = lysis(false), withTxa = lysis(true);
        Check(noTxa < 2.0 && Math.Abs(withTxa - 2.5) < 1e-6, $"Fibrinogen nach 20 min Schock: ohne TXA {noTxa:F2}, mit TXA {withTxa:F2} g/L");
        // Einzelfaktoren der wirksamen Gerinnung
        double c0 = MockPhysiologyEngine.Coagulation(1, 1, 37, 7.4, 1.2);
        Check(Math.Abs(c0 - 1) < 1e-9, "normal 1");
        Check(Math.Abs(MockPhysiologyEngine.Coagulation(1, 1, 33, 7.4, 1.2) - 0.85) < 1e-9, "33 °C: 0,85");
        Check(Math.Abs(MockPhysiologyEngine.Coagulation(1, 1, 37, 7.0, 1.2) - 0.4) < 1e-9, "pH 7,0: 0,4 (FVIIa/TF −60 %, Meng 2003)");
        Check(MockPhysiologyEngine.Coagulation(1, 1, 37, 7.4, 0.8) < 0.8, "iCa 0,8 bremst");
        Check(MockPhysiologyEngine.Coagulation(0.2, 1, 37, 7.4, 1.2) == 0 && MockPhysiologyEngine.Coagulation(1, 0.8 / 2.5, 37, 7.4, 1.2) == 0, "Faktoren 20 % bzw. Fibrinogen 0,8 g/L: keine Gerinnung");
        // Schlechte Gerinnung verstärkt eine diffuse Blutung bis ×2
        Func<double, double> bleed = temp =>
        {
            var x = Trias(0, temp);
            x.ApplyInjury(new InjuryEvent { InjuryId = "x", Effect = InjuryEffectType.Hemorrhage, Compartment = "Liver", Severity = 1, BaseRate_mL_min = 30, MaxTotalLoss_mL = 5000, Lesion = "parenchymal" });
            Advance(x, 120); return x.InjuryBloodLoss_mL("x");
        };
        double warmB = bleed(37), coldB = bleed(31);
        Check(coldB > 1.2 * warmB, $"Leberblutung 2 min: 37 °C {warmB:F0} mL, 31 °C {coldB:F0} mL");
    }

    static void DrugEffects()
    {
        Func<double, string, bool, VitalSigns> after = (loss, drug, intubate) =>
        {
            var x = Trias(loss);
            if (intubate) Give(x, InterventionType.Intubation, null);
            if (drug != null) Give(x, InterventionType.Medication, drug);
            Advance(x, 120); return x.Current;
        };
        var n0 = after(0, null, false); var nP = after(0, "Propofol", false);
        var s0 = after(1500, null, false); var sP = after(1500, "Propofol", false);
        double dropN = 1 - nP.MeanArterialPressure_mmHg / n0.MeanArterialPressure_mmHg, dropS = 1 - sP.MeanArterialPressure_mmHg / s0.MeanArterialPressure_mmHg;
        Check(dropN > 0.15 && dropN < 0.25, $"Propofol normovoläm: MAD −{dropN:P0} (Vale 2024: 16–23 %)");
        Check(dropS > dropN + 0.1, $"Propofol im Schock: MAD −{dropS:P0}");
        var f = after(0, "Fentanyl", false); var fi = after(0, "Fentanyl", true);
        Check(f.RespirationRate_bpm < 0.9 * n0.RespirationRate_bpm && f.SpO2_percent < n0.SpO2_percent, $"Fentanyl spontan: AF {f.RespirationRate_bpm:F0} statt {n0.RespirationRate_bpm:F0}, SpO2 {f.SpO2_percent:F0}");
        Check(fi.RespirationRate_bpm == 14, "Fentanyl beatmet: keine Atemdepression");
        Check(f.HeartRate_bpm < n0.HeartRate_bpm, "Fentanyl senkt die HF");
        var k = after(0, "Ketamin", false); var kS = after(2000, "Ketamin", false); var kS0 = after(2000, null, false);
        Check(k.SystolicBP_mmHg > n0.SystolicBP_mmHg * 1.05 && k.HeartRate_bpm > n0.HeartRate_bpm + 5, $"Ketamin: RR {k.SystolicBP_mmHg:F0}, HF {k.HeartRate_bpm:F0}");
        Check(Math.Abs(kS.SystolicBP_mmHg - kS0.SystolicBP_mmHg) < 0.5, "Ketamin im tiefen Schock: kein RR-Anstieg");
        Check(k.RespirationRate_bpm == n0.RespirationRate_bpm, "Ketamin: keine Atemdepression");
        // Wirkung klingt ab
        var late = Trias(); Give(late, InterventionType.Medication, "Propofol"); Advance(late, 20 * 60);
        Check(Math.Abs(late.Current.MeanArterialPressure_mmHg - Trias().Current.MeanArterialPressure_mmHg) < 0.5, "Propofol nach 20 min abgeklungen");
        // Calcium: Massivtransfusion senkt iCa und RR, CaCl2 hebt beides
        var ca = Trias(); Give(ca, InterventionType.FluidInfusion, "Blood", 2400, 400); Advance(ca, 400);
        double ica = ca.Current.IonizedCalcium, sbp = ca.Current.SystolicBP_mmHg;
        Give(ca, InterventionType.Medication, "Calcium"); Give(ca, InterventionType.Medication, "Calcium");
        Check(ica < 0.8 && Math.Abs(ca.Current.IonizedCalcium - ica - 0.4) < 1e-9, $"iCa nach 8 EK {ica:F2}, nach 2 g CaCl2 {ca.Current.IonizedCalcium:F2}");
        Check(ca.Current.SystolicBP_mmHg > sbp + 6, $"RR durch Calcium {sbp:F0} → {ca.Current.SystolicBP_mmHg:F0}");
    }

    static void Dosing()
    {
        var defs = Interventions.interventions.ToDictionary(i => i.id);
        foreach (var iv in Interventions.interventions.Where(i => i.dose != null))
        {
            var d = iv.dose;
            Check(d.min <= d.usualMin && d.usualMin <= d.reference && d.reference <= d.usualMax && d.usualMax <= d.max && d.step > 0,
                  $"{iv.id}: Bereich {d.min}/{d.usualMin}/{d.reference}/{d.usualMax}/{d.max}");
            Check(Math.Abs(d.Clamp(d.reference) - d.reference) < 1e-9, $"{iv.id}: Referenz nicht im Raster");
            Check(!d.perKg || !string.IsNullOrEmpty(d.absoluteUnit), $"{iv.id}: Einheit der Gesamtdosis fehlt");
            Check(Math.Abs(iv.ToEvent(d.reference).DoseFactor - 1) < 1e-12, $"{iv.id}: Referenz ergibt Faktor 1");
        }
        var pro = defs["propofol"].dose;
        Check(pro.Format(1.5, 75) == "1,5 mg/kg (113 mg)", pro.Format(1.5, 75));
        Check(pro.Clamp(9) == 3 && pro.Clamp(1.6) == 1.5 && !pro.Usual(3) && pro.Usual(2), "Raster und üblicher Bereich");
        Check(defs["noradrenalin"].dose.Usual(0), "Perfusor aus ist keine Fehldosierung");

        Func<double, string, double, VitalSigns> bolus = (loss, drug, f) =>
        {
            var x = Trias(loss);
            x.ApplyIntervention(new InterventionEvent { Type = InterventionType.Medication, Compound = drug, DoseFactor = f });
            Advance(x, 120); return x.Current;
        };
        double map0 = Trias(1500).Current.MeanArterialPressure_mmHg;
        Func<double, double> propDrop = f => 1 - bolus(1500, "Propofol", f).MeanArterialPressure_mmHg / map0;
        double low = propDrop(1 / 3.0), std = propDrop(1), high = propDrop(5 / 3.0);
        Check(low < std && std < high, $"Propofol im Schock: 0,5 mg/kg −{low:P0}, 1,5 −{std:P0}, 2,5 −{high:P0}");
        Check(low < 0.2, $"reduzierte Dosis im Schock verträglicher: −{low:P0}");
        // Fentanyl 300 µg beim spontan atmenden Patienten: Apnoe-nahe Atemdepression
        double rr0 = Trias().Current.RespirationRate_bpm;
        var f3 = bolus(0, "Fentanyl", 3); var f1 = bolus(0, "Fentanyl", 1);
        Check(f3.RespirationRate_bpm < f1.RespirationRate_bpm && f3.SpO2_percent < 90, $"Fentanyl 300 µg: AF {f3.RespirationRate_bpm:F0} (100 µg: {f1.RespirationRate_bpm:F0}, ohne {rr0:F0}), SpO2 {f3.SpO2_percent:F0}");
        // Wirkdauer wächst mit der Dosis
        Check(MockPhysiologyEngine.DrugLevel(MockPhysiologyEngine.Drugs["Fentanyl"], 35, 3) > MockPhysiologyEngine.DrugLevel(MockPhysiologyEngine.Drugs["Fentanyl"], 35, 1),
              "höhere Dosis wirkt länger");
        // Fibrinogen 4 g hebt doppelt so viel wie 2 g; TXA 0,5 g wirkt, 0 nicht
        double fib2 = bolus(0, "Fibrinogen", 1).Fibrinogen_g_L - 2.5, fib4 = bolus(0, "Fibrinogen", 2).Fibrinogen_g_L - 2.5;
        Check(Math.Abs(fib4 - 2 * fib2) < 1e-6, $"Fibrinogen 2 g +{fib2:F2}, 4 g +{fib4:F2} g/L");
        // Noradrenalin: Rate verstellen, sättigend, stoppen
        Func<double[], double> na = rates =>
        {
            var x = Trias(1500);
            foreach (var r in rates) x.ApplyIntervention(new InterventionEvent { Type = InterventionType.Vasopressor, DoseFactor = r });
            Advance(x, 10); return x.Current.SystolicBP_mmHg;
        };
        double sbp0 = na(new double[0]), sbp1 = na(new[] { 1.0 }), sbp3 = na(new[] { 3.0 }), sbp10 = na(new[] { 10.0 }), stop = na(new[] { 3.0, 0 });
        Check(Math.Abs(sbp1 - sbp0 - 20) < 0.5 && sbp3 > sbp1 && sbp10 - sbp0 < 40, $"Noradrenalin RRsys ohne {sbp0:F0}, 0,1 {sbp1:F0}, 0,3 {sbp3:F0}, 1,0 {sbp10:F0}");
        Check(Math.Abs(stop - sbp0) < 0.5, "Perfusor aus: Wirkung weg");
    }

    static T JsonRoundTrip<T>(T o)
    {
        var ser = new DataContractJsonSerializer(typeof(T));
        using (var ms = new MemoryStream()) { ser.WriteObject(ms, o); ms.Position = 0; return (T)ser.ReadObject(ms); }
    }

    static void RescueChecks()
    {
        var rf = Load<RescueFile>("rescue.json");
        var src = new HashSet<string>(rf.sources.Select(x => x.id));
        Check(rf.methods.All(m => string.IsNullOrEmpty(m.sourceId) || src.Contains(m.sourceId)), "Rettung: Quellen");
        var free = Rescue.Situation(rf, 0.05, 0, 0.05, true);
        Check(!free.Trapped && !free.Jammed && Rescue.AutoMethod(free, true, false) == "selbst", "frei und gehfähig → Selbstbefreiung");
        var foot = Rescue.Situation(rf, 0, 0.15, 0, false);
        Check(foot.Trapped && Rescue.AutoMethod(foot, false, true) == "schonend", "Fußraum 15 cm → eingeklemmt, schonende Rettung");
        var jam = Rescue.Situation(rf, 0.1, 0, 0.2, false);
        Check(!jam.Trapped && jam.Jammed, "Tür 20 cm verformt → eingeschlossen");
        var red = Rescue.Situation(rf, 0, 0, 0, false);
        Check(red.CannotSelfExtricate && Rescue.AutoMethod(red, false, true) == "sofort", "kritisch, nicht eingeklemmt → Sofortrettung");
        var p1 = Rescue.Plan(rf, foot, "sofort", false);
        Check(p1.Replaced && p1.MethodId != "sofort", "Sofortrettung bei Einklemmung nicht möglich");
        var p2 = Rescue.Plan(rf, foot, "schonend", false);
        double fixedT = rf.arrival_min + rf.care_min + rf.transport_min;
        Check(Math.Abs(p2.Total_min - (fixedT + 30 + rf.trappedExtra_min)) < 1e-9, $"Eingeklemmt schonend: {p2.Total_min:0} min bis Schockraum");
        var p3 = Rescue.Plan(rf, free, "selbst", true);
        Check(p3.Total_min < p2.Total_min - 30, $"Selbstbefreiung {p3.Total_min:0} min");
        Check(Rescue.Plan(rf, Rescue.PedestrianSituation(), "", false).Total_min == fixedT, "Fußgänger: ohne Befreiung");

        // aus dem Fahrzeugmodell: Kreuzung 90° (Fahrer eingeschlossen bzw. eingeklemmt), Gegenverkehr (Fußraum)
        var vm = Load<NotfallSIM.Crash.VehicleModelFile>("vehicle_model.json");
        var file = Load<NotfallSIM.Crash.TrafficScenarioFile>("traffic_scenarios.json");
        Func<string, NotfallSIM.Crash.TrafficSim.Body> car = id => RunTraffic(file.scenarios.First(x => x.id == id), vm.vehicleTypes, 5).Bodies[0];
        double sd, fw, dr;
        var k = car("kreuzung_90");
        Rescue.SeatDeformation(k.Faces[NotfallSIM.Crash.TrafficSim.Left], k.Faces[0], true, -0.37, 0.21, 0.31, out sd, out fw, out dr);
        var ks = Rescue.Situation(rf, sd, fw, dr, false);
        Check(ks.Jammed || ks.Trapped, $"Kreuzung 90°: Fahrer {ks.Text}");
        var g = car("gegenverkehr");
        Rescue.SeatDeformation(g.Faces[NotfallSIM.Crash.TrafficSim.Left], g.Faces[0], true, -0.37, 0.21, 0.31, out sd, out fw, out dr);
        var gs = Rescue.Situation(rf, sd, fw, dr, false);
        Check(gs.Trapped && fw >= rf.trappedFootwell_m, $"Gegenverkehr 2×70 km/h: Fahrer {gs.Text}");
        var w = car("wand_frontal");
        Rescue.SeatDeformation(w.Faces[NotfallSIM.Crash.TrafficSim.Left], w.Faces[0], true, -0.37, 0.21, 0.31, out sd, out fw, out dr);
        Check(!Rescue.Situation(rf, sd, fw, dr, true).Trapped, $"Wand 56 km/h: nicht eingeklemmt (Fußraum {fw * 100:0} cm)");
        Console.WriteLine($"        Kreuzung: {ks.Text}; Gegenverkehr: {gs.Text}; eingeklemmt schonend {p2.Total_min:0} min, selbst {p3.Total_min:0} min");
    }

    /// <summary>Glasfläche der Seitenscheiben links/rechts (m², in der Längsebene) und ihr Höhenbereich.</summary>
    static void SideWindows(NotfallSIM.Crash.ShapeMesh m, out double left, out double right, out double low, out double high)
    {
        left = right = 0; low = 9; high = 0; var g = m.Tri[(int)NotfallSIM.Crash.ShapePart.Glas];
        for (int i = 0; i < g.Count; i += 3)
        {
            var c = new double[3][]; for (int k = 0; k < 3; k++) c[k] = new double[] { m.V[3 * g[i + k]], m.V[3 * g[i + k] + 1], m.V[3 * g[i + k] + 2] };
            double area = Math.Abs((c[1][1] - c[0][1]) * (c[2][2] - c[0][2]) - (c[1][2] - c[0][2]) * (c[2][1] - c[0][1])) / 2;
            if (!c.All(q => Math.Abs(q[0]) > 0.55) || area < 1e-5) continue;
            if (c[0][0] < 0) left += area; else right += area;
            low = Math.Min(low, c.Min(q => q[1])); high = Math.Max(high, c.Max(q => q[1]));
        }
    }

    static void VehicleShapeChecks()
    {
        var p = NotfallSIM.Crash.CarProfile.Make(4.6f, 1.8f, 2.75f, 0.25f, 0.95f, 0.95f, -1.35f, 1.0f, -0.85f, 0.35f, 1.45f, 1.15f, 1.0f, 0.85f, true);
        var m = NotfallSIM.Crash.VehicleShape.Car(p);
        // Flächen zeigen nach außen (Unity: Normale (b−a)×(c−a) zur Kamera), gemessen gegen die Längsachse
        int outward = 0, all = 0;
        var body = m.Tri[(int)NotfallSIM.Crash.ShapePart.Lack].Concat(m.Tri[(int)NotfallSIM.Crash.ShapePart.Glas]).ToList();
        for (int i = 0; i < body.Count; i += 3)
        {
            Func<int, int, float> c = (k, ax) => m.V[3 * body[i + k] + ax];
            float ux = c(1, 0) - c(0, 0), uy = c(1, 1) - c(0, 1), uz = c(1, 2) - c(0, 2), vx = c(2, 0) - c(0, 0), vy = c(2, 1) - c(0, 1), vz = c(2, 2) - c(0, 2);
            float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz;
            float gx = (c(0, 0) + c(1, 0) + c(2, 0)) / 3, gy = (c(0, 1) + c(1, 1) + c(2, 1)) / 3 - 0.8f;
            float d = nx * gx + ny * gy;
            if (Math.Abs(d) < 1e-9) continue;
            all++; if (d > 0) outward++;
        }
        Check(outward > 0.95 * all, $"PKW: {outward} von {all} Flächen nach außen");
        Func<int, float> maxZ = part => m.Tri[part].Where(i => Math.Abs(m.Rest[3 * i]) < 0.3f).Select(i => m.V[3 * i + 2]).Max();   // Mitte der Front
        float z0 = maxZ(0);
        var wheel = m.Tri[(int)NotfallSIM.Crash.ShapePart.Reifen].Select(i => m.V[3 * i + 2]).Max();
        NotfallSIM.Crash.VehicleShape.DeformCar(m, p, new NotfallSIM.Crash.DeformState { Front = 0.5f, Left = 0.3f, LeftPos = 0.2f });
        Check(Math.Abs((z0 - maxZ(0)) - 0.5f) < 0.03f, $"Front knautscht um {z0 - maxZ(0):0.00} m (0,5)");
        var leftAtDent = m.Tri[0].Where(i => Math.Abs(m.Rest[3 * i + 2] - 0.2f) < 0.06f && m.Rest[3 * i] < -0.85f && m.Rest[3 * i + 1] > 0.3f && m.Rest[3 * i + 1] < 1.0f).Select(i => m.V[3 * i] - m.Rest[3 * i]).DefaultIfEmpty(0).Max();
        Check(leftAtDent > 0.25f, $"Seite: Tür am Kontaktort {leftAtDent * 100:0} cm eingedrückt");
        Check(m.Tri[(int)NotfallSIM.Crash.ShapePart.Reifen].Where(i => m.Rigid[i]).All(i => m.V[3 * i + 2] == m.Rest[3 * i + 2]), "Räder bleiben starr");
        var moto = NotfallSIM.Crash.VehicleShape.Motorcycle(new NotfallSIM.Crash.VehicleShape.MotoProfile());
        float front = moto.Rest.Where((v, i) => i % 3 == 2).Max();
        NotfallSIM.Crash.VehicleShape.DeformMotorcycle(moto, 0.3f);
        float front2 = moto.V.Where((v, i) => i % 3 == 2).Max();
        Check(front - front2 > 0.25f, $"Motorrad: Gabel staucht ({(front - front2) * 100:0} cm)");
    }

    static void GlassChecks()
    {
        var p = NotfallSIM.Crash.CarProfile.Make(4.6f, 1.8f, 2.75f, 0.25f, 0.95f, 0.95f, -1.35f, 1.0f, -0.85f, 0.35f, 1.45f, 1.15f, 1.0f, 0.85f, true);
        var m = NotfallSIM.Crash.VehicleShape.Car(p);
        var panes = (NotfallSIM.Crash.Pane[])Enum.GetValues(typeof(NotfallSIM.Crash.Pane));
        Check(m.GlassPane.Count * 3 == m.Tri[(int)NotfallSIM.Crash.ShapePart.Glas].Count, "jedes Glas-Dreieck gehört zu einer Scheibe");
        // Seitenscheiben: links und rechts gleich groß und zwischen Bordkante und Dachholm (in Unity gesehen: rechte Seite war Blech)
        double winL, winR, winLow, winHigh; SideWindows(m, out winL, out winR, out winLow, out winHigh);
        Check(winL > 0.6 && Math.Abs(winL - winR) < 1e-3, $"Seitenscheiben links {winL:F2} m², rechts {winR:F2} m²");
        Check(winLow > p.Belt - 0.02 && winHigh > p.RoofY - 0.12, $"Seitenscheiben von {winLow:F2} bis {winHigh:F2} m Höhe");
        Check(panes.All(x => NotfallSIM.Crash.VehicleShape.PaneTriangles(m, x).Count > 0), "alle sechs Scheiben vorhanden");
        int all = m.Tri[(int)NotfallSIM.Crash.ShapePart.Glas].Count, lf = NotfallSIM.Crash.VehicleShape.PaneTriangles(m, NotfallSIM.Crash.Pane.LeftFront).Count;
        Check(NotfallSIM.Crash.VehicleShape.GlassWithout(m, 1 << (int)NotfallSIM.Crash.Pane.LeftFront).Count == all - lf, "zerfallene Scheibe fehlt im Glas");
        Check(NotfallSIM.Crash.VehicleShape.PaneTriangles(m, NotfallSIM.Crash.Pane.LeftFront).All(i => m.Rest[3 * i] < 0), "Seitenscheibe vorn links liegt links");

        // ESG: bricht bei Türeindrückung am Fenster, nicht auf der anderen Seite; Heck ab 25 cm
        float zc = NotfallSIM.Crash.GlassBreak.PaneCenterZ(p, NotfallSIM.Crash.Pane.LeftFront);
        var side = new NotfallSIM.Crash.DeformState { Left = 0.29f, LeftPos = zc };
        Check(NotfallSIM.Crash.GlassBreak.Breaks(side, p, NotfallSIM.Crash.Pane.LeftFront) && !NotfallSIM.Crash.GlassBreak.Breaks(side, p, NotfallSIM.Crash.Pane.RightFront), "Seitenaufprall links: linke Scheibe zerfällt, rechte nicht");
        Check(!NotfallSIM.Crash.GlassBreak.Breaks(new NotfallSIM.Crash.DeformState { Left = 0.02f, LeftPos = zc }, p, NotfallSIM.Crash.Pane.LeftFront), "2 cm Eindrückung: Scheibe hält");
        Check(NotfallSIM.Crash.GlassBreak.Breaks(new NotfallSIM.Crash.DeformState { Rear = 0.3f }, p, NotfallSIM.Crash.Pane.Rear), "Heck 30 cm: Heckscheibe zerfällt");
        Check(!NotfallSIM.Crash.GlassBreak.Breaks(new NotfallSIM.Crash.DeformState { Front = 1f }, p, NotfallSIM.Crash.Pane.Front), "Frontscheibe (VSG) zerfällt nie");
        Check(Math.Abs(GlassBreak.HeadEquivalentSpeed(9, 0.5f) - 3) < 1e-4 && GlassBreak.HeadEquivalentSpeed(4, 4.5f) == 4 && GlassBreak.HeadEquivalentSpeed(4, 30) == 4, "Frontscheibe: Hand braucht die dreifache Geschwindigkeit, schwere Teile zählen wie der Kopf");
        Check(Math.Abs(NotfallSIM.Crash.GlassBreak.CrackRadius(3) - 0.07f) < 1e-4 && NotfallSIM.Crash.GlassBreak.CrackRadius(40) <= 0.35f, "Rissradius 7 cm an der Schwelle, höchstens 35 cm");

        // Rissbild: deterministisch, im Radius
        var c1 = NotfallSIM.Crash.GlassCrack.Pattern(42, 0.25f); var c2 = NotfallSIM.Crash.GlassCrack.Pattern(42, 0.25f);
        Check(c1.Count > 40 && c1.Count == c2.Count && c1.Zip(c2, (a, b) => a.A1 == b.A1 && a.B1 == b.B1).All(x => x), $"Rissbild: {c1.Count} Stücke, gleich bei gleichem Startwert");
        Check(c1.All(g => Math.Sqrt(g.A1 * g.A1 + g.B1 * g.B1) < 0.25 * 1.3), "Rissbild bleibt im Radius");

        // Punkt auf der Frontscheibe verankern; folgt der Wölbung
        float sx, sy, sz;
        NotfallSIM.Crash.VehicleShape.ShieldPoint(p, -0.3f, (p.CowlZ + p.RoofFrontZ) / 2, 0, 0, out sx, out sy, out sz);
        var shieldTris = NotfallSIM.Crash.VehicleShape.PaneTriangles(m, NotfallSIM.Crash.Pane.Front);
        NotfallSIM.Crash.VehicleShape.Anchor an, off;
        Check(NotfallSIM.Crash.VehicleShape.Attach(m, shieldTris, sx, sy, sz, out an), "Punkt auf der Frontscheibe verankert");
        Check(!NotfallSIM.Crash.VehicleShape.Attach(m, shieldTris, sx, sy, p.Length, out off), "Punkt vor dem Auto: nicht auf der Scheibe");
        float ex, ey, ez, nx, ny, nz;
        NotfallSIM.Crash.VehicleShape.Evaluate(m, an, out ex, out ey, out ez, out nx, out ny, out nz);
        Check(Math.Abs(ex - sx) < 0.01 && Math.Abs(ey - sy) < 0.02 && Math.Abs(ez - sz) < 0.02, "Ruhelage: verankerter Punkt liegt am Ort");
        NotfallSIM.Crash.VehicleShape.DeformCar(m, p, new NotfallSIM.Crash.DeformState());
        NotfallSIM.Crash.VehicleShape.BulgeShield(m, p, -0.3f, sz, -0.08f, 0.25f);
        float bx, by, bz;
        NotfallSIM.Crash.VehicleShape.Evaluate(m, an, out bx, out by, out bz, out nx, out ny, out nz);
        float moved = (float)Math.Sqrt((bx - ex) * (bx - ex) + (by - ey) * (by - ey) + (bz - ez) * (bz - ez));
        Check(moved > 0.04f && by < ey, $"Wölbung nach innen: Anprallort {moved * 100:0} cm eingedrückt");
        var frame = shieldTris.Where(i => Math.Abs(m.Rest[3 * i + 2] - p.CowlZ) < 0.03f).ToList();
        Check(frame.Count > 0 && frame.All(i => Math.Abs(m.V[3 * i + 1] - m.Rest[3 * i + 1]) < 1e-4), "Rahmen (Spritzwand) bleibt fest");

        // Verletzungszeichen
        var mark = NotfallSIM.Anatomy.CrashMarks.GlassDicing("Kopf", "Kopf", new[] { -0.1f, 1.6f, 0f }, new[] { -0.05f, 1.6f, 0f }, "Seitenscheibe vorn links", 0);
        Check(mark.Mark.kind == "glassplitter" && mark.Finding.Contains("links seitlich"), $"Glassplitter-Zeichen: {mark.Finding}");
        var visuals = File.ReadAllText(Path.Combine(DataRoot, "injury_visuals.json"));
        Check(visuals.Contains("\"id\": \"glassplitter\""), "Darstellung „glassplitter“ in injury_visuals.json");
    }

    static void FractureChecks()
    {
        var specs = NotfallSIM.Crash.FractureSpecs.For(new[] { "unterschenkelfraktur_rechts", "femur_schaft_rechts", "rippenserienfraktur_links" });
        Check(specs.Count == 2 && specs[0].Segment == "Oberschenkel rechts" && specs[1].Segment == "Unterschenkel rechts", "Femur vor Unterschenkel, Rippen ohne Fehlstellung");
        Check(specs[0].Distal.Contains("Unterschenkel rechts"), "Femurbruch nimmt den Unterschenkel mit");
        var both = NotfallSIM.Crash.FractureSpecs.For(new[] { "unterschenkelfraktur_rechts", "unterschenkel_offen_rechts" });
        Check(both.Count == 1 && both[0].InjuryId == "unterschenkel_offen_rechts", "geschlossen + offen am selben Segment: eine (stärkere) Fehlstellung");
        var defs = Injuries.injuries.Select(d => d.id).ToList();
        Check(NotfallSIM.Crash.FractureSpecs.All.All(s => defs.Contains(s.InjuryId)), "alle Frakturen gibt es in injuries.json");
        Check(NotfallSIM.Crash.FractureSpecs.DistalShare(-0.1f) == 0 && NotfallSIM.Crash.FractureSpecs.DistalShare(0.1f) == 1 && Math.Abs(NotfallSIM.Crash.FractureSpecs.DistalShare(0) - 0.5f) < 1e-6, "Haut: proximal 0, distal 1, an der Bruchstelle halb");
        Check(NotfallSIM.Crash.FractureSpecs.AngleAt(0.1f, 0.2f, 22) == 0 && NotfallSIM.Crash.FractureSpecs.AngleAt(0.3f, 0.2f, 22) == 22, "Knick erst ab dem Bruch, dann voll");
    }

    static void SoftBodyChecks()
    {
        // Ein Balken: schwingt elastisch ohne Energieverlust; über der Fließkraft bleibt er verformt
        var e = new NotfallSIM.Crash.SoftBody();
        e.AddNode(0, 0, 0, 1); e.AddNode(0, 0, 1, 1);
        e.AddBeam(0, 1, 1000, 1000, 0.02);
        e.Build(0);
        e.Vz[1] = 0.1;   // unter der Fließgrenze: ½·0,5·0,1² = 2,5 mJ gegen ½·1000·0,02 = 10 J
        double e0 = e.KineticEnergy(), dtE = e.StableStep() / 10;   // Energiefehler des Verfahrens wächst mit dem Schritt
        for (int i = 0; i < 20000; i++) e.Step(dtE);
        double eEl = e.KineticEnergy() + 0.5 * e.K[0] * Math.Pow(Math.Sqrt(Math.Pow(e.Z[1] - e.Z[0], 2)) - e.Lp[0], 2);
        Check(Math.Abs(eEl - e0) / e0 < 0.02 && e.PlasticWork == 0, $"elastischer Balken: Energie bleibt erhalten ({(eEl - e0) / e0 * 100:0.0} %)");
        var pl = new NotfallSIM.Crash.SoftBody();
        pl.AddNode(0, 0, 0, 1e6); pl.AddNode(0, 0, 1, 10);
        pl.AddBeam(0, 1, 1000, 1000, 0.02, 5);
        pl.Build();
        pl.Vz[1] = -6;   // 180 J gegen 1000 N: ca. 17 cm bleibende Stauchung (10 J federn elastisch zurück, etwas nimmt die Dämpfung)
        double dtP = pl.StableStep();
        for (int i = 0; i < (int)(0.5 / dtP); i++) pl.Step(dtP);
        Check(pl.Lp[0] < 0.86 && pl.Lp[0] > 0.81 && pl.PlasticWork > 145 && pl.PlasticWork < 180, $"Fließen: Balken bleibt {100 * (1 - pl.Lp[0]):0.0} cm kürzer, Arbeit {pl.PlasticWork:0} J von 180 J");

        // PKW gegen die starre Wand, verglichen mit der Front-Kennlinie (vehicle_model.json › vehicleTypes › pkw)
        var vm = Load<NotfallSIM.Crash.VehicleModelFile>("vehicle_model.json");
        var pkw = vm.vehicleTypes.First(t => t.id == "pkw");
        Func<double, double> curveCrush = v =>
        {
            double energy = 0.5 * pkw.mass_kg * v * v, x = 0, f0 = 0, done = 0;
            var d = pkw.front.deflection_m; var f = pkw.front.force_N;
            for (int i = 1; i < d.Length; i++)
            {
                double seg = 0.5 * (f[i - 1] + f[i]) * (d[i] - d[i - 1]);
                if (done + seg >= energy)
                {
                    // Trapez bis zur gesuchten Stelle (quadratische Gleichung)
                    double slope = (f[i] - f[i - 1]) / (d[i] - d[i - 1]), rest = energy - done;
                    double dx = Math.Abs(slope) < 1e-9 ? rest / f[i - 1] : (-f[i - 1] + Math.Sqrt(f[i - 1] * f[i - 1] + 2 * slope * rest)) / slope;
                    return d[i - 1] + dx;
                }
                done += seg; x = d[i]; f0 = f[i];
            }
            return x + (energy - done) / f0;
        };
        Func<NotfallSIM.Crash.SoftCar> build = () => NotfallSIM.Crash.SoftCar.Build(
            NotfallSIM.Crash.CarProfile.Make((float)pkw.length_m, (float)pkw.width_m, (float)pkw.wheelbase_m, 0.25f, 0.95f, 0.95f, -1.35f, 1.0f, -0.85f, 0.35f, 1.45f, 1.15f, 1.0f, 0.85f, true), pkw.mass_kg);
        var c30 = build(); var r30 = NotfallSIM.Crash.SoftCrash.IntoWall(c30, 30 / 3.6);
        var c56 = build(); var r56 = NotfallSIM.Crash.SoftCrash.IntoWall(c56, 56 / 3.6);
        var c80 = build(); var r80 = NotfallSIM.Crash.SoftCrash.IntoWall(c80, 80 / 3.6);
        double t30 = curveCrush(30 / 3.6), t56 = curveCrush(56 / 3.6), t80 = curveCrush(80 / 3.6);
        Console.WriteLine($"        Knautschweg Gerüst / Kennlinie: 30 km/h {r30.MaxCrush_m * 100:0} / {t30 * 100:0} cm, 56 km/h {r56.MaxCrush_m * 100:0} / {t56 * 100:0} cm, 80 km/h {r80.MaxCrush_m * 100:0} / {t80 * 100:0} cm; " +
                          $"56 km/h: Spitze {r56.PeakDecel_g:0} g, Zelle {r56.CabinShortening_m * 100:0.0} cm kürzer, {c56.Body.Count} Punkte, {c56.Body.Beams} Balken, Schritt {r56.Step_s * 1e6:0} µs");
        Check(Math.Abs(r56.MaxCrush_m - t56) / t56 < 0.12, $"56 km/h: Knautschweg {r56.MaxCrush_m * 100:0} cm (Kennlinie {t56 * 100:0} cm, ±12 %)");
        Check(Math.Abs(r30.MaxCrush_m - t30) / t30 < 0.20, $"30 km/h: Knautschweg {r30.MaxCrush_m * 100:0} cm (Kennlinie {t30 * 100:0} cm, ±20 %)");
        Check(Math.Abs(r80.MaxCrush_m - t80) / t80 < 0.20 && r80.MaxCrush_m > r56.MaxCrush_m, $"80 km/h: Knautschweg {r80.MaxCrush_m * 100:0} cm (Kennlinie {t80 * 100:0} cm, ±20 %)");
        Check(r56.CabinShortening_m < 0.05, $"56 km/h: Fahrgastzelle bleibt stehen ({r56.CabinShortening_m * 100:0.0} cm)");
        Check(r56.PeakDecel_g > 25 && r56.PeakDecel_g < 60, $"56 km/h: Verzögerung der Zelle {r56.PeakDecel_g:0} g (10-ms-Mittel)");
        double ke = 0.5 * pkw.mass_kg * Math.Pow(56 / 3.6, 2);
        Check(c56.Body.PlasticWork > 0.75 * ke && c56.Body.PlasticWork < 1.05 * ke, $"Energie: {c56.Body.PlasticWork / ke * 100:0} % der Bewegungsenergie in bleibender Verformung");
        double meanX = 0; for (int i = 0; i < c56.Body.Count; i++) meanX += c56.Body.X[i] - c56.Body.X0[i];
        Check(Math.Abs(meanX / c56.Body.Count) < 0.01, "volle Überdeckung: bleibt symmetrisch");
        var again = build(); var rAgain = NotfallSIM.Crash.SoftCrash.IntoWall(again, 56 / 3.6);
        Check(rAgain.MaxCrush_m == r56.MaxCrush_m, "gleiches Ergebnis bei Wiederholung");

        // 40 % Überdeckung: weniger tragende Struktur → mehr Knautschweg, Zelle wird eingedrückt, Fahrzeug dreht sich
        var cOff = build(); var rOff = NotfallSIM.Crash.SoftCrash.IntoWall(cOff, 56 / 3.6, 0.4);
        Check(rOff.MaxCrush_m > r56.MaxCrush_m && rOff.CabinShortening_m > r56.CabinShortening_m,
              $"40 % versetzt, 56 km/h: Knautschweg {rOff.MaxCrush_m * 100:0} cm, Zelle {rOff.CabinShortening_m * 100:0} cm kürzer");

        // Schrittweise mitgerechnet wie im Crash-Rig (0,1-ms-Schritte): gleiches Ergebnis, Fahrzeug des Aufrufers bleibt an der Wand
        var cRun = build(); cRun.SetSeat(0.2);
        var run = new NotfallSIM.Crash.SoftCrashRun(cRun, 56 / 3.6);
        double carZ = 0, worstGap = 0, minSpeed = 99;
        for (int i = 0; i < 2500; i++)
        {
            run.Advance(1e-4);
            carZ += run.Speed * 1e-4;
            minSpeed = Math.Min(minSpeed, run.Speed);
            if (i % 20 == 0)
            {
                var snap = run.Snapshot();
                for (int j = 0; j < cRun.Body.Count; j++) worstGap = Math.Max(worstGap, snap[3 * j + 2] + carZ - cRun.Body.WallZ);
            }
        }
        Check(Math.Abs(run.MaxCrush - r56.MaxCrush_m) < 0.03, $"schrittweise: Knautschweg {run.MaxCrush * 100:0} cm wie im Einzellauf ({r56.MaxCrush_m * 100:0} cm)");
        Check(worstGap < 0.005, $"schrittweise: kein Punkt ragt durch die Wand (größte Abweichung {worstGap * 1000:0.0} mm)");
        Check(run.MaxIntrusion < 0.03 && run.Intrusion >= 0, $"56 km/h: Spritzwand dringt {run.MaxIntrusion * 100:0.0} cm ein");
        Check(minSpeed < 0 && minSpeed > -3.5, $"Rückprall {-minSpeed:0.0} m/s");
        var cFast = build(); cFast.SetSeat(0.2);
        var runFast = new NotfallSIM.Crash.SoftCrashRun(cFast, 90 / 3.6);
        for (int i = 0; i < 2500; i++) runFast.Advance(1e-4);
        Check(runFast.MaxIntrusion > run.MaxIntrusion + 0.02, $"90 km/h: Spritzwand dringt {runFast.MaxIntrusion * 100:0} cm ein (mehr als bei 56 km/h)");

        // Haut folgt dem Gerüst
        var mesh = NotfallSIM.Crash.VehicleShape.Car(c56.Profile); mesh.Freeze();
        var fresh = build();
        var skin0 = new NotfallSIM.Crash.SoftSkin(mesh, fresh.Body); skin0.Apply();
        Check(Enumerable.Range(0, mesh.Count * 3).All(i => Math.Abs(mesh.V[i] - mesh.Rest[i]) < 1e-6), "Haut: ohne Verformung unverändert");
        var skin = new NotfallSIM.Crash.SoftSkin(mesh, c56.Body); skin.Apply();
        float frontMax = float.MinValue, rearMin = float.MaxValue;
        for (int i = 0; i < mesh.Count; i++) { frontMax = Math.Max(frontMax, mesh.V[3 * i + 2]); rearMin = Math.Min(rearMin, mesh.V[3 * i + 2]); }
        double len = frontMax - rearMin;
        Check(frontMax < c56.Body.WallZ + 0.05 && len < pkw.length_m - 0.35 && len > pkw.length_m - 0.9, $"Haut: Fahrzeug nach 56 km/h {len:0.00} m lang (vorher {pkw.length_m:0.00} m), nichts ragt durch die Wand");
    }

    static int SkinHoles(AnatomyMeshData md)
    {
        int nIdx = md.Info.submeshes[0] + md.Info.submeshes[1];
        var e = new Dictionary<long, int>();
        for (int q = 0; q < nIdx; q += 3)
            for (int j = 0; j < 3; j++)
            {
                int p0 = md.Indices[q + j], p1 = md.Indices[q + (j + 1) % 3];
                long key = p0 < p1 ? ((long)p0 << 32) | (uint)p1 : ((long)p1 << 32) | (uint)p0;
                e[key] = e.TryGetValue(key, out int cc) ? cc + 1 : 1;
            }
        var adj = new Dictionary<int, List<int>>();
        foreach (var kv in e.Where(x => x.Value == 1))
        {
            int p0 = (int)(kv.Key >> 32), p1 = (int)(kv.Key & 0xffffffff);
            if (!adj.ContainsKey(p0)) adj[p0] = new List<int>(); if (!adj.ContainsKey(p1)) adj[p1] = new List<int>();
            adj[p0].Add(p1); adj[p1].Add(p0);
        }
        int loops = 0; var seen = new HashSet<int>();
        foreach (var v0 in adj.Keys)
        {
            if (!seen.Add(v0)) continue;
            loops++; var st = new Stack<int>(); st.Push(v0);
            while (st.Count > 0) foreach (var nb in adj[st.Pop()]) if (seen.Add(nb)) st.Push(nb);
        }
        return loops;
    }

    static void IncisionChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var tissue = SkinCut.TissueFromModel(data);
        var lap = Incisions.Laparotomy(data);
        Check(lap.Count == 1, "Laparotomie: ein Schnitt");
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var rl = SkinCut.Apply(data.Meshes[0], lap[0], null, null, null, tissue);
        var sev = SkinCut.Severed(data, rl.Geometry);
        Console.WriteLine($"        Laparotomie {rl.Length_m * 100:F0} cm, {rl.WallTriangles} Wanddreiecke, Bauchdecke bis {rl.Geometry.Depth * 1000:F0} mm, {sw.ElapsedMilliseconds} ms; durchtrennt: {string.Join(", ", sev.Select(x => x.Label))}");
        Check(rl.Length_m > 0.25 && rl.Length_m < 0.42, "Laparotomie Xiphoid bis über die Symphyse (25–42 cm)");
        Check(rl.Geometry.Depth > 0.008 && rl.Geometry.Depth < 0.07, "bis vor die Organe (Bauchdecke 0,8–7 cm)");
        Check(SkinHoles(rl.Mesh) == 1, "Haut nur am Schnitt offen");
        Check(rl.Source.Length == rl.Mesh.Positions.Length / 3 && rl.Source.All(i => i >= 0 && i < data.Meshes[0].Positions.Length / 3), "Herkunft je Ecke");

        // Schnitt quer über die Beugeseite des rechten Unterarms, 2 cm tief: A. radialis durchtrennt
        {
            var ra = data.Meshes.First(m => m.Info.name == "A. radialis rechts" || m.Info.label == "A. radialis rechts").Positions;
            int nr = ra.Length / 3;
            var mid = Enumerable.Range(0, nr).OrderBy(i => ra[3 * i + 1]).Skip(nr / 2).First();
            float ax = ra[3 * mid], ay = ra[3 * mid + 1], az = ra[3 * mid + 2];
            var skin = data.Meshes[0];
            // nächster Hautpunkt über der Arterie, Schnitt quer zum Unterarm
            int best = 0; double bd = double.MaxValue;
            for (int q = 0; q < skin.Positions.Length / 3; q++)
            {
                double dx = skin.Positions[3 * q] - ax, dy = skin.Positions[3 * q + 1] - ay, dz = skin.Positions[3 * q + 2] - az;
                double dd = dx * dx + dy * dy + dz * dz;
                if (dd < bd) { bd = dd; best = q; }
            }
            float px = skin.Positions[3 * best], py = skin.Positions[3 * best + 1], pz = skin.Positions[3 * best + 2];
            double ox = px - ax, oz = pz - az, ol = Math.Sqrt(ox * ox + oz * oz);
            float cx = (float)(-oz / ol), cz = (float)(ox / ol);   // quer zur Längsachse (y) und zur Richtung Arterie→Haut
            Console.WriteLine($"        A. radialis {Math.Sqrt(bd) * 1000:F0} mm unter der Haut");
            var rf = SkinCut.Apply(skin, new SkinCutSpec { Start = new[] { px - 0.02f * cx, py, pz - 0.02f * cz }, End = new[] { px + 0.02f * cx, py, pz + 0.02f * cz },
                                                          Inside = new[] { ax, ay, az }, Depth_m = 0.02 }, null, null, null, tissue);
            Check(rf != null, "Unterarm geschnitten");
            var sevR = SkinCut.Severed(data, rf.Geometry);
            Console.WriteLine($"        Unterarm beugeseitig 4 cm × 2 cm: durchtrennt {string.Join(", ", sevR.Select(x => x.Label))}");
            Check(sevR.Any(x => x.Label.Contains("radialis rechts")), "tiefer Schnitt über der A. radialis durchtrennt sie");
            // Blutung: Ruhedurchfluss der A. radialis (36,8 mL/min) gegen die Grundrate der Unterarm-Schnittverletzung (40 mL/min)
            var im = Load<NotfallSIM.Crash.ImpactModelFile>("impact_model.json");
            var bleed = NotfallSIM.Crash.ImpactModel.FromSeveredVessels(im, sevR.Select(x => x.Label), id => id.StartsWith("schnittverletzung_unterarm") ? 40 : 150);
            Console.WriteLine("        Blutung: " + string.Join("; ", bleed.Select(x => $"{x.InjuryId} Schweregrad {x.Severity:F2} ({x.Reason})")));
            Check(bleed.Count == 1 && bleed[0].InjuryId == "schnittverletzung_unterarm_rechts" && Math.Abs(bleed[0].Severity - 0.92) < 0.01, "durchtrennte A. radialis rechts blutet mit ihrem Ruhedurchfluss");
            var both = NotfallSIM.Crash.ImpactModel.FromSeveredVessels(im, new[] { "A. radialis links", "A. ulnaris links", "A. femoralis rechts", "N. radialis links" }, id => id.StartsWith("schnittverletzung_unterarm") ? 40 : 150);
            Check(both.Count == 2 && both.First(x => x.InjuryId == "schnittverletzung_unterarm_links").Severity == 1 && both.Any(x => x.InjuryId == "stichverletzung_oberschenkel_rechts"),
                  "zwei Unterarmarterien addieren sich (höchstens 1), A. femoralis → Oberschenkel, Nerv ohne Blutung");
            var prox = NotfallSIM.Crash.ImpactModel.FromSeveredVessels(im, new[] { "A. axillaris / brachialis rechts", "A. poplitea / tibialis posterior links" }, id => id.StartsWith("schnittverletzung_oberarm") ? 75 : 72);
            Check(prox.Count == 2 && prox.Any(x => x.InjuryId == "schnittverletzung_oberarm_rechts" && x.Severity > 0.99) && prox.Any(x => x.InjuryId == "gefaessverletzung_kniekehle_links" && x.Severity == 1),
                  "A. brachialis → Oberarm-Gefäßverletzung, A. poplitea → Kniekehle");
            var neck = NotfallSIM.Crash.ImpactModel.FromSeveredVessels(im, new[] { "A. carotis communis rechts", "V. jugularis interna links" }, _ => 150);
            Check(neck.Count == 2 && neck.All(x => x.Severity == 1) && neck.Any(x => x.InjuryId == "stichverletzung_hals_rechts") && neck.Any(x => x.InjuryId == "stichverletzung_hals_links"),
                  "A. carotis (415 mL/min) und V. jugularis (317 mL/min) → Halsverletzung mit voller Rate");
        }

        var cs = Incisions.Clamshell(data);
        Check(cs.Count == 2, "Clamshell: je Seite ein Schnitt");
        var md = data.Meshes[0]; float[] dep = null, sub = null, kind = null, col = null;
        var allSev = new List<string>();
        foreach (var spec in cs)
        {
            var r = SkinCut.Apply(md, spec, null, dep, sub, tissue, kind, col);
            Check(r != null, "Clamshell-Abschnitt geschnitten");
            md = r.Mesh; dep = r.WallDepth; sub = r.Subcutis; kind = r.Tissue; col = r.TissueColor;
            allSev.AddRange(SkinCut.Severed(data, r.Geometry).Select(x => x.Label));
        }
        var dump = Environment.GetEnvironmentVariable("NOTFALLSIM_DUMP4");
        if (!string.IsNullOrEmpty(dump))
            using (var w = new StreamWriter(dump))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture; int n = md.Positions.Length / 3;
                for (int i = 0; i < n; i++) w.WriteLine(string.Format(ci, "v {0} {1} {2} {3} {4} {5}", md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2], dep[i], kind[i], sub[i]));
                int o = 0;
                for (int sm = 0; sm < 3; sm++)
                {
                    w.WriteLine($"g sub{sm}");
                    for (int q = o; q + 2 < o + md.Info.submeshes[sm]; q += 3) w.WriteLine($"f {md.Indices[q] + 1} {md.Indices[q + 1] + 1} {md.Indices[q + 2] + 1}");
                    o += md.Info.submeshes[sm];
                }
            }
        int holes = SkinHoles(md);
        Console.WriteLine($"        Clamshell: {holes} Öffnung(en), durchtrennt: {string.Join(", ", allSev.Distinct())}");
        Check(holes == 2, "Clamshell: links und rechts je eine Öffnung");
        Check(!allSev.Any(x => x.Contains("axillaris") || x.Contains("Plexus") || x.Contains("Lungen") || x.Contains("aorta")), "Clamshell: keine Gefäße außerhalb der Thoraxwand durchtrennt");
    }

    static void SkinTearChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        CrashMarkRules rules;
        using (var st = File.OpenRead(Path.Combine(DataRoot, "crash_marks.json"))) rules = (CrashMarkRules)new DataContractJsonSerializer(typeof(CrashMarkRules)).ReadObject(st);
        var skin = data.Meshes[0];
        Func<float[], float[], float[]> toSkin = (o, d) =>
        {
            NotfallSIM.Crash.MeshPick.Raycast(skin.Positions, skin.Indices, o[0], o[1], o[2], d[0], d[1], d[2], out double t, out _, out _, out _, out _);
            return new[] { o[0] + d[0] * (float)t, o[1] + d[1] * (float)t, o[2] + d[2] * (float)t };
        };
        Func<float[], float[], TissueColumn> tissue = (p, d) => TissueColumn.Sample(data, StabChannel.SkinEntry(data, p, d), d, 0.12);
        Func<string, float[], float[]> centre = (name, _) =>
        {
            var m = data.Meshes.First(x => x.Info.name == name).Positions; int n = m.Length / 3;
            return new[] { Enumerable.Range(0, n).Average(i => m[3 * i]), Enumerable.Range(0, n).Average(i => m[3 * i + 1]), Enumerable.Range(0, n).Average(i => m[3 * i + 2]) }.Select(x => (float)x).ToArray();
        };
        // Stirn, Schienbeinkante, Oberschenkel vorn, Bauch
        var fb = centre("frontal bone", null);
        var head = toSkin(new[] { fb[0] + 0.02f, fb[1], fb[2] + 0.3f }, new[] { 0f, 0f, -1f });
        var headIn = new[] { fb[0] + 0.02f, fb[1], fb[2] - 0.06f };
        var tib = data.Meshes.First(x => x.Info.name == "right tibia").Positions;
        var hipJ = data.Header.joints.First(j => j.name == "Hüfte rechts").pos; var kneeJ = data.Header.joints.First(j => j.name == "Knie rechts").pos;
        float ky = kneeJ[1] - 0.15f;
        var crest = Enumerable.Range(0, tib.Length / 3).Where(i => Math.Abs(tib[3 * i + 1] - ky) < 0.008).OrderByDescending(i => tib[3 * i + 2]).First();
        var shin = toSkin(new[] { tib[3 * crest], ky, 0.5f }, new[] { 0f, 0f, -1f });
        var shinIn = new[] { tib[3 * crest], ky, tib[3 * crest + 2] - 0.02f };
        float my = (hipJ[1] + kneeJ[1]) / 2;
        var fem = data.Meshes.First(m => m.Info.name == "right femur").Positions;
        var femX = Enumerable.Range(0, fem.Length / 3).Where(i => Math.Abs(fem[3 * i + 1] - my) < 0.01).Select(i => fem[3 * i]).ToList();
        float fx = (femX.Min() + femX.Max()) / 2;
        var thigh = toSkin(new[] { fx, my, 0.5f }, new[] { 0f, 0f, -1f });
        var thighIn = new[] { fx, my, 0f };
        Func<float[], float[], float[]> inward = (a, b) => new[] { b[0] - a[0], b[1] - a[1], b[2] - a[2] };
        var cHead = tissue(head, inward(head, headIn)); var cShin = tissue(shin, inward(shin, shinIn)); var cThigh = tissue(thigh, inward(thigh, thighIn));
        Console.WriteLine($"        Knochen unter der Haut: Stirn {cHead.BoneAt_m * 1000:F0} mm, Schienbein {cShin.BoneAt_m * 1000:F0} mm, Oberschenkel {cThigh.BoneAt_m * 1000:F0} mm");
        Check(SkinTear.ThinOverBone(rules, cHead) && SkinTear.ThinOverBone(rules, cShin), "Stirn und Schienbeinkante: Knochen dicht unter der Haut");
        Check(!SkinTear.ThinOverBone(rules, cThigh), "Oberschenkel: Muskelmantel, keine Platzwunde über Knochen");

        Func<float[], float[], double, string, float[], ContactSummary> contact = (pt, inn, f, seg, axis) => new ContactSummary
        {
            Segment = seg, Region = seg, Surface = "object:x", Impulse_Ns = 20, PeakForce_N = f, ModelPoint = pt, ModelInside = inn, PartnerAxis = axis,
        };
        Func<ContactSummary, double, CrashMark> lac = (c, area) => CrashMarks.Generate(rules, new[] { c }, 0, 0, tissue, _ => area).FirstOrDefault(m => m.Mark.kind == "platzwunde");
        var mStumpf = lac(contact(head, headIn, 4500, "Kopf", null), 30);
        var mSchwach = lac(contact(head, headIn, 3000, "Kopf", null), 30);
        var mKante = lac(contact(head, headIn, 2000, "Kopf", new[] { 1f, 0f, 0f }), 8);
        var mThigh = lac(contact(thigh, thighIn, 10000, "Oberschenkel rechts", null), 30);
        Console.WriteLine($"        Stirn 4,5 kN stumpf: {mStumpf?.Finding}; 3 kN: {(mSchwach == null ? "keine" : "Platzwunde")}; Kante 2 kN: {mKante?.Finding}; Oberschenkel 10 kN: {(mThigh == null ? "keine" : "Platzwunde")}");
        Check(mStumpf?.Tear != null && mSchwach == null, "stumpf: Platzwunde ab 4000 N (Sharkey 2012)");
        Check(mKante?.Tear != null, "Kante: Platzwunde schon bei 2 kN (Gadd 1970, bis 1800 N)");
        Check(mThigh == null, "Oberschenkel trotz 10 kN ohne Platzwunde");
        var tk = mKante.Tear;
        var dv = new[] { tk.End[0] - tk.Start[0], tk.End[1] - tk.Start[1], tk.End[2] - tk.Start[2] };
        double tl = Math.Sqrt(dv.Sum(x => x * x));
        Check(Math.Abs(dv[0]) / tl > 0.9, "Platzwunde entlang der Kante");
        Check(Math.Abs(tk.Depth_m - cHead.BoneAt_m) < 0.003, "Riss bis auf den Knochen");

        // geöffnet: Wundgrund am Knochen
        var rs = SkinCut.Apply(skin, tk, null, null, null, SkinCut.TissueFromModel(data));
        var dump3 = Environment.GetEnvironmentVariable("NOTFALLSIM_DUMP3");
        if (rs != null && !string.IsNullOrEmpty(dump3))
            using (var w = new StreamWriter(dump3))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture; var md = rs.Mesh; int n = md.Positions.Length / 3;
                for (int i = 0; i < n; i++) w.WriteLine(string.Format(ci, "v {0} {1} {2} {3} {4} {5}", md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2], rs.WallDepth[i], rs.Tissue[i], rs.Subcutis[i]));
                int o = 0;
                for (int sm = 0; sm < 3; sm++)
                {
                    w.WriteLine($"g sub{sm}");
                    for (int q = o; q + 2 < o + md.Info.submeshes[sm]; q += 3) w.WriteLine($"f {md.Indices[q] + 1} {md.Indices[q + 1] + 1} {md.Indices[q + 2] + 1}");
                    o += md.Info.submeshes[sm];
                }
            }
        Check(rs != null && rs.Tissue.Any(x => x == (float)TissueKind.Bone), "geöffnete Platzwunde zeigt Knochen im Grund");
        {
            // Haut hat genau ein Loch (die Wunde), keine Spalten an den Wundwinkeln
            var md = rs.Mesh; int nIdx = md.Info.submeshes[0] + md.Info.submeshes[1];
            var e = new Dictionary<long, int>();
            for (int q = 0; q < nIdx; q += 3)
                for (int j = 0; j < 3; j++)
                {
                    int p0 = md.Indices[q + j], p1 = md.Indices[q + (j + 1) % 3];
                    long key = p0 < p1 ? ((long)p0 << 32) | (uint)p1 : ((long)p1 << 32) | (uint)p0;
                    e[key] = e.TryGetValue(key, out int cc) ? cc + 1 : 1;
                }
            var adj = new Dictionary<int, List<int>>();
            foreach (var kv in e.Where(x => x.Value == 1))
            {
                int p0 = (int)(kv.Key >> 32), p1 = (int)(kv.Key & 0xffffffff);
                if (!adj.ContainsKey(p0)) adj[p0] = new List<int>(); if (!adj.ContainsKey(p1)) adj[p1] = new List<int>();
                adj[p0].Add(p1); adj[p1].Add(p0);
            }
            int loops = 0; var seen = new HashSet<int>();
            foreach (var v0 in adj.Keys)
            {
                if (!seen.Add(v0)) continue;
                loops++; var st = new Stack<int>(); st.Push(v0);
                while (st.Count > 0) foreach (var nb in adj[st.Pop()]) if (seen.Add(nb)) st.Push(nb);
            }
            Check(loops == 1, $"Haut nur an der Wunde offen ({loops} Ränder)");
        }

        // Schienbein: ohne Kante entlang der Spaltlinie bzw. Segmentachse (längs)
        var mShin = lac(contact(shin, shinIn, 5000, "Unterschenkel rechts", null), 30);
        Check(mShin?.Tear != null, "Schienbeinkante: Platzwunde bei 5 kN");
        var sv = new[] { mShin.Tear.End[0] - mShin.Tear.Start[0], mShin.Tear.End[1] - mShin.Tear.Start[1], mShin.Tear.End[2] - mShin.Tear.Start[2] };
        Console.WriteLine($"        Schienbein: {mShin.Finding}, Richtung ({sv[0]:F2}, {sv[1]:F2}, {sv[2]:F2})");

        // Spaltlinie am Oberschenkel: Fasern des Quadrizeps ≈ längs
        var lt = SkinTear.LangerDir(cThigh, inward(thighIn, thigh));
        Check(lt != null && Math.Abs(lt[1]) > 0.8, "Spaltlinie am Oberschenkel längs");
        Check(SkinTear.GapeFactor(new[] { 1f, 0f, 0f }, lt, 0.4) > 2 * SkinTear.GapeFactor(new[] { 0f, 1f, 0f }, lt, 0.4), "quer zur Spaltlinie klafft mehr");

        // Stich mit rundem Stab (16 mm): Spalt 16 mm entlang der Spaltlinie
        var pu = SkinTear.Puncture(thigh, thighIn, 0.016, 0.05, cThigh, 0.4);
        var pv = new[] { pu.End[0] - pu.Start[0], pu.End[1] - pu.Start[1], pu.End[2] - pu.Start[2] };
        double pl = Math.Sqrt(pv.Sum(x => x * x));
        Check(Math.Abs(pl - 0.016) < 0.001 && Math.Abs(pv[1]) / pl > 0.8, "runder Einstich wird Spalt entlang der Spaltlinie");
        Check(Math.Abs(SkinTear.BladeWidth(0.01, 35, 0.025) - 0.0063) < 0.0003 && SkinTear.BladeWidth(0.2, 35, 0.025) == 0.025, "Klingenbreite aus dem Spitzenwinkel, begrenzt");
    }

    static void MuscleCutChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0];
        Func<float[], float[], float[]> toSkin = (o, d) =>
        {
            NotfallSIM.Crash.MeshPick.Raycast(skin.Positions, skin.Indices, o[0], o[1], o[2], d[0], d[1], d[2], out double t, out _, out _, out _, out _);
            return new[] { o[0] + d[0] * (float)t, o[1] + d[1] * (float)t, o[2] + d[2] * (float)t };
        };
        var tissue = SkinCut.TissueFromModel(data);
        var hip = data.Header.joints.First(j => j.name == "Hüfte rechts").pos; var knee = data.Header.joints.First(j => j.name == "Knie rechts").pos;
        float ty = hip[1] + (knee[1] - hip[1]) * 0.5f;
        var fem = data.Meshes.First(m => m.Info.name == "right femur").Positions;
        var femX = Enumerable.Range(0, fem.Length / 3).Where(i => Math.Abs(fem[3 * i + 1] - ty) < 0.01).Select(i => fem[3 * i]).ToList();
        float tx = (femX.Min() + femX.Max()) / 2;    // über der Femurmitte

        // Gewebesäule vorn am Oberschenkel: Haut+Fett, dann Quadrizeps, dann Femur
        var s0 = toSkin(new[] { tx, ty, 0.5f }, new[] { 0f, 0f, -1f });
        var colT = tissue(s0, new[] { 0f, 0f, -1f });
        Console.WriteLine("        Oberschenkel vorn: Haut+Fett " + (colT.Subcutis_m * 1000).ToString("F0") + " mm; " +
            string.Join(", ", colT.Intervals.Take(5).Select(i => $"{i.Label ?? i.Name} {i.From_m * 1000:F0}–{i.To_m * 1000:F0} mm")));
        Check(colT.Intervals.Count > 0 && colT.Intervals[0].Kind == TissueKind.Muscle, "unter dem Fett zuerst Muskel");
        Check(colT.Subcutis_m > 0.003 && colT.Subcutis_m < 0.04, "Haut+Fett am Oberschenkel 3–40 mm");
        Check(colT.BoneAt_m > 0.02 && colT.BoneAt_m < 0.10, $"Femur 2–10 cm unter der Haut ({colT.BoneAt_m * 1000:F0} mm)");

        // Querschnitt (quer zur Faser, 1,6 cm breit über dem Femur) 12 cm tief: Klinge hält am Femur, Muskeln ziehen sich zurück
        var q1 = toSkin(new[] { tx - 0.008f, ty, 0.5f }, new[] { 0f, 0f, -1f });
        var q2 = toSkin(new[] { tx + 0.008f, ty, 0.5f }, new[] { 0f, 0f, -1f });
        var rq = SkinCut.Apply(skin, new SkinCutSpec { Start = q1, End = q2, Inside = new[] { tx, ty, 0f }, Depth_m = 0.12 }, null, null, null, tissue);
        // für die Sichtprüfung (vor den Prüfungen)
        var dump = Environment.GetEnvironmentVariable("NOTFALLSIM_DUMP2");
        if (!string.IsNullOrEmpty(dump))
            using (var w = new StreamWriter(dump))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                var md = rq.Mesh; int n = md.Positions.Length / 3;
                for (int i = 0; i < n; i++) w.WriteLine(string.Format(ci, "v {0} {1} {2} {3} {4} {5}", md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2], rq.WallDepth[i], rq.Tissue[i], rq.Subcutis[i]));
                int o = 0;
                for (int s = 0; s < 3; s++)
                {
                    w.WriteLine($"g sub{s}");
                    for (int k = o; k + 2 < o + md.Info.submeshes[s]; k += 3) w.WriteLine($"f {md.Indices[k] + 1} {md.Indices[k + 1] + 1} {md.Indices[k + 2] + 1}");
                    o += md.Info.submeshes[s];
                }
            }
        var kinds = rq.Tissue.Where(x => x >= 0).Select(x => (TissueKind)(int)x).Distinct().ToList();
        double dmax = rq.WallDepth.Max();
        Console.WriteLine($"        quer: {rq.WallTriangles} Wanddreiecke, Grund {dmax * 1000:F0} mm, Gewebe {string.Join("/", kinds)}, Retraktion {rq.MaxRetraction_m * 1000:F1} mm");
        Check(dmax <= colT.BoneAt_m + 0.01 && dmax > 0.02, "Wundgrund am Knochen statt 12 cm");
        Check(kinds.Contains(TissueKind.Fat) && kinds.Contains(TissueKind.Muscle) && kinds.Contains(TissueKind.Bone), "Wand zeigt Fett, Muskel, Knochen am Grund");
        Check(rq.MaxRetraction_m > 0.002 && rq.MaxRetraction_m <= SkinCut.MaxRetract_m, "quer durchtrennter Muskel zieht sich zurück");
        Check(rq.TissueColor.Length == 4 * rq.Mesh.Positions.Length / 3, "Farbe je Ecke");

        // Längsschnitt (entlang der Faser): kaum Retraktion
        var l1 = toSkin(new[] { tx, ty + 0.03f, 0.5f }, new[] { 0f, 0f, -1f });
        var l2 = toSkin(new[] { tx, ty - 0.03f, 0.5f }, new[] { 0f, 0f, -1f });
        var rl = SkinCut.Apply(skin, new SkinCutSpec { Start = l1, End = l2, Inside = new[] { tx, ty, 0f }, Depth_m = 0.04 }, null, null, null, tissue);
        Console.WriteLine($"        längs: Retraktion {rl.MaxRetraction_m * 1000:F1} mm");
        Check(rl.MaxRetraction_m < 0.5 * rq.MaxRetraction_m, "Längsschnitt: deutlich weniger Retraktion als quer");

        // zweiter Schnitt behält Gewebe der alten Wand
        var r2 = SkinCut.Apply(rq.Mesh, new SkinCutSpec { Start = l1, End = l2, Inside = new[] { tx, ty, 0f }, Depth_m = 0.01 },
                               null, rq.WallDepth, rq.Subcutis, tissue, rq.Tissue, rq.TissueColor);
        int nOld = rq.Mesh.Positions.Length / 3;
        Check(r2 == null || Enumerable.Range(0, nOld).Where(i => rq.WallDepth[i] >= 0).All(i => r2.Tissue[i] == rq.Tissue[i]), "alte Wand behält ihr Gewebe");
    }

    static void SkinCutChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0];
        Func<float[], float[], float[]> toSkin = (o, d) =>
        {
            NotfallSIM.Crash.MeshPick.Raycast(skin.Positions, skin.Indices, o[0], o[1], o[2], d[0], d[1], d[2], out double t, out _, out _, out _, out _);
            return new[] { o[0] + d[0] * (float)t, o[1] + d[1] * (float)t, o[2] + d[2] * (float)t };
        };
        // Schnitt 8 cm senkrecht am linken Oberbauch, 3 cm tief
        float zIn = data.Meshes.First(m => m.Info.name == "second lumbar vertebra").Positions.Where((v, i) => i % 3 == 2).Average() + 0.05f;
        var a = toSkin(new[] { -0.07f, 0.26f, zIn }, new[] { 0f, 0f, 1f });
        var b = toSkin(new[] { -0.07f, 0.18f, zIn }, new[] { 0f, 0f, 1f });
        var spec = new SkinCutSpec { Start = a, End = b, Inside = new[] { -0.07f, 0.22f, zIn }, Depth_m = 0.03 };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var r = SkinCut.Apply(skin, spec, SkinCut.SubcutisFromModel(data));
        Console.WriteLine($"        Schnitt {r?.Length_m * 100:F1} cm: {r?.CutVertices} Ecken gedoppelt, {r?.WallTriangles} Wanddreiecke, {sw.ElapsedMilliseconds} ms");
        Check(r != null && r.CutVertices >= 6 && r.WallTriangles > 20, "Schnitt erzeugt offene Ränder und Wundwände");
        var md = r.Mesh;
        int n0 = skin.Positions.Length / 3, n = md.Positions.Length / 3;
        Check(md.Bones.Length == 2 * n && md.Weight0.Length == n && md.BlendShapes.All(x => x.Length == 3 * n), "Gewichte und Blendshapes für alle Ecken");
        Check(md.Bones.All(x => x < data.Header.segments.Length), "Segmentindizes gültig");
        Check(md.Info.submeshes.Length == 3 && md.Info.submeshes.Sum() == md.Indices.Length && md.Indices.All(i => i >= 0 && i < n), "drei Teilnetze (Haut, Unterhose, Wundwand), Indizes gültig");

        // Randkanten der Haut (Teilnetz 0+1): vorher keine/wenige, nachher eine Schleife entlang des Schnitts (≈ 2 × Länge)
        Func<int[], int, int, Dictionary<long, int>> edges = (idx, from, count) =>
        {
            var e = new Dictionary<long, int>();
            for (int k = from; k + 2 < from + count; k += 3)
                for (int j = 0; j < 3; j++)
                {
                    int p = idx[k + j], q = idx[k + (j + 1) % 3];
                    long key = p < q ? ((long)p << 32) | (uint)q : ((long)q << 32) | (uint)p;
                    e[key] = e.TryGetValue(key, out int c) ? c + 1 : 1;
                }
            return e;
        };
        int skinCount = md.Info.submeshes[0] + md.Info.submeshes[1];
        var before = edges(skin.Indices, 0, skin.Indices.Length).Count(kv => kv.Value == 1);
        var after = edges(md.Indices, 0, skinCount).Where(kv => kv.Value == 1).ToList();
        double openLen = after.Sum(kv => { int p = (int)(kv.Key >> 32), q = (int)(kv.Key & 0xffffffff);
            double dx = md.Positions[3 * p] - md.Positions[3 * q], dy = md.Positions[3 * p + 1] - md.Positions[3 * q + 1], dz = md.Positions[3 * p + 2] - md.Positions[3 * q + 2];
            return Math.Sqrt(dx * dx + dy * dy + dz * dz); });
        Console.WriteLine($"        Randkanten vorher {before}, nachher {after.Count} (Länge {openLen * 100:F1} cm)");
        Check(after.Count > before && openLen > 1.6 * r.Length_m && openLen < 3.0 * r.Length_m, "Haut entlang des Schnitts offen (Randlänge ≈ 2 × Schnitt)");

        // Klaffen in der Mitte: Abstand gegenüberliegender Randecken nahe t = 0,5
        var mid = new[] { (a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2 };
        var rim = after.SelectMany(kv => new[] { (int)(kv.Key >> 32), (int)(kv.Key & 0xffffffff) }).Distinct()
                       .Where(i => Math.Abs(md.Positions[3 * i + 1] - mid[1]) < 0.006).ToList();
        double gap = 0;
        foreach (var i in rim) foreach (var j in rim) gap = Math.Max(gap, Math.Abs(md.Positions[3 * i] - md.Positions[3 * j]));
        double expect = 2 * SkinCut.DefaultGape(r.Length_m);
        Console.WriteLine($"        Öffnung in der Mitte {gap * 1000:F1} mm (erwartet ≈ {expect * 1000:F1} mm)");
        Check(gap > 0.7 * expect && gap < 1.4 * expect, "Wundränder klaffen in der Mitte wie vorgegeben");

        // Haut weiter als 6 cm vom Schnitt und auf der Rückseite unverändert
        int moved = 0;
        for (int i = 0; i < n0; i++)
        {
            double dy = Math.Max(0, Math.Max(skin.Positions[3 * i + 1] - a[1], b[1] - skin.Positions[3 * i + 1]));
            double dx = skin.Positions[3 * i] - a[0], dz = skin.Positions[3 * i + 2] - a[2];
            if (Math.Sqrt(dx * dx + dz * dz + dy * dy) < 0.06) continue;
            if (Math.Abs(md.Positions[3 * i] - skin.Positions[3 * i]) + Math.Abs(md.Positions[3 * i + 1] - skin.Positions[3 * i + 1]) + Math.Abs(md.Positions[3 * i + 2] - skin.Positions[3 * i + 2]) > 1e-7) moved++;
        }
        Check(moved == 0, $"Haut außerhalb von 6 cm unverändert ({moved} verschoben)");

        // Wundwände: Tiefe bis zur Schnitttiefe, Fettdicke plausibel (Bauchwand: Haut + Fett 0,5–5 cm im Modell)
        var depths = r.WallDepth.Where(x => x >= 0).ToList();
        var subs = r.Subcutis.Where(x => x > 0).ToList();
        Console.WriteLine($"        Wand: Tiefe bis {depths.Max() * 1000:F0} mm, Haut+Fett {subs.Min() * 1000:F0}–{subs.Max() * 1000:F0} mm");
        Check(Math.Abs(depths.Max() - 0.03) < 0.002, "Wundgrund in der Schnitttiefe");
        Check(subs.Min() >= 0.003 && subs.Max() < 0.06, "Dicke Haut + Fett aus dem Modell plausibel");

        // zweiter Schnitt rechts: Wände des ersten bleiben erhalten, Werte werden mitgeführt
        var a2 = toSkin(new[] { 0.07f, 0.26f, zIn }, new[] { 0f, 0f, 1f });
        var b2 = toSkin(new[] { 0.09f, 0.19f, zIn }, new[] { 0f, 0f, 1f });
        var r2 = SkinCut.Apply(md, new SkinCutSpec { Start = a2, End = b2, Inside = new[] { 0.08f, 0.22f, zIn }, Depth_m = 0.015 },
                               SkinCut.SubcutisFromModel(data), r.WallDepth, r.Subcutis, null, null, null, r.Closed);
        // Wundverschluss: mit den Verschiebungen liegt die Haut wieder in der Ruhelage, die Wände auf dem Rand
        {
            var m2 = r2.Mesh; int nn = m2.Positions.Length / 3;
            double maxSkin = 0, maxWallSpread = 0;
            for (int i = 0; i < n0; i++)
            {
                double dx = m2.Positions[3 * i] + r2.Closed[3 * i] - skin.Positions[3 * i], dy = m2.Positions[3 * i + 1] + r2.Closed[3 * i + 1] - skin.Positions[3 * i + 1], dz = m2.Positions[3 * i + 2] + r2.Closed[3 * i + 2] - skin.Positions[3 * i + 2];
                maxSkin = Math.Max(maxSkin, Math.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            for (int i = 0; i < nn; i++)
            {
                if (r2.WallDepth[i] < 0) continue;
                int sIdx = r2.Source[i];
                // Ziel: Ruhelage der Randecke (Ecke des ersten Netzes samt dessen Verschluss)
                double gx = md.Positions[3 * sIdx] + r.Closed[3 * sIdx], gy = md.Positions[3 * sIdx + 1] + r.Closed[3 * sIdx + 1], gz = md.Positions[3 * sIdx + 2] + r.Closed[3 * sIdx + 2];
                double dx = m2.Positions[3 * i] + r2.Closed[3 * i] - gx, dy = m2.Positions[3 * i + 1] + r2.Closed[3 * i + 1] - gy, dz = m2.Positions[3 * i + 2] + r2.Closed[3 * i + 2] - gz;
                maxWallSpread = Math.Max(maxWallSpread, Math.Sqrt(dx * dx + dy * dy + dz * dz));
            }
            Console.WriteLine($"        Wundverschluss: Haut {maxSkin * 1000:F2} mm von der Ruhelage, Wände bis {maxWallSpread * 1000:F1} mm vom Rand");
            Check(maxSkin < 1e-4 && maxWallSpread < 0.006, "Wundverschluss bringt Haut und Wände (beider Schnitte) zurück auf die Linie");
        }
        Check(r2 != null && r2.Mesh.Info.submeshes[2] == md.Info.submeshes[2] + 3 * r2.WallTriangles, "zweiter Schnitt: Wundwände beider Schnitte");
        Check(r2.WallDepth.Count(x => x >= 0) == r.WallDepth.Count(x => x >= 0) + (r2.Mesh.Positions.Length / 3 - md.Positions.Length / 3 - (r2.Mesh.Positions.Length / 3 - md.Positions.Length / 3 - r2.WallDepth.Skip(md.Positions.Length / 3).Count(x => x >= 0))),
              "Tiefenwerte der alten Wände mitgeführt");
        Check(Enumerable.Range(0, md.Positions.Length / 3).Where(i => r.WallDepth[i] >= 0).All(i => r2.WallDepth[i] == r.WallDepth[i]), "alte Wandecken unverändert");

        // Querschnitt über die Vorderseite des rechten Oberschenkels: der linke Oberschenkel bleibt unberührt
        var hip = data.Header.joints.First(j => j.name == "Hüfte rechts").pos; var knee = data.Header.joints.First(j => j.name == "Knie rechts").pos;
        float ty = hip[1] + (knee[1] - hip[1]) * 0.45f, tx = hip[0] + (knee[0] - hip[0]) * 0.45f;
        var c1 = toSkin(new[] { tx - 0.025f, ty, 0f }, new[] { 0f, 0f, 1f });
        var c2 = toSkin(new[] { tx + 0.03f, ty - 0.01f, 0f }, new[] { 0f, 0f, 1f });
        var r3 = SkinCut.Apply(skin, new SkinCutSpec { Start = c1, End = c2, Inside = new[] { tx, ty, 0f }, Depth_m = 0.02 }, SkinCut.SubcutisFromModel(data));
        int movedLeft = 0;
        for (int i = 0; i < n0; i++)
            if (skin.Positions[3 * i] < 0 && Math.Abs(r3.Mesh.Positions[3 * i] - skin.Positions[3 * i]) + Math.Abs(r3.Mesh.Positions[3 * i + 1] - skin.Positions[3 * i + 1]) + Math.Abs(r3.Mesh.Positions[3 * i + 2] - skin.Positions[3 * i + 2]) > 1e-7) movedLeft++;
        Console.WriteLine($"        Oberschenkel: {r3?.CutVertices} Ecken gedoppelt, {r3?.WallTriangles} Wanddreiecke, Haut+Fett {r3.Subcutis.Where(x => x > 0).DefaultIfEmpty(0).Min() * 1000:F0}–{r3.Subcutis.Max() * 1000:F0} mm, links verschoben {movedLeft}");
        Check(r3 != null && r3.CutVertices >= 3 && movedLeft == 0, "Oberschenkel geschnitten, anderes Bein unberührt");

        // für die Sichtprüfung
        var dump = Environment.GetEnvironmentVariable("NOTFALLSIM_DUMP");
        if (!string.IsNullOrEmpty(dump))
            using (var w = new StreamWriter(dump))
            {
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                for (int i = 0; i < n; i++) w.WriteLine(string.Format(ci, "v {0} {1} {2} {3}", md.Positions[3 * i], md.Positions[3 * i + 1], md.Positions[3 * i + 2], r.WallDepth[i]));
                int o = 0;
                for (int s = 0; s < 3; s++)
                {
                    w.WriteLine($"g sub{s}");
                    for (int k = o; k + 2 < o + md.Info.submeshes[s]; k += 3) w.WriteLine($"f {md.Indices[k] + 1} {md.Indices[k + 1] + 1} {md.Indices[k + 2] + 1}");
                    o += md.Info.submeshes[s];
                }
                for (int i = 0; i < n; i++) if (r.Subcutis[i] > 0) w.WriteLine(string.Format(ci, "# sub {0} {1}", i, r.Subcutis[i]));
            }
    }

    static void WoundSiteChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0];
        Func<string, AnatomyMeshData> mesh = n => data.Meshes.First(m => m.Info.name == n);
        Func<AnatomyMeshData, IEnumerable<float[]>> verts = m => Enumerable.Range(0, m.Positions.Length / 3).Select(i => new[] { m.Positions[3 * i], m.Positions[3 * i + 1], m.Positions[3 * i + 2] });
        Func<float[], float[], float[]> toSkin = (o, d) =>
        {
            NotfallSIM.Crash.MeshPick.Raycast(skin.Positions, skin.Indices, o[0], o[1], o[2], d[0], d[1], d[2], out double t, out _, out _, out _, out _);
            return new[] { o[0] + d[0] * (float)t, o[1] + d[1] * (float)t, o[2] + d[2] * (float)t };
        };
        // unabhängig: Höhe einer Rippe dort, wo sie die Linie x = const (vorn) bzw. z = const (seitlich) kreuzt
        Func<string, Func<float[], bool>, double> ribY = (name, sel) => { var ys = verts(mesh(name)).Where(sel).Select(v => (double)v[1]).OrderBy(v => v).ToList(); return ys.Count > 0 ? ys[ys.Count / 2] : double.NaN; };
        float czT = (verts(mesh("body of sternum")).Average(v => v[2]) + verts(mesh("sixth thoracic vertebra")).Average(v => v[2])) / 2;
        string[] ord = { "", "first", "second", "third", "fourth", "fifth", "sixth", "seventh", "eighth" };
        // Mitte der Lücke zwischen Unterkante der oberen und Oberkante der unteren Rippe in der Projektion
        Func<string, int, Func<float[], bool>, double> gapMid = (side, n, sel) =>
        {
            var up = verts(mesh($"{side} {ord[n]} rib")).Where(sel).Select(v => v[1]).ToList();
            var lo = verts(mesh($"{side} {ord[n + 1]} rib")).Where(sel).Select(v => v[1]).ToList();
            return (up.Min() + lo.Max()) / 2.0;
        };

        // 1) links, Medioklavikularlinie, zwischen 4. und 5. Rippe (Knorpel bzw. Rippe bei x = MCL, vorn)
        var clav = verts(mesh("left clavicle")).ToList();
        float mcl = -(clav.Min(v => Math.Abs(v[0])) + clav.Max(v => Math.Abs(v[0]))) / 2;
        double y45 = gapMid("left", 4, v => Math.Abs(v[0] - mcl) < 0.006 && v[2] > czT);
        var p1 = toSkin(new[] { mcl, (float)y45, czT }, new[] { 0f, 0f, 1f });
        var w1 = WoundSite.Describe(data, p1, "Thorax");
        Console.WriteLine($"        MCL links, 4./5. Rippe: {w1}");
        Check(w1 != null && w1.Icr == 4 && w1.Ort.Contains("links") && w1.Ort.Contains("Medioklavikularlinie"), $"4. ICR links MCL erkannt ({w1})");
        Check(w1.Durch == "den 4. ICR", "Durchtritt „den 4. ICR“");

        // 2) rechts, mittlere Axillarlinie (seitlich, z = Mitte), zwischen 6. und 7. Rippe
        double y67 = gapMid("right", 6, v => Math.Abs(v[2] - czT) < 0.006 && v[0] > 0);
        var p2 = toSkin(new[] { 0.05f, (float)y67, czT }, new[] { 1f, 0f, 0f });
        var w2 = WoundSite.Describe(data, p2, "Thorax");
        Console.WriteLine($"        MAL rechts, 6./7. Rippe: {w2}");
        Check(w2 != null && w2.Icr == 6 && w2.Ort.Contains("rechts") && w2.Ort.Contains("mittleren Axillarlinie"), $"6. ICR rechts mittlere Axillarlinie ({w2})");

        // 3) Brustbein
        var stern = verts(mesh("body of sternum")).ToList();
        var p3 = toSkin(new[] { 0.001f, (float)stern.Average(v => v[1]), czT }, new[] { 0f, 0f, 1f });
        var w3 = WoundSite.Describe(data, p3, "Thorax");
        Console.WriteLine($"        Brustbein: {w3}");
        Check(w3 != null && w3.Ort.StartsWith("über dem Brustbein in Höhe") && !w3.Ort.Contains("rechts") && w3.Durch == "das Brustbein", $"über dem Brustbein in Höhe eines ICR bzw. einer Rippe ({w3})");

        // 4) Bauch: rechter Oberbauch (unterhalb der Rippen vorn, außerhalb der MCL, über dem tiefsten Punkt der 10. Rippe)
        double sub = verts(mesh("right tenth rib")).Min(v => v[1]), crest = verts(mesh("right hip bone")).Max(v => v[1]);
        var l2 = verts(mesh("second lumbar vertebra")).Average(v => v[2]);
        var p4 = toSkin(new[] { 0.10f, (float)(sub + 0.01), (float)l2 + 0.05f }, new[] { 0f, 0f, 1f });
        var w4 = WoundSite.Describe(data, p4, "Abdomen");
        var p5 = toSkin(new[] { 0.0f, (float)((sub + crest) / 2), (float)l2 + 0.05f }, new[] { 0f, 0f, 1f });
        var w5 = WoundSite.Describe(data, p5, "Abdomen");
        var p6 = toSkin(new[] { 0.02f, (float)((sub + crest) / 2), (float)l2 + 0.05f }, new[] { 1f, 0f, 0f });
        var w6 = WoundSite.Describe(data, p6, "Abdomen");
        var p7 = toSkin(new[] { -0.06f, (float)((sub + crest) / 2), (float)l2 }, new[] { 0f, 0f, -1f });
        var w7 = WoundSite.Describe(data, p7, "Abdomen");
        Console.WriteLine($"        Bauch: {w4} · {w5} · {w6} · {w7}");
        Check(w4?.Ort == "im rechten Oberbauch", $"rechter Oberbauch ({w4})");
        Check(w5?.Ort == "periumbilikal", $"periumbilikal ({w5})");
        Check(w6?.Ort == "in der rechten Flanke", $"rechte Flanke ({w6})");
        Check(w7?.Ort == "in der Lendenregion links", $"Lendenregion links ({w7})");

        // 5) Rücken links paravertebral auf BWK-6-Höhe
        var t6 = verts(mesh("sixth thoracic vertebra")).ToList();
        var p8 = toSkin(new[] { -0.045f, (float)t6.Average(v => v[1]), czT }, new[] { 0f, 0f, -1f });
        var w8 = WoundSite.Describe(data, p8, "Thorax");
        Console.WriteLine($"        Rücken links: {w8}");
        Check(w8 != null && w8.Ort.Contains("links") && (w8.Ort.Contains("paravertebral") || w8.Ort.Contains("Paravertebrallinie")), $"paravertebral links ({w8})");

        // 6) Oberschenkel rechts innen, proximales Drittel
        var hipJ = data.Header.joints.First(j => j.name == "Hüfte rechts").pos; var kneeJ = data.Header.joints.First(j => j.name == "Knie rechts").pos;
        float[] q = { hipJ[0] + (kneeJ[0] - hipJ[0]) * 0.25f, hipJ[1] + (kneeJ[1] - hipJ[1]) * 0.25f, hipJ[2] + (kneeJ[2] - hipJ[2]) * 0.25f };
        var p9 = toSkin(q, new[] { -1f, 0f, 0f });
        var w9 = WoundSite.Describe(data, p9, "Oberschenkel rechts");
        Console.WriteLine($"        Oberschenkel: {w9}");
        Check(w9?.Ort == "an der Innenseite des rechten Oberschenkels, proximales Drittel", $"Oberschenkel innen proximal ({w9})");

        // 7) Lappen aus den erreichten Strukturen
        var w10 = WoundSite.Describe(data, p1, "Thorax", new[] { new ChannelHit { Label = "Unterlappen linke Lunge", Layer = "organ" } });
        Check(w10.Lappen == "Unterlappen", "Lungenlappen aus dem Stichkanal");

        // 8) Ende zu Ende: Stich seitlich links (mittlere Axillarlinie, 6./7. Rippe) → Verletzung → Wundort → Befundtexte des Falls
        var pl = toSkin(new[] { -0.05f, (float)gapMid("left", 6, v => Math.Abs(v[2] - czT) < 0.006 && v[0] < 0), czT }, new[] { -1f, 0f, 0f });
        var inside = new[] { pl[0] + 0.02f, pl[1], pl[2] };   // Kontaktpunkt 2 cm unter der Haut (wie auf einer Kapsel)
        var chan = StabChannel.TraceFromSkin(data, inside, new[] { 1f, 0f, 0f }, 0.2);
        var im = Load<NotfallSIM.Crash.ImpactModelFile>("impact_model.json");
        var pen = new NotfallSIM.Crash.PenetrationResult { Region = "Thorax", Segment = "Thorax", Side = -1, Depth_m = 0.12, ObjectId = "messer",
                                                           ModelPoint = inside, ModelDir = new[] { 1f, 0f, 0f }, Channel = chan };
        var direct = NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] { pen }, null, () => 0.0);
        var injDb = Load<InjuryDatabaseFile>("injuries.json");
        Func<string, InjuryDefinition> get = id => injDb.injuries.First(x => x.id == id);
        NotfallSIM.Crash.ImpactModel.AnnotateStabSites(direct, data, get);
        Console.WriteLine($"        Stich links seitlich: {string.Join(" | ", direct.Select(x => x.InjuryId + ": " + x.Reason))}");
        var thx = direct.FirstOrDefault(x => x.InjuryId == "stichverletzung_thorax_links");
        Check(thx != null && thx.Source == pen && thx.Texts != null, "Thoraxstich: Verletzung mit Quelle und Fall-Texten");
        var caseDef = CaseTexts.Apply(get(thx.InjuryId), thx.Texts);
        Console.WriteLine($"        Befund: {caseDef.clinicalFindings[0]} · {caseDef.imaging.First(i => i.finding.Contains("Stichkanal")).finding}");
        Check(caseDef.clinicalFindings[0] == "Stichwunde im 6. Zwischenrippenraum links in der mittleren Axillarlinie", $"Wundort im Befund ({caseDef.clinicalFindings[0]})");
        Check(caseDef.imaging.Any(i => i.finding.Contains("durch den 6. ICR")) && !caseDef.imaging.Any(i => i.finding.Contains("4. ICR")), "CT: Stichkanal durch den 6. ICR");
        string lobe = chan.FirstOrDefault(h => h.Label.Contains("lappen") && h.Label.Contains("Lunge"))?.Label.Split(' ')[0];
        Check(lobe == null || caseDef.imaging.Any(i => i.finding.Contains("Lungenlazeration im " + lobe)), $"Lappen aus dem Stichkanal ({lobe ?? "keiner"})");
        Check(get(thx.InjuryId).clinicalFindings[0].Contains("4. Zwischenrippenraum"), "Datenbank selbst unverändert");
        // alle Ortsstellen der Datenbank kommen in den Texten ihrer Verletzung vor
        foreach (var def in injDb.injuries.Where(x => x.siteTexts != null))
            foreach (var st in def.siteTexts)
            {
                var all = (def.clinicalFindings ?? new string[0]).Concat((def.dynamicFindings ?? new DynamicFinding[0]).Select(x => x.text))
                          .Concat((def.imaging ?? new ImagingFinding[0]).SelectMany(x => new[] { x.finding ?? "", x.resolvedFinding ?? "" }));
                Check(all.Any(t => t.Contains(st.find)), $"{def.id}: Ortsstelle „{st.find}“ kommt vor");
            }
    }

    static void StabChannelChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        Func<string, float[][]> box = name =>
        {
            var m = data.Meshes.First(x => x.Info.name == name);
            NotfallSIM.Crash.MeshPick.Bounds(m.Positions, out var mn, out var mx);
            return new[] { mn, mx };
        };
        var skin = box(data.Meshes[0].Info.name);
        foreach (var target in new[] { ("liver", "Leber"), ("spleen", "Milz") })
        {
            var b = box(target.Item1);
            float cx = (b[0][0] + b[1][0]) / 2, cy = (b[0][1] + b[1][1]) / 2, cz = (b[0][2] + b[1][2]) / 2;
            float sx = Math.Sign(cx);
            // Hautpunkt seitlich auf Organhöhe: vom Organ nach außen bis zur Rumpfhaut, Start 1 cm außerhalb
            var sk = data.Meshes[0];
            NotfallSIM.Crash.MeshPick.Raycast(sk.Positions, sk.Indices, cx, cy, cz, sx, 0, 0, out double toSkin, out _, out _, out _, out _);
            var origin = new[] { cx + sx * (float)(toSkin + 0.01), cy, cz };
            var hits = StabChannel.Trace(data, origin, new[] { -sx, 0f, 0f }, 0.3);
            var organ = hits.FirstOrDefault(h => h.Layer == "organ" && h.Label != "Zwerchfell");   // Zwerchfell liegt seitlich davor (richtig)
            Console.WriteLine($"        Stich seitlich auf {target.Item2}: {StabChannel.Describe(hits, 1, 6)}");
            Check(organ != null && organ.Label == target.Item2 && organ.Depth_m < 0.08, $"erstes Organ in der Bahn: {organ?.Label ?? "keins"} in {organ?.Depth_m * 100:0.#} cm (erwartet {target.Item2}, < 8 cm)");
            Check(hits.Select(h => h.Depth_m).SequenceEqual(hits.Select(h => h.Depth_m).OrderBy(x => x)), "nach Tiefe sortiert");
            var shortHits = StabChannel.Trace(data, origin, new[] { -sx, 0f, 0f }, organ.Depth_m - 0.001);
            Check(shortHits.All(h => h.Label != target.Item2), "kürzere Klinge erreicht das Organ nicht");
            // Vom Kontaktpunkt (2 cm unter der Haut, wie auf einer Kapsel) zurück zur Haut: dieselben Tiefen
            var inner = new[] { origin[0] - sx * 0.03f, origin[1], origin[2] };
            var fromSkin = StabChannel.TraceFromSkin(data, inner, new[] { -sx, 0f, 0f }, 0.3);
            var o2 = fromSkin.FirstOrDefault(h => h.Label == target.Item2);
            Check(o2 != null && Math.Abs(o2.Depth_m - (organ.Depth_m - 0.01)) < 0.003, $"vom Hauteintritt gemessen: {o2?.Depth_m * 100:0.0} cm (von außen {organ.Depth_m * 100 - 1:0.0} cm)");
        }
        {
            // Verletzung aus den erreichten Strukturen: nur Weichteil/Rippe → keine tiefe Verletzung; Leber erreicht → Stichverletzung
            var im = Load<NotfallSIM.Crash.ImpactModelFile>("impact_model.json");
            Func<double, NotfallSIM.Crash.PenetrationResult> pen = depth => new NotfallSIM.Crash.PenetrationResult
            {
                Region = "Abdomen", Segment = "Abdomen", Side = 1, Depth_m = depth, ObjectId = "messer",
                Channel = new List<ChannelHit> { new ChannelHit { Label = "8. Rippe rechts", Layer = "bone", Depth_m = 0.025 }, new ChannelHit { Label = "Leber", Layer = "organ", Depth_m = 0.04 } }
            };
            var shallow = NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] { pen(0.035) }, () => 0.5);
            var deep = NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] { pen(0.07) }, () => 0.5);
            Check(shallow.Count == 0, $"3,5 cm: nur Rippe erreicht, keine Organverletzung ({shallow.Count})");
            Check(deep.Count == 1 && deep[0].InjuryId == "stichverletzung_abdomen_rechts" && deep[0].Reason.Contains("Leber"), $"7 cm: {deep.FirstOrDefault()?.InjuryId} ({deep.FirstOrDefault()?.Reason})");
            // Eigene Verletzung je Struktur: Herz → Tamponade (Lunge davor zusätzlich Hämatopneumothorax), Niere → retroperitoneal
            Func<string, double, List<ChannelHit>, NotfallSIM.Crash.PenetrationResult> penAt = (region, depth, ch) => new NotfallSIM.Crash.PenetrationResult
            { Region = region, Segment = region, Side = 1, Depth_m = depth, ObjectId = "messer", Channel = ch };
            var heart = NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] { penAt("Thorax", 0.08, new List<ChannelHit> {
                new ChannelHit { Name = "wall of heart", Label = "Herz", Layer = "organ", Depth_m = 0.05 } }) }, () => 0.5);
            Check(heart.Count == 1 && heart[0].InjuryId == "stichverletzung_herz", $"präkordial: {string.Join(", ", heart.Select(x => x.InjuryId))}");
            var lungHeart = NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] { penAt("Thorax", 0.1, new List<ChannelHit> {
                new ChannelHit { Name = "upper lobe of left lung", Label = "Oberlappen linke Lunge", Layer = "organ", Depth_m = 0.04 },
                new ChannelHit { Name = "wall of heart", Label = "Herz", Layer = "organ", Depth_m = 0.07 } }) }, () => 0.5);
            Check(lungHeart.Select(x => x.InjuryId).OrderBy(x => x).SequenceEqual(new[] { "stichverletzung_herz", "stichverletzung_thorax_rechts" }),
                  $"durch Lunge ins Herz: {string.Join(", ", lungHeart.Select(x => x.InjuryId))}");
            var kidney = NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] { penAt("Becken", 0.09, new List<ChannelHit> {
                new ChannelHit { Name = "right kidney", Label = "Niere rechts", Layer = "organ", Depth_m = 0.06 } }) }, () => 0.5);
            Check(kidney.Count == 1 && kidney[0].InjuryId == "stichverletzung_niere_rechts" && kidney[0].Reason.Contains("Niere"),
                  $"Flanke/Rücken: {string.Join(", ", kidney.Select(x => x.InjuryId + " " + x.Reason))}");
            Func<string, int, string, string> vessel = (region, side, name) => string.Join(", ", NotfallSIM.Crash.ImpactModel.Evaluate(im, null, new[] {
                new NotfallSIM.Crash.PenetrationResult { Region = region, Segment = region, Side = side, Depth_m = 0.12, ObjectId = "messer",
                    Channel = new List<ChannelHit> { new ChannelHit { Name = name, Label = name, Layer = "artery", Depth_m = 0.08 } } } }, () => 0.5).Select(x => x.InjuryId));
            Check(vessel("Thorax", -1, "descending aorta") == "stichverletzung_thoraxgefaess_links", "Aorta descendens im Thorax, links: " + vessel("Thorax", -1, "descending aorta"));
            Check(vessel("Abdomen", -1, "descending aorta") == "stichverletzung_bauchgefaess", "Aorta descendens im Bauch: " + vessel("Abdomen", -1, "descending aorta"));
            Check(vessel("Becken", 1, "right common iliac vein") == "stichverletzung_bauchgefaess", "V. iliaca communis: " + vessel("Becken", 1, "right common iliac vein"));
            Check(vessel("Kopf", 1, "right common carotid artery") == "stichverletzung_hals_rechts", "A. carotis rechts: " + vessel("Kopf", 1, "right common carotid artery"));
            var injIds = new HashSet<string>(Injuries.injuries.Select(x => x.id));
            foreach (var r in im.penetration.structures)
                foreach (var id in new[] { r.injury, r.injuryRight, r.injuryLeft }.Where(x => !string.IsNullOrEmpty(x)).DefaultIfEmpty(""))
                    Check(injIds.Contains(id), $"Strukturregel {r.pattern}: unbekannte Verletzung '{id}'");
        }
    }

    static void MeasuredJointStopChecks()
    {
        // 20° um die zweite Achse (Knie: seitliche Biegung), Gelenkrahmen X = (1,0,0), Y = (0,0,1)
        double h = 10 * Math.PI / 180;   // halber Winkel
        NotfallSIM.Crash.JointStops.RotationVector(0, 0, Math.Sin(h), Math.Cos(h), out double rx, out double ry, out double rz);
        NotfallSIM.Crash.JointStops.Components(rx, ry, rz, new double[] { 1, 0, 0 }, new double[] { 0, 0, 1 }, out double tw, out double sy, out double sz);
        Check(Math.Abs(tw) < 1e-6 && Math.Abs(sy - 20) < 1e-6 && Math.Abs(sz) < 1e-6, $"Biegung 20°: Beugung {tw:0.0}, Y {sy:0.0}, Z {sz:0.0}");
        // Beugung mit dem Vorzeichen der Unity-Gelenkgrenzen: entgegen dem Drehvektor
        // −q ist dieselbe Drehung
        NotfallSIM.Crash.JointStops.RotationVector(0, 0, -Math.Sin(h), -Math.Cos(h), out rx, out ry, out rz);
        Check(Math.Abs(rz - 20) < 1e-6, $"Vorzeichen der Quaternion egal: {rz:0.0}");
        // Beugung 30° und schiefe zweite Achse (wird senkrecht gemacht)
        h = 15 * Math.PI / 180;
        NotfallSIM.Crash.JointStops.RotationVector(Math.Sin(h), 0, 0, Math.Cos(h), out rx, out ry, out rz);
        NotfallSIM.Crash.JointStops.Components(rx, ry, rz, new double[] { 2, 0, 0 }, new double[] { 0.3, 1, 0 }, out tw, out sy, out sz);
        Check(Math.Abs(tw + 30) < 1e-6 && Math.Abs(sy) < 1e-6, $"Drehung +30° um die Beugeachse = Beugung −30° (Unity): {tw:0.0}/{sy:0.0}");
        // Überschreitung und Überstreckung (Knie: Streckung 5°, Beugung 140°)
        Check(NotfallSIM.Crash.JointStops.Exceedance(-12, 0, 0, 5, 140, 5, 5) == 7, "Überstreckung 12° bei Anschlag 5°: 7° darüber");
        Check(NotfallSIM.Crash.JointStops.Exceedance(60, 9, -2, 5, 140, 5, 5) == 4, "seitlich 9° bei Anschlag 5°: 4° darüber");
        Check(NotfallSIM.Crash.JointStops.Hyperextension(-12, -1, 0) == 12 && NotfallSIM.Crash.JointStops.Hyperextension(-12, 1, 0) == 0
              && NotfallSIM.Crash.JointStops.Hyperextension(12, 1, 0) == 12, "Überstreckung in Streckrichtung, gestreckt angelegt");
        // Sitzend (90° gebeugt angelegt): 70° gestreckt ist noch keine Überstreckung, 100° sind 10° darüber
        Check(NotfallSIM.Crash.JointStops.Hyperextension(-70, -1, 90) == 0 && NotfallSIM.Crash.JointStops.Hyperextension(-100, -1, 90) == 10,
              "Überstreckung ab gestrecktem Bein, nicht ab der Sitzhaltung");
        // Risiko: EEVC-Grenzwert 15° ≈ 30 %, 10° gering
        var risk = Risk;
        var knee = risk.metrics.First(m => m.id == "Knie rechts.Biegung");
        double p15 = InjuryRisk.Probability(knee.curve, 15), p10 = InjuryRisk.Probability(knee.curve, 10);
        Check(p15 > 0.2 && p15 < 0.4 && p10 < 0.06, $"Knie seitlich 10°/15°: {p10:P0}/{p15:P0}");
        var ids = new HashSet<string>(Injuries.injuries.Select(i => i.id));
        foreach (var m in risk.injuries) Check(ids.Contains(m.injuryId) && risk.metrics.Any(x => x.id == m.metric), $"Zuordnung {m.metric} → {m.injuryId}");
    }

    static void MeshPickChecks()
    {
        // Würfel 1 m um den Ursprung (12 Dreiecke)
        float[] v = { -0.5f,-0.5f,-0.5f, 0.5f,-0.5f,-0.5f, 0.5f,0.5f,-0.5f, -0.5f,0.5f,-0.5f, -0.5f,-0.5f,0.5f, 0.5f,-0.5f,0.5f, 0.5f,0.5f,0.5f, -0.5f,0.5f,0.5f };
        int[] t = { 0,1,2, 0,2,3, 4,6,5, 4,7,6, 0,4,5, 0,5,1, 3,2,6, 3,6,7, 0,3,7, 0,7,4, 1,5,6, 1,6,2 };
        bool hit = NotfallSIM.Crash.MeshPick.Raycast(v, t, 0.1, 0.2, -3, 0, 0, 1, out double d, out int tri, out double nx, out double ny, out double nz);
        Check(hit && Math.Abs(d - 2.5) < 1e-9 && Math.Abs(nz + 1) < 1e-9, $"Strahl trifft die Vorderseite: t {d:0.###}, Normale ({nx:0},{ny:0},{nz:0}) zum Betrachter");
        hit = NotfallSIM.Crash.MeshPick.Raycast(v, t, 0.7, 0.2, -3, 0, 0, 1, out d, out tri, out nx, out ny, out nz);
        Check(!hit, "Strahl neben dem Würfel trifft nicht");
        hit = NotfallSIM.Crash.MeshPick.Raycast(v, t, 0, 3, 0, 0, -2, 0, out d, out tri, out nx, out ny, out nz);
        Check(hit && Math.Abs(d * 2 - 2.5) < 1e-9 && Math.Abs(ny - 1) < 1e-9, $"von oben, Richtung nicht normiert: Punkt in {d * 2:0.###} m Abstand, Normale nach oben");
        NotfallSIM.Crash.MeshPick.Bounds(v, out var mn, out var mx);
        Check(NotfallSIM.Crash.MeshPick.HitsBox(mn, mx, 0, 0.1, 0.2, -3, 0, 0, 1) && !NotfallSIM.Crash.MeshPick.HitsBox(mn, mx, 0, 2, 2, -3, 0, 0, 1), "Rahmen: Treffer und Fehlschuss");
        hit = NotfallSIM.Crash.MeshPick.Raycast(v, t, 0, 0, 0, 1, 0, 0, out d, out tri, out nx, out ny, out nz);
        Check(hit && Math.Abs(d - 0.5) < 1e-9 && Math.Abs(nx + 1) < 1e-9, "von innen: nächste Wand, Normale zum Ursprung");
    }

    static void SoftImpactChecks()
    {
        Func<NotfallSIM.Crash.CarProfile> sedan = () => NotfallSIM.Crash.CarProfile.Make(4.4f, 1.75f, 2.65f, 0.25f, 0.95f, 0.95f, -1.5f, 1.0f, -1.0f, 0.15f, 1.38f, 0.75f, 0.92f, 0.84f, true);
        // Profil um den Innenraum wie in der Sandbox (PKW seitlich, Sitzhöhe 55 cm)
        Func<NotfallSIM.Crash.CarProfile> cabin = () => NotfallSIM.Crash.CarProfile.Make(4.6f, 1.8f, 2.75f, 0.02f, 0.7f, 0.65f, -0.85f, 0.75f, -0.3f, 0.56f, 1.6f, 0.96f, 0.97f, 0.6f, false);

        // Delle aus dem Knautschweg: Seite links 25 cm wird erreicht, die rechte Seite bleibt, nichts fliegt davon
        var c = NotfallSIM.Crash.SoftCar.Build(sedan(), 1500);
        var d = new NotfallSIM.Crash.SoftDent(c);
        for (int i = 0; i <= 200; i++) d.Advance(new NotfallSIM.Crash.DeformState { Left = Math.Min(0.25f, i * 0.005f), LeftPos = 0.2f }, 0.001);
        var b = c.Body; double near = 0, far = 0; int nn = 0, nf = 0;
        for (int i = 0; i < b.Count; i++)
        {
            if (Math.Abs(b.Z0[i] - 0.2) > 0.25 || b.Y0[i] < 0.4 || b.Y0[i] > 1.0) continue;
            if (b.X0[i] < -0.8) { near += b.X[i] - b.X0[i]; nn++; }
            if (b.X0[i] > 0.8) { far += b.X[i] - b.X0[i]; nf++; }
        }
        near /= Math.Max(1, nn); far /= Math.Max(1, nf);
        Check(near > 0.22 && near < 0.28 && Math.Abs(far) < 0.01 && d.MaxDisplacement() < 0.35, $"Delle Seite: getroffen {near * 100:0.0} cm (Ziel 25), gegenüber {far * 100:0.0} cm, größte Verschiebung {d.MaxDisplacement() * 100:0} cm");
        // Sprung der Tiefe in einem Bild: wird nachgeholt, Blech fliegt nicht weiter als die Druckfläche
        c = NotfallSIM.Crash.SoftCar.Build(sedan(), 1500); d = new NotfallSIM.Crash.SoftDent(c);
        for (int i = 0; i < 200; i++) d.Advance(new NotfallSIM.Crash.DeformState { Front = 0.3f }, 0.001);
        Check(Math.Abs(d.MaxDisplacement() - 0.3) < 0.03, $"Delle Front nach Sprung auf 30 cm: {d.MaxDisplacement() * 100:0.0} cm");
        // Haube von oben (Kopf 6 cm): wird erreicht, 0,8 m daneben nichts
        c = NotfallSIM.Crash.SoftCar.Build(sedan(), 1500); d = new NotfallSIM.Crash.SoftDent(c);
        for (int i = 0; i < 100; i++) { d.SetTop(1, -0.2, 1.0, 0.12, Math.Min(0.06, i * 0.002)); d.Advance(new NotfallSIM.Crash.DeformState(), 0.001); }
        b = c.Body; double hood = 0, hoodFar = 0;
        for (int i = 0; i < b.Count; i++)
        {
            double dy = b.Y[i] - b.Y0[i];
            if (Math.Abs(b.Z0[i] - 1.0) < 0.3) hood = Math.Min(hood, dy);   // ebene Fläche auf der schrägen Haube: der höchste Punkt gibt am meisten nach
            if (Math.Abs(b.Z0[i] - 1.0) > 0.8) hoodFar = Math.Min(hoodFar, dy);
        }
        Check(hood < -0.055 && hood > -0.07 && hoodFar > -0.005, $"Delle Haube (Kopf 6 cm, neben dem Mittelpunkt): {-hood * 100:0.0} cm, 0,8 m daneben {-hoodFar * 100:0.0} cm");

        // Seitenaufprall mit zwei Gerüsten (1500 kg in 1530 kg, 90°) — noch nicht abgeglichen, nicht in der Sandbox benutzt:
        // geprüft wird nur, dass der Impuls erhalten bleibt und das getroffene Fahrzeug weder kippt noch giert
        var res = new List<string>();
        foreach (double kmh in new[] { 30.0, 50.0 })
        {
            var sc = NotfallSIM.Crash.SoftCar.Build(cabin(), 1530);
            var run = new NotfallSIM.Crash.SoftSideRun(sc, NotfallSIM.Crash.SoftCar.Build(sedan(), 1500), kmh / 3.6, 0.3, 0.2);
            double p0 = run.Momentum();
            while (run.Time < 0.25) run.Advance(0.001);
            double cx, cz, yaw = NotfallSIM.Crash.SoftSideRun.CabinYaw(sc, out cx, out cz);
            double lift = 0;
            for (int i = 0; i < sc.Body.Count; i++) lift = Math.Max(lift, sc.Body.Y[i] - sc.Body.Y0[i]);
            Check(Math.Abs(run.Momentum() / p0 - 1) < 0.002, $"{kmh} km/h: Impuls {run.Momentum() / p0:0.0000}");
            Check(Math.Abs(yaw) < 0.02 && lift < 0.08, $"{kmh} km/h: Gierwinkel {yaw * 57.3:0.0}°, größtes Anheben {lift * 100:0} cm");
            res.Add($"{kmh} km/h Tür {run.MaxDoor * 100:0} cm, Front {run.BulletCrush * 100:0} cm, Δv {run.StruckVelocity * 3.6:0} km/h (unelastisch {1500 * kmh / 3030:0})");
        }
        Console.WriteLine("        Seitenaufprall zweier Gerüste (nicht abgeglichen): " + string.Join("; ", res));
    }

    static void MotorcycleChecks()
    {
        var vm = Load<NotfallSIM.Crash.VehicleModelFile>("vehicle_model.json");
        Check(vm.motorcycle != null && vm.motorcycleConfigs != null && vm.motorcycleConfigs.Length >= 7, "Motorraddaten und Konfigurationen vorhanden");
        var kinds = new[] { "side", "front", "bikeside", "none" };
        Check(vm.motorcycleConfigs.All(c => kinds.Contains(c.contact) && !string.IsNullOrEmpty(c.label)), "Konfigurationen: Kontaktart und Bezeichnung gültig");
        Check(vm.motorcycleConfigs.Any(c => c.id == "413-6,7/13,4") && vm.motorcycleConfigs.Any(c => c.contact == "none"), "ISO 413-6,7/13,4 und Alleinsturz enthalten");
        var sim = new NotfallSIM.Crash.MotorcycleSim(vm.motorcycle, 0, 13.4, 0.1) { CarStiffness = 4.4e5 };
        double zFace = 0.1 + vm.motorcycle.wheelbase_m / 2 + vm.motorcycle.wheelRadius_m + 0.01;
        double maxPitch = 0;
        for (int i = 0; i < 400; i++) { sim.Step(0.001, zFace); maxPitch = Math.Max(maxPitch, sim.Theta); }
        Check(sim.MaxCrush > 0.3 && sim.MaxCrush < 0.5, $"48 km/h: Gabel staucht {sim.MaxCrush * 100:0} cm (ISO-Prüfungen: Gabel meist am Anschlag)");
        Check(sim.CarCrush > 0.05 && sim.CarCrush < 0.3, $"PKW-Seite gibt {sim.CarCrush * 100:0} cm nach");
        Check(maxPitch > 0.2, $"Heck hebt ab: Nicken {maxPitch * 180 / Math.PI:0}° nach 0,4 s");
        Check(sim.MaxForkForce > 2e4 && sim.MaxForkForce < 2e5, $"Gabelkraft max. {sim.MaxForkForce / 1000:0} kN");
        Check(sim.Vz < 13.4 * 0.6, $"Motorrad gebremst auf {sim.Vz:0.0} m/s");
    }

    static void TriageChecks()
    {
        var tf = Load<TriageFile>("triage.json");
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var r = tf.rules;
        Func<string, double, double, ScenarioDefinition> one = (id, sev, loss) => new ScenarioDefinition
        {
            id = "t", patient = new PatientProfile { sex = "male", age = 35, weight_kg = 80, height_cm = 180, initialBloodLoss_mL = loss },
            injuries = new[] { new ScenarioInjury { injuryId = id, severity = sev, onsetTime_s = 0 } }
        };
        var minor = Triage.Assess(one("schnittverletzung_unterarm_links", 0.2, 0), defs, r, "a");
        Check(minor.Walks && minor.Category == "T3", $"Schnittwunde Unterarm: gehfähig → grün ({minor.Category})");
        var femur = Triage.Assess(one("femur_schaft_rechts", 0.6, 0), defs, r, "b");
        Check(!femur.Walks && femur.Category == "T2", $"Femurfraktur, stabil: nicht gehfähig → gelb ({femur.Category}, {femur.Reason})");
        var sdh = Triage.Assess(one("sdh_akut_links", 0.9, 0), defs, r, "c");
        Check(sdh.Category == "T1" && !sdh.FollowsCommands, $"Akutes SDH: befolgt keine Aufforderungen → rot (GCS {sdh.Gcs})");
        var shock = Triage.Assess(one("becken_instabil", 0.9, 2600), defs, r, "d");
        Check(shock.Category == "T1", $"Beckenblutung mit 2,6 L Verlust: rot ({shock.Reason}, RR {shock.Sbp}, AF {shock.Rr})");
        var dead = Triage.Assess(one("becken_instabil", 1, 4000), defs, r, "e");
        Check(dead.Category == "T4" || dead.Category == "T1", $"Massive Blutung: schwarz oder rot ({dead.Category})");
        var delayed = new ScenarioDefinition { id = "f", patient = new PatientProfile { sex = "male", age = 30, weight_kg = 80, height_cm = 180 },
            injuries = new[] { new ScenarioInjury { injuryId = "spannungspneu_links", severity = 0.8, onsetTime_s = 600 } } };
        var dc = Triage.Assess(delayed, defs, r, "g");
        Check(dc.HasDelayed && dc.Category == "T3", "Spannungspneu später: zunächst gehfähig, als „später auffällig“ markiert (Nachsichtung)");
        Check(Triage.Compare("T1", "T2") == "Übertriage" && Triage.Compare("T3", "T1") == "Untertriage" && Triage.Compare("T2", "T2") == "richtig", "Vergleich Über-/Untertriage");
        var inc = Triage.Incident(Mechanisms, Injuries.injuries, tf, 4242);
        Check(inc.Count == tf.incident.mechanisms.Length + tf.incident.minorCount, $"Lage: {inc.Count} Personen");
        Check(inc.Select(c => c.Scenario.id).Distinct().Count() == inc.Count, "Lage: eindeutige Fälle");
        var all = Enumerable.Range(1, 100).SelectMany(sd => Triage.Incident(Mechanisms, Injuries.injuries, tf, (uint)sd * 13u)).ToList();
        var share = all.GroupBy(c => c.Category).ToDictionary(g => g.Key, g => (double)g.Count() / all.Count);
        Check(share.ContainsKey("T1") && share.ContainsKey("T2") && share.ContainsKey("T3"), "Lagen enthalten rot, gelb und grün");
        Console.WriteLine($"        Anteile über 100 Lagen: " + string.Join(", ", share.OrderBy(k => k.Key).Select(k => $"{k.Key} {k.Value:P0}")) +
                          $"; grün mit (später auffälliger) Verletzung ab AIS 4: {all.Count(c => c.Category == "T3" && c.MaxAis >= 4)} von {all.Count(c => c.Category == "T3")}");
    }

    static NotfallSIM.Crash.TrafficSim RunTraffic(NotfallSIM.Crash.TrafficScenario sc, NotfallSIM.Crash.VehicleType[] types, double until)
    {
        var sim = new NotfallSIM.Crash.TrafficSim(sc, types);
        while (sim.Time < until) sim.Step(sim.Contacts.Count > 0 || sim.AnyClose(0.6) ? 1e-4 : 1e-3);
        return sim;
    }

    static void TrafficChecks()
    {
        {
            // Breite der Delle je Seite: Überdeckung mit dem Gegner (für das Gerüst im Szenario)
            var vm0 = Load<NotfallSIM.Crash.VehicleModelFile>("vehicle_model.json");
            var file0 = Load<NotfallSIM.Crash.TrafficScenarioFile>("traffic_scenarios.json");
            var w = new List<string>();
            foreach (var sc in file0.scenarios)
            {
                var ts = RunTraffic(sc, vm0.vehicleTypes, 8);
                foreach (var b in ts.Bodies)
                    for (int f = 0; f < 4; f++)
                    {
                        var fs = b.Faces[f];
                        if (fs.MaxCrush < 0.02) continue;
                        Check(fs.Width > 0.05 && fs.Width < 5, $"{sc.id} {b.Id} Seite {f}: Breite {fs.Width:0.00} m");
                        w.Add($"{b.Id}/{f} {fs.Width:0.0}");
                    }
            }
            Console.WriteLine("        Breite der Überdeckung (Szenarien): " + string.Join(", ", w.Take(12)));
        }
        var vm = Load<NotfallSIM.Crash.VehicleModelFile>("vehicle_model.json");
        var types = vm.vehicleTypes;
        var file = Load<NotfallSIM.Crash.TrafficScenarioFile>("traffic_scenarios.json");
        var srcIds = new HashSet<string>(vm.sources.Select(x => x.id));
        foreach (var t in types)
        {
            Check(srcIds.Contains(t.sourceId), t.id + ": Quelle");
            foreach (var c in new[] { t.front, t.side, t.rear })
                for (int i = 1; i < c.force_N.Length; i++) Check(c.force_N[i] > c.force_N[i - 1] && c.deflection_m[i] > c.deflection_m[i - 1], t.id + ": Kennlinie steigt");
        }
        var seats = new HashSet<string> { "fahrer", "beifahrer", "hinten_links", "hinten_rechts" };
        foreach (var sc in file.scenarios)
        {
            var ids = new HashSet<string>((sc.obstacles ?? new NotfallSIM.Crash.TrafficObstacle[0]).Select(o => o.id));
            foreach (var v in sc.vehicles)
            {
                Check(types.Any(t => t.id == v.type), sc.id + ": Typ " + v.type);
                Check(string.IsNullOrEmpty(v.target) || ids.Contains(v.target), sc.id + ": Ziel " + v.target + " muss vorher stehen");
                Check(v.occupants != null && v.occupants.All(o => seats.Contains(o.seat)) && v.occupants.Select(o => o.seat).Distinct().Count() == v.occupants.Length, sc.id + ": Sitzplätze");
                ids.Add(v.id);
            }
            foreach (var p in sc.pedestrians ?? new NotfallSIM.Crash.TrafficPedestrian[0]) Check(string.IsNullOrEmpty(p.target) || ids.Contains(p.target), sc.id + ": Fußgängerziel");
        }
        Func<string, NotfallSIM.Crash.TrafficScenario> get = id => file.scenarios.First(x => x.id == id);
        foreach (var sc in file.scenarios.Where(x => x.id != "auffahren_ausweichen"))
        {
            var pr = NotfallSIM.Crash.TrafficSim.Predict(sc, types);
            Check(pr.FirstContact > sc.approach_s - 0.5 && pr.FirstContact < sc.approach_s + 0.6, $"{sc.id}: Kontakt bei {pr.FirstContact:0.00} s (Vorlage soll treffen)");
            Check(pr.Paths.All(x => x.Length >= 4), sc.id + ": Bahnen");
        }

        // Zeitplan: ungebremst trifft B zum geplanten Zeitpunkt
        var k90 = RunTraffic(get("kreuzung_90"), types, 5);
        Check(Math.Abs(k90.FirstContact - 3) < 0.1, $"Kreuzung: Aufprall bei {k90.FirstContact:0.00} s (geplant 3 s)");
        var a = k90.Bodies[0];
        Check(a.Faces[NotfallSIM.Crash.TrafficSim.Left].MaxCrush > 0.15 && a.Faces[NotfallSIM.Crash.TrafficSim.Left].MaxCrush < 0.35, $"Kreuzung: Fahrerseite {a.Faces[2].MaxCrush * 100:0} cm eingedrückt");
        Check(a.MaxDeltaV * 3.6 > 25 && a.MaxDeltaV * 3.6 < 45, $"Kreuzung: Δv getroffen {a.MaxDeltaV * 3.6:0} km/h");
        Check(a.PdofClock() >= 8 && a.PdofClock() <= 10, $"Kreuzung: Stoß von links ({a.PdofClock()} Uhr)");

        // Impulserhaltung im Stoß (fast keine Reifenhaftung)
        var frictionless = get("kreuzung_90");
        var noGrip = new NotfallSIM.Crash.TrafficScenario { id = "x", friction = 1e-6, approach_s = 3, vehicles = frictionless.vehicles };
        var sim = new NotfallSIM.Crash.TrafficSim(noGrip, types);
        double px0 = 0, pz0 = 0; bool before = true;
        while (sim.Time < 4)
        {
            if (before && sim.AnyClose(0.05)) { px0 = sim.Bodies.Take(2).Sum(b => b.M * b.Vx); pz0 = sim.Bodies.Take(2).Sum(b => b.M * b.Vz); before = false; }
            sim.Step(1e-4);
        }
        double px1 = sim.Bodies.Take(2).Sum(b => b.M * b.Vx), pz1 = sim.Bodies.Take(2).Sum(b => b.M * b.Vz);
        double dp = Math.Sqrt((px1 - px0) * (px1 - px0) + (pz1 - pz0) * (pz1 - pz0)) / Math.Sqrt(px0 * px0 + pz0 * pz0);
        Check(dp < 0.02, $"Impuls im Stoß erhalten (Abweichung {dp:P1})");

        // Bremsweg aus 50 km/h (µ 0,8): Aufbau 0,2 s + v²/(2µg)
        var brake = new NotfallSIM.Crash.TrafficScenario
        {
            id = "b", friction = 0.8, approach_s = 3,
            vehicles = new[] { new NotfallSIM.Crash.TrafficVehicle { id = "a", type = "pkw", speed_kmh = 50, occupants = new NotfallSIM.Crash.TrafficOccupant[0],
                maneuver = new NotfallSIM.Crash.TrafficManeuver { brake = true, brakeLead_s = 2 } } }
        };
        var bs = new NotfallSIM.Crash.TrafficSim(brake, types);
        while (bs.Time < 1 - 1e-9) bs.Step(1e-3);
        double z0 = bs.Bodies[0].Z;
        while (bs.Time < 5) bs.Step(1e-3);
        double v50 = 50 / 3.6, expect = v50 * 0.1 + v50 * v50 / (2 * 0.8 * 9.81), dist = bs.Bodies[0].Z - z0;
        Check(Math.Abs(dist - expect) / expect < 0.05, $"Bremsweg {dist:0.0} m (erwartet {expect:0.0} m)");

        // Starre Wand bei 56 km/h: Knautschweg wie NCAP-Camry (0,55–0,65 m), wenig Rückprall
        var wall = RunTraffic(get("wand_frontal"), types, 4.5).Bodies[0];
        Check(wall.Faces[0].MaxCrush > 0.5 && wall.Faces[0].MaxCrush < 0.66, $"Wand 56 km/h: Front {wall.Faces[0].MaxCrush * 100:0} cm");
        Check(wall.MaxDeltaV * 3.6 > 56 && wall.MaxDeltaV * 3.6 < 70, $"Wand: Δv {wall.MaxDeltaV * 3.6:0} km/h (mit Rückprall)");

        // Versetzter Frontalaufprall: Fahrzeuge drehen sich, Front wird eingedrückt
        var off = RunTraffic(get("gegenverkehr"), types, 5);
        double yaw = Math.Abs(off.Bodies[0].Psi) * 180 / Math.PI;
        Check(yaw > 10, $"Versetzt frontal: Drehung {yaw:0}°");
        Check(off.Bodies[0].Faces[0].MaxCrush > 0.4, $"Versetzt frontal: Front {off.Bodies[0].Faces[0].MaxCrush * 100:0} cm");

        // Ausweichen + Bremsen mildert den Frontalzusammenstoß
        var evade = get("gegenverkehr_ausweichen");
        var noEvadeSc = new NotfallSIM.Crash.TrafficScenario { id = "y", friction = evade.friction, approach_s = evade.approach_s,
            vehicles = evade.vehicles.Select(x => new NotfallSIM.Crash.TrafficVehicle { id = x.id, type = x.type, speed_kmh = x.speed_kmh, heading_deg = x.heading_deg, target = x.target, targetFace = x.targetFace, targetOffset_m = x.targetOffset_m, occupants = x.occupants }).ToArray() };
        double dvEvade = RunTraffic(evade, types, 5).Bodies[0].MaxDeltaV, dvStraight = RunTraffic(noEvadeSc, types, 5).Bodies[0].MaxDeltaV;
        Check(dvEvade < 0.4 * dvStraight, $"Ausweichen: Δv {dvEvade * 3.6:0} statt {dvStraight * 3.6:0} km/h");

        // Fußgänger: Bremsung verspätet den Aufprall und senkt die Geschwindigkeit
        var pq = RunTraffic(get("fussgaenger_quert"), types, 4.5).Walkers[0];
        var pb = RunTraffic(get("fussgaenger_bremsung"), types, 4.5).Walkers[0];
        Check(pq.FirstContact > 2.9 && pq.FirstContact < 3.15, $"Fußgänger: Aufprall bei {pq.FirstContact:0.00} s");
        Check(pb.FirstContact > pq.FirstContact && pb.ContactSpeed * 3.6 < 40, $"Fußgänger mit Bremsung: {pb.ContactSpeed * 3.6:0} km/h bei {pb.FirstContact:0.00} s");

        // Reaktionszeiten (Green 2000) und Spurwechsel: rechtzeitig verfehlt, überrascht kracht es
        var mm = new NotfallSIM.Crash.TrafficManeuver { reaction = "erwartet" };
        Check(Math.Abs(mm.ReactionTime() - 0.75) < 1e-9, "Reaktion erwartet 0,75 s");
        mm.reaction = "unerwartet"; Check(Math.Abs(mm.ReactionTime() - 1.25) < 1e-9, "Reaktion unerwartet 1,25 s");
        mm.reaction = "ueberrascht"; Check(Math.Abs(mm.ReactionTime() - 1.5) < 1e-9, "Reaktion überrascht 1,5 s");
        var lane = get("auffahren_ausweichen");
        var laneSim = RunTraffic(lane, types, 6);
        var lb = laneSim.Bodies[1];
        Check(laneSim.FirstContact < 0, "Spurwechsel rechtzeitig: kein Aufprall");
        Check(Math.Abs(lb.Psi) * 180 / Math.PI < 6, $"Spurwechsel: wieder geradeaus ({lb.Psi * 180 / Math.PI:0.0}°)");
        Check(lb.X < -2.5 && lb.X > -5, $"Spurwechsel: Versatz {-lb.X:0.0} m (≈ a·T²/2π = 3,5 m)");
        // Motorrad (Linksabbieger): Gabel staucht, PKW-Seite mit Delle, Motorrad fast gestoppt
        var lm = RunTraffic(get("linksabbieger_motorrad"), types, 5);
        var lmCar = lm.Bodies[0]; var lmBike = lm.Bodies[1];
        double fork = lmBike.Faces[NotfallSIM.Crash.TrafficSim.Front].MaxCrush, dent = lmCar.Faces[NotfallSIM.Crash.TrafficSim.Right].MaxCrush;
        Check(fork > 0.25 && fork < 0.55, $"Motorrad: Gabel {fork * 100:0} cm gestaucht");
        Check(dent > 0.03 && dent < 0.3, $"Motorrad: PKW-Beifahrerseite {dent * 100:0} cm eingedrückt");
        Check(lmBike.MaxDeltaV * 3.6 > 35, $"Motorrad: Δv {lmBike.MaxDeltaV * 3.6:0} km/h");
        Console.WriteLine($"        Linksabbieger/Motorrad: Gabel {fork * 100:0} cm, PKW-Seite {dent * 100:0} cm, Δv Motorrad {lmBike.MaxDeltaV * 3.6:0} / PKW {lmCar.MaxDeltaV * 3.6:0} km/h, Kontakt {lm.FirstContact:0.00} s");
        var late = JsonRoundTrip(lane);
        late.vehicles[1].maneuver.reaction = "ueberrascht";
        var lateSim = RunTraffic(late, types, 6);
        Check(lateSim.FirstContact > 0, "Spurwechsel überrascht: streift das Stauende");
        var lateHit = lateSim.Bodies[1].Faces[NotfallSIM.Crash.TrafficSim.Front];
        Check(Math.Abs(lateHit.Position) > 0.5, $"Spurwechsel überrascht: Anprall an der Ecke (Kontakt {lateHit.Position:0.00} m neben der Mitte)");
        Console.WriteLine($"        Spurwechsel: Versatz {-lb.X:0.0} m, verfehlt; überrascht Δv {lateSim.Bodies[1].MaxDeltaV * 3.6:0} km/h");

        // Pfahl/Baum: schmaler Kontakt drückt tiefer ein als die Wand mit gleicher Energie
        var tree = RunTraffic(get("baum_seitlich"), types, 4.5).Bodies[0];
        Check(tree.Faces[NotfallSIM.Crash.TrafficSim.Left].MaxCrush > 0.4, $"Baum seitlich: Seite {tree.Faces[2].MaxCrush * 100:0} cm");
        Console.WriteLine($"        Kreuzung 90°: Tür {a.Faces[2].Intrusion * 100:0} cm, Δv {a.MaxDeltaV * 3.6:0} km/h; Wand: {wall.Faces[0].MaxCrush * 100:0} cm; versetzt: {yaw:0}°; Ausweichen Δv {dvEvade * 3.6:0}/{dvStraight * 3.6:0} km/h; Bremsweg {dist:0.0} m; Fußgänger gebremst {pb.ContactSpeed * 3.6:0} km/h; Baum {tree.Faces[2].MaxCrush * 100:0} cm");
    }

    static void VehicleModelChecks()
    {
        var vm = Load<NotfallSIM.Crash.VehicleModelFile>("vehicle_model.json");
        var m = Load<NotfallSIM.Crash.ImpactModelFile>("impact_model.json");
        var srcIds = new HashSet<string>(vm.sources.Select(x => x.id));
        Check(srcIds.Contains(vm.side.sourceId) && srcIds.Contains(vm.frontal.sourceId), "Fahrzeugmodelle: Quellen vorhanden");
        foreach (var part in vm.pedestrianFront)
        {
            Check(part.stiffness_N_m > 0 && part.clearance_m > 0, part.part + ": Kennwerte");
            Check(part.evidence == "annahme" || part.evidence == "kalibriert" || srcIds.Contains(part.sourceId), part.part + ": Quelle fehlt");
            if (part.crush != null) Check(part.crush.Valid && part.crush.points.Zip(part.crush.points.Skip(1), (p0, p1) => p1.x_m > p0.x_m && p1.F_N >= p0.F_N).All(ok => ok), part.part + ": Kennlinie steigt stetig");
        }
        // Verbeulende Front: Kraft wie die Kennlinie begrenzt, Beule bleibt, Rückprall klein
        {
            var part = vm.pedestrianFront.First(q => q.part == "Haubenvorderkante"); var thigh = NotfallSIM.Crash.ImpactModel.Region(m, "Oberschenkel rechts");
            Check(Math.Abs(part.crush.Load_N(0.07) - 5400) < 1 && Math.Abs(part.crush.Depth_m(5400) - 0.07) < 1e-6 && part.crush.Force_N(0.05, 0.05) == 0, "Kennlinie Haubenkante");
            double x = 0, v = 9, dent = 0, peak = 0, mass = 8, dt = 1e-5, out_ = 0;
            for (double t = 0; t < 0.2; t += dt)
            {
                double fo = NotfallSIM.Crash.ImpactModel.ForceCrush(m, thigh, x, v, 60, part.crush, 0.005, ref dent, out _, 9);
                peak = Math.Max(peak, fo); v -= fo / mass * dt; x += v * dt; if (v < 0 && fo <= 0) { out_ = -v; break; }
            }
            Check(peak > 5000 && peak < 9000 && dent > 0.03 && out_ > 0 && out_ < 4, $"Oberschenkel (8 kg, 9 m/s) an der Haubenkante: {peak:0} N, Beule {dent * 100:0.0} cm, Rückprall {out_:0.0} m/s");
        }

        // Seitenaufprall (Reichert 2018: 1500 kg gegen 1530 kg bei 50 km/h, B-Säule 9,5 m/s, Restabstand 13 cm ≈ 29 cm Eindringen)
        Func<double, NotfallSIM.Crash.SideImpactState> side = kmh =>
        {
            var st = new NotfallSIM.Crash.SideImpactState(vm.side, kmh / 3.6);
            for (int i = 0; i < 300000; i++) st.Step(1e-6);   // 0,3 s
            return st;
        };
        var s50 = side(50);
        Check(s50.Door > 0.26 && s50.Door < 0.32, $"Seite 50 km/h: Tür {s50.Door * 100:0.0} cm (Ziel ≈ 29 cm)");
        Check(s50.MaxDoorVelocity > 8.5 && s50.MaxDoorVelocity < 11, $"Seite 50 km/h: Türgeschwindigkeit {s50.MaxDoorVelocity:0.0} m/s (B-Säule 9,5 m/s)");
        Check(Math.Abs(s50.StruckVelocity - s50.BulletVelocity) < 3, $"Seite: Fahrzeuge trennen sich langsam (plastisch), {s50.StruckVelocity:0.0} / {s50.BulletVelocity:0.0} m/s");
        Check(s50.StruckVelocity * 3.6 > 25 && s50.StruckVelocity * 3.6 < 35, $"Seite 50 km/h: Δv getroffen {s50.StruckVelocity * 3.6:0} km/h");
        var s30 = side(30); var s70 = side(70);
        Check(s30.Door < s50.Door && s50.Door <= s70.Door + 1e-9, $"Seite: Tür wächst mit v ({s30.Door * 100:0} / {s50.Door * 100:0} / {s70.Door * 100:0} cm)");
        Check(s70.Door <= vm.side.maxIntrusion_m + 1e-9, "Seite: Eindringen gedeckelt");

        // Frontal: 100 ms, Eindringen erst oberhalb der Knautschzone
        double T = NotfallSIM.Crash.FrontalImpact.Pulse_s(vm.frontal);
        Check(Math.Abs(T - 0.1) < 0.005, $"Frontpuls {T * 1000:0} ms");
        double i50 = NotfallSIM.Crash.FrontalImpact.Intrusion_m(vm.frontal, NotfallSIM.Crash.FrontalImpact.Crush_m(vm.frontal, 50 / 3.6));
        double i100 = NotfallSIM.Crash.FrontalImpact.Intrusion_m(vm.frontal, NotfallSIM.Crash.FrontalImpact.Crush_m(vm.frontal, 100 / 3.6));
        Check(i50 == 0, $"Frontal 50 km/h: kein Eindringen ({i50 * 100:0} cm)");
        Check(i100 > 0.1 && i100 <= vm.frontal.maxIntrusion_m, $"Frontal 100 km/h: Eindringen {i100 * 100:0} cm");

        // Federweg: bis zum Anschlag nachgiebig, danach starr
        var head = NotfallSIM.Crash.ImpactModel.Region(m, "Kopf");
        double soft = NotfallSIM.Crash.ImpactModel.Force(m, head, 0.02, 0, 50, 60000, 0, 0, 0.08, out _);
        double noClr = NotfallSIM.Crash.ImpactModel.Force(m, head, 0.2, 0, 50, 60000, 0, 0, 0, out _);
        double stop = NotfallSIM.Crash.ImpactModel.Force(m, head, 0.2, 0, 50, 60000, 0, 0, 0.08, out _);
        Check(Math.Abs(soft - NotfallSIM.Crash.ImpactModel.Force(m, head, 0.02, 0, 50, 60000, 0, 0, out _)) < 1e-6, "Federweg: vor dem Anschlag wie ohne");
        // Körperteil auf Körperteil: gleiche Kraft auf beiden Seiten, das weichere gibt nach (Kopf auf Schulter ist weich wie der Thorax)
        {
            var chest = Array.Find(m.regions, r => r.region == "Thorax"); double dh, dc, d1, d2;
            double fp = NotfallSIM.Crash.ImpactModel.ForcePair(m, head, 0, chest, 0, 0.03, 0, 50, out dh, out dc);
            double fc = NotfallSIM.Crash.ImpactModel.Force(m, chest, 0.03, 0, 50, 0, 0, 0, out _);
            Check(dh < 0.001 && Math.Abs(dh + dc - 0.03) < 1e-4 && fp > 0.95 * fc && fp <= fc * 1.001, $"Reihe Kopf–Thorax: {fp:0} N, Kopf {dh * 1000:0.00} mm, Thorax {dc * 1000:0.0} mm");
            double fs = NotfallSIM.Crash.ImpactModel.ForcePair(m, chest, 0, chest, 0, 0.03, 0, 50, out d1, out d2);
            Check(Math.Abs(d1 - d2) < 1e-4 && Math.Abs(fs - 0.5 * fc) < 0.02 * fc, "gleiche Teile: halbe Steifigkeit");
            Check(NotfallSIM.Crash.ImpactModel.ForcePair(m, head, 0, chest, 0, 0, -1, 50, out d1, out d2) == 0, "ohne Kontakt keine Kraft");
        }
        Check(stop > 5 * noClr, $"Federweg: nach dem Anschlag starr ({stop:0} N gegen {noClr:0} N)");

        // Kopftest (4,5 kg, 40 km/h) gegen Haube und Scheibe: HIC wie kalibriert
        Func<string, double> hic = name =>
        {
            var part = vm.pedestrianFront.First(pp => pp.part == name);
            double x = 0, v = 40 / 3.6, dt = 2e-6, mass = head.effectiveMass_kg;
            var acc = new List<double>();
            for (int i = 0; i < 40000; i++)
            {
                double f = NotfallSIM.Crash.ImpactModel.Force(m, head, x, v, 52, part.stiffness_N_m, 0, 0, part.clearance_m, out _);
                if (x > 0 && v <= 0 && f <= 0) break;
                v -= f / mass * dt; x += v * dt; acc.Add(f / mass / 9.81);
                if (x <= 0 && v < 0) break;
            }
            return NotfallSIM.Crash.Biomechanics.Hic(acc, dt);
        };
        // Innenraum: freier Prüfkopf mit 24 km/h (FMVSS 201U, Grenzwert HIC(d) 1000) gegen Verkleidung; starr zum Vergleich
        Func<double, double, double, double> hicAt = (k, clr, kmh) =>
        {
            double x = 0, v = kmh / 3.6, dt = 2e-6, mass = head.effectiveMass_kg;
            var acc = new List<double>();
            for (int i = 0; i < 40000; i++)
            {
                double f = NotfallSIM.Crash.ImpactModel.Force(m, head, x, v, 52, k, 0, 0, clr, out _);
                if (x > 0 && v <= 0 && f <= 0) break;
                v -= f / mass * dt; x += v * dt; acc.Add(f / mass / 9.81);
                if (x <= 0 && v < 0) break;
            }
            return NotfallSIM.Crash.Biomechanics.Hic(acc, dt);
        };
        Check(vm.interior != null && vm.interior.Length >= 8, "Innenraumteile in vehicle_model.json");
        var door = vm.interior.First(pp => pp.part == "Tür"); var wheelPart = vm.interior.First(pp => pp.part == "Lenkrad");
        double hDoor = hicAt(door.stiffness_N_m, door.clearance_m, 24), hRigid = hicAt(0, 0, 24), hWheel = hicAt(wheelPart.stiffness_N_m, wheelPart.clearance_m, 24);
        Console.WriteLine($"        Prüfkopf 24 km/h: Verkleidung HIC {hDoor:0}, Lenkrad {hWheel:0}, starr {hRigid:0}");
        Check(hDoor > 500 && hDoor < 1300, $"Prüfkopf 24 km/h gegen Verkleidung: HIC {hDoor:0} (FMVSS 201U: höchstens 1000)");
        Check(hRigid > 3 * hDoor, $"starr dagegen HIC {hRigid:0}");
        // Kopf auf Asphalt: Kalotte bricht bei der Bruchkraft (Allsop 1991) und trägt dann nicht mehr (Plateau)
        var ground = vm.interior.First(pp => pp.part == "Boden");
        Func<double, bool, double[]> drop = (vms, plateau) =>
        {
            double x = 0, v = vms, dt = 2e-6, mass = head.effectiveMass_kg, peak = 0, maxX = 0; bool broke = false;
            var acc = new List<double>();
            for (int i = 0; i < 200000; i++)
            {
                double f = NotfallSIM.Crash.ImpactModel.Force(m, head, x, v, 52, ground.stiffness_N_m, 0, 0, ground.clearance_m, out _);
                if (plateau) { f = NotfallSIM.Crash.ImpactModel.SkullPlateau(m, "Kopf", f, 52, out bool b); broke |= b; }
                if (x > 0 && v <= 0 && f <= 0) break;
                peak = Math.Max(peak, f); maxX = Math.Max(maxX, x);
                v -= f / mass * dt; x += v * dt; acc.Add(f / mass / 9.81);
                if (x <= 0 && v < 0) break;
            }
            return new[] { peak, NotfallSIM.Crash.Biomechanics.Hic(acc, dt), maxX, broke ? 1 : 0 };
        };
        var d7 = drop(7, false); var d7p = drop(7, true); var d3 = drop(3, false); var d3p = drop(3, true);
        double fb = NotfallSIM.Crash.ImpactModel.SkullFractureForce(m, 52);
        Console.WriteLine($"        Kopf auf Asphalt 7 m/s: ohne Bruch {d7[0] / 1000:0.0} kN / HIC {d7[1]:0}; mit Bruch {d7p[0] / 1000:0.0} kN / HIC {d7p[1]:0}, Impression {d7p[2] * 100:0.0} cm; 3 m/s: {d3p[0] / 1000:0.0} kN, HIC {d3p[1]:0}");
        Check(Math.Abs(fb - 12500) < 1, $"Bruchkraft Schädel 52 cm²: {fb:0} N");
        Check(d7[0] > 2 * fb && d7p[0] <= fb + 1 && d7p[3] == 1, $"7 m/s: Kraft ohne Bruch {d7[0] / 1000:0} kN, mit Bruch höchstens {fb / 1000:0.0} kN");
        Check(d7p[1] < d7[1] && d7p[2] < 0.03, $"7 m/s: HIC sinkt ({d7[1]:0} → {d7p[1]:0}), Impression {d7p[2] * 100:0.0} cm < 3 cm");
        Check(d3p[3] == 0 && Math.Abs(d3p[1] - d3[1]) < 1e-6, $"3 m/s: kein Bruch, unverändert (HIC {d3[1]:0})");
        double hHaube = hic("Motorhaube"), hScheibe = hic("Windschutzscheibe");
        Check(hHaube > 900 && hHaube < 1600, $"Kopftest Haube HIC {hHaube:0} (Ziel ≈ 1250)");
        Check(hScheibe > 180 && hScheibe < 360, $"Kopftest Scheibe HIC {hScheibe:0} (Stammen 2001: 257)");
        Console.WriteLine($"        Seite 30/50/70 km/h: Tür {s30.Door * 100:0}/{s50.Door * 100:0}/{s70.Door * 100:0} cm, {s50.MaxDoorVelocity:0.0} m/s bei 50; Frontal 100 km/h {i100 * 100:0} cm; Kopftest HIC Haube {hHaube:0}, Scheibe {hScheibe:0}");
    }

    static void BoneModelChecks()
    {
        Action<double, double, double, string> Near = (got, want, tol, what) => Check(Math.Abs(got - want) <= tol, what + ": " + got.ToString("0.####") + " statt " + want.ToString("0.####"));
        var f = Load<BoneModelFile>("bone_model.json");
        var src = new HashSet<string>(f.sources.Select(x => x.id));
        Check(f.shafts.All(x => src.Contains(x.sourceId) && !string.IsNullOrEmpty(x.note)) && f.columns.All(x => src.Contains(x.sourceId) && !string.IsNullOrEmpty(x.note)), "Quelle oder Begründung fehlt");
        var imp = Load<ImpactModelFile>("impact_model.json");
        foreach (var s in f.shafts)
        {
            var b = imp.fractures.longBones.First(x => s.segment.StartsWith(x.segment) || x.segment.StartsWith(s.segment));
            Near(s.moment_Nm, b.moment50_Nm, 0.01, s.segment + ": gleiche Toleranz wie im Aufprallmodell"); Near(s.cv, b.cv, 1e-9, s.segment + ": gleiche Streuung");
            foreach (var x in NotfallSIM.Crash.FractureSpecs.All.Where(x => x.Segment.StartsWith(s.segment + " "))) Near(x.Fraction, s.fraction, 1e-6, x.InjuryId + ": Bruchstelle wie in der Darstellung");
        }
        Check(f.Column("Fuß links") != null && f.Column("Thorax") != null && f.Column("Kopf") == null && f.Shaft("Oberschenkel rechts") != null && f.Shaft("Oberarm rechts") == null, "Zuordnung der Segmente");

        // Stauchgesetz: elastisch bis zur Bruchkraft, dann Rest, dann der nächste Wirbel
        var spec = f.Column("Abdomen");
        var c = new AxialColumn(spec);
        double x0 = 0.003;
        Near(c.Step(x0, 0), spec.stiffness_N_m * x0, 1, "elastisch"); Check(!c.Broken && c.Step(0, 0) == 0, "unter der Bruchkraft kommt alles zurück");
        double peak = 0, work = 0, last = 0, low = double.MaxValue, end = spec.levels * (spec.crush_m + spec.strength_N * (1 - spec.residual) / spec.after_N_m) + spec.strength_N / spec.stiffness_N_m;
        const int n = 20000;
        for (int i = 1; i <= n; i++)
        {
            double x = end * i / n, force = c.Step(x, 0);
            work += (force + last) / 2 * end / n; last = force; peak = Math.Max(peak, force);
            if (c.Crush_m > spec.softening_m && c.Crush_m < spec.crush_m) low = Math.Min(low, force);
        }
        Near(peak, spec.strength_N, 20, "Höchstkraft = Bruchkraft"); Near(low, spec.strength_N * spec.residual, 20, "Restkraft im Bruch");
        Check(c.Broken && c.Step(end - 0.002, 0) < last - 0.0019 * spec.stiffness_N_m, "Entlasten elastisch");
        Check(work > 70 && work < 180, "Bruch nimmt Energie auf: " + work.ToString("0") + " J");
        c.Rearm(); Near(c.Step(0, 0), 0, 1e-9, "neue Einwirkung beginnt ohne Kraft"); Check(c.Broken, "bleibt gebrochen");
        // Rumpf (35 kg) mit 1, 2 und 4 m/s auf ein Gelenk: heil, begrenzt gebrochen, durchgeschlagen
        Func<double, double, (double peak, double crush)> drop = (v0, dt) =>
        {
            var col = new AxialColumn(spec); double x = 0, v = v0, p = 0;
            for (double t = 0; t < 0.3 && (v > 0 || col.Force_N > 0); t += dt) { double fo = col.Step(x, v); p = Math.Max(p, fo); v -= fo / 35 * dt; x += v * dt; }
            return (p, col.Crush_m);
        };
        var slow = drop(0.8, 1e-4); var mid = drop(2, 1e-4); var fast = drop(4, 1e-4);
        Check(slow.crush < 0.0005 && slow.peak < spec.strength_N * 1.001, "0,8 m/s: hält");
        Check(mid.crush > 0.005 && mid.peak <= spec.strength_N * 1.001, "2 m/s: bricht, Kraft bleibt begrenzt");
        Check(fast.peak > spec.strength_N && fast.crush > spec.levels * spec.crush_m, "4 m/s: schlägt durch");
        Near(drop(2, 1e-5).crush, mid.crush, 0.0005, "unabhängig vom Zeitschritt");

        // Biegebruch mit Tiefpass
        var shaft = f.Shaft("Oberschenkel rechts");
        Near(shaft.Tolerance_Nm(1.75), 447, 0.5, "Toleranz bei 1,75 m"); Near(shaft.Tolerance_Nm(1.6) / 447, Math.Pow(1.6 / 1.75, 3), 1e-6, "∝ Größe³");
        // Dreipunktversuch (Funk 2004): 420 mm Stützweite, 17,6 mm Durchbiegung beim Bruch
        Near(447 / shaft.Stiffness_Nm_rad(1.75) * 420 / 4, 17.6, 0.1, "Durchbiegung beim Bruch (mm)");
        var l = new ShaftLoad(447);
        Check(!l.Step(400) && l.Step(450) && l.Probability(shaft.cv) == 1 && !l.Step(600), "bricht über 447 Nm, genau einmal");
        l.Rearm(); Check(l.Broken, "bleibt gebrochen");
        var half = new ShaftLoad(447); half.Step(447 * 0.8); half.Step(10);
        Near(half.Probability(0.2), 0.159, 0.005, "80 % der Toleranz: 16 %");

        // Teilung: beide Teile zusammen = Segment nach de Leva
        foreach (var t in new[] { (10.6, 0.42, 0.42 * 0.41, 0.2, 0.04, 0.5), (3.25, 0.43, 0.43 * 0.446, 0.039, 0.006, 0.55) })
        {
            var p = ShaftSplit.Of(t.Item1, t.Item2, t.Item3, t.Item4, t.Item5, t.Item6);
            Near(p.Mass1 + p.Mass2, t.Item1, 1e-9, "Masse"); Near((p.Mass1 * p.At1 + p.Mass2 * p.At2) / t.Item1, t.Item3, 1e-9, "Schwerpunkt");
            double sum = p.Across1 + p.Across2 + p.Mass1 * Math.Pow(p.At1 - t.Item3, 2) + p.Mass2 * Math.Pow(p.At2 - t.Item3, 2);
            Near(sum, t.Item4, t.Item4 * 0.001, "Trägheit quer"); Near(p.Along1 + p.Along2, t.Item5, 1e-9, "Trägheit längs");
            Check(p.Mass1 > 0 && p.Mass2 > 0 && p.Across1 > 0 && p.Across2 > 0, "positive Teile");
        }

        // Weichteile: Eigenfrequenz am festgehaltenen Knochen, Impuls bleibt erhalten, der Knochen wird zuerst gebremst
        Check(f.flesh.Length == 2 && f.flesh.All(x => src.Contains(x.sourceId) && x.share > 0.5 && x.share < 0.95 && !string.IsNullOrEmpty(x.note)) && f.Flesh("Oberschenkel links") != null && f.Flesh("Fuß links") == null, "Weichteile: Daten");
        foreach (var fl in f.flesh)
        {
            const double m = 4, dt = 1e-4; double x = 0.002, v = 0, t = 0; var cross = new List<double>();
            for (; t < 0.4; t += dt) { double old = x; v -= dt * (fl.Spring_N(x, m) + fl.Damping_Ns_m(m) * v) / m; x += dt * v; if (old > 0 && x <= 0) cross.Add(t); }
            Near(1 / (cross[1] - cross[0]), fl.frequency_Hz * Math.Sqrt(1 - fl.damping * fl.damping), 0.3, fl.segment + ": Eigenfrequenz (Hz)");
            double prev = 0; bool grows = true;
            for (double r = 0.0005; r < 1.3 * fl.limit_m; r += 0.0005) { double s = fl.Spring_N(r, m); if (s <= prev) grows = false; prev = s; }
            Check(grows && fl.Spring_N(0.01, m) == -fl.Spring_N(-0.01, m), "Kraft wächst stetig");
            // 11 m/s, Knochen plötzlich gehalten: Weichteile werden vor dem größten Weg gestoppt (bis auf wenige mm), kein Aufschaukeln
            x = 0; v = 11; double far = 0; for (t = 0; t < 0.5; t += dt) { v -= dt * (fl.Spring_N(x, m) + fl.Damping_Ns_m(m) * v) / m; x += dt * v; far = Math.Max(far, Math.Abs(x)); }
            Check(far < 1.15 * fl.limit_m && Math.Abs(v) < 0.6, fl.segment + ": größter Weg " + (far * 1000).ToString("0") + " mm");
        }

        // Wirbelsäule bricht bei der Kraft, bei der auch die Risikokurve 50 % hat
        Near(spec.strength_N / 1000, Risk.metrics.First(m => m.id == "LWS.Fz").curve.x50, 1e-9, "LWS: Bruchkraft = 50-%-Wert");
        Near(f.Column("Fuß rechts").strength_N / 1000, Risk.metrics.First(m => m.id == "Unterschenkel rechts.Fax").curve.x50, 1e-9, "Rückfuß: Bruchkraft = 50-%-Wert");

        // Messgrößen → Verletzung: gebrochen heißt sicher verletzt, am rechten Unterschenkel offen oder geschlossen, nie beides
        var risk = Risk; var mech = Load<MechanismDatabaseFile>("mechanisms.json");
        var setup = new CrashSetup { MechanismId = "fussgaenger", Age = 40, Male = true, Weight_kg = 78, Height_cm = 175, Speed_kmh = 40, Rescue_min = 20 };
        int open = 0;
        for (uint seed = 1; seed <= 300; seed++)
        {
            var m = new List<CrashMeasurement> { new CrashMeasurement { metric = "Unterschenkel rechts.Biegung", value = 1.01 }, new CrashMeasurement { metric = "Unterschenkel rechts.Bruch", value = 1 },
                new CrashMeasurement { metric = "Unterschenkel rechts.F", value = 9 }, new CrashMeasurement { metric = "Oberschenkel links.Biegung", value = 1.01 }, new CrashMeasurement { metric = "Oberschenkel links.Bruch", value = 1 },
                new CrashMeasurement { metric = "LWS.Bruch", value = 1 }, new CrashMeasurement { metric = "Fuß links.Bruch", value = 1 }, new CrashMeasurement { metric = "Oberschenkel rechts.Bruch", value = 0 }, new CrashMeasurement { metric = "Oberschenkel rechts.Biegung", value = 0.1 } };
            var ids = InjuryRisk.BuildScenario(risk, mech, Injuries.injuries, m, setup, seed).Scenario.injuries.Select(i => i.injuryId).ToList();
            Check(ids.Contains("femur_schaft_links") && ids.Contains("lwk1_berstungsfraktur") && ids.Contains("kalkaneusfraktur_links") && !ids.Contains("femur_schaft_rechts"), "gebrochen = verletzt: " + string.Join(", ", ids));
            Check(ids.Count(i => i == "unterschenkel_offen_rechts" || i == "unterschenkelfraktur_rechts") == 1, "genau ein Unterschenkelbruch");
            if (ids.Contains("unterschenkel_offen_rechts")) open++;
        }
        Check(open > 60 && open < 160, "offen in " + open + " von 300 Fällen");
    }

    static void ImpactModelChecks()
    {
        var m = Load<NotfallSIM.Crash.ImpactModelFile>("impact_model.json");
        var objs = Load<NotfallSIM.Crash.SandboxObjectFile>("objects.json");
        var injuries = new HashSet<string>(Injuries.injuries.Select(i => i.id));
        var srcIds = new HashSet<string>(m.sources.Select(x => x.id));
        foreach (var r in m.regions)
        {
            Check(r.k1_N_m > 0 && r.k2_N_m >= r.k1_N_m && r.knee2_m > r.knee1_m && r.depth_m > 0 && r.effectiveMass_kg > 0, r.region + ": Kennwerte");
            Check(r.evidence == "annahme" || srcIds.Contains(r.sourceId), r.region + ": Quelle fehlt");
            Check(r.areaStiffness.Zip(r.areaStiffness.Skip(1), (x, y) => y.area_cm2 > x.area_cm2).All(b => b), r.region + ": Flächen-Stützstellen aufsteigend");
        }
        // Faustschlag (Walilko 2005): 2,9 kg, 9,14 m/s gegen den Kopf → im Mittel 3427 ± 811 N
        var faust = objs.objects.First(o => o.id == "faust");
        var head = NotfallSIM.Crash.ImpactModel.Region(m, "Kopf");
        var punch = NotfallSIM.Crash.ImpactModel.Simulate(head, faust.mass_kg, 9.14, faust.contactArea_cm2, faust.stiffness_N_m);
        Check(punch.peakForce_N > 2400 && punch.peakForce_N < 5000, $"Faustschlag {punch.peakForce_N:0} N (Walilko: 3427 ± 811 N)");
        // Thoraxpendel (Kroell): 23,4 kg mit 6,7 m/s → ca. 40 % Kompression
        var thorax = NotfallSIM.Crash.ImpactModel.Region(m, "Thorax");
        var pend = NotfallSIM.Crash.ImpactModel.Simulate(thorax, 23.4, 6.7, 150);
        double comp = pend.maxDelta_m / thorax.depth_m;
        Check(comp > 0.28 && comp < 0.55, $"Thoraxpendel 6,7 m/s: Kompression {comp:P0} (Kroell: ca. 40 %), Kraft {pend.peakForce_N:0} N");
        var slow = NotfallSIM.Crash.ImpactModel.Simulate(thorax, 23.4, 4.3, 150);
        Check(slow.maxDelta_m < pend.maxDelta_m, "langsamer → weniger Kompression");
        // Abdomen (Hardy 2001): starrer Stab 48 kg, 6,3 m/s → Kompression unter ca. 50 %
        var abd = NotfallSIM.Crash.ImpactModel.Region(m, "Abdomen");
        var bar = NotfallSIM.Crash.ImpactModel.Simulate(abd, 48, 6.3, 100);
        Check(bar.maxDelta_m / abd.depth_m > 0.15 && bar.maxDelta_m / abd.depth_m < 0.6, $"Bauch 48 kg 6,3 m/s: Kompression {bar.maxDelta_m / abd.depth_m:P0}");
        // Kontaktfläche: kleiner Hammer gibt am Kopf weichere Steifigkeit als große Platte (Allsop)
        Check(NotfallSIM.Crash.ImpactModel.Stiffness(head, 0.001, 5) < NotfallSIM.Crash.ImpactModel.Stiffness(head, 0.001, 52), "Kopfsteifigkeit wächst mit der Fläche");
        // Frakturen
        Check(Math.Abs(NotfallSIM.Crash.ImpactModel.SkullFractureProbability(m, 5000, 5) - 0.5) < 0.01, "Schädel 5 kN / 5 cm² = 50 %");
        Check(Math.Abs(NotfallSIM.Crash.ImpactModel.SkullFractureProbability(m, 12500, 52) - 0.5) < 0.01, "Schädel 12,5 kN / 52 cm² = 50 %");
        Check(NotfallSIM.Crash.ImpactModel.SkullFractureProbability(m, 3500, 30) < 0.01, "Faustschlag bricht den Schädel nicht");
        var femur = m.fractures.longBones.First(b => b.segment == "Oberschenkel");
        Check(Math.Abs(NotfallSIM.Crash.ImpactModel.LongBoneProbability(femur, 4 * 447 / 0.43, 0.43) - 0.5) < 0.01, "Femur 50 % bei 447 Nm");
        // Durchstich (Ní Annaidh 2015)
        double knife = NotfallSIM.Crash.ImpactModel.SkinPenetrationForce(m, objs.objects.First(o => o.id == "messer"), false);
        double screw = NotfallSIM.Crash.ImpactModel.SkinPenetrationForce(m, objs.objects.First(o => o.id == "schraubendreher"), false);
        Check(knife > 10 && knife < 25 && screw > 2 * knife, $"Durchstich Messer {knife:0} N, Schraubendreher {screw:0} N");
        Check(Math.Abs(NotfallSIM.Crash.ImpactModel.SkinPenetrationForce(m, objs.objects.First(o => o.id == "messer"), true) - 1.5 * knife) < 1e-9, "Kleidung +50 %");
        // Stichkanal → Verletzung
        Func<double> zero = () => 0.0;
        var deep = NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Thorax", Side = -1, Depth_m = 0.06 } }, zero);
        Check(deep.Count == 1 && deep[0].InjuryId == "stichverletzung_thorax_links" && deep[0].Probability == 1, "tiefer Stich links → Hämatopneumothorax links");
        Check(NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Thorax", Side = -1, Depth_m = 0.026, HitBone = true } }, zero).Count == 0, "Klinge an der Rippe gestoppt → keine innere Verletzung");
        Check(NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Thorax", Side = -1, Depth_m = 0.06, HitBone = true, BonePierced = true } }, zero).Count == 1, "Rippe durchstoßen → Hämatopneumothorax");
        // Rippe: Arbeit über die Knochenschicht ≈ 11 J (Bolliger 2016), Messerstich (2 kg, 6 m/s = 36 J) kommt durch, langsamer Stich (2 kg, 2 m/s = 4 J) nicht
        var thRule = NotfallSIM.Crash.ImpactModel.PenetrationRule(m, "Thorax");
        double ribWork = NotfallSIM.Crash.ImpactModel.TissueResistance(m, NotfallSIM.Crash.ImpactModel.BoneTissue(thRule)) * NotfallSIM.Crash.ImpactModel.BoneThickness(thRule);
        Check(ribWork > 7 && ribWork < 16, $"Arbeit durch die Rippe {ribWork:0.#} J (Bolliger: ca. 11 J)");
        Check(0.5 * 2 * 6 * 6 > ribWork && 0.5 * 2 * 2 * 2 < ribWork, "kräftiger Stich durch die Rippe, schwacher nicht");
        Check(NotfallSIM.Crash.ImpactModel.ResistanceAt(m, "Thorax", 0.025, true) == 1000 && NotfallSIM.Crash.ImpactModel.ResistanceAt(m, "Thorax", 0.025, false) == 25, "Rippenschicht nur bei Knochentreffer");
        // Kontaktfläche aus der Geometrie
        Func<string, double, double, double, double, double, double, double, double> A = NotfallSIM.Crash.ImpactModel.GeometricArea;
        var ziegel = objs.objects.First(o => o.id == "ziegel");   // 11,5 × 7,1 × 24 cm, Längsachse z
        double flat = A("box", 0.115, 0.071, 0.24, 0, 1, 0, 0.005), edgeA = A("box", 0.115, 0.071, 0.24, 0.7, 0.7, 0, 0.005), corner = A("box", 0.115, 0.071, 0.24, 0.6, 0.6, 0.53, 0.005);
        Check(flat > 100 && edgeA < 30 && corner < 3 && corner < edgeA, $"Ziegel flach {flat:0} cm², Kante {edgeA:0.#} cm², Ecke {corner:0.##} cm²");
        Check(A("sphere", 0.1, 0.1, 0.1, 0, 0, 1, 0.01) > A("sphere", 0.1, 0.1, 0.1, 0, 0, 1, 0.002), "Kugel: Fläche wächst mit der Eindrückung");
        Check(A("capsule", 0.065, 0.065, 0.84, 1, 0, 0, 0.01) > 5 * A("capsule", 0.065, 0.065, 0.84, 0, 0, 1, 0.002), "Schläger quer trifft breiter als mit dem Ende");
        double edgeForceRatio = NotfallSIM.Crash.ImpactModel.SkullFractureProbability(m, 8000, edgeA) - NotfallSIM.Crash.ImpactModel.SkullFractureProbability(m, 8000, flat);
        Check(edgeForceRatio > 0.3, "Ziegelkante bricht den Schädel bei 8 kN eher als die flache Seite");
        // Schnitt (Bolliger 2020): glatte Klinge ab 18,6 N, Wellenschliff ab 6,9 N
        Check(NotfallSIM.Crash.ImpactModel.CutLoad(m, objs.objects.First(o => o.id == "messer")) == 18.6 && NotfallSIM.Crash.ImpactModel.CutLoad(m, objs.objects.First(o => o.id == "hammer")) == 0, "Schnittschwelle nur für Schneiden");
        Check(NotfallSIM.Crash.ImpactModel.CutDepth(m, 10, 18.6) == 0 && NotfallSIM.Crash.ImpactModel.CutDepth(m, 40, 18.6) > 0.005, "Schnitttiefe aus dem Andruck");
        var cutDeep = NotfallSIM.Crash.ImpactModel.Evaluate(m, null, null, new[] { new NotfallSIM.Crash.CutResult { Region = "Arm rechts", Segment = "Unterarm rechts", Side = 1, Length_m = 0.05, Depth_m = 0.007 } }, zero);
        var cutFlat = NotfallSIM.Crash.ImpactModel.Evaluate(m, null, null, new[] { new NotfallSIM.Crash.CutResult { Region = "Arm rechts", Segment = "Unterarm rechts", Side = 1, Length_m = 0.05, Depth_m = 0.002 } }, zero);
        Check(cutDeep.Count == 1 && cutDeep[0].InjuryId == "schnittverletzung_unterarm_rechts" && cutFlat.Count == 0, "tiefer Unterarmschnitt → Gefäßverletzung, oberflächlicher nicht");
        var cm = NotfallSIM.Anatomy.CrashMarks.Cut("Unterarm rechts", "Arm rechts", new[] { 0.3f, 1f, 0.05f }, new[] { 0.3f, 0.95f, 0.05f }, new[] { 0.3f, 0.97f, 0f }, "Messerstich", 0.05, 0.007, 1);
        Check(cm.Mark.kind == "schnitt" && Math.Abs(cm.Mark.radius_m - 0.025f) < 1e-6 && cm.Mark.stretch > 5 && cm.Finding.Contains("5 cm"), "Schnittmarke: " + cm.Finding);
        // Fettgewebe: Dicke je Region nach BMI, Steifigkeit nach Dehnrate, Stichkanal länger
        double fAbd24 = NotfallSIM.Crash.ImpactModel.FatThickness_m(m, "Abdomen", 24, true), fAbd42 = NotfallSIM.Crash.ImpactModel.FatThickness_m(m, "Abdomen", 42, true);
        double fThigh = NotfallSIM.Crash.ImpactModel.FatThickness_m(m, "Oberschenkel rechts", 29.9, false);
        Check(Math.Abs(fAbd24 - 0.0092) < 1e-6 && fAbd42 > 0.025 && NotfallSIM.Crash.ImpactModel.FatThickness_m(m, "Kopf", 40, true) == 0, $"Bauchfett BMI 24 {fAbd24 * 1000:0} mm, BMI 42 {fAbd42 * 1000:0} mm; Kopf ohne Fett");
        Check(Math.Abs(fThigh * 1000 - (14 + 0.6 * 5.9 + 15)) < 0.01, "Oberschenkel Frau BMI 29,9 (MRT Hassler 2021)");
        Check(NotfallSIM.Crash.ImpactModel.FatModulus_Pa(m, 1000) == 4.7e6 && Math.Abs(NotfallSIM.Crash.ImpactModel.FatModulus_Pa(m, 1900) - 7.3e6) < 1 && NotfallSIM.Crash.ImpactModel.FatModulus_Pa(m, 0.01) == 20000, "Fett-Modul nach Dehnrate (Seifert 2023), unten begrenzt");
        var thx = NotfallSIM.Crash.ImpactModel.Region(m, "Thorax");
        double noFat = NotfallSIM.Crash.ImpactModel.Force(m, thx, 0.03, 6, 100, 0, 20, 0, out double td0);
        double withFat = NotfallSIM.Crash.ImpactModel.Force(m, thx, 0.03, 6, 100, 0, 20, 0.04, out double td1);
        double slowFat = NotfallSIM.Crash.ImpactModel.Force(m, thx, 0.03, 0.05, 100, 0, 20, 0.04, out double td2);
        Check(withFat < noFat && withFat > 0.8 * noFat && td1 < td0, $"Fett 4 cm beim Schlag (6 m/s): Kraft {withFat:0} statt {noFat:0} N, Thorax eingedrückt {td1 * 1000:0} statt {td0 * 1000:0} mm");
        Check(td2 < 0.5 * td0, $"langsames Drücken: Fett weich, Gewebe nur {td2 * 1000:0} mm eingedrückt");
        // Schmal oder flach: Schläger, Faust, Bordsteinkante und Hammer biegen den Knochen, Wand, Tür und Boden nicht
        Func<string, double[], double[], bool> thin = (sh, sz, nn) => NotfallSIM.Crash.ImpactModel.Narrow(sh, sz[0], sz[1], sz[2], nn[0], nn[1], nn[2]);
        Check(thin("capsule", new[] { 0.065, 0.065, 0.84 }, new[] { 1.0, 0, 0 }) && thin("sphere", new[] { 0.09, 0.09, 0.09 }, new[] { 0, 1.0, 0 })
              && thin("box", new[] { 2.0, 0.15, 0.15 }, new[] { 0, 0.7, 0.7 }) && thin("box", new[] { 0.03, 0.03, 0.11 }, new[] { 0, 0, 1.0 }) && thin("box", new[] { 1.2, 0.04, 0.8 }, new[] { 0, 0, 1.0 }), "schmal: Schläger, Faust, Bordsteinkante, Hammer, Tischkante");
        Check(!thin("box", new[] { 3.0, 2.5, 0.25 }, new[] { 0, 0, 1.0 }) && !thin("box", new[] { 0.05, 0.6, 1.1 }, new[] { 1.0, 0, 0 }) && !thin("box", new[] { 40.0, 0.2, 40.0 }, new[] { 0, 1.0, 0 }) && !thin("box", new[] { 1.2, 0.04, 0.8 }, new[] { 0, 1.0, 0 }), "flach: Wand, Tür, Boden, Tischplatte");
        // Becken, Bein, Arm: Steigungen statt Sekanten; quer getroffene Knochen biegen sich (Asanuma 2017, Molz 1997)
        Func<string, double, bool, double> F = (reg, d, bends) => NotfallSIM.Crash.ImpactModel.Force(m, NotfallSIM.Crash.ImpactModel.Region(m, reg), d, 0, 80, 0, 0, 0, out _, 0, bends);
        Func<string, bool, double> slope = (reg, bends) => (F(reg, 0.061, bends) - F(reg, 0.060, bends)) / 1.0;   // N je mm
        Check(Math.Abs(F("Oberschenkel rechts", 0.025, false) - 2000) < 1 && Math.Abs(F("Unterschenkel rechts", 0.020, false) - 1500) < 1, "Weichteile bei 2000 bzw. 1500 N zusammengedrückt");
        double sThigh = slope("Oberschenkel rechts", true), sLeg = slope("Unterschenkel rechts", true), sPelvis = slope("Becken", true);
        Check(sThigh > 190 && sThigh < 260 && sLeg > 120 && sLeg < 180, $"Oberschenkel {sThigh:0} N/mm (gemessen ≈ 200), Unterschenkel {sLeg:0} N/mm (≈ 125)");
        Check(sPelvis > 250 && sPelvis < 450 && slope("Becken", false) > 900, $"Becken quer {sPelvis:0} N/mm (Ring 450), längs {slope("Becken", false):0} N/mm");
        foreach (var reg in new[] { "Becken", "Oberschenkel rechts", "Unterschenkel rechts", "Oberarm rechts" })
            foreach (var bends in new[] { false, true })
            {
                double prev = 0; bool ok = true;
                for (double d = 0.0005; d < 0.09; d += 0.0005) { double f = F(reg, d, bends); if (f <= prev || f - prev > 520) ok = false; prev = f; }
                Check(ok, reg + (bends ? " (biegt sich)" : "") + ": Kraft steigt stetig, höchstens 1000 N/mm");
            }
        Console.WriteLine($"        Kraft bei 4 cm: Becken quer {F("Becken", 0.04, true) / 1000:0.0} kN, längs {F("Becken", 0.04, false) / 1000:0.0} kN; Oberschenkel {F("Oberschenkel rechts", 0.04, true) / 1000:0.0} kN, Unterschenkel {F("Unterschenkel rechts", 0.04, true) / 1000:0.0} kN");
        // Kontaktgesetz: Fett höchstens zu 70 % gestaucht, Kraft wächst mit der Tiefe und bricht am Umkehrpunkt nicht ein, Reihe im Gleichgewicht
        var arm = NotfallSIM.Crash.ImpactModel.Region(m, "Oberarm links");
        double fatArm = NotfallSIM.Crash.ImpactModel.FatThickness_m(m, "Oberarm links", 24, true), last = 0, jump = 0; bool rising = true, series = true;
        for (double d = 0.0005; d < 0.08; d += 0.0005)
        {
            double f = NotfallSIM.Crash.ImpactModel.Force(m, arm, d, 0, 60, 0, 0, fatArm, out double x, 8);
            if (f < last) rising = false;
            if (x < d - 0.7 * fatArm - 1e-9 || Math.Abs(f - NotfallSIM.Crash.ImpactModel.Stiffness(arm, x, 60) * x) > 1) series = false;
            jump = Math.Max(jump, f - last); last = f;
        }
        Check(rising && series && jump < 900, $"Arm mit {fatArm * 1000:0.0} mm Fett: Kraft steigt stetig (größter Schritt je 0,5 mm {jump:0} N), Fett höchstens zu 70 % gestaucht");
        double atTurn = NotfallSIM.Crash.ImpactModel.Force(m, arm, 0.03, 0, 60, 0, 0, fatArm, out _, 8), before = NotfallSIM.Crash.ImpactModel.Force(m, arm, 0.03, 0.2, 60, 0, 0, fatArm, out _, 8);
        Check(atTurn > 0.9 * before, $"Umkehrpunkt: {atTurn:0} N nach {before:0} N kurz davor");
        double pad = NotfallSIM.Crash.ImpactModel.Force(m, arm, 0.05, 0, 60, 150000, 0, fatArm, out double xp, 8);
        double eFat = NotfallSIM.Crash.ImpactModel.FatModulus_Pa(m, 8 / fatArm) * 60e-4 / fatArm;
        Check(Math.Abs(xp + Math.Min(pad / eFat, 0.7 * fatArm) + pad / 150000 - 0.05) < 1e-6, $"Gewebe {xp * 1000:0.0} mm + Fett + Polster = 50 mm bei {pad:0} N");
        Func<double, int> stabFat = bmi => NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Abdomen", Side = 1, Depth_m = 0.04,
            FatExtra_m = NotfallSIM.Crash.ImpactModel.FatExtra_m(m, "Abdomen", bmi, true) } }, zero).Count;
        Check(stabFat(24) == 1 && stabFat(42) == 0, "Bauchstich 4 cm: bei BMI 24 Leber getroffen, bei BMI 42 im Fett geblieben");
        Check(NotfallSIM.Crash.ImpactModel.ResistanceAt(m, "Abdomen", 0.01, false, 0.02) == 10 && NotfallSIM.Crash.ImpactModel.ResistanceAt(m, "Abdomen", 0.03, false, 0.02) == 25, "Stichkanal: zuerst Fett, dann Wand");

        // Tisch steht auf Beinen
        Check(objs.objects.First(o => o.id == "tischkante").supportHeight_m == 0.75, "Tischplatte in 75 cm Höhe");
        // HIC aus wechselnder Schrittweite: 50 g Halbsinus über 10 ms, grob und fein abgetastet → gleiche Größenordnung wie gleichmäßig
        var tt = new List<double>(); var vx = new List<double>(); var vy = new List<double>(); var vz = new List<double>();
        double v = 0, tnow = 0;
        while (tnow < 0.05)
        {
            double h = tnow > 0.01 && tnow < 0.025 ? 1e-4 : 1e-3;
            tt.Add(tnow); vx.Add(v); vy.Add(0); vz.Add(0);
            double acc = tnow > 0.012 && tnow < 0.022 ? 9.81 * 50 * Math.Sin(Math.PI * (tnow - 0.012) / 0.01) : 0;
            v += acc * h; tnow += h;
        }
        var res = NotfallSIM.Crash.Biomechanics.ResampleAccel_g(tt, vx, vy, vz, 1e-4);
        double hic = NotfallSIM.Crash.Biomechanics.Hic(res, 1e-4, 0.015);
        // analytisch: Halbsinus 50 g, 10 ms → HIC ≈ (0,637·50)^2,5 · 0,01 ≈ 57
        Check(res.Max() > 40 && res.Max() < 60 && hic > 35 && hic < 80, $"HIC aus wechselnder Schrittweite {hic:0} (analytisch ca. 57), Spitze {res.Max():0} g");
        Check(NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Thorax", Side = 1, Depth_m = 0.02 } }, zero).Count == 0, "flacher Stich → nur Weichteil");
        Check(NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Arm rechts", Segment = "Oberarm rechts", Side = 1, Depth_m = 0.05 } }, zero).Count == 0, "Oberarm: kein Unterarmgefäß");
        var blunt = NotfallSIM.Crash.ImpactModel.Evaluate(m, new[] {
            new NotfallSIM.Crash.BluntContact { Region = "Kopf", Segment = "Kopf", PeakForce_N = 9000, Area_cm2 = 5 },
            new NotfallSIM.Crash.BluntContact { Region = "Oberschenkel links", Segment = "Oberschenkel links", PeakForce_N = 6000, SegmentLength_m = 0.43, Side = -1 },
            new NotfallSIM.Crash.BluntContact { Region = "Thorax", Segment = "Thorax", MaxIndentation_m = 0.1, Side = 1 } }, null, zero);
        Check(blunt.Any(x => x.InjuryId == "schaedelfraktur" && x.Probability > 0.9), "Hammer 9 kN → Schädelfraktur");
        Check(blunt.Any(x => x.InjuryId == "femur_schaft_links" && x.Probability > 0.9), "6 kN quer → Femurfraktur links");
        Check(blunt.Any(x => x.InjuryId == "rippenserienfraktur_rechts" && x.Probability > 0.5), "43 % Kompression rechts → Rippenserie rechts");
        // Jede Verletzung im Modell existiert
        foreach (var id in new[] { m.fractures.skull.injuryId, m.fractures.ribs.injuryLeft, m.fractures.ribs.injuryRight }
                 .Concat(m.fractures.longBones.SelectMany(b => new[] { b.injuryLeft, b.injuryRight }))
                 .Concat(m.penetration.regions.SelectMany(r => new[] { r.deep, r.deepLeft, r.deepRight })).Where(x => !string.IsNullOrEmpty(x)))
            Check(injuries.Contains(id), "unbekannte Verletzung " + id);
        // Gegenstände
        var objSrc = new HashSet<string>(objs.sources.Select(x => x.id));
        foreach (var o in objs.objects)
        {
            Check(new[] { "stumpf", "spitz" }.Contains(o.kind) && new[] { "werfen", "gefuehrt", "statisch" }.Contains(o.mode) && new[] { "box", "sphere", "capsule" }.Contains(o.shape), o.id + ": Art/Modus/Form");
            Check(o.size_m.Length == 3 && o.size_m.All(x => x > 0), o.id + ": Größe");
            Check(o.mode == "statisch" || (o.mass_kg > 0 && o.minSpeed_m_s <= o.defaultSpeed_m_s && o.defaultSpeed_m_s <= o.maxSpeed_m_s), o.id + ": Masse/Geschwindigkeit");
            Check(!o.Sharp || (o.tipAngle_deg > 0 && o.bladeLength_m > 0), o.id + ": Klinge");
            Check(string.IsNullOrEmpty(o.sourceId) || objSrc.Contains(o.sourceId), o.id + ": Quelle");
        }
        // Szenario aus direkten Verletzungen (Gewalt-Sandbox): sicher, reproduzierbar, ohne Messwerte
        var direct = NotfallSIM.Crash.ImpactModel.Evaluate(m, null, new[] { new NotfallSIM.Crash.PenetrationResult { Region = "Thorax", Side = -1, Depth_m = 0.07, Embedded = true } }, zero);
        var gs = NotfallSIM.Crash.InjuryRisk.BuildScenario(Risk, Mechanisms, Injuries.injuries, new List<NotfallSIM.Crash.CrashMeasurement>(),
            new NotfallSIM.Crash.CrashSetup { MechanismId = "gewalt", Rescue_min = 15 }, 7, direct, "Stumpfe/spitze Gewalt", "Messerstich links thorakal.").Scenario;
        Check(gs.injuries.Length == 1 && gs.injuries[0].injuryId == "stichverletzung_thorax_links" && gs.injuries[0].onsetTime_s == 0, "Gewalt-Szenario: Stichverletzung übernommen");
        Check(gs.title == "Stumpfe/spitze Gewalt" && gs.description.StartsWith("Messerstich") && gs.assessment.Length > 0, "Gewalt-Szenario: Titel, Text, Bewertung");
        var none = NotfallSIM.Crash.InjuryRisk.BuildScenario(Risk, Mechanisms, Injuries.injuries, new List<NotfallSIM.Crash.CrashMeasurement>(),
            new NotfallSIM.Crash.CrashSetup { MechanismId = "gewalt" }, 7, new List<NotfallSIM.Crash.DirectInjury>(), "Stumpfe/spitze Gewalt", "Nichts.").Scenario;
        Check(none.injuries.Length == 0, "ohne Einwirkung keine Verletzung");
        // Stichwunde als sichtbares Zeichen
        var stab = NotfallSIM.Anatomy.CrashMarks.Stab("Thorax", "Thorax", new[] { -0.08f, 0.35f, 0.12f }, new[] { -0.05f, 0.35f, 0f }, "Messerstich", 0.07, true, 1);
        Check(stab.Mark.kind == "stichwunde" && stab.Finding.Contains("steckendem Fremdkörper") && stab.Finding.Contains("ventral"), "Stichwunde: " + stab.Finding);
        Check(NotfallSIM.Anatomy.CrashMarks.Stab("Thorax", "Thorax", null, null, "x", 0.01, false, 2) == null, "Stichwunde ohne Ort → keine Marke");
    }

    static void CoachChecks()
    {
        var s = Scenarios.First(x => x.id == "motorrad_beckenfraktur");
        var defs = Injuries.injuries.ToDictionary(d => d.id);
        var log = new List<LogEntry>();
        var shock = new VitalSigns { SimTime_s = 30, HeartRate_bpm = 125, SystolicBP_mmHg = 88, DiastolicBP_mmHg = 60, RespirationRate_bpm = 24,
                                     SpO2_percent = 95, EtCO2_mmHg = 30, GCS = 14, BaseExcess = -7, IonizedCalcium = 1.15, Temperature_C = 36.3 };
        Func<double, CoachContext> ctx = t => { var v = shock; v.SimTime_s = t;
            return new CoachContext { Scenario = s, Injury = id => defs[id], Interventions = Interventions.interventions, Imaging = Imaging.modalities, Events = log, Vitals = v }; };
        Action<double, string> ev = (t, tag) => log.Add(new LogEntry { Time_s = t, Tag = tag, Message = tag });

        var noAcc = ctx(30); noAcc.NoAccess = true;
        Check(Coach.Strategy(noAcc).Any(i => i.Key == "zugang_iv" && i.Phase == "C") && Coach.Strategy(ctx(30)).All(i => i.Key != "zugang_iv"), "ohne Zugang: Strategie nennt Gefäßzugang (C)");
        var tip = Coach.Tip(ctx(30));
        Check(tip.Phase == "B" && tip.Key == "o2" && tip.Deadline_s == 120, "zuerst Sauerstoff (B, Ziel 2 min): " + tip);
        ev(31, "intervention:Oxygen::o2");
        tip = Coach.Tip(ctx(35));
        Check(tip.Key == "exam:Thorax", "dann Thorax untersuchen: " + tip);
        ev(40, "exam:Thorax");
        tip = Coach.Tip(ctx(45));
        Check(tip.Phase == "C" && tip.Key == "exam:Becken", "im Schock: Becken untersuchen (Ziel 3 min) – nicht schon Beckengurt: " + tip);
        Check(Coach.Tip(ctx(45)).Key != "beckengurt" && !Coach.Strategy(ctx(45)).All(i => i.Key != "beckengurt"), "Beckengurt nur in der Strategie, solange das Becken nicht untersucht ist");
        ev(50, "exam:Becken");
        tip = Coach.Tip(ctx(55));
        Check(tip.Key == "beckengurt", "nach dem Befund: Beckengurt: " + tip);
        ev(60, "intervention:HemorrhageControl:Pelvis:beckengurt");
        tip = Coach.Tip(ctx(65));
        Check(tip.Phase == "C", "weiter im C: " + tip);

        var strat = Coach.Strategy(ctx(65));
        Check(strat.Any(i => i.Key == "beckengurt" && i.Done_s == 60), "Strategie: Beckengurt erledigt um 01:00");
        Check(strat.Any(i => i.Phase == "Vermeiden" && i.Action.Contains("Kristalloide")), "Strategie nennt, was zu vermeiden ist");
        Check(strat.All(i => i.Key != "intubation"), "keine Intubation ohne SHT in der Strategie");
        var order = strat.Where(i => i.Phase != "Vermeiden").Select(i => "xABCDE".IndexOf(i.Phase.Length == 1 ? i.Phase[0] : 'Z')).Select(k => k < 0 ? 9 : k).ToList();
        Check(order.SequenceEqual(order.OrderBy(k => k)), "Strategie in xABCDE-Reihenfolge");

        // Sichtbare Blutung (Amputation) kommt vor allem anderen
        var amp = new ScenarioDefinition { id = "t", injuries = new[] { new ScenarioInjury { injuryId = "amputation_unterschenkel_rechts", severity = 0.8 } },
                                           assessment = defs["amputation_unterschenkel_rechts"].criteria, patient = new PatientProfile() };
        var c2 = new CoachContext { Scenario = amp, Injury = id => defs[id], Interventions = Interventions.interventions, Imaging = Imaging.modalities, Events = new List<LogEntry>(), Vitals = shock };
        Check(Coach.Tip(c2).Key == "tourniquet" && Coach.Tip(c2).Phase == "x", "Amputation: zuerst Tourniquet (x): " + Coach.Tip(c2));
        // GCS ≤ 8: Atemweg vor allem außer x
        var coma = shock; coma.GCS = 6;
        var c3 = new CoachContext { Scenario = s, Injury = id => defs[id], Interventions = Interventions.interventions, Imaging = Imaging.modalities, Events = new List<LogEntry>(), Vitals = coma };
        Check(Coach.Tip(c3).Phase == "A", "GCS 6: Atemweg zuerst");
    }

    static void PatientMonitorChecks()
    {
        var v = new VitalSigns { SimTime_s = 0, HeartRate_bpm = 80, SystolicBP_mmHg = 120, DiastolicBP_mmHg = 80, MeanArterialPressure_mmHg = 93,
                                 RespirationRate_bpm = 14, SpO2_percent = 98, EtCO2_mmHg = 38, Temperature_C = 36.5 };
        var n = new NibpCycle { Interval_s = 150 };
        n.Update(v);
        Check(n.Measuring && !n.HasReading, "Messung startet sofort");
        v.SimTime_s = NibpCycle.Measure_s; v.SystolicBP_mmHg = 110; n.Update(v);
        Check(!n.Measuring && n.HasReading && n.Sys == 110 && n.MeasuredAt_s == NibpCycle.Measure_s, "Wert am Ende der Messung");
        v.SimTime_s = 100; v.SystolicBP_mmHg = 70; n.Update(v);
        Check(!n.Measuring && n.Sys == 110, "zwischen den Messungen bleibt der alte Wert stehen");
        v.SimTime_s = 150; n.Update(v); Check(n.Measuring, "nächste Messung nach dem Intervall (ab Beginn der letzten)");
        v.SimTime_s = 175; n.Update(v); Check(n.Sys == 70, "neuer Wert");
        n.StartNow(180); v.SimTime_s = 205; v.SystolicBP_mmHg = 35; n.Update(v);
        Check(n.HasReading && n.Failed, "unter 40 mmHg schlägt die Messung fehl");
        n.CycleInterval(210); Check(n.Interval_s == 300, "Intervall 2,5 → 5 min");
        n.CycleInterval(210); Check(n.Interval_s == 0, "dann manuell");
        v.SimTime_s = 10000; n.Update(v); Check(!n.Measuring, "manuell: keine automatische Messung");

        var L = new AlarmLimits();
        var ok = new VitalSigns { HeartRate_bpm = 80, SystolicBP_mmHg = 120, RespirationRate_bpm = 14, SpO2_percent = 98, EtCO2_mmHg = 38, Temperature_C = 36.5 };
        Check(PatientMonitorLogic.Evaluate(ok, null, L).Count == 0, "Normalwerte: kein Alarm");
        var shock = ok; shock.HeartRate_bpm = 135; shock.SpO2_percent = 82; shock.Temperature_C = 34.2; shock.SystolicBP_mmHg = 75; shock.BloodLossFraction = 0.35;
        var a = PatientMonitorLogic.Evaluate(shock, null, L);
        Check(a[0].Priority == AlarmPriority.High && a[0].Parameter == "SpO2", "Desaturation zuerst (hoch): " + string.Join(" | ", a));
        Check(a.Any(x => x.Parameter == "HF" && x.Priority == AlarmPriority.Medium) && a.Any(x => x.Parameter == "Temp" && x.Priority == AlarmPriority.Low), "HF mittel, Temp niedrig");
        var arrest = ok; arrest.CardiacArrest = true;
        var ar = PatientMonitorLogic.Evaluate(arrest, null, L);
        Check(ar.Count == 1 && ar[0].Text == "ASYSTOLIE" && ar[0].Priority == AlarmPriority.High, "Stillstand");
        var weak = ok; weak.SystolicBP_mmHg = 45;
        Check(!PatientMonitorLogic.SpO2Valid(weak) && PatientMonitorLogic.Evaluate(weak, null, L).Any(x => x.Text.Contains("kein Pulssignal")), "kein Pulssignal bei sys 45");
        var apnea = ok; apnea.RespirationRate_bpm = 2;
        Check(PatientMonitorLogic.Evaluate(apnea, null, L)[0].Text == "APNOE", "Apnoe spontan atmend");
        apnea.Intubated = true;
        Check(PatientMonitorLogic.Evaluate(apnea, null, L).All(x => x.Text != "APNOE"), "beatmet: keine Apnoe-Meldung");
        var nb = new NibpCycle(); var low = ok; low.SystolicBP_mmHg = 65; nb.Update(low); low.SimTime_s = 30; nb.Update(low);
        Check(PatientMonitorLogic.Evaluate(ok, nb, L).Any(x => x.Parameter == "NIBP" && x.Priority == AlarmPriority.High), "NIBP-Alarm aus der letzten Messung, nicht aus dem aktuellen Wert");
        Check(PatientMonitorLogic.PerfusionIndex(ok) > 2 && PatientMonitorLogic.PerfusionIndex(shock) < 1.5, $"PI normal {PatientMonitorLogic.PerfusionIndex(ok)}, Schock {PatientMonitorLogic.PerfusionIndex(shock)}");
    }

    static void NewInterventionData()
    {
        var injuries = new HashSet<string>(Injuries.injuries.Select(i => i.id));
        foreach (var iv in Interventions.interventions)
        {
            foreach (var c in iv.contraindicatedBy ?? new string[0]) Check(injuries.Contains(c), $"{iv.id}: Kontraindikation {c} unbekannt");
            if (iv.contraindicatedBy != null && iv.contraindicatedBy.Length > 0) Check(!string.IsNullOrEmpty(iv.contraindicationNote), $"{iv.id}: Begründung fehlt");
            if (iv.type == "Medication")
                Check(new[] { "TXA", "Fibrinogen", "Calcium", "Antibiotic" }.Contains(iv.compound) || MockPhysiologyEngine.Drugs.ContainsKey(iv.compound), $"{iv.id}: Medikament {iv.compound} ohne Wirkung");
        }
        var v = Trias(800).Current;
        string r = BloodGas.CoagReport(v);
        Check(r.Contains("Quick 100 %") && r.Contains("INR 1,0") && r.Contains("Fibrinogen 2,5"), r);
        Check(Math.Abs(BloodGas.Inr(0.5) - 1.5) < 1e-9, "INR bei 50 %");
    }

    static void PositioningPhysics()
    {
        var flat = MockPhysiologyEngine.Positions["flach"];
        Check(Math.Abs(MockPhysiologyEngine.HydrostaticMmHgPerM - 78.0) < 0.1, "ρg in mmHg/m");
        Check(MockPhysiologyEngine.SiteHeight(0.66, "trunk", flat, 1.8) == 0 && MockPhysiologyEngine.SiteHeight(0.162, "legR", flat, 1.8) == 0, "flach nicht auf Herzhöhe");
        double arm = MockPhysiologyEngine.SiteHeight((0.630 + 0.485) / 2, "armL", MockPhysiologyEngine.Positions["arm_links_hoch"], 1.8);
        Check(arm > 0.4 && arm < 0.5, $"Unterarm senkrecht {arm:F2} m über dem Herzen");
        double leg = MockPhysiologyEngine.SiteHeight((0.285 + 0.039) / 2, "legR", MockPhysiologyEngine.Positions["beine_hoch"], 1.8);
        Check(leg > 0.4 && leg < 0.5, $"Unterschenkel bei 45° {leg:F2} m");
        double liver = MockPhysiologyEngine.SiteHeight(0.66, "trunk", MockPhysiologyEngine.Positions["oberkoerper_30"], 1.8);
        Check(liver < 0 && liver > -0.1, $"Leber bei Oberkörper 30° {liver:F3} m (unter dem Herzen)");

        Func<string, string, string, double, double, double> rate = (compartment, lesion, position, baseRate, seconds) =>
        {
            var e = new MockPhysiologyEngine(1); e.Initialize(new PatientProfile { weight_kg = 80, height_cm = 180 });
            if (position != null) e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Positioning, TargetCompartment = position });
            e.ApplyInjury(new InjuryEvent { InjuryId = "x", Effect = InjuryEffectType.Hemorrhage, Compartment = compartment, Severity = 1, BaseRate_mL_min = baseRate, Lesion = lesion });
            Advance(e, seconds);
            return e.InjuryBloodLoss_mL("x") / (seconds / 60);
        };
        // Venös am Oberschenkel: 15 cm über dem Herzen übersteigen den venösen Druck (7 mmHg) — Blutung steht
        double vFlat = rate("RightThigh", "venous", null, 20, 60), vUp = rate("RightThigh", "venous", "bein_rechts_hoch", 20, 60);
        Check(vFlat > 15 && vUp < 0.5, $"venös flach {vFlat:F1}, hoch {vUp:F1} mL/min");
        // Arteriell am Unterschenkel: Hochlagern senkt, stoppt aber nicht
        double aFlat = rate("Extremity", "partial", null, 120, 60), aUp = rate("Extremity", "partial", "bein_rechts_hoch", 120, 60);
        Check(aUp < 0.85 * aFlat && aUp > 0.5 * aFlat, $"arteriell flach {aFlat:F0}, hoch {aUp:F0} mL/min");
        // Arm hoch: Schnittverletzung deutlich weniger
        double armFlat = rate("LeftArm", "partial", null, 40, 60), armUp = rate("LeftArm", "partial", "arm_links_hoch", 40, 60);
        Check(armUp < 0.85 * armFlat, $"Arm flach {armFlat:F0}, hoch {armUp:F0} mL/min");
        // Beine hoch: Autotransfusion hebt den Blutdruck des hypovolämen Patienten, ohne das Blutvolumen zu ändern
        Func<string, VitalSigns> hypo = position =>
        {
            var e = new MockPhysiologyEngine(1); e.Initialize(new PatientProfile { weight_kg = 80, height_cm = 180, initialBloodLoss_mL = 1600 });
            if (position != null) e.ApplyIntervention(new InterventionEvent { Type = InterventionType.Positioning, TargetCompartment = position });
            return e.Current;
        };
        var vf = hypo(null); var vp = hypo("beine_hoch");
        Check(vp.SystolicBP_mmHg > vf.SystolicBP_mmHg && vp.BloodVolume_mL == vf.BloodVolume_mL && vp.BloodLossFraction == vf.BloodLossFraction, "Autotransfusion");
        foreach (var iv in Interventions.interventions.Where(x => x.type == "Positioning"))
            Check(MockPhysiologyEngine.Positions.ContainsKey(iv.target) && !iv.once, iv.id + ": unbekannte Lagerung oder einmalig");
    }

    static void SkinData()
    {
        var p = Load<SkinParams>("skin.json");
        var src = new HashSet<string>(p.sources.Select(x => x.id));
        foreach (var id in new[] { p.pallorSourceId, p.sweatSourceId, p.mottlingSourceId, p.cyanosisSourceId, p.extractionSourceId, p.reflectanceSourceId, p.wrapSourceId })
            Check(src.Contains(id), "Quelle fehlt: " + id);
        Func<double, double, double, VitalSigns> vs = (loss, spo2, hb) => new VitalSigns { BloodLossFraction = loss, SpO2_percent = spo2, Hb = hb };
        var normal = SkinPerfusion.Evaluate(p, vs(0, 98, 15));
        Check(normal.Pallor == 0 && normal.Sweat == 0 && normal.Mottling == 0 && normal.Cyanosis == 0, "gesund nicht unauffällig");
        var c2 = SkinPerfusion.Evaluate(p, vs(0.2, 98, 13));
        Check(c2.Pallor > 0 && c2.Sweat == 0, "Klasse II: blass, nicht schweißig");
        var c4 = SkinPerfusion.Evaluate(p, vs(0.45, 98, 9));
        Check(c4.Pallor == 1 && c4.Sweat == 1 && c4.Mottling > 0, "Klasse IV: blass, schweißig, marmoriert");
        // Zyanose: Desoxy-Hb im Kapillarbett; gesund ≈ 2 g/dL
        double d = SkinPerfusion.CapillaryDeoxyHb(15, 98, p.oxygenExtraction);
        Check(d > 1.5 && d < 3, $"Desoxy-Hb gesund {d:F1} g/dL");
        Check(SkinPerfusion.Evaluate(p, vs(0, 75, 15)).Cyanosis > 0, "keine Zyanose bei SpO2 75 % und Hb 15");
        Check(SkinPerfusion.Evaluate(p, vs(0, 75, 7)).Cyanosis == 0, "Zyanose trotz Anämie (Hb 7) bei SpO2 75 %");
        Check(SkinPerfusion.Evaluate(p, new VitalSigns { CardiacArrest = true, SpO2_percent = 98, Hb = 12 }).Pallor == 1, "Stillstand nicht blass");
    }

    static void CrashMarksData()
    {
        var r = Load<CrashMarkRules>("crash_marks.json");
        var src = new HashSet<string>(r.sources.Select(x => x.id));
        Check(src.Contains(r.bruiseSourceId) && src.Contains(r.lacerationSourceId), "Quellen");
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0]; int tc = skin.Info.submeshes[0] / 3; float scale = 1.75f / data.Header.modelHeight;
        var nrm = SkinMarks.VertexNormals(skin.Positions, skin.Indices, skin.Indices.Length / 3);
        var adj = SkinMarks.Adjacency(skin.Info.vertexCount, skin.Indices, tc);
        Func<string, float[]> centroid = name => { var m = data.Meshes.First(x => x.Info.name == name); var c = new float[3]; for (int i = 0; i < m.Positions.Length; i++) c[i % 3] += m.Positions[i] / (m.Positions.Length / 3); return c; };
        Func<string, float[]> joint = seg => data.Header.segments.First(x => x.name == seg).joint;
        var head = new ContactSummary { Segment = "Kopf", Region = "Kopf", Surface = "vehicle", Impulse_Ns = 60, PeakForce_N = 5000,
                                        ModelPoint = centroid("frontal bone"), ModelInside = new[] { 0f, centroid("frontal bone")[1], 0f } };
        var thigh = new ContactSummary { Segment = "Oberschenkel links", Region = "Oberschenkel links", Surface = "ground", Impulse_Ns = 30, PeakForce_N = 1500, MaxSlide_m_s = 4,
                                         ModelPoint = Add(centroid("left femur"), -0.06f, 0, 0), ModelInside = centroid("left femur") };
        var weak = new ContactSummary { Segment = "Unterarm rechts", Region = "Arm rechts", Surface = "vehicle", Impulse_Ns = 2, PeakForce_N = 300,
                                        ModelPoint = centroid("right radius"), ModelInside = joint("Unterarm rechts") };
        var marks = CrashMarks.Generate(r, new[] { head, thigh, weak }, 120, 80);
        Func<string, int> count = kind => marks.Count(x => x.Mark.kind == kind);
        Check(marks.Any(x => x.Mark.kind == "platzwunde" && x.Region == "Kopf"), "keine Platzwunde am Kopf bei 5 kN");
        Check(marks.Any(x => x.Mark.kind == "schuerfung" && x.Region == "Oberschenkel links"), "keine Schürfung beim Gleiten über die Straße");
        Check(!marks.Any(x => x.Region == "Arm rechts"), "Zeichen trotz Impuls unter der Schwelle");
        Check(marks.Count(x => x.Mark.id.StartsWith("crash_gurt")) == 2, "Gurtmarken fehlen");
        Check(!CrashMarks.Generate(r, new ContactSummary[0], 1, 1).Any(), "Gurtmarke unter der Schwelle");
        foreach (var cm in marks)
        {
            var p = SkinMarks.Select(data, cm.Mark, scale, tc, nrm, adj);
            Check(p != null && !p.HiddenByShorts && p.Triangles.Length > 0, cm.Mark.id + ": kein sichtbarer Hautort");
            if (!cm.Mark.id.StartsWith("crash_gurt")) Check(p.HitRegion == cm.Region, $"{cm.Mark.id}: Region {p.HitRegion} statt {cm.Region}");
        }
        Check(CrashMarks.FaceLabel(new float[] { 0, 0, 1 }) == "ventral" && CrashMarks.FaceLabel(new float[] { -1, 0, 0.2f }) == "links seitlich", "Seitenbezeichnung");
    }


    /// <summary>Gleiche Maske wie im Haut-Shader (Strecke in der Ebene, Fenster längs der Normale).</summary>
    static float StampCover(DamageStamp s, float[] p, float[] restN = null)
    {
        if (restN != null && restN[0] * s.Normal[0] + restN[1] * s.Normal[1] + restN[2] * s.Normal[2] < 0) return 0;   // wie der Shader
        float[] r = { p[0] - s.P0[0], p[1] - s.P0[1], p[2] - s.P0[2] };
        float[] n = s.Normal;
        float hn = r[0] * n[0] + r[1] * n[1] + r[2] * n[2];
        if (Math.Abs(hn) > s.Window) return 0;
        float[] rp = { r[0] - hn * n[0], r[1] - hn * n[1], r[2] - hn * n[2] };
        float[] sg = { s.P1[0] - s.P0[0], s.P1[1] - s.P0[1], s.P1[2] - s.P0[2] };
        float sn = sg[0] * n[0] + sg[1] * n[1] + sg[2] * n[2];
        float[] sp = { sg[0] - sn * n[0], sg[1] - sn * n[1], sg[2] - sn * n[2] };
        float l2 = sp[0] * sp[0] + sp[1] * sp[1] + sp[2] * sp[2];
        float t = l2 > 1e-10f ? Math.Max(0, Math.Min(1, (rp[0] * sp[0] + rp[1] * sp[1] + rp[2] * sp[2]) / l2)) : 0;
        float dx = rp[0] - t * sp[0], dy = rp[1] - t * sp[1], dz = rp[2] - t * sp[2];
        float u = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz) / s.HalfWidth;
        return u < 1 ? 1 - u : 0;
    }

    static void BodyVariantChecks()
    {
        var d = Load<BodyVariantsFile>("body_variants.json");
        var ids = new HashSet<string>(d.sources.Select(x => x.id));
        Func<string, bool> src = id => string.IsNullOrEmpty(id) || ids.Contains(id);
        Check(d.growth.All(x => src(x.sourceId)) && d.vitals.All(v => src(v.sourceId)) && d.bloodVolume.All(b => src(b.sourceId))
              && src(d.injuryScaling.thoraxDeflection.sourceId) && d.injuryScaling.headHic15.All(h => src(h.sourceId))
              && src(d.injuryScaling.femaleSevereInjuryOdds.sourceId) && d.hypotension.sourceIds.All(src), "jede Quellen-ID bekannt");
        // Altersstufen lückenlos
        var g = d.ageGroups;
        Check(g.Length == 4 && Enumerable.Range(1, g.Length - 1).All(i => g[i].ageMin == g[i - 1].ageMax + 1) && g.All(x => x.defaultAge >= x.ageMin && x.defaultAge <= x.ageMax), "Altersstufen lückenlos, Standardalter in der Stufe");
        Check(BodyVariants.Group(d, 6).id == "kind" && BodyVariants.Group(d, 11.5).id == "kind" && BodyVariants.Group(d, 12).id == "jugendlich"
              && BodyVariants.Group(d, 40).id == "erwachsen" && BodyVariants.Group(d, 65).id == "aelter" && BodyVariants.Group(d, 0.5).id == "kind", "Zuordnung zur Altersstufe");
        // Referenzmaße wachsen mit dem Alter, Mädchen/Frauen kleiner im Erwachsenenalter
        foreach (bool m in new[] { true, false })
        {
            double prevH = 0;
            foreach (int a in new[] { 1, 3, 6, 10, 14, 17 }) { var r = BodyVariants.Reference(d, a, m); Check(r.height_cm > prevH, $"Größe steigt ({(m ? "m" : "w")}, {a} J.)"); prevH = r.height_cm; }
        }
        Check(BodyVariants.Reference(d, 35, false).height_cm < BodyVariants.Reference(d, 35, true).height_cm - 10, "Frauen im Mittel > 10 cm kleiner");
        var r8 = BodyVariants.Reference(d, 8, true);
        Check(r8.height_cm > 116 && r8.height_cm < 138 && Math.Abs(r8.weight_kg - (20.5 + 31.2) / 2) < 0.01, $"Zwischenwert 8 J.: {r8.height_cm:0} cm, {r8.weight_kg:0.0} kg");
        foreach (var gp in d.growth) { double bmi = BodyComposition.Bmi(gp.weight_kg, gp.height_cm); Check(bmi > 13.5 && bmi < 28, $"BMI plausibel ({gp.age} J.): {bmi:0.0}"); }
        // Schätzgewicht nach APLS gegen Referenzgewicht (Formeln für 1–12 J.: innerhalb 25 %)
        foreach (int a in new[] { 1, 3, 6, 10 })
        {
            double ref_ = (BodyVariants.Reference(d, a, true).weight_kg + BodyVariants.Reference(d, a, false).weight_kg) / 2, est = BodyVariants.ApplsWeight_kg(a);
            Check(Math.Abs(est / ref_ - 1) < 0.25, $"APLS {a} J.: {est:0} kg gegen Median {ref_:0.0} kg");
        }
        Check(BodyVariants.ApplsWeight_kg(0.5) == 7 && BodyVariants.ApplsWeight_kg(4) == 16 && BodyVariants.ApplsWeight_kg(8) == 31, "APLS-Formeln");
        // Vitalnormen und Hypotonie
        Check(BodyVariants.Vitals(d, 1).hrMax == 190 && BodyVariants.Vitals(d, 8).rrMin == 18 && BodyVariants.Vitals(d, 40).hrMax == 100, "Normbereiche je Alter");
        Check(BodyVariants.HypotensionLimit_mmHg(0.01) == 60 && BodyVariants.HypotensionLimit_mmHg(0.5) == 70 && BodyVariants.HypotensionLimit_mmHg(5) == 80
              && BodyVariants.HypotensionLimit_mmHg(9.9) == 88 && BodyVariants.HypotensionLimit_mmHg(30) == 90 && BodyVariants.HypotensionLimit_mmHg(70) == 110, "Hypotonie-Grenzen PALS/ATLS und geriatrisch");
        // Blutvolumen
        Check(BodyVariants.BloodVolumePerKg(d, 3, true) == 75 && BodyVariants.BloodVolumePerKg(d, 30, false) == 65 && BodyVariants.BloodVolumePerKg(d, 0.5, true) == 80, "Blutvolumen je kg nach Alter");
        Check(Math.Abs(BodyVariants.BloodVolume_mL(d, 6, 20, 116, true) - 1500) < 1e-6, "6-jähriges Kind 20 kg: 1,5 L Blut");
        Check(Math.Abs(BodyVariants.BloodVolume_mL(d, 35, 70, 180, true) - BodyComposition.BloodVolume_mL(70, BodyComposition.Bmi(70, 180), true)) < 1e-9, "Erwachsene wie bisher (Lemmens)");
        // Profil
        var pk = BodyVariants.Profile(d, 6, false);
        Check(pk.sex == "female" && pk.age == 6 && pk.weight_kg > 15 && pk.weight_kg < 25 && pk.EstimatedBloodVolume_mL < 2000, $"Profil Mädchen 6 J.: {pk.height_cm} cm, {pk.weight_kg} kg");
        // Verletzungsgrenzen
        double t70 = BodyVariants.ThoraxToleranceFactor(d, 70, false), r70 = BodyVariants.ThoraxToleranceFactor(d, 70, true), t20 = BodyVariants.ThoraxToleranceFactor(d, 20, false);
        Check(Math.Abs(BodyVariants.AgeLineValue(d.injuryScaling.thoraxDeflection, 30) - 0.43) < 1e-9 && Math.Abs(BodyVariants.AgeLineValue(d.injuryScaling.ribFracture, 70) - 0.13) < 1e-9, "Kent/Patrie-Stützstellen");
        Check(t70 < 0.85 && r70 < 0.5 && t20 > 1 && BodyVariants.ThoraxToleranceFactor(d, 95, true) > 0, $"Thoraxtoleranz 70 J.: schwer ×{t70:0.00}, Rippe ×{r70:0.00}; 20 J. ×{t20:0.00}");
        Check(BodyVariants.HicLimit(d, 1) == 390 && BodyVariants.HicLimit(d, 2) == 390 && BodyVariants.HicLimit(d, 4) == 570 && BodyVariants.HicLimit(d, 30) == 700, "HIC15-Grenzen je Alter");
        double pw = BodyVariants.SexAdjustedRisk(d, 0.10, false, true);
        Check(Math.Abs(pw / (1 - pw) / (0.10 / 0.90) - 1.47) < 1e-9 && BodyVariants.SexAdjustedRisk(d, 0.10, true, true) == 0.10 && BodyVariants.SexAdjustedRisk(d, 0.10, false, false) == 0.10, $"Frau angegurtet: 10 % → {pw:P1}");
        Check(BodyVariants.ApplyOdds(0, 2) == 0 && BodyVariants.ApplyOdds(1, 2) == 1, "Odds an den Rändern");

        // Anpassung eines Falls aus dem Menü
        Func<PatientProfile> adult = () => new PatientProfile { sex = "male", age = 35, weight_kg = 80, height_cm = 180, initialBloodLoss_mL = 1200, betaBlocker = true };
        var same = adult(); BodyVariants.Apply(d, same, null, null, 0);
        Check(same.weight_kg == 80 && same.bleedRateScale == 0 && same.initialBloodLoss_mL == 1200, "ohne Vorgabe unverändert");
        var bmiOnly = adult(); BodyVariants.Apply(d, bmiOnly, "", "", 34);
        Check(bmiOnly.weight_kg == BodyComposition.WeightForBmi(34, 180) && bmiOnly.height_cm == 180, "nur Körperbau: Gewicht nach BMI wie bisher");
        double bv0 = adult().EstimatedBloodVolume_mL;
        var kid = adult(); BodyVariants.Apply(d, kid, "kind", "female", 0);
        Check(kid.age == 6 && kid.sex == "female" && kid.height_cm < 120 && kid.weight_kg < 25 && !kid.betaBlocker && kid.bloodVolumePerKg_mL == 75, $"Kind: {kid.age} J., {kid.height_cm} cm, {kid.weight_kg} kg");
        Check(Math.Abs(kid.bleedRateScale - kid.EstimatedBloodVolume_mL / bv0) < 1e-9 && kid.bleedRateScale < 0.35 && Math.Abs(kid.initialBloodLoss_mL - Math.Round(1200 * kid.bleedRateScale)) < 1e-9,
              $"Kind: Blutvolumen {kid.EstimatedBloodVolume_mL:0} mL, Blutung ×{kid.bleedRateScale:0.00}, präklinisch {kid.initialBloodLoss_mL} mL");
        var woman = adult(); BodyVariants.Apply(d, woman, null, "female", 0);
        Check(woman.age == 35 && woman.height_cm < 170 && woman.betaBlocker && woman.bleedRateScale < 1, "nur Geschlecht: Alter bleibt, Referenzmaße der Frau");
        var big = new PatientProfile { sex = "female", age = 30, weight_kg = 55, height_cm = 160, initialBloodLoss_mL = 500 };
        BodyVariants.Apply(d, big, "erwachsen", "male", 0);
        Check(big.bleedRateScale == 1 && big.initialBloodLoss_mL == 500, "größerer Patient: Blutung nicht stärker als im Fall");
        var fatKid = adult(); BodyVariants.Apply(d, fatKid, "kind", "male", 34);
        Check(Math.Abs(fatKid.weight_kg - Math.Round(BodyVariants.Reference(d, 6, true).weight_kg * 34 / 22, 1)) < 1e-9, "Kind mit Körperbau: Referenzgewicht × BMI/22");
        // Engine: gleiche Verletzung blutet beim Kind weniger mL, relativ ähnlich
        Func<PatientProfile, (double lost, double frac)> bleed = pp =>
        {
            var e = new MockPhysiologyEngine(0); e.Initialize(pp);
            e.ApplyInjury(new InjuryEvent { InjuryId = "t", Effect = InjuryEffectType.Hemorrhage, Compartment = "Abdomen", BaseRate_mL_min = 100, Severity = 0.5, Lesion = "parenchymal" });
            e.Advance(300);
            return (e.Current.BloodLossFraction * pp.EstimatedBloodVolume_mL, e.Current.BloodLossFraction);
        };
        var ka = adult(); ka.initialBloodLoss_mL = 0; var kk = adult(); kk.initialBloodLoss_mL = 0; BodyVariants.Apply(d, kk, "kind", "male", 0);
        var ra = bleed(ka); var rk = bleed(kk);
        Check(rk.lost < ra.lost * 0.5 && Math.Abs(rk.frac / ra.frac - 1) < 0.35, $"5 min Blutung: Erwachsener {ra.lost:0} mL ({ra.frac:P0}), Kind {rk.lost:0} mL ({rk.frac:P0})");
        // Altersphysiologie: Ausgangswerte, späte Hypotonie beim Kind, schwächere Tachykardie im Alter
        Func<PatientProfile, double, VitalSigns> at = (pp, frac) =>
        {
            pp.initialBloodLoss_mL = frac * pp.EstimatedBloodVolume_mL;
            var e = new MockPhysiologyEngine(0); e.Initialize(pp); return e.Current;
        };
        Func<string, PatientProfile> mk = gid => { var pp = adult(); pp.betaBlocker = false; pp.initialBloodLoss_mL = 0; BodyVariants.Apply(d, pp, gid, "male", 0); return pp; };
        var c0 = at(mk("kind"), 0); var c30 = at(mk("kind"), 0.30); var c50 = at(mk("kind"), 0.50);
        var a0 = at(mk("erwachsen"), 0); var a30 = at(mk("erwachsen"), 0.30);
        Check(Math.Abs(c0.HeartRate_bpm - 93) < 1 && Math.Abs(c0.SystolicBP_mmHg - 102) < 1 && Math.Abs(c0.RespirationRate_bpm - 21) < 1, $"Kind 6 J. in Ruhe: HF {c0.HeartRate_bpm:0}, RR {c0.SystolicBP_mmHg:0}, AF {c0.RespirationRate_bpm:0}");
        Check(Math.Abs(a0.HeartRate_bpm - 75) < 0.5 && Math.Abs(a0.SystolicBP_mmHg - 120) < 0.5, "Erwachsener unverändert");
        Check(c30.SystolicBP_mmHg > c0.SystolicBP_mmHg - 3 && c30.HeartRate_bpm > c0.HeartRate_bpm * 1.4 && a30.SystolicBP_mmHg < a0.SystolicBP_mmHg - 6,
              $"30 % Verlust: Kind RR {c30.SystolicBP_mmHg:0} (Ruhe {c0.SystolicBP_mmHg:0}), HF {c30.HeartRate_bpm:0}; Erwachsener RR {a30.SystolicBP_mmHg:0}");
        Check(c50.SystolicBP_mmHg < BodyVariants.HypotensionLimit_mmHg(6), $"50 % Verlust: Kind hypoton ({c50.SystolicBP_mmHg:0} mmHg)");
        var o0 = at(mk("aelter"), 0); var o30 = at(mk("aelter"), 0.30);
        Check(o30.HeartRate_bpm - o0.HeartRate_bpm < 0.75 * (a30.HeartRate_bpm - a0.HeartRate_bpm), $"Ältere: HF-Anstieg bei 30 % {o30.HeartRate_bpm - o0.HeartRate_bpm:0} gegen {a30.HeartRate_bpm - a0.HeartRate_bpm:0}");
        Check(BodyVariants.PediatricPressureLoss(0.30) == 0.15 && Math.Abs(BodyVariants.PediatricPressureLoss(0.45) - 0.40) < 1e-12 && BodyVariants.PediatricPressureLoss(0.6) == 0.6, "Umrechnung Verlust für den Blutdruck");
        // Falltext
        var tk = mk("kind"); tk.sex = "female";
        Check(BodyVariants.AdaptDescription("35-jähriger Motorradfahrer, mit ca. 70 km/h gegen eine Leitplanke.", true, tk, false) == "6-jährige Motorrad-Mitfahrerin, mit ca. 70 km/h gegen eine Leitplanke.", "Text: Kind auf dem Motorrad");
        var tm = adult(); tm.betaBlocker = false;
        Check(BodyVariants.AdaptDescription("76-jährige Fußgängerin, von einem PKW erfasst. Dauermedikation laut Angehörigen: Betablocker. Wach.", false, tm, true) == "35-jähriger Fußgänger, von einem PKW erfasst. Wach.", "Text: Mann statt Frau, Betablocker-Satz entfällt");
        Check(BodyVariants.AdaptDescription("45-jähriger PKW-Fahrer, frontal. Nimmt Betablocker.", true, tm, true) == "35-jähriger PKW-Fahrer, frontal.", "Text: Betablocker im letzten Satz");
        Check(BodyVariants.AdaptDescription("Unfall ohne Altersangabe.", true, tm, false) == "Unfall ohne Altersangabe.", "Text ohne Altersangabe bleibt");
        // Risikokurven der Unfall-Sandbox an die Person angepasst
        var riskDb = Load<InjuryRiskDatabaseFile>("injury_risk.json");
        var meas = new List<CrashMeasurement> { new CrashMeasurement { metric = "HIC15", value = 500 }, new CrashMeasurement { metric = "Thorax.D", value = 40 }, new CrashMeasurement { metric = "Becken.F", value = 4000 } };
        Func<CrashSetup, Dictionary<string, double>> rp = st => { var rr = InjuryRisk.Evaluate(riskDb, meas); InjuryRisk.AdjustForPerson(rr, st); return rr.ToDictionary(x => x.Metric.id, x => x.Probability); };
        var plain = rp(new CrashSetup { Age = 35, Male = true });
        var man = rp(new CrashSetup { Age = 35, Male = true, Belted = true, Variants = d });
        var old = rp(new CrashSetup { Age = 78, Male = true, Belted = true, Variants = d });
        var tod = rp(new CrashSetup { Age = 1, Male = true, Variants = d });
        var c6 = rp(new CrashSetup { Age = 6, Male = true, Variants = d });
        var fem = rp(new CrashSetup { Age = 35, Male = false, Belted = true, Variants = d });
        var femU = rp(new CrashSetup { Age = 35, Male = false, Belted = false, Variants = d });
        Check(plain.Keys.All(k => Math.Abs(plain[k] - man[k]) < 1e-12), "Mann 35 J.: Kurven unverändert");
        Check(old["Thorax.D"] > man["Thorax.D"] * 1.3 && Math.Abs(old["HIC15"] - man["HIC15"]) < 1e-12, $"78 J.: Thorax {man["Thorax.D"]:P0} → {old["Thorax.D"]:P0}");
        Check(tod["HIC15"] > man["HIC15"] * 1.5 && Math.Abs(c6["HIC15"] - man["HIC15"]) < 1e-12, $"Kleinkind: HIC 500 → {tod["HIC15"]:P0} (Erwachsener {man["HIC15"]:P0})");
        Check(Math.Abs(c6["Thorax.D"] - man["Thorax.D"] * d.injuryScaling.childThorax.ribFractureFactor) < 1e-9, "Kind: Thoraxrisiko × Faktor elastischer Brustkorb");
        Check(fem["Becken.F"] > man["Becken.F"] && Math.Abs(femU["Becken.F"] - man["Becken.F"]) < 1e-12, $"Frau angegurtet: Becken {man["Becken.F"]:P1} → {fem["Becken.F"]:P1}, nicht angegurtet unverändert");
        var ck = new PatientProfile { sex = "female", age = 6, weight_kg = 20, height_cm = 115, initialBloodLoss_mL = 900 };
        BodyVariants.ApplyForAge(d, ck);
        Check(ck.bloodVolumePerKg_mL == 75 && ck.bleedRateScale > 0.2 && ck.bleedRateScale < 0.35 && ck.initialBloodLoss_mL < 300 && ck.vitalHrScale > 1 && ck.weight_kg == 20,
              $"Crash-Patient Kind: Blutung ×{ck.bleedRateScale:0.00}, präklinisch {ck.initialBloodLoss_mL} mL");
        var ca = new PatientProfile { sex = "male", age = 40, weight_kg = 85, height_cm = 182, initialBloodLoss_mL = 900 };
        BodyVariants.ApplyForAge(d, ca);
        Check(ca.bleedRateScale == 0 && ca.initialBloodLoss_mL == 900 && ca.vitalHrScale == 0, "Crash-Patient Erwachsener: unverändert");
        // Alarmgrenzen
        var la = BodyVariants.AlarmLimitsFor(d, 35); var lo = BodyVariants.AlarmLimitsFor(d, 78); var l6 = BodyVariants.AlarmLimitsFor(d, 6); var l1 = BodyVariants.AlarmLimitsFor(d, 1);
        Check(la.HrHigh == 120 && la.SysLow == 90 && la.RrHigh == 30, "Erwachsene: Voreinstellung");
        Check(lo.SysLow == 110 && lo.SysExtremeLow == 90 && lo.HrHigh == 120, "Ältere: systolisch 110/90");
        Check(l6.SysLow == 82 && l6.HrHigh == 168 && l6.RrHigh == 45 && l6.RrLow == 12 && l6.MapLow < 65, $"Kind 6 J.: HF {l6.HrLow}–{l6.HrHigh}, AF {l6.RrLow}–{l6.RrHigh}, sys < {l6.SysLow}, MAD < {l6.MapLow}");
        Check(l1.HrHigh > l6.HrHigh && l1.SysLow == 72, $"Kleinkind 1 J.: HF bis {l1.HrHigh}, sys < {l1.SysLow}");
    }

    static void SkinDamageChecks()
    {
        var r = Load<CrashMarkRules>("crash_marks.json");
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0]; float scale = 1.75f / data.Header.modelHeight;
        var nrm = SkinMarks.VertexNormals(skin.Positions, skin.Indices, skin.Indices.Length / 3);
        Func<string, float[]> centroid = name => { var m = data.Meshes.First(x => x.Info.name == name); var c = new float[3]; for (int i = 0; i < m.Positions.Length; i++) c[i % 3] += m.Positions[i] / (m.Positions.Length / 3); return c; };
        var femur = centroid("left femur");
        var thighFront = new ContactSummary { Segment = "Oberschenkel links", Region = "Oberschenkel links", Surface = "vehicle", Impulse_Ns = 40, PeakForce_N = 2500, Time_s = 0.031,
                                              ModelPoint = Add(femur, 0, 0, 0.08f), ModelInside = femur };
        var thighSlide = new ContactSummary { Segment = "Oberschenkel rechts", Region = "Oberschenkel rechts", Surface = "ground", Impulse_Ns = 30, PeakForce_N = 1500, MaxSlide_m_s = 5,
                                              SlideDistance_m = 0.18, SlideDir = new float[] { 0, -1, 0 }, Time_s = 0.4,
                                              ModelPoint = Add(centroid("right femur"), 0.08f, 0, 0), ModelInside = centroid("right femur") };
        var bat = new ContactSummary { Segment = "Unterarm rechts", Region = "Arm rechts", Surface = "object:baseballschlaeger", Impulse_Ns = 25, PeakForce_N = 3000,
                                       ModelPoint = Add(centroid("right radius"), 0, 0, 0.05f), ModelInside = centroid("right radius") };
        var stamps = SkinDamage.FromCrash(data, r, new[] { thighFront, thighSlide, bat }, 120, 80, scale);
        Func<DamageKind, IEnumerable<DamageStamp>> of = k => stamps.Where(s => s.Kind == k);

        Check(of(DamageKind.Contusion).Any(s => s.Segment == "Oberschenkel links" && Math.Abs(s.Time_s - 0.031f) < 1e-6), "Prellung am Oberschenkel fehlt (oder Zeit)");
        // Schürfspur: Länge ≈ Gleitweg, entlang der Gleitrichtung
        var abr = of(DamageKind.Abrasion).Where(s => s.Segment == "Oberschenkel rechts").ToList();
        Check(abr.Count >= 2, $"Schürfspur nicht geteilt ({abr.Count} Stücke)");
        float abrLen = abr.Sum(s => (float)Math.Sqrt(Enumerable.Range(0, 3).Sum(i => (s.P1[i] - s.P0[i]) * (s.P1[i] - s.P0[i])))) * scale;
        Check(abrLen > 0.12 && abrLen < 0.24, $"Schürfspur {abrLen * 100:0} cm statt ≈ 18 cm");
        Check(abr.All(s => Math.Abs(s.Slide[1]) > 0.8f), "Schürfspur nicht in Gleitrichtung");
        // Doppelstriemen quer über den Unterarm
        Check(of(DamageKind.Tramline).Any(s => s.Segment == "Unterarm rechts"), "Doppelstriemen beim Schlägerkontakt fehlen");
        // Gurt: linke Schulter → rechter Rippenbogen, mehrere Stücke, 48 mm breit
        var belt = of(DamageKind.Belt).ToList();
        Check(belt.Count >= 6, $"Gurtbänder zu wenige Stücke ({belt.Count})");
        var shoulder = belt.Where(s => Math.Abs(s.Seed - 11.3f) < 5).ToList();
        Check(shoulder.Count > 0 && shoulder.First().P0[0] < 0 && shoulder.Last().P1[0] > 0 && shoulder.First().P0[1] > shoulder.Last().P1[1],
              "Schultergurt nicht von links oben nach rechts unten");
        Check(belt.All(s => Math.Abs(s.HalfWidth * scale - 0.024f) < 1e-4), "Gurtbreite");

        // Alle Formpunkte liegen auf der Haut (nächster Hautvertex < 1,5 cm)
        var pos = skin.Positions; int nv = skin.Info.vertexCount;
        Func<float[], float> nearest = q => { float b = float.MaxValue; for (int v = 0; v < nv; v++) { float dx = pos[3 * v] - q[0], dy = pos[3 * v + 1] - q[1], dz = pos[3 * v + 2] - q[2]; b = Math.Min(b, dx * dx + dy * dy + dz * dz); } return (float)Math.Sqrt(b) * scale; };
        foreach (var s in stamps) Check(nearest(s.P0) < 0.015f && nearest(s.P1) < 0.015f, $"{s.Kind} {s.Segment}: Form nicht auf der Haut ({nearest(s.P0) * 100:0.0} cm)");

        // Keine Gegenseite: jede gefärbte Hautstelle schaut in Richtung der Form (Fenster und Blickrichtung wie im Shader;
        // seit dem feineren Hautnetz liegen am Oberschenkel einzelne Ecken der Innenseite im Fenster, die der Shader ausblendet)
        foreach (var s in stamps)
        {
            int covered = 0, wrong = 0;
            for (int v = 0; v < nv; v++)
            {
                if (StampCover(s, new[] { pos[3 * v], pos[3 * v + 1], pos[3 * v + 2] }, new[] { nrm[3 * v], nrm[3 * v + 1], nrm[3 * v + 2] }) <= 0) continue;
                covered++;
                if (nrm[3 * v] * s.Normal[0] + nrm[3 * v + 1] * s.Normal[1] + nrm[3 * v + 2] * s.Normal[2] < -0.2f) wrong++;
            }
            Check(covered > 0, $"{s.Kind} {s.Segment}: färbt keine Haut");
            Check(wrong == 0, $"{s.Kind} {s.Segment}: färbt {wrong} Stellen der Gegenseite");
        }
        // Schläger längs des Oberschenkels: Striemen längs, nicht quer
        var along = new ContactSummary { Segment = "Oberschenkel links", Region = "Oberschenkel links", Surface = "object:baseballschlaeger", Impulse_Ns = 25, PeakForce_N = 3000,
                                         ModelPoint = Add(femur, 0, 0, 0.08f), ModelInside = femur, PartnerAxis = new float[] { 0, -1, 0.1f } };
        var tl = SkinDamage.FromCrash(data, r, new[] { along }, 0, 0, scale).Where(s => s.Kind == DamageKind.Tramline).ToList();
        Check(tl.Count > 0 && tl.All(s => { float dy = Math.Abs(s.P1[1] - s.P0[1]), dx = Math.Abs(s.P1[0] - s.P0[0]); return dy > 2 * dx; }), "Doppelstriemen nicht in Richtung des Schlägers");
        // Zeichen der Verletzungsdatenbank (Prellmarke, Hämatom, Schürfung) als Formen: auf der Haut, keine Gegenseite
        var vis = Load<InjuryVisualsFile>("injury_visuals.json");
        int tc = skin.Info.submeshes[0] / 3; var adj = SkinMarks.Adjacency(skin.Info.vertexCount, skin.Indices, tc);
        int dbStamps = 0;
        foreach (var mk in vis.marks.Where(SkinDamage.ShaderKind))
        {
            var p = SkinMarks.Select(data, mk, scale, tc, nrm, adj);
            if (p == null || p.HiddenByShorts) continue;
            var st = SkinDamage.FromPatch(data, mk, p, scale);
            Check(st != null, mk.id + ": keine Form");
            if (st == null) continue;
            dbStamps++;
            int wrong = 0, cov = 0;
            for (int v = 0; v < nv; v++)
            {
                if (StampCover(st, new[] { pos[3 * v], pos[3 * v + 1], pos[3 * v + 2] }, new[] { nrm[3 * v], nrm[3 * v + 1], nrm[3 * v + 2] }) <= 0) continue;
                cov++;
                if (nrm[3 * v] * st.Normal[0] + nrm[3 * v + 1] * st.Normal[1] + nrm[3 * v + 2] * st.Normal[2] < -0.2f) wrong++;
            }
            Check(cov > 0 && wrong == 0, $"{mk.id}: Form färbt {cov} Stellen, davon {wrong} auf der Gegenseite");
        }
        Check(dbStamps >= 3, $"nur {dbStamps} Zeichen der Datenbank als Formen");
        var packed = SkinDamage.Pack(stamps);
        Check(packed.Length == SkinDamage.MaxStamps * SkinDamage.Float4PerStamp * 4 && packed[0 * 20 + 3] == (float)stamps[0].Kind, "Packen");
        Check(SkinDamage.BruiseAge(0) == 0 && SkinDamage.BruiseAge(30) < SkinDamage.BruiseAge(120) && SkinDamage.BruiseAge(600) < 1, "Farbalter");
        // Schwellung: Kugel ohne Fenster, Frakturhämatom nur bei Frakturen, vorrangig behalten
        var swellMark = new SkinMark { id = "femur_schwellung", injuryId = "femur_schaft_rechts", radius_m = 0.28f };
        var sw = SkinDamage.Swelling(swellMark, new SkinPatch { HitPoint = femur, HitRegion = "Oberschenkel" }, scale, SkinDamage.DeepBruiseFor(swellMark));
        Check(sw.Kind == DamageKind.Swelling && sw.Normal.All(x => x == 0) && Math.Abs(sw.HalfWidth * scale - 0.238f) < 1e-3 && sw.Depth > 0, "Schwellung: Kugel um den Hautort, Frakturhämatom");
        Check(SkinDamage.DeepBruiseFor(new SkinMark { injuryId = "leberlazeration" }) == 0, "Bauchdistension ohne Frakturhämatom");
        var many = Enumerable.Range(0, 80).Select(k => new DamageStamp { Kind = DamageKind.Contusion, Intensity = 1, P0 = femur, Normal = new float[] { 0, 0, 1 } }).ToList(); many.Add(sw);
        Check(SkinDamage.Limit(many).Contains(sw), "Schwellung wird bei vielen Formen behalten");
        var pk = SkinDamage.Pack(new List<DamageStamp> { sw });
        Check(pk[3] == 4 && pk[8] == 0 && pk[9] == 0 && pk[10] == 0 && pk[17] > 0, "Packen: Art 4, Normale null, Tiefe = Frakturhämatom");
    }


    static void BoneFractureChecks()
    {
        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        float scale = 1.75f / data.Header.modelHeight;
        foreach (var spec in NotfallSIM.Crash.FractureSpecs.All)
        {
            var seg = data.Header.segments.First(x => x.name == spec.Segment);
            var ax = new[] { seg.end[0] - seg.joint[0], seg.end[1] - seg.joint[1], seg.end[2] - seg.joint[2] };
            float len = (float)Math.Sqrt(ax[0] * ax[0] + ax[1] * ax[1] + ax[2] * ax[2]);
            var dir = new[] { ax[0] / len, ax[1] / len, ax[2] / len };
            var pivot = new[] { seg.joint[0] + ax[0] * spec.Fraction, seg.joint[1] + ax[1] * spec.Fraction, seg.joint[2] + ax[2] * spec.Fraction };
            var side = new float[] { 1, 0, 0 };
            Check(spec.Bones != null && spec.Bones.Length > 0, spec.InjuryId + ": Knochen fehlen");
            foreach (var name in spec.Bones)
            {
                var m = data.Meshes.FirstOrDefault(x => x.Info.name == name);
                Check(m != null, spec.InjuryId + ": Netz " + name + " fehlt");
                if (m == null) continue;
                var whole = new BonePiece { Positions = m.Positions, Indices = m.Indices };
                bool closed = BoneFracture.BoundaryLoops(m.Indices).Count == 0;
                var parts = BoneFracture.Split(m.Positions, m.Indices, pivot, dir, side, spec.Pattern, scale, 1);
                foreach (var pl in new[] { Tuple.Create(parts.Item1, "proximal"), Tuple.Create(parts.Item2, "distal") })
                {
                    var piece = pl.Item1; var label = pl.Item2;
                    Check(piece.Indices.Length > 30, $"{name} {label}: zu klein");
                    if (closed) Check(BoneFracture.BoundaryLoops(piece.Indices).Count == 0, $"{name} {label}: Bruchende offen");
                    Check(piece.CapTriangles > 0, $"{name} {label}: keine Bruchfläche");
                }
                // distales Stück liegt jenseits der Bruchstelle
                Func<BonePiece, float> meanAlong = b => { double sum = 0; int nv = b.VertexCount; for (int v = 0; v < nv; v++) sum += (b.Positions[3 * v] - pivot[0]) * dir[0] + (b.Positions[3 * v + 1] - pivot[1]) * dir[1] + (b.Positions[3 * v + 2] - pivot[2]) * dir[2]; return (float)(sum / nv); };
                Check(meanAlong(parts.Item2) > 0 && meanAlong(parts.Item1) < 0, $"{name}: Stücke auf der falschen Seite");
                if (closed)
                {
                    double v0 = BoneFracture.Volume(whole), v1 = BoneFracture.Volume(parts.Item1) + BoneFracture.Volume(parts.Item2);
                    Check(v0 > 0 && Math.Abs(v1 - v0) < 0.1 * v0, $"{name}: Volumen {v1 * 1e6:0} statt {v0 * 1e6:0} cm³");
                }
                if (spec.Open && name.Contains("tibia"))
                {
                    var end = BoneFracture.EndPiece(parts.Item1, pivot, dir, 0.05f / scale, false);
                    Check(end.Indices.Length > 30, "offene Fraktur: Knochenende fehlt");
                }
                Console.WriteLine($"        {name} ({spec.Pattern}): {(closed ? "geschlossen" : "offen")}, proximal {parts.Item1.VertexCount} / distal {parts.Item2.VertexCount} Ecken, Bruchflächen {parts.Item1.CapTriangles}/{parts.Item2.CapTriangles} Dreiecke");
            }
        }
    }

    static float[] Add(float[] a, float x, float y, float z) => new[] { a[0] + x, a[1] + y, a[2] + z };

    static void InjuryVisualsData()
    {
        var f = Load<InjuryVisualsFile>("injury_visuals.json");
        var inj = Injuries.injuries.ToDictionary(x => x.id);
        var src = new HashSet<string>(f.sources.Select(x => x.id));
        foreach (var k in f.kinds)
        {
            Check(string.IsNullOrEmpty(k.sourceId) || src.Contains(k.sourceId), k.id + ": Quelle " + k.sourceId);
            Check(k.colorCenter.Length == 3 && k.colorEdge.Length == 3 && k.opacity > 0 && k.opacity <= 1, k.id + ": Farbe");
        }
        foreach (var id in new[] { "schnitt", "riss_quetschwunde", "schuerfung", "stichwunde", "prellmarke", "haematom", "platzwunde", "offene_fraktur", "amputation" })
            Check(f.kinds.Any(k => k.id == id), "Art fehlt: " + id);
        var bp = f.bloodPool;
        foreach (var id in new[] { bp.surfaceTensionSourceId, bp.densitySourceId, bp.formulaSourceId, f.spurt.sourceId, f.drying.sourceId }) Check(src.Contains(id), "Quelle fehlt: " + id);
        foreach (var k in f.kinds) Check(k.depth >= 0 && k.depth <= 1, k.id + ": Tiefe");
        foreach (var id in new[] { "schnitt", "stichwunde", "riss_quetschwunde", "offene_fraktur" }) Check(f.kinds.First(k => k.id == id).depth > 0, id + ": ohne Tiefe");
        Check(SkinMarks.Dryness(f.drying, 0) == 0 && SkinMarks.Dryness(f.drying, f.drying.wetToDry_min * 60) == 1, "Eintrocknung");

        var data = AnatomyFile.Read(File.ReadAllBytes(Path.Combine(DataRoot, "anatomy", "body.bin")), json =>
        {
            var ser = new DataContractJsonSerializer(typeof(AnatomyHeader));
            using (var st = new MemoryStream(Encoding.UTF8.GetBytes(json))) return (AnatomyHeader)ser.ReadObject(st);
        });
        var skin = data.Meshes[0];
        int tc = skin.Info.submeshes[0] / 3, n = skin.Info.vertexCount;
        float scale = 1.75f / data.Header.modelHeight;
        var nrm = SkinMarks.VertexNormals(skin.Positions, skin.Indices, skin.Indices.Length / 3);
        var area = SkinMarks.VertexAreas(skin.Positions, skin.Indices, skin.Indices.Length / 3);
        var adj = SkinMarks.Adjacency(n, skin.Indices, tc);
        foreach (var m in f.marks)
        {
            Check(inj.ContainsKey(m.injuryId), m.id + ": unbekannte Verletzung " + m.injuryId);
            var def = inj[m.injuryId];
            var texts = (def.clinicalFindings ?? new string[0]).Concat((def.dynamicFindings ?? new DynamicFinding[0]).Select(x => x.text));
            Check(texts.Contains(m.finding), m.id + ": Befund nicht in der Verletzung: " + m.finding);
            bool swelling = m.swellingFromLoss || m.swelling_mL > 0;
            Check(f.kinds.Any(k => k.id == m.kind) || (m.kind == "" && swelling), m.id + ": Art " + m.kind);
            if (m.amputation) continue;
            var p = SkinMarks.Select(data, m, scale, tc, nrm, adj);
            Check(p != null && !p.HiddenByShorts, m.id + ": kein sichtbarer Hautort");
            Check(p.HitRegion == (string.IsNullOrEmpty(m.region) ? def.region : m.region), $"{m.id}: Region {p.HitRegion} statt {def.region}");
            if (m.kind != "") Check(p.Triangles.Length >= 3 * 20, $"{m.id}: zu wenige Dreiecke ({p.Triangles.Length / 3})");
            if (swelling)
            {
                var d = SkinMarks.SwellingDeltas(p, nrm, area, n, 500, scale);
                Check(Math.Abs(SkinMarks.DisplacedVolume_mL(d, nrm, area, scale) - 500) < 1, m.id + ": Schwellungsvolumen");
            }
            if (m.swellingFromLoss) Check(def.effects.Any(e => e.maxTotalLoss_mL > 0), m.id + ": Schwellung aus Verlust ohne Blutung");
            if (m.bleeding) Check(def.effects.Any(e => e.effectType == "Hemorrhage"), m.id + ": äußere Blutung ohne Blutverlust");
        }

        // Wachstum mit dem Blutverlust und Bedingung
        // Hämatom: erst ab der Schwelle, Radius wächst mit √Volumen (Fläche = Volumen / Schichtdicke); Diffusion vernachlässigbar
        var hem = f.marks.First(x => x.subcutaneousShare > 0);
        Func<double, ExamContext> ctx = lost => new ExamContext { Time_s = 100, Lost_mL = _ => lost, Level = _ => 0, Events = new List<LogEntry>() };
        Check(SkinMarks.Amount(hem, ctx(hem.when.minLost_mL - 1)) == 0, "Hämatom vor der Schwelle sichtbar");
        double a1 = SkinMarks.Amount(hem, ctx(hem.when.minLost_mL + 100)), a4 = SkinMarks.Amount(hem, ctx(hem.when.minLost_mL + 400));
        Check(a4 < 1 && Math.Abs(a4 / a1 - 2) < 1e-6, $"Hämatomradius nicht ∝ √Volumen ({a1:F3}, {a4:F3})");
        Check(SkinMarks.DiffusionLength_m(f.hematoma.hbDiffusivity_m2_s, 3600) < 1e-4, "Diffusion in einer Stunde nicht vernachlässigbar");
        Check(src.Contains(f.hematoma.sourceId), "Quelle Hämatom");
        var bruise = f.kinds.First(k => k.id == "prellmarke");
        Check(SkinMarks.ColorAge(bruise, 0) == 0 && SkinMarks.ColorAge(bruise, bruise.ageTime_min * 60) == 1, "Farbalter");

        // Schmale Zeichen werden unterteilt (Stich: wenige mm)
        var stab = new SkinMark { id = "t", anchor = new MarkAnchor { meshes = new[] { "left rectus abdominis" }, offset = new float[] { -0.02f, 0f, 0 }, direction = new float[] { 0, 0, 1 } },
                                  segments = new[] { "Abdomen" }, radius_m = 0.007f, stretch = 2.5f, stretchAxis = new float[] { 1, 0.2f, 0 } };
        var sp = SkinMarks.Select(data, stab, scale, tc, nrm, adj);
        Check(sp.Subdivisions >= 2 && sp.RFalloff.Count(x => x > 0.3f) >= 6, $"Stich zu grob ({sp.RFalloff.Count(x => x > 0.3f)} Vertices)");
        for (int i = 0; i < sp.W.Length; i += 3) Check(Math.Abs(sp.W[i] + sp.W[i + 1] + sp.W[i + 2] - 1) < 1e-4, "Mischgewichte ≠ 1");

        // Amputation Unterschenkel rechts: Haut distal weg, Stumpf zeigt nach distal, Fuß ausgeblendet, Oberschenkel nicht
        var amp = new SkinMark { id = "amp", anchor = new MarkAnchor { meshes = new[] { "right tibia" }, offset = new float[] { 0, -0.06f, 0 }, direction = new float[] { 0, -1, 0 } },
                                 segments = new[] { "Unterschenkel rechts" }, amputation = true };
        var a = SkinMarks.Amputate(data, amp, scale, tc);
        Check(a.RemovedTriangles > 500 && a.BoundaryEdges > 10, $"Amputation: {a.RemovedTriangles} entfernt, {a.BoundaryEdges} Randkanten");
        double ny = 0;
        for (int t = 0; t < a.CapTriangles.Length; t += 3)
        {
            int i = a.CapTriangles[t], j = a.CapTriangles[t + 1], k = a.CapTriangles[t + 2];
            Func<int, int, float> P = (v, c) => a.CapPositions[3 * v + c];
            float ux = P(j, 0) - P(i, 0), uy = P(j, 1) - P(i, 1), uz = P(j, 2) - P(i, 2), vx = P(k, 0) - P(i, 0), vy = P(k, 1) - P(i, 1), vz = P(k, 2) - P(i, 2);
            ny += uz * vx - ux * vz; // y-Komponente des Kreuzprodukts
        }
        Check(ny < 0, "Stumpf zeigt nicht nach distal");
        var segs = SkinMarks.AmputationSegments(data, amp.segments);
        Check(segs.Contains(data.SegmentIndex("Fuß rechts")) && !segs.Contains(data.SegmentIndex("Fuß links")), "Amputation umfasst den Fuß derselben Seite");
        Func<string, bool> hidden = name => SkinMarks.IsDistal(data.Meshes.First(x => x.Info.name == name), a, segs);
        Check(hidden("right talus") || hidden("right calcaneus"), "Fußknochen nicht ausgeblendet");
        Check(!hidden("right femur") && !hidden("left tibia"), "falsche Teile ausgeblendet");
        // Auflagen enden an der Amputationskante
        var removedV = SkinMarks.RemovedVertices(skin.Indices, tc, a.KeptTriangles);
        var smear = new SkinMark { id = "s", kind = "blutspur", anchor = new MarkAnchor { meshes = new[] { "right tibia" }, offset = new float[] { 0, -0.05f, 0 }, direction = new float[] { 0, 0, 1 } },
                                   segments = new[] { "Unterschenkel rechts" }, radius_m = 0.08f, wrap = true };
        var sm = SkinMarks.Select(data, smear, scale, tc, nrm, adj);
        int before = sm.Triangles.Length;
        SkinMarks.DropRemoved(sm, removedV);
        Check(sm.Triangles.Length < before && sm.Triangles.Length > 0, $"Auflage an der Amputation nicht gekürzt ({before / 3} → {sm.Triangles.Length / 3})");
        // Jede äußere Blutung hat ein Zeichen mit Blutstrahl
        foreach (var d in Injuries.injuries.Where(x => x.effects.Any(e => e.effectType == "Hemorrhage" && (e.compartment == "Extremity" || e.compartment == "LeftArm"))))
            Check(f.marks.Any(m => m.injuryId == d.id && m.bleeding), d.id + ": äußere Blutung ohne sichtbare Blutung");

        // Rinnsale: jeder Schritt abwärts, Ende an nach unten zeigender Haut oder in einer Mulde, Band zur Haut ausgerichtet
        Func<int, float[]> down = _ => new float[] { 0, 0, -1 };   // Rückenlage: Schwerkraft nach dorsal
        foreach (var m in f.marks.Where(x => x.rivulets > 0))
        {
            var pm = SkinMarks.Select(data, m, scale, tc, nrm, adj);
            var riv = BloodFlow.Trace(skin.Positions, nrm, adj, skin.Indices[3 * pm.HitTriangle], down, (float)(f.rivulets.maxLength_m / scale), 1, null);
            Check(riv.Path.Length >= 3, m.id + ": Rinnsal zu kurz");
            for (int i = 1; i < riv.Path.Length; i++)
            {
                int a0 = riv.Path[i - 1], b0 = riv.Path[i];
                float dz = skin.Positions[3 * b0 + 2] - skin.Positions[3 * a0 + 2];
                Check(dz < 0, m.id + ": Rinnsal läuft bergauf");
            }
            Check(riv.EdgeSlope.Length == riv.Path.Length - 1 && riv.EdgeSlope.All(x => x > 0) && Math.Abs(riv.EdgeEnd.Last() - 1) < 1e-5, m.id + ": Gefälle entlang des Pfads");
            BloodFlow.BuildStrip(riv, skin.Positions, nrm, 0.01f);
            for (int t = 0; t < riv.Triangles.Length; t += 3)
            {
                int i0 = riv.Triangles[t], i1 = riv.Triangles[t + 1], i2 = riv.Triangles[t + 2];
                Func<int, int, float> P = (v, c) => riv.Pos[3 * v + c];
                float ux = P(i1, 0) - P(i0, 0), uy = P(i1, 1) - P(i0, 1), uz = P(i1, 2) - P(i0, 2), vx = P(i2, 0) - P(i0, 0), vy = P(i2, 1) - P(i0, 1), vz = P(i2, 2) - P(i0, 2);
                float nx = uy * vz - uz * vy, ny2 = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                Check(nx * riv.Nrm[3 * i0] + ny2 * riv.Nrm[3 * i0 + 1] + nz * riv.Nrm[3 * i0 + 2] >= 0, m.id + ": Rinnsal falsch ausgerichtet");
            }
        }
        // Bein 45° hoch (Unity: Euler(−45,0,0) am Oberschenkel): Schwerkraft im Beinsystem (0, sin45, −cos45) — Blut läuft zum Knie
        {
            var us = f.marks.First(x => x.id == "us_offene_fraktur");
            var pu = SkinMarks.Select(data, us, scale, tc, nrm, adj);
            int legR = data.SegmentIndex("Oberschenkel rechts"), shinR = data.SegmentIndex("Unterschenkel rechts");
            float sq = (float)Math.Sqrt(0.5);
            Func<int, float[]> raised = v => { int sg = SkinMarks.DominantSegment(skin.Bones, skin.Weight0, v); return sg == legR || sg == shinR ? new[] { 0, sq, -sq } : new float[] { 0, 0, -1 }; };
            int start = skin.Indices[3 * pu.HitTriangle];
            var rv = BloodFlow.Trace(skin.Positions, nrm, adj, start, raised, (float)(f.rivulets.maxLength_m / scale), 1, null);
            int end = rv.Path.Last();
            Check(skin.Positions[3 * end + 1] - skin.Positions[3 * start + 1] > 0.03f, "hochgelagertes Bein: Blut läuft nicht Richtung Knie");
        }
        Check(BloodFlow.Width_mm(f.rivulets, 0) == f.rivulets.widthMin_mm && BloodFlow.Width_mm(f.rivulets, 1e6) == f.rivulets.widthMax_mm, "Rinnsalbreite");
        // Rieselfilm: schneller bei mehr Gefälle und mehr Fluss, steht auf ebener Haut; Viskosität im gemessenen Bereich
        var rp = f.rivulets; double e0 = SkinMarks.PoolThickness_m(f.bloodPool), hh;
        Check(src.Contains(rp.viscositySourceId), "Quelle Viskosität");
        double q = 25e-6 / 60;   // 25 mL/min
        double uSteep = BloodFlow.FilmSpeed_m_s(rp, q, 0.01, 1.0, 1060, e0, out hh), uFlat = BloodFlow.FilmSpeed_m_s(rp, q, 0.01, 0.1, 1060, e0, out _);
        double uLow = BloodFlow.FilmSpeed_m_s(rp, q / 10, 0.01, 1.0, 1060, e0, out _);
        Check(uSteep > uFlat && uSteep > uLow && BloodFlow.FilmSpeed_m_s(rp, q, 0.01, 0, 1060, e0, out _) == 0, $"Rieselfilm {uSteep:F3}/{uFlat:F3}/{uLow:F3} m/s");
        Check(uSteep > 0.01 && uSteep < 0.5 && hh > 0 && hh <= e0, $"Rieselfilm senkrecht {uSteep * 100:F1} cm/s, {hh * 1000:F2} mm");
        Check(Math.Abs(BloodFlow.Viscosity_Pa_s(rp, rp.shearLow_per_s) * 1000 - rp.muLow_mPas) < 1e-6 && Math.Abs(BloodFlow.Viscosity_Pa_s(rp, rp.shearHigh_per_s) * 1000 - rp.muHigh_mPas) < 1e-6, "Viskosität an den Messpunkten");
        // Strahl: Luftwiderstand einer Kugel in plausibler Größe (bei 5 m/s weniger als die Schwerkraft)
        double kd = SkinMarks.DropDrag_per_m(f.spurt);
        Check(kd > 0 && kd * 25 < 9.81, $"Luftwiderstand k = {kd:F3}/m");

        // Blutlache und Strahl
        double thick = SkinMarks.PoolThickness_m(bp);
        Check(thick > 0.002 && thick < 0.005, $"Dicke der Lache {thick * 1000:F2} mm");
        Check(Math.Abs(SkinMarks.PoolRadius_m(1000, thick) - Math.Sqrt(1e-3 / (Math.PI * thick))) < 1e-12, "Radius der Lache");
        double jet = SkinMarks.JetSpeed_m_s(120, bp.density_kg_m3, 1);
        Check(jet > 5 && jet < 6, $"Strahl bei 120 mmHg {jet:F2} m/s");
    }

    static void CrashScenario()
    {
        var mech = Mechanisms; var inj = Injuries.injuries;
        var organs = Organs; var tissues = Tissues;
        Func<double, double, double, List<CrashMeasurement>> meas = (hic, thoraxG, lateral) => new List<CrashMeasurement> {
            new CrashMeasurement { metric = "HIC15", value = hic }, new CrashMeasurement { metric = "Thorax.a3ms", value = thoraxG },
            new CrashMeasurement { metric = "Thorax.F", value = thoraxG / 15 }, new CrashMeasurement { metric = "Abdomen.F", value = thoraxG / 12 },
            new CrashMeasurement { metric = "Abdomen.lateral", value = lateral }, new CrashMeasurement { metric = "Becken.F", value = thoraxG / 10 },
            new CrashMeasurement { metric = "Oberschenkel rechts.F", value = thoraxG / 6 }, new CrashMeasurement { metric = "Unterschenkel rechts.F", value = thoraxG / 15 },
            new CrashMeasurement { metric = "Thorax.D", value = thoraxG * 0.6 }, new CrashMeasurement { metric = "Thorax.VC", value = thoraxG / 80 },
            new CrashMeasurement { metric = "Oberschenkel rechts.Fax", value = thoraxG / 8 }, new CrashMeasurement { metric = "Nij", value = thoraxG / 100 } }
            .Concat(OrganMechanics.Measurements(OrganMechanics.Evaluate(organs, tissues, Ramp(thoraxG / 12 * 1000), 1e-4, lateral, 1.8))).ToList();
        var setup = new CrashSetup { MechanismId = "pkw_seite", Speed_kmh = 60, Rescue_min = 30 };
        int hardInjured = 0, softInjured = 0, liver = 0, spleen = 0;
        for (uint seed = 1; seed <= 200; seed++)
        {
            var hard = InjuryRisk.BuildScenario(Risk, mech, inj, meas(2500, 120, -1), setup, seed).Scenario;
            var soft = InjuryRisk.BuildScenario(Risk, mech, inj, meas(80, 8, -1), setup, seed).Scenario;
            if (hard.injuries.Length > 0) hardInjured++;
            if (soft.injuries.Length > 0) softInjured++;
            liver += hard.injuries.Count(i => i.injuryId == "leberlazeration");
            spleen += hard.injuries.Count(i => i.injuryId == "milzruptur");
            Check(hard.injuries.Count(i => i.injuryId == "sdh_akut_links" || i.injuryId == "epiduralhaematom_rechts") <= 1, "Ausschlussgruppe SHT");
            Check(!hard.description.Contains("{"), "Platzhalter: " + hard.description);
        }
        Check(hardInjured == 200 && softInjured < 10, $"verletzt: hart {hardInjured}/200, leicht {softInjured}/200");
        Check(spleen > 100 && liver == 0, $"Anprall von links: Milz {spleen}, Leber {liver}");
        var a = InjuryRisk.BuildScenario(Risk, mech, inj, meas(1200, 70, 0), setup, 42).Scenario;
        var b = InjuryRisk.BuildScenario(Risk, mech, inj, meas(1200, 70, 0), setup, 42).Scenario;
        Check(string.Join(",", a.injuries.Select(i => i.injuryId + i.severity)) == string.Join(",", b.injuries.Select(i => i.injuryId + i.severity)), "nicht reproduzierbar");
    }

    // ------------------------------------------------------------ Helfer

    class CheckFailed : Exception { public CheckFailed(string m) : base(m) { } }

    static void Check(bool ok, string message) { if (!ok) throw new CheckFailed(message); }

    static void Run(string name, Action test)
    {
        var only = Environment.GetEnvironmentVariable("NOTFALLSIM_ONLY");
        if (!string.IsNullOrEmpty(only) && name.IndexOf(only, StringComparison.OrdinalIgnoreCase) < 0) return;
        try { test(); _passed++; Console.WriteLine($"  ok    {name}"); }
        catch (CheckFailed e) { _failed++; Console.WriteLine($"  FAIL  {name}: {e.Message}"); }
        catch (Exception e) { _failed++; Console.WriteLine($"  FAIL  {name}: {e.GetType().Name}: {e.Message}"); }
    }
}

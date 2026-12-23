# NotfallSIM

![Tests](https://github.com/OutOfldeas/NotfallSIM/actions/workflows/tests.yml/badge.svg)

Experimenteller Simulator für Schockraum- und Polytrauma-Szenarien.
Unity-Frontend, austauschbare Physiologie-Engine (eigener Mock oder Pulse Physiology Engine),
medizinisches Wissen in versionierten JSON-Dateien mit Quellenangaben.

> Experimentelles Lern- und Forschungsprojekt. Kein Medizinprodukt, nicht für klinische Entscheidungen.

Arbeitsstand und offene Punkte: [`docs/ROADMAP.md`](docs/ROADMAP.md). Modelle und Quellen: [`docs/LITERATUR.md`](docs/LITERATUR.md).


**Automatisch aktualisieren.** Der Editor holt neue Commits selbst (`Editor/AutoGitPull.cs`): beim Öffnen des Projekts,
wenn Unity wieder in den Vordergrund kommt, und alle 10 Minuten — nur vorspulen (`git pull --ff-only`), nie im Play-Modus.
Lokale Änderungen bleiben unangetastet; steht eine im Weg, meldet die Konsole die Datei. Menü: *NotfallSIM › Git*
(„Jetzt aktualisieren“, „Automatisch aktualisieren“ an/aus). Benötigt git (Git für Windows oder GitHub Desktop).

## Architektur

```
 ┌──────────────── Unity ────────────────┐
 │  VitalsMonitor   InterventionController│   UI / Interaktion
 │  BodyRegion (Befunde per Klick)        │
 └───────────────┬───────────────────────┘
                 │
        SimulationManager                     Zeitsteuerung, Szenario-Ablauf, Log
           │            │
  InjuryDatabase   IPhysiologyEngine          gemeinsame Schnittstelle
  (JSON + Quellen)   ├─ MockPhysiologyEngine  ATLS-Lehrmodell, läuft sofort
                     └─ PulsePhysiologyAdapter  realistisch, nach Pulse-Import
```

Grundregeln:
- **Keine medizinischen Zahlen im Code.** Alles, was eine Quelle braucht, gehört nach `StreamingAssets/NotfallSIM/*.json`.
- **Jeder Datensatz hat `sources` und `evidenceStatus`** (`draft` → `reviewed` → `validated`).
- **Spiel spricht nur mit `IPhysiologyEngine`.** So lassen sich Mock und Pulse direkt vergleichen.

## Ordnerstruktur

```
Assets/
  NotfallSIM/Scripts/
    Core/          VitalSigns, Events, IPhysiologyEngine, SessionLog   (ohne Unity-Abhängigkeit)
    Engines/       MockPhysiologyEngine, PulsePhysiologyAdapter
    Data/          JSON-Datenklassen, InjuryDatabase
    Simulation/    SimulationManager, InterventionController, SessionRecorder
    UI/            PatientMonitor, ViewSettings, AudioPrefs, VitalsMonitor, MonitorWaveforms, FindingsPanel, DebriefPanel, MainMenu, PauseMenu, OrbitCamera
    Interaction/   BodyRegion
    Anatomy/       body.bin lesen, Patient aufbauen (Haut, Skelett, Muskeln, Röntgenblick)
    Crash/         Unfall-Sandbox: Ragdoll, Fahrzeuge, Sensoren, Verletzungskriterien
    Rooms/         Schockraum zur Laufzeit: Raum, Licht, Kamera, Patient, Monitor (auch für alte Szenendateien)
  NotfallSIM/Editor/
    MenuSceneBuilder.cs          Menü „NotfallSIM › Alle Szenen erstellen“
    SceneBuilder.cs              Schockraum-Szene (Raum aus Scripts/Rooms/TraumaRoom.cs, UI, Post-Processing)
    CrashSceneBuilder.cs         Unfall-Sandbox-Szene
  NotfallSIM/Resources/
    XRay.shader                  Röntgenblick (URP)
  StreamingAssets/NotfallSIM/
    anatomy/body.bin             Anatomiemodell (BodyParts3D, CC BY-SA 2.1 JP — siehe unten)
    anatomy/anatomy.json         Verletzung → Strukturen für den Röntgenblick
    tissues.json                 Mechanische Gewebeeigenschaften mit Quellen (Steifigkeit, Reißdehnung/-spannung)
    injuries.json                Verletzungsdatenbank
    interventions.json           Maßnahmen (Buttons, Volumina, Effektstärken, Quellen)
    imaging.json                 Bildgebung (eFAST, Röntgen, CCT, Ganzkörper-CT)
    mechanisms.json              Unfallmechanismen für Zufallsfälle (Verletzungswahrscheinlichkeiten)
    findings.json                Normalbefunde je Körperregion (Diagnose-Modus)
    differentials.json           Differenzialdiagnosen ohne Physiologie, mit „spricht dagegen“
    injury_risk.json             Unfall-Sandbox: Messwerte → Risikokurven → Verletzungen
    organ_model.json             Organmodell: Bauchkompression → Organdehnung gegen Gewebefestigkeit
    impact_model.json            Gewalt-Sandbox: Kontaktsteifigkeit je Region, Frakturschwellen, Stichwiderstand
    objects.json                 Gewalt-Sandbox: Gegenstände (Masse, Form, Fläche, Klingengeometrie, Geschwindigkeit)
    muscle_tone.json             Muskeltonus im Ragdoll: Maximalmomente je Gelenk, Reflex, Abstützen
    injury_visuals.json          Sichtbare Verletzungszeichen: Prellmarken, Wunden, Schwellung, Amputation, Blutung
    scenarios/*.json             Szenarien
tools/anatomy/                   Aufbereitung der Anatomie (Python), erzeugt body.bin
```

## Einrichtung

1. **Unity Hub:** neues Projekt mit Unity 6 LTS, Vorlage „Universal 3D“, Name `NotfallSIM`. Unity einmal schließen.
2. **Repository in den Projektordner holen** (Terminal im neuen Projektordner):
   ```
   git init -b main
   git remote add origin https://github.com/OutOfldeas/NotfallSIM.git
   git pull origin main
   git add -A
   git commit -m "Unity-Projekteinstellungen"
   git push -u origin main
   ```
3. **Projekt öffnen**, dann *Window › TextMeshPro › Import TMP Essential Resources*.
4. **Szenen erzeugen:** Menü *NotfallSIM › Alle Szenen erstellen*. Legt Hauptmenü, Schockraum und Unfall-Sandbox
   unter `Assets/NotfallSIM/Scenes/` an und trägt sie in die Build-Liste ein. Nach jedem `git pull` mit Änderungen
   an Editor-Skripten erneut ausführen.
5. **Play** in der Szene `Hauptmenue`. Im Schockraum: Körperregionen anklicken zum Untersuchen, Maßnahmen per Button,
   Zeitraffer 1x/5x/20x. Kamera: rechte Maustaste umsehen, Mausrad oder +/− zoomen, mittlere Maustaste verschieben,
   WASD/Pfeiltasten durch den Raum gehen, Q/E (Bild↓/Bild↑) tiefer/höher, Umschalt schneller, F zurück zum Patienten.
   Die Kamera bleibt innerhalb der Wände.
   *Menü (Esc)* pausiert und führt zurück ins Hauptmenü oder startet denselben Fall neu.
   *Ansicht & Ton (V)* darunter: Lautstärke gesamt, Monitor-Ton und Alarme, Stumm (M); jedes Interface
   (Monitor, Maßnahmen, Verdachtsdiagnosen, Befunde, Protokoll, Röntgenblick, Hinweis) ein-/ausblenden und in der
   Größe ändern, dazu eine Gesamtgröße. Das „ד oben rechts an jedem Panel blendet es aus; die Ziffern 1–7 blenden
   einzelne Interfaces wieder ein bzw. aus (1 Monitor, 2 Maßnahmen, 3 Verdachtsdiagnosen, 4 Befunde, 5 Protokoll,
   6 Röntgenblick, 7 Hinweis), H alle aus und wieder ein. Die Einstellungen bleiben gespeichert.
   *Tipp (T)* zeigt den nächsten sinnvollen Schritt nach xABCDE mit Begründung und Zeitziel und lässt den passenden
   Knopf aufleuchten. Er nutzt nur, was man im Schockraum wissen kann (Vitalwerte, eigene Untersuchungen,
   Bildgebung, gesetzte Verdachtsdiagnosen, sichtbare Blutungen); gezielte Maßnahmen wie Beckengurt oder Entlastung
   schlägt er erst vor, wenn die Verletzung erkennbar ist. *Strategie (G)* listet das optimale Vorgehen für den Fall
   nach Phasen mit Zeitzielen und Stand (erledigt, offen, überfällig) und den Verletzungen — das ist die Lösung.
   Beides wird im Protokoll vermerkt (`help:tip`, `help:strategy`). Logik in `Data/Coach.cs`, gleich im Browser.
   *Protokoll* (unten) mit Reitern: Verlauf (alle Einträge vollständig), Untersuchung (Befunde jeder untersuchten
   Region), Bildgebung (alle Radiologiebefunde im Wortlaut) und Labor (BGA, Gerinnung); scrollbar, „Groß“ zum Lesen,
   neue Einträge in anderen Reitern werden gezählt.
   „Szenario beenden“ zeigt das Debriefing und speichert die Verläufe als CSV
   (Ordner: `Application.persistentDataPath/Sessions`, wird im Debriefing angezeigt).
6. **Szenario wechseln:** im Inspector des Objekts `Simulation` das Feld *Scenario Id* setzen
   (`motorrad_beckenfraktur`, `pkw_spannungspneu`, `escooter_sht`, `fussgaengerin_becken_betablocker` oder `pkw_polytrauma`).
   **Zufallsfall:** Feld *Random Mechanism* auf `pkw_frontal`, `pkw_seite`, `motorrad`, `fussgaenger` oder
   `sturz_hoehe` setzen. Der Generator würfelt Patient, Verletzungsmuster, präklinischen Blutverlust und die
   passenden Bewertungsziele. *Random Seed* ≠ 0 erzeugt reproduzierbar denselben Fall wie der Fall-Code im Browser
   (z. B. Fall-Code `motorrad-4711` = Mechanismus `motorrad`, Seed `4711`).
   **Diagnose-Modus:** Oben in der Mitte stehen alle Verletzungen der Datenbank als Verdachtsdiagnosen.
   Antippen setzt einen Verdacht, erneutes Antippen verwirft ihn. Das Debriefing zeigt erkannte, übersehene
   und falsch vermutete Verletzungen und bei übersehenen den Hinweis, was gefehlt hat (Region nicht untersucht,
   keine passende Bildgebung). Unverletzte Regionen liefern einen Normalbefund statt „unauffällig“.
   Befunde ändern sich im Verlauf (`dynamicFindings` in `injuries.json`: Schwere, Blutverlust, Maßnahmen).
   Zwischen den Verletzungen stehen Differenzialdiagnosen ohne Physiologie; ein falscher Verdacht zeigt,
   was dagegen sprach.
7. **Modus wählen:** Feld *Mode* — *Textbook* (ATLS-Lehrbuchbild) oder *Registry* (Realitätsmodus nach
   Registerdaten mit individueller Streuung, Alter und Betablocker). Das Debriefing vergleicht beide.

## Schockraum: Patient und Röntgenblick

Der Patient ist ein anatomisches Modell (Haut, ca. 210 Knochen, Organe mit Zwerchfell, Großhirnrinde, große Gefäße und schematische Nerven),
zur Laufzeit aus `anatomy/body.bin` aufgebaut und auf die Größe aus dem Szenario skaliert. Er atmet mit der
Atemfrequenz aus der Physiologie (beim Spannungspneu links hebt sich die linke Thoraxseite kaum), wird mit dem
Blutverlust blass und bei niedriger Sättigung zyanotisch. Der Monitor zeigt wie ein Schockraummonitor EKG (II) mit HF,
Pleth mit SpO₂, Pulsfrequenz und Perfusionsindex, NIBP im Messzyklus (Messdauer ca. 25 s, Intervall 1/2,5/5 min oder
manuell, Taste „NIBP messen“, Zeit seit der letzten Messung), Kapnografie mit etCO₂ und AF, Temperatur, Alarmgrenzen
und eine Alarmzeile mit Prioritäten (rot hoch, gelb mittel, türkis niedrig) samt Alarmtönen nach IEC 60601-1-8
(vereinfacht); „Alarmton 2 min aus“ unterdrückt nur den Ton. Unter ca. 50 mmHg systolisch findet das Pulsoxymeter
kein Signal mehr, die NIBP-Messung schlägt unter 40 mmHg fehl. Der QRS-Ton wird mit sinkender Sättigung tiefer.
Der Monitor an der Deckenversorgung zeigt dieselben Werte.

Untersuchen per Klick trifft genau die sichtbare Haut: Jedes Hautdreieck gehört zur Region seines Körpersegments
(vorher Kapseln und Quader, die sich überlappten — rund ein Viertel der Klicks landete in der falschen Region).

*Röntgenblick* (Feld oben rechts neben dem Monitor) macht die Haut durchsichtig; die Ebenen Knochen, Organe,
Gefäße und Nerven lassen sich einzeln schalten (abgedunkelter Knopf = ausgeblendet), mit der Maus über einer Struktur
steht ihr deutscher Name (Ebenen: Knochen, Organe, Gefäße, Nerven, Muskeln), darunter die belegten Gewebeeigenschaften (`tissues.json`: Steifigkeit,
Reißdehnung und -spannung mit Dehnrate; Quellen in `docs/LITERATUR.md`). Nach Szenarioende schaltet sich der Röntgenblick ein und markiert die tatsächlichen
Verletzungen rot (`anatomy/anatomy.json`; SDH/EDH: Rinde und Kalotte der betroffenen Seite).

Anatomiedaten neu erzeugen (nur nötig bei Änderungen an der Auswahl): BodyParts3D-STL-Dateien herunterladen,
dann `python3 tools/anatomy/build_anatomy.py --bp3d <Ordner>` (braucht `trimesh`, `rtree`, `embreex` (empfohlen), `scipy`, `scikit-image`,
`fast-simplification`). Fehlt `body.bin`, erscheint ein Platzhalter aus Grundkörpern.

Prüfen ohne Unity:
- `python3 tools/anatomy/check_anatomy.py <body.bin>` — 74 Lagebeziehungen (Seiten, Wirbelhöhen, vorn/hinten,
  Trigonum femorale, Rückenmark im Wirbelkanal, alles innerhalb der Haut, Bahnen nicht durch Knochen)
- `python3 tools/anatomy/check_patient.py <body.bin>` — rechnet die Rückenlage auf der Trage wie Unity nach,
  inklusive Überschneidungen, die erst durch die Lagerung der Arme entstehen
- Überschneidungen werden beim Aufbereiten aufgelöst (`tools/anatomy/collide.py`: nachgiebigere Strukturen weichen
  festeren aus); das Aufbereiten dauert dadurch rund 20–40 Minuten (mit `embreex` deutlich schneller)
- `python3 tools/anatomy/pose_check.py <body.bin> <Ordner>` — Ragdoll-Haltungen der Sandbox als GLB
- `Tests/run_tests.sh` prüft zusätzlich Umlaufrichtung der Dreiecke, Hautgewichte, Atmungsrichtung und Bezeichnungen
- `python3 Tests/render/render.py still=1 aus=bild.png …` — Bild von Schockraum und Patient aus dem echten Projektcode und den echten
  Shadern (Vulkan auf der CPU); `unfall=1` zeigt Fahrzeug und Insassen. Angaben stehen im Kopf des Skripts
- `python3 Tests/shader_check.py` — übersetzt alle Projekt-Shader mit der URP-Bibliothek
- Reihenfolge der Hautwerkzeuge: `apose_skin.py` → `add_neck.py` → `add_hands_feet.py` → `add_ligaments.py` → `detail_skin.py` → `limb_skin.py`

**Lizenz der Anatomiedaten:** BodyParts3D, © The Database Center for Life Science, lizenziert unter
[CC BY-SA 2.1 Japan](https://creativecommons.org/licenses/by-sa/2.1/jp/deed.de). `body.bin` ist eine Bearbeitung
(vereinfacht, Haut neu vernetzt, Nerven und Extremitätengefäße schematisch ergänzt) und steht unter derselben Lizenz.

## Körperbau

Gewicht, Größe, Alter und Geschlecht des Patienten bestimmen BMI, Körperfett (Deurenberg), Mager- und Idealgewicht,
Körperoberfläche und Blutvolumen (Lemmens: bei Adipositas weniger mL/kg) — `Scripts/Core/BodyComposition.cs`, im
Browser-Prototyp gleich. Im Hauptmenü, im Prototyp und in der Unfall-Sandbox ist der Körperbau wählbar (schlank BMI 20 …
stark adipös BMI 42). Folgen: Fentanyl, Propofol und Ketamin wirken nach Magergewicht (Dosisdialog zeigt es an), Adipöse
kühlen langsamer aus, die Entlastungspunktion scheitert an dicker Brustwand (Ort 2. ICR MCL oder 4./5. ICR AAL und
Kanülenlänge 3–8 cm wählbar), Unterhautfett je Region verlängert Stichkanäle und liegt im Kontaktmodell vor dem Gewebe,
Haut und Ragdoll werden sichtbar dicker. Intubation (mehr Versuche, schnellere Entsättigung), eFAST (häufiger übersehen) und
Venenzugang (häufiger Fehlversuche) hängen ebenfalls vom BMI ab. Infusionen und Medikamente brauchen einen Gefäßzugang;
standardmäßig liegt präklinisch einer, im Hauptmenü bzw. Prototyp kann man ohne starten (Venenzugang oder i.o.). Werte und Quellen: docs/LITERATUR.md › „Körperbau und Fettgewebe“.

## Unfall-Sandbox (Ragdoll-Physik)

Menü *NotfallSIM › Unfall-Sandbox erstellen* legt `Assets/NotfallSIM/Scenes/UnfallSandbox.unity` an.
Play → Mechanismus wählen (PKW frontal, PKW seitlich, Motorrad, Fußgänger, Sturz), Geschwindigkeit bzw.
Höhe und Gurt einstellen, „Crash starten“. Der Crash wird zuerst mit 0,1-ms-Physikschritt (10 kHz) berechnet —
verteilt auf Frames, mit Fortschrittsanzeige — und dann flüssig abgespielt, in Echtzeit oder Zeitlupe. Während der
Wiedergabe: Leertaste Pause, `,` / `.` spulen (mit Umschalt in größeren Schritten), R oder „Crash wiederholen“ spielt ihn
erneut ab (auch mit anderer Zeitlupe), ohne neu zu rechnen.
Vor dem Aufprall fahren die Fahrzeuge 3 s auf den Aufprallort zu (PKW frontal gegen eine Betonbarriere, PKW seitlich
wird an der Kreuzung vom Unfallgegner getroffen, Motorrad nach ISO 13232 bzw. Alleinsturz — Knopf „Konfiguration“ —, PKW auf stehenden Fußgänger); beim Sturz
fällt der Körper frei aus der eingestellten Höhe (1–30 m, Fallzeit √(2h/g), mit Luftwiderstand). Der Vorlauf läuft
in Echtzeit, die Zeitlupe setzt kurz vor dem Aufprall ein. Gerechnet wird der Vorlauf mit 1-ms-Schritt ohne Messung;
Insasse und Fußgänger werden bis zum Aufprall in ihrer Haltung gehalten, damit der Ausgangszustand der Messung
gleich bleibt.
Die Fahrzeuge verformen sich nach `vehicle_model.json`: beim Seitenaufprall dringt die Fahrertür ein (Feder-Masse-Modell,
bei 50 km/h ca. 29 cm mit ca. 10 m/s) und bleibt eingedrückt, beim Frontalaufprall drücken oberhalb von ca. 58 km/h
Armaturenbrett und Lenkrad nach hinten; beim Fußgänger geben Stoßfänger, Haubenkante, Motorhaube und Scheibe mit
eigener Steifigkeit bis zum Anschlag nach (nur mit nachgiebigem Kontakt).

**Szenario (mehrere Fahrzeuge/Personen).** Unter „Szenario“ stehen Vorlagen aus `traffic_scenarios.json` (Kreuzung 90°
und schräg, Gegenverkehr versetzt, Ausweichen, Auffahrunfall, Baum seitlich, Wand, Fußgänger mit und ohne Bremsung,
SUV gegen PKW, drei Fahrzeuge, Linksabbieger übersieht Motorrad). Im Feld daneben lassen sich je Fahrzeug Geschwindigkeit (−/+), Winkel, getroffene Seite
und Versatz, Typ (PKW/SUV/Motorrad), Sitzplätze, Gurt, Bremsen und Ausweichen (abwenden oder Spurwechsel) einstellen, dazu wann
die Gefahr erkennbar wird und wie schnell der Fahrer reagiert (aufmerksam 0,75 s, normal 1,25 s, überrascht 1,5 s nach
Green 2000) und die Fahrbahn (trocken/nass/Schnee). Reagiert der Fahrer, spannen sich die Insassen an. Jedes Fahrzeug startet so, dass es ungebremst zum geplanten Zeitpunkt trifft;
Manöver können den Unfall mildern oder verhindern. Die Fahrdynamik (Einspurmodell, ABS, Kammscher Kreis) und der Stoß
(Kraft-Weg-Kennlinien je Seite, plastisch, Drehung) rechnet `TrafficSim` in der Draufsicht; die Linien am Boden zeigen
die vorausberechneten Bahnen. Alle Insassen und Fußgänger sind Ragdolls und werden einzeln gemessen; „Patient“ wählt,
wer in den Schockraum geht.
Aus der Verformung am Sitzplatz folgt, ob jemand eingeklemmt (Fußraum/Tür drückt ein) oder eingeschlossen (Tür klemmt)
ist; die Rettungsart (automatisch, Selbstbefreiung, Sofortrettung, schnelle oder schonende Rettung, `rescue.json`)
bestimmt die Zeit bis zum Schockraum und damit den präklinischen Blutverlust. Die Sichtung vor Ort (mSTaRT) steht neben
jeder Person.
Danach zeigt die Sandbox die Messwerte wie beim Crashtest-Dummy (HIC15, Brustbeschleunigung, Kontaktkräfte),
das Verletzungsrisiko je Region, färbt den Körper danach ein und übergibt den Fall auf Knopfdruck verdeckt an
den Schockraum (Schockraum-Szene muss erzeugt sein).

- Ragdoll mit Gelenken aus dem Anatomiemodell und der Haut als Skinned Mesh, Kollider als Kapseln (entlang der
  Segmentachse) und Quader, Segmentmassen nach de Leva (1996) — `Scripts/Crash/RagdollBuilder.cs` (ohne `body.bin`:
  Grundkörper). Körperteile stoßen sich gegenseitig ab (Arme gleiten nicht durch den Rumpf); ignoriert werden nur
  Gelenknachbarn und Teile, die sich in der Ausgangshaltung schon berühren
- Szenen und Crashpulse — `CrashRig.cs`; Sensoren — `CrashSensor.cs`
- Insasse entspannt (Reflex nach 150 ms), angespannt (abgestützt) oder bewusstlos — Muskeltonus je Gelenk aus
  Maximalmomenten der Literatur (`MuscleTone.cs`, `muscle_tone.json`)
- Kamera wie im Schockraum (rechte Maus drehen, Mausrad zoomen, WASD/Q/E verschieben, F zurück); der Blickpunkt
  folgt dem Becken des Ragdolls
- Kriterien und Risikokurven ohne Unity, getestet — `Biomechanics.cs`, `InjuryRisk.cs`, `injury_risk.json`
- Organmodell für Milz, Leber, Nieren — `OrganMechanics.cs`, `organ_model.json`: Bauchkraft → Kompression
  (27 kN/m, Hardy 2001) → Organstauchung gegen die Versagensdehnung des Gewebes bei der Dehnrate des Anpralls
  (`tissues.json`, Kemper 2011/2013); geprüft gegen Leichenversuche (Viano 1989). Ergebnis unter „Organbelastung“
- Messung wie beim Dummy: 10 kHz, SAE-J211-Filter, Brustkorbdeflexion über ein federndes Sternum,
  Viscous Criterion, Nij aus dem Halsgelenk, axiale Femurkraft; Fahrerairbag zuschaltbar
- „Kalibrieren“ stellt die Referenztests aus `calibration.json` nach und speichert Korrekturfaktoren
  (danach `calibration.json` committen)
- **Stumpfe/spitze Gewalt** (Mechanismus-Knopf unter „Sturz aus der Höhe“): Der Körper liegt am Boden. Werkzeug
  „Körper ziehen“: ein Körperteil mit der linken Maus packen, ziehen, schwungvoll loslassen (oder aus der Höhe fallen
  lassen). Gegenstand wählen und auf ein Körperteil klicken: Stein und Ziegel werden geworfen, Faust, Hammer,
  Baseballschläger, Messer, Schraubendreher und Glasscherbe schlagen bzw. stechen aus 35 cm mit der wirksamen Masse
  von Arm und Gegenstand (–/+ ändert die Geschwindigkeit). Messer und Glasscherbe mit Umschalt+Klick: Schnitt
  (Klinge wird mit Andruck über die Haut gezogen). Wand, Tischkante, Bordstein und Bewehrungsstab werden
  durch Klick auf den Boden aufgestellt; dann den Körper dagegen schleudern. Ziehen läuft live; der Aufprall wird mit
  nachgiebigem Kontakt berechnet (0,1 ms während jedes Kontakts, sonst 1 ms) und abgespielt. Verletzungen sammeln sich
  über alle Einwirkungen und gehen samt Prellmarken und Stichwunden in den Schockraum. „Neuer Körper“ beginnt von vorn
  - Zielen und Rückmeldung — `ImpactSandbox.Aim.cs`, `MeshPick.cs`: Ziel ist die sichtbare Haut (Strahl gegen die
    gebackene Haut, nicht gegen die Kapseln des Ragdolls). Unter der Maus: Zielring, der Gegenstand halb durchsichtig
    in der Ausgangslage, Bahn (beim Wurf die Flugkurve) und ein Hinweis mit Art, Körperteil, Tempo und beim Stich dem
    Winkel zur Haut (über ca. 45° gleitet die Spitze ab). +/− ändert das Tempo. Nach jeder Einwirkung steht an der
    getroffenen Stelle eine Marke mit Stichtiefe, Schnitt, Kraft und neuen Verletzungen (rot ≥ 50 %, orange ≥ 10 %);
    „nicht eingedrungen“ bzw. „verfehlt“, wenn nichts passiert ist.
    Beim Stich zeigen Vorschau und Marke, welche Strukturen in der Bahn liegen (`Anatomy/StabChannel.cs`: Strahl
    gegen Organe, Gefäße, Nerven und Knochen des Anatomiemodells in Ruhelage), z. B. „8. Rippe 2,5 cm · Zwerchfell 3,4 cm · Leber 4 cm“.
    Dieselbe Bahn bestimmt die Schichten beim Eindringen (Rippe dort, wo sie im Modell liegt) und ob eine tiefe
    Stichverletzung entsteht (nur wenn ein Organ oder Gefäß erreicht wurde). Herz, Niere und große Gefäße haben eigene Verletzungen
    (Perikardtamponade, retroperitoneales Hämatom, massiver Hämatothorax, Bauch- und Halsgefäße), im Schockraum mit
    Perikardpunktion, Notfallthorakotomie, Laparotomie, Angioembolisation bzw. Kompression behandelbar.
  - Kontakt — `SoftContact.cs`: Kontaktmodifikation von PhysX; je Kontaktpunkt höchstens F·dt mit
    F = k(δ)·δ + c·δ̇ aus `impact_model.json` (Kopf nach Fläche, Thorax nach Melvin/Kroell, Bauch nach Hardy); Kontaktfläche aus der Geometrie
    (Fläche, Kante, Ecke, Kugelkappe); Schnittweg einer Schneide unter Andruck; HIC15 aus der Kopfbewegung
  - Frakturen und Stichkanäle — `ImpactModel.cs` (ohne Unity, getestet), `PenetrationSystem.cs`: Durchstich ab der
    Kraft nach Ní Annaidh 2015 (Kleidung +50 %), danach Gelenk im Stichkanal, Widerstand je Gewebeschicht,
    Rippe oder Schädel stoppen die Klinge, eine stecken gebliebene Klinge bleibt im Körper
  - Ablauf — `CrashRig.Impact.cs`, `ImpactSandbox.cs`
- **Noch nie in Unity gelaufen.** Erste Prüfpunkte: Knie knicken richtig herum (sonst *Invert Knee Flexion*
  am Objekt `Unfall`), keine Teile „explodieren“ beim Start, Werte in plausibler Größenordnung
  (PKW frontal 50 km/h mit Gurt: HIC eher unter 500, Brust 30–50 g).
  Gewalt-Sandbox: Vorzeichen der Kontaktnormale in `SoftContact` (Kommentar „VERIFY“) — falsch herum heißt: Gegenstände
  sinken ein oder prallen zu stark ab; Faustschlag gegen den Kopf sollte um 3–4 kN zeigen (Walilko 2005).

## Tests

`Tests/run_tests.sh` prüft ohne Unity die Datenkonsistenz (z. B. ob jedes Bewertungskriterium im Spiel
erreichbar ist), die Verläufe des Mock-Modells und die Bewertungslogik. Braucht `mono-mcs` und
`libmono-system-runtime-serialization4.0-cil`. Die Tests laufen bei jedem Push automatisch auf GitHub (Reiter *Actions*).

**Ohne Unity, aber mit Unitys Compiler:** `python3 Tests/unity_compile_check.py` übersetzt alle Skripte gegen die echten
Unity-Bibliotheken (Roslyn, wenige Sekunden). Die Bibliotheken stammen aus einer eigenen Unity-Installation und dürfen nicht
ins Repository. `python3 Tests/unity_stub_check.py` prüft dasselbe grob mit Platzhaltern, wenn die Bibliotheken fehlen,
`python3 Tests/shader_check.py` alle Shader-Varianten.

**In Unity ohne Maus (`Editor/Testlauf.cs`).** Einen Auftrag als Text nach `Logs/Testlauf/auftrag.txt` legen und
*NotfallSIM › Testlauf › Auftrag ausführen* wählen. Solange der Play-Modus läuft, wird jeder weitere Auftrag von selbst
abgearbeitet, auch im Hintergrund. Protokoll und Bilder liegen danach in `Logs/Testlauf/`. Eine Zeile, ein Befehl, die erste
Zeile benennt das Ergebnis (`# name …`):

| Befehl | Wirkung |
|---|---|
| `szene NAME`, `warte S`, `frames N`, `stop` | Szene laden, warten, Play-Modus beenden |
| `bild NAME`, `kamera POS ZIEL FOV` / `kamera frei`, `ui an` / `aus`, `fps` | Bild speichern, Kamera stellen, Oberfläche, Bildrate |
| `lies AUSDRUCK`, `ruf METHODE(…)`, `dump …`, `setze FELD = WERT`, `var x = …` | Werte lesen und setzen, Methoden rufen (auch private) |
| `bis A == B SEKUNDEN`, `knopf TEXT`, `texte`, `objekte` | auf einen Zustand warten, Knopf drücken, Oberfläche auflisten |
| `mess NAME[@von-bis] AUSDRUCK; …` … `messende` | Ausdrücke in jedem Rechenschritt aufzeichnen (CSV) |
| `paare SEGMENT` … `paarende NAME` | alle Kontakte eines Segments je Rechenschritt aufzeichnen |
| `halsprobe`, `gelenkprobe`, `kontaktprobe`, `lageprobe` | Hals am Pendel, Vorzeichen und Stärke der Gelenke, Kontaktkräfte, Bezugspunkte des Lösers |

Beispiel, PKW frontal berechnen und die Werte lesen:

```
# name frontal
szene UnfallSandbox
warte 2
ruf CrashSandbox.SelectMechanism("pkw_frontal")
ruf CrashSandbox.StartCrash()
bis CrashSandbox.rig.Running == false 240
lies CrashSandbox.resultText.text
bild frontal_ende
```

Neuen Stand holen, ohne den Play-Modus zu verlassen: `ruf AutoGitPull.PullNow()`, `warte 8`, `ruf AssetDatabase.Refresh()`,
danach länger warten. Unity übersetzt neu und nimmt den nächsten Auftrag an; die erste Zeile des Protokolls nennt den Stand.

Neue Maßnahme: Eintrag in `interventions.json`, danach Szene über das Menü neu erzeugen — der Button entsteht automatisch.

## Browser-Prototyp

`web/` enthält eine spielbare Webversion der Mock-Physiologie zum Prüfen der Szenarien ohne Unity, z. B. am Handy.
`python3 web/build_prototype.py` bettet `web/engine.js` und alle JSON-Dateien in `web/dist/notfallsim.html` ein.
`Tests/parity/run_parity.sh` prüft, dass `engine.js` exakt dieselben Verläufe rechnet wie die C#-Mock-Engine
(Lehrbuchmodus; Zufallsfolgen im Realitätsmodus unterscheiden sich). Quelle der Wahrheit bleibt der C#-Code:
Änderungen an der Physiologie immer in beiden Implementierungen nachziehen, der Abgleich in CI fällt sonst rot aus.

**MANV-Sichtung.** „Mehrere Verletzte sichten (mSTaRT)“ erzeugt eine Lage mit sieben Personen (fünf Zufallsfälle aus
Unfallmechanismen, zwei Leichtverletzte, gemischt; `triage.json`). Jede Karte zeigt, was man an der Einsatzstelle
sieht: gehfähig oder liegend, Atmung und Atemfrequenz, Radialispuls, Befolgen von Aufforderungen, sichtbare Befunde —
aus der Mock-Physiologie beim Eintreffen. Nach der eigenen Zuordnung (rot/gelb/grün/schwarz) folgt die Auswertung gegen
mSTaRT mit Unter- und Übertriage, Zeit je Person und Hinweisen auf später auffällige Verletzungen (Nachsichtung) und
gehfähige Schwerverletzte. Jede Person lässt sich danach im Schockraum behandeln. `Data/Triage.cs` und `engine.js`
rechnen dasselbe (Abgleich in `run_parity.sh`); in der Unfall-Sandbox steht die mSTaRT-Kategorie neben jeder Person
des Szenarios.

## Pulse anbinden

1. *Pulse Physiology Engine* aus dem Unity Asset Store (kostenlos) importieren.
2. *Project Settings › Player › Scripting Define Symbols*: `NOTFALLSIM_PULSE` hinzufügen.
3. Alle mit `VERIFY` markierten Stellen in `PulsePhysiologyAdapter.cs` gegen die C#-HowTo-Beispiele
   der importierten Version prüfen (die API hat sich zwischen Pulse-Versionen geändert, v. a. bei `SEHemorrhage`).
4. Im `SimulationManager` Engine = Pulse wählen. Schlägt die Initialisierung fehl, fällt das Spiel auf den Mock zurück.

Erstes Validierungsexperiment: dasselbe Szenario mit Mock und Pulse laufen lassen, Verläufe
(HF, RR, Blutvolumen über die Zeit) als CSV exportieren und gegen die ATLS-Schockklassen vergleichen.

## Bekannte Grenzen des Mock-Modells

Keine Gerinnung, Hämodilution, Azidose oder Hypothermie; Kristalloide wirken mit festem Anteil von 30 %;
Stillstand ist irreversibel. Der Mock ist Lehr- und Testwerkzeug, nicht das Realismusziel.

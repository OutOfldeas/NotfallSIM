# Literaturnotizen

Stand: 27.10.2026 · Datenbank-Version 0.6.0 · Maßnahmen v0.6.0 · Bildgebung v0.1.0

Hier steht, worauf die Zahlen im Modell beruhen und wie belastbar sie sind.
Jede Änderung an `injuries.json` oder an den Modelltabellen sollte hier nachvollziehbar sein.

## Parameter im Überblick

| Parameter | Wert im Modell | Belastbarkeit | Grundlage |
|---|---|---|---|
| Blutvolumen | 70 mL/kg (♂), 65 mL/kg (♀) | gut | Lehrbuchwert |
| Vitalwerte je Schockklasse (Lehrbuchmodus) | ATLS-Tabelle, interpoliert | Lehrbuch; real oft anders | ATLS 10th ed.; Kritik s. u. |
| Vitalwerte je Schockklasse (Realitätsmodus) | HF 84–97, RRsys 135–92 | Mittelwerte belegt, Zuordnung genähert | Mutschler 2013 (TR-DGU) |
| Individuelle Streuung (Realitätsmodus) | HF ±12, Reaktionsstärke ×0,5–1,5, RRsys ±10 | geschätzt | didaktisch |
| Betablocker | HF-Anstieg ×0,25 | qualitativ gut, Faktor geschätzt | didaktisch |
| Alter ≥ 65 (Realitätsmodus) | RRsys +15 mmHg (vorbestehende Hypertonie) | geschätzt | didaktisch |
| Base Excess je Klasse | 0 / −2 / −6 / −10 / < −10 mmol/L | gut | ATLS 10th ed.; Mutschler 2013 |
| Laktat | 1,0 → 9,0 mmol/L | geschätzt | didaktisch, an BE gekoppelt |
| Hb | aus Erythrozytenmasse / Blutvolumen; Start 14,5 (♂) bzw. 13,0 g/dL (♀) | Prinzip gut, Zahlen Lehrbuch | Verdünnungsphysiologie |
| EK | Hämatokrit 0,6 | Größenordnung plausibel | gegen Querschnitts-Leitlinie Hämotherapie prüfen |
| HCO₃⁻, pCO₂, pH | HCO₃⁻ ≈ 24 + BE; Winters-Formel; Henderson-Hasselbalch | Lehrbuchphysiologie | Standardformeln |
| Kalium | +0,6 mmol/L je 0,1 pH unter 7,40 | Faustregel | Lehrbuch |
| Ionisiertes Calcium | −0,06 mmol/L je 300 mL EK oder FFP (Citrat); CaCl₂ 1 g +0,2 | Richtung gut (Webster 2016), Größe geschätzt | s. Letale Trias |
| Körpertemperatur | Wärmebilanz mit 2,98 kJ/(kg·K); Auskühlung 0,5 °C/h (Narkose ×2), Wärmeerhalt +0,5 °C/h | Physik gut, Raten geschätzt | Xu 2022; Sessler 2008 |
| Gerinnung | Faktoren/Fibrinogen nach Verdünnung, × Temperatur, pH, Calcium | Mechanismen belegt, Kopplung geschätzt | s. Letale Trias |
| Fentanyl, Ketamin, Propofol | RR, HF, Atemdepression über die Zeit; im Schock stärker | Richtung gut, Größe teils belegt | s. Letale Trias |
| Glukose | 110 → 200 mg/dL mit der Schockschwere | geschätzt | didaktisch |
| Noradrenalin | RRsys +20, RRdia +12 mmHg; mehr Druck = mehr Blutfluss aus Läsionen | Richtung gut, Größe geschätzt | Rossaint 2023 (Indikation), Wirkung didaktisch |
| Akutes Subduralhämatom | GCS ca. 12 bei Ankunft, GCS ≤ 8 nach ca. 12 min | geschätzt | didaktisch |
| Präklinischer Blutverlust (Polytrauma) | 1,5 L bei ca. 60 min Rettungszeit | plausibel | TR-DGU: Ø 66 min bis Schockraum |
| Femurschaft, Blutverlust | max. 1000 mL, 20 mL/min | mäßig | Lieurance 1992 (Sekundärquelle) |
| Becken instabil, Blutverlust | max. 3000 mL, 150 mL/min | schwach (geschätzt) | Plausibilisiert über Transfusionsbedarf (Devaney 2023) |
| Beckengurt-Effekt | Blutungsrate × 0,5 | schwach | Widersprüchliche Beobachtungsstudien |
| Kristalloid, intravasal | 30 % des Volumens | grob | Vereinfachung, in Pulse realistischer |
| Spannungspneu, Verlauf (spontan atmend) | früh Hypoxie, Hypotonie ab 60 % Spannung | qualitativ gut, zeitlich geschätzt | Roberts 2015 |
| Nadeldekompression, Erfolg | 57 % | mäßig (sehr heterogene Daten) | Ahmad 2025 (Versagerrate ca. 43 %) |
| SHT, Verlauf | luzides Intervall, GCS 8 nach ca. 15 min, Einklemmung nach ca. 20 min | geschätzt | Lehrbuchbild Epiduralhämatom |
| SHT, sekundäre Hirnschädigung | Progression ×2 bei RRsys < 90 oder SpO2 < 90 | qualitativ gut, Faktor geschätzt | Chesnut 1993 |
| Beatmung bei Spannungspneu | Progression ×3 | qualitativ gut, Faktor geschätzt | Roberts 2015 |
| Kraniotomie, Zeit bis Wirkung | 10 min | geschätzt | didaktisch; reale Intervalle prüfen |

## Wichtigste Erkenntnisse

**ATLS-Schockklassen bilden die Realität nur begrenzt ab.**
Auswertungen des TraumaRegister DGU zeigen, dass echte Traumapatienten bei zunehmendem Blutverlust kaum tachykard werden.
In der Base-Deficit-Klassifikation von Mutschler et al. (16.305 Patienten) stieg die mittlere Herzfrequenz bei Klinikaufnahme nur von etwa 86 auf 97/min, der systolische Druck fiel von etwa 133 auf 95 mmHg.
Relevante Hypotonie trat nur in der schwersten Klasse auf. Die Massivtransfusionsrate stieg von 5 % auf 52 %, die Letalität von 7 % auf 52 %.
Eine weitere Auswertung zur analogen präklinischen PHTLS-Einteilung (46.689 Patienten) ordnete nur rund ein Viertel der Patienten anhand von HF, RR und GCS gemeinsam korrekt einer Klasse zu.

Konsequenz für NotfallSIM: Der Mock zeigt bewusst das Lehrbuchbild, damit die Schockklassen erlernbar sind.
Für mehr Realismus wäre ein zweiter Modus sinnvoll, der sich an den Registerdaten orientiert, plus der Base Excess als zusätzlicher Laborwert.

**Realitätsmodus: so ist er gebaut.**
Grundlage sind die mittleren Aufnahmewerte je Base-Deficit-Klasse aus dem TraumaRegister DGU (Mutschler et al. 2013): HF 86/90/96/97/min, RRsys 133/125/113/95 mmHg.
Die BD-Klassen werden über die ATLS-10-Zuordnung des Base Excess (0 bis −2 / −2 bis −6 / −6 bis −10 / unter −10 mmol/L) näherungsweise auf die Blutverlustklassen abgebildet. Das ist eine Annäherung: Registerpatienten haben oft Begleitverletzungen, Schmerzen und präklinische Therapie.
Dazu kommen individuelle Streuung sowie Alter und Betablocker. Bei 35 % Blutverlust zeigt der Lehrbuchmodus HF 128 und RR 100/72; im Realitätsmodus liegt die HF im Mittel bei 95 (Spanne 78–111) und der RRsys bei 112. Eine 76-jährige Patientin unter Betablocker hat bei gleichem Verlust HF 82 und RR 134/81 — ein „unauffälliger“ Monitor bei manifestem Schock.
Der Base Excess verhält sich in beiden Modi gleich. Das ist die Kernbotschaft: Er deckt den Schock auf, wenn die Vitalwerte es nicht tun.

**BGA: Das Hb ist im akuten Blutverlust kein Schockmarker.**
Wer Vollblut verliert, verliert Erythrozyten und Plasma im gleichen Verhältnis; das Hb bleibt zunächst gleich. Es fällt erst durch Verdünnung, also durch Infusionen und die transkapilläre Rückfüllung über Stunden. Das Modell bildet das ab: Bei 27 % Blutverlust ohne Infusion zeigt die BGA Hb 14,5 g/dL, aber BE −5,3 und Laktat 3,0 mmol/L. Kristalloide senken das Hb, Erythrozytenkonzentrate heben es und senken das ionisierte Calcium (Citrat).
Die Säure-Basen-Werte folgen Standardphysiologie: metabolische Azidose aus dem Basendefizit, respiratorische Kompensation nach der Winters-Formel beim spontan atmenden Patienten, Hyperkapnie bei ungeschütztem Atemweg (SHT mit GCS ≤ 8), Normoventilation nach Intubation.
Nicht modelliert: transkapilläre Rückfüllung, Hyperkaliämie durch Massivtransfusion, Hypothermie und Gerinnungswerte.

**Beckengurt: plausibel, aber schwach belegt.**
Eine BestBETs-Übersicht fand nur kleine Beobachtungsstudien.
Croce et al. (2007, n = 186) berichteten deutlich weniger Transfusionen mit Beckengurt (24 h: 4,9 vs. 17,1 EK) gegenüber externem Fixateur, aber keinen signifikanten Unterschied in der Letalität.
Ghaemmaghami et al. (2007, n = 237) fanden weder bei Transfusionen noch bei Letalität einen Unterschied.
Der Faktor 0,5 im Modell ist deshalb eine didaktische Setzung, keine Messgröße.

**Femurschaftfraktur: weniger Blutverlust als oft gelehrt.**
Lieurance et al. (1992, n = 53, isolierte Frakturen) schätzten den präoperativen Verlust auf durchschnittlich etwa 740 mL, gesamt inklusive OP auf etwa 1,2 L.
Ein Patient mit isolierter Femurfraktur und Hypotonie hat daher sehr wahrscheinlich eine zweite Blutungsquelle. Das ist auch ein gutes Lernziel.

**Instabile Beckenringverletzung: nur ein Teil blutet relevant.**
Devaney et al. (2023) beschreiben 144 operativ versorgte instabile Beckenringverletzungen. Etwa ein Drittel war im traumatischen Schock und erhielt dann median 6 EK in 24 Stunden.
Direkte Daten zum Blutverlust über die Zeit fehlen, die Kinetik im Modell bleibt eine Schätzung.

**Spannungspneumothorax: Beatmung verändert das Bild grundlegend.**
Eine systematische Übersicht (Roberts et al. 2015) zeigt zwei unterschiedliche Verläufe.
Spontan atmende Patienten waren nur in etwa der Hälfte der Fälle hypoxisch, und Hypotonie oder Stillstand traten deutlich seltener auf.
Unter Beatmung waren über 90 % hypoxisch, Hypotonie und Stillstand waren um ein Vielfaches wahrscheinlicher und traten oft innerhalb von Minuten ein.
Der Mock bildet vorerst den spontan atmenden Patienten ab: zuerst Hypoxie, Tachypnoe und Tachykardie, Blutdruckabfall spät.
Der beatmete Verlauf ist ein eigenes Szenario für Phase 2, z. B. „Verschlechterung nach Intubation“.

**Nadeldekompression versagt häufig.**
Eine Meta-Analyse (Ahmad et al. 2025) fand eine kombinierte Versagerrate von etwa 43 %. Die Nadellänge war wichtiger als der Punktionsort.
ATLS empfiehlt den 4./5. ICR zwischen vorderer und mittlerer Axillarlinie, das ETC weiterhin den 2. ICR medioklavikulär.
Im Spiel versagt die Punktion daher zufällig in etwa 4 von 10 Fällen. Lernziel: Erfolg prüfen und die Thoraxdrainage anlegen.

**Schädel-Hirn-Trauma: Sekundärschäden vermeiden ist der Kern.**
In der klassischen Auswertung von Chesnut et al. (1993, 717 Patienten mit schwerem SHT) hatten 34,6 % eine Hypotonie (RRsys < 90 mmHg); sie war mit einer um 150 % höheren Letalität verbunden. Hypoxie war unabhängig davon mit schlechterem Outcome assoziiert.
Die S3-Leitlinie (Stand 2011) fordert beim SHT Normoxie, Normokapnie und Normotonie (GoR A) und einen RRsys nicht unter 90 mmHg (GoR B); die permissive Hypotension gilt bei ZNS-Verletzung als kontraindiziert. Die Brain Trauma Foundation empfiehlt sogar höhere Werte (RRsys ≥ 110 mmHg bei 15–49 Jahren).
Daraus entsteht ein didaktisch wertvoller Zielkonflikt für spätere Kombinationsszenarien: Beckenblutung verlangt permissive Hypotension, das SHT verbietet sie.
Ein luzides Intervall ist kein verlässliches Zeichen: In einer Serie von 146 operierten Epiduralhämatomen (Kinder) trat es nur bei etwa 37 % auf.

**Polytrauma: der Zielkonflikt beim Blutdruck.**
Die europäische Blutungsleitlinie (Rossaint et al. 2023) empfiehlt ohne Hirnverletzung eine restriktive Volumentherapie mit RRsys 80–90 mmHg bis zur Blutstillung (Grade 1B), beim schweren SHT (GCS ≤ 8) dagegen einen MAD ≥ 80 mmHg (Grade 1C). Reicht die Volumentherapie nicht, soll Noradrenalin ergänzt werden (Grade 1C); Tranexamsäure so früh wie möglich, spätestens 3 h nach Trauma (Grade 1A).
Das Polytrauma-Szenario (akutes Subduralhämatom, instabiles Becken, Femur- und Rippenfrakturen, 1,5 L präklinischer Blutverlust) setzt genau das um: Ein eigenes Zustandsereignis meldet MAD < 80 bei GCS ≤ 8, und die Bewertung verlangt null solche Episoden. Noradrenalin hebt im Modell den Druck, erhöht aber über den höheren MAD auch den Blutverlust — es ersetzt keine Blutstillung.
Durchgespielte Strategien: unbehandelt Stillstand nach ca. 19 min; nur Blutungsversorgung ohne Atemweg und Neurochirurgie Stillstand nach ca. 24 min; vollständige Versorgung mit CT im Schockraum überlebt, mit CT in der Radiologie nur knapp und mit Hypoxie im CT.

## Bewertungskriterien im Debriefing

Die Kriterien stehen im Feld `assessment` der Szenario-Dateien. Belegt ist meist nur *dass* und *in welcher Reihenfolge* gehandelt werden soll; konkrete Minutenwerte geben weder Leitlinie noch Studien vor. Die Minuten bleiben daher didaktische Setzungen, sind aber jetzt an belegten Ankern ausgerichtet.

| Szenario | Ziel | Zeit | Kritisch | Anker |
|---|---|---|---|---|
| Becken | Sauerstoff | 2 min | nein | ABCDE-Logik |
| Becken | Becken untersucht | 3 min | nein | ABCDE-Logik |
| Becken | Oberschenkel untersucht | 5 min | nein | ABCDE-Logik |
| Becken | Beckengurt | 5 min | ja | S3 (GoR A); vor CT, die im Mittel ca. 22 min nach Aufnahme erfolgt (TR-DGU 2016) |
| Becken | Blutprodukte | 10 min | ja | Letalität steigt pro Minute Verzögerung (Duchesne 2024: OR 1,11/min) |
| Becken | Tranexamsäure | 10 min | nein | S3 (GoR A): früh, spätestens 3 h nach Trauma |
| Becken | Kristalloide max. 1000 mL | – | nein | S3 (GoR B): restriktiv, RRsys ca. 90 mmHg; ATLS: 1 L Initialbolus |
| Thorax | Sauerstoff | 2 min | nein | ABCDE-Logik |
| Thorax | Thorax untersucht | 2,5 min ab Beginn | nein | S3 (GoR B): klinische Diagnose |
| Thorax | Entlastung | 6 min ab Beginn | ja | Sofort nach klinischer Diagnose; im Modell SpO2 < 90 % nach ca. 6 min |
| Thorax | Thoraxdrainage | 15 min ab Beginn | ja | Nadel versagt in ca. 43 % (Ahmad 2025) |
| SHT | Sauerstoff | 2 min | nein | Normoxie (S3, GoR A) |
| SHT | GCS und Pupillen geprüft | 3 min | nein | ABCDE-Logik |
| SHT | Neurostatus nach Eintrübung erneut geprüft | 2 min ab GCS ≤ 13 | nein | ABCDE-Logik |
| SHT | Neurochirurgie eingebunden | 4 min ab GCS ≤ 13 | ja | Eintrübung nach luzidem Intervall = Notfall |
| SHT | Atemweg gesichert | 3 min ab GCS ≤ 8 | ja | S3: GCS ≤ 8 intubieren (innerklinisch GoR A) |
| SHT | Osmotherapie | 3 min ab Anisokorie | nein | S3, GoR 0 |
| SHT | Keine Hypoxie | 0 Episoden | ja | Chesnut 1993; S3, GoR A |
| SHT | Keine Hypotonie | 0 Episoden | ja | Chesnut 1993; S3, GoR B |
| Polytrauma | Beckengurt / Blut / TXA | 5 / 10 / 10 min | ja / ja / nein | wie Beckenszenario; Rossaint 2023 |
| Polytrauma | Atemweg bei GCS ≤ 8 | 3 min ab GCS ≤ 8 | ja | S3, GoR A |
| Polytrauma | Keine Hypoxie | 0 Episoden | ja | Chesnut 1993 |
| Polytrauma | MAD ≥ 80 beim schweren SHT | 0 Episoden | ja | Rossaint 2023, Grade 1C |
| Polytrauma | Bildgebung Kopf | 15 min | nein | didaktisch |
| Polytrauma | Neurochirurgie nach CT | 5 min ab CT-Befund | ja | didaktisch |
| Polytrauma | Kein CT-Transport im Schock | 0 | nein | ATLS; S3, GoR B |
| Zufallsfälle (alle) | Wärmeerhalt begonnen | 15 min | nein | letale Trias; Rossaint 2023; Zeitziel didaktisch |
| Zufallsfälle (alle) | BGA abgenommen (Gerinnungslabor zählt nicht) | 10 min | nein | Mutschler 2013 |
| Offene Unterschenkelfraktur, Amputation | Antibiose | 60 min | nein | Lack 2015 (> 66 min Risikofaktor) |
| Instabiles Becken | Kein transurethraler Blasenkatheter | 0 | nein | Harnröhrenverletzung möglich (ATLS) |

Änderungen in v0.4: Beim Thoraxtrauma zählen die Ziele jetzt ab Beginn des Spannungspneus statt ab Szenariostart. Kristalloid ist jetzt eine balancierte Vollelektrolytlösung (S3, GoR A: keine isotone NaCl-Lösung). Tranexamsäure ist als Maßnahme und Ziel dazugekommen.

**Bessere Datenquellen für echte Zeitziele:** die aktuellen Jahresberichte des TraumaRegister DGU (Schockraumintervalle), die Langfassung der S3-Leitlinie auf MAGICapp und ein Expertenkonsens erfahrener Schockraumleiter (z. B. Delphi-Befragung).

## Unfallmechanismen und Zufallsfälle

`mechanisms.json` beschreibt fünf Mechanismen (PKW frontal, PKW seitlich Fahrerseite, Motorrad, Fußgänger, Sturz > 3 m). Je Mechanismus stehen dort Alters- und Geschlechtsverteilung, Geschwindigkeit bzw. Sturzhöhe, Rettungszeit und die möglichen Verletzungen mit Wahrscheinlichkeit, Schweregrad und Beginn. Der Generator (`ScenarioGenerator.cs`, gleich in `web/engine.js`) zieht daraus einen Fall:

- Jede Verletzung wird unabhängig mit ihrer Wahrscheinlichkeit gezogen. Ausschlussgruppen verhindern Unsinn (höchstens ein raumforderndes Hämatom, höchstens ein parenchymatöses Abdominalorgan).
- Ohne Gurt steigen beim PKW Kopf- und Femurverletzungen (Multiplikator je Verletzung).
- Fälle ohne kreislauf- oder hirnrelevante Verletzung werden neu gezogen.
- Präklinischer Blutverlust ≈ Σ (Blutungsrate × Schweregrad) × Rettungszeit × 0,2, höchstens 2000 mL. Der Faktor 0,2 steht für Hypotonie, Tamponade und präklinische Kompression; didaktische Setzung.
- Bewertungsziele kommen aus Vorlagen je Verletzung (`criteria` in `injuries.json`) plus Basiszielen (O₂, BGA, kein CT-Transport im Schock). Doppelte Ziele zählen einmal.
- Gleicher Seed ergibt in Unity und im Browser denselben Fall (Mulberry32-Zufallsgenerator; in der Parität geprüft).

**Evidenzstand: Entwurf.** Die Wahrscheinlichkeiten sind didaktische Setzungen nach typischen Verletzungsmustern (Lehrbuchwissen zur Kinematik), nicht aus Registerdaten berechnet. Qualitativ belegt:

| Aussage | Quelle |
|---|---|
| Seitenkollisionen verursachen einen großen Teil der Abdominalverletzungen; Leber und Milz am häufigsten betroffen | Yoganandan 2000 (22) |
| Hochrisiko-Mechanismen (Sturz > 3 m, Fußgänger/Zweirad mit hoher Geschwindigkeit, Herausschleudern, Intrusion) als Triagekriterium | Newgard 2022 (23) |
| Mit der Sturzhöhe steigt das Risiko schwerer Thorax- und Beckenverletzungen | J Clin Med 2021 (24), nur Titel/Abstract |

Mit Musterversorgung überleben im Test 39–40 von 40 Fällen je Mechanismus; die Ausnahmen sind Kombinationen aus schwerem SDH, Becken- und Abdominalblutung mit hohem präklinischem Verlust. Ohne Versorgung überleben 5–15 von 40.

Neue Verletzungen in v0.7: Milzruptur, Leberlazeration (je ca. 90–100 mL/min, Tamponade bei 2,5 L) und offene Unterschenkelfraktur mit arterieller Blutung (120 mL/min ohne Tamponade, Tourniquet stoppt sie). Neue Maßnahme: Notfall-Laparotomie (stillt Milz- und Leberblutung nach 15 min). Alle Raten sind Spielwerte.

## Diagnose-Modus

Jede Untersuchung liefert einen ausformulierten Befund: in verletzten Regionen die klinischen Befunde der Verletzung (ab ihrem Beginn), sonst einen Normalbefund aus `findings.json` (Secondary Survey nach ATLS). Der Spieler setzt Verdachtsdiagnosen aus allen Verletzungen der Datenbank. Bewertet wird der Stand am Ende:

- **erkannt:** Verletzung lag vor und war am Ende vermutet (mit Zeitpunkt des Verdachts)
- **übersehen:** lag vor, nicht vermutet. Hinweise: Region nicht untersucht; keine durchgeführte Bildgebung, die sie zeigt
- **falscher Verdacht:** vermutet, lag aber nicht vor

**Dynamische Befunde** (`dynamicFindings`): Ein Befund erscheint nur unter Bedingungen — Schwere der Verletzung (Mock-Level 0..1), Blutverlust aus der Verletzung, Gesamtblutverlust, vor oder nach einer Maßnahme (optional mit Verzögerung). Beispiele: Gestaute Halsvenen beim Spannungspneu erst ab Level 0,5 und nur bei < 15 % Blutverlust, sonst flach; Trachealverlagerung ab 0,8; nach der Drainage nur noch der Drainagebefund; Distension des Abdomens ab 800 mL Verlust aus Milz oder Leber; nach dem Beckengurt keine erneute Stabilitätsprüfung. Alle Schwellen sind didaktische Setzungen.

**Differenzialdiagnosen** (`differentials.json`): Hämatothorax, Perikardtamponade, Aortenverletzung, Lungenkontusion, Nierenverletzung, Darm-/Mesenterialverletzung, instabile Wirbelsäulenverletzung, diffuse axonale Schädigung. Sie stehen ununterscheidbar zwischen den Verletzungen. Bei falschem Verdacht zeigt das Debriefing, was dagegen sprach — bevorzugt das Argument zur tatsächlich vorliegenden Verletzung (z. B. Hämatothorax vs. Spannungspneu: hypersonorer statt gedämpfter Klopfschall). Bei falschem Verdacht auf eine modellierte Verletzung nennt es deren fehlende Leitbefunde.

Die Diagnosebewertung steht getrennt von den Behandlungszielen. Im Browser-Prototyp zeigt das Protokoll nicht mehr an, wann eine Verletzung aktiv wird (das hätte die Diagnose verraten).

## Unfall-Sandbox: Verletzungskriterien

Die Sandbox misst am Ragdoll wie an einem Crashtest-Dummy und übersetzt die Werte über Risikokurven in Verletzungen der Datenbank (`injury_risk.json`). Mehrere Messwerte für dieselbe Verletzung werden als 1 − Π(1 − p) kombiniert; der Schweregrad wächst mit dem Risiko.

**Messtechnik wie beim Dummy:** Physikschritt 0,1 ms (10 kHz). Die Physik läuft dafür als manuelle Simulation (`Physics.Simulate`) getrennt von der Anzeige; abgespielt werden danach die aufgezeichneten Posen (alle 2 ms) — Echtzeit mit 10 000 Physikschritten pro Sekunde wäre nicht zu schaffen. Alle Kanäle werden mit dem Kanalfilter nach SAE J211 / ISO 6487 gefiltert (Butterworth, vor- und rückwärts): Kopf CFC 1000, Brustwirbelsäule CFC 180, Brustkorbdeflexion CFC 600, Halskraft CFC 1000, Halsmoment CFC 600, Femur und Kontaktkräfte CFC 600.

**Brustkorb:** Vor dem Thorax sitzt eine Sternum-Platte (0,45 kg). Aufbau nach Lobdell (1973; Parameter bei Thunnissen 1994), Federn und Dämpfung an Kent et al. (2004, Stempel ≈ 1 m/s: 1,14 kN bei 4,6 cm) und die Pendelstöße mit 5–7 m/s angepasst: 6,2 kN/m, ab 42,6 mm zusätzlich 115 kN/m, Dämpfungskraft 315·v^1,72 N; Anschlag bei 120 mm (Annahme). Vom Schultergurt drückt die Hälfte der Kraft auf das Sternum (Kent 2004: Schräggurt 2,28 kN für dieselbe Eindrückung). Risiko der Eindrückung nach Kent & Patrie (2005). Daraus: Deflexion und Viscous Criterion (Brustkorbtiefe 0,229 m wie Hybrid III).

**Hals und Femur:** Kraft und Moment im Kopf-Rumpf-Gelenk ergeben Nij (Intercepts FMVSS 208, 50. Perzentil Mann: Zug 6806 N, Druck 6160 N, Flexion 310 Nm, Extension 135 Nm). Die axiale Femurkraft kommt aus dem rechten Hüftgelenk.

**Halsprüfung (`halsprobe` im Testlauf, 23.12.2026):** Kopf und Hals des Ragdolls am Pendel wie beim Hybrid III (49 CFR 572.33 [147]). Beugung 73,9° bei 103 Nm (Vorgabe 64–78°, 88–108 Nm), Streckung 83,2° (81–106°) bei 55 Nm; alle zwölf Grenzen der Vorschrift eingehalten. Grundsteifigkeit und Beugeanschlag sind daran abgestimmt, der Streckanschlag der Kopfgelenke folgt Leichenversuchen (Versagen bei 49,5 ± 17,6 Nm und 42,4 ± 8,0°, Nightingale 2007 [148]). Seitneigung wie Beugung (**Annahme**).

**Schulter (`RagdollBuilder.SoftShoulder`):** Der Schultergürtel gibt mit 60 kN/m nach. Grundlage: Schlittenversuche mit Leichen gegen eine ungepolsterte Wand (Koh 2001 [149]) — 3,3 kN bei 6,7 m/s, 5,5 kN bei 9 m/s, Abstand BWK 1 zur Wand 88–154 mm kürzer (alle Versuche), rund 25 mm davon Weichteile. Dämpfung 300 Ns/m und Anschlag bei 12 cm sind **Annahmen**. Prüfung in Unity, Fall auf die Seite: 9 m/s → 5–5,5 kN und 108 mm; 6,7 m/s → 4,6 kN und 88 mm (etwas zu steif). Caupp 2014 [150] fand bei 4,5 m/s eine steifere Schulter, 135 ± 59 kN/m (vier Leichen; Weg zwischen beiden Schulterhöhen gemessen). Das Modell folgt Koh, die Abweichung ist offen.

**Airbag (`AirbagGas.cs`):** Gassack mit einheitlichem Druck und Energiebilanz; das Gas entweicht durch zwei Öffnungen, der Insasse verdrängt Volumen, Kraft = Überdruck × Auflagefläche. Maße eines Mittelklassewagens nach Lu & Chan 2005 [151] (Stoffkreis 660 mm, zwei Öffnungen mit 38 mm, 152 kPa im geschlossenen Prüfbehälter; Workshop-Beitrag, **nicht begutachtet**). Aufgeblasen 50 cm breit, 30 cm tief, 44 Liter (Form eines Folienballons). **Annahmen:** Prüfbehälter 60 Liter, Gas 500 K, Ausflussbeiwert 0,7, Gasgenerator liefert 40 ms, höchstens 0,13 m² Auflage; Beifahrersack 110 Liter. PKW frontal 50 km/h: Spitze 59 kPa.

**Gurt (`BeltStrap.cs`):** Schulter- und Beckengurt als Bänder mit 140 kN/m und Gurtlose, Verlust nach Hunt & Crossley 1975 [152]: F = k·s·(1 + λ·ṡ). Die Dämpfung wächst mit der Dehnung, das Band setzt daher weich ein. λ = 0,08 s/m ist eine **Annahme**.

| Messwert | Grenzwert | Kurve | Status |
|---|---|---|---|
| HIC15 (CFC 1000) | 700 (FMVSS 208) | AIS3+ = Φ((ln HIC − 7,45231) / 0,73998), veröffentlicht | Zuordnung HIC15/HIC36 im Original prüfen |
| Nij | 1,0 (FMVSS 208) | log-logistisch, ≈ 22 % AIS3+ bei 1,0 | didaktisch; noch keiner Verletzung zugeordnet |
| Brustkorbdeflexion | 63 mm (FMVSS 208) | log-logistisch, x50 55 mm | didaktisch; Laituri 2005 übernehmen |
| Viscous Criterion | 1,0 m/s (ECE R94) | log-logistisch durch VC 1,0 m/s ≈ 25 % AIS4+ (Lau & Viano 1986) | Ankerpunkt veröffentlicht, Form didaktisch |
| Brustbeschleunigung, 3-ms-Clip (CFC 180) | 60 g (FMVSS 208) | log-logistisch, x50 75 g | didaktisch |
| Kontaktkraft Thorax / Abdomen / Becken, 3 ms | – / 2,5 kN / 6 kN (Euro NCAP, Seite) | log-logistisch | didaktisch; Abdomen nur noch Anzeige |
| Stauchung Leber / Milz, Querdehnung Nieren | Versagensdehnung des Gewebes | Normalverteilung der Versagensdehnung (Organmodell, siehe unten) | aus Gewebedaten hergeleitet |
| Axiale Femurkraft | 10 kN (FMVSS 208) | log-logistisch, x50 11 kN | didaktisch |
| Kontaktkraft Ober-/Unterschenkel, 3 ms | – | log-logistisch | didaktisch |
| Seitliche Biegung Knie (Valgus/Varus) | 15° (EEVC WG17, Beinimpaktor) | Weibull, x50 17°, Form 5 (≈ 30 % bei 15°) → Kapsel-Band-Verletzung | Grenzwert veröffentlicht (Kajzer 1997: Biegung/Scherung), Kurve Annahme |
| Überstreckung Knie | – | Weibull, x50 25°, Form 4 → Kapsel-Band-Verletzung | Annahme, keine Toleranz gefunden |
| Überdehnung Schulter über den Bewegungsumfang | – | Weibull, x50 25°, Form 3 → Schulterluxation | Annahme |

**Gelenkwinkel (`JointStops.cs`):** relative Drehung des Kind- gegen das Elternsegment gegenüber der Lage beim Anlegen des
Gelenks (darauf beziehen sich die Grenzen des ConfigurableJoint), als Drehvektor zerlegt in Beugung (axis), Drehung um die
zweite Achse (Knie: seitliche Biegung) und um die dritte. Die weichen Anschläge (Knie seitlich 5°, Schulter ±100°/80°)
bremsen weiter nur; wie weit sie überschritten werden, geht in die Risikokurven. Vorzeichen der Beugung (welche Seite
Überstreckung ist) in Unity prüfen: Minimum und Maximum am rechten Knie stehen im Protokoll.

### Muskeltonus und Abstützen (`muscle_tone.json`)

Im Ragdoll hält jedes Gelenk die Ausgangshaltung mit einem aktiven Antrieb, dessen Moment auf **Maximalmoment × Aktivierung** begrenzt ist (bei voller Aktivierung nach 20° Auslenkung erreicht). Rechenteil ohne Unity: `MuscleTone.cs`, getestet.

| Gelenk | Maximalmoment Männer / Frauen | Quelle |
|---|---|---|
| Halswirbelsäule (Extension) | 52 / 21 Nm | Vasavada 2001 |
| Rumpf (Extension, je Abschnitt) | 145 / 63 Nm | Unver 2024 (isokinetisch 60°/s) |
| Schulter (Abduktion) | 60 / 43 Nm | Harbo 2012 |
| Ellbogen (Flexion) | 50 / 30 Nm | Harbo 2012 |
| Hüfte (Flexion) | 167 / 101 Nm | Harbo 2012 |
| Knie (Extension) | 265 / 185 Nm | Harbo 2012 (Kontrolle: Anderson 2007 ergibt 230 Nm für 80 kg, 1,80 m) |

Je Gelenk ein Wert, weil der Antrieb keine Richtung unterscheidet: genommen wird die Richtung, die beim Frontalanprall das Einknicken bremst.

**Zustände des Insassen** (Knopf in der Sandbox):
- **Entspannt (unvorbereitet):** Grundtonus 2 % MVC (Ruheaktivität der Halsmuskeln liegt unter 1 %; Kempter 2023), Reflex nach **150 ms** (Muskelantwort bei Probanden 125–200 ms; Kempter 2023, Kumar 2005), Anstieg in 50 ms (geschätzt) auf **75 % MVC** (höchste Aktivierung in Schlittenversuchen; Kumar 2005).
- **Angespannt (abgestützt):** 75 % MVC von Beginn an. In Probandenversuchen hob Abstützen die Thoraxkompression bei leichtem Frontalanprall praktisch auf (Kemper 2010).
- **Bewusstlos:** nur passiver Gelenktonus. Gilt auch für die Kalibrierung gegen Crashtests (Dummys haben keine Muskeln).

**Was daraus folgt:** Ein Frontalcrashpuls dauert etwa 100–150 ms — der Reflex des unvorbereiteten Insassen kommt also erst gegen Ende der Hauptbelastung. Den Unterschied macht vor allem, wer sich vorher abstützt (Halsbelastung, Kopfbewegung, Femur/Becken beim Abstützen am Fußraum).

**Grenzen:** keine Kraft-Längen- und Kraft-Geschwindigkeits-Beziehung (Hill), keine getrennten Beuger/Strecker, Rumpfwerte isokinetisch statt isometrisch, keine Skalierung auf Körpergröße und -gewicht (die Bezugswerte der Probanden fehlen in den ausgewerteten Daten). Noch nicht in Unity geprüft.

### Organbelastung beim Bauchanprall (`organ_model.json`)

Milzruptur und Leberlazeration entstehen in der Sandbox nicht mehr aus einer pauschalen Kraftkurve, sondern aus der Dehnung des Organs im Vergleich zur Belastbarkeit seines Gewebes (`tissues.json`). Kette in `OrganMechanics.cs` (ohne Unity, getestet):

1. **Eindrückung:** Kontaktkraft am Abdomen (Summe der Kontakte, CFC 600) geteilt durch die dynamische Bauchsteifigkeit **27 kN/m** — Leichenversuche mit starrem Stab bei 6,3 m/s (Hardy et al. 2001; Cavanaugh et al. 1986: 21 kN/m).
2. **Kompression C** = Eindrückung / Bauchtiefe (frontal) bzw. Bauchbreite (seitlich, |lateral| > 0,3). Maße aus dem eigenen Anatomiemodell (BodyParts3D, Rumpfhaut auf Höhe LWK 1: Tiefe 0,226 m, Breite 0,289 m bei 1,651 m Körperhöhe), mit der Patientengröße skaliert. Begrenzt auf 80 %.
3. **Lastpfad:** Organe werden gleichmäßig um C gestaucht (Annahme), Organe auf der Gegenseite eines seitlichen Anpralls nicht: Exposition e = clamp(1 + Seite · lateral, 0, 1) — didaktische Setzung, passend zur Felddaten-Verteilung (seitlich nahe Seite: Milz 47 %, Leber 13 % der AIS3+-Abdominalverletzungen; Yoganandan 2000).
4. **Dehnung:** Leber und Milz als wahre Stauchung −ln(1 − e·C), verglichen mit der Kompressions-Versagensdehnung (Kemper et al. 2013 Leber: 0,94 / 0,73 / 0,61 / 0,60; Kemper et al. 2011 Milz: 0,52 / 0,51 / 0,48 / 0,46 bei 0,01 / 0,1 / 1 / 10 s⁻¹). Nieren: keine Druckdaten — Querdehnung bei inkompressiblem Gewebe (1 − C)^−½ − 1 gegen die Zug-Reißdehnung (Siripurapu 2013).
5. **Dehnrate:** wahre Spitzendehnung / Anstiegszeit (ab 5 % der Spitze); Versagensdehnung log-linear zwischen den Messraten interpoliert, außerhalb der nächste Messwert (Anpralle liegen meist über 10 s⁻¹).
6. **Risiko** = Anteil der Spender, deren Gewebe bei dieser Dehnung versagt hätte: Φ((u − 1) / CV) mit u = Dehnung / Versagensdehnung. CV aus den Zugversuchen: Leber 0,10 / 0,30 = 0,33 (Kemper 2010, auch für die Milz verwendet, weil dort je Dehnrate nur Mittelwerte veröffentlicht sind), Niere 0,138 / 0,415 = 0,33.

**Kontrolle gegen Leichenversuche** (Test `Organmodell`):

| Fall | Modell | Literatur |
|---|---|---|
| Seitlich, 44 % Kompression, Milz (nahe Seite) | 78 % Riss | 25 % *kritische* Verletzung (AIS4+) bei 44 % (Viano et al. 1989) |
| Seitlich, 44 % Kompression, Leber (nahe Seite) | 46 % Riss | wie oben |
| 9,6 % Kompression (erster Knickpunkt der Kraftkurve, Hardy 2001) | 1 % | keine Organverletzung erwartet |

Das Modell gibt die Wahrscheinlichkeit für einen Riss *jeden* Grades an; dass sie bei Vianos Toleranzwert über 25 % (nur kritische Verletzungen) liegt, ist deshalb erwartbar. Die Milz versagt früher als die Leber (geringere Versagensdehnung) — passend dazu, dass sie bei seitlichem Anprall das am häufigsten verletzte Organ ist.

**Seit 17.11.2026: Eindrückung aus dem Kontaktmodell.** Mit nachgiebigem Kontakt (Standard) ist die Spitze der Kompression die im Kontakt berechnete Gewebe-Eindrückung des Bauchs (Steifigkeit mit der Tiefe zunehmend, 27 → 63 kN/m, und Dämpfung; Fett nicht mitgezählt, Airbaganteil abgezogen); der zeitliche Verlauf folgt weiter der Kraft (für die Dehnrate). Hardy 2001 maß 27 kN/m bei 6,3 m/s und 63 kN/m bei 9,2 m/s — die statische Rechnung mit 27 kN/m überschätzte schnelle Anpralle stark (Seitenaufprall: 47 % Kompression, Milz 88 %). Kontrolle mit Vianos Pendel (23,4 kg, 15 cm, seitlich), Test `Organmodell`:

| Pendel | Kraft | Kompression Kontaktmodell (statisch) | Milzriss Kontaktmodell (statisch) | Viano et al. 1989 |
|---|---|---|---|---|
| 4,5 m/s | 1,9 kN | 17 % (25 %) | 4 % (13 %) | vor allem Rippenbrüche |
| 6,5 m/s | 2,8 kN | 25 % (36 %) | 12 % (46 %) | vor allem Rippenbrüche |
| 9,4 m/s | 4,8 kN | 33 % (61 %) | 37 % (100 %) | vereinzelt Leber-/Lungenrisse |

Die Kraftgrenze 2,5 kN (ES-2, Seitenaufprall) wird frontal nicht mehr angewendet; frontal steht die Bauchkraft nur noch als Anzeige („Kontaktkraft Abdomen frontal“).

Kraft → Risiko (Körpergröße 1,80 m, frontal): 1 kN → C 15 %, Leber 1 %; 2 kN → 30 %, 11 %; 3 kN → 45 %, 50 %; 4 kN → 60 %, 94 %.

**Grenzen:** Die Kontaktkraft stammt von einem starren Ragdoll, nicht von einem nachgiebigen Bauch — das Modell rechnet die Eindrückung nachträglich aus der Kraft, statt sie zu simulieren. Die Steifigkeit steigt in den Versuchen mit der Geschwindigkeit (63 kN/m bei 9,2 m/s); verwendet wird der Wert bei 6,3 m/s, bei schnellen Anprallen ist die Eindrückung daher eher überschätzt. Gleichmäßige Stauchung aller Organe im Lastpfad, Schutz durch die unteren Rippen und Organbewegung bei Dezeleration (Abriss an Bändern und Gefäßstielen) sind nicht modelliert. Nieren haben noch keine Verletzung in der Datenbank (nur Anzeige).


**Kalibrierung (`calibration.json`):** Referenztests aus NHTSA-Berichten stellt die Sandbox auf Knopfdruck je dreimal nach. Faktor = Referenzwert / Mittel der Sandbox, begrenzt auf 0,25–4, gemittelt über alle Referenzen; danach gilt: angezeigter Wert = Messwert × Faktor. Erste Referenz: NHTSA FMVSS-208-Test 2004, Jeep Liberty, Fahrer (Hybrid III 95. Perzentil): HIC15 575, Brust 46 g, Deflexion 32,5 mm, Nij 0,31. Eine einzelne Referenz ist schwach — weitere Testberichte ergänzen (NHTSA Vehicle Crash Test Database). Faktoren weit weg von 1 bedeuten, dass das Modell selbst nachgebessert werden muss (z. B. Gurt- oder Brustkorbsteifigkeit).

**Grenzen:** Das Ragdoll bleibt ein Mehrkörpermodell aus starren Teilen: keine Weichteile, keine Fahrzeugverformung (Schlittentest mit vorgegebenem Puls), Gelenkgrenzen und Muskeltonus sind Schätzungen.

## Anatomiemodell (Patient, Röntgenblick, Ragdoll-Haut)

Haut, Knochen, Organe und große Gefäße stammen aus **BodyParts3D** (Mitsuhashi et al. 2009, Datenbank des Database Center for Life Science, Japan), einem Modell eines erwachsenen Mannes (Körperhöhe im Modell 1,66 m, im Spiel auf die Patientengröße skaliert). `tools/anatomy/build_anatomy.py` wählt ca. 330 Strukturen aus, vereinfacht sie, vernetzt die Haut neu (Voxel-Hülle, geschlossen) und schreibt `StreamingAssets/NotfallSIM/anatomy/body.bin`.

**Prüfung der Lagebeziehungen** (`tools/anatomy/check_anatomy.py`, 74 Regeln, alle erfüllt): Seiten (Leber, Gallenblase, V. cava inferior rechts; Milz, Magen, Aorta descendens links; Lungenlappen), Höhen (Nieren Th12–L3, rechte tiefer; Nebennieren auf dem oberen Pol; Leberkuppel unter dem Herzen; Trachealbifurkation Th5; Schildknorpel C5; Aortenbifurkation L4; Truncus coeliacus Th12 über A. mesenterica sup./inf.; Harnblase im kleinen Becken, Prostata darunter), vorn/hinten (Ösophagus hinter der Trachea; Nieren retroperitoneal; Pankreas hinter dem Magen; Rektum hinter der Blase; V. renalis sinistra vor der Aorta; V. subclavia vor der A. subclavia), Hals (V. jugularis interna lateral der A. carotis), Extremitäten (N.–A.–V. femoralis von lateral nach medial; N. ischiadicus hinter dem Femur; A. poplitea in der Kniekehle; A. brachialis medial des Humerus; N. radialis im Sulcus; N. ulnaris hinter dem Epicondylus medialis; A. radialis/ulnaris auf ihrer Seite), Rückenmark im Wirbelkanal C1–L1, alle Strukturen innerhalb der Haut, ergänzte Bahnen nicht durch Knochen. Die Lage der BodyParts3D-Organe zueinander stammt aus den Originaldaten; die Prüfung stellt vor allem sicher, dass die Umrechnung nach Unity nichts spiegelt und die ergänzten Bahnen stimmen. Benachbarte Organe berühren sich teils mit wenigen Millimetern Überlappung (Segmentierung der Originaldaten).

**Behobene Fehler (28.10.2026):** Dreiecke waren für Unity nach innen orientiert (Spiegelung bei der Umrechnung), dadurch Atmung an der Rückenseite; Hand-Haut zu 10–30 % am Becken gewichtet (Hände blieben beim Bewegen der Arme zurück); innere Oberarmhaut zu 30–50 % am Thorax (Nerven traten auf der Trage aus der Haut); Rückenmark lag in den Wirbelkörpern; N. ulnaris und A. tibialis posterior teils außerhalb der Haut; ergänzte Bahnen folgten Gelenkbewegungen nicht (jetzt je Segment geteilt); fünf Zungenbeinmuskeln waren als Knochen geführt; viele Bezeichnungen englisch; Arme lagen auf der Trage über den Rand hinaus und schwebten 2 cm über der Matratze.

- **Lizenz:** CC BY-SA 2.1 Japan. `body.bin` ist eine Bearbeitung und steht damit unter derselben Lizenz; Namensnennung im Hauptmenü und im Dateikopf. Der Programmcode ist davon nicht betroffen.
- **Ergänzt, nicht aus BodyParts3D:** Nerven (Rückenmark, Plexus brachialis mit N. medianus, ulnaris, radialis; N. femoralis, N. ischiadicus) und Extremitätengefäße als schematische Röhren entlang anatomischer Landmarken. Das Rückenmark verläuft durch die aus jedem Wirbel bestimmte Kanalmitte (größter umschlossener Freiraum im Querschnitt) von der Medulla oblongata bis L1. Alle Bahnen werden innerhalb der Haut und außerhalb der Knochen gehalten und je Segment geteilt, damit sie Gelenkbewegungen folgen. Verlauf didaktisch, nicht vermessen.
- **Gehirn:** Marklager, Hirnstamm, Kleinhirn, Thalamus und 33 Gyri der Großhirnrinde (BodyParts3D enthält nicht alle Windungen, z. B. fehlt der Okzipitalpol; dort ist das Marklager sichtbar). Abstand Rinde–Kalotte im Median 4 mm.
- **Zwerchfell** aus BodyParts3D (Kuppel auf Höhe der Leberkuppel).
- **Skelett:** 12 Segmente; Gelenkzentren aus den Knochen bestimmt (Hüfte aus dem Acetabulum, Knie zwischen den Femurkondylen usw.). Massen je Segment nach de Leva (1996), getrennt nach Geschlecht. Dieselben Segmente nutzt die Unfall-Sandbox.
- **Atmung:** drei Blendshapes (Thorax rechts, Thorax links, Abdomen). Beim Spannungspneu links hebt sich die linke Seite kaum noch.
- **Verletzungen im Röntgenblick** (`anatomy/anatomy.json`): Zuordnung Verletzung → Strukturen, z. B. Beckenfraktur → Os coxae und Sakrum, Rippenserie links → Rippen 4–7 links. Erst nach Szenarioende sichtbar.

**Überschneidungen (`tools/anatomy/collide.py`):** Die Originaldaten sind getrennt segmentiert; benachbarte Strukturen durchdrangen sich deshalb vor der Bearbeitung an 462 Stellen (Oberflächen schneiden sich um mehr als 0,5 mm) um bis zu 12 mm (z. B. A. subclavia in der Lungenspitze, Thymus im Manubrium, Milz im Magen, Wirbelkörper in der Lunge, V. iliaca communis im 5. Lendenwirbel). Die nachgiebigere Struktur weicht der festeren aus, wie im Körper: Knochen > Arterien > Herz > Venen > Atemwege > Nervensystem > Zwerchfell > Nieren/Harnwege > Prostata > Leber > Milz > Pankreas > Nebennieren > Thymus > Gallenblase > Magen-Darm > Lunge. Die ausweichende Oberfläche wird an der Kontaktstelle verfeinert und entlang ihrer eigenen Innennormalen eingedellt, bis 0,5 mm Abstand bleiben — so entstehen die bekannten Abdrücke (Impressio cardiaca und Sulcus a. subclaviae der Lunge, Impressio renalis der Leber, Rippenabdrücke). Erlaubt bleiben Übergänge, die zusammengehören: Äste eines Gefäßbaums, Mündungen ins Herz, Bronchien und Lungengefäße in der Lunge, Gefäße am Hilus von Milz und Niere, die retrohepatische V. cava, Darmabschnitte untereinander, Niere–Harnleiter–Blase, Rippe–Rippenknorpel–Brustbein. Ergänzte Bahnen werden als Mittellinie um alle Hindernisse und aneinander vorbei geführt (Abstand ≥ Summe der Radien + 0,6 mm). Ergebnis (28.10.2026): 82 Stellen, höchstens 5,8 mm (Thymus am Manubrium), fast alle unter 2,5 mm mit wenigen Ecken — meist am dünnen Zwerchfell und an engen Stellen (Sehnerv im Canalis opticus, Ösophagus an der Trachea). Ergänzte Bahnen: eine Stelle (0,6 mm). Auf der Trage entstehen durch die Armlagerung höchstens 1,3 mm neue Überschneidung (Achselbahnen am Schulterblatt). Formänderung: Organe meist unter 5 % Volumen; stark zusammengedrückt werden dort, wo sich die Originaldaten von zwei Seiten überlappten, die V. iliaca communis sinistra zwischen A. iliaca communis dextra und LWK 5 (31 % Restvolumen; die anatomische May-Thurner-Engstelle), die V. renalis sinistra zwischen Aorta und A. mesenterica superior (58 %; Nussknacker-Position) sowie die flachen Nebennieren (49–57 %). Prüfen mit `collide.crossings()` bzw. `tools/anatomy/check_patient.py`.

**Skelettmuskulatur (28.10.2026, Schritt 1):** 237 Muskeln aus BodyParts3D (Hals, Rumpf, Becken, Arme, Beine; ohne Gesichts-, Hand- und Fußbinnenmuskeln; Interkostalmuskeln und M. transversus thoracis folgen in einem eigenen Schritt, weil die dünnen Platten zwischen 24 Rippen mit dem allgemeinen Verfahren Stunden brauchen). Lateinische Bezeichnungen mit Caput/Pars und Seite. Kleine abgetrennte Segmentierungsreste (< 3 % der Hauptfläche) entfernt. Muskeln sind wie die Haut auf zwei benachbarte Segmente gewichtet (sie ziehen über Gelenke) und erscheinen im Röntgenblick als eigene Ebene „Muskeln“ (standardmäßig aus). In der Kollisionsbereinigung stehen sie zwischen Milz und Pankreas; der kleinere von zwei Muskeln weicht dem größeren aus, Köpfe und Teile desselben Muskels sowie beide Seiten (Linea alba, Nackenmitte) dürfen sich berühren. Gewebeeigenschaften: vom menschlichen Zwerchfell übertragen (Gaur 2016), siehe Gewebetabelle.

**Leitungsbahnen in den Muskellücken (`tools/anatomy/pathways.py`):** Die ergänzten Nerven und Extremitätengefäße folgen Wegpunkten, die aus den Querschnitten der Nachbarmuskeln bestimmt werden (größter freier Raum nahe einer Schätzung): Trigonum femorale, Adduktorenkanal, Fossa poplitea, tiefe Flexorenloge, Foramen infrapiriforme, zwischen M. biceps femoris und M. semimembranosus, Rinne zwischen M. psoas und M. iliacus, Skalenuslücke, Achsel hinter dem M. pectoralis minor, Sulcus bicipitalis medialis, Sulcus n. radialis, zwischen den Köpfen des M. pronator teres und des M. flexor carpi ulnaris, Karpaltunnel. Die Bahn wird glatt geführt (Hindernisse: Knochen, Organe, große Gefäße, Haut, andere Bahnen); die Muskeln bekommen danach eine Rinne um sie, wie im Körper (z. B. Sulcus bicipitalis). **Durchtritte**, an denen eine Bahn einen Muskel tatsächlich durchquert, sind einzeln hinterlegt und in `body.bin` gespeichert: A./V. femoralis durch den Hiatus adductorius (M. adductor magnus), N. musculocutaneus durch den M. coracobrachialis, R. profundus n. radialis durch den M. supinator (Frohse-Arkade), N. fibularis communis durch den Ursprung des M. fibularis longus, Plexus lumbalis im M. psoas. Neu ergänzt: N. musculocutaneus, N. fibularis communis (Fibulakopffraktur → Fußheberschwäche).

**Prüfung (`check_anatomy.py`):** 143 von 145 Regeln erfüllt (seit der feinen Haut vom 23.12.2026 142: Endglieder der Finger ragen bis gut 1 mm vor), darunter Bauchwandschichten an der Flanke, M. psoas vor dem M. quadratus lumborum, Gluteus maximus über medius, Verlauf des M. sartorius, Quadrizeps/Ischiokrurale/Adduktoren um das Femur, Gastrocnemius über Soleus, Bizeps/Trizeps, Deltoideus, Scalenus anterior vor medius, Pectoralis major vor minor, Trapezius über den Rhomboidei sowie alle Bahnregeln (A. femoralis unter dem Sartorius im Adduktorenkanal und nach dem Hiatus hinter dem Femur, N. ischiadicus unter dem Piriformis heraus und unter dem Gluteus maximus, A. tibialis posterior zwischen Soleus und Tibialis posterior, Plexus und A. subclavia in der Skalenuslücke, N. medianus zwischen den Pronator-teres-Köpfen, A. radialis lateral der Flexor-carpi-radialis-Sehne). Offen: A. femoralis links 1 mm zu tief für die Regel „vor dem M. pectineus“; Bahnen streifen an 77 Stellen noch Muskeln (Mittellinie bis 5 mm, meist < 2 mm im Muskel, v. a. V. femoralis an den Adduktoren); Armbahnen: Faszikel und Nerven sind relativ zur A. axillaris gelegt (lateral, medial, posterior) und gehen vom Plexus ab; die früheren Zacken in Achsel und Ellbogen sind beseitigt.

**Gelenkzentren** von Hüfte und Schulter als Kugelfit an Femur- und Humeruskopf (Radius 23 bzw. 22 mm); vorher lagen sie 7 mm zu weit medial, beim Drehen des Arms verschob sich der Humeruskopf gegen die Pfanne.

**Grenzen:** ein Körperbau für alle Patienten (Frauen und Kinder nur skaliert), Organe in Ruhelage und ohne Verformung, Weichteile ohne Masse. Die Haut folgt den Segmenten mit linearer Gewichtung zweier benachbarter Segmente. In BodyParts3D liegen Oberarme und Oberschenkel innen an; die Haut ist dort verbunden. Weiche Übergänge verteilen die Dehnung, bei starkem Abspreizen (Motorrad-Sitz) entsteht eine kleine Achselfalte; eine harte Trennung wurde getestet und reißt sichtbar auf. Hand und Unterarm sind ein Segment (keine Handgelenksbewegung).

## Gewebeeigenschaften (`tissues.json`)

Mechanische Eigenschaften der Gewebe: 19 Gewebetypen, 89 Einzelmessungen aus 21 Quellen. Jedes Anatomieteil aus `body.bin` ist einem Gewebe zugeordnet (reguläre Ausdrücke auf die FMA-Namen; Test prüft, dass kein Teil fehlt). Jede Zahl steht mit Quelle, Versuchsart, Dehnrate, Richtung, Spezies und ggf. ± SD in der Datei; die Tabelle zeigt nur den Wert, den die Simulation als repräsentativ nutzt. Im Röntgenblick erscheint er unter dem Namen der Struktur.

| Gewebe | Evidenz | Dichte g/cm³ | Steifigkeit | Versagensdehnung | Versagensspannung |
|---|---|---|---|---|---|
| Haut | human | 1,09 [37] | 83,3 ± 34,9 MPa bei 0,012/s [42] | 54 ± 17 % bei 0,012/s [42] | 21,6 ± 8,4 MPa bei 0,012/s [42] |
| Knochen (Kortikalis) | human | 1,92 [37] | 13,9 GPa bei 0,5/s [40] | 2,7 % bei 0,5/s [40] | 124,2 MPa bei 0,5/s [40] |
| Knochen (überwiegend Spongiosa) | human | 1,18 [37] | 329,04 ± 91,78 MPa [41] | 0,7 ± 0,03 % [41] | Fließgr. 1,62 ± 0,44 MPa [41] |
| Knorpel (hyalin) | human | 1,1 [37] | 11,1 ± 5,6 MPa [54] | — | 3,8 (2–5,6) MPa [54] |
| Leber | human | 1,06 [37] | G 2 ± 0,3 kPa [46] | 30 ± 10 % bei 1/s [43] | 52,61 ± 25,73 kPa bei 1/s [43] |
| Milz | human | 1,06 [37] | — | 19 % bei 1/s [44] | 31,5 kPa bei 1/s [44] |
| Niere | eingeschränkt | 1,05 [37] | — | 41,5 ± 13,8 % bei 0,704/s [47] | 84,8 ± 29,3 kPa bei 0,704/s [47] |
| Gehirn | human | 1,04 [37] | G 0,9 (0,4–1,4) kPa [48] | — | — |
| Herzmuskel | — | 1,06 [37] | — | — | — |
| Lunge | Tierdaten | 0,26 [37] | 3,4 ± 0,4 kPa [57] | — | — |
| Zwerchfell (Skelettmuskel) | human | 1,05 [37] | 64,6 MPa bei 65/s [55] | 12,19 % bei 65/s [55] | 2,53 MPa bei 65/s [55] |
| Magen-Darm-Wand | eingeschränkt | 1,03 [37] | — | 15,8 ± 3,6 % bei 69,2/s [56] | 2,35 ± 1,37 MPa bei 69,2/s [56] |
| Arterie | human | 1,06 [37] | — | 39,4 ± 15,7 % [51] | 1,511 ± 0,621 MPa [51] |
| Vene | eingeschränkt | 1,06 [37] | — | λ 1,55 ± 0,15 [52] | 3,42 ± 1,38 MPa [52] |
| Peripherer Nerv | eingeschränkt | — | — | 19 (7–31) % [53] | — |
| Rückenmark | — | — | — | — | — |
| Weiches Organparenchym | — | 1,04 [37] | — | — | — |
| Hohlorgan-Wand (Harnwege, Gallenblase) | — | — | — | — | — |
| Auge | — | — | — | — | — |

**Lesehilfe:** G = Schermodul (für Weichgewebe gilt näherungsweise E = 3G, so rechnet der Code um); λ = Streckung (Dehnung = λ − 1); Fließgr. = Beginn bleibender Verformung (Spongiosa: Fließen, nicht Bruch). „eingeschränkt“: menschliche Daten, aber per Analogie auf andere Strukturen übertragen (Colon → Magen/Dünndarm, Aorta → alle Arterien, Brückenvenen → Körpervenen, Rippenknorpel → Kehlkopf/Trachea) oder nur als Poster veröffentlicht (Niere). „—“: keine verlässlichen frei zugänglichen Zahlen gefunden, absichtlich leer statt geschätzt.

**Was die Daten zeigen:**
- **Größenordnungen** liegen über sechs Zehnerpotenzen: Kortikalis ≈ 14 GPa, Spongiosa ≈ 0,3–3 GPa, Haut im linearen Bereich ≈ 80 MPa, Leber und Gehirn ≈ 3–6 kPa.
- **Knochen ist spröde** (Bruch bei ≈ 3 % Dehnung), Weichgewebe reißt erst bei 15–55 %.
- **Dehnrate:** Leber und Milz werden bei schneller Belastung fester, reißen aber bei kleinerer Dehnung (Kemper 2010/2012); Aorta und Zwerchfell sind dynamisch drei- bis viermal so fest wie quasistatisch. Venen reagieren kaum auf die Dehnrate (Lee & Haut 1989). Für Unfälle zählen deshalb die Werte bei 1–100 s⁻¹.
- **Milz < Leber < Niere** in der Reißfestigkeit des Parenchyms — passt dazu, dass Milz und Leber beim stumpfen Bauchtrauma am häufigsten verletzt sind (neben Lage und Größe). Die Kapsel erhöht die Festigkeit deutlich (Milz: 68 statt 32 kPa bei 1 s⁻¹).
- **Alter:** Aortenfestigkeit und -dehnbarkeit sinken linear mit dem Alter (Li 2023), Rippenknorpel wird weniger steif (Weber 2021).

**Grenzen:** Ex-vivo-Präparate (meist innerhalb 48 h post mortem; Einfrieren halbiert z. B. die Bruchdehnung von Rinderleber, Santago 2010), verschiedene Spannungs- und Dehnungsmaße zwischen Studien (2. Piola-Kirchhoff, wahr, technisch; Green-Lagrange vs. technisch), große Streuung zwischen Spendern (oft ± 30–100 %). Die Werte sind daher Größenordnungen für die Simulation, keine Grenzwerte für den Einzelfall. Noch nicht in der Physik genutzt: Stufe 2 (Organdehnung im Unfallmodell gegen die Versagensdehnung) baut darauf auf.

## Blutungsphysik (Mock-Engine und Browser-Prototyp)

Statt fester Raten mit linearer Obergrenze:

| Baustein | Modell | Wert | Quelle |
|---|---|---|---|
| Fluss durch die Läsion | Q = Q₀ · √((MAD − P_Raum) / (MAD₀ − P_Raum,0)) (Ausflussformel/Bernoulli); Q₀ = Ausgangsrate der Verletzung (didaktisch) | – | [72] |
| Bauchraum | IAP = IAP₀ · exp(V / (IAP₀ · C₀)); Milz, Leber und Mesenterium teilen sich den Raum | IAP₀ 7 mmHg, C₀ 400 mL/mmHg; ergibt +2 L ≈ 14 mmHg, Compliance bei +4 L ≈ 97 mL/mmHg | [73] |
| Becken, Oberschenkel | Gegendruck linear, erreicht beim Tamponadevolumen den Ausgangs-MAD (bei Hypotonie früher) | Tamponadevolumen wie bisher (didaktisch) | Annahme |
| Pleurahöhle (Hämatothorax) | Gegendruck kubisch: (V / Kapazität)³ · MAD₀ — die Lunge weicht aus, der Druck steigt erst kurz vor der Kapazität; Lungenblutung und große Gefäße teilen sich den Raum | Kapazität 2,5 L (Lunge) bzw. 4,5 L (große Gefäße) | Annahme: linear tamponierte sich ein Gefäßstich bei RR 85 von selbst |
| Hals (Karotis, V. jugularis) | Blutung nach außen, kein Gegendruck; Höhe 0,87·H, Oberkörperhochlage senkt den Druck an der Wunde | – | Annahme |
| Außen (Extremität, Arm) | kein Gegendruck | – | – |
| Herzbeutel (Tamponade) | P = 2 mmHg · (exp(V / 60 mL) − 1); Tamponadegrad = P / 25 mmHg: ab 0,25 fällt der Blutdruck (systolisch stärker, Pulsdruck schmal), HF steigt, bei 1 obstruktiver Stillstand (PEA). Akut genügen ≈ 150 mL | 100 mL ≈ 9, 150 mL ≈ 22, 200 mL ≈ 54 mmHg | Spodick 2003 (Größenordnung 150–200 mL); Kurve und Kreislaufwirkung Annahmen |
| Niere (Retroperitoneum) | wie Becken: Gerota-Faszie als geschlossener Raum | Tamponadevolumen 1,5 L | Annahme |
| Läsionsart | seitlicher Einriss (zieht sich nicht zurück, kein Gerinnsel), Durchtrennung (Retraktion, Gerinnsel), Parenchym, venös | – | [ATLS] |
| Gerinnsel und Nachblutung | Gerinnsel, wenn der MAD 5 min unter 64 mmHg bleibt (Restfluss 10 %); löst sich, sobald der MAD 64 mmHg erreicht | 64 ± 2 mmHg | [74]; Bildungszeit und Restfluss Annahmen |

| Hydrostatik | Druck am Blutungsort = Druck auf Herzhöhe − ρ·g·Δh = 78 mmHg je Meter über dem Herzen; Δh aus der Lagerung und Segmentlängen als Anteil der Körpergröße | ρ 1060 kg/m³ | [71], [84]; Herzhöhe 0,72·H Annahme |
| Venöse Läsionen | treibender Druck = venöser Druck (mittlerer Füllungsdruck 7 mmHg, fällt mit dem MAD), nicht der MAD | 7 mmHg | Guyton & Hall |
| Lagerung | flach, Beine 45° hoch, rechtes Bein hoch, Oberkörper 30°, linker Arm senkrecht | – | – |
| Autotransfusion | Beine 45° aus flacher Lage: 150 mL zentral (halbes Volumen des Passive Leg Raising aus halbsitzender Lage, ≈ 300 mL); wirkt auf HF und RR, nicht auf Hb oder Laktat | 150 mL | [83]; Hälfte Annahme |

Folge der Hydrostatik: Ein hochgelagertes Bein mit venöser Blutung (Oberschenkel, 15 cm über dem Herzen) blutet kaum noch;
eine arterielle Blutung am Unterschenkel (45 cm über dem Herzen) nur um etwa ein Viertel weniger; ein senkrecht gehaltener
Arm senkt den Druck an der Schnittwunde um ≈ 35 mmHg. Bei Oberkörperhochlage liegen Leber und Milz etwas unter dem Herzen
(+4 mmHg). Nicht modelliert: Wirkung der Oberkörperhochlage auf den Hirndruck, Blutverschiebung in die Beine bei Kopf-hoch.

Herzstich im Mock (Schwere 0,7, Ausgangsrate 20 mL/min): Hypotonie nach ≈ 8 min, Stillstand nach ≈ 13 min — bei nur
≈ 150 mL Blutverlust, also Schock ohne Hb-Abfall und ohne Hypoxie (Abgrenzung zum Spannungspneu: Atemgeräusch
seitengleich). Perikardpunktion saugt bei Erfolg (50 %, geronnenes Blut) 70 % ab, die Blutung läuft weiter und tamponiert
erneut; die Notfallthorakotomie entlastet vollständig und stillt die Herzblutung (wirkt nach 5 min). ATLS: Punktion beim
Trauma nicht verlässlich, definitiv operativ; ERC 2021: Tamponade beim traumatischen Stillstand sofort entlasten.

Folge im Spiel: Großzügige Volumengabe vor der Blutstillung kann ein Gerinnsel lösen (permissive Hypotension). Die
intraabdominelle Blutung tamponiert sich nicht von selbst (der Bauchraum fasst mehr als das Blutvolumen). Venöse und
parenchymatöse Blutungen sickern (kein Strahl), arterielle spritzen. Pulse rechnet Blutungen mit eigenem Modell; Läsionsart
und Gerinnsel gelten nur für die Mock-Engine.

## Letale Trias und Medikamente (Mock-Engine und Browser-Prototyp)

**Temperatur.** Jede Infusion bringt ihre Temperatur mit: ΔT = m·c·(T_Infusion − T) / (m_Körper · c_Körper). Für den Körper
gilt 2,98 kJ/(kg·K) — die neuere Bestimmung von Xu et al. (2022); der übliche Wert 3,47 beruhte auf Annahmen. Kristalloid
ungewärmt 20 °C, EK und FFP 4 °C, mit Infusionswärmer 38 °C. Ein kaltes EK (300 mL) senkt einen 75-kg-Patienten so um
ca. 0,17 °C. Der entkleidete Patient kühlt um 0,5 °C/h aus (Annahme); in Narkose doppelt so schnell, weil die Vasodilatation
Wärme vom Kern in die Peripherie umverteilt (Sessler 2008: 1–1,5 °C in der ersten Stunde). Aktiver Wärmeerhalt: +0,5 °C/h
bis 37 °C (Annahme).

**Gerinnung.** Faktorenaktivität und Fibrinogen werden im Plasmavolumen (Blutvolumen − Erythrozytenvolumen) gemischt:
Kristalloid und EK bringen keine Gerinnungsfaktoren, FFP normale Spiegel, Fibrinogenkonzentrat 2 g. Im Schock (Blutverlust
> 15 %) baut eine Hyperfibrinolyse Fibrinogen ab (akute traumatische Koagulopathie, Brohi 2003), Tranexamsäure stoppt das
(CRASH-2: Gabe ≤ 1 h RR Blutungstod 0,68; 1–3 h 0,79; > 3 h 1,44 — die zeitliche Abnahme ist noch nicht modelliert).
Die wirksame Gerinnung C ist das Minimum aus Faktoren (< 20 % keine, ≥ 50 % volle) und Fibrinogen (0,8 → 1,5 g/L),
multipliziert mit

- Temperatur: unter 35 °C −7,5 % je °C (Annahme). Bei 33 °C sind die Gerinnungsenzyme kaum gebremst, Thrombozytenadhäsion
  und -aggregation aber signifikant (Wolberg 2004); darunter leiden beide.
- pH: bei pH 7,0 −60 % (Meng 2003: FVIIa/TF-Aktivität −60 %, FVIIa allein −90 %).
- ionisiertes Calcium: Cofaktor, unter 1,0 mmol/L bis auf 50 % bei 0,6 (Annahme).

C wirkt auf die Blutung (diffus/parenchymatös bis ×2, arteriell bis ×1,3) und auf die Gerinnselbildung (nur bei C ≥ 0,5;
unter 0,3 lösen sich Gerinnsel). Die Zahlen dieser Kopplung sind geschätzt. Das Gerinnungslabor (Quick, INR, Fibrinogen)
misst wie im echten Labor bei 37 °C im Citratplasma — Hypothermie, Azidose und Calciummangel sieht man dort nicht.
INR ≈ 1 + (1/Aktivität − 1)/2 ist eine Näherung.

**Calcium.** Citrat aus EK und FFP senkt das ionisierte Calcium (Webster 2016: 55 % bei Ankunft, 89 % nach Blutprodukten
hypokalzämisch, Mittel 1,11 → 0,98 mmol/L). Unter 1,0 mmol/L sinkt im Modell der Blutdruck (bis −15 mmHg bei 0,6; Annahme).
CaCl₂ 1 g hebt um ca. 0,2 mmol/L (6,8 mmol in ca. 15 L Extrazellulärraum).

**Medikamente** (Wirkung voll bis t₁, linear abklingend bis t₂):

| Wirkstoff | RR | HF | Atemdepression (spontan atmend) | t₁ / t₂ | Grundlage |
|---|---|---|---|---|---|
| Fentanyl 0,1 mg | −10 % − 33 % × Verlustanteil | −8 | 0,3 | 20 / 40 min | Sympathikolyse; Größe geschätzt |
| Ketamin 1 mg/kg | +10 % − 29 % × Verlustanteil (≥ 0) | +12 | — | 10 / 20 min | sympathomimetisch; im tiefen Schock kein Anstieg (erschöpfte Katecholamine) |
| Propofol 1,5 mg/kg | −20 % − 67 % × Verlustanteil | −5 | 0,6 | 5 / 15 min | normovoläm −16 bis −23 % MAD (Vale 2024, Pilotdaten); im Schock stärker (Annahme) |

**Dosierung.** Die Zahlen der Tabelle gelten für die Standarddosis (Fentanyl 100 µg, Ketamin 1 mg/kg, Propofol 1,5 mg/kg).
Im Dosisdialog gewählte Dosen skalieren sie mit f = Dosis/Standard: Blutdruck- und HF-Wirkung linear (Blutdruckfaktor
mindestens 0,3), Atemdepression linear bis zur Apnoe (1,0), Wirkdauer × (1 + ln f), mindestens × 0,5 — beim Bolus verlängert
eine höhere Dosis vor allem die Zeit bis zur Umverteilung unter die Wirkschwelle. Fibrinogen und CaCl₂ wirken proportional
zur Menge, Tranexamsäure ab 0,5 g. Noradrenalin läuft als Perfusor (Referenz 0,1 µg/kg/min); die Wirkung sättigt
(RRsys +20 mmHg × 2f/(1+f), höchstens +40), 0 stoppt ihn. Alle diese Dosis-Wirkungs-Formen sind Annahmen. Außerhalb des
üblichen Bereichs (in `interventions.json` je Maßnahme) erscheint eine Warnung im Protokoll; der Einstellbereich lässt
bewusst auch Fehldosierungen zu.

Atemdepression wirkt wie ein ungeschützter Atemweg (SpO₂ ↓, pCO₂ ↑) und senkt die Atemfrequenz; beatmet entfällt sie.
Antibiose hat im Simulationszeitraum keine Wirkung, wird aber bewertet (offene Fraktur: ≤ 60 min, Lack 2015: > 66 min
unabhängiger Risikofaktor für tiefe Infektion). Der transurethrale Blasenkatheter ist bei instabilem Becken kontraindiziert
(Harnröhrenverletzung) und erzeugt eine Warnung.

## Haut (`skin.json`, Shader `NotfallSIM/Skin`)

| Merkmal | Modell | Quelle |
|---|---|---|
| Blässe | ab 15 % Blutverlust, voll bei 40 % | ATLS-Schockklassen |
| Kaltschweißig (glänzend) | ab 30 %, voll bei 40 % | ATLS |
| Marmorierung | netzförmig von den Knien aus, Ausdehnung mit der Schwere; ab 40 %, voll bei 55 % (Schwellen Annahme) | [75] |
| Zyanose | kapilläres Desoxy-Hb = Hb · (1 − (SaO2 + SvO2)/2), SvO2 = SaO2 − 25 %; sichtbar ab 5 g/dL, betont an Gesicht und Händen. Bei Anämie erst bei tieferer Sättigung | [76], Extraktion: Guyton |
| Licht unter der Haut | gestreutes Licht je Farbkanal als Faltung mit einer Kugel-Gauß-Keule, Breite aus Hautkrümmung und Streuprofil (Rot weit, Blau eng); dünne Teile (Ohr, Nasenflügel) scheinen durch | [77], [140] |
| Hautfarbe | blutleere Haut × Schwächung durch Hämoglobin (mm Vollblut in der Oberfläche); Blässe, Zyanose, Marmorierung, Rötung und Hämatom ändern Menge und Sättigung | [141], [142] |
| Glanz | zwei GGX-Keulen (Rauheit 0,35 und 0,6), F0 0,028 (Brechungsindex ≈ 1,38) | [78] |
| Poren | Normalenstörung aus Rauschen auf der Ruhelage (bewegt sich mit der Haut) | Darstellung |

## Sichtbare Verletzungszeichen (`injury_visuals.json`)

Jedes Zeichen gehört zu einer Verletzung und zeigt einen ihrer Befundtexte (geprüft). Der Ort wird nicht von Hand
gesetzt: Ein Strahl von einer anatomischen Struktur (z. B. 5./6. Rippe links) nach außen trifft die Haut; von dort wird
der Hautbereich über die Kanten des Hautnetzes ausgewählt (greift nicht auf den anliegenden Arm über). Kleine Zeichen
(Stich, Schnitt) werden lokal feiner unterteilt. Die Auflagen tragen die Gewichte und Blendshapes der Haut, gehen also
mit Lagerung, Atmung und Schwellung mit.

| Größe | Wert | Herleitung | Quelle |
|---|---|---|---|
| Arten | Prellmarke, Hämatom, Platzwunde, Schnitt, Riss-Quetschwunde, Schürfung, Stich, offene Fraktur, Amputation, Blut auf der Haut | Farben/Formen sind Darstellungsannahmen | Farbe frischer Prellungen: [68] |
| Schwellung | Volumen = Blutverlust der Verletzung ins Gewebe (Femurfraktur, Hämoperitoneum) | Σ Fläche × Normalverschiebung = Volumen | Masseerhaltung |
| Blutlache | Dicke e = 2·√(γ/ρg)·sin(θ/2) ≈ 3,2 mm, Fläche = Volumen/e | Pfützenformel | [69], γ = 52,6 mN/m [70], ρ = 1,06 g/mL [71] |
| Blutstrahl | v = √(2·p_sys/ρ) ≈ 5,5 m/s bei 120 mmHg | Bernoulli, ideale Obergrenze | [72] |

Penetrierende Verletzungen und Amputation (`injuries.json`, Mechanismus „Messerangriff“ in `mechanisms.json`):
Unterschenkelamputation rechts (Motorrad, selten; schließt die offene Unterschenkelfraktur aus; Tourniquet), Stichverletzung
linker Oberbauch mit Mesenterialblutung (eFAST positiv, Laparotomie, die jetzt auch den Blutungsort „Abdomen“ stillt),
Schnittverletzung linker Unterarm mit A.-radialis-Verletzung als Abwehrverletzung (neue Maßnahme Druckverband). Vorgehen nach
ATLS (externe Blutung zuerst, penetrierendes Abdominaltrauma mit Schock: Laparotomie) und S3-Leitlinie (Tourniquet); die
Blutungsraten sind didaktische Spielwerte wie bei den übrigen Verletzungen. Eine vollständig durchtrennte Arterie zieht sich
zurück und kontrahiert (ATLS), daher blutet die Amputation hier langsamer als die offene Fraktur mit Gefäßverletzung.

Wundtiefe und Eintrocknung: Der Abfall eines Wundzeichens dient im Shader als Höhenfeld (Wundgrund bis 4 mm tief, Rand
leicht erhaben), daraus die Normale über den Oberflächengradienten (Mikkelsen 2010) und eine Verschattung im Wundgrund;
Tiefe je Art (Schnitt klafft, Stich tief, Schürfung flach). Blut bleibt frisch und glänzend, solange die Verletzung blutet,
und wird danach in etwa 15 min matt und dunkler (Annahme); die Bräunung durch Oxidation dauert Stunden bis Tage [79].
Wunden ohne laufende Blutung sind bei Ankunft etwa 20 min alt (Annahme).

Blut als Flüssigkeit: Rinnsale laufen vom Wundort im steilsten Abstieg über das Hautnetz; die Schwerkraft wird je
Körpersegment aus der aktuellen Lagerung bestimmt und nach jeder Umlagerung neu angewandt (hochgelagertes Bein: Blut läuft
Richtung Knie). Sie enden, wo die Haut nach unten zeigt (Abtropfen), oder wo das Gefälle unter etwa 5° fällt. Die Front
läuft mit der mittleren Geschwindigkeit eines laminaren Rieselfilms (Nußelt): h = (3μq/(ρg·sinθ))^(1/3), u = q/h, mit dem
äußeren Blutfluss aus der Physiologie (q = Fluss je Rinnsal / Breite) und dem örtlichen Gefälle, in Simulationszeit. Blut
ist scherverdünnend: Potenzgesetz zwischen 65 mPa·s bei 0,1/s und 5 mPa·s bei 1000/s [85]. Ergebnis z. B. 25 mL/min:
senkrecht ≈ 12 cm/s, bei 6° ≈ 5 cm/s, Film 0,4–1,1 mm dick. Benetzung trockener Haut und Gerinnung an der Front bremsen in
Wirklichkeit zusätzlich (nicht modelliert). Je 40 mL Verlust erscheint ein weiteres Rinnsal, Breite 3–12 mm
(Darstellungsannahmen). Rinnsale trocknen wie das übrige Blut.

Blutlache: Sie entsteht dort, wo die Rinnsale abtropfen (senkrecht auf Trage oder Boden projiziert), ohne abtropfende
Rinnsale unter der Wunde. Ihr Volumen ist der Verlust abzüglich des Bluts, das gerade als Film auf der Haut liegt. Blutstrahl:
Austrittsgeschwindigkeit aus dem systolischen Druck an der Wunde (systolisch − 78 mmHg je Meter über dem Herzen), Tropfen mit
Luftwiderstand einer Kugel (a = k·v², k = 3·ρ_Luft·c_W/(8·ρ_Blut·r) ≈ 0,13/m bei r = 1,5 mm) und Schwerkraft.

Lagerung sichtbar: Der Patient nimmt die Lagerung mit denselben Winkeln ein, mit denen die Physiologie rechnet (Oberkörper
um die Lendenwirbelsäule, Beine um die Hüfte, Arm um die Schulter). Die Trage ist zur Laufzeit in Rücken-, Sitz- und Beinteil
geteilt; Rücken- und Beinteil drehen um dieselben Gelenkpunkte wie der Körper, damit er aufliegt. Ein einzelnes
hochgelagertes Bein liegt auf einem Lagerungskeil, dessen Oberseite genau der Rückseite des gedrehten Beins folgt
(Höhe = d·(1 − cos a) + s·sin a, d = Höhe des Hüftgelenks über der Liegefläche). Die Blutlache landet per Strahl nach unten
auf der Fläche unter der Abtropfstelle; auf geneigten Teilen läuft das Blut bergab weiter, bis es eben liegt oder über die
Kante auf den Boden fällt.

Hämatome über die Zeit: Hämoglobin diffundiert im Gewebe mit etwa 4,2·10⁻¹³ m²/s [80]; das sind in einer Stunde unter
0,1 mm, im Szenario also vernachlässigbar. Ein Hämatom wächst hier nur durch weiteres Blut: Fläche = Volumen im
Unterhautgewebe / Schichtdicke, der Radius also mit √Volumen. Beim Beckentrauma laufen ab 1000 mL Verlust 10 % des weiteren
Verlusts in Skrotum/Perineum und Leisten (Schichtdicke 10 mm; beides Annahmen). Prellungen färben sich in etwa 90 min von rot
zu blau-violett, zur Mitte zuerst (Annahme; frühe Farben nach [68]). Senkungshämatome entstehen erst über Stunden bis Tage und
sind nicht dargestellt.

Verletzungszeichen aus dem Crash-Simulator (`crash_marks.json`): Die Messaufnehmer am Ragdoll sammeln je Fläche (Fahrzeug,
Boden, Airbag) Kontaktimpuls, Spitzenkraft, Gleitgeschwindigkeit und den Ort des stärksten Kontakts. Die Ragdoll-Segmente
liegen in denselben Achsen wie das Anatomiemodell, der Ort lässt sich daher exakt in die Ruhelage zurückrechnen. Prellmarke ab
5,9 N·s Kontaktimpuls (50 %-Schwelle, [81]); Platzwunde ab 4 kN Spitzenkraft, wo die Haut direkt über Knochen liegt (Kopf,
Schienbein; [82], für das Schienbein übernommen); Schürfung beim Gleiten über Straße oder Fahrzeugfront ab 1 m/s (Annahme).
Gurtmarken aus der Gurtkraft (Schultergurt diagonal von links oben, Beckengurt über den Unterbauch; Gurtzeichen am Abdomen
als Hinweis auf Hohlorgan- und LWS-Verletzung, ATLS). Die Zeichen gehen mit in den Schockraum und erscheinen dort auch in der
Untersuchung der Region.

Annahmen: Kontaktwinkel 90° (keine Messung für Blut auf Matratzenkunststoff gefunden); die Bauchdeckenhebung setzt das
ganze intraperitoneale Blut an (Obergrenze); Galeaschwellung beim EDH 15 mL. Tropfen sind nur Darstellung, die Blutmenge
kommt aus der Physiologie (Verlust je Verletzung).

### Blut als Schicht und Tropfspuren (23.12.2026, `NsLib.hlsl`, `BloodStains.cs`, `tools/graphics/blood_color.py`)

Blut wird als Schichtdicke in Millimetern gezeichnet: Rückstreuung und Durchlass nach Kubelka–Munk. Absorption aus den
Spektren von Oxy- und Desoxyhämoglobin bei 150 g Hb/L [141], reduzierte Streuung ≈ 13 cm⁻¹ [143] (Übersicht der Messwerte: [142]), spektral
gerechnet und auf die drei Farbkanäle gemittelt. Dünne Filme lassen die Haut rot
durchscheinen, ab etwa 0,3 mm ist Blut dunkelrot; sauerstoffarmes Blut ist dunkler. Beim Trocknen bleibt die Menge Hämoglobin gleich.

Tropfspuren von Strahlen: Fleckdurchmesser aus Tropfengröße und Auftreffgeschwindigkeit nach der Regression D/D₀ = Re^(1/5)·P^(1/2)/(A + P^(1/2)),
P = We·Re^(−2/5), A = 1,24; schräg auftreffende Tropfen Breite/Länge = sin α [144]. Mit der Geschwindigkeit nehmen
Fleckgröße und Zahl der Zacken zu [145]; Übersicht der Blutspurenmechanik [146].

## Gewalt-Sandbox: stumpfe und spitze Gewalt (`impact_model.json`, `objects.json`)

Starre Kontakte der Physik-Engine geben Kräfte, die von der Schrittweite abhängen, nicht vom Gewebe (daher z. B. absurde
HIC-Werte). Die Gewalt-Sandbox ersetzt sie für Kontakte mit dem Körper durch ein nachgiebiges Kontaktgesetz.

**Kontakt.** Je Kontaktpunkt darf der Löser höchstens den Impuls F·dt aufbringen, F = k(δ)·δ + c·δ̇ (δ Eindrücktiefe).
k ist stückweise linear in δ (zwei Knickpunkte), c folgt aus der Restitution e (ζ = −ln e / √(π² + ln² e)) und der
wirksamen Masse. Die Steifigkeit des Gegenstands liegt in Reihe (Faust 100 kN/m).

| Region | Steifigkeit | Quelle |
|---|---|---|
| Kopf (temporoparietal) | 1800 N/mm bei 5 cm², 4200 N/mm bei 52 cm² (log. interpoliert) | Allsop 1991 [95] |
| Thorax | 26,2 N/mm bis 41 mm, darüber steiler (Melvin: ~120 N/mm ab 76 mm) | Melvin, zit. nach [96]; Kroell 1974 [97] |
| Abdomen | 27 kN/m (6,3 m/s), 63 kN/m (9,2 m/s) | Hardy 2001 [58] |
| Oberschenkel | Weichteile bei 2,0 kN zusammengedrückt, danach Biegung des Femurs mit 300 N/mm | Asanuma 2017 [153] (Femur: Kerrigan 2003, dort zitiert) |
| Unterschenkel | Weichteile bei 1,5 kN zusammengedrückt, danach Biegung der Tibia mit 185 N/mm | Asanuma 2017 [153] (Tibia: Kerrigan 2003, dort zitiert) |
| Becken | Weichteile 100 N/mm (**Annahme**), Beckenring quer 450 N/mm (5,03 kN bei 11,2 mm, 9 Becken) | Molz 1997 [154] |
| Arm | wie Unterschenkel, Weichteile dünner (**Annahme**) | — |

**Ein Gesetz für alles (seit 23.12.2026, `ImpactModel.Contact`).** Gewebe, Fett und Gegenstand liegen in Reihe und tragen dieselbe
Kraft; das Gewebe bestimmt den Verlust (Restitution). Unter einer schmalen Fläche — Stoßfänger, Kante, Schläger, Hammer — biegt sich
der getroffene Röhrenknochen (Femur und Tibia im Skelett, `bone_model.json`; Arm im Kontakt), flächig aufliegend bleibt er steif (1000 N/mm, **Annahme**). Der Weg, nach dem die Weichteile
zusammengedrückt sind (Oberschenkel 25 mm, Unterschenkel 20 mm), ist eine **Annahme**. Vorher galten die Knochenwerte als Sekante;
4 cm Eindrückung am Becken ergaben so 40 kN. Berühren sich zwei Körperteile, liegen beide Gewebe in Reihe. Je Paar trägt ein Punkt
mit der Resultierenden, weil PhysX vier Paare gemeinsam löst und die Kraftgrenze sonst bis zu vierfach wirkt (`kontaktprobe`).

Die zweite Thoraxsteifigkeit ist auf 60 kN/m gesenkt (statt ~120 N/mm): Mit Melvins Wert ergibt das Pendel von Kroell
(23,4 kg, 6,7 m/s) nur etwa 25 % Kompression statt der gemessenen ca. 40 %; mit 60 kN/m sind es 32 % bei 4,7 kN.
**Kontaktfläche aus der Geometrie.** Die Fläche folgt je Kontaktpunkt aus Form, Lage und Eindrücktiefe des
Gegenstands: Kugel und Kapselende als Kugelkappe (A = 2πrδ), Kapsel quer als Linie (Länge × Sehne 2√(2rδ)),
Quader je nach Lage als Fläche, Kante (Länge × Breite, Breite 3 mm + 2δ, **Annahme**) oder Ecke. Die tragende Länge
ist auf 15 cm begrenzt (Segmentbreite). Ein Ziegel trifft so mit der Kante auf etwa 10 cm², flach auf über 100 cm² —
bei gleicher Kraft bricht die Kante den Schädel eher (Allsop: Frakturkraft wächst mit der Fläche). Ausgewertet wird
die Fläche im Moment der größten Kraft.

Geprüft (Tests): Faustschlag 2,9 kg mit 9,1 m/s gegen den Kopf → 3,1 kN (Walilko 2005 [98]: 3,4 ± 0,8 kN);
starrer Stab 48 kg mit 6,3 m/s gegen den Bauch → ca. 34 % Kompression (Hardy 2001).

**Frakturen.**
- Schädel: 50 % bei 5,0 kN (5 cm²) bzw. 12,5 kN (52 cm²), dazwischen logarithmisch, Streuung 20 % (Allsop 1991 [95]).
  Ein Faustschlag bricht den Schädel nicht, ein Hammerschlag (2 kg, 10 m/s, ≈ 19 kN auf 5 cm²) fast immer.
- Oberschenkel und Unterschenkel: Biegemoment M = F·L/4 (Dreipunktbiegung, Annahme) gegen 447 Nm (Femurmitte)
  bzw. 312 Nm (Unterschenkel), Streuung 20 % (Kerrigan 2004 [99]).
  Mit Anatomiemodell misst die Physik das Moment selbst und der Knochen bricht darin (nächster Abschnitt); F·L/4 gilt nur noch ohne.
- Rippen: Thoraxkompression C → AIS = −3,78 + 19,56·C (Kroell 1974 [97]); AIS 2 → 0 %, AIS 4 → 100 %
  Rippenserienfraktur der Anprallseite (lineare Zuordnung, **Annahme**).

**Spitze Gewalt.** Die Haut wird durchstochen, wenn die Kontaktkraft der Spitze die Durchstichkraft übersteigt:
F = −15,45 + 0,016·Spitzenradius (µm) + 0,69·Spitzenwinkel (°) + 0,16·Schneidwinkel (°) N (Ní Annaidh 2015 [100],
quasistatisch, R² 0,97), mit Kleidung (Jeans) etwa +50 %. Danach führt ein Gelenk die Klinge im Stichkanal, und jede Schicht bremst:
- Weichteil 25 N: deutlich weniger als die Haut (O'Callaghan 1999 [101]: Haut im Mittel 49,5 N, darunter erhebliche
  Sekundärwiderstände; Nolan 2017 [102]: Schweinekeule 11–40 N je Messer) — Näherung.
- Rippe 1000 N auf 1 cm, also etwa 10 J: Bolliger 2016 [103] fand vollständiges Durchstechen von Schweinerippen mit
  Taschenmessern ab etwa 11 J bzw. über 906 N (längs) und 1198 N (quer). Ein kräftiger Stich (2 kg wirksame Masse,
  6 m/s = 36 J) kommt durch, ein schwacher (2 m/s = 4 J) bleibt an der Rippe hängen. Knorpel 140 N, Sternum 200 N [101].
- Schädelkalotte 3000 N auf 6 mm, Organ 15 N: **Annahmen** (keine Messung gefunden).
Ob eine Rippe im Weg liegt, wird gewürfelt (Thorax 50 %, Annahme: etwa die Hälfte der Brustwand ist Rippe). Erreicht der Kanal die Körperwand (Thorax 3 cm, Abdomen 2,5 cm), folgt die innere
Verletzung der Seite (Hämatopneumothorax, Leber, Oberschenkelarterie, Unterarmgefäße). Kommt die Klinge zur Ruhe,
steckt sie und bleibt nach dem Loslassen im Körper.

**Schnitt.** Gleitet eine Schneide unter Andruck über die Haut (mindestens 0,2 m/s), wird der Weg als Schnitt
gezählt, sobald der Andruck die Schwelle überschreitet: glatte Klinge 18,6 N (1900 g), Wellenschliff 6,9 N (700 g)
(Bolliger 2020 [104], gezogene Klinge auf Schweinehaut). Die Tiefe wächst mit dem Andruck darüber (1 mm + 0,3 mm/N,
höchstens 3 cm — **Annahme**). Am Unterarm erreicht ein Schnitt ab 5 mm Tiefe die A. radialis/ulnaris, am
Oberschenkel ab 2,5 cm die A. femoralis (Gefäßtiefen **Annahme**). In der Sandbox: Messer oder Glasscherbe wählen und
mit Umschalt klicken; die Klinge wird mit 40 N Andruck 20 cm über die Stelle gezogen.

**HIC.** Die Schrittweite wechselt zwischen 0,1 und 1 ms. Die Kopfgeschwindigkeit wird je Schritt aufgezeichnet,
danach gleichmäßig auf 10 kHz umgerechnet (lineare Interpolation), differenziert, mit CFC 1000 gefiltert (SAE J211) und
als HIC15 ausgewertet. Geprüft an einem 50-g-Halbsinus über 10 ms (analytisch HIC ≈ 57). Der höchste HIC aller
Einwirkungen geht über die Risikokurven von `injury_risk.json` in das Szenario ein (Schädel-Hirn-Verletzungen).

**Gegenstände** (`objects.json`): Masse, Form, Kontaktfläche und Geschwindigkeit. Geführte Schläge und Stiche
nutzen die wirksame Masse von Arm und Gegenstand (Faust 2,9 kg nach Walilko [98]; Messer, Hammer: 2 kg, Annahme);
Wurfgeschwindigkeiten sind Größenordnungen.

Die Tischkante steht als Platte in 75 cm Höhe auf vier Beinen.

**Grenzen.** Kantenbreite, Schnitttiefe je N und Gefäßtiefen geschätzt; Steifigkeit des Arms und des Beckens
in Längsrichtung geschätzt; Röhrenknochen tragen nach dem Bruch weiter; Schädel- und Organwiderstand im Stichkanal geschätzt; Schweinegewebe statt menschlichem in [102–104].
Qualitativ, nicht forensisch.

## Knochen, die in der Physik brechen (`bone_model.json`, `BoneModel.cs`, `BoneShaft.cs`)

Vorher waren alle Segmente starr: Ein gebrochener Knochen übertrug weiter volle Last. Jetzt geben Femur, Unterschenkel, Lendenwirbelsäule und
Rückfuß nach. Die Rechnung folgt der **mittleren** Toleranz; die Streuung steckt weiter in den Risikokurven.

**Schaft (Femur, Unterschenkel).** Zwei Körper mit zusammen derselben Masse, demselben Schwerpunkt und derselben Trägheit wie nach de Leva
(`ShaftSplit`). An der Bruchstelle (50 % bzw. 55 % der Länge) hält sie eine Feder:

| Größe | Femur | Unterschenkel | Quelle |
|---|---|---|---|
| Biegemoment beim Bruch (∝ Größe³) | 447 Nm | 312 Nm | Kerrigan 2004 [99]; Funk 2004 [155]: Femur 458 ± 95 Nm |
| Knick beim Bruch | 9,6° | 9,6° | θ = 4δ/L: Femur 17,6 mm auf 420 mm (Funk 2004 [155]); Tibia 185 N/mm (Kerrigan 2003, zitiert nach [153]) auf 40 cm (**Annahme**) |
| danach (Muskeln, Haut) | 20 Nm/rad, ab 60° 150 Nm/rad | 10 / 80 Nm/rad | **Annahme** |

Bis zum Bruch linear; in den Versuchen verformte sich der Femur vorher schon bleibend. Das Dreipunktbiegen des ganzen Oberschenkels mit Weichteilen
ergibt mit Kontakt und Schaft in Reihe rund 200 N/mm wie bei Asanuma 2017 [153]; die Biegung im Kontakt entfällt dafür.

**Längs (Wirbelsäule, Rückfuß).** Feder mit begrenzter Kraft (`AxialColumn`): elastisch → Bruchkraft → Restkraft → zusammengedrückt, wieder steif.

| Größe | LWS, zwei Gelenke | Rückfuß | Quelle |
|---|---|---|---|
| Steifigkeit | je 1,2 kN/mm | 1 kN/mm (**Annahme**) | fünf Wirbelkörper mit 5,8 kN/mm (Stemper 2014 [156]) und fünf Bandscheiben mit 6,55 kN/mm in Reihe, auf zwei Gelenke verteilt; Bandscheibenwert aus einer Suchübersicht, Originalarbeit nicht gelesen |
| Bruchkraft | 4,5 kN | 7,67 kN | Stemper 2018 [157]; Yoganandan 2015 (wie `injury_risk.json`) |
| Restkraft | 63 % | 40 % (**Annahme**) | gebrochene gegen heile Wirbel, 18 Stück, Spender 65–78 Jahre: 1409 zu 2246 N [158] |
| Stauchweg | 16 mm je Wirbel, dann bricht der nächste (höchstens zwei) | 25 mm (**Annahme**) | größte beobachtete Stauchung rund 60 % (Stemper 2011 [159]) |

Andere Reihen fanden für ganze Lendenwirbelsäulen mehr: im Mittel 5,5 kN (3,8–7,9; Stemper 2017) sowie 5,0 kN bei Männern und 5,9 kN bei
Frauen (Duma 2006), beide zitiert nach [160]. Einzelne Wirbelkörper tragen 8–11 kN [156], brechen im Verbund also früher.

**Verletzung.** Bricht ein Knochen in der Rechnung, ist die Verletzung sicher (`….Bruch`). Sonst Φ((M/M₅₀ − 1)/0,2) beim Schaft und die Weibull-Kurven
der Axialkraft. Am rechten Unterschenkel sind 25 % der Brüche offen (**Annahme**).

**Weichteile (`flesh`, `FleshMass`).** Muskeln, Fett und Haut hängen als eigene Masse gedämpft federnd am Knochen: je Knochenteil zwei Massenpunkte im
Abstand des Trägheitsradius, zusammen mit dem Knochen Masse, Schwerpunkt und Trägheit wie nach de Leva. Kraft k·x/(1 − (x/x_max)²), k = m(2πf)².

| Größe | Oberschenkel | Unterschenkel | Quelle |
|---|---|---|---|
| Eigenfrequenz f | 14,7 Hz (Quadrizeps) | 15,9 Hz (Triceps surae) | Wakeling 2002 [161]; angespannt bis 50 Hz (nicht abgebildet) |
| Anteil an der Masse | 80 % (**Annahme**) | 67,5 % | Pain & Challis 2006 [162]; Weichteile insgesamt 90 % bzw. 78 % (Clarys 1986, zitiert nach [163]) |
| Dämpfungsgrad | 0,2 | 0,2 | **Annahme**, Größenordnung aus einem Sprungmodell (4,5 kN/m, 40,5 Ns/m) [164] |
| größter Weg x_max | 5 cm | 3 cm | **Annahme**; am Menschen 3,2 und 1,8 cm gemessen (Pain & Challis) |

Mit Weichteilmassen sinken Gelenkkräfte beim Landen um bis zu knapp 50 % (Pain & Challis 2006); im Modell beim Sturz aus 3 m am Unterschenkel um rund 35 %.
Nur im Unfall bei feinen Rechenschritten eigenständig, sonst sitzt die Masse wieder am Körper (Impuls und Drehimpuls bleiben erhalten).

**Grenzen.** An Rumpf und Armen sitzen die Weichteile weiter starr am Knochen. Beugung der Wirbelsäule senkt die Toleranz nicht. Arme, Becken und Brustwirbelsäule brechen nicht in der Physik.

Geprüft (Tests): Stauchgesetz (Höchst- und Restkraft, Entlastung, Energie, Zeitschritt), Durchbiegung beim Bruch, Teilung der Massen, Verknüpfung mit den
Verletzungen. In Unity: Stürze, Fußgänger, Motorrad, Schläger, Insassen (Werte in [ROADMAP.md](ROADMAP.md)).

## Körperbau und Fettgewebe (`BodyComposition.cs`, `impact_model.json` › `fat`)

Der Körperbau folgt aus Gewicht, Größe, Alter und Geschlecht des Patienten. Im Hauptmenü, im Browser-Prototyp und in
der Unfall-Sandbox ist er wählbar (schlank BMI 20 … stark adipös BMI 42; das Gewicht wird bei gleicher Größe nach dem BMI
gesetzt).

| Größe | Formel | Quelle |
|---|---|---|
| Körperfett | 1,2·BMI + 0,23·Alter − 10,8·(Mann) − 5,4 % | Deurenberg 1991 [105] |
| Magergewicht | Mann 9270·G/(6680 + 216·BMI), Frau 9270·G/(8780 + 244·BMI) | Janmahasatian 2005 [106] |
| Idealgewicht | 50 bzw. 45,5 kg + 0,91 kg/cm über 152,4 cm | Devine |
| Körperoberfläche | √(Größe·Gewicht/3600) | Mosteller 1987 [107] |
| Blutvolumen | 70 bzw. 65 mL/kg · √(22/BMI) ab BMI 22 | Lemmens 2006 [108] |
| Brustwanddicke | 2. ICR MCL −7,8 + 1,93·BMI mm, 5. ICR AAL −29,4 + 2,23·BMI mm | Anpassung an Inaba 2012 [109] |

**Blutvolumen.** Fettgewebe ist kaum durchblutet, das Blutvolumen wächst nicht mit dem Gesamtgewicht. Derselbe
Blutverlust wiegt bei Adipositas schwerer (130 kg, BMI 42: ca. 51 statt 70 mL/kg). Auch die Szenarien mit BMI 24–27
haben dadurch 3–10 % weniger Blutvolumen als vorher (pkw_polytrauma: 1500 mL präklinisch sind jetzt ca. 27 % statt 25 %).

**Dosierung.** Fentanyl, Propofol und Ketamin wirken im Modell nach Magergewicht: Wird je kg Gesamtgewicht dosiert,
steigt die Wirkung um das Verhältnis Gesamt-/Magergewicht bezogen auf BMI 22 (BMI 40: ca. +34 %). Der Dosisdialog
zeigt Gesamt-, Mager- und Idealgewicht und die Dosis je kg Magergewicht.

**Auskühlung.** Die Wärmeabgabe wächst mit der Oberfläche, der Wärmespeicher mit der Masse: Abkühlrate ∝ Oberfläche/Masse
(bezogen auf 75 kg/180 cm). 130 kg kühlen etwa ein Viertel langsamer aus, 55 kg etwa ein Fünftel schneller. Die
zusätzliche Isolation durch Unterhautfett ist nicht eingerechnet — Mekjavic 1987 [110] zeigt, dass die Fettschicht
allein die Abkühlrate nicht erklärt (Wärmeproduktion, Durchblutung, Speicher spielen mit).

**Entlastungspunktion.** Die Kanüle erreicht die Pleura mit der Wahrscheinlichkeit Φ((Länge − Brustwand)/9 mm). Die
Brustwand wächst mit dem BMI (Inaba 2012: 2. ICR MCL 33 → 60 mm, 5. ICR AAL 21 → 52 mm über die BMI-Quartile); die
Streuung von 9 mm bei gleichem BMI ist aus der Gesamtstreuung (SD 14 mm) abgeschätzt (**Annahme**). Übrige
Fehlerursachen (Abknicken, Dislokation) 29 %, so dass bei BMI 26 und 5 cm die Versagerrate der Metaanalyse von
ca. 43 % herauskommt [Ahmad 2025]. Wählbar: Ort (2. ICR Medioklavikularlinie oder 4./5. ICR vordere Axillarlinie) und
Kanülenlänge 3–8 cm. Beispiele: BMI 21 mit 5 cm erreicht die Pleura zu > 90 %, BMI 38 mit 5 cm zu < 15 %, mit 8 cm zu
> 85 %. Die Metaanalyse findet je cm Länge ca. 7,8 Prozentpunkte weniger Versagen; im Modell sind es bei BMI 26 etwa 5.

**Unterhautfett je Region** (Gewalt-Sandbox, Ragdoll, Haut): Dicke = Wert bei BMI 24 + Zunahme je BMI-Punkt
(+ 5,1 mm bei Frauen, Gibney 2010 [111]).
- Thorax: +1,93 mm je BMI (wie die Brustwand bei Inaba [109]); Dicke bei BMI 24 (8 mm) **Annahme**.
- Abdomen: +1,05 mm je BMI — Bauchwand im CT bei BMI ~33,5 im Mittel ca. 35 mm (Mahawongkajit 2026 [112]) gegenüber
  25 mm beim Bezug (Näherung).
- Becken/Gesäß, Arm: +0,4 mm je BMI, Dicken aus dem Ultraschall von Gibney 2010 (388 Erwachsene, BMI 19–65; Mittel
  15,5 / 10,8 mm bei BMI 29,9).
- Oberschenkel: aus dem MRT von Hassler 2021 [115] (Unterhautfett-Fläche in Oberschenkelmitte: Männer 69 cm² bei BMI 24,6,
  Frauen 143 cm² bei BMI 22,9). Als Ring bei angenommenem Oberschenkelumfang von 52 bzw. 55 cm sind das ca. 15 bzw.
  32 mm — deutlich mehr als Gibneys 10 mm an der Injektionsstelle (Ultraschall mit Andruck). Das Modell nimmt das MRT
  (14 mm beim Mann mit BMI 24, Frauen +15 mm) und die relative Zunahme von Gibney (ca. 4 % je BMI-Punkt, also 0,6 mm).
- Unterschenkel: **Annahme** (etwa 60 % des Oberschenkels).

**Fett im Kontakt.** Das Fett liegt in Reihe vor dem Gewebe, Steifigkeit E·A/Dicke. E hängt stark von der Dehnrate ab:
Seifert 2023 [113] maß an Schweinefett 4,7 MPa bei 1000/s und 7,3 MPa bei 1900/s; das Modell legt ein Potenzgesetz durch
beide Punkte und extrapoliert nach unten (bis 20 kPa, **Annahme**). Maßgebend ist die Geschwindigkeit beim Auftreffen; mit der
augenblicklichen wurde das Fett am Ende jedes Stoßes 200-mal weicher, die Kraft brach ein (bis 23.12.2026). Höchstens 70 % werden
zusammengedrückt (**Annahme**), danach trägt das Gewebe darunter allein. Folge: Bei einem Schlag (6 m/s) ist Fett fast so steif
wie das Gewebe darunter und dämpft nur wenig; bei langsamem Druck ist es weich und wird zuerst zusammengedrückt. Für die Thoraxkompression (Rippen) zählt nur die Eindrückung
des Gewebes unter dem Fett. Ein „Polster-Effekt“ für stumpfe Gewalt ergibt sich so nur schwach — klinisch beschrieben
ist er vor allem für den Bauch (Arbabi 2003 [114]), dessen stumpfe Verletzung die Gewalt-Sandbox noch nicht auswertet.

**Fett im Stichkanal.** Das Mehr an Fett gegenüber BMI 24 verlängert die Wand: Ein 4-cm-Stich in den Bauch erreicht bei
BMI 24 die Leber, bei BMI 42 bleibt er im Fett (Widerstand Fett 10 N, **Annahme**).

**Darstellung.** Die Haut wird je Region um das Mehr an Fett entlang der Hautnormalen verschoben (Blendshape, im
Schockraum und an der Ragdoll) und über Nachbarecken geglättet. Am Bauch kommt viszerales Fett hinzu: Der
Taillenumfang wächst nach Bozeman 2012 [116] (NHANES) um 2,52 cm (Männer) bzw. 2,22 cm (Frauen) je BMI-Punkt; was davon
über das Unterhautfett hinausgeht, wölbt den Bauch vor allem nach vorn (Verteilung 1 + 2·max(0, vorn),
**Darstellungsannahme**). Geprüft am Modell (Mann, 35 Jahre): Taillenumfang BMI 24 87 cm (Bozeman 89 cm),
BMI 34 110 cm (114 cm), BMI 42 128 cm (134 cm; Bozeman gilt bis BMI 40). Ragdoll-Kollider werden um dieselbe Dicke breiter, die Segmentmassen folgen dem
Gesamtgewicht. Organe bleiben unverändert.

**Intubation.** Erfolg im ersten Versuch nach BMI aus dem japanischen Notaufnahme-Register (Yakushiji 2018 [117],
6889 Intubationen): unter 25 70,9 %, 25–29,9 66,4 %, ab 30 59,3 %. Bis zu drei Versuche (der dritte gelingt), je
40 s Apnoe (**Annahme**). In der Apnoe fällt die Sättigung linear um 10 Punkte bis zur Zeit bis SpO2 90 % nach
Präoxygenierung (Jense 1991 [118]: normalgewichtig 364 s, mäßig adipös 247 s, morbide adipös 163 s; hier BMI 24, 31
und 45 zugeordnet), danach erholt sie sich in 30 s. Ohne vorherige Sauerstoffgabe nur ein Fünftel der Zeit (Farmery &
Roe 1996: ca. 1 min). Mehrere Versuche stehen im Protokoll.

**eFAST.** Die Chance (Odds) eines falschen eFAST-Befunds steigt um 5,65 % je BMI-Punkt (Armstrong 2023 [119],
202 Patienten). Das Modell übersieht einen eFAST-Befund bei BMI 25 mit 10 % (**Annahme** für relevante Mengen freier
Flüssigkeit; neu auch bei Normalgewicht), bei BMI 40 mit ca. 21 %; ab BMI 30 steht „eingeschränkte Schallbedingungen“
im Befund. Falsch positive Befunde gibt es nicht.

**Stumpfer Bauchanprall in der Gewalt-Sandbox.** Die Kontaktkraft am Bauch wird wie beim Fahrzeugunfall ausgewertet
(gleichmäßig auf 10 kHz gebracht, CFC 600, Organmodell `organ_model.json`): Milz-, Leber- und Nierenverletzungen aus
Schlag, Wurf oder Sturz auf eine Kante. Fett wirkt hier über die Kontaktkraft (in Reihe vor dem Gewebe).

**Fahrzeugunfälle.** Der nachgiebige Kontakt (Gewebe, Fett) ist jetzt auch bei den Fahrzeugunfällen an (Knopf
„Kontakt: nachgiebig/starr“). Die Kalibrierfaktoren in `calibration.json` stammen aus dem starren Kontakt — nach dem
ersten Test in Unity neu kalibrieren.

**Gefäßzugang.** Infusionen, Blutprodukte, Medikamente und Katecholamine brauchen einen Zugang. Standardmäßig liegt
präklinisch einer (bestehende Fälle unverändert); im Hauptmenü bzw. Prototyp lässt sich „ohne präklinischen Zugang“
wählen, dann gibt der Coach „Gefäßzugang legen“ als C-Schritt vor. Venenzugang: bis zu 2 Versuche à 60 s
(**Annahme**), Misserfolg je Versuch 18 % bei Normalgewicht; die Chance des Misserfolgs ist ab BMI 30 1,98-fach, unter
BMI 18,5 2,24-fach (Sebbane [120], 563 Patienten, insgesamt 21 % Misserfolg im ersten Versuch) — also ca. 30 bzw. 33 %.
Danach steht „i.o.-Zugang erwägen“ im Protokoll. Intraossär (Tibia): 91 % Erfolg je Versuch (Reanimationsstudie [121]:
tibial 91 %, humeral 51 %, periphervenös 43 % im ersten Versuch), unabhängig vom BMI angesetzt.

**Grenzen.** Fettverteilung nur nach Region, BMI und Geschlecht (nicht nach Taille oder Muskelmasse). Das Fett-Modul bei langsamer Belastung ist extrapoliert, die Streuung der
Brustwand bei gleichem BMI geschätzt: Aus Schroeder 2013 (SD 14 mm bei BMI-SD 7) blieben bei 1,93 mm je BMI-Punkt nur
ca. 4 mm, die Metaanalyse von Ahmad 2025 findet aber keinen engen Zusammenhang mit dem BMI — 9 mm liegt dazwischen.

## Fahrzeugverformung (`vehicle_model.json`)

**Seitenaufprall.** Stoßendes Fahrzeug (1500 kg, wie die IIHS-Barriere) und getroffenes Fahrzeug (1530 kg) sind über
zwei Federn in Reihe verbunden: Front des Gegners (3000 N/mm) und Seitenstruktur (1240 N/mm). Das Verhältnis 2,4 folgt
den statischen Steifigkeiten bei Digges [122] (Front ca. 730 N/mm, Seite 250–350 N/mm); der Betrag ist so gewählt, dass
die Tür bei 50 km/h ca. 29 cm eindringt — Reichert [123] findet in der Simulation des IIHS-Tests (50 km/h) einen
Restabstand der B-Säule zur Sitzmitte von 13 cm. Die Verformung ist plastisch (Entlastung 30-fach steifer, **Annahme**),
die Tür folgt dem Anteil der Seitenstruktur am größten Knautschweg mit 3 ms Verzögerung (**Annahme**, Trägheit) und
bleibt eingedrückt, höchstens 33 cm. Prüfung: Spitzengeschwindigkeit der Tür 9,8 m/s (B-Säule bei Reichert 9,5 m/s);
30/50/70 km/h ergeben 17/29/33 cm. Die Tür ist im Rig ein eigener kinematischer Körper, der Insasse wird von ihr
getroffen, statt von einem starren Fahrzeug mitgerissen.

**Frontalaufprall.** Halbsinus-Puls mit Δv = v über T = π·√(m/k) = 100 ms (1500 kg, 1480 N/mm), Knautschweg v·T/2.
Über 0,8 m Knautschweg (ab ca. 58 km/h) drücken Armaturenbrett/Fußraum um 0,5 m je m weiteren Knautschwegs nach hinten,
höchstens 25 cm, das Lenkrad um 60 % davon (alles **Annahme**: grobe Form, wie sie bei Crashtests mit Fußraumeindringung
beschrieben wird; keine Kennlinie eines bestimmten Fahrzeugs). Die Spitzenverzögerung des Halbsinus (25 g bei 56 km/h)
liegt unter gemessenen Pulsen (oft 30–40 g).

**Haube und Scheibe.** Mit nachgiebigem Kontakt sind Stoßfänger, Haubenvorderkante, Motorhaube und Windschutzscheibe
Gegenstände mit eigener Steifigkeit in Reihe zum Körper und einem Federweg bis zum starren Anschlag (Motorblock,
Querträger). Motorhaube 60 N/mm mit 8 cm Federweg ist so kalibriert, dass ein Kopf (4,5 kg, 40 km/h, wie im
Euro-NCAP-Kopftest) HIC ca. 1250 ergibt (übliche Haubenmitte, **kalibriert**); die Scheibe (14 N/mm, 20 cm) ergibt HIC
ca. 270 — Stammen [124] rekonstruiert einen Scheibenaufprall mit HIC 257. Stoßfänger und Haubenkante folgen gemessenen Kennlinien (nächster Absatz). Test: `VehicleModelChecks`.

**Grenzen.** Keine Verformung der Fahrzeugstruktur im Physikmodell selbst (die Teile bewegen sich als Ganzes), kein
Rückfedern, kein Einfluss des Insassen auf den Puls. Kalibrierfaktoren aus `calibration.json` nach dem ersten Test in
Unity neu prüfen.

**Fußgängerfront.** Stoßfänger und Haubenvorderkante folgen gemessenen Kraft-Weg-Kennlinien aus Euro-NCAP-Prüfungen (Martinez 2007 [165], mittlere
Gruppe „gelb“): Stoßfänger 5,8 kN bei 22 mm, 14,7 kN bei 44 mm, 19 kN bei 70 mm; Haubenkante 3,0 kN bei 38 mm, 5,4 kN bei 70 mm, rund 5,9 kN bis 15 cm.
Die Beule bleibt (Entlastung 1500 N/mm, **Annahme**). Vergleich: generische PKW-Front, Haubenkante 4,0 kN bei 71 mm (Pipkorn 2014 [166]).
Vorher war die Haubenkante eine Feder mit 150 N/mm und nach 5 cm starr (Annahme) — daher 18 kN am Oberschenkel.

Vergleich der Verletzungen bei 40 km/h: Leichenversuche mit einer Limousine ergaben Brüche von Tibia und Fibula und Bandverletzungen des getroffenen Knies
(Kerrigan 2008 [167]); unter den Beinverletzungen echter Unfälle sind 42 % Tibiabrüche, 18 % Knieverletzungen und 2 % Femurbrüche [168]. Das Modell bricht
beide Unterschenkel, das rechte Knie knickt um 24°, die Femora halten.

## Frei gestellte Unfälle (`TrafficSim`, `traffic_scenarios.json`)

**Fahrdynamik.** Jedes Fahrzeug ist ein Quader in der Draufsicht (Lage, Gierwinkel). Reifen: lineares Einspurmodell
(Schräglaufsteifigkeit 80 kN/rad je Achse beim PKW, Schwerpunkt mittig), Kräfte je Achse am Kammschen Kreis µ·N
begrenzt, Rollwiderstand 0,015 — übliche Lehrbuchwerte (**Annahme**). Bremse mit Aufbau in 0,2 s bis µ·g (ABS);
beim gleichzeitigen Ausweichen nur so viel Bremskraft, wie neben der Querkraft bleibt. Ausweichen: Lenkwinkel aus der
gewünschten Querbeschleunigung (70 % der Haftung), Aufbau 0,3 s. Fahrbahn µ 0,8/0,5/0,2 (trocken/nass/Schnee).
Test: Bremsweg aus 50 km/h 13,1 m (v·0,1 s + v²/2µg = 13,7 m, Rollwiderstand verkürzt leicht).

**Stoß.** Überdecken sich zwei Quader, liefert das Trennachsen-Verfahren Richtung und Tiefe; Richtung und getroffene
Seiten bleiben, bis sich die Fahrzeuge trennen (sonst kippt die Achse bei tiefer Verformung). Die Tiefe teilt sich
auf die beiden Seiten so auf, dass beide dieselbe Kraft tragen (Federn in Reihe). Kennlinien je Seite
(`vehicle_model.json › vehicleTypes`), Kraft anteilig zur Kontaktbreite (mindestens 0,6 m mittragend), plastisch
(Entlastung 30-fach steifer). Reibung zwischen den Karosserien µ = 0,4 (**Annahme**), Kraft am Mittelpunkt der
Überdeckung, daher Drehung beim versetzten Stoß. Prüfung: Impuls im Stoß erhalten (< 2 %).
- PKW-Front: Anstieg auf 300 kN bei 15 cm, Plateau bis 420 kN bei 55 cm, dann steil (Motorblock). So gewählt, dass
  1650 kg gegen die starre Wand bei 56,7 km/h 0,62 m dynamisch knautschen — NHTSA-Test 8545 (Camry 2014.5) misst
  554 mm bleibend [125]. In der Sandbox: 1500 kg, 56 km/h → 56 cm, Rückprall 8 km/h.
- Seite: wie im Seitenaufprallmodell (1240 N/mm für 1,7 m Kontaktbreite, Reichert [123]). PKW gegen PKW 90° (50 gegen
  30 km/h): Tür 24 cm, Δv 35 km/h. Zum Vergleich NHTSA 8560 (Barriere 62 km/h gegen Camry): 258 mm bleibend außen [126].
- Heck, SUV: **Annahmen** (Heck weicher als die Front, SUV-Front steifer).
- Innenraum: Front über 55 cm Knautschweg hinaus mit 0,6 je m (höchstens 30 cm), Seite = Verformung (höchstens 40 cm),
  am Kontaktort voll, 1 m daneben nicht mehr (**Annahme**).
- Airbags lösen aus, wenn die Front mehr als 3 cm verformt ist (+15 ms); Seitenairbags fehlen.

**Reaktion und Ausweichen.** Manöver können an einer erkennbaren Gefahr hängen: „Gefahr x s vorher sichtbar“ plus
Wahrnehmungs-Reaktionszeit bis zum Bremsbeginn nach Green [127]: erwartet ca. 0,75 s, unerwartet (z. B. Bremslicht
vorn) ca. 1,25 s, überraschend (Hindernis tritt plötzlich in den Weg) ca. 1,5 s. Liegt der Reaktionszeitpunkt nach dem
geplanten Aufprall, kommt das Manöver zu spät. Ausweichen entweder „abwenden“ (Querbeschleunigung in 0,3 s auf 70 % der
Haftung, gehalten) oder „Spurwechsel“ (Querbeschleunigung als eine Sinusperiode über 2 s, danach wieder geradeaus;
Versatz a·T²/2π ≈ 3,5 m bei 0,56 g — Dauer **Annahme**, typisch 2–3 s). Nach dem ersten Stoß lenkt niemand mehr,
die Bremse bleibt getreten. Test: Stauende mit 70 km/h, Gefahr 2,5 s vorher — mit normaler Reaktion 3,4 m Versatz und
verfehlt, überrascht Anprall an der Ecke.
Wenn der Fahrer reagiert, spannen sich alle Insassen dieses Fahrzeugs an (Muskeltonus „angespannt“, außer bewusstlos) —
sie spüren Bremsen bzw. Lenken (**Annahme**: gleicher Zeitpunkt für alle).

**Personen.** Insassen werden bis zum Beginn des eigenen Manövers bzw. 0,1 s vor dem ersten Kontakt mitgeführt,
danach sind sie frei (Bremsen verlagert sie vor dem Stoß nach vorn, Muskeltonus wie eingestellt). Fußgänger gehen
geradeaus und werden 0,15 s vor ihrem Kontakt freigegeben; ihre Rückwirkung auf das Fahrzeug fehlt. Jede Person wird
wie beim Einzelunfall gemessen (HIC, Thorax, Organe, Zeichen), Text und Rettungszeit nach der Hauptstoßrichtung.

**Grenzen.** Kein Wanken, Nicken oder Überschlag; Quader bleiben Quader (keine sichtbare Formänderung außer Türen und
Armaturenbrett); Schwerpunkt fest; schleudernde Fahrzeuge gleiten bis zum Aufprall mit fester Geschwindigkeit
(Vorgeschichte nicht gerechnet). Test: `TrafficChecks`.

## Fahrzeugmodelle aus Code (`VehicleShape.cs`, `VehicleVisual.cs`)

PKW und Motorrad werden als Netz im Code erzeugt (keine importierten Modelle): Karosserie als Loft über Längsschnitte
(Schweller, Gürtellinie, Dach, Haube, Heck), Scheiben, Räder, Scheinwerfer, Rückleuchten; Motorrad aus Rahmen, Tank,
Sitzbank, Gabel, Lenker, Rädern. Die sichtbare Verformung folgt den gerechneten Werten (Front/Heck verkürzt bis zum
Knautschweg, Seite als Delle am Kontaktort, die nach 1 m ausläuft, Gabel staucht, Räder bleiben starr). Die Netze sind
**nur Darstellung** — die Physik nutzt weiter die unsichtbaren Kollider und Kennlinien. Form und Abmessungen: typische
Werte (**Annahme**), kein bestimmtes Fahrzeug. Test: `VehicleShapeChecks` (Flächen nach außen, Knautschen, Delle, Gabel).
Seit 23.12.2026 mit Radläufen, Säulen, Innenverkleidung, Türfugen, Leuchten, Spiegeln und Speichenrädern; der gezeichnete Gurt
folgt demselben Verlauf wie die Gurtmarken (`BeltVisual`). Alles weiter nur Darstellung.

## Motorrad (`MotorcycleSim.cs`, `vehicle_model.json › motorcycle`, `motorcycleConfigs`)

**Dynamik.** Das Motorrad ist ein ebenes Modell in der Seitenansicht (vor, hoch, Nicken): 200 kg, Nickträgheit
60 kg·m², Radstand 1,45 m, Schwerpunkt 0,55 m hoch, Reifen als Feder-Dämpfer (200 kN/m, 3 kNs/m) — typische Werte
(**Annahme**). Gabel und Vorderrad tragen gegen die Anprallfläche eine plastische Kennlinie (25 kN bei 10 cm, Plateau bis
45 kN bei 40 cm, dann Rahmen/Motor), in Reihe mit der Steifigkeit des PKW (Seite 440 N/mm, Front 300 N/mm, beide
**Annahme**). Weil die Kraft auf Achshöhe unter dem Schwerpunkt angreift, hebt das Heck ab und das Motorrad kippt über
das Vorderrad. Ergebnis bei 48 km/h gegen die PKW-Seite: Gabel ca. 40 cm, Delle ca. 13 cm, Gabelkraft max. ca. 58 kN,
Nicken 45° nach 0,3 s. Lucernoni [133] misst die Radstandverkürzung in 15 Barrierentests (8–37 km/h); die Zahlen
stehen im Volltext und sind hier noch nicht übernommen — Kennlinie damit prüfen.

**Anprallkonfigurationen.** Die sieben Konfigurationen der ISO 13232-2 [132] (Tabelle 1, aus Unfalldaten abgeleitet)
plus Alleinsturz sind in der Sandbox unter „Konfiguration“ wählbar. Code: Kontaktpunkt PKW, Kontaktpunkt Motorrad,
Winkel – Geschwindigkeit PKW/Motorrad in m/s (z. B. 413-6,7/13,4: Motorrad mit 13,4 m/s = 48 km/h in die Seite eines
PKW mit 6,7 m/s, 90°). Der PKW fährt kinematisch und behält seine Geschwindigkeit; seine Seite bzw. Front gibt als Delle
nach. Beim Anprall PKW-Front in die Motorradseite (143-9,8/0) wird das stehende Motorrad mitgerissen und kippt um.
Alleinsturz: das Motorrad rutscht weg, kippt in 0,35 s auf die Seite und schlittert mit µ 0,45 aus (**Annahme**).

**Fahrer.** Ragdoll rittlings mit Helm (Kopf 1,25-fach), prallt gegen Tank (Becken, Bauch — die Beine streifen ihn
ohne Kollision), Lenker und den PKW. Gurt und Airbag gibt es nicht; im Verkehrsszenario gilt der Fahrer nicht als
eingeklemmt.

**Im Verkehrsszenario** ist das Motorrad ein Fahrzeugtyp (280 kg mit Fahrer, 2,1 × 0,8 m, Front = Gabel-Kennlinie).
Vorlage „Linksabbieger übersieht Motorrad“ (60 km/h in die Beifahrerseite eines abbiegenden PKW mit 20 km/h): Gabel
44 cm, PKW-Seite 18 cm, Δv Motorrad 58 km/h.

**Grenzen.** Kein Rollen und Gieren beim Anprall (schräge Konfigurationen wirken nur über die Bewegung des PKW, die
Anprallfläche steht quer zur Fahrtrichtung); keine Rückwirkung des Fahrers auf das Motorrad; im Verkehrsszenario kein
Nicken (dort nur Draufsicht). Das Nicken steigt ohne Bodenkontakt des Lenkers weiter (bis über 100° nach 0,8 s).
Test: `MotorcycleChecks`, `TrafficChecks`.

## Scheibenbruch (`GlassBreak`, `GlassCrack`, `CrashRig.Glass.cs`)

**Zwei Glasarten.** Die Frontscheibe ist Verbundsicherheitsglas (VSG, zwei Glasschichten mit Folie): Sie reißt beim
Anprall spinnennetzartig (radiale und ringförmige Risse, Bruchkern im Zentrum), bleibt im Rahmen und wölbt sich. Seiten-
und Heckscheiben sind meist Einscheibensicherheitsglas (ESG): Sie zerfallen auf einmal in Würfel von ca. 1 cm Kantenlänge.
Typische Folge sind viele kleine, oberflächliche Schnitte an Gesicht, Hals und Arm auf der Anprallseite („dicing
injuries“). Ein Spinnennetz in der Frontscheibe gilt präklinisch als Hinweis auf einen Kopfanprall (SHT, HWS).

**Wann.** Während der Rechnung prüft jedes aufgezeichnete Bild (2 ms), ob ein Körperteil die Frontscheibe berührt. Ab
3 m/s senkrecht zur Scheibe reißt sie; der Radius des Rissbilds wächst mit der Geschwindigkeit (7 cm an der Schwelle,
+3 cm je m/s, höchstens 35 cm). Die Scheibe wölbt sich in Bewegungsrichtung so tief, wie der Körper einsinkt, und bleibt
danach halb so tief durchgebogen (höchstens 12 cm). ESG zerfällt, sobald der Rahmen an der Scheibe 3 cm eindrückt
(Seite) bzw. das Heck 25 cm knautscht; bei mehr als 75 cm Front-Knautschweg reißt die Frontscheibe von den unteren Ecken.
Alle Schwellen und Größen sind **Annahmen** für die Darstellung, keine Messwerte.

**Darstellung.** Risse sind an Dreiecke der Scheibe verankert und folgen jeder Verformung. Die Glaswürfel fliegen ohne
Physik (Wurfparabel, dann Rutschen mit µ 0,6), als Funktion der Zeit — Wiedergabe und Spulen zeigen immer dasselbe.
Sitzt jemand neben der zerfallenen Scheibe (Kopf höchstens 75 cm vor oder hinter ihrer Mitte), bekommt er an Kopf,
Ober- und Unterarm dieser Seite das Zeichen „Glassplitterverletzungen“.

**Grenzen.** Würfel kollidieren nicht (fliegen durch Sitze und Personen); die gerissene Frontscheibe wird in der Physik
nicht weicher; Seitenscheiben brechen nicht durch direkten Kopfanprall. Test: `GlassChecks`.

## Sichtbare Frakturen (`FractureSpecs`, `FractureDisplay`, `CrashRig.Fractures.cs`)

Ist der Knochen in der Rechnung gebrochen, folgt die Haut den beiden Teilen aus der Physik (`BoneShaft`). Der gezeichnete Knick unten gilt nur für gewürfelte Brüche.

**Welche.** Nach der Rechnung würfelt die Sandbox die Verletzungen mit demselben Startwert und derselben Kalibrierung wie
für den Schockraum — die Fehlstellung beim Abspielen passt also genau zu den Frakturen, die der Fall später hat.
Sichtbar werden Femurschaft- und Unterschenkelfrakturen (geschlossen und offen).

**Wann und wohin.** Zeitpunkt: Spitze der Kontaktkraft am Segment (beim Femur notfalls am Unterschenkel, Knie gegen
Armaturenbrett). Richtung: Das distale Fragment weicht zur Anprallseite aus, wie beim Biegebruch durch einen seitlichen
Stoß (Stoßstange gegen Unterschenkel). Bruchstelle: Schaftmitte (Femur 50 %, Unterschenkel 55 % vom Knie);
Achsenknick 18° (Femur), 22° (Unterschenkel), 28° (offen), aufgebaut in 15 ms. Alles **Annahmen** (Darstellung).

**Wie.** Die Haut bekommt an der Bruchstelle einen zusätzlichen Knochen (±3 cm weicher Übergang); Segmente distal davon
zeichnet sie über Anzeige-Kopien, die der Physik folgen und mitgedreht werden. Bei nur gewürfelten Brüchen bewegt
sich das Ragdoll wie mit intaktem Knochen weiter (Grenze). Test: `FractureChecks`.

## Verformbares Fahrzeug aus Punkten und Balken (`SoftBody.cs`, Prototyp)

**Prinzip.** Wie in Soft-Body-Fahrzeugsimulationen besteht das Fahrzeug aus Massepunkten und Balken. Jeder Balken trägt
elastisch bis zu seiner Fließkraft, verformt sich darüber bleibend (ideal plastisch, Druck und Zug getrennt), reißt ab
60 % bleibender Dehnung und blockiert unter 25 % seiner Länge. Knautschen, Falten und Abreißen entstehen daraus von
selbst; die Verformung ist nicht mehr vorgegeben. Explizite Integration mit ca. 19 µs Schrittweite.

**PKW-Gerüst.** Aus dem Umriss (`CarProfile`): je 20 cm eine Station mit zehn Punkten (Schweller, Gürtellinie, Dach,
Bodenmitte, zwei Längsträger), dazwischen Längs-, Quer- und Diagonalbalken — 248 Punkte, 1268 Balken. Vorn und hinten
weiche Knautschzonen, dazwischen die steife Fahrgastzelle; der Motorblock (250 kg) ist ein steifer Würfel 60 cm hinter
dem Stoßfänger, über Streben an der Spritzwand abgestützt (zweite Stufe der Kennlinie, sobald er an der Wand steht).

**Kalibrierung.** Die Fließkräfte (Blech vorn 21 kN, Längsträger 4-fach, Streben 150 kN, Zelle 120 kN) sind so
eingestellt, dass der Knautschweg gegen die starre Wand zur Front-Kennlinie des PKW passt (vehicle_model.json):
30 km/h 23 cm (Kennlinie 24), 56 km/h 61 cm (58), 80 km/h 76 cm (80). Bei 56 km/h: Verzögerung der Zelle bis 47 g
(10-ms-Mittel), Zelle 1 cm kürzer, über 75 % der Bewegungsenergie in bleibender Verformung. Die einzelnen Fließkräfte
sind **Annahmen**; belegt ist nur die Summe über die Kennlinie.

**Kopplung an den Insassen (PKW frontal, `SoftCrashRun`).** Das Gerüst wird mit dem Insassenmodell mitgerechnet: Die
Fahrgastzelle des Ragdolls bewegt sich mit der Geschwindigkeit der Gerüst-Zelle (über 2 ms geglättet), Armaturenbrett
und Lenkrad (60 %) folgen dem Eindringen der Spritzwand Richtung Sitz (über 3 ms geglättet). Nach 250 ms rollt das
Fahrzeug mit 6 m/s² aus (Annahme). Das ersetzt den Halbsinus-Puls (100 ms, Spitze 22 g bei 50 km/h) durch einen
kürzeren, spitzeren Verlauf (bei 50 km/h ca. 58 cm Knautschweg, Spitze ca. 40 g) — die Insassenwerte fallen damit
höher aus und sind **nicht neu kalibriert**. In der Sandbox umschaltbar („Fahrzeug: verformbar / fester Verlauf“).
Der Insasse wirkt nicht auf das Gerüst zurück (seine Masse steckt in den 1500 kg).

**Grenzen des Prototyps.** Bisher nur „PKW frontal“ gegen die starre Wand. Keine Schwerkraft, Räder
oder Aufhängung; Teile kollidieren nicht miteinander (nur das Blockieren begrenzt); kein zweites
Fahrzeug. Versetzter Anprall (40 %) rechnet plausibel (mehr Knautschweg, Zelle eingedrückt, Fahrzeug
dreht sich), ist aber nicht an Messdaten geprüft. Über ca. 80 km/h ist die Knautschzone aufgebraucht und das Ergebnis
nicht mehr belastbar. Test: `SoftBodyChecks`.

## MANV-Vorsichtung (`triage.json`, `Data/Triage.cs`)

Vorsichtung Erwachsener nach mSTaRT [128]: gehfähig → grün (T3); keine Atmung nach Freimachen der Atemwege → schwarz;
Atemfrequenz > 30/min → rot (T1); Radialispuls nicht tastbar → rot; Aufforderungen nicht befolgt → rot; sonst gelb (T2).
Die ärztliche Sichtung bestätigt oder korrigiert danach (nicht simuliert). Befunde aus der Mock-Physiologie 1 s nach
Szenariobeginn — Verletzungen mit späterem Beginn (z. B. Spannungspneu) sind noch unauffällig und werden markiert.
**Annahmen** des Simulators: Radialispuls tastbar ab systolisch 80 mmHg (Neidel [129] prüfen für das Pulskriterium
Grenzen von 60–130 mmHg), Aufforderungen befolgt ab GCS 13, gehfähig bei GCS ≥ 14, systolisch ≥ 90 mmHg, SpO2 ≥ 90 %,
AF ≤ 30 und ohne Verletzung an Becken/Beinen oder bereits wirksame Verletzung ab AIS 4. Über 100 Zufallslagen: rot 23 %,
gelb 46 %, grün 31 %; 8 % der Grünen haben eine (später auffällige) Verletzung ab AIS 4 — die bekannte Untertriage-Gefahr
der Gehfähigkeit als einzigem Grün-Kriterium [129]. Test: `TriageChecks`, Abgleich C#/JS in `run_parity.sh`.

## Eingeklemmt und technische Rettung (`rescue.json`, `Data/Rescue.cs`)

Aus der berechneten Verformung am Sitzplatz (Eindringen der eigenen Tür, Fußraum/Armaturenbrett bei den vorderen Sitzen,
verteilt wie im Rig) folgt die Lage: **eingeklemmt**, wenn der Fußraum ≥ 10 cm oder die Tür am Sitz ≥ 25 cm eindrückt;
**eingeschlossen**, wenn die eigene Tür ≥ 15 cm verformt ist (klemmt) — NHTSA-Test 8560 meldet nach 258 mm Verformung
verklemmte Türen [126]; sonst frei, aber ggf. „medizinisch eingeklemmt“ (kann wegen Verletzung/Bewusstsein nicht selbst
heraus). Etwa 12 % der eingeschlossenen Unfallopfer sind tatsächlich körperlich eingeklemmt, 88 % „medizinisch“; sie sind
schwerer verletzt (ISS 18 gegen 13) und sterben häufiger (8,9 % gegen 5,0 %) [131]. Schwellen sind **Annahmen**.

Rettungsarten und Befreiungszeiten: Selbstbefreiung 2 min, Sofortrettung (Rautek) 3 min, schnelle Rettung (Tür ab)
12 min (**Annahmen**), schonende Rettung mit Dachabnahme 30 min — Median der Feuerwehr-Befreiung 30 min (IQR 24–38),
erster begrenzter Zugang nach ca. 8 min [130]. Eingeklemmt +10 min, eingeschlossen +5 min (außer schonend). Sofortrettung
und Selbstbefreiung sind bei Einklemmung nicht möglich. Bis zum Schockraum kommen Eintreffen 8 min, Versorgung 7 min und
Transport 12 min hinzu (**Annahmen**): frei und gehfähig 29 min, eingeklemmt mit schonender Rettung 67 min. Die Zeit
bestimmt den präklinischen Blutverlust des Falls; die Sichtung vor Ort rechnet mit dem Stand beim Eintreffen.
Automatische Wahl: eingeklemmt → schonend; gehfähig → selbst; rot (T1) → sofort; sonst schnell — in der Sandbox je Person
änderbar. Ein Nutzen der schonenden Rettung für die Wirbelsäule ist nicht modelliert. Test: `RescueChecks`.

## Offene Punkte

Die offenen Punkte und der Arbeitsstand stehen jetzt in [`ROADMAP.md`](ROADMAP.md).

## Quellen

1. American College of Surgeons. *Advanced Trauma Life Support (ATLS) Student Course Manual*, 10th ed. Chicago: ACS; 2018.
2. DGU/DGOU. *S3-Leitlinie Polytrauma/Schwerverletzten-Behandlung*. AWMF-Register-Nr. 187-023, Version 5.0 (2025). [Leitlinienreport](https://register.awmf.org/assets/guidelines/187-023m_S3_KF_Polytrauma-Schwerverletzten-Behandlung_2026-05.pdf) · [MAGICapp](https://app.magicapp.org/#/guideline/8812)
3. Mutschler M, Nienaber U, Brockamp T, et al. Renaissance of base deficit for the initial assessment of trauma patients: a base deficit-based classification for hypovolemic shock developed on data from 16,305 patients derived from the TraumaRegister DGU. *Crit Care*. 2013;17:R42. [doi:10.1186/cc12555](https://doi.org/10.1186/cc12555)
4. Mutschler M, Nienaber U, Brockamp T, et al. A critical reappraisal of the ATLS classification of hypovolaemic shock: does it really reflect clinical reality? *Resuscitation*. 2013;84(3):309-313.
5. Mutschler M, Nienaber U, Münzberg M, et al. Assessment of hypovolaemic shock at scene: is the PHTLS classification of hypovolaemic shock really valid? *Emerg Med J*. 2014;31(1):35-40. [Artikel](https://emj.bmj.com/content/31/1/35)
6. Mutschler M, Nienaber U, Münzberg M, et al. The Shock Index revisited – a fast guide to transfusion requirement? *Crit Care*. 2013;17:R172. [doi:10.1186/cc12851](https://doi.org/10.1186/cc12851)
7. Devaney GL, Tarrant SM, Weaver N, King KL, Balogh ZJ. Major Pelvic Ring Injuries: Fewer Transfusions Without Deaths from Bleeding During the Last Decade. *World J Surg*. 2023;47(5):1136-1143. [doi:10.1007/s00268-023-06897-7](https://doi.org/10.1007/s00268-023-06897-7)
8. Croce MA, Magnotti LJ, Savage SA, Wood GW, Fabian TC. Emergent pelvic fixation in patients with exsanguinating pelvic fractures. *J Am Coll Surg*. 2007;204(5):935-939.
9. Ghaemmaghami V, Sperry J, Gunst M, et al. Effects of early use of external pelvic compression on transfusion requirements and mortality in pelvic fractures. *Am J Surg*. 2007;194(6):720-723.
10. BestBETs. Pelvic compression devices: Panacea or myth? [bestbets.org](https://www.bestbets.org/bets/pelvic-compression-devices-panacea-or-myth/)
11. Lieurance R, Benjamin JB, Rappaport WD. Blood loss and transfusion in patients with isolated femur fractures. *J Orthop Trauma*. 1992;6(2):175-179. (Zahlen bisher aus [Sekundärquelle](https://www.crisis-medicine.com/femur-fracture-blood-loss/))

12. Roberts DJ, et al. Clinical Presentation of Patients With Tension Pneumothorax: A Systematic Review. *Ann Surg*. 2015;261(6):1068-1078. [doi:10.1097/SLA.0000000000001073](https://doi.org/10.1097/SLA.0000000000001073)
13. Ahmad SJS, et al. Meta-analysis of the optimal needle length and decompression site for tension pneumothorax and consensus recommendations on current ATLS and ETC guidelines. *World J Emerg Surg*. 2025;20:39. [doi:10.1186/s13017-025-00613-7](https://doi.org/10.1186/s13017-025-00613-7)

14. Trentzsch H, Huber-Wagner S. S3-Leitlinie Polytrauma/Schwerverletzten-Behandlung: Neuerungen 2016. *Bayerisches Ärzteblatt*. 2017;(1-2):8-14. [PDF](https://www.bayerisches-aerzteblatt.de/fileadmin/aerzteblatt/ausgaben/2017/01/einzelpdf/BAB_1-2_2017_8_14.pdf) — Empfehlungen und Empfehlungsgrade der Version 2016; in der aktuellen Version 5.0 prüfen
15. Deutsches Ärzteblatt. Unfallchirurgen melden mehr Schwerverletzte (TraumaRegister DGU, Jahresbericht 2016). 15.09.2017. [Artikel](https://www.aerzteblatt.de/news/unfallchirurgen-melden-mehr-schwerverletzte-3f5de2e0-a89d-4b1b-a311-ebff9ae5bffd)
16. Duchesne J, McLafferty BJ, Broome JM, et al. Every minute matters: Improving outcomes for penetrating trauma through prehospital advanced resuscitative care. *J Trauma Acute Care Surg*. 2024. [doi:10.1097/TA.0000000000004363](https://doi.org/10.1097/TA.0000000000004363)

17. Chesnut RM, et al. The role of secondary brain injury in determining outcome from severe head injury. *J Trauma*. 1993;34(2):216-222. [Abstract](https://www.qxmd.com/r/8459458)
18. Böttiger BW, et al. DGAInfo zur S3-Leitlinie Polytrauma/Schwerverletzten-Behandlung. *Anästh Intensivmed*. 2011;52:S693-S700. [PDF](https://www.ai-online.info/images/ai-ausgabe/2011/11-2011/supplement-10-2011/2011_11_S693-S700_SUPPLEMENT%20Nr.%2010%20-%202011%20-%20Trauma-Update%20%20S3-Leitlinie%20Polytrauma.pdf)
19. Brain Trauma Foundation. *Guidelines for the Management of Severe Traumatic Brain Injury*, 4th ed. 2016. (Zusammenfassung: [UMEM](https://em.umaryland.edu/educational_pearls/3108/))
20. Extradural hematoma: analysis of 146 cases. *Childs Nerv Syst*. 1993;9(2):96-99. [doi:10.1007/BF00305316](https://doi.org/10.1007/BF00305316)

21. Rossaint R, Afshari A, Bouillon B, et al. The European guideline on management of major bleeding and coagulopathy following trauma: sixth edition. *Crit Care*. 2023;27:80. [doi:10.1186/s13054-023-04327-7](https://doi.org/10.1186/s13054-023-04327-7)

22. Yoganandan N, Pintar FA, Gennarelli TA, Maltese MR. Patterns of abdominal injuries in frontal and side impacts. *Annu Proc Assoc Adv Automot Med*. 2000;44:17-36. [TRID](https://trid.trb.org/View/710752)
23. Newgard CD, et al. National guideline for the field triage of injured patients: recommendations of the National Expert Panel on Field Triage, 2021. *J Trauma Acute Care Surg*. 2022;93(2):e49-e60.
24. Falls from Great Heights: Risk to Sustain Severe Thoracic and Pelvic Injuries Increases with Height of the Fall. *J Clin Med*. 2021;10(11):2307.

25. NHTSA. Federal Motor Vehicle Safety Standards; Occupant Crash Protection (FMVSS No. 208), Final Rule. 65 FR 30680; 2000.
26. NHTSA. Consumer Information; New Car Assessment Program. 73 FR 40016; 11.07.2008. [PDF](https://www.nhtsa.gov/sites/nhtsa.gov/files/nhtsa-2006-26555-0114_0.pdf)
27. Prasad P, Mertz HJ, et al. Evaluation of the field relevance of several injury risk functions. *Stapp Car Crash J*. 2010;54:49-72.
28. Head Injury Criterion – mini review. *Am J Biomed Sci Res*. 2019;5(2). [Artikel](https://biomedgrid.com/fulltext/volume5/head-injury-criterion-mini-review.000957.php)
29. de Leva P. Adjustments to Zatsiorsky-Seluyanov's segment inertia parameters. *J Biomech*. 1996;29(9):1223-1230.
30. Euro NCAP. Assessment Protocol – Adult Occupant Protection. [euroncap.com](https://www.euroncap.com/en/for-engineers/protocols/)

31. Lau IV, Viano DC. The Viscous Criterion – Bases and Applications of an Injury Severity Index for Soft Tissues. SAE 861882; 1986. [SAE](https://saemobilus.sae.org/papers/viscous-criterion-bases-applications-injury-severity-index-soft-tissues-861882)
32. SAE J211-1 / ISO 6487. Instrumentation for impact test – Electronic instrumentation (Kanalfilterklassen CFC). [Übersicht](https://www.dadisp.com/cfc1.htm)
33. NHTSA. FMVSS 208 Test Report 2004 Jeep Liberty (Test v05137). [PDF](https://nrd-static.nhtsa.dot.gov/reports/vehdb/v00000/v05100/v05137R007.pdf)
34. Injury Criteria and Motor Vehicle Regulations (Tabellen zu FMVSS 208 / ECE R94). [Artikel](https://musculoskeletalkey.com/injury-criteria-and-motor-vehicle-regulations/)
35. Lobdell TE, et al. Impact response of the human thorax. In: Human Impact Response. Plenum; 1973.

36. Mitsuhashi N, Fujieda K, Tamura T, Kawamoto S, Takagi T, Okubo K. BodyParts3D: 3D structure database for anatomical concepts. *Nucleic Acids Res*. 2009;37(Database issue):D782-D785. [doi:10.1093/nar/gkn613](https://doi.org/10.1093/nar/gkn613) · Daten: [lifesciencedb.jp/bp3d](https://lifesciencedb.jp/bp3d/), CC BY-SA 2.1 Japan

37. ICRU Report 46: Photon, Electron, Proton and Neutron Interaction Data for Body Tissues. International Commission on Radiation Units and Measurements; 1992. Dichten wie dort tabelliert, hier übernommen aus Tab. 2 in: Evaluation of CT calibration curves from stoichiometric and tissue substitute methods according to tissue characteristics. Radioprotection. 2019;54(2):117-123. doi:10.1051/radiopro/2019011 [Link](https://www.radioprotection.org/articles/radiopro/full_html/2019/02/radiopro180050/T2.html)
38. Reilly DT, Burstein AH. The elastic and ultimate properties of compact bone tissue. J Biomech. 1975;8(6):393-405. doi:10.1016/0021-9290(75)90075-5 [Link](https://lakeslab.ep.wisc.edu/BoneAniso.html)
39. Park JB. Biomaterials: An Introduction. Plenum Press; 1979. Zitiert nach der Zusammenstellung von R. Lakes (University of Wisconsin). [Link](https://lakeslab.ep.wisc.edu/BoneAniso.html)
40. Kemper AR. Material Properties of Human Rib Cortical Bone from Dynamic Tension Coupon Testing. Masterarbeit, Virginia Polytechnic Institute and State University; 2005. Veröffentlicht als: Kemper AR, McNally C, Kennedy EA, et al. Stapp Car Crash J. 2005;49:199-230 (SAE 2005-22-0010). [Link](https://vtechworks.lib.vt.edu/bitstream/10919/43709/1/KemperThesis.pdf)
41. Zhou B, Liu XS, Wang J, Lu XL, Fields AJ, Guo XE. Dependence of mechanical properties of trabecular bone on plate-rod microstructure determined by individual trabecula segmentation (ITS). J Biomech. 2014;47(3):702-708. doi:10.1016/j.jbiomech.2013.11.039 [Link](https://escholarship.org/content/qt81m8h5pk/qt81m8h5pk.pdf)
42. Ní Annaidh A, Bruyère K, Destrade M, Gilchrist MD, Otténio M. Characterization of the anisotropic mechanical properties of excised human skin. J Mech Behav Biomed Mater. 2012;5(1):139-148. [Link](https://arxiv.org/abs/1302.3022)
43. Kemper AR, Santago AC, Stitzel JD, Sparks JL, Duma SM. Biomechanical response of human liver in tensile loading. Ann Adv Automot Med. 2010;54:15-26. [Link](https://vtechworks.lib.vt.edu/handle/10919/32768)
44. Kemper AR, Santago AC, Stitzel JD, Sparks JL, Duma SM. Biomechanical response of human spleen in tensile loading. J Biomech. 2012;45(2):348-355. doi:10.1016/j.jbiomech.2011.10.022 [Link](https://wbldb.lievers.net/10027917.html)
45. Yoganandan N, Nahum AM, Melvin JW (Hrsg.). Accidental Injury: Biomechanics and Prevention. 3. Aufl. Springer; 2015. Kap. 14: Impact and Injury Response of the Abdomen (Tabellen der Materialeigenschaften). [Link](https://www.springer.com/us/book/9781493917310)
46. Rouvière O, Yin M, Dresner MA, et al. MR elastography of the liver: preliminary results. Radiology. 2006;240(2):440-448. doi:10.1148/radiol.2402050606 [Link](https://pubs.rsna.org/doi/10.1148/radiol.2402050606)
47. Siripurapu et al. Material and Failure Modeling of Human Kidney (Poster). Injury Biomechanics Symposium, Ohio State University; 2013. [Link](https://ibrc.osu.edu/wp-content/uploads/2013/12/Siripurapu_Poster_2013.pdf)
48. Budday S, Sommer G, Birkl C, et al. Mechanical characterization of human brain tissue. Acta Biomater. 2017;48:319-340. doi:10.1016/j.actbio.2016.10.036 [Link](https://cris.fau.de/publications/121788744/)
49. Green MA, Bilston LE, Sinkus R. In vivo brain viscoelastic properties measured by magnetic resonance elastography. NMR Biomed. 2008;21(7):755-764. Zitiert nach Tab. 1 in: Bartlett RD, Choi D, Phillips JB. Biomechanical properties of the spinal cord: implications for tissue engineering and clinical translation (UCL). [Link](https://discovery-pp.ucl.ac.uk/1514941/)
50. Mohan D, Melvin JW. Failure properties of passive human aortic tissue. I—Uniaxial tension tests. J Biomech. 1982;15(11):887-893. doi:10.1016/0021-9290(82)90055-0 [Link](https://deepblue.lib.umich.edu/items/f9c46d14-7802-431a-8387-b5fe1844b71f)
51. Li et al. Failure properties of healthy human descending thoracic aorta (proximal/distal, Alter 27–86 J., n = 50). Front Bioeng Biotechnol. 2023;11:1178199. doi:10.3389/fbioe.2023.1178199 [Link](https://www.frontiersin.org/journals/bioengineering-and-biotechnology/articles/10.3389/fbioe.2023.1178199/full)
52. Lee MC, Haut RC. Insensitivity of tensile failure properties of human bridging veins to strain rate: implications in biomechanics of subdural hematoma. J Biomech. 1989;22(6-7):537-542. [Link](https://wbldb.lievers.net/10147592.html)
53. Sunderland S, Bradley KC. Stress-strain phenomena in human peripheral nerve trunks. Brain. 1961;84:102-119. Zitiert nach: Kleinrensink GJ et al. Mechanical tension in the median nerve. Clin Biomech. 1995;10(5):240-244. [Link](https://repub.eur.nl/pub/73013/REPUB_73013_OA.pdf)
54. Weber M, Rothschild MA, Niehoff A. Anisotropic and age-dependent elastic material behavior of the human costal cartilage. Sci Rep. 2021;11:13618. doi:10.1038/s41598-021-93176-x [Link](https://www.nature.com/articles/s41598-021-93176-x)
55. Gaur P, Chawla A, Verma K, et al. Characterisation of human diaphragm at high strain rate loading. J Mech Behav Biomed Mater. 2016;60:603-616. [Link](https://www.imechanica.org/sites/default/files/diaphragm.pdf)
56. Howes MK, Hardy WN. Dynamic material properties of the post-mortem human colon. Proc IRCOBI Conf. 2013 (Paper 20). [Link](https://wbldb.lievers.net/10098480.html)
57. Polio SR et al. Cross-platform mechanical characterization of lung tissue. PLoS One. 2018. Zitiert nach: An analytical model for estimating alveolar wall elastic moduli from lung tissue uniaxial stress-strain curves. Front Physiol. 2020;11:121. doi:10.3389/fphys.2020.00121 [Link](https://www.frontiersin.org/articles/10.3389/fphys.2020.00121/full)

58. Hardy WN, Schneider LW, Rouhana SW. Abdominal impact response to rigid-bar, seatbelt, and airbag loading. *Stapp Car Crash J*. 2001;45:1-32. (Werte zitiert nach Kap. 14 in Accidental Injury, 3. Aufl., Springer 2015)
59. Viano DC, Lau IV, Asbury C, King AI, Begeman P. Biomechanics of the human chest, abdomen, and pelvis in lateral impact. *Accid Anal Prev*. 1989;21(6):553-574. [TRID](https://trid.trb.org/View/302819)
60. Cavanaugh JM, Nyquist GW, Goldberg SJ, King AI. Lower abdominal tolerance and response. SAE 861878; 1986. (zitiert nach Kap. 14 in Accidental Injury)

61. Harbo T, Brincks J, Andersen H. Maximal isokinetic and isometric muscle strength of major muscle groups related to age, body mass, height, and sex in 178 healthy subjects. *Eur J Appl Physiol*. 2012;112:267-275. [PDF](https://scispace.com/pdf/maximal-isokinetic-and-isometric-muscle-strength-of-major-4p5ixgnfk2.pdf)
62. Vasavada AN, Li S, Delp SL. Three-dimensional isometric strength of neck muscles in humans. *Spine*. 2001;26(17):1904-1909.
63. Unver F, Gur Kabul E, Buke M, Unver B. Trunk flexor and extensor muscle strength capacity in healthy individuals. *Turk J Sports Med*. 2024;59(3):112-118. [Artikel](https://journalofsportsmedicine.org/full-text/735/eng)
64. Anderson DE, Madigan ML, Nussbaum MA. Maximum voluntary joint torque as a function of joint angle and angular velocity. *J Biomech*. 2007;40(14):3105-3113. [CDC](https://stacks.cdc.gov/view/cdc/188754)
65. Kempter F, Lantella L, Stutzig N, Fehr J, Siebert T. Role of rotated head postures on volunteer kinematics and muscle activity in braking scenarios performed on a driving simulator. *Ann Biomed Eng*. 2023;51(4):771-782. [PDF](https://link.springer.com/content/pdf/10.1007/s10439-022-03087-9.pdf)
66. Kumar S, Ferrari R, Narayan Y. Kinematic and electromyographic response to whiplash loading in low-velocity whiplash impacts — a review. *Clin Biomech*. 2005;20:343-356. (zitiert nach 65)
67. Kemper AR, Beeman SM, Duma SM. Chest deflection of relaxed and braced human occupants in low severity frontal sled tests. Proc. 38th Int. Workshop on Human Subjects for Biomechanical Research; 2010. [Abstract](https://wbldb.lievers.net/10123431.html)

Angaben ohne Link (4, 8, 9, 23, 24, 25, 27, 29, 35) sind aus Referenzlisten übernommen und vor Zitation in einer Arbeit im Original zu prüfen.
68. Langlois NEI, Gresham GA. The ageing of bruises: a review and study of the colour changes with time. *Forensic Sci Int*. 1991;50(2):227-238. [DOI](https://doi.org/10.1016/0379-0738(91)90154-B)
69. de Gennes P-G, Brochard-Wyart F, Quéré D. *Capillarity and Wetting Phenomena*. Springer; 2004. Kap. 2. [DOI](https://doi.org/10.1007/978-0-387-21656-0)
70. Rosina J, Kvašňák E, Šuta D, Kolářová H, Málek J, Krajči L. Temperature dependence of blood surface tension. *Physiol Res*. 2007;56(Suppl 1):S93-S98. [PDF](https://www.biomed.cas.cz/physiolres/pdf/56/56_S93.pdf)
71. Kenner T. The measurement of blood density and its meaning. *Basic Res Cardiol*. 1989;84(2):111-124. [DOI](https://doi.org/10.1007/BF01907921)
72. White FM. *Fluid Mechanics*. 7th ed. McGraw-Hill; 2011. Kap. 3 (Bernoulli, Austrittsgeschwindigkeit).
73. Malbrain MLNG, Peeters Y, Wise R. The neglected role of abdominal compliance in organ-organ interactions. *Crit Care*. 2016;20:67. [DOI](https://doi.org/10.1186/s13054-016-1220-x)
74. Sondeen JL, Coppes VG, Holcomb JB. Blood pressure at which rebleeding occurs after resuscitation in swine with aortic injury. *J Trauma*. 2003;54(5 Suppl):S110-S117. [DOI](https://doi.org/10.1097/01.TA.0000047220.81795.3D)
75. Ait-Oufella H, Lemoinne S, Boelle PY, et al. Mottling score predicts survival in septic shock. *Intensive Care Med*. 2011;37(5):801-807. [DOI](https://doi.org/10.1007/s00134-011-2163-y)
76. Lundsgaard C, Van Slyke DD. Cyanosis. *Medicine (Baltimore)*. 1923;2(1):1-76. [DOI](https://doi.org/10.1097/00005792-192302010-00001)
77. Green S. Real-time approximations to subsurface scattering. In: Fernando R, ed. *GPU Gems*. Addison-Wesley; 2004. Kap. 16. [Online](https://developer.nvidia.com/gpugems/gpugems/part-iii-materials/chapter-16-real-time-approximations-subsurface-scattering)
78. Weyrich T, Matusik W, Pfister H, et al. Analysis of human faces using a measurement-based skin reflectance model. *ACM Trans Graph*. 2006;25(3):1013-1024. [DOI](https://doi.org/10.1145/1141911.1141987)
79. Bremmer RH, de Bruin KG, van Gemert MJC, van Leeuwen TG, Aalders MCG. Forensic quest for age determination of bloodstains. *Forensic Sci Int*. 2012;216(1-3):1-11. [DOI](https://doi.org/10.1016/j.forsciint.2011.07.027)
80. Stam B, van Gemert MJC, van Leeuwen TG, Aalders MCG. How the blood pool properties at onset affect the temporal behavior of simulated bruises. *Med Biol Eng Comput*. 2012;50(2):165-171. [DOI](https://doi.org/10.1007/s11517-012-0860-5)
81. Desmoulin GT, Anderson GS. Contusion mechanics: a minimum tolerance test (Abstract). Injury Biomechanics Research Center, Ohio State University; 2007. [PDF](https://ibrc.osu.edu/wp-content/uploads/2014/01/Desmoulin_Abstract_2007.pdf)
82. Sharkey EJ, Cassidy M, Brady J, Gilchrist MD, Nic Daeid N. Investigation of the force associated with the formation of lacerations and skull fractures. *Int J Legal Med*. 2012;126(6):835-844. [DOI](https://doi.org/10.1007/s00414-011-0608-z)
83. Monnet X, Teboul JL. Passive leg raising: five rules, not a drop of fluid! *Crit Care*. 2015;19:18. [DOI](https://doi.org/10.1186/s13054-014-0708-5)
84. Winter DA. *Biomechanics and Motor Control of Human Movement*. 4th ed. Wiley; 2009. Kap. 4. [DOI](https://doi.org/10.1002/9780470549148)
85. Alexy T, Detterich J, Connes P, et al. Physical properties of blood and their relationship to clinical conditions. *Front Physiol*. 2022;13:906768. [DOI](https://doi.org/10.3389/fphys.2022.906768)
86. Xu X, Rioux TP, Castellani MP. The specific heat of the human body is lower than previously believed: The journal *Temperature* toolbox. *Temperature*. 2022;10(2):235-239. [DOI](https://doi.org/10.1080/23328940.2022.2088034)
87. Sessler DI. Temperature monitoring and perioperative thermoregulation. *Anesthesiology*. 2008;109(2):318-338. [PubMed](https://pubmed.ncbi.nlm.nih.gov/18648241/)
88. Wolberg AS, Meng ZH, Monroe DM, Hoffman M. A systematic evaluation of the effect of temperature on coagulation enzyme activity and platelet function. *J Trauma*. 2004;56(6):1221-1228. [DOI](https://doi.org/10.1097/01.ta.0000064328.97941.fc)
89. Meng ZH, Wolberg AS, Monroe DM, Hoffman M. The effect of temperature and pH on the activity of factor VIIa: implications for the efficacy of high-dose factor VIIa in hypothermic and acidotic patients. *J Trauma*. 2003;55(5):886-891. [PubMed](https://pubmed.ncbi.nlm.nih.gov/14608161/)
90. Brohi K, Singh J, Heron M, Coats T. Acute traumatic coagulopathy. *J Trauma*. 2003;54(6):1127-1130.
91. CRASH-2 collaborators. The importance of early treatment with tranexamic acid in bleeding trauma patients: an exploratory analysis of the CRASH-2 randomised controlled trial. *Lancet*. 2011;377(9771):1096-1101. [DOI](https://doi.org/10.1016/S0140-6736(11)60278-X)
92. Webster S, Todd S, Redhead J, Wright C. Ionised calcium levels in major trauma patients who received blood in the Emergency Department. *Emerg Med J*. 2016;33(8):569-572. [DOI](https://doi.org/10.1136/emermed-2015-205096)
93. Vale AGG, Govêia CS, Guimarães GMN, et al. Comparison of arterial hypotension incidence during general anesthesia induction – target-controlled infusion vs. bolus injection of propofol: a randomized clinical trial. *Braz J Anesthesiol*. 2024;74(4):844503. [DOI](https://doi.org/10.1016/j.bjane.2024.844503)
94. Lack WD, Karunakar MA, Angerame MR, et al. Type III open tibia fractures: immediate antibiotic prophylaxis minimizes infection. *J Orthop Trauma*. 2015;29(1):1-6. [PubMed](https://pubmed.ncbi.nlm.nih.gov/25526095/)
95. Allsop DL, Perl TR, Warner CY. Force/deflection and fracture characteristics of the temporo-parietal region of the human head. SAE Technical Paper 912907; 1991. [DOI](https://doi.org/10.4271/912907)
96. Thorax Injury Biomechanics. In: Yoganandan N, Nahum AM, Melvin JW (Hrsg.). Accidental Injury: Biomechanics and Prevention. Springer. [Link](https://musculoskeletalkey.com/thorax-injury-biomechanics/)
97. Kroell CK, Schneider DC, Nahum AM. Impact tolerance and response of the human thorax II. SAE Technical Paper 741187; 1974. [DOI](https://doi.org/10.4271/741187)
98. Walilko TJ, Viano DC, Bir CA. Biomechanics of the head for Olympic boxer punches to the face. *Br J Sports Med*. 2005;39(10):710-719. [DOI](https://doi.org/10.1136/bjsm.2004.014126)
99. Kerrigan JR, Drinkwater DC, Kam CY, et al. Tolerance of the human leg and thigh in dynamic latero-medial bending. *Int J Crashworthiness*. 2004;9(6):607-623. [DOI](https://doi.org/10.1533/ijcr.2004.0315)
100. Ní Annaidh A, Cassidy M, Curtis M, Destrade M, Gilchrist MD. Toward a predictive assessment of stab-penetration forces. *Am J Forensic Med Pathol*. 2015;36(3):162-166. [DOI](https://doi.org/10.1097/PAF.0000000000000075)
101. O'Callaghan PT, Jones MD, James DS, Leadbeatter S, Holt CA, Nokes LDM. Dynamics of stab wounds: force required for penetration of various cadaveric human tissues. *Forensic Sci Int*. 1999;104(2-3):173-178. [DOI](https://doi.org/10.1016/S0379-0738(99)00115-2)
102. Nolan G, Hainsworth SV, Rutty GN. Forces generated in stabbing attacks: an evaluation of the utility of the mild, moderate and severe scale. *Int J Legal Med*. 2017. [DOI](https://doi.org/10.1007/s00414-017-1702-7)
103. Bolliger SA, Kneubuehl BP, Thali MJ, Eggert S, Siegenthaler L. Stabbing energy and force required for pocket-knives to pierce ribs. *Forensic Sci Med Pathol*. 2016;12(4). [DOI](https://doi.org/10.1007/s12024-016-9803-z)
104. Bolliger SA, Wallace E, Dobay A, Froehlich Knaute D, Thali MJ, Barrera V. The cutting edge: an investigation into the pressure necessary for cutting skin with different knife blade types. *Int J Legal Med*. 2020;134(3):1133-1140. [DOI](https://doi.org/10.1007/s00414-020-02270-8)
105. Deurenberg P, Weststrate JA, Seidell JC. Body mass index as a measure of body fatness: age- and sex-specific prediction formulas. *Br J Nutr*. 1991;65(2):105-114. [PubMed](https://pubmed.ncbi.nlm.nih.gov/2043597/)
106. Janmahasatian S, Duffull SB, Ash S, Ward LC, Byrne NM, Green B. Quantification of lean bodyweight. *Clin Pharmacokinet*. 2005;44(10):1051-1065.
107. Mosteller RD. Simplified calculation of body-surface area. *N Engl J Med*. 1987;317(17):1098.
108. Lemmens HJ, Bernstein DP, Brodsky JB. Estimating blood volume in obese and morbidly obese patients. *Obes Surg*. 2006;16(6):773-776. [DOI](https://doi.org/10.1381/096089206777346673)
109. Inaba K, Ives C, McClure K, et al. Radiologic evaluation of alternative sites for needle decompression of tension pneumothorax. *Arch Surg*. 2012;147(9):813-818. [DOI](https://doi.org/10.1001/archsurg.2012.751)
110. Mekjavic IB, Mittleman KD, Kakitsuba N. The role of shivering thermogenesis and total body insulation in core cooling rate. *Ann Physiol Anthropol*. 1987;6(2):61-68. [DOI](https://doi.org/10.2114/ahs1983.6.61)
111. Gibney MA, Arce CH, Byron KJ, Hirsch LJ. Skin and subcutaneous adipose layer thickness in adults with diabetes at sites used for insulin injections: implications for needle length recommendations. *Curr Med Res Opin*. 2010;26(6):1519-1530. [DOI](https://doi.org/10.1185/03007995.2010.481203)
112. Mahawongkajit P, Rodsa P, Orrapin S. Association between anthropometric measures and abdominal wall thickness in patients with obesity: a cross-sectional CT study. *PLoS One*. 2026;21(7):e0354274. [DOI](https://doi.org/10.1371/journal.pone.0354274)
113. Seifert J, Koser J, Shah AS, et al. Response of thoraco-abdominal tissue in high-rate compression. *J Biomech Eng*. 2023;145(3). [PubMed](https://pubmed.ncbi.nlm.nih.gov/36301262/)
114. Arbabi S, Wahl WL, Hemmila MR, Kohoyda-Inglis C, Taheri PA, Wang SC. The cushion effect. *J Trauma*. 2003;54(6):1090-1093. [PubMed](https://pubmed.ncbi.nlm.nih.gov/12813327/)
115. Hassler EM, Deutschmann H, Almer G, et al. Distribution of subcutaneous and intermuscular fatty tissue of the mid-thigh measured by MRI. *PLoS One*. 2021;16(11):e0259952. [DOI](https://doi.org/10.1371/journal.pone.0259952)
116. Bozeman SR, Hoaglin DC, Burton TM, Pashos CL, Ben-Joseph RH, Hollenbeak CS. Predicting waist circumference from body mass index. *BMC Med Res Methodol*. 2012;12:115. [DOI](https://doi.org/10.1186/1471-2288-12-115)
117. Yakushiji H, Goto T, Shirasaka W, et al. Associations of obesity with tracheal intubation success on first attempt and adverse events in the emergency department. *PLoS One*. 2018;13(4):e0195938. [DOI](https://doi.org/10.1371/journal.pone.0195938)
118. Jense HG, et al. Effect of obesity on safe duration of apnea in anesthetized humans. *Anesth Analg*. 1991;72:89-93. [Link](https://synapsesocial.com/papers/W2052627998)
119. Armstrong LR, Rutherford NR, Heidel RE, Smith LM, Butts C. The effect of BMI on eFAST accuracy in trauma by residents in the emergency room. *Am Surg*. 2023;89(7):3238-3240. [DOI](https://doi.org/10.1177/00031348231157851)
120. Sebbane M, et al. Predicting peripheral venous access difficulty in the emergency department using body mass index and a clinical evaluation of venous accessibility. [Link](https://read.qxmd.com/read/22981661) (563 Patienten; BMI ≥ 30: OR 1,98 für Misserfolg beim ersten Versuch)
121. Intraosseous versus intravenous vascular access during out-of-hospital cardiac arrest: a randomized controlled trial. *Ann Emerg Med*. 2011 (Mecklenburg EMS, 182 Patienten). [Link](https://www.thedoctorschannel.com/view/tibial-intraosseous-vascular-access-most-reliable-in-out-of-hospital-resuscitation/)
122. Digges K, Eigen A. Measurements of vehicle compatibility in front-to-side crashes. IRCOBI 2001. [Link](https://www.ircobi.org/wordpress/downloads/irc0111/2001/Session1/1.4.pdf) (Frontsteifigkeit aus Lastzellen, Seite statisch 250–350 N/mm)
123. Reichert R, Kan S, Arnold-Keifer S, Mueller B. IIHS side impact parametric study using LS-DYNA. 15th International LS-DYNA Users Conference, 2018. [Link](https://lsdyna.ansys.com/wp-content/uploads/2022/11/iihs-side-impact-parametric-study-using-ls-dyna-r.pdf) (B-Säule 9,5 m/s, Restabstand 13,2 cm)
124. Stammen JA, Saul RA, Ko B. Pedestrian head impact testing and PCDS reconstructions. ESV 2001, Paper 326. [Link](https://www.nhtsa.gov/sites/nhtsa.dot.gov/files/pedestrianimpacts2001esv.pdf.pdf) (Scheibenaufprall HIC 257)
125. NHTSA Vehicle Crash Test Database, Test 8545: 2014.5 Toyota Camry, NCAP-Frontaltest gegen starre Wand, 56,7 km/h. Calspan 2014. [Link](https://nrd-static.nhtsa.dot.gov/reports/vehdb/v00000/v08500/v08545R001.pdf) (bleibende Frontverformung 554 mm)
126. NHTSA Vehicle Crash Test Database, Test 8560: 2014.5 Toyota Camry, NCAP-Seitenaufprall mit fahrender Barriere, 61,9 km/h. Calspan 2014. [Link](https://nrd-static.nhtsa.dot.gov/reports/vehdb/v00000/v08500/v08560R001.pdf) (Seitenverformung außen max. 258 mm)
127. Green M. „How long does it take to stop?“ Methodological analysis of driver perception-brake times. Transportation Human Factors 2000. [Link](https://drivingresearch.pages.dev/catalog/green-2000-perception-brake-times/) (erwartet 0,70–0,75 s, unerwartet ca. 1,25 s, überraschend ca. 1,5 s)
128. Kanz KG et al. mSTaRT-Algorithmus für Sichtung, Behandlung und Transport bei einem Massenanfall von Verletzten. Notfall Rettungsmed 2006;9:264–270. [Link](https://link.springer.com/article/10.1007/s10049-006-0821-3)
129. Neidel T, Salvador N, Heller AR. Impact of systolic blood pressure limits on the diagnostic value of triage algorithms. Scand J Trauma Resusc Emerg Med 2017;25:118. [Link](https://doi.org/10.1186/s13049-017-0461-2)
130. Nutbeam T, Fenwick R, Hobson C, Holland V, Palmer M. The stages of extrication: a prospective study. Emerg Med J 2014;31(12):1006. [Link](https://emj.bmj.com/content/31/12/1006) (Befreiung Median 30 min, IQR 24–38; 8 min bis zur ersten Untersuchung)
131. Nutbeam T, Fenwick R, Smith J, Bouamra O, Wallis L, Stassen W. A comparison of the demographics, injury patterns and outcome data for patients injured in motor vehicle collisions who are trapped compared to those patients who are not trapped. Scand J Trauma Resusc Emerg Med 2021;29:17. [Link](https://doi.org/10.1186/s13049-020-00818-6)
132. ISO 13232-2:2005. Motorcycles — Test and analysis procedures for research evaluation of rider crash protective devices fitted to motorcycles — Part 2: Definition of impact conditions in relation to accident data. [Link](https://cdn.standards.iteh.ai/samples/37422/a9e3c5fe4b44401cab6f40e8a9431ff8/ISO-13232-2-2005.pdf) (Tabelle 1: sieben Anprallkonfigurationen)
133. Lucernoni A, Boyd D, Wahba R, Taeuber A, Stoner J, Law T. Fifteen Instrumented Motorcycle Crash Tests into a Barrier and Stiffness Comparison of Standard and Upside-Down Forks. SAE Technical Paper 2026-01-5059. [Link](https://trid.trb.org/View/2742626)
134. Thunnissen JGM, Happee R, Eummelen P, Beusenberg MC. Scaling of adult to child responses applied to the thorax. IRCOBI 1994. [Link](https://www.ircobi.org/wordpress/downloads/irc1994/pdf_files/1994_19.pdf) (Tabelle 2: Parameter des Lobdell-Modells)
135. 49 CFR § 572.34 — Hybrid III 50th percentile male, thorax assembly and test procedure. [Link](https://www.law.cornell.edu/cfr/text/49/572.34)
136. Kent R, Lessley D, Sherwood C. Thoracic response to dynamic, non-impact loading from a hub, distributed belt, diagonal belt, and double diagonal belts. Stapp Car Crash J 2004;48:495–519 (SAE 2004-22-0022). [Link](https://saemobilus.sae.org/content/2004-22-0022)
137. Kent R, Bass CR, Woods W, Sherwood C, Madeley NJ, Salzar R, Kitagawa Y. Muscle tetanus and loading condition effects on the elastic and viscous characteristics of the thorax. Traffic Inj Prev 2003;4(4):297–314. [Link](https://scholars.duke.edu/individual/pub759362)
138. Kent R, Patrie J. Chest deflection tolerance to blunt anterior loading is sensitive to age but not load distribution. Forensic Sci Int 2005;149(2–3):121–128. [Link](https://www.stat.auckland.ac.nz/~lee/330/assigns.dir/kent.patrie.pdf)
139. Kent R. Frontal thoracic response to dynamic loading: the role of superficial tissues, viscera, and the rib cage. IRCOBI 2005. [Link](https://www.ircobi.org/wordpress/downloads/irc0111/2005/Session6/64.pdf)
140. d'Eon E, Luebke D. Advanced Techniques for Realistic Real-Time Skin Rendering. In: Nguyen H (Hrsg.), GPU Gems 3, Kap. 14. Addison-Wesley; 2007. (Streuprofil der Haut als Summe von Gauß-Kurven)
141. Prahl S. Optical Absorption of Hemoglobin. Oregon Medical Laser Center; 1999. [Link](https://omlc.org/spectra/hemoglobin/)
142. Bosschaart N, Edelman GJ, Aalders MCG, van Leeuwen TG, Faber DJ. A literature review and novel theoretical approach on the optical properties of whole blood. Lasers Med Sci 2014;29(2):453–479. [Link](https://doi.org/10.1007/s10103-013-1446-7)
143. Saiko G, Sadrzadeh-Afsharazar F, Burton T, Prahl S, Douplik A. Absorption, scattering, and refractive index of blood and its components: a review. Front Photonics 2025;6:1636398. [Link](https://doi.org/10.3389/fphot.2025.1636398) (reduzierte Streuung von Vollblut ≈ 13 cm⁻¹ im Sichtbaren)
144. Laan N, de Bruin KG, Bartolo D, Josserand C, Bonn D. Maximum Diameter of Impacting Liquid Droplets. Phys Rev Applied 2014;2:044018. [PDF](https://yakari.polytechnique.fr/people/josserand/papier/Radius.pdf)
145. Hulse-Smith L, Mehdizadeh NZ, Chandra S. Deducing drop size and impact velocity from circular bloodstains. J Forensic Sci 2005;50(1):54–63. [Kurzfassung](https://ojp.gov/ncjrs/virtual-library/abstracts/deducing-drop-size-and-impact-velocity-circular-bloodstains)
146. Attinger D, Moore C, Donaldson A, Jafari A, Stone HA. Fluid dynamics topics in bloodstain pattern analysis: comparative review and research opportunities. Forensic Sci Int 2013;231(1–3):375–396.
147. 49 CFR § 572.33 — Hybrid III 50th percentile male, neck. [Link](https://www.law.cornell.edu/cfr/text/49/572.33)
148. Nightingale RW, Chancey VC, Ottaviano D, Luck JF, Tran L, Prange M, Myers BS. Flexion and extension structural properties and strengths for male cervical spine segments. J Biomech 2007;40(3):535–542. [Link](https://doi.org/10.1016/j.jbiomech.2006.02.015)
149. Koh S, Cavanaugh J, Zhu J. Injury and Response of the Shoulder in Lateral Sled Tests. Stapp Car Crash Conference 2001, SAE 2001-22-0005. [Link](https://doi.org/10.4271/2001-22-0005) (17 Schlittenversuche)
150. Caupp S, Kang Y, Moorhouse K, Suntay B, Herriott R, Bolte J. PMHS Shoulder Stiffness Determined by Lateral and Oblique Impacts. Poster, Ohio State University 2014. [PDF](https://ibrc.osu.edu/wp-content/uploads/2014/05/Caupp_Poster_2014.pdf)
151. Lu Z, Chan P. Finite Element Model Simulation of Airbag-Dummy Interaction. 33rd International Workshop on Injury Biomechanics Research, NHTSA 2005, Beitrag 33-9. [PDF](https://www-nrd.nhtsa.dot.gov/pdf/BIO/Proceedings/2005_33/33-9.pdf) (nicht begutachtet)
152. Hunt KH, Crossley FRE. Coefficient of Restitution Interpreted as Damping in Vibroimpact. J Appl Mech 1975;42(2):440–445. [Link](https://doi.org/10.1115/1.3423596)
153. Asanuma H, Yanaoka T, Takahashi Y. Response corridors to evaluate the biofidelity of the lower limbs of pedestrian dummies. 25th ESV Conference 2017, Paper 17-0033. [PDF](https://www-nrd.nhtsa.dot.gov/pdf/ESV/Proceedings/25/25ESV-000033.pdf)
154. Molz FJ, George PD, Go LS, Bidez MW, King AI, Alonso J. Simulated automotive side impact on the isolated human pelvis: Phase I: Development of a containment device; Phase II: Analysis of pubic symphysis motion and overall pelvic compression. SAE 973321; 1997. [Link](https://doi.org/10.4271/973321)
155. Funk JR, Kerrigan JR, Crandall JR. Dynamic bending tolerance and elastic-plastic material properties of the human femur. *Annu Proc Assoc Adv Automot Med*. 2004;48:215–233. [PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC3217417)
156. Stemper BD, Yoganandan N, et al. Rate-dependent fracture characteristics of lumbar vertebral bodies. *J Mech Behav Biomed Mater*. 2014 (online). [ResearchGate](https://www.researchgate.net/publication/265055050_Rate-dependent_fracture_characteristics_of_lumbar_vertebral_bodies)
157. Stemper BD, Chirvi S, Doan N, et al. Biomechanical tolerance of whole lumbar spines in straightened posture subjected to axial acceleration. *J Orthop Res*. 2018;36(6):1747–1756. [DOI](https://doi.org/10.1002/jor.23826)
158. Druckversuche an 18 Brust- und Lendenwirbeln (Spender 65–78 Jahre), heil und nach dem Bruch. [PMC9190195](https://pmc.ncbi.nlm.nih.gov/articles/PMC9190195/)
159. Stemper BD, Storvik SG, Yoganandan N, et al. A new PMHS model for lumbar spine injuries during vertical acceleration. *J Biomech Eng*. 2011. [Datenbank](https://wbldb.lievers.net/10055481.html)
160. Failure Tolerance of the Human Lumbar Spine in Combined Compression and Flexion Loading. arXiv:2105.11962; 2021. [PDF](https://arxiv.org/pdf/2105.11962v1)
161. Wakeling JM, Nigg BM, Rozitis AI. Muscle activity damps the soft tissue resonance that occurs in response to pulsed and continuous vibrations. *J Appl Physiol*. 2002;93(3):1093–1103. [ResearchGate](https://www.researchgate.net/publication/11202975_Muscle_activity_damps_the_soft_tissue_resonance_that_occurs_in_response_to_pulsed_and_continuous_vibrations)
162. Pain MTG, Challis JH. The influence of soft tissue movement on ground reaction forces, joint torques and joint reaction forces in drop landings. *J Biomech*. 2006. [ResearchGate](https://www.researchgate.net/publication/7495761_The_influence_of_soft_tissue_movement_on_ground_reaction_forces_joint_torques_and_joint_reaction_forces_in_drop_landings) (Anteil 67,5 % aus einer zitierenden Arbeit)
163. Stiffness of a wobbling mass models analysed by a smooth orthogonal decomposition of the skin movement relative to the underlying bone. *J Biomech*. 2017. [HAL](https://hal.science/hal-01635773v1/document) (nur Auszug gelesen)
164. Parameter identification of a wobbling mass model by means of drop jumps. ISBS. [PDF](https://ojs.ub.uni-konstanz.de/cpa/article/download/2280/2133) (nur Auszug gelesen)
165. Martinez L, Guerra LJ, Ferichola G, Garcia A, Yang J. Stiffness corridors of the European fleet for pedestrian simulation. 20th ESV Conference 2007, Paper 07-0267. [PDF](https://www-nrd.nhtsa.dot.gov/pdf/ESV/Proceedings/20/07-0267-W.pdf)
166. Pipkorn B, Forsberg C, Takahashi Y, et al. Development and Component Validation of a Generic Vehicle Front Buck for Pedestrian Impact Evaluation. IRCOBI 2014, IRC-14-82. [PDF](https://www.ircobi.org/wordpress/downloads/irc14/pdf_files/82.pdf)
167. Kerrigan J, et al. A new detailed multi-body model of the pedestrian lower extremity. 2008 (Tabelle 5: Beinverletzungen aus sieben Versuchen mit 40 km/h; nur Auszug gelesen)
168. Development of a Biofidelic ‘Legform’ Impact Test Device. Cal Poly. [PDF](https://digitalcommons.calpoly.edu/cgi/viewcontent.cgi?article=1090&context=meng_fac) (nur Auszug gelesen)

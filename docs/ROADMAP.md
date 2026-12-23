# Roadmap und offene Punkte

Arbeitsliste von NotfallSIM. Die Modellbeschreibungen und Quellen stehen in [`LITERATUR.md`](LITERATUR.md). Was noch auf Annahmen beruht, listet [`ANNAHMEN.md`](ANNAHMEN.md).
Häkchen = erledigt; *kursiv* = Stand der Prüfung. „In Unity nachgemessen“ heißt: im Editor auf dem PC durchgespielt.

## Weichteile und Fahrzeugfront (23.12.2026 spät, in Unity nachgemessen, Stand cc379ae)

- [x] **Muskeln und Fett der Beine als eigene Masse** (`FleshMass`, `bone_model.json › flesh`): 80 % der Masse am Oberschenkel, 67,5 % am Unterschenkel hängen gedämpft federnd am Knochen, Eigenfrequenz 14,7 und 15,9 Hz (Wakeling 2002). Ein Stoß bremst zuerst nur den Knochen
- [x] **Stoßfänger und Haubenvorderkante verbeulen nach gemessenen Kennlinien** (Martinez 2007, `vehicle_model.json › crush`). Das war die eigentliche Ursache der 18 kN: Die Haubenkante galt nach 5 cm als starr (Annahme), das Bein schlug durch

| Fall | jetzt | Stand 78343e9 |
|---|---|---|
| Fußgänger 25 km/h | kein Beinbruch (Tibia höchstens 208 von 340 Nm) | – |
| Fußgänger 40 km/h | beide Unterschenkel brechen am Stoßfänger (34 und 39 ms), Femora halten (373–434 von 486 Nm), Knie rechts 24° → Kapsel-Band-Verletzung um 60 % | beide Femora an der Haube, beide Tibiae erst am Boden; Knie 19° |
| Fußgänger 55 km/h | ebenso, Femur rechts 476 Nm (46 %) | – |
| Sturz 6 m, Füße voran | Unterschenkel 14 kN, LWS 7,7 kN, Becken 10,8 kN; Wirbel und Rückfüße gebrochen, Femora halten (309 Nm) | Unterschenkel 15–16 kN, LWS 5,2 kN, beide Femora gebrochen |
| Sturz 3 m, Füße voran | Unterschenkel 6 kN, LWS 4,4 kN; Wirbel und Rückfüße gebrochen | Unterschenkel 9–10 kN |
| Sturz 1 m, Füße voran | nichts gebrochen (LWS 4,2 kN, Risiko 38 %) | Wirbel gebrochen |
| Motorrad 48 km/h | rechter Femur und LWS gebrochen | beide Femora und LWS |
| Schläger 35 m/s gegen das Schienbein | 14 kN, Unterschenkel bricht | 17,9 kN, bricht |
| PKW frontal, seitlich, Heck | HIC 252 / 123 / 66, kein Bruch | HIC 256 / 122 / 65 |

Passt zu den Versuchen: Leichen, die eine Limousine mit 40 km/h anfuhr, hatten Brüche von Tibia und Fibula und Bandrisse am getroffenen Knie (Kerrigan 2008); von den Beinverletzungen echter Unfälle betreffen 42 % die Tibia und nur 2 % den Femur.

**Offen**
- [ ] Der linke Unterschenkel bricht bei 40 km/h immer mit: Das Modell steht mit beiden Beinen nebeneinander, die Versuchspersonen standen im Schritt
- [ ] Weichteile an Rumpf und Armen sitzen weiter starr am Knochen (Becken 11 kN und LWS beim Sturz eher zu hoch); angespannte Muskeln schwingen schneller (bis 50 Hz, nicht abgebildet)
- [ ] Haube und Scheibe noch mit der alten, am Kopftest abgeglichenen Feder; Kennlinien dafür stehen auch in Martinez 2007. Die Kennlinien enthalten den Schaum der Prüfkörper, die Front ist also eher etwas zu weich
- [ ] Kopf auf den Boden beim Fußgänger streut weiter (HIC 1100–3000)

## Knochen geben beim Bruch nach (23.12.2026, in Unity nachgemessen, Stand 78343e9)

Bisher trugen gebrochene Knochen weiter volle Last. Jetzt rechnet die Physik den Bruch mit (`bone_model.json`, `BoneModel.cs`, `BoneShaft.cs`; Modell und Quellen in LITERATUR.md):
- [x] **Femur und Unterschenkel** aus zwei Körpern. Eine Feder an der Bruchstelle bildet die Biegung des Schafts ab (Funk 2004: 17,6 mm Durchbiegung beim Bruch); über 447/312 Nm (Kerrigan 2004, ∝ Größe³) knickt das Bein ein
- [x] **LWS und Rückfuß** federn längs. Bruch bei 4,5 kN (Stemper 2018) bzw. 7,67 kN (Yoganandan 2015), danach Restkraft und bleibende Stauchung; ist ein Wirbel zusammengedrückt, bricht der nächste
- [x] Was in der Rechnung bricht, ist sicher eine Verletzung (`….Bruch` in `injury_risk.json`); sonst gilt die Kurve aus Biegemoment ÷ Toleranz. Femur links und beide geschlossenen Unterschenkelbrüche kommen jetzt auch aus Unfällen, am rechten Unterschenkel offen oder geschlossen, nie beides
- [x] Die Haut folgt der gerechneten Lage der Bruchstücke, auch in der Gewalt-Sandbox

| Fall | jetzt | vorher (Stand 41e105b) |
|---|---|---|
| Sturz 6 m, Füße voran | LWS 5,2 kN, Unterschenkel 15–16 kN, Becken 10,6 kN, Femur 6 kN; Wirbel, beide Rückfüße und beide Femora gebrochen | LWS 10,9 kN, Unterschenkel 18–20 kN, Becken 13,7 kN, Femur 7,9 kN |
| Sturz 3 m, Füße voran | LWS 4,5 kN, Unterschenkel 9–10 kN; Wirbel und beide Rückfüße gebrochen | – |
| Sturz 3 m, Gesäß voran | LWS 22 kN (beide Gelenke 36 mm gestaucht, dann schlägt es durch), Becken 19 kN | – |
| Fußgänger 40 km/h | Femora brechen nach 37 und 56 ms an der Haube, Tibiae erst beim Aufprall auf den Boden; Knie rechts 19° seitlich; Haubenkante 18,8 kN | keine Brüche in der Rechnung, Knie rechts 30°, Haubenkante 15 kN |
| Motorrad 48 km/h | beide Femora und LWS gebrochen, Brustkorb 116 mm | Brustkorb 121 mm |
| PKW frontal, seitlich, Heck | unverändert, kein Bruch (Femur höchstens 111 von 486 Nm) | – |
| Schläger 35 m/s gegen das Schienbein, Person steht | Unterschenkel bricht bei 340 Nm | – |

Beim Prüfen gefunden und behoben:
- [x] Rückfuß schaukelte sich bei gestrecktem Fuß auf 72 kN auf (Kraftrichtung aus der Achse des Fußes statt aus dem Weg des Gelenks)
- [x] Starres Gelenk an der Bruchstelle gab jeden Stoß ungemildert weiter: beide Femora „gebrochen“ beim Fall aufs Gesäß → gemessene Biegung
- [x] Biegung von Femur und Tibia zählte doppelt (im Kontakt und im Skelett) → im Kontakt nur noch für den Arm

**Offen**
- [x] Schnelle Stöße gegen das Bein zu hart (18,8 kN an der Haubenkante, vier gebrochene Beinknochen beim Fußgänger) — behoben, Abschnitt oben
- [ ] Bruch genau bei der mittleren Toleranz, nicht je Person verschieden; Alter und Geschlecht ändern nur das Verletzungsrisiko
- [ ] Beugung senkt die Toleranz der Wirbelsäule (Keilbruch), Brustwirbelsäule starr, Arme und Becken brechen nicht in der Physik

## Durchlauf in Unity am 23.12.2026 (14:45–19:15 Uhr, Stand 41e105b)

Schockraum, alle Modi der Unfall-Sandbox und die Gewalt-Sandbox mit Messaufträgen durchgespielt (`Editor/Testlauf.cs`, Anleitung im README), zuletzt ohne eine Ausnahme im Protokoll. Dazu 106 Tests, Abgleich C#/Browser identisch, 322 Shader-Varianten ohne Fehler.

| Fall (50. Perzentil Mann, angegurtet, Airbag) | Messwerte jetzt | vor den Korrekturen |
|---|---|---|
| PKW frontal 50 km/h | HIC 268, Nij 0,4, Brustkorb 73 mm / 66 g, Airbag bis 59 kPa | HIC 216, Nij 0,40, 73 mm / 62 g |
| PKW seitlich 50 km/h | HIC 113, Nij 0,2, Brust 44 g, Becken 6,0 kN, Bauch 3,6 kN | HIC 1550–3035, Nij 0,9–1,1, Brust 94–106 g |
| PKW Heck Δv 16 km/h | HIC 65, NIC 12,7 m²/s² → HWS-Distorsion 4 % | HIC 59, NIC 12,2 |
| Fußgänger 40 km/h | Oberschenkel an der Haubenkante 15 kN, Knie rechts 30° seitlich, Kopf auf den Boden HIC 4066 | Oberschenkel bis 34 kN, beide Schultern „luxiert“ |
| Motorrad 48 km/h gegen PKW-Seite | Becken 6,5 kN, Brustkorb 121 mm (Anschlag, Dachkante), HIC 128 | Becken am Tank 55 kN |
| Sturz 6 m, Füße voran | Unterschenkel 18–20 kN, LWS 10,9 kN, Becken 13,7 kN | LWS 17 kN, Becken 22,7 kN |
| Schläger 25 m/s auf den Oberschenkel | 2,7 kN, Femurfraktur 16 % | traf das Becken mit 51 kN |
| Schläger 25 m/s auf den Oberarm, Person steht | 3,9 kN | 21,9 kN (Messfehler, siehe unten) |

**Gegen Versuche geprüft (in Unity, mit dem echten Ragdoll)**
- [x] **Hals**: Pendelprüfung des Hybrid III (49 CFR 572.33) bestanden, Beugung 73,9° / 103 Nm, Streckung 83,2° / 55 Nm, alle zwölf Grenzen (`halsprobe`)
- [x] **Schulter seitlich**: Fall auf die Seite mit 9 m/s — BWK 1 nähert sich dem Boden um 11 cm (Leichen 8,8–15,4 cm je nach Versuch), über den Schultergürtel laufen 5–5,5 kN (Leichen 5,5 kN; Koh 2001). Zusätzlich drückt der Arm mit 5,1 kN auf die Rippen; bei Koh maß eine eigene Platte den Thorax, der Vergleich ist daher nur ungefähr. Mit 6,7 m/s etwa 4,6 kN statt gemessener 3,3 kN
- [x] **Kontakt**: berechnete Kraft = wirkende Kraft = Sensor, für Kugel, Kapsel und Quader, einzeln und gemeinsam (`kontaktprobe`)
- [x] **Gelenke**: Vorzeichen und Bezug von `currentForce`/`currentTorque`, Stärke der Antriebe (`gelenkprobe`)

**Fehler in der Physik, gefunden und behoben**
- [x] Die Kraftgrenze eines Kontakts wirkte bis zu vierfach, sobald sich mehrere Körper berührten (PhysX löst vier Paare gemeinsam) → ein Kontaktpunkt je Paar mit der Resultierenden
- [x] Drehantriebe der Gelenke (Muskeln, Haltetonus) wirkten nur zu einem Viertel → `SlerpTone`
- [x] Eine Gelenkgrenze von 0 mit Feder behandelt Unity als gesperrt → Schultergürtel als Antrieb, 60 kN/m
- [x] Oberarm und Brustkorb berührten sich nicht: Die Tür schob den Arm hinein, bis der Gelenkanschlag 31 kN auf einmal übertrug
- [x] Unterhautfett wurde am Ende jedes Aufpralls 200-mal weicher (Dehnrate aus der augenblicklichen Geschwindigkeit), die Kraft brach ein. Jetzt gilt die Aufprallgeschwindigkeit, höchstens 70 % Stauchung
- [x] Kennwerte des Knochens an Becken, Bein und Arm als Sekante gelesen (40 kN bei 4 cm) → Steigungen; Femur, Tibia und Beckenring geben nach (Messwerte)
- [x] Schließgeschwindigkeit am falschen Bezugspunkt (Form statt Schwerpunkt); quer liegende Schläger zählten als Stoß mit dem Ende; Schnitte an Armen und Beinen saßen verdreht
- [x] Schulterwinkel sprang bei gehobenem Arm um 360°: falsche Momente, „155° überdehnt“, Luxation 100 %
- [x] Reibung haftete starr (Kreuzbandriss beim reinen Seitenaufprall) → Scherung der Weichteile
- [x] Airbag als Gasmodell (Druck, Abströmen) statt Feder; Gurte als Bänder mit Gurtlose
- [x] Gewalt-Sandbox: Die Schrittweite wechselt zwischen 1 und 0,1 ms, der Sensor teilte den Impuls des vorigen Schritts durch die Länge des neuen. Ein Treffer am Ende eines groben Schritts zählte zehnfach
- [x] Anprallseite aus der Kraftrichtung (Aufprall von links galt als „von rechts“); Dehnrate der Organe 20-fach zu hoch; NIC nur noch beim Heckanprall; ein Stich über die Segmentgrenze zählte doppelt

**Darstellung, gefunden und behoben**
- [x] Lagerung auf der Trage (Arme, Beine, Kopfpolster, 30°/45°); gebrochenes Bein schwebte 9 cm; Haar und Stoff flimmerten; Verband rosa
- [x] Haut nach jeder Berechnung ohne Umgebungslicht, Beine braun bis schwarz (Unity 6000.6 verliert es bei `enabled` aus/an) → `forceRenderingOff`

**Offen**
- [x] Wirbelsäule gibt längs nicht nach, gebrochene Wirbel und Röhrenknochen tragen weiter volle Last — erledigt am 23.12. abends (Abschnitt oben)
- [ ] Helm der Motorradfahrer nur als Faktor, nicht sichtbar; Dämpfung durch den EPS-Schaum rechnen
- [ ] Hals seitlich und Brustkorb seitlich ohne eigene Messdaten (Seitneigung wie Beugung; Rippen seitlich nur als Kontakt); Schulterverletzung aus der Eindrückung (Koh 2001: 106 mm → 50 % MAIS 2)
- [ ] Schulter bei 6,7 m/s etwas zu steif, Caupp 2014 fand sie aber noch steifer (135 ± 59 kN/m); Kopf-Boden-Aufprall beim Fußgänger streut stark (HIC 3 800–7 900)
- [ ] „Ältere Fußgängerin“ hat den Männerkörper; Tourniquet, Schiene und Drainage nicht aus der Nähe angesehen

## Durchlauf in Unity am 17.11.2026 (22–23 Uhr, Stand 87ee34a)

**Geprüft, läuft**
- [x] Gewalt: Zielvorschau auf der Haut mit Strukturen in der Bahn („Oberlappen linke Lunge 5,3 · A. pulmonalis 5,8 · Herz 9,4 cm“), Marke mit Ergebnis an der Trefferstelle
- [x] Herzstich → Stichverletzung des Herzens mit Tamponade + Hämatopneumothorax; im Schockraum eFAST-Befund, Verlauf mit schmalem Pulsdruck (74/64), Stillstand nach ≈ 10 min bei Schwere 0,9
- [x] Reanimationsthorakotomie beim Tamponade-Stillstand → „Spontankreislauf nach Entlastung des Herzbeutels (ROSC)“; Monitor zeigt „PEA – KEIN PULS“
- [x] Fußgänger 40 km/h: HIC 680 (vorher 3 800–9 100) — Schädel-Plateau wirkt (Kopf auf Motorhaube 12,5 kN); Knie rechts seitlich 13,9° → Kniebandverletzung 22 %; Schulter links 14,9° → 14 %; Vorzeichen der Kniebeugung stimmt (Streckseite = Anschlag −5°)
- [x] PKW seitlich 50 km/h: Milz 3 %, Niere links 1 % (vorher Milz 88–99 %, Leber 100 %); HIC 298

**Beim Test gefunden und behoben**
- [x] Maßnahmen ohne Dosis öffneten den Dosisdialog („0, üblich 0–0“): JsonUtility legt für `"dose": null` ein leeres Objekt an
- [x] Ein Stich ergab zwei Stichkanäle (Thorax-Kapsel und Brustbeinplatte sind zwei Kollider)
- [x] Steckendes Messer: HIC 4 000–6 000 ohne Kopfkontakt (gesperrtes Führungsgelenk riss die Klinge zum Einstich zurück)
- [x] Tamponade: Thorakotomie mit 5 min Vorlauf kam zu spät und war im Stillstand gesperrt → 3 min, Reanimationsthorakotomie im Stillstand; Rückmeldung nach der Punktion
- [x] Herzstich: Befund „Atemgeräusch beidseits / Lungengleiten beidseits“ widersprach dem gleichzeitigen Hämatopneumothorax
- [x] Fußgänger: axiale Gelenkkräfte 15 kN (Knie) und 6,2 kN (LWS) ergaben Kalkaneus- und LWK-Fraktur → axiale Messgrößen nur noch bei Sturz (Unterschenkel, LWS) und PKW frontal (Unterschenkel)

- [x] Gelenkwinkel: Unity zählt die Beugung des ConfigurableJoint entgegen dem Drehvektor; sitzende Ragdolls werden gebeugt angelegt (Knie 86°, Motorrad 66°) und hatten die große Grenze (140°) auf der Streckseite → „Überstreckung Knie 108°“ beim Frontalcrash, Kniebandverletzung 100 % bei Fahrern. Jetzt Grenzen ab gestrecktem Bein (Streckung bis 5° darüber), Richtung aus der Geometrie. PKW frontal danach: Überstreckung 9° (1 %), HIC 261, Deflexion 39 mm, Femur 4,3 kN (vorher 265 / 38,7 / 4,2 — unverändert)
- [x] Szenario „Linksabbieger übersieht Motorrad“: schmale Delle am rechten vorderen Kotflügel (18 cm), Rest der Flanke gerade; PKW-Fahrer T3 „kaum verletzt“, Motorradfahrer T1 (Beckenring 90 %, Femurschaft re 78 %, Rippenserie li 68 %)

**Noch offen (gesehen)**
- [x] Sturz 6 m (17.11., 23 Uhr, in Unity nachgemessen): Die Landelage ist zufällig (Füße voran, Seite, Rücken). Bei Seiten- und Rückenlage waren die „axialen“ Gelenkkräfte kurze Spitzen quer zur Achse (LWS 43 kN, über 3 ms nur 7 kN) — Kalkaneus/Pilon, LWK und Femur längs zählen beim Sturz jetzt nur bei Landung mit den Füßen voran; Femur längs auch nicht mehr beim Fußgänger (43 kN). Füße voran: Unterschenkel 39 kN, LWS 33 kN (3-ms-Wert 30 kN, also anhaltend) — passt zur steifbeinigen Landung mit 10,8 m/s (Rumpf ≈ 70 g); Fraktur dann sicher
- [x] Sturz-Landemodell (15.12.): Füße voran jetzt mit gebeugter Hüfte (20°) und gebeugtem Knie (35°, `RagdollPose.Landing`) — gestreckt lief die Last nur längs durchs Bein; gebeugt gibt das Knie gegen den Kniestrecker (Muskeltonus) nach. Vierte Landelage „Gesäß voran“ (`RagdollPose.FallSitting`, Oberkörper 15° zurück): LWS längs gewertet, Beine nicht. Sandbox-Knopf „Landung: zufällig/Füße/Seite/Rücken/Gesäß“
- [x] Sturz-Landemodell in Unity nachgemessen (15.12., 23:40): Haltungen sehen richtig aus (Landung: Knie gebeugt, Arme vorn; Gesäß: Beine gestreckt nach vorn, Oberkörper zurück). Das Knie gibt nach und geht bis in die tiefe Hocke (−122…−125°, über die weiche Grenze von 109°), keine Überstreckung
  | Fall | Unterschenkel längs | LWS längs (3 ms) | Becken Kontakt | Femur längs |
  |---|---|---|---|---|
  | 6 m Füße voran, vorher gestreckt | 39 kN | 33 kN (30) | – | – |
  | 6 m Füße voran, gebeugt, entspannt | 24 kN | 29,5 kN (19,6) | 28 kN | 18 kN |
  | 3 m Füße voran, entspannt | 18,6 kN | 22,9 kN (12,6) | 14,9 kN | 13 kN |
  | 3 m Füße voran, angespannt | 18,8 kN | 11,5 kN (11,1) | 14,3 kN | 9,2 kN |
  | 6 m Gesäß voran | (nicht gewertet) | 47,6 kN (36) | 39,5 kN | – |
  Gesäß voran: zusätzlich HIC 815 (Kopf schlägt nach hinten auf), LWK-Fraktur sicher
- [ ] Sturz: Unterschenkelkraft beim Fersenaufprall hängt kaum von der Höhe ab (3 m 18,8 kN, 6 m 24 kN) und nicht vom Muskeltonus → Spitze beim ersten Bodenkontakt von Fuß/Ferse, kein Fersenpolster (Fettpolster, ca. 1 cm) im Kontakt. Folge: Kalkaneus/Pilon schon aus 3 m sicher (real eher 30–50 %)
- [~] Sturz: Nach der Hocke schlägt das Gesäß auf (Becken 14–15 kN schon aus 3 m → AIS3+ 97 %). Analyse (16.12.): Die Kurve ist nicht das Problem — senkrechte Beckenbelastung (Präparate im Fallturm) ergibt 50 % AIS3+ schon bei 5,9 kN axial / 6,6 kN resultierend, AIS4 bei 7,5/8,4 kN (Yoganandan 2023); 14 kN wären auch dort fast sicher eine Verletzung. Das Problem ist die Bewegung: Das Ragdoll sinkt kerzengerade in die tiefe Hocke. Energie bei 3 m ≈ 2,2 kJ (+0,4 kJ in der Hocke); die Beine fangen im Modell nur ≈ 1 kJ ab (Kniestrecker 0,75 × 265 Nm, Hüfte bisher mit dem Moment der Beugung, Sprunggelenk starr)
  - [x] Voreinstellung „angespannt“ beim Sturz (Voraktivierung vor dem Aufsetzen, steigt mit der Fallhöhe; 3 m Fall = 0,78 s) — nur offline
  - [x] Landung: Hüfte mit dem Moment der Streckung 214/159 Nm (Harbo 2012 isokinetisch 197/151 Nm, mit dem Verhältnis der Beugung auf isometrisch umgerechnet — Annahme) statt Beugung 167/101 Nm — nur offline. Keine Überhöhung für nachgebende Muskeln: willentlich exzentrisch kaum über isometrisch (Beltman 2004: 270 gegen 252 Nm)
  - [~] In Unity nachgemessen (23.12.): 6 m Füße voran, angespannt — Unterschenkel 17,8/19,7 kN, LWS 10,9 kN, Becken 13,7 kN, Femur 7,9 kN; neuere Werte und 3 m ganz oben
  - [ ] Offen: ~~Sprunggelenk~~ (18.12. eingebaut, in Unity nachmessen), Abrollen/Wegkippen statt symmetrischer Hocke (reale Landungen sind nie ganz symmetrisch), Arme zum Abstützen; Beckenkurve für senkrechte Last (Yoganandan 2023) als eigene Messgröße statt des Seitenaufprall-Kriteriums (ES-2-Schambein) — ändert die Größenordnung kaum
- [x] Wundort der Stichverletzungen aus dem Einstich (16.12., nur offline): `WoundSite` bestimmt aus dem Hauteintritt im Anatomiemodell den Zwischenrippenraum (Rippen und Knorpel in der Projektion: vorn/hinten senkrecht, seitlich waagerecht nach innen), „über der n. Rippe“, „über dem Brustbein in Höhe …“, die Orientierungslinie (parasternal, MCL aus der Schlüsselbeinmitte, vordere/mittlere/hintere Axillarlinie 62°/90°/118° — Annahme, Skapularlinie aus dem unteren Skapulawinkel, paravertebral), Bauchregion (Epigastrium, Ober-/Mittel-/Unterbauch, periumbilikal, Flanke, Lendenregion; Subkostalebene an der 10. Rippe, Beckenkamm), Hals (vorn/seitlich/Nacken), Ober-/Unterschenkel (Seite, Drittel) und den getroffenen Lungenlappen. `injuries.json › siteTexts` sagt, welche Textstelle ersetzt wird; der Fall trägt die Ersetzungen, die Sitzung wendet sie auf ihre Datenbank-Kopie an (IDs bleiben). Beispiel: „Stichwunde im 6. Zwischenrippenraum links in der mittleren Axillarlinie“, CT „Stichkanal durch den 6. ICR, Lungenlazeration im Unterlappen“. In Unity prüfen: Befund im Schockraum nach einem Stich in der Gewalt-Sandbox
- [ ] Gewalt: Messerstich drückt den liegenden Körper mit 3–5 kN in den Boden („Prellmarke Thorax seitlich (Bodenkontakt)“) — Wucht des Wurfs prüfen
- [ ] Ergebnisliste der Sandbox lässt sich nach dem Crash nicht immer scrollen (Mausrad über der Liste)
- [ ] Schockraum bei kleinem Fenster: Maßnahmenknöpfe winzig/überlappend (bekannt)

## Grafik und Körpervielfalt (Plan vom 16.12.2026)

1. [x] Grafikstufen Niedrig/Mittel/Hoch/Ultra (`GraphicsQuality.cs`, gespeichert; Hauptmenü-Kopfzeile und „Ansicht & Ton“): Schattenauflösung/Kaskaden/Reichweite, Kantenglättung FXAA → SMAA → SMAA hoch → TAA, Render-Skalierung 0,85–1,25, Lichtschatten; an einer Laufzeitkopie des URP-Assets (beim Beenden zurückgesetzt). Reflexionsprobe im Schockraum; Haut und nasse Wunden spiegeln die Umgebung (Fresnel). SSAO feiner (Radius 0,15 m, Stärke 0,7). — *nur offline, in Unity prüfen (Bildrate je Stufe, TAA-Schlieren in der Crash-Wiedergabe, kein Pink nach dem Beenden)*
2. [x] Recherche und Datenmodell Geschlecht/Alter (16.12.): `body_variants.json` mit Quellen, `Core/BodyVariants.cs` (getestet). Altersstufen Kind 1–11, Jugendlich 12–17, Erwachsen 18–64, Älter ab 65; Referenzgröße/-gewicht je Alter und Geschlecht (WHO 2006/2007, Mikrozensus); Vitalnormen (PALS 2010; Hinweis auf Fleming 2011); Hypotonie < 70 + 2 × Alter bzw. 90, ab 65 Jahren 110 mmHg (Brown 2015); Blutvolumen je kg nach Alter (85 → 80 → 75 → 70/65 mL/kg); Schätzgewicht APLS; Thoraxtoleranz nach Alter (Kent/Patrie: 50 % schwere Verletzung bei 43 % Eindrückung mit 30 J., 33 % mit 70 J.; Rippenfraktur 35 % → 13 %); HIC15-Grenze 390 (1 J.) / 570 (3 J.) / 700; Frauen angegurtet Chance schwerer Verletzung ×1,47 (Bose 2011); elastischer kindlicher Brustkorb (Faktoren angenommen).
   - [ ] Mit „check“ markierte Zahlen gegen die Originaltabellen prüfen (WHO-Mediane, Mikrozensus, HIC 3/6 J.); Segmentmassen Kinder aus Jensen 1989 übernehmen
   - [x] Auswahl im Hauptmenü (16.12., nur offline geprüft): „Altersstufe“ und „Geschlecht“ (je „wie im Fall“), neue und alte Oberfläche; Vorschau mit Maßen und Blutvolumen. Beim Start `BodyVariants.Apply`: Referenzgröße/-gewicht, Körperbau (Kinder: Referenzgewicht × BMI/22), Blutvolumen je kg unter 12 J., präklinischer Blutverlust und Blutungsraten im Verhältnis des Blutvolumens (nie mehr als im Fall; Annahme Blutfluss ∝ Blutvolumen), kein Betablocker unter 18. Monitor-Alarmgrenzen nach Alter (Kinder aus PALS-Normbereichen, ab 65 systolisch 110/90)
   - [ ] In Unity prüfen: Menüzeile, Schockraum mit Kind (Patient wird als verkleinerter Erwachsener gezeigt, Kamera/Trage), Alarmgrenzen am Monitor
   - [x] Falltext folgt dem angepassten Patienten („6-jährige Motorrad-Mitfahrerin“, Betablocker-Satz entfällt), auch in der Menü-Vorschau
   - [ ] Offen: Infusions- und Medikamentenmengen nicht kindgerecht vorgeschlagen; Bewertungskriterien nennen „RRsys < 90“; Coach-Schockheuristik (RR < 90, HF > 110) für Kinder; Crash-Sandbox-Ragdoll unverändert
4. [~] Physiologie nach Alter (16.12., nur offline): Ausgangswerte der Kinder aus Median-HF/-AF (Fleming 2011) und systolisch 90 + 2 × Alter, Erwachsenen-Schocktabellen damit skaliert (6 J.: HF 93, RR 102, AF 21); Kinder kompensieren länger — Blutdruck normal bis ca. 30 % Verlust, Hypotonie ab ca. 45 % (ATLS Kindertrauma), HF steigt früh; Ältere (bei Vorgabe im Menü): HF-Anstieg × 0,7 (Annahme). Zustand „Hypotonie“ bei Kindern an der PALS-Grenze. C# und Browser gleich (Abgleich identisch). HF-Mediane über 2 Jahre aus dem Gedächtnis („check“)
   - [x] Unfall-Sandbox (16.12., nur offline): Knopf „Person“ (Mann/Frau, Jugendliche/r, Kind, Ältere/r; Start mit der Menüwahl) setzt Alter, Geschlecht, Größe und Gewicht des Ragdolls (Körperbau darauf). Risikokurven angepasst (`InjuryRisk.AdjustForPerson`, Hinweis orange in der Ergebnisliste): HIC15 mit Kindergrenze (1 J. 390, 3 J. 570), Thorax-Eindrückung/-Kraft/VC durch Alterstoleranz (Kent/Patrie, Bezug 35 J.), Kind < 12: Thoraxrisiko × 0,3 (elastischer Brustkorb, Annahme), angegurtete Frau: Chance × 1,47 (Bose 2011). Crash-Patient im Schockraum mit Kinder-Blutvolumen, Altersphysiologie und skalierten Blutungsraten; Falltext „6-jährige PKW-Mitfahrerin“
   - [ ] Offen: Ragdoll eines Kindes ist ein verkleinerter Erwachsener (Kopf zu klein, Massenverteilung Erwachsener; Jensen 1989), Gurt/Airbag nicht kindgerecht (Kindersitz fehlt), Lungenkontusion bei Kindern nicht häufiger; Osteoporose im Alter für Becken/Femur/Wirbelsäule fehlt
   - [ ] Offen: Medikamentenwirkung bei Kindern, Ältere ohne Menüvorgabe (Szenario 76 J.) bewusst unverändert
   - Nebenbei behoben: BMI behandelte Körpergrößen unter 100 cm als ungültig (1,8 m angenommen) — jetzt ab 40 cm gültig (Unity und Browser)
3. [ ] Körperformen aus MakeHuman (CC0) in die Vorverarbeitung: Formvarianten der Haut nach Geschlecht und Alter, innere Anatomie verformt, weibliches Becken; weibliche Organe fehlen in BodyParts3D
   - [ ] Erster Versuch (Profilverhältnisse auf dem Männermodell) verworfen, liegt in `wip/koerperformen/` (sah nicht nach Menschen aus). Zweiter Anlauf: MakeHuman-Haut als Hautnetz, innere Anatomie per Landmarken einpassen
5. [~] Modelle: feineres Hautnetz, Schockraum, Fahrzeuge, Unfallorte
   - [x] Hautsegel behoben, zweiter Anlauf (16.12., nur offline): Haut in A-Pose gebaut (`tools/anatomy/apose_skin.py`, Arme 30°, Beine 10°) und exakt in die Ruhehaltung zurückgerechnet. Ursache der Segel: schon die BodyParts3D-Rohhaut ist in Achselhöhe verwachsen (eine Kontur um Arm und Rumpf). Volumen je Voxel der Gruppe des nächsten Gewebes zugeordnet (Achselfalten-Muskeln mit Bauch am Rumpf), in der Kontaktzone endet jede Seite in ihrer gemessenen Weichteildicke (Arm 5–12 mm, Brustwand 7–18 mm, Oberschenkel 8–28 mm); Achselfalten weich gemischt, äußeres Genitale fest am Becken, Rumpf–Bein weich (echte Verbindung). Gewichte über die Haut geglättet, alle Muskeln mit den Gewichten des umgebenden Gewebes. Ergebnis: keine Segel bis Arme 60°/Beine 25°; innere Punkte außerhalb der Haut (Windungszahl) Ruhe 0 %, 60°/25° 0,004 %; Ruhehaltung im Median 2 mm von der alten Haut (`docs/bilder/haut_apose.png`). Hosensaum als glatte Linie geschnitten. Gelenke, Kollider, Massen unverändert — Physik gleich
   - [x] Erster Anlauf (`separate_limbs.py`: Brückendreiecke entfernen, Löcher flicken, Haut schieben) zurückgenommen: Beulen an Flanke/Achsel in Ruhehaltung (bis 3 cm verschobene Hautpunkte). Auch ohne Verschieben blieb an der Flanke eine Stufe, weil die vorhandene Haut die Form der Verwachsung hat
   - [x] Dabei behoben: Rumpfmuskeln (Serratus, Obliquus, Transversus) schwangen mit dem Arm bis 9 cm aus; Latissimus stach beim Abspreizen durch die Haut. Stichwunden im Oberbauch 3 cm tiefer verankert (lagen genau auf der Thorax/Abdomen-Grenze)
   - [x] Nachbesserung (16.12. vormittags, nur offline): Kniff an der hinteren Achselfalte (Gewichte sprangen zwischen Arm und Rumpf, wo keine Lücke geschnitten war) → getrennte Gewichte erst, wo der Zuschnitt voll greift; Rumpfhaut bekommt Armanteil nur in der Achselkuppel und an den Falten (vorher Querfalte am Pectoralis-Unterrand); Zuschnitt nur noch über dem 90. Perzentil der freien Weichteildicke (vorher Stufe an der Flanke); Tasche unten an der Arm-Innenseite (Latissimus-/Teres-Sehne bis 1,1 × Armradius als Arm gezählt → 0,8 ×). Ruhehaltung 95 % innerhalb 5 mm der alten Haut; Durchstiche Ruhe 0 %, 60°/25° 0,006 %
   - [x] Reste: Höcker seitlich in der Achsel und Häutchen am Damm behoben (23.12., `limb_skin.py`, nur offline)
   - [ ] In Unity prüfen: Sandbox (Sturz: Landehaltung, PKW frontal), Achsel/Schritt in Bewegung, Röntgenblick, Wunden/Klickflächen
   - [ ] Feineres Hautnetz: Versuch vom 16.12. zurückgenommen (Gesicht/Hände feiner, aber beim Abspreizen dieselben Hautsegel unter den Achseln und zwischen den Beinen wie vorher; Werkzeug und Bilder in `wip/`). Ursache der Segel: In BodyParts3D liegen Oberarme am Rumpf und die Oberschenkel aneinander, die Haut ist dort verwachsen. Feine Haut übernommen (16.12. mittags, nur offline): `apose_skin.py --pitch 2 --dilate 4 --sigma 1.4 --taubin 20 --faces 150000 --weight-smooth 50`, 75 000 Ecken (32-Bit-Indizes), 150 000 Dreiecke. Löcher der Rohhaut (Oberschenkel, hintere Achselfalte) mit dem 3-mm-Volumen als Stütze geschlossen, an tiefen Löchern das volle 3-mm-Volumen. Durchstiche Ruhe 0 %, 60°/25° 0,008 %; Ruhehaltung im Median 1,7 mm von der alten Haut. Prellmarke Becken rechts 2 cm tiefer verankert (lag auf der Grenze Abdomen/Becken). In Unity prüfen: Bildrate, Klickflächen, Wunden

## Realistische Darstellung: Haut, Gesicht, Wunden, Blut, Fahrzeuge (23.12.2026, nur offline)

Geprüft mit der Offline-Bühne (`Tests/render/`: echter Projektcode, echte Shader mit der URP-Bibliothek, Vulkan auf der CPU), 103 Tests, Abgleich C#/Browser identisch, 322 Shader-Varianten ohne Fehler. In Unity gesehen am 23.12. (Abschnitt oben). Bilder: `docs/bilder/grafik_raum_gesicht.png`, `grafik_stumpf_fraktur.png`, `grafik_platzwunde_laparotomie.png`, `grafik_fahrzeug.png`

- [x] **Farben physikalisch gerechnet:** Blut als Schichtdicke in mm (Kubelka–Munk mit gemessenem Hämoglobin, Sättigung, Eintrocknen), Haut = blutleere Haut + Hämoglobin (Blässe, Zyanose, Marmorierung, Hämatom ändern dieselbe Größe), Streuung unter der Haut nach Krümmung und Dicke
- [x] **Gesicht und Körper:** Augen (Iris, Pupille nach Hirndruck/Kreislaufstillstand, Lidschluss nach GCS), Wimpern, Brauen, kurzes Haar, Lippen mit Mundspalte, Nägel, Venen; Unterhose als eigener Stoff
- [x] **Offene Wunden aus dem Anatomiemodell:** Platzwunde mit gezacktem Rand und Gewebebrücken bis auf den Knochen, Stich, offene Fraktur mit Markhöhle; Wand in Schichten (Lederhaut, Fettläppchen, Faszie, Muskel, Knochen), Blutspiegel im Wundgrund. Amputationsstumpf aus dem echten Querschnitt (12 Muskeln, Tibia, Fibula, Gefäße, Nerv). Laparotomie/Thorakotomie zeigen die Organe, das Herz schlägt
- [x] **Blut:** Rinnsale, Lache mit Rand, Schmierfilm, Spritzer mit Fleckgröße und Zacken nach Laan 2014 bzw. Hulse-Smith 2005, blutverklebtes Haar, durchgebluteter Verband
- [x] **Raum:** gerundete Möbelkanten, Rohrgeländer, PVC-Boden, Licht der OP-Leuchte und Deckenleuchten neu abgestimmt
- [x] **Fahrzeuge:** Karosserie mit Radläufen, Sicke, A-/B-Säulen, Innenverkleidung, Türfugen, Griffen, Spiegeln, Grill, Kennzeichen; Räder mit Speichenfelgen und Bremsscheibe; scharfe Blechkanten (Ecken an Kanten gedoppelt); Lack/Glas/Gummi mit eigener Glätte. Lenkrad als Ring, Airbag als Kissen, runde Polster. **Sichtbarer Dreipunktgurt** (`BeltVisual`), Verlauf wie die Gurtmarken. PKW-Schlittenmodus: Räder sichtbar, Fahrbahn 27 cm tiefer gezeichnet. Kollider, Kräfte und Verformungsmodell unverändert
- [x] Dabei gefundene Fehler behoben: Platzwunde mit Schwellung war unsichtbar; Prellungen doppelt gezeichnet; 20-mL-Beule 5 cm hoch (jetzt höchstens 12 mm); Schnitt nach einer Fraktur verlor die Gewichte des Fragments; Röntgenblick aus/an verlor den Werkstoff der Wundwände; alte Wund-Shader ohne Lampenschatten; **Hautzipfel zwischen Arm und Brust sowie zwischen den Beinen** (seit der feinen Haut vom selben Tag: an 17 Ecken Gewichte der Gegenseite); **Beulen in der Achsel** (Haut dort neu gespannt, `tools/anatomy/limb_skin.py`); Gefäße und Nerven blieben bei einem Bruch stehen und ragten aus der Haut
- [x] In Unity gesehen (23.12.): Shader in Ordnung, Haar und Unterhose am Ragdoll, Gurt in der Wiedergabe, Räder, Fahrbahn, Glaswürfel; Gewalt-Sandbox 242 Bilder/s
- [ ] **In Unity noch ansehen:** Lidschluss und Pupillen aus der Nähe, Spritzer, Laparotomie, Bildrate je Grafikstufe
- [ ] Offen: Endglied-Knochen der Finger und kleinen Zehen ragen stellenweise höchstens gut 1 mm aus der feinen Haut (nur im Röntgenblick zu sehen; `check_anatomy.py` 142 von 145)
- [ ] Offen: Kleidung am Unfallopfer; Fahrbahn und Barriere ohne Textur; Motorrad noch einfach; Schnitte am Unterarm bleiben bewusst bei der alten, einfachen Darstellung
- [ ] Verdacht (nicht geprüft): `BakeMesh(useScale)` in `AnatomyPatient.BuildRegions` — Klickflächen könnten um etwa 6 % versetzt sein

## Hals als eigenes Segment (17.12.2026, nur offline)

- [x] Bisher reichte der Kopf von C7/T1 bis zum Scheitel, der Hals bewegte sich fast ganz mit dem Thorax (1690 von 1850 Halshautecken), und die ganze Halsbewegung saß in einem Gelenk. Neu: Thorax → **Hals** (Gelenk C7/T1) → Kopf (Gelenk **C0/C1**, Mitte zwischen Atlas und Hinterhauptskondylen; Hals 9,9 cm lang). Werkzeug `tools/anatomy/add_neck.py` (nach `apose_skin.py` auf der fertigen body.bin): Segment an Index 3, spätere Indizes +1; Hautgewichte im Hals weich (unten Hals/Thorax, oben Hals/Kopf, außerhalb des Halsquerschnitts und am Unterkiefer wie bisher), 40 Glättungsschritte über die Haut; keine Thorax–Kopf-Mischungen mehr; HWK 1–7, Schildknorpel, Zungenbein, Halsabschnitte von Rückenmark und Plexus zum Hals, Unterkiefer bleibt am Kopf; Kopf-Kollider aus der Kopfhaut neu
- [x] Massen: Kopf mit Hals nach de Leva (6,94 % / 6,68 %) im Verhältnis des Hybrid III 50 % geteilt (Kopf 4,9 kg, Hals 1,54 kg): Kopf 5,28 %, Hals 1,66 % (Frauen 5,08 / 1,60 %, gleiches Verhältnis angenommen)
- [x] Gelenke mit dem Bewegungsumfang in vivo (Zhou et al., J Biomech 2019, 8 Probandinnen, Durchleuchtung bei maximaler Bewegung), je Richtung die Hälfte des Gesamtumfangs: oben C0–C2 Beugung/Streckung je 10°, Seitneigung 4,75°, Drehung 38,3°; unten C2–T1 je 38,65°, 29,55°, 11,6° (zusammen ±48,7° / ±34,3° / ±49,9°, vorher ein Gelenk ±45° / 40° / 30°). Aufteilung Beugung/Streckung je zur Hälfte ist eine Annahme. **Nij** jetzt am oberen Gelenk (Hinterhauptskondylen wie die obere Halsmessdose des Hybrid III); Diagnose zeigt beide Gelenkkräfte
- [x] Muskeltonus: unteres Gelenk 52/21 Nm Extension (Vasavada 2001, Momente auf Höhe C7/T1); oberes Gelenk derselbe Wert — die Kopfstrecker wirken über beide Gelenke, im Modell mit allen Halsgelenken sinkt die Extensionskraft nur um 3 % (de Bruijn et al. 2016)
- [x] Untersuchung: Region „Hals“ wird mit dem Kopf untersucht (Klickflächen, Verletzungszeichen); Unterhautfett am Hals wie an der Brustwand (wie bisher); Kontaktsteifigkeit am Hals fällt auf die des Thorax zurück
- [x] Offline: Haut beim Beugen, Strecken, Neigen und Drehen ohne Risse (`docs/bilder/hals.png`); Test „Hals: eigenes Segment …“
- [ ] Offen: Kontaktsteifigkeit des Halses (Kehlkopf: Melvin et al. 1973, SAE 730967 — Werte noch nicht erschlossen); Verletzungen aus der Bewegung des unteren Gelenks (HWS-Distorsion, Facettengelenke) und Nij-Zuordnung weiterer Verletzungen; Halsfett mit eigener Messung; Unterteilung C0–C1/C1–C2 und Aufteilung Beugung/Streckung nach Daten
- [x] In Unity geprüft (23.12.): Halsprüfung bestanden, Nij 0,2–0,5 im PKW, Lagerung mit erhöhtem Oberkörper, Kopf bleibt im Stand oben

## Brustkorb, Gurt und Rippenrisiko (23.12.2026, nur offline)

- [x] **Brustkorb mit einem Parametersatz für Gurt und Stoß** (`Crash/ThoraxModel.cs`, `ThoraxDriver.cs`). Lobdells Originalparameter (1973; Thunnissen 1994, Tab. 2) passen nur zu Stößen mit 5–7 m/s: Bei Gurttempo (≈ 1 m/s) bräuchten sie 3,0 kN für 46 mm, gemessen sind mit dem Stempel 1,14 kN (Kent 2004, 15 Leichen, Reaktionskraft hinter dem Rücken). Aufbau und Massen bleiben von Lobdell, **Federn und Dämpfung sind an beide Datensätze angepasst** (keine Messwerte einzelner Bauteile): 6,2 kN/m, ab 42,6 mm zusätzlich 115 kN/m, Dämpfungskraft 315·v^1,72 N, Entlasten × 2,34, Maxwell-Glied 13,2 kN/m / 180 N·s/m
  | Versuch | Modell | Vergleich |
  |---|---|---|
  | Stempel 1 m/s, 46 mm | 1,17 kN | 1,14 kN (Kent 2004) |
  | Pendel 23,4 kg / 6,71 m/s | 4,97 kN, 64,8 mm | 5,53 ± 0,37 kN, 68,1 ± 4,6 mm (Hybrid III, 49 CFR 572.34) — Kraft etwas zu klein |
  | 19,5 kg / 4,92 m/s | 3,20 kN, 53,0 mm | 3,04 kN, 47,8 mm (Lobdells Modell) |
  | 23,1 kg / 7,15 m/s | 5,40 kN, 66,9 mm | 5,34 kN, 67,2 mm (Lobdells Modell) |

  Unabhängige Gegenprobe: Restkraft nach Relaxation bei 23 mm ≈ 24 % (Kent 2003: 10–30 %)
- [x] **Schultergurt als ein Band** (seit 23.12. `Crash/BeltStrap.cs`, Schulter- und Beckengurt): eine Bandkraft, davon **50 % der Kraft** am Brustbein (Kent 2004: Gurt 2,28 kN, Stempel 1,14 kN für 4,6 cm; Kent 2003 mit 2 Leichen eher 33 %). **Fehler behoben**: Vorher waren die 50 % (und die alten 20 %) ein Anteil der Gurt*steifigkeit* — weil das Brustbein nachgibt, kamen dort statisch nur 21–27 % (bzw. 11 %) der Kraft an
- [x] **Risikokurve Brustkorbeindrückung** aus Kent & Patrie 2005 (93 Leichenversuche, unabhängig von der Belastungsart): 50 % schwere Verletzung (> 6 Rippenfrakturen) bei 95 mm mit 35 J. statt didaktisch 55 mm. Neuer Kurventyp „logistic“. Nötig, weil das Modell jetzt menschliche Eindrückung liefert (Gurtspitze 5 kN ≈ 60 mm), nicht die des steiferen Dummys. Harter Anschlag 12 statt 9 cm (Annahme)
- [x] 98 Tests, Parität, Platzhalterprüfung ohne Fehler
- [x] In Unity geprüft (23.12.): PKW frontal 50 km/h 73 mm, VC 0,8 m/s, Gurtmarken vorhanden, Gurt hält auch im Szenario
- [ ] **Offen, wichtig bei stumpfem Brustanprall**: Die Brustbeinplatte ragt nur 22 mm vor die starre Thorax-Box. Breite Gegenstände (Lenkrad, Armaturenbrett, Schläger) treffen danach die Box — Eindrückung zu klein, Kraft zu groß. Gurt und Airbag nicht betroffen. Lösung: vordere Brustwand als eigener Kollider mit ≈ 12 cm Weg; nur mit Unity-Test
- [ ] Offen: Bereiche ohne Messdaten — Gurttempo über 46 mm (dort greift die steife zweite Feder, an Stößen bestimmt), Stöße über 7,2 m/s (Kroell 1974, bis 9,8 m/s); Gurtband ohne Kraftbegrenzer (140 kN/m, Annahme); Rippenserienfraktur (≥ 3 Rippen) wird mit der Kurve für > 6 Frakturen eher unterschätzt; Brusttiefe fest 229 mm

## Gelenkanschläge mit Messdaten (23.12.2026, nur offline)

- [x] **Gemessene Steifigkeit jenseits des Bewegungsumfangs** statt der Eigenfrequenz 100 rad/s (`joint_ranges.json › stops`, Nm/rad, mit Quelle): **Knie seitlich** 1283 Nm/rad — Kajzer et al. 1993 (IRCOBI, 17 dynamische Versuche am gestreckten Knie): erster Schaden (Innenband) bei etwa 10° Biegung mit 101 ± 21 Nm (16 km/h) bzw. 123 ± 35 Nm (20 km/h); linear vom Rand des Modell-Umfangs (5°) bis 112 Nm bei 10°. Der bisherige Standard ergab hier ≈ 1300 Nm/rad — die Annahme lag also richtig. **Sprunggelenk** Inversion 56 / Eversion 171 Nm/rad (Funk et al. 2002, dynamisch ohne Axiallast: 21 Nm bei 38° bzw. 47 Nm bei 28°, ab dem Rand bei 4 Nm nach Schwarz 2011), Dorsalextension 61 / Plantarflexion 135 Nm/rad (Parenteau et al. 1998, quasistatisch: 33,1 Nm bei 44° bzw. 40,1 Nm bei 71,6°). Vorher ≈ 100 Nm/rad in alle Richtungen
- [x] Unity kennt je Achse nur eine Feder: es bekommt die weichere Seite, der `PassiveJointDriver` ergänzt die steifere (`JointRange.StopSet`, `ExtraStopMoment`; Dämpfungsgrad weiter 0,5). Dabei behoben: Auf der engeren Seitwärtsseite zählte jenseits der Unity-Grenze der Anschlag doppelt (Treiber + Unity)
- [x] Test „Gelenkanschläge: gemessene Steifigkeit …“ (Werte aus den Versuchen nachgerechnet, Aufteilung Unity/Treiber); Platzhalterprüfung ohne Fehler
- [x] In Unity geprüft (23.12.): Fußgänger Inversion 39°, ATFL 0,5 × Bruchlast; Sturz Inversion 32°; ruhig
- [x] **Knie-Überstreckung** 190 Nm/rad: rein passive Überstreckung an 6 Leichenknien (J Biomech Eng 2011;133:011012) reißt beide Kreuzbänder bei 33,6 ± 11° und 108 ± 46 Nm; linear vom Rand des Umfangs (1,0°) mit 0 Nm. Die Beugeseite bleibt beim Standard (Unity bekommt die Überstreckung, der Treiber ergänzt die Beugung)
- [x] **Knie-Drehung** 11,3° je Richtung statt ±5° (Ahrens 2011, 6 Präparate, gestreckt mit intaktem VKB: innen 10,3° bei 12,8 Nm, außen 12,3° bei 14,8 Nm), Anschlag danach 70 Nm/rad = Sekante der Laxitätskurve (Torsions-Versagensdaten fehlen → eher zu weich). Vorher teilte sich die Drehung in Unity die Feder mit der Seitwärtsbiegung (1283 Nm/rad) — rund 18-mal zu steif. Jetzt bekommt Unity die weichste Seite der Y/Z-Feder (Drehung), Seitwärts ergänzt der Treiber; neuer Zweig für die Drehung im `PassiveJointDriver` mit eigenem Trägheitsmoment um die Längsachse für die Dämpfung (`stops.rot`, `JointStopSet.KRot/CRot`, `JointRest.UnityZ`)
- [x] **Sprunggelenk unter Axiallast**: mit 2 kN Druck (Funk 2002, neutral) Inversion 77 ± 27 Nm bei 40° und Eversion 142 ± 100 Nm bei 41° → 226 / 297 Nm/rad statt 56 / 171 ohne Last. Der Treiber liest die Gelenkkraft längs des Unterschenkels und interpoliert linear zwischen 0 und 2 kN, darüber bleibt der 2-kN-Wert (`stops.abdLoaded/addLoaded/loadedAxial_N`, `KAbdAt/KAddAt`; Annahme: nur zwei Laststufen gemessen)
- [x] Test „Gelenkanschläge …“ erweitert (108 Nm bei 33,6°, Drehung 11,3°, Aufteilung Unity/Treiber am Knie, Interpolation der Axiallast); 97 Tests grün, Parität identisch, Platzhalterprüfung ohne Fehler
- [x] In Unity geprüft (23.12.): Vorzeichen der Axialkraft (`gelenkprobe`: `currentForce` wirkt auf das Kindsegment)
- [ ] Offen: Ellbogen, Schulter, Hüfte, Wirbelsäule, Handgelenk und Fußdrehung weiter mit 100 rad/s. Gesucht und nicht verwertbar: Ellbogen-Überstreckung (Duma 2006, 24 Präparate: 50 % Verletzungsrisiko bei 56 Nm, Luxation bei 93 Nm — aber ohne Winkel, also keine Steifigkeit; taugt eher als Verletzungskriterium); Knie-Torsion bis zum Versagen ohne Zahlen gefunden

## Trägheit der Segmente nach de Leva (23.12.2026, nur offline)

- [x] **Schwerpunkt und Trägheitsmomente** je Segment aus de Leva 1996, Tabelle 4 (`segment_inertia.json`, erzeugt von `tools/anatomy/segment_inertia.py`; `Crash/SegmentInertia.cs`) statt aus den Kollidern (Unity rechnete gleichmäßige Dichte in Kapseln und Boxen). Trägheitsradius in % der Tabellenlänge, mit Körpergröße/Bezugsgröße skaliert (Männer 174,1 cm, Frauen 173,5 cm), I = m·r² um Quer-, Längs- und sagittale Achse; Zuordnung der Achsen aus den Zahlen geprüft (Kopf tiefer als breit, Becken breiter als tief). Schwerpunkt der Gliedmaßen auf der Gelenklinie (Oberschenkel 40,95 % ab Hüfte usw.), Hand/Fuß/Kopf über ihre Landmarken, Rumpfteile in der Höhe aus Suprasternale, Xiphoid und Hüftmitte. Körperschwerpunkt im Stand bei 54,7 % der Körperhöhe (Erwachsene ca. 55–56 %). Hals ohne Tabellenwerte → weiter aus dem Kollider
- [x] Unterschied zu vorher (grob, 80 kg): Gliedmaßen meist ±10–25 %, Hand quer −40 %, Becken −25 % (quer), Abdomen +46 %, Thorax −50 % um die Querachse — der Thorax hatte als Box mit gleichmäßiger Dichte zu viel Trägheit beim Beugen
- [x] **Steifigkeit der weichen Anschläge** jetzt aus dem echten Trägheitsmoment um die Beugeachse durch das Gelenk (Schwerpunktsanteil + Steiner) statt der Näherung m·(d² + 0,01 m²); Ziel weiter 100 rad/s (Annahme). Oberschenkel dadurch etwa +30 % steifer, Hand etwa halb so steif (Untergrenze 30 Nm/rad bleibt)
- [x] Test „Trägheit …“ (Zahlenprobe Oberschenkel gegen die Tabelle, Schwerpunkt, Achsen, Körperschwerpunkt); Platzhalterprüfung ohne Fehler
- [x] In Unity geprüft (23.12.): Protokollzeile vorhanden, Ragdoll in allen Modi stabil

## Bandkraft als Verletzungskriterium (22.12.2026, nur offline)

- [x] **Reißfestigkeit je Band mit Quelle** (`tissues.json`, neue Felder `failureLoadFrom`/`structuralStiffnessFrom`): vorderes Kreuzband 1810 ± 292 N, 308 ± 87 N/mm (Chandrashekar 2006, Männer; Woo 1991 junge Spender 2160 N als Vergleich) · hinteres Kreuzband 1878 N (Summe der Bündel 1620 + 258 N, Race & Amis 1994), 198,9 ± 33,5 N/mm (Levy 2021) · Innenband 557 N, 63 N/mm (Wijdicks 2010; Zuordnung der Steifigkeit nach der Reihenfolge im Abstract — Annahme), Material Smeets 2017 · Außenband 295 N, 33,5 N/mm (LaPrade 2005), Material Smeets 2017 · ATFL 154 ± 64 N, 14,5 ± 4,4 N/mm (Viens 2014) · CFL 320 ± 122 N, 55,8 ± 23 N/mm (Michels 2022, alte Spender) · Deltaband 714 N (Attarian 1985, Sekundärangabe) und Lig. iliofemorale 10 MPa / 84,5 % (Schleifenbaum 2016) ohne Steifigkeit, also ohne Kraftkriterium. Röntgenblick zeigt „reißt bei ≈ … N“
- [x] **Knie dreht um die Epikondylenachse** (`tools/anatomy/set_knee_pivot.py`, Feld `pivot` in body.bin): Das Ragdoll-Knie drehte um den Gelenkspalt — dabei erschlafften die Kollateralbänder beim Beugen um 25–45 % und das vordere Kreuzband entspannte sich bei Überstreckung (anatomisch umgekehrt). Jetzt Drehpunkt 2,9 cm höher in der Mitte zwischen den Epikondylen (Churchill 1998: transepikondyläre Achse ≈ Beugeachse): Kollateralbänder nahezu längenkonstant, vorderes Kreuzband spannt sich bei Überstreckung, hinteres in Beugung. Haltungen (Sitzen) werden ebenfalls um diesen Punkt gedreht; Segment, Haut und Kollider bleiben am Gelenkspalt
- [x] **Bandkraft aus der Dehnung** (`Crash/Ligaments.cs`, `ligaments.json` aus `tools/anatomy/ligament_geometry.py`): je Schritt Länge zwischen den Ansatzpunkten (in den Segmentrahmen) → Dehnung gegen die Bezugslänge → Kraft nach Blankevoort & Huiskes 1991 (quadratischer Fußbereich bis 6 %, danach linear mit der Steifigkeit des Bandes). Bezugslänge = größte Länge im normalen Bewegungsumfang (joint_ranges.json, Ellipsoid aus Beugung, Seitwärtsbewegung, Drehung) — Annahme: dort gerade gespannt, sonst rissen die schematischen Bänder schon beim Hinsetzen. Implizite Bruchdehnungen 12–38 % (Versuche: 10–40 %). Beispiele aus der Geometrie: vorderes Kreuzband bei 25° Überstreckung +9 % (≈ 0,36 × Bruchlast), reißt um 40°; CFL bei 48° Inversion +20 % (≈ 0,9 ×)
- [x] **Kreuzbänder auch aus der Scherkraft**: Das Ragdoll-Knie kann nicht verschieben, die Schublade (Knie am Armaturenbrett → hinteres Kreuzband) zeigt sich nur als Gelenkkraft quer zur Tibia. Hinteres Kreuzband trägt 95 % davon gegen Schub nach hinten, vorderes 86 % gegen Schub nach vorn (Butler, Noyes & Grood 1980), CFC 600; gewertet wird das Größere von Dehnung und Scherkraft. Nicht bei Stürzen in Seiten-/Rückenlage (Gelenkkräfte vom Bodenkontakt verfälscht)
- [x] Messgrößen „Knie rechts/links.VKB/HKB/Innenband/Außenband“, „Sprunggelenk rechts/links.ATFL/CFL“ = größte Bandkraft / Bruchlast, Normalverteilung um 1 mit der Streuung der Bruchlast (sonst der Reißspannung; HKB 0,25 angenommen) → Kniebandverletzung bzw. Außenbandverletzung OSG. Kniewinkel (EEVC) und Inversion (Fong 2009) bleiben als **Ersatz** für das Ragdoll ohne Bänder: neue Option `unlessMetric` in injury_risk.json schaltet sie ab, sobald die Bandkraft gemessen wurde (sonst zählte dasselbe Ereignis doppelt)
- [x] Test „Bandkraft …“ (Kennlinie, Bruchlast bei der Bruchdehnung, Streuung = SD, Drehpunkt, VKB/HKB/Kollateralbänder je Beugung, Ersatzkriterium, Röntgentext); Platzhalterprüfung des Unity-Codes ohne Fehler
- [x] In Unity geprüft (23.12.): Vorzeichen berichtigt (vorher waren vorderes und hinteres Kreuzband vertauscht). Knieanprall beim Motorrad → hinteres Kreuzband 1,7 ×, Fußgänger am Stoßfänger → Innenband 1,4 × Bruchlast, PKW frontal unter 0,3 ×
- [ ] Offen: Bänder wirken noch nicht auf die Bewegung zurück (der weiche Anschlag mit angenommener Steifigkeit bremst, nicht die Bänder) — nächster Schritt wäre, die Bandkräfte als Kräfte an den Ansatzpunkten anzulegen und den Anschlag dafür zu entschärfen. Schematische Ansatzpunkte: Außenband am längsten in tiefer Beugung (anatomisch in Streckung), ATFL schon in Plantarflexion sehr lang, CFL kürzer als real (1,7 statt 2–3 cm) — deshalb reißt im Modell bei Inversion eher das CFL als das ATFL. Valgus dreht um die Gelenkmitte statt um den lateralen Kondylus (Innenband wird zu wenig gedehnt). Alter der Spender (Bänder werden mit dem Alter deutlich schwächer, Woo 1991) und Dehnrate nicht berücksichtigt

## Offene Punkte abgearbeitet (18.12.2026, nur offline)

- [x] **Reposition** als Maßnahme: „Hüfte reponieren“ (geschlossen, in Analgosedierung) und „Schulter reponieren“ — wirken auf eine Luxation der jeweiligen Seite: die Fehlstellung verschwindet aus dem Befund („Nach Reposition: …“), das CT zeigt den zentrierten Kopf (bei der Luxationsfraktur mit Pfannenrandfragment), Kriterium „reponiert“ (60 min didaktisch; Hüfte dringlich, spätestens 6 h — Femurkopfnekrose). Ohne physiologischen Effekt; gelingt immer (Annahme)
- [x] **Heckanprall** als eigener Modus „PKW Heckanprall“: eingestellt wird das Δv des eigenen (stehenden) Fahrzeugs (4–40 km/h, Start 16). Puls nach den Euro-NCAP-Whiplash-Schlittenpulsen (Protokoll 4.2: mittel Δv 15,65 km/h bei 47,85 m/s² im Mittel, hoch 24,45 km/h bei 63,15 m/s²; dazwischen linear, Dauer = Δv/Mittel → 91 bzw. 108 ms), Form Halbsinus (Annahme; die Normpulse sind eher trapezförmig). Unfallgegner fährt sichtbar mit 2·Δv auf. **Kopfstütze** in allen PKW-Modi, 6 cm hinter dem Hinterkopf (Annahme), nachgiebig wie Sitzschaum. Übergabe „Heckanprall (Auffahrunfall) im stehenden Fahrzeug“, Rettung 10 min (frei zugänglich, Annahme). NIC des mittleren Pulses bei 40 ms Kopfverzögerung im Test im Bereich der Schlittenversuche
- [x] **Fehler behoben**: Gefäßverletzungen aus aufgeplatzten Wunden im Verkehrsunfall wurden mit `injuries.Add` an ein Array gehängt — hätte in Unity nicht kompiliert. Jetzt `ScenarioGenerator.AddInjuries`: Kriterien der neuen Verletzungen kommen dazu, und der **präklinische Blutverlust wird für die Rettungszeit neu gerechnet** (Teil von „Zeit bis zur Ankunft“, Nächste Schritte Nr. 6); der Übergabesatz wird ersetzt, „Kaum Beschwerden“ entfällt. Test „Nachträgliche Verletzungen …“
- [ ] In Unity prüfen: Heckanprall 16 und 24 km/h — Kopf schlägt an die Kopfstütze, NIC und HWS-Distorsion im Ergebnis, Rumpf rutscht an der Lehne hoch? Frontal/seitlich mit Kopfstütze unverändert? Reposition im Schockraum-Menü; Unfall mit aufgeplatzter Wunde → Blutverlust in der Übergabe
- [x] **Bänder sichtbar** (`tools/anatomy/add_ligaments.py`, nach `add_hands_feet.py`): BodyParts3D enthält keine Bänder, daher schematische Bänder als Röhren zwischen Ansatzpunkten aus der Lage der Knochen — je Seite Innen- und Außenband sowie vorderes und hinteres Kreuzband des Knies, Lig. talofibulare anterius, Lig. calcaneofibulare und Lig. deltoideum am OSG, Lig. iliofemorale an der Hüfte (16 Bänder; Innenband 9,4 cm, Kreuzband vorn 3,2 cm). Weich an beiden Segmenten gewichtet, dehnen sich mit dem Gelenk. Röntgenblick: neue Ebene „Bänder“; bei „Verletzungen (nach Ende)“ leuchten die betroffenen Bänder (Kniebandverletzung, Supinationstrauma, Hüftluxation). Gewebe „Band“: Reißspannung 24,8 MPa (vorderes Kreuzband, Chandrashekar 2006: 1810 N auf 72,9 mm²), für alle Bänder übernommen (Annahme) (`docs/bilder/baender.png`)
- [ ] Offen: Lehne gibt nur als Schaum nach (keine Rückneigung der Lehne, Euro NCAP misst deren Auslenkung); Szenario mit Auffahrunfall nutzt noch den Text „frontal“; vordere Hüftluxation (keine Toleranzdaten gefunden); Sprunggelenksfrakturen (Weber, Lauge-Hansen); Ottawa-Regeln (es gibt im Schockraum nur CT, kein Röntgen); Bänder als Röhren statt flacher Bänder, Schulter- und HWS-Bänder fehlen

## Bandverletzungen: Hüfte, Sprunggelenk, HWS (18.12.2026, nur offline)

- [x] **Hüfte beim Knieanprall** (Armaturenbrett): Kraft längs des Femurs gegen die Toleranz der Hüfte in ihrer jeweiligen Haltung — 5,70 ± 1,38 kN in neutraler Sitzhaltung (Rupp et al. 2002, 17 Acetabulumfrakturen mit festem Becken), −34 % je 30° mehr Beugung, −18 % je 10° Adduktion (Rupp et al. 2003), linear, höchstens auf 30 %. Messgröße „Hüfte rechts/links.Belastung“ = größtes Verhältnis Kraft/Toleranz (CFC 600), Risiko als Normalverteilung mit der Streuung der Versuche (50 % bei 1,0). Neutrale Haltung = 90° Hüftbeugung (Annahme: Sitzhaltung des Ragdolls). Jetzt auch links gemessen. Die Adduktion im Moment der größten Belastung entscheidet: adduziert → **hintere Hüftluxation** (S73.0), neutral/abduziert → **hintere Luxationsfraktur mit Pfannenrandfraktur** (S32.4, Blutung bis 0,5 L, Annahme) — mehr Beugung und Adduktion begünstigen die reine Luxation (ACI/ECI NSW). Beispiel: Frontal 50 km/h mit 4,2 kN bei 90°/0° → Verhältnis 0,74 → 14 %
- [x] **Supinationstrauma**: größte Inversion des Fußes; 50 % bei 48° (einzige gemessene echte Distorsion, Fong et al. 2009), Form 6 angenommen → **Außenbandverletzung OSG** (S93.2). Der weiche Anschlag am Fuß braucht für 48° rund 45 Nm — wie die Rupturmomente der Leichenversuche (41–45 Nm)
- [x] **HWS-Distorsion** aus dem **NIC** (Boström et al. 1996): Relativgeschwindigkeit T1 (unteres Halsgelenk) gegen den Kopf an den Hinterhauptskondylen nach vorn im Thoraxrahmen, Beschleunigung CFC 60, erste 150 ms, nur Retraktion. Risikokurve log-logistisch durch Linder et al. 2004 (Heckanpralle mit Unfalldatenschreiber nachgestellt: 10 % bei NIC 16,7, 30 % bei 23,3 → 50 % bei 28,7) → **HWS-Distorsion Quebec II** (S13.4)
- [x] Test „Bänder und Gelenke …“ (Toleranz je Haltung, NIC an zwei Verläufen, Kurven durch die Quellpunkte, Verletzungen in der Datenbank)
- [ ] In Unity prüfen: PKW frontal 30/50 km/h — Hüftbelastung, Adduktion und welche Hüftverletzung; Vorzeichen der Femurkraft links; NIC im Frontalcrash (sollte klein bleiben) und im Szenario bei Auffahrunfall; Fußgänger/Sturz → Inversion des Fußes in plausibler Größe
- [ ] Offen: Heckanprall als eigener Modus (Kopfstütze, Sitzlehne) — der NIC ist für Heckanpralle gemacht; Reposition der Hüfte als Maßnahme (innerhalb 6 h); Ottawa-Regeln; vordere Hüftluxation (Abduktion + Außenrotation); Knieverletzung zusammen mit der Hüfte (Patella, hinteres Kreuzband); Sprunggelenksfrakturen (Weber) aus Inversion + Rotation

## Hand- und Sprunggelenk (18.12.2026, nur offline)

- [x] **Hand und Fuß als eigene Segmente** (`tools/anatomy/add_hands_feet.py`, nach `add_neck.py` auf der fertigen body.bin): Hand rechts/links am Unterarm (Gelenk Handgelenk), Fuß rechts/links am Unterschenkel (Gelenk Sprunggelenk), hinten angehängt (Indizes 13–16, bisherige bleiben). Massen nach de Leva (Hand 0,61/0,56 %, Fuß 1,37/1,29 %, vom Elternsegment abgezogen; Summe unverändert). Haut weich um das Gelenk (Hand −1…+2,5 cm, Fuß −1,5…+2 cm), über die Haut geglättet; Hand- und Fußwurzel, Mittelhand/-fuß, Finger, Zehen und Talus wandern mit, Radius/Ulna/Tibia/Fibula bleiben. 40° Plantarflexion + 20° Inversion bzw. 60° Abwinkeln der Hand ohne Risse (`docs/bilder/hand_fuss.png`). Hand als Kapsel, Fuß als Box; die bisherige Verlängerung der Unterschenkelkapsel bis zum Boden entfällt, wenn es einen Fuß gibt
- [x] **Sprunggelenk**: Dorsalextension 12,7/13,8°, Plantarflexion 54,6/62,1° (Soucie 2011), Inversion 20,5°, Eversion 13,6° bei 4 Nm (Schwarz et al. 2011, Männer; Frauen 25,5/16,6°), Ab-/Adduktion ±10° Annahme; Achse = Querachse des Körpers (die Knöchelachse ist ~20° nach außen gedreht — Vereinfachung). **Passive Momente** jetzt mit echtem Sprunggelenkwinkel (Silder 2007): Gastrocnemius zweigelenkig über Knie und Sprunggelenk, Plantarflexoren eingelenkig — neutral 9 Nm in die Plantarflexion, am Ende der Dorsalextension 27 Nm bei gestrecktem, 4 Nm bei 90° gebeugtem Knie
- [x] **Handgelenk**: Beugung 74,0°, Streckung 66,7°, Radialabduktion 28,8°, Ulnarabduktion 39,4° (Lendner et al. 2017, Goniometer, 306 Handgelenke); Drehung ±5° Annahme (Pro-/Supination gehört zum Unterarm, fehlt weiter). Eigene Achsen aus dem Modell: Handflächennormale aus Erbsenbein − Dreiecksbein, Beugeachse senkrecht dazu, radial aus Kahnbein − Dreiecksbein (Ruhelage: Handflächen nach vorn, Daumen außen). Keine passive Kurve, nur der Anschlag
- [x] **Muskeltonus**: Handgelenk Flexion 25/15 Nm, Sprunggelenk Plantarflexion 44/29 Nm (Harbo 2012, isometrisch, < 30 J.). **Stehen**: Das Sprunggelenk bekommt die im ruhigen Stand gemessene innere Steifigkeit, 91 % von m·g·h für beide Füße (Loram & Lakie 2002; 80 kg, Schwerpunkt 0,95 m über den Knöcheln: 339 Nm/rad je Fuß). Sie reicht allein knapp nicht (wie gemessen), mit der Haltungsantwort nach 100 ms schon; bewusstlos entfällt sie. Vorher stand das Ragdoll auf einem starren Fuß
- [x] Folgeänderungen: Frakturen nehmen den Fuß als distales Fragment mit; Amputation entfernt alle Segmente distal der genannten (Fuß beim Unterschenkel); Hautzeichen an Unterarm/Unterschenkel gelten auch für Hand/Fuß; Platzwunde über dünnem Gewebe auch an Hand und Fuß (Rückfallregel ohne Anatomiemodell). Test „Hand und Fuß: eigene Segmente …“
- [ ] In Unity prüfen: Gewalt-Sandbox stehend — steht das Ragdoll nach der Freigabe (sackt es über die Knöchel nach vorn)? Fußgänger 40 km/h und Sturz Füße voran (Sprunggelenk nimmt jetzt Energie auf, Unterschenkelkraft gegen vorher); sitzend: Füße flach am Boden, Hände am Lenkrad; Protokollzeile „[Ragdoll] Gelenke ab Neutral-0 …“ für Hand und Fuß; Schockraum: Haut an Hand und Fuß, Amputation, Fraktur
- [ ] Offen: Fußgänger und Szenario-Fußgänger nutzen noch den Tonus des Insassen, nicht den des Stands; aktive Gleichgewichtsregelung fehlt weiter; Fuß ohne Vor- und Rückfuß (Zehen starr, kein unteres Sprunggelenk getrennt); Frakturen von Hand/Fuß als Verletzungen (Supinationstrauma: Abschnitt oben); Hand ohne Finger

## Gelenke: Bewegungsumfang und passive Momente (17.12.2026, nur offline)

- [x] **Bewegungsumfang mit Quellen** (`joint_ranges.json`, Neutral-0, je Richtung, nach Geschlecht wo vorhanden): Hüfte Beugung 130/134°, Streckung 17/18° (Soucie 2011, CDC 20–44 J.), Abduktion 38,5°, Adduktion 30,5°, Drehung 33° (Roaas & Andersson 1982); Knie 138/142° / 1,0/1,6° (Soucie); Schulter Beugung 169/172° (Soucie), Streckung 27,7°, Abduktion 165,7°, Adduktion 52,5°, Drehung 86,9° (Gunal 1996); **Ellbogen 145/150° / 0,8/4,7°** (Soucie, vorher ±130° ab der Ausgangshaltung); LWS 72° / 29° / Seitneigung 28° / Drehung 7° (Troke 2005, jüngste Gruppe); BWS 21° / 13° / 26° / 40° (Pan 2018, Lesart je Richtung angenommen); Hals wie bisher (Zhou 2020)
- [x] **Grenzen ab der anatomischen Stellung beim Anlegen** statt ab der Ausgangshaltung: Scharniere (Knie, Ellbogen) aus dem Winkel der Segmentachsen, Kugelgelenke (Hüfte, Schulter) aus der Kindachse gegenüber der Längsachse des Elternsegments, Wirbelsäule aus der Drehung gegenüber der aufrechten Ruhelage. Beispiel Ellbogen am Lenkrad (76° gebeugt; das Modell steht mit 21° gebeugten Ellbogen): Beugung noch 69°, Streckung 77°. Vorzeichen für alle Gelenke nach der Regel, die in Unity am sitzenden Knie beobachtet wurde (Unity +X = gegen die rechte Hand um die Querachse)
- [x] Unity kennt seitwärts nur symmetrische Grenzen: Unity bekommt die weitere Seite, die engere bremst `PassiveJointDriver` mit derselben Federsteifigkeit (z. B. Schulter: Abduktion 166°, Adduktion 53°)
- [x] **Passive Momente aus Messungen** statt nur Anschlag: Hüfte und Knie mit zweigelenkigen Muskeln (Silder et al. 2007, 20 Probanden: Rectus femoris, Ischiokrurale, Gastrocnemius bei Sprunggelenk 0°, eingelenkige Beuger/Strecker) — z. B. Knie gestreckt 9 Nm beugend, Hüfte am Ende der Streckung 36 Nm, Hüfte 60° bei gestrecktem Knie 16 Nm streckend; LWS in allen drei Ebenen (McGill et al. 1994, Steifigkeit je Grad: Beugung 0,29 → 1,34 Nm/° bei 2 → 16°, ≈ 10 Nm bei 16°). Gerechnet gegenüber der Ausgangshaltung (die hält weiter der Tonusantrieb), jeder Exponentialterm über 100 Nm linear fortgesetzt; vor jedem Physikschritt in allen vier Rechenschleifen (Crash, Vorlauf im Fall, Gewalt, Szenario)
- [x] Schulterluxation wertet jetzt die Überschreitung des anatomischen Umfangs aus (beide Seiten getrennt), nicht mehr der Unity-Grenzen
- [x] Test „Gelenke: Bewegungsumfang …“ (Quellen je Gelenk, Geometrie der Ausgangshaltung, Grenzen, Kurven)
- [ ] **Bewusste Änderung, in Unity prüfen**: Das stehende Knie hatte bisher die Beugung auf +X (nie in Unity geprüft, Schalter „VERIFY: Knie umkehren“); nach der sitzend beobachteten Regel liegt sie jetzt auf −X wie beim sitzenden Knie. Fußgänger/Gewalt stehend: Knie dürfen nicht nach hinten durchknicken — sonst Schalter umlegen und melden. Protokollzeile „[Ragdoll] Gelenke ab Neutral-0 …“ zeigt je Gelenk Stellung beim Anlegen und Grenzen
- [ ] In Unity prüfen: Ellbogen und Schulter beim Frontal- und Seitenaufprall (Arme schlagen nicht mehr über 130° nach hinten durch), Rumpf beugt nach vorn weiter als nach hinten, kein Zittern durch die expliziten Momente (Schritt 0,1 ms, im Fall 1 ms), Messwerte gegenüber vorher
- [ ] Offen: Steifigkeit jenseits des Umfangs (Bänder/Kapsel) weiter Annahme (100 rad/s); keine passive Kurve für Schulter, Ellbogen, BWS und Hals (Bishop et al. 1994 für den Hals noch nicht erschlossen); Umfang nicht nach Alter abgestuft (LWS-Streckung fällt von 29° auf 6°); Unterarmdrehung fehlt (Sprung- und Handgelenk: Abschnitt oben); Bänder sichtbar (Bandverletzungen: Abschnitt oben)

## Offene Wunden als Geometrie (17.12.2026)

Plan: 1 Haut aufschneiden (Schnitt in der Gewalt-Sandbox) · 2 Muskeln schneiden, Fasern ziehen sich zurück · 3 Reißkriterien mit Quellen (Schnitt, Platzwunde über Knochen, Durchstoßung, Décollement), Wunden aus Crash/Gewalt von selbst · 4 Schockraum: Wunde übernommen, blutet aus dem Wundgrund, Versorgung (Kompression, Naht), Thorakotomie-/Laparotomieschnitt

- [x] Schritt 1 (nur offline): `SkinCut` öffnet das Hautnetz entlang des Schnitts — Dreiecke an der Schnittebene (Schnittlinie + Hautnormale) geteilt, nur Haut bis 4 cm um die Linie und auf derselben Seite (der andere Oberschenkel bleibt unberührt), Ecken auf der Linie verdoppelt (Wundwinkel geschlossen), Ränder klaffen elliptisch (Annahme: Mitte 15 % der Länge, höchstens 1,2 cm je Seite, ohne Langer-Linien) und rollen leicht ein. Wundwände V-förmig vom Rand zum Grund in Schnitttiefe, je Ecke Tiefe unter der Haut und Dicke Haut + Fett aus dem Modell (Strahl bis zum ersten Muskel/Knochen; Bauch 3–10 mm, Oberschenkel 4–18 mm). Shader `NotfallSIM/WoundWall`: Lederhaut 2,5 mm, gelapptes Fett mit Septen, Faszie, quergestreifter Muskel, Blutfilm, Blut sammelt sich im Grund. Gewichte/Blendshapes übernommen, mehrere Schnitte nacheinander. 8-cm-Schnitt ≈ 180 ms (`docs/bilder/hautschnitt.png`)
- [ ] In Unity prüfen: Schnitt mit Messer (Umschalttaste) in der Gewalt-Sandbox — Lage auf der Haut, Öffnung, Schichten unter der OP-Leuchte, Bewegung der Ragdoll mit offener Wunde, Bildrate beim Neuaufbau; Shader kompiliert?
- [ ] Offen in Schritt 1: Schnitt erscheint erst nach der Wiedergabe; gekrümmte Schnitte (nur gerade Linie); Schnitt über Gelenkfalten
- [x] Schritt 2 (nur offline): Gewebe unter dem Fett aus dem Anatomiemodell (`TissueColumn`): je Punkt des Wundrands ein Strahl in Richtung der Klinge (zum Stichkanal, nie flacher als 45°) durch Muskeln, Knochen und Organe mit Ein- und Austritt; Lücken zwischen Muskeln = Septum/Faszie. Die Klinge hält am ersten Knochen (Oberschenkel vorn: Haut+Fett 5 mm, M. rectus femoris 5–24 mm, M. vastus intermedius 24–48 mm, Femur ab 49 mm → 12 cm tiefer Stich endet bei 5 cm). Wundwand in Zeilen zu ~3 mm (höchstens 24), je Ecke Gewebeart und Farbe der Struktur (UV3); Shader zeichnet Muskel, Septum (weißlich), Knochen (Kortikalis, matt) und Organ (Modellfarbe). Durchtrennte Muskeln ziehen sich zurück: quer zur Faser am stärksten, längs kaum (Querschnitt 3,7 mm, Längsschnitt 0,4 mm je Seite); Faserrichtung = Hauptachse des Muskelnetzes. **Annahme**: Retraktion 5 % der Faszikellänge (Faszikel = halbe Muskellänge, höchstens 15 cm), höchstens 1,5 cm — entspannte Muskeln liegen in Neutralstellung nahe der Ruhelänge, teils schlaff (Herbert et al., J Physiol 2011); Tonus und Gelenkstellung fehlen noch (`docs/bilder/muskelschnitt.png`)
- [x] Schritt 3 (nur offline): Wann die Haut reißt (`SkinTear`, Regeln in `crash_marks.json`). **Platzwunde** nur, wo Knochen höchstens 12 mm unter der Haut liegt (Anatomiemodell statt Segmentliste: Stirn 5 mm, Schienbeinkante 9 mm, Oberschenkel 49 mm → keine), ab 4000 N stumpf (Sharkey et al. 2012, Kopfschwarte Schwein) bzw. ab 1800 N mit Kante bis 15 cm² Kontaktfläche (Gadd et al. 1970, SAE 700910: Metall-/Glaskanten durchtrennten die Kopfschwarte bei 400–1800 N; obere Grenze für stumpfe Kanten wie Ziegel, Hammer, Tischkante, Bordstein). Riss bis auf den Knochen, entlang der Kante, sonst der Spaltlinie; Länge 3 cm an der Schwelle, wächst mit √(F/Schwelle), höchstens 8 cm; klafft halb so weit wie ein Schnitt (Gewebebrücken) — Länge und Klaffen sind Annahmen. Haut öffnet sich in Crash und Gewalt-Sandbox, Befund „3 cm lange Platzwunde bis auf den Knochen …“. **Stich/Pfählung**: Spalt so breit wie die Klinge in der erreichten Tiefe (aus dem Spitzenwinkel, höchstens 2,5 cm, Annahme) bzw. der Durchmesser (Bewehrungsstab 16 mm), entlang der Spaltlinie (Langer 1861: runde Löcher werden Spalten). **Spaltlinien**: Faserrichtung des ersten Muskels unter der Haut; quer dazu klafft ein Schnitt voll, entlang 40 % (Annahme, kein Messwert gefunden). Korrekturen: Gleitweg, Gleitrichtung und Längsachse des Gegenstands wurden in der Crash-Auswertung nie gesetzt (Rest der Zeile hinter einem Kommentar) — jetzt gesetzt; Spalten an den Wundwinkeln (T-Stellen) und Schnitte durch eine zweite Hautfalte behoben (`docs/bilder/platzwunde.png`)
- [ ] Offen in Schritt 3: **Décollement** (Überrollen, tangentiale Scherung) — keine Schwelle in der Literatur gefunden, daher noch nicht eingebaut; Platzwunden sternförmig bei flachem Gegenstand; Kantenkraft nur über die Kontaktfläche erkannt (Fahrzeugteile, Boden zählen als stumpf); Klingenstellung beim Stich unbekannt (Spalt immer entlang der Spaltlinie)
- [ ] In Unity prüfen (Schritt 3): Ziegel/Hammer an die Stirn, Tritt/Bordstein ans Schienbein — öffnet sich die Haut bis auf den Knochen? Stich mit Messer und Bewehrungsstab: Spalt sichtbar und richtig ausgerichtet?
- [x] Schritt 4 (nur offline, Teil 1): **Übernahme in den Schockraum** — die geöffnete Haut der Ragdoll (Schnitte, Platzwunden, Stichspalten) geht mit allen Werten je Ecke in den Schockraum (`AnatomyBuilder.PendingSkin`; jeder Körper hat jetzt eine eigene Liste der Netze, die geteilten Daten bleiben ungeschnitten), Wundwand-Material und Schichten wie in der Sandbox; Platzwunden öffnen sich jetzt auch im Verkehrsunfall-Modus. **Durchtrennte Gefäße und Nerven** (`SkinCut.Severed`: Netz kreuzt die Schnittfläche zwischen Haut und Wundgrund) erscheinen im Befund der Wunde („… in der Wunde durchtrennt: A. radialis rechts“); Test: 4 cm × 2 cm quer über die Beugeseite des Unterarms trifft die A. radialis (im Modell 19 mm unter der Haut). **OP-Zugänge** (`Incisions`, `LiveSkinCut`): Sobald die Notfallthorakotomie wirkt (Reanimationsthorakotomie sofort), öffnet sich die Haut als Clamshell beidseits im 4. ICR vom Sternum zur vorderen Axillarlinie (Lage aus Rippen und Knorpeln; Tiefe = Hinterfläche der Rippen + 3 mm, Annahme; der angelegte Arm ist im Modell dort mit der Brustwand verschmolzen, daher nicht bis zur mittleren Axillarlinie; Sternum nicht quer durchtrennt dargestellt). Sobald die Laparotomie wirkt: mediane Laparotomie vom Xiphoid bis 2 cm über die Symphyse (34 cm), durch die Bauchwand (Hinterfläche der Rektusmuskeln + 2 mm, im Mittel 35 mm), mit Haken 4 cm je Seite offen (Annahme). Der Schnitt ersetzt das Hautnetz im laufenden Schockraum; Blendshapes (Atmung, Körperfett, Schwellungen), Amputation und Auflagen bleiben erhalten (`docs/bilder/clamshell.png`). Zusätzlich: lange Schnitte über gewölbte Haut (Toleranz wächst mit der Länge), Schnitt auf Segmente begrenzbar, Schnitt bis vor die Organe (`StopAtOrgan`)
- [x] Schritt 4, Teil 2 (nur offline): **Blutung aus durchtrennten Gefäßen** — Gefäß, das die Wunde im Anatomiemodell kreuzt, blutet in der Physiologie über die passende Verletzung der Datenbank mit Schweregrad = Ruhedurchfluss / Grundrate (höchstens 1): A. radialis 36,8 und A. ulnaris 35,7 mL/min (Zhang et al., Front Med 2025, 304 Gesunde, Doppler) → Unterarm-Schnittverletzung (Grundrate 40), A. femoralis superficialis 152 mL/min (Holland et al., Ultrasound Med Biol 1998) → Oberschenkelverletzung (150). **Annahme**: ein durchtrennter Stumpf blutet in der Größenordnung des Ruhedurchflusses (Wegfall des Widerstands dahinter gegen Gefäßspasmus); Druck und Gerinnung rechnet die Physiologie. Ersetzt in der Gewalt-Sandbox die angenommenen Gefäßtiefen der Schnittregeln (A. radialis/ulnaris „5 mm“, A. femoralis „2,5 cm“), wenn die Haut wirklich geöffnet ist. Die Wunde trägt dann die Verletzung: im Schockraum blutet sie selbst (Spritzer/Lache aus dem Verlust), die feste Darstellung am Beispielort entfällt. **Wundverschluss**: SkinCut liefert je Ecke die Verschiebung, die die Wunde schließt (Ränder in die Ruhelage, Wände auf den Rand, über mehrere Schnitte); ein Druckverband am Arm drückt die Wunden dieses Arms zusammen (Blendshape). Genäht wird im Schockraum nicht — die Naht folgt in OP bzw. Notaufnahme
- [x] Gefäßverletzungen Oberarm und Kniekehle als eigene Verletzungen: `schnittverletzung_oberarm_rechts/links` (A. brachialis, Grundrate 75 mL/min = Ruhedurchfluss nach Zhang 2025) und `gefaessverletzung_kniekehle_rechts/links` (A. poplitea, 72 mL/min nach Holland 1998; Zhang misst 114, A. tibialis posterior 59). Neue Blutungsorte Right/LeftUpperArmArtery (Höhe Oberarmmitte) und Right/LeftPoplitealArtery (Kniehöhe) in C#-Mock, Web-Engine, Pulse-Zuordnung und Coach (sichtbare Blutung); das Tourniquet wirkt auch dort (am Oberarm proximal, bei der Kniekehle am Oberschenkel), der Druckverband nicht. Wunden, die die A. axillaris/brachialis bzw. A. poplitea/tibialis posterior des Modells durchtrennen, lösen sie aus. Test: 2 min unbehandelt ≈ 2 × Grundrate, Tourniquet stoppt, Arm hoch senkt die Blutung. AIS-Grad der Kniekehle vorläufig
- [x] Schritt 4, Teil 3 (nur offline): **Halswunden** — durchtrennte A. carotis communis (415 ± 87 mL/min, Radiology 1997, 174 Gesunde) bzw. V. jugularis interna (je Seite 317 mL/min = Hälfte von 634 mL/min beider Venen, Doepp 2004) lösen die Halsverletzung mit voller Rate aus; manuelle Kompression drückt Halswunden zusammen (Band zwischen C7/T1 und Kinn, kein Halssegment im Modell). **Verkehrsunfall**: Gefäße, die eine aufgeplatzte Wunde durchtrennt, kommen als Verletzung ins Szenario (Wunde blutet im Schockraum selbst). **Sichtbarer Verband**: Druckverband = 8 cm breite weiße Binde über der Wunde (ohne offene Wunde Mitte des Unterarms), Tourniquet = schmaler dunkler Gurt proximal an jeder Extremität, deren arterielle Blutung es stoppt — als Hülle aus der Haut des Segments, um 6–8 mm versetzt, mit Körperfett/Schwellung
- [ ] Offen in Schritt 4: Im Verkehrsunfall wird die präklinische Blutung der so ergänzten Gefäßverletzung nicht eingerechnet (Ankunftszustand, siehe „Nächste Schritte“ Nr. 6); Verbände nur an Arm und Tourniquet-Stelle (kein Kopf-/Rumpfverband), Hals ohne sichtbare Kompression (Hand); kleine Gefäße (A. thoracica interna, A. epigastrica) fehlen im Modell
- [ ] In Unity prüfen (Schritt 4): Crash/Gewalt mit Schnitt oder Platzwunde → Schockraum: Wunde an derselben Stelle offen, Wundwand-Shader, Atmung bewegt die Wunde mit? Notfallthorakotomie und Laparotomie anordnen und abwarten: öffnet sich die Haut, bleiben Klickflächen und Verletzungszeichen richtig?
- [ ] Offen in Schritt 2: Faserrichtung flächiger/gefiederter Muskeln (Hauptachse ist dort nur grob, z. B. M. obliquus); Retraktion abhängig von Gelenkstellung und Muskeltonus; Gefäße/Nerven in der Wand (Blutung kommt in Schritt 4); Organ vorfallend (Darm bei Laparotomie)

## Gewalt-Sandbox: stehende Person (16.12.2026, nur offline)

- [x] Knopf „Haltung: liegend/stehend“ (Werkzeugleiste). Stehend wie der Fußgänger aufgebaut und bis zur Einwirkung gehalten (das Ragdoll hat keine aktive Gleichgewichtsregelung). Ab der Einwirkung frei: Gelenke werden vom Muskeltonus gehalten — Haltetonus des ruhigen Stands 12 % MVC (Soleus junger Erwachsener 11,8 %, J Physiol 2012; Annahme: für alle Gelenke), automatische Haltungsantwort nach 100 ms (70–120 ms, Horak & Macpherson 1996), danach Reflexniveau; „angespannt“ (sieht den Angriff kommen) von Beginn an, „bewusstlos“ fällt um. Fuß starr am Unterschenkel: Gleichgewicht reicht, solange der Schwerpunkt über der Fußfläche bleibt (≈ Sprunggelenksstrategie), kein Ausfallschritt
- [x] Nach der Einwirkung: Becken über 80 % der Standhöhe und Rumpf unter 30° geneigt → Person fängt sich und wird wieder gehalten; sonst liegt sie (Muskeltonus aus, weiter wie die liegende Person). Ergebnisliste „— Person bleibt stehen / stürzt“, Falltext „stehend angetroffen“. Kamera auf Brusthöhe
- [ ] In Unity prüfen: Steht das Ragdoll nach der Freigabe ohne Treffer ruhig (sackt es ein, kippt es)? Messerstich in die Brust, Stein an den Kopf, Faustschlag — fällt die Person plausibel, Kopfaufschlag auf dem Boden im HIC? Ziehen an der stehenden Person
- [ ] Offen: Bewusstlosigkeit durch den Treffer selbst (Kopf) schaltet den Tonus nicht ab; Ausfallschritt und Abfangen mit den Armen fehlen; Gegenwehr/Ausweichen

## Hautschäden im Haut-Shader (16.12.2026)

- [x] Prellung, Schürfspur (Rillen in Gleitrichtung, Blutpunkte, Hautfetzen, feuchter Glanz, Kruste nach Stunden), Doppelstriemen (Stange/Schläger, `crash_marks.json › patterns`) und Gurtband als Formen in der Ruhelage (`SkinDamage.cs`, `Skin.shader`); Formen aus den Crash-Kontakten (Zeitpunkt, Gleitweg, Gleitrichtung), auf die Haut projiziert und der Krümmung folgend geteilt. Schultergurt über Schlüsselbein, Brustbein, Rippenbogen bis zur rechten Hüfte
- [x] In Unity (Schockraum nach PKW frontal 50 km/h): Knieschürfungen vom Armaturenbrett, Schulter- und Beckengurt als Band; Ketten ohne Bögen an den Nahtstellen (behoben); Prellungen/Schürfungen des Crashs ersetzen dort die alten Auflagen
- [x] Sandbox-Ragdoll zeigt die Formen (in Unity gesehen 23.12.: Doppelstriemen vom Schläger, Prellmarke vom Ziegel)
- [x] Doppelstriemen in Richtung des Gegenstands: Längsachse des Kontaktpartners (Kapsel bzw. längste Boxkante) wird im stärksten Schritt erfasst (16.12., nur offline geprüft)
- [ ] Platzwunde, Schnitt, Stich, Glassplitter weiter als Auflagen; Zeichen aus der Verletzungsdatenbank (ohne Crash) ebenfalls
- [x] Frakturen im Schockraum (16.12., nur offline geprüft): Femur, Tibia/Fibula an gezackter Bruchfläche geteilt (quer/schräg/spiral, nahe der Bruchfläche fein unterteilt, Enden geschlossen; `BoneFracture.cs`), distales Fragment samt distalen Segmenten an eigenem Knochen mit Fehlstellung: Varus, Verkürzung, Versatz medial/dorsal, Außenrotation (`FractureSpecs`, Annahmen); Haut und Muskeln distal der Bruchstelle folgen; offener Unterschenkelbruch: proximales Tibiaende ragt sichtbar durch die Haut (`FractureView.cs`)
- [ ] In Unity prüfen: Fehlstellung am liegenden Patienten (Bein sinkt nicht in die Trage?), Bruchfragmente im Röntgenblick, Knochenende bei der offenen Fraktur außerhalb der Haut und an der Wunde; Hautübergang an der Bruchstelle
- [x] Wundgrund (16.12., offline): Gewebeschichten (Lederhautrand, gelbes gelapptes Fett, Muskel mit Fasern, Blut in Mulden), Gewebebrücken und Quetsch-/Schürfsaum bei stumpfer Gewalt, glatte Ränder bei Schnitt/Stich (`injury_visuals.json › layers/bridges/margin`, `Wound.shader`)
- [x] Prellmarken, Hämatome und Schürfungen der Verletzungsdatenbank im Haut-Shader statt als Auflage; wachsen mit der Ausprägung (Stärke und Größe); Formen färben nur zugewandte Haut (Normale der Ruhelage als UV2) — vorher hätte eine Prellmarke am Brustkorb die Innenseite des Oberarms gefärbt
- [x] Sandbox-Ragdoll: Fraktur jetzt mit Verkürzung und Außenrotation (entwickeln sich in 0,5 s nach dem Bruch) statt nur Knick
- [ ] In Unity prüfen: Wundgrund (Platzwunde Kopf, Schnitt, offene Fraktur), Hämatome der festen Fälle (Becken, Rippen), Fraktur in der Sandbox-Wiedergabe
- [x] Schwellung im Haut-Shader (16.12., nur offline): über jeder Schwellung (Femur-/Unterschenkelfraktur, Galea, Bauchdistension) wird die Haut mit dem Volumen gespannt — Poren verstreichen, Glanz (Rauheit → 0,2), leicht blass-rosig; bei Frakturen scheint das Frakturhämatom nach ca. 25 min bis 4 h fleckig durch und sammelt sich unten (Schwerkraft). Form kugelförmig um den Hautort, umfasst die Gliedmaße (`DamageKind.Swelling`)
- [ ] In Unity prüfen: Glanz unter der OP-Leuchte nicht zu stark, Übergang am Rand, Hämatom nach Zeitraffer (Szenario 2 h vorspulen)
- [ ] Nächste Schritte Optik: sichtbare Weichteilverformung beim Aufprall, Wunden als Geometrie (Hautnetz aufschneiden)

## Stand 17.11.2026 — erledigt (nur offline geprüft, in Unity noch nicht nachgemessen)

- [x] **Schädelbruch als Kraftplateau**: Übersteigt die Kontaktkraft am Kopf die Bruchkraft (Allsop 1991: 5 kN auf 5 cm², 12,5 kN auf 52 cm²), trägt die Kalotte nicht mehr. Die Auswertung bekommt weiter die geforderte Kraft (Bruchrisiko). Test: Kopf mit 7 m/s auf Asphalt 30,5 → 12,5 kN, HIC 12 051 → 5 798, Impression 0,9 cm; 3 m/s unverändert.
- [x] **Sturz aus der Höhe**: Kalkaneusfraktur (re/li) und Berstungsfraktur LWK 1 als Verletzungen mit Befunden, CT-Befund, Bewertungskriterium und Anatomie. Messgrößen: axiale Kraft im Knie und in der LWS. Risikokurven (Weibull): Kalkaneus/Pilon nach Yoganandan 2015 (50 % bei 7,67 kN), LWS nach Stemper 2018 (50 % bei 4,5 kN, Formparameter angenommen). Zufallsfälle: LWK 35 %, Kalkaneus je Seite 15 %.
- [x] **Szenario**: Delle am Gerüst so breit wie die Überdeckung mit dem Gegner.
- [x] Offene Punkte aus `LITERATUR.md` hierher ausgelagert.

**Beim nächsten Durchlauf in Unity prüfen**
- [x] Sturz 6 m: Unterschenkel 18–20 kN, LWS 10,9 kN (23.12.; seit dem Abend 15–16 und 5,2 kN, die Knochen geben nach)
- [x] Fußgänger 40 km/h: HIC 4066 nach dem Schädel-Plateau, Kopf auf den Boden 12,5 kN (23.12.)
- [ ] Szenario mit Motorrad: schmale Delle in der PKW-Seite

## Stand 17.11.2026 (abends) — Gewalt-Sandbox: Zielen und Rückmeldung (offline gebaut, in Unity noch nicht geprüft)

- [x] Zielen auf die sichtbare Haut statt auf die Kapseln; Vorschau (Zielring, Gegenstand, Bahn, Hinweis mit Winkel zur Haut), +/− für das Tempo
- [x] Marke an der Trefferstelle mit Ergebnis (Stichtiefe, Kraft, neue Verletzungen; „nicht eingedrungen“, „verfehlt“), wandert mit dem Körperteil
- [ ] In Unity prüfen: Lage des Zielrings auf der Haut, Größe/Lage des Hinweises bei verschiedenen Fenstergrößen, Bildrate beim Zielen (60 000 Dreiecke), Marken während der Wiedergabe
- [x] Strukturen in der Bahn der Klinge (Anatomiemodell, BodyParts3D): Vorschau „In der Bahn (Klinge 11 cm): 8. Rippe 2,5 cm · Zwerchfell 3,4 cm · Leber 4 cm“, nach dem Stich „durch: …“ bis zur erreichten Tiefe. Test: seitlicher Stich auf Leber-/Milzhöhe trifft Rippe/Zwerchfell, dann das Organ
- [x] Stich mit Anatomiemodell (Schritt 1 des Wundmodells): Knochen liegt dort, wo das Modell eine Rippe hat (statt 50-%-Zufall), Organwiderstand ab dem ersten Organ; tiefe Stichverletzung nur, wenn ein Organ oder Gefäß erreicht wurde (Grund nennt es, z. B. „erreicht Leber“). Ohne body.bin gelten weiter Wanddicke und Wahrscheinlichkeit
- [x] Verletzung je erreichter Struktur (`impact_model.json › penetration.structures`): Herz → **Stichverletzung des Herzens mit Perikardtamponade**, Niere oder Nierengefäße → **Stichverletzung der Niere mit retroperitonealem Hämatom** (re/li); die übrigen Strukturen ergeben weiter die Verletzung der Region (Lunge davor → zusätzlich Hämatopneumothorax)
- [x] Mock: Hämoperikard mit steiler Druck-Volumen-Kurve → Tamponadegrad (Blutdruckabfall, schmaler Pulsdruck, Tachykardie, obstruktiver Stillstand bei 25 mmHg); neue Maßnahmen **Perikardpunktion** (50 % Erfolg, überbrückend) und **Notfallthorakotomie** (nach 5 min, definitiv), **Angioembolisation Niere**; Befunde Beck-Trias, Pulsus paradoxus, Hämaturie im Blasenkatheter; eFAST/CT-Befunde. Test: Stillstand nach ≈ 13 min bei ≈ 150 mL Verlust
- [x] Große Gefäße als eigene Verletzung: Aorta, V. cava superior, A./V. subclavia → **massiver Hämatothorax** (Seite des Einstichs; Thoraxdrainage zeigt > 1500 mL, Thorakotomie stillt); Aorta abdominalis, V. cava inferior, Iliakalgefäße → **Stichverletzung großer Bauch- und Beckengefäße** (Laparotomie); A. carotis, V. jugularis → **Halsgefäßverletzung** (Kompression, Gefäßchirurgie). Strukturregeln können nach Seite und Region unterscheiden (Aorta descendens im Thorax bzw. Bauch)
- [x] Pleurahöhle: Gegendruck kubisch statt linear (vorher tamponierte sich ein Gefäßstich bei RR 85 selbst). Browser-Prototyp: Tamponade, Pleura und neue Kompartimente übernommen, Abgleich C#/JS um zwei Verläufe erweitert
- [ ] In Unity prüfen: Stich präkordial in der Gewalt-Sandbox → Übergabe in den Schockraum, Verlauf, Maßnahmen im Menü; Kriterien und Zeitziele klinisch gegenlesen
- [ ] Offen: Stichrichtung frei wählen (z. B. mit gedrückter rechter Maustaste ziehen); Perikard zur Pleura hin offen (Hämatothorax statt Tamponade); Volumengabe bessert die Tamponade kurz (nicht modelliert); Hautzeichen in `injury_visuals.json` für die neuen Verletzungen; Pulse ohne Tamponade; Luftembolie bei Venenverletzung am Hals, Atemwegsverlegung durch das Halshämatom

## Stand 17.11.2026 (spät) — Organmodell (offline, in Unity noch nicht nachgemessen)

- [x] Bauchkompression aus der im Kontakt berechneten Eindrückung statt Kraft / 27 kN/m: Vianos Pendel 9,4 m/s → Milz 37 % statt 100 %, 6,5 m/s → 12 % statt 46 % (Viano 1989: Organrisse nur vereinzelt bei 9,4 m/s)
- [x] Kraftgrenzwert Bauch 2,5 kN (ES-2) nur beim Seitenaufprall; frontal nur Anzeige
- [x] In Unity: PKW seitlich 50 km/h — Milz 5 % (23.12.)
- [x] HWS-Fraktur (HWK 5, ohne neurologisches Defizit) in der Datenbank, an Nij gekoppelt (Anteil 0,6; Kurve wie Eppinger 1999). Vorzeichen in Unity geprüft, Nij beim Fußgänger 1,2 (23.12., vorher 8,7)

## Nächste Schritte (Vorschlag, nach Nutzen)

1. In Unity nachmessen (Liste oben) — vieles seit dem 14.11. ist nur offline geprüft.
2. ~~Organmodell: Eindrückung statt statischer Steifigkeit, Grenzwert 2,5 kN nicht frontal~~ — erledigt 17.11. (in Unity nachmessen: Milz/Leber im Seitenaufprall vorher 88–99 %).
3. ~~Weiche Gelenkanschläge als Verletzung auswerten~~ — 17.11.: Knie (Biegung, Überstreckung) und Schulter; in Unity prüfen.
4. Gekoppelter Seitenaufprall zweier Gerüste abgleichen (Rückprall, Reifen quer).
5. Dezelerationsverletzungen (Aortenisthmus, Leberbänder, Nierenstiel).
6. **Zeit bis zur Ankunft im Schockraum konsequent einrechnen** (Wunsch 17.12.2026): Jede Verletzung, die erst nach `InjuryRisk.BuildScenario` ins Szenario kommt, muss den präklinischen Blutverlust (`ScenarioGenerator.PrehospitalLoss`: Rate × Rettungszeit × Faktor, gedeckelt) mittragen. Betroffen bisher: Gefäßverletzungen aus aufgeplatzten Wunden im Verkehrsunfall (`CrashSandbox.AddVesselInjuries`) — dort Verlust neu berechnen bzw. die Wunden vor `BuildScenario` öffnen und als direkte Verletzungen übergeben (wie in der Gewalt-Sandbox). Dabei mitdenken, was in der Zeit sonst passiert: präklinische Maßnahmen (Tourniquet/Druckverband durch den Rettungsdienst stoppt die Blutung ab Anlage), Gerinnung bzw. Nachlassen der Blutung, Auskühlung, Fortschreiten von Hämatothorax, Tamponade, Hirndruck — der Ankunftszustand soll zur Rettungszeit passen.

## Gesamtliste (aus LITERATUR.md übernommen)

- Lagerung in Unity prüfen: Klickflächen nach Umlagerung, Rinnsale neu verlegt, Lache auf der richtigen Fläche; Luftwiderstand der Partikel (limitVelocityOverLifetime mit Geschwindigkeitsfaktor). Außerhalb von Unity geprüft: Drehrichtungen und Auflage auf Rücken-/Beinteil und Keil. Bekannt: Unterkante des Rückenteils taucht am Gelenk etwas ins Sitzteil; bei senkrechtem Arm dehnt sich die Haut an der Achsel (lineares Skinning mit zwei Knochen); Arm ohne Auflage.

- Crash-Zeichen in Unity prüfen: Kontaktorte (Lenkrad, Armaturenbrett, Boden), Gurtkraft aus der Gelenkkraft (currentForce), Übergabe in den Schockraum. Das Ragdoll in der Sandbox selbst zeigt die Zeichen noch nicht (nur als Liste); der Primitiv-Ragdoll ohne Anatomiemodell erzeugt keine.

- Haut-Shader in Unity prüfen (nur außerhalb mit einer GLSL-Portierung gerendert): Kompiliert er unter URP (Forward/Forward+), passt die Helligkeit unter der OP-Leuchte? Ragdoll-Haut im Crash-Simulator nutzt noch URP/Lit.

- Verletzungszeichen in Unity prüfen (Lage, Farbe, Blutstrahl, Lache, Amputationsstumpf). SDH/EDH-Form im Röntgenblick weiter offen.
- Neue Verletzungen (Unterschenkelamputation, Stichverletzung Oberbauch, Schnittverletzung Unterarm): Blutungsraten didaktisch wie bei den übrigen; Hohlorganverletzung, Nervenverletzung und Replantation nicht modelliert; Pulse-Kompartiment der Mesenterialblutung (SmallIntestine) prüfen.

- [ ] Empfehlungen und Empfehlungsgrade zu Beckengurt, Volumentherapie und permissiver Hypotension in der S3-Leitlinie (MAGICapp) nachlesen
- [ ] Lieurance 1992 im Volltext prüfen (Uni-Zugang)
- [ ] ATLS-Tabelle der Schockklassen gegen die 10. Auflage abgleichen
- [x] Entscheiden: Lehrbuch- oder Registerphysiologie? → MVP im Lehrbuchmodus, Realitätsmodus als zweite Schwierigkeitsstufe in Phase 2 (27.10.2026)
- [x] Literatur zum Spannungspneumothorax (Verlauf bei Spontanatmung vs. Beatmung)
- [ ] Zeitverlauf des Spannungspneus im Mock (ca. 20 Minuten bis Stillstand) klinisch plausibilisieren
- [ ] Empfehlung der S3-Leitlinie zu Ort und Technik der Entlastung nachlesen
- [ ] Zeitziele und „kritisch“-Markierungen der Bewertung prüfen (Tabelle oben)
- [ ] SHT-Empfehlungen (Intubation, Blutdruckziel, Osmotherapie) gegen S3-Leitlinie Version 5.0 prüfen
- [ ] Realistische Zeit von Anordnung bis Kraniotomie (CT, Transport, OP-Beginn) recherchieren
- [ ] Faktoren für Streuung, Betablocker und Alter im Realitätsmodus klinisch plausibilisieren
- [ ] Laktatwerte je Schockklasse mit Literatur belegen
- [ ] Transkapilläre Rückfüllung modellieren, damit das Hb über Stunden auch ohne Infusion sinkt
- [ ] Calcium-Abfall je Blutprodukt und Hämatokrit des EK mit Literatur belegen
- [ ] Polytrauma-Szenario klinisch durchspielen: Ist der Zeitdruck realistisch, sind die Prioritäten richtig gewichtet?
- [ ] Narkoseinduzierte Hypotonie bei der Intubation modellieren (relevant beim Polytrauma)
- [ ] Verletzungswahrscheinlichkeiten je Mechanismus mit TraumaRegister-DGU-Daten oder Kinematik-Studien belegen (Jahresbericht, ggf. Datenanfrage)
- [ ] Blutungsraten von Milz- und Leberverletzung nach AAST-Grad belegen
- [ ] Präklinischen Blutverlust gegen Registerdaten (Hb bzw. Schockindex bei Aufnahme nach Rettungszeit) plausibilisieren
- [ ] Normalbefunde (`findings.json`) und Befundtexte der Verletzungen klinisch gegenlesen
- [x] Befunde zeitabhängig machen (dynamicFindings, v0.8)
- [x] Differenzialdiagnosen ohne Physiologie ergänzen (differentials.json)
- [ ] Review-Tabelle aller Befundtexte durch Nutzer und Arzt abarbeiten, Ergebnisse in die Daten übernehmen
- [ ] Sandbox in Unity testen: Stabilität, Kniebeugung, Größenordnung der Messwerte — *9.11.2026: alle sieben Modi in Unity durchgeklickt, laufen stabil; Größenordnung der Messwerte weiter offen (siehe „Unplausible Messwerte“ unten)*
- [ ] Risikokurven (Thorax-Eindrückung erledigt 23.12. mit Kent & Patrie 2005) Femur (AIS2+) und Nij aus 73 FR 40016 (NCAP 2008, Anhang C) übernehmen
- [ ] HIC-Kurve: Zuordnung der Parameter (7,45231/0,73998) zu HIC15 vs. HIC36 im NHTSA-Original prüfen
- [ ] Sandbox gegen NHTSA-Crashtestdaten kalibrieren (Kalibrierlauf in Unity ausführen, weitere Referenzen ergänzen)
- [x] Thoraxmodell: Parameter von Lobdell 1973 übernommen (23.12., Abschnitt „Brustkorb, Gurt und Rippenrisiko“); Kroell 1974 bei hoher Geschwindigkeit offen
- [ ] Gewalt-Sandbox in Unity: Vorzeichen der Kontaktnormale, Faustschlag 3–4 kN, Ziegel auf den Kopf, Messer stoppt an Rippe — *9.11.2026: Faustschlag 9 m/s gegen Becken 2,4 kN; Messerstich 6 m/s in den Thorax 15 cm tief „durch den Knochen“ (Messer stoppt also nicht an der Rippe — prüfen); Ziegel auf den Kopf offen*
- [ ] Körperbau: Brustwand-Streuung bei gleichem BMI, Fettdicke am Unterschenkel, Fett-Modul bei niedrigen Dehnraten belegen
- [ ] Schädel- und Organwiderstand im Stichkanal, Kantenbreite und Schnitttiefe je N mit Messungen belegen; ~~Steifigkeit von Becken und Extremitäten~~ (23.12., Becken längs und Arm weiter Annahme)
- [x] Vorzeichen von Halskraft/-moment und Femurkraft aus Joint.currentForce/currentTorque in Unity geprüft und berichtigt (23.12.)
- [ ] Halsverletzung (HWS) mit Physiologie in die Datenbank aufnehmen, dann Nij zuordnen
- [ ] Fehlende typische Verletzungen: Kalkaneus und LWK 1 (Sturz) am 17.11. ergänzt, Rippenserie rechts vorhanden; HWS (HWK 5) am 17.11. ergänzt; Herz (Tamponade) und Niere als Stichverletzung am 17.11. ergänzt; offen: übrige Wirbelsäule, Aortenverletzung (Dezeleration)
- [ ] Anatomie: Zuordnung Verletzung → Strukturen (`anatomy.json`) und schematische Nervenverläufe gegenlesen
- [ ] SDH/EDH als eigene Hämatom-Form (Sichel/Linse) zwischen Kalotte und Rinde darstellen statt Rinde einzufärben
- [ ] Restliche Überschneidungen am Zwerchfell (dünne Platte) gezielt nachbearbeiten
- [ ] Gewebe: Volltexte für Herzmuskel (Sommer 2015), Rückenmark (Bilston & Thibault 1996), Nierenkapsel (Snedeker 2005), Magen-Darm (Egorov 2002) und Harnblase prüfen und Werte ergänzen
- [ ] Gewebe: Werte je Dehnrate für Milz und Leber im Original (Kemper 2010/2012) gegenprüfen (hier aus Sammeltabelle in Accidental Injury, Kap. 14)
- [ ] Gewebe: menschliche Lungendaten suchen (bisher Schwein)
- [ ] Organmodell: Bauchsteifigkeit geschwindigkeitsabhängig (Hardy 2001: 27 → 63 kN/m) und Rippenschutz von Leber/Milz ergänzen; Nierenverletzung in die Datenbank aufnehmen
- [ ] Organmodell: Dezelerationsverletzungen (Aortenisthmus, Leberbänder, Nierenstiel) als Masse-Feder-Modell ergänzen
- [ ] Muskeltonus in Unity prüfen: Unterschied entspannt/angespannt/bewusstlos bei PKW frontal 30/50 km/h (Halskraft, Kopfweg, Femurkraft) gegen Probanden- und Leichenversuche (Beeman/Kemper)
- [ ] Muskeln Schritt 2: Interkostalmuskeln und M. transversus thoracis (eigenes Verfahren zwischen den Rippen)
- [x] Armbahnen geglättet: Faszikel relativ zur A. axillaris (28.10.2026)
- [ ] Restberührungen Bahn–Muskel (77 Stellen) beseitigen; Muskeln nach dem Formen wieder vereinfachen (derzeit ~890 000 Dreiecke)
- [ ] Muskelgewebe: menschliche Werte für Extremitätenmuskeln suchen (bisher vom Zwerchfell übertragen)
- [ ] Weibliches Anatomiemodell (z. B. Z-Anatomy, ebenfalls CC BY-SA) für Patientinnen prüfen

### Stand 11.11.2026 — Unfall-Sandbox, Fahrzeuge, Darstellung

**In Unity noch nicht geprüft** (eingespielt, automatische Tests grün)

- [ ] Verformbares Fahrzeug bei PKW frontal (Stand 066980f): Front faltet sich und bleibt an der Barriere, kein Flattern; Abschnitt „Fahrzeug“ plausibel; HIC und Brustwerte „verformbar (neu)“ gegen „fester Verlauf (alt)“ vergleichen
- [ ] Gewalt-Sandbox (Stand 6d2e5c9): Aufliegen erzeugt keine Prellmarken mehr (Schwelle 0,5 m/s); Zeitlupe nur 0,5 s nach dem Treffer; Anzeige „Berechnet — Wiedergabe läuft“; Schnitt mit Umschalttaste weiterhin möglich
- [ ] Frontscheibe: Spinnennetz nach korrigierter Anprallgeschwindigkeit (Fußgänger 40 km/h: nach innen gewölbt; PKW frontal ohne Gurt/Airbag: am Kopfanprall); Aussehen der Risslinien und der Wölbung
- [ ] Glaswürfel: Flugbahn und Liegenbleiben ansehen (bisher nur als Objekt in der Hierarchie bestätigt); Zeichen „Glassplitterverletzungen“ im Schockraum
- [ ] Sichtbare Frakturen: Achsenknick am Ragdoll ansehen (im Szenario erschien das Ereignis „Fraktur Femurschaft rechts“, die Darstellung ist nicht begutachtet); Fußgänger 40–50 km/h → Unterschenkel
- [ ] Motorrad: übrige Konfigurationen (45°, 135°, frontal, Ecke, PKW in die Motorradseite, Alleinsturz); Motorrad im Szenario mit Vorlage „Linksabbieger übersieht Motorrad“, Sozius
- [ ] Automatisches Aktualisieren: Warnung in der Konsole, wenn der neue Stand im Play-Modus geholt wird
- [ ] Rettung und Vorsichtung (mSTaRT) im Szenario an zwei, drei Vorlagen klinisch gegenlesen

**Unplausible Messwerte** (in Unity am 9.11.2026 gesehen; Werte vom 23.12. in der Tabelle ganz oben)

- [x] HIC viel zu hoch: PKW seitlich 21 634 → 113, Motorrad 1 500–3 300 → 128; beim Fußgänger bleibt der Kopfaufschlag auf den Boden (4066). Kopf- und Seitenairbag fehlen weiter
- [x] PKW frontal 50 km/h mit Gurt und Airbag: Brustkorbdeflexion 90 → 73 mm (Gurt als Band, Brustkorb nach Kent 2004)
- [x] Fußgänger 40 km/h: Nij 6,2 → 1,2; Seitenaufprall: Nij 6,3 → 0,2
- [ ] Insassenwerte für das verformbare Fahrzeug neu einordnen: Verzögerung kürzer und spitzer als der Halbsinus (50 km/h: ca. 40 g statt 22 g)

**Verformbares Fahrzeug (Punkte und Balken) — Ausbau**

- [ ] Über ca. 65 km/h zu hart (80 km/h: 135 g Spitze im Schlitten-Umriss): Streben Motor–Spritzwand und Blockieren nachstellen
- [ ] Einzelne Fließkräfte sind Annahmen (nur die Summe ist an der Kennlinie eingestellt); versetzter Anprall nicht an Messdaten geprüft — Crashtest-Verläufe (Verzögerung über der Zeit, Verformungsprofil C1–C6) beschaffen; NHTSA-Seiten waren gesperrt
- [ ] Auto gegen Auto, Seitenaufprall, Fußgänger, Szenario auf das Gerüst umstellen (Kollision Punkt gegen Fläche)
- [ ] Schwerkraft, Räder mit Aufhängung, Kollision der Teile untereinander, abreißende Teile (Stoßfänger, Haube, Türen, Räder), Trümmer
- [ ] Feineres Gerüst und feineres Fahrzeugnetz mit getrennten Teilen (Ziel: Detailgrad wie in Soft-Body-Crashvideos); Rückwirkung des Insassen auf das Fahrzeug
- [ ] Unstimmigkeit der beiden alten Frontmodelle klären: Halbsinus (69 cm bei 50 km/h) gegen Kennlinie der Fahrzeugtypen (50 cm)

**Scheiben, Frakturen, Motorrad — bekannte Grenzen**

- [ ] Scheiben: alle Schwellen sind Annahmen (3 m/s, 3 cm, 25 cm, 75 cm); Würfel kollidieren nicht; Seitenscheibe bricht nicht durch Kopfanprall; gerissene Frontscheibe wird in der Physik nicht weicher
- [ ] Frakturen: ~~Physik bleibt unverändert, im Schockraum keine Fehlstellung~~ (erledigt); Armfrakturen fehlen in der Verletzungsdatenbank
- [ ] Motorrad: Nicken auf 75° begrenzt und Umkippen vorgegeben (Annahmen), kein Rollen/Gieren beim Anprall; Gabel-Kennlinie mit Lucernoni 2026 (Volltext) prüfen; im Szenario kein Nicken
- [x] Hautzeichen am Ragdoll in der Sandbox (in Unity gesehen 23.12.)

**Verletzungsmodell (geplant, Reihenfolge wie besprochen)**

- [ ] 1 · Einheitliches Wundmodell (Ort, Art, Größe, Tiefe in Schichten, betroffene Gefäße/Nerven/Organe aus dem Anatomiemodell); Haut im Shader öffnen, sodass Muskeln und Knochen sichtbar werden; Blutungsrate in den Schockraum
- [ ] 2 · Verlust von Gliedmaßen: Haut/Muskel/Knochen schneiden, Stumpf, Ragdoll trennen; Tourniquet; Auslöser als belegte oder gekennzeichnete Wahrscheinlichkeit
- [ ] 3 · Verbrennungen: Wärmequellen, Tiefe aus Temperatur und Zeit (Moritz & Henriques 1947 nachschlagen), Fläche aus dem Hautnetz, Darstellung je Grad, Verbrennungsschock, Inhalationstrauma; Fahrzeugbrand mit Rettungszeit koppeln
- [ ] 4 · Zeitverlauf (Rötung → Hämatom) und Behandlung an der Wunde (Verband, Naht, Escharotomie); Einstellung „schematisch / realistisch“

**Darstellung und Bedienung**

- [ ] Unfallorte statt Bodenplatte (Straße, Kreuzung, Leitplanke), Himmel/Licht, Nachbearbeitung; Bremsspuren, Funken, Staub
- [ ] Oberfläche der Sandbox neu aufbauen (einheitliche Knöpfe, keine zur Laufzeit kopierten); Schrift ohne fehlende Zeichen
- [ ] Browser-Prototyp: neue Unfallfunktionen (Scheiben, Frakturen, verformbares Fahrzeug) fehlen dort

**Technik**

- [ ] `.meta`-Dateien der neuen Skripte liegen nicht im Repository (Unity erzeugt sie lokal): vom PC aus einchecken
- [ ] CI prüft nur die reinen Rechenteile; der Unity-Code wird nur lokal kompiliert (`Tests/unity_compile_check.py` mit den echten Bibliotheken) — Unity-Kompilierung in die CI aufnehmen (Lizenz nötig)
- [x] Platzhalterprüfung ohne Unity (18.12.): `python3 Tests/unity_stub_check.py` kompiliert alle Skripte gegen automatisch erzeugte, leere Unity-Typen und meldet Fehler, die keinen Unity-Typ betreffen (hätte den `injuries.Add`-Fehler vom 17.12. gefunden). Falsch benutzte Unity-API findet sie nicht
- [x] Offene Punkte in eigene Datei ausgelagert (diese Datei) — 17.11.

**Erledigt seit dem 8.11.2026**

- [x] Fahrzeugmodelle aus Code in Unity: Flächen geschlossen, Scheiben durchsichtig (9.11.2026)
- [x] Frontal-Knautschweg wuchs nach dem Aufprall weiter (Keil-Auto, HIC 4253 → 420) (9.11.2026)
- [x] Alle Modi der Unfall-Sandbox bedienbar: Mechanismus aus dem Hauptmenü, Klicks während der Wiedergabe, scrollbares Ergebnis (9.11.2026)
- [x] Messerstich erzeugt wieder einen Stichkanal (9.11.2026)
- [x] Frontscheibe: Anprallgeschwindigkeit 25-fach zu hoch, im Szenario nur eigene Insassen (9.11.2026)
- [x] Prototyp verformbares Fahrzeug an der Front-Kennlinie eingestellt: 30/56/80 km/h → 23/61/76 cm (11.11.2026)

### Stand 14.11.2026 — Durchlauf in Unity (Stand 3bfda6e)

**Geprüft, läuft**

- [x] Alle sieben Modi starten, rechnen und spielen ab; Übergabe in den Schockraum mit sichtbaren Wunden
- [x] Ergebnisliste scrollt mit dem Mausrad (vorher abgeschnitten); Kamera zoomt nicht mehr über Panels
- [x] Seitenaufprall: Seitenscheiben links zerfallen (28/34 ms)
- [x] Motorrad: „PKW in die Motorradseite“ und „Alleinsturz“; Szenario „Linksabbieger übersieht Motorrad“ (Fahrer T2, frei zugänglich, Seitenscheibe rechts zerfällt, Fraktur-Ereignis)
- [x] Gewalt: Messerstich 15 cm Stichkanal, Hämatopneumothorax; keine Prellmarken mehr durch Aufliegen; Anzeige „Berechnet — Wiedergabe läuft“
- [x] Sichtbare Frakturen: Haut bleibt beim Abspielen intakt (keine Darstellungsfehler)

**Neu gefunden — Stand nach der Fehlersuche am 14.11. (Stand in Unity nachgemessen, soweit nicht anders vermerkt)**

Ursachen der überhöhten Messwerte (alle vier lagen im Menschmodell bzw. Kontakt, nicht im Fahrzeugverlauf):

1. **Gelenkanschläge starr**: Am Ende des Bewegungsumfangs stoppte ein Segment in einem Rechenschritt (Seitenaufprall: Halskraft 147 kN, Kopf 2 700 g, HIC 11 500 ohne jeden Kopfkontakt). Jetzt weicher Anschlag (Eigenfrequenz 100 rad/s, Dämpfungsgrad 0,5 — Annahme, `RagdollBuilder.StopFrequency_rad_s`).
2. **Körperteil auf Körperteil starr**: Arm zwischen Tür und Brustkorb, Bein an Bein ergaben 70–240 kN. Jetzt geben beide Gewebe nach (je halbe Eindrückung).
3. **Fahrzeugteile nicht am nachgiebigen Kontakt angemeldet** (Tür, Dach, Armaturenbrett, Lenkrad, Sitze, Karosserie des Unfallgegners, Airbag): `vehicle_model.json › interior`, Steifigkeiten sind Annahmen, an FMVSS 201 ausgerichtet (freier Prüfkopf 24 km/h: HIC 731 an der Verkleidung, 541 am Lenkrad; starr 10 702 — Test).
4. **Gurt und Airbag**: Der ganze Schultergurt hing am 0,45 kg leichten Brustbein (Deflexion immer 90 mm) → 20 % am Brustbein, 80 % am Brustkorb (Annahme). Der Gurt hält nicht mehr seitlich. Der Airbag zählt nicht als örtliche Baucheindrückung und trifft das Brustbein nicht allein.

Messwerte danach (50 km/h, Gurt, Airbag, entspannt):

| Fall | vorher | nachher |
|---|---|---|
| PKW frontal, fester Verlauf | HIC 383, Deflexion 90 mm | HIC 228, Deflexion 44 mm, Brust 42 g, Femur 4,1 kN |
| PKW frontal, verformbar | HIC 22 700–30 500, Bauch 80 % | HIC 236, Deflexion 36 mm, Brust 75 g, Bauch 0 % |
| PKW seitlich | HIC 21 561, Nij 6,3 | HIC 276, Nij 0,5, Becken 6,1 kN, Milz 88 % |
| Szenario Kreuzung, getroffener Fahrer | HIC 3 500–9 987 | kein Kopfkriterium über der Schwelle, Becken 6,2 kN |

- [x] Verformbares Fahrzeug: Messwerte plausibel → wieder Standard
- [x] Nach geänderter Einstellung (auch Motorrad-Konfiguration) wird das alte Ergebnis gelöscht
- [x] Haut bleibt nach dem Crash und beim Wiederholen sichtbar (Brüche); Risikofarben mit Taste H
- [x] Kamera steht seitlich zur Fahrtrichtung, wenn ein Fahrzeug auf die Person zufährt (Fußgänger nachgesehen; „PKW in die Motorradseite“ nur gerechnet)
- [x] Im Ergebnis steht der härteste Kopfkontakt (Teil, Kraft, nachgiebig/starr); ins Protokoll (Editor.log) gehen je Segment Spitzenbeschleunigung, Kontaktpartner und die Schritte um die Kopfspitze
- [ ] Nur geändert, nicht nachgemessen: „PKW in die Motorradseite“ (Bein nicht mehr zwischen zwei geführten Körpern), Messerstich ohne zusätzlichen Schnitt, Alleinsturz
- [ ] Fußgänger 40 km/h: HIC 3 800–9 100 kommt jetzt vom Aufschlag des Kopfes auf den Boden (39–72 kN). Die Kontaktkraft steigt über die Bruchlast des Schädels hinaus (Plateau fehlt), und die Aufschlaggeschwindigkeit ist nicht geprüft. Axiale Femurkraft 20–44 kN. Spinnennetz: der Kopf traf in diesen Läufen die Scheibe nicht. — *17.11.: Bruchplateau des Schädels eingebaut (Kraft höchstens Bruchkraft nach Allsop); in Unity noch nicht nachgemessen.*
- [ ] Seitenaufprall: Endlage ansehen — der Insasse sackt stark zur Beifahrerseite (kein seitlicher Gurthalt mehr, weiche Anschläge)
- [x] (erledigt: Milz 5 %, 23.12.) PKW seitlich und Szenario: Milzruptur 88–99 %, Leber 100 % bei Δv 35 km/h — Organmodell rechnet jede Kontaktkraft am Bauch als örtliche Eindrückung; Grenzwert „Kontaktkraft Abdomen 2,5 kN“ gilt für den Seitenaufprall, wird aber auch frontal angewendet
- [ ] Verformbares Fahrzeug: Brustbeschleunigung 75 g (fester Verlauf 42 g) — Verlauf der Zellenverzögerung gegen Messkurve prüfen
- [x] Weiche Gelenkanschläge als Verletzung (17.11., nur offline): Gelenkwinkel aus der relativen Drehung (`JointStops.cs`); Knie seitliche Biegung (EEVC-Grenzwert 15°) und Überstreckung → **Kapsel-Band-Verletzung Knie**, Schulter über den Bewegungsumfang → **Schulterluxation** (Kurven Annahmen)
- [ ] In Unity prüfen: Vorzeichen der Kniebeugung (Protokoll „Knie rechts: Beugung …“ — Überstreckung muss bei gestrecktem Bein ≈ 0 sein), Fußgänger 40 km/h → Knieband, Seitenaufprall/Motorrad → Schulter; Größenordnung der Winkel
- [ ] Offen: ~~Hüftluxation, Sprunggelenk~~ (18.12.); Reposition als Maßnahme; Steifigkeit der Anschläge jenseits des Umfangs mit Literatur belegen — *17.12.: Ellbogen und alle übrigen Gelenke mit belegtem Umfang, passive Kurven für Hüfte/Knie/LWS (Abschnitt „Gelenke: Bewegungsumfang …“)*
- [ ] Schockraum bei kleinem Fenster: „Menü“, „Ansicht & Ton“ und Hinweistext überlappen die Maßnahmenliste; Warnung „crash_13_s: kein sichtbarer Hautort“
- [ ] Wiedergabe läuft schneller als die eingestellte Zeitlupe (×0,05 zeigte ca. 100 ms in 1,3 s)

**Stand 15.11.2026 — Gerüst und nachgiebiger Kontakt in allen Modi (in Unity nachgesehen, Stand 9148532)**

| Modus | Bewegung/Kraft | Form der Verformung |
|---|---|---|
| PKW frontal | Gerüst rechnet den Stoß (SoftCrashRun) | Gerüst |
| PKW seitlich | Federmodell (Reichert 2018) | Gerüst beider Fahrzeuge, Tiefe aus dem Federmodell (SoftDent) |
| Motorrad | Motorrad-/Stoßmodell (ISO 13232) | Gerüst des PKW, schmale Delle (Vorderrad 0,4 m) |
| Fußgänger | nachgiebige Front (pedestrianFront) | Stoßfänger und Haube am Gerüst, Tiefe = Kontaktkraft / Steifigkeit des Teils |
| Szenario | Draufsicht-Modell (TrafficSim) | Gerüst je Fahrzeug, Tiefe je Seite aus TrafficSim |

- [x] Druckflächen am Gerüst (SoftPlate, haftend, höchstens 15 m/s), festgehaltene Punkte, Dämpfung; Tests: Delle 25 cm wird erreicht, Gegenseite bleibt, Sprung der Tiefe wird nachgeholt, Kopfdelle in der Haube 6 cm
- [x] Seitenstruktur der Zelle quer weicher (`SideYield_N`, nur Querbalken der Spanten) — Frontal-Kennlinie unverändert (30/56/80 km/h: 23/60/80 cm)
- [x] Boden und Motorradteile am nachgiebigen Kontakt (waren starr). Fußgänger: Kopf auf Boden bleibt HIC ≈ 3 900 — das ist das Gewebemodell (Kopfschwarte 4,2 MN/m, Allsop 1991) bei 6–8 m/s auf Beton; ohne Bruchplateau des Schädels (offen, siehe oben)
- [x] Knopf „Fahrzeug: verformbar (Gerüst)“ in allen Modi mit Fahrzeug
- [ ] Gekoppelter Seitenaufprall zweier Gerüste (SoftSideRun) noch nicht abgeglichen: ohne Räder/Schwerkraft kippte das getroffene Fahrzeug (Drehung wird jetzt herausgenommen), danach zu elastisch (Δv 20 statt ≤ 15 km/h bei 30 km/h) und Türeindringen kaum geschwindigkeitsabhängig — Rückprall dämpfen, Reifen quer, Abgleich an FMVSS 214/IIHS-Seitentest
- [ ] Gerüst ist grob (Haube: drei Punkte quer, Stationen alle 20 cm): Kopfdellen werden breit verschmiert; feinere Haube/Türen als eigene Teilnetze
- [x] Szenario: Breite der Delle je Gegner (Überdeckung aus TrafficSim) — 17.11.
- [ ] Motorrad selbst: Gabel weiter aus der berechneten Form, nicht als Gerüst


# Annahmen im Modell (Stand 23.12.2026)

Durchsicht von Daten (`StreamingAssets/NotfallSIM/*.json`), Werkzeugen (`tools/anatomy/`) und Code nach allem, was nicht mit
einer Studie oder Messung belegt ist. Gesucht wurde nach den Kennzeichnungen „Annahme“, „angenommen“, „didaktisch“,
„schematisch“ und „geschätzt“; dazu Stellen, die ohne Kennzeichnung auf einer Setzung beruhen (z. B. die Trägheit der Segmente).

**Einfluss** — wie stark die Annahme Kräfte und Verletzungen der Unfall-Sandbox bestimmt (oberstes Ziel: realistische Physik):
**hoch** = bestimmt Messwerte oder Verletzungen direkt · **mittel** = verschiebt sie · **gering** = Randbedingung ·
**Darstellung** = nur das Aussehen.

## Kurzfazit

- Die **Form der Anatomie** ist belegt: Knochen, Organe, Muskeln, Gefäße des Rumpfes und Gehirn stammen aus BodyParts3D
  (Datenbank, CC BY-SA). Das ist aber **ein einziger erwachsener Mann**. Frauen, Kinder und andere Körperbauten entstehen durch
  Skalieren und Fett, nicht aus eigenen Daten.
- **Schematisch ergänzt** (nicht aus einer Bildgebung) sind: periphere Nerven, Extremitätengefäße, alle Bänder.
- **Gut belegt** sind Segmentmassen (de Leva 1996), Bewegungsumfänge (Soucie 2011 u. a.), passive Momente von Hüfte, Knie,
  Sprunggelenk und LWS (Silder 2007, McGill 1994), Muskelkräfte (Harbo 2012), die meisten Gewebewerte und die Bänder
  mit Kraftkriterium.
- **Seit 23.12. an Versuchen in Unity geprüft**: Hals (Pendelprüfung des Hybrid III), Schulter seitlich (Koh 2001), Kontaktkräfte
  und Gelenkkräfte des Lösers.
- Die **größten Lücken für die Physik**: Weichteile an Rumpf und Armen hängen starr am Knochen, Steifigkeit der Gelenkanschläge jenseits des
  Bewegungsumfangs (Schulter, Hüfte, Ellbogen, Lenden- und Brustwirbelsäule), die vordere Brustwand bei stumpfem Anprall und
  die Formparameter vieler Risikokurven.

## Größter Einfluss auf Kräfte — zuerst belegen

| # | Annahme | Wo | Einfluss |
|---|---|---|---|
| 1 | Weicher Gelenkanschlag jenseits des Bewegungsumfangs: Eigenfrequenz 100 rad/s, Dämpfungsgrad 0,5 — seit 23.12. **gemessen** für Knie seitlich (Kajzer 1993), Knie-Überstreckung (J Biomech Eng 2011) und -Drehung (Ahrens 2011, nur Laxität), Sprunggelenk (Funk 2002 mit Axiallast, Parenteau 1998) und Hals (Nightingale 2002/2007, abgestimmt an der Pendelprüfung des Hybrid III); weiter Annahme für Hüfte, Schulter, Ellbogen, Handgelenk, BWS/LWS, Fußdrehung | `RagdollBuilder.StopFrequency_rad_s`, `joint_ranges.json › stops` | hoch (teilweise erledigt) |
| 1a | Knochenbruch in der Physik (seit 23.12.). **Belegt**: Biegetoleranz (Kerrigan 2004), Durchbiegung des Femurs beim Bruch (Funk 2004), Biegesteifigkeit der Tibia (Kerrigan 2003, zitiert nach Asanuma 2017), Bruchkraft der LWS (Stemper 2018) und des Rückfußes (Yoganandan 2015), Steifigkeit der Wirbelkörper (Stemper 2014) und Restkraft 63 % (18 Wirbel alter Spender). **Annahme**: Weichteilrest nach dem Schaftbruch (20/10 Nm/rad, ab 60° 150/80 Nm/rad), Dämpfung, Entfestigung über 3 mm, höchstens zwei Wirbel je Gelenk, Stauchweg 16 mm als Regel (größte beobachtete Stauchung), Rückfuß 1 kN/mm mit 40 % Restkraft über 25 mm; Biegung bis zum Bruch linear | `bone_model.json` | hoch bei Sturz und Fußgänger |
| 1b | Weichteile der Beine als eigene Masse (seit 23.12.). **Belegt**: Eigenfrequenz (Wakeling 2002), Anteil am Unterschenkel (Pain & Challis 2006). **Annahme**: Anteil am Oberschenkel 80 %, Dämpfungsgrad 0,2, größter Weg 5/3 cm (am Menschen 3,2/1,8 cm gemessen), Muskeln entspannt. Rumpf und Arme: ganze Masse weiter starr am Knochen | `bone_model.json › flesh`, `RagdollBuilder` | mittel (Beine), hoch (Rumpf beim Sturz) |
| 1c | Fahrzeugfront beim Fußgänger: Stoßfänger und Haubenkante **gemessen** (Martinez 2007, mittlere Flotte um 2005, mit dem Schaum der Prüfkörper). Annahme: Entlastung 1500 N/mm, Steifigkeit nach dem letzten Messpunkt 500 N/mm; Haube und Scheibe nur am Kopftest abgeglichen | `vehicle_model.json › pedestrianFront` | hoch |
| 2 | ~~Trägheit der Segmente aus den Kollidern~~ — seit 23.12. nach de Leva 1996 (Schwerpunkt und Trägheitsradien); offen nur noch Hals (Kollider) und die Lage vorn/hinten der Rumpfschwerpunkte | `segment_inertia.json` | erledigt |
| 3 | Brustkorb: Aufbau nach Lobdell 1973, Federn und Dämpfung seit 23.12. **an Kent 2004 (≈ 1 m/s) und die Pendelstöße (5–7 m/s) angepasst**. Annahme bleibt: Verlauf außerhalb der Daten (Gurttempo > 46 mm, Stoß > 7,2 m/s), harter Anschlag 12 cm. Brustbeinplatte nur 22 mm vor der starren Thorax-Box → stumpfer Brustanprall zu steif | `ThoraxModel`, `ThoraxDriver`, `RagdollBuilder` | hoch bei stumpfem Anprall, sonst mittel |
| 4 | Gurt: 50 % der Schultergurtkraft am Brustbein (Kent 2004; Spanne 33–50 %) — belegt seit 23.12.; Gurtband 140 kN/m, Gurtlose 6 cm (Schulter) und 4 cm (Becken), Verlust im Band λ = 0,08 s/m (Form nach Hunt & Crossley 1975, Betrag Annahme), kein Kraftbegrenzer, kein Straffer | `BeltStrap` | mittel |
| 5 | Formparameter vieler Risikokurven (50-%-Wert belegt, Steilheit angenommen) und „didaktische“ Kurven (Femur, VC-Form, Kontaktkraft Thorax); Thorax-Eindrückung seit 23.12. belegt (Kent & Patrie 2005) | `injury_risk.json` | hoch |
| 6 | Kontaktsteifigkeiten. Seit 23.12. **gemessen**: Oberschenkel und Unterschenkel unter einer Kante (Asanuma 2017: Weichteile bei 2,0/1,5 kN zusammengedrückt, Femur 300, Tibia 185 N/mm), Beckenring quer 450 N/mm (Molz 1997). Femur und Tibia biegen sich seit 23.12. abends im Skelett (`bone_model.json`), nicht mehr im Kontakt. Annahme bleiben: Weg bis dahin (25/20 mm), Knochen flächig 1000 N/mm, Becken längs, Arm ganz, Restitution aller Regionen (0,25–0,5), Fahrzeuginnenraum (Lenkrad, Sitzschaum, Verkleidung) | `impact_model.json`, `vehicle_model.json` | hoch |
| 7 | Sprunggelenk dreht um den Schwerpunkt des Talus und um die Querachse des Körpers (echte Knöchelachse ~20° gedreht, kein unteres Sprunggelenk) | `build_anatomy.py`, `joint_ranges.json` | mittel |
| 8 | Wirbelsäulengelenke in der Mitte zwischen den Schwerpunkten zweier Wirbel; nur LWS (L4/L5), Th12/L1, C7/T1, C0/C1 beweglich | `build_anatomy.py`, `add_neck.py` | mittel |
| 9 | Knie seitlich ±5° (Drehung seit 23.12. 11,3° nach Ahrens 2011), Fuß Ab-/Adduktion ±10°, Ellbogen seitlich ±10°, Handgelenk Drehung ±5° | `joint_ranges.json` | mittel |
| 10 | Haltetonus: 2 % MVC im Fahrzeug, 12 % MVC im Stand für alle Gelenke (gemessen nur am Soleus), Anstiegszeit 50 ms. Passive Grundsteifigkeit der Gelenke (Rumpf 75, Hüfte 10, Knie/Fuß 7,5, Schulter 5, Ellbogen 2,5, Handgelenk 1,25 Nm/rad; Hals 78 und Kopf 20 aus der Halsprüfung), Dämpfung 0,1 s × Steifigkeit | `muscle_tone.json`, `RagdollBuilder` | mittel |
| 11 | Schultergürtel: 60 kN/m aus Kraft und Weg bei Koh 2001 (im Fall mit 9 m/s bestätigt); Annahme: Dämpfung 300 Ns/m, Anschlag 12 cm, Umkreis 12 cm, in dem das Gelenk statt des Rippenkontakts trägt | `RagdollBuilder.SoftShoulder`, `SoftContact` | mittel |
| 12 | Airbag: Gas im Sack (Stoff 66 cm flach, aufgeblasen 44 l, 2 Öffnungen mit 38 mm, 152 kPa im Prüfbehälter — Lu & Chan 2005, nicht begutachtet) — Annahme: Prüfbehälter 60 l, Gasgenerator liefert gleichmäßig 40 ms, Ausflussbeiwert 0,7, Gas 500 K, höchstens 0,13 m² Auflagefläche, Beifahrersack ganz; Hände und Unterarme berühren ihn nicht, seine Kraft zählt nicht als örtliche Belastung | `AirbagGas`, `AirbagUnit` | mittel |

## A. Anatomie — Geometrie und Aufbau

| Annahme | Belegt durch / Bemerkung | Einfluss |
|---|---|---|
| Ein Körper (BodyParts3D, Mann) für alle Patienten; Größe durch gleichmäßiges Skalieren mit Körpergröße/Modellhöhe | Proportionen von Frauen und Kindern nicht abgebildet (Kopf beim Kind zu klein, Jensen 1989 noch nicht übernommen) | mittel |
| Keine weiblichen Organe, kein weibliches Becken | BodyParts3D enthält sie nicht | mittel (Becken), Darstellung |
| Periphere Nerven und Extremitätengefäße als Röhren, Verlauf über Wegpunkte in Muskellücken geschätzt | `pathways.py`; Lage aus Querschnitten der Nachbarmuskeln, nicht aus Bildgebung | mittel (welches Gefäß eine Wunde trifft) |
| Bänder schematisch: gerade Röhren, Ansatzpunkte aus Knochenextrempunkten | `add_ligaments.py`; CFL 1,7 statt 2–3 cm, Außenband am längsten in Beugung (anatomisch in Streckung) | mittel |
| Überschneidungen aufgelöst: die weichere Struktur weicht aus (Reihenfolge der Festigkeit festgelegt) | `collide.py`; anatomisch begründet (Impressionen), Reihenfolge selbst gesetzt | gering |
| Haut neu gebaut (A-Pose, Glättung, Gewichtszonen um die Gelenke, z. B. Hand −1…+2,5 cm, Fuß −1,5…+2 cm, Hals) | `apose_skin.py`, `add_hands_feet.py`, `add_neck.py`; technisch, Ruhehaltung im Median 1,7 mm von der Rohhaut | Darstellung |
| Achsel: Haut in 40° Abspreizung als gespannte Membran über den Muskeln gelöst, Armanteil der Gewichte harmonisch gemischt | `limb_skin.py`; technisch, Form nicht gemessen. Kollider, Massen und Trägheit unverändert | Darstellung |
| Organe starr am Segment — keine Organbewegung im Körper (z. B. Leber gegen Zwerchfell) | `AnatomyPatient`, Ragdoll | mittel (Dezelerationsverletzungen fehlen) |
| Atmung als Blendshape (Brustwand 9 mm) | `build_anatomy.py` | Darstellung |

## B. Segmente, Massen, Trägheit

| Annahme | Belegt durch / Bemerkung | Einfluss |
|---|---|---|
| Segmentmassen | de Leva 1996 — **belegt** | – |
| Kopf/Hals-Teilung im Verhältnis des Hybrid III; bei Frauen gleiches Verhältnis | Hybrid III statt Messung am Menschen | gering |
| Schwerpunkt und Trägheit | de Leva 1996, Tabelle 4 — **belegt** (seit 23.12.); Tabellenlänge mit der Körpergröße skaliert | – |
| Kopf: Radien des Kopfes (de Leva, mit Hals gemessen) auf das Kopfsegment ohne Hals | Annahme | gering |
| Hals: Trägheit weiter aus dem Kollider | keine Tabellenwerte | gering |
| Rumpf: Schwerpunkthöhe nach de Leva, Lage vorn/hinten = Mitte des Hautquerschnitts; Omphalion = Hüftmitte + Länge des unteren Rumpfs | de Leva gibt nur die Höhe | gering |
| Rumpfteile von de Leva (Xiphoid, Nabel) auf unsere Segmente (Th12/L1, L4/L5) übertragen — Schwerpunkt des Abdomens liegt deshalb an dessen oberem Ende | Massenverteilung des ganzen Rumpfs stimmt | gering |
| Kollider: Kapselradius = Median des Hautabstands × 0,92, Boxen × 0,9; Hand/Fuß Fett × 0,3 | geometrisch angepasst, Faktoren gesetzt | mittel |
| Schulter ohne Schlüsselbein/Schulterblatt als eigenes Segment; der Schultergürtel gibt als Feder zwischen Oberarm und Brustkorb nach (Nr. 11) | Vereinfachung | gering |
| Hand ohne Finger, Fuß ohne Vor-/Rückfuß und Zehen (starr) | Vereinfachung | gering |
| Unterarm ohne Pro-/Supination | Vereinfachung | gering |

## C. Gelenke

| Annahme | Belegt durch / Bemerkung | Einfluss |
|---|---|---|
| Hüft- und Schulterdrehpunkt = Kugelfit des Gelenkkopfs | geometrisch, sachlich begründet | – |
| Knie-Drehpunkt auf der transepikondylären Achse | Churchill 1998 — **belegt** (seit 22.12.) | – |
| Ellbogen = Mitte Humerus-Unterende/Ulna-Oberende, Handgelenk = Mitte Radius/Ulna | geometrische Näherung, Achsen nicht aus Messung | gering |
| Sprunggelenk = Talus-Schwerpunkt, Achse quer | siehe oben Nr. 7 | mittel |
| Wirbelsäulengelenke zwischen Wirbelschwerpunkten | reale Drehzentren liegen eher im hinteren Bandscheibendrittel | mittel |
| Bewegungsumfänge | Soucie 2011, Roaas 1982, Gunal 1996, Troke 2005, Pan 2018, Zhou 2019/2020, Schwarz 2011, Lendner 2017 — **belegt**; nur Männerwerte für Ligament-Bezugslängen | – |
| BWS: Lesart der Übersicht je Richtung | `joint_ranges.json` | gering |
| HWS: Aufteilung Beugung/Streckung je zur Hälfte | Zhou 2019 gibt nur den Gesamtumfang | gering |
| HWS: Anschläge am Dummy-Hals abgestimmt (Hybrid III ist eher steifer als der Mensch); Seitneigung wie Beugung | 49 CFR 572.33, Nightingale 2002/2007; seitliche Grenzwerte (ISO/TR 9790) nicht zugänglich | mittel (Seitenaufprall) |
| Unity: seitlich nur symmetrische Grenzen, engere Seite per Feder | technisch | gering |
| Anschlagsteifigkeit jenseits des Umfangs | Knie seitlich 1283 Nm/rad (Kajzer 1993: ≈ 112 Nm bei 10°), Sprunggelenk Inversion 56 / Eversion 171 Nm/rad (Funk 2002, dynamisch ohne Axiallast), Dorsal-/Plantarflexion 61 / 135 Nm/rad (Parenteau 1998), mit 2 kN Axiallast Inversion 226 / Eversion 297 Nm/rad (Funk 2002), Knie-Überstreckung 190 Nm/rad (108 Nm bei 33,6°) — **belegt**; übrige Gelenke Annahme (Nr. 1) | **hoch** für die übrigen |
| Knie: Anschlag beginnt am Rand des Modell-Umfangs (seitlich ±5°, Überstreckung 1°) mit 0 Nm; Varus wie Valgus; Drehsteifigkeit jenseits 11,3° = Sekante der Laxitätskurve (eher zu weich, Versagensdaten fehlen) | Annahme (Kajzers Momentberechnung zudem angezweifelt, Muskelspannung bis +40 %) | mittel |
| Sprunggelenk: zwischen 0 und 2 kN Axiallast linear interpoliert, darüber konstant (nur zwei Stufen gemessen); Moment am Rand der Dorsal-/Plantarflexion 0 Nm; Fußdrehung folgt der Inversionsseite | Annahme | mittel |
| Keine passiven Kurven für Schulter, Ellbogen, Handgelenk, BWS, Hals (nur Grundsteifigkeit und Anschlag) | Bishop 1994 (Hals) noch nicht erschlossen | mittel |
| Hüftstreckmoment isometrisch aus isokinetischen Werten umgerechnet (214/159 Nm) | Harbo 2012 + Verhältnis der Hüftbeugung | mittel (Landung) |
| Oberes Halsgelenk mit demselben Streckmoment wie das untere | de Bruijn 2016 (nur −3 %) | gering |
| Grundtonus 2 % MVC, Anstieg 50 ms; Stand 12 % MVC für alle Gelenke | Kempter 2023 (< 1 %), Soleus-Messung 2012 | mittel |
| Muskeln bremsen nicht über isometrisch hinaus (exzentrisch) | Beltman 2004 | gering |

## D. Bänder

| Annahme | Belegt durch / Bemerkung | Einfluss |
|---|---|---|
| Bruchlast und Steifigkeit VKB, Innen-/Außenband, ATFL, CFL | je eigene Studie — **belegt** | – |
| HKB: Bruchlast = Summe der Bündel, Steifigkeit aus anderer Studie, Streuung 0,25 angenommen | Race & Amis 1994, Levy 2021 | mittel |
| Innenband: Zuordnung der Steifigkeit 63 N/mm nach der Reihenfolge im Abstract | Wijdicks 2010 | mittel |
| CFL von alten Spendern (79,8 J.) | Michels 2022 | mittel |
| Deltaband: 714 N nur aus Sekundärquelle; Deltaband und Lig. iliofemorale ohne Kraftkriterium | Attarian 1985 | gering |
| Bezugslänge = größte Länge im normalen Bewegungsumfang (dort gerade gespannt) | `ligament_geometry.py` | **hoch** für die Bandkraft |
| Bewegungsraum als Ellipsoid aus Beugung, Seitwärtsbewegung, Drehung | `ligament_geometry.py` | mittel |
| Kennlinie mit Fußbereich ε_l = 0,03 | Blankevoort & Huiskes 1991 — belegt (Modellwert) | – |
| Scherkraft-Anteile der Kreuzbänder 86/95 % | Butler 1980 — belegt; gilt bei kleiner Schublade | – |
| Bänder wirken nicht auf die Bewegung zurück (nur gemessen) | Vereinfachung | **hoch** |
| Alter und Dehnrate nicht berücksichtigt | Woo 1991 zeigt starken Altersabfall | mittel |
| Rückfallwert „Band“ = VKB-Werte für Bänder ohne Eintrag | derzeit kein Band betroffen | – |

## E. Gewebe (`tissues.json`)

| Gewebe | Stand |
|---|---|
| Haut, Kortikalis, Spongiosa, Rippenknorpel, Leber, Milz, Gehirn, Zwerchfell, Aorta, Bänder | menschlich, belegt |
| Niere | menschlich, nur Poster (graue Literatur) |
| Skelettmuskel | **vom Zwerchfell übertragen** — keine frei zugänglichen Werte für Extremitätenmuskeln |
| Magen-Darm | am Colon gemessen, auf Ösophagus/Magen/Dünndarm übertragen |
| Venen | an Brückenvenen gemessen, auf große Körpervenen übertragen |
| Kehlkopf, Trachea | vom Rippenknorpel übertragen |
| Lunge | **Schwein** |
| Nerv | ohne Reißspannung |
| Herzmuskel, Rückenmark, Pankreas/Nebenniere/Prostata, Blase/Harnleiter/Gallenblase, Auge | **keine Daten** |
| Organkompression: alle Organe im Lastpfad gleichmäßig gestaucht | Annahme (`organ_model.json`) — Einfluss mittel |

## F. Weichteile, Fett, Haut

| Annahme | Belegt durch / Bemerkung | Einfluss |
|---|---|---|
| Fettdicke je Region und BMI | Gibney 2010, Inaba 2012, Bozeman 2012 — belegt; Bezugsdicke bei BMI 24 und Oberschenkel „≈ 60 %“ angenommen | mittel (Kontakt) |
| Streuung der Brustwanddicke bei gleichem BMI | aus Inaba 2012 abgeleitet | gering |
| Viszerales Fett wölbt den Bauch nach vorn (Verteilung) | Darstellung | Darstellung |
| Fett im Kontakt: Modul für die Dehnrate beim Auftreffen, höchstens 70 % gestaucht | Modul gemessen (Seifert 2022, Schwein), Grenze Annahme | mittel |
| Reibung wächst mit der Scherung der Weichteile: 30 kN/m quer | aus G ≈ 50–100 kPa, 100 cm², 3 cm abgeschätzt | mittel (Beine, Hände) |
| Körperteil auf Körperteil: beide Gewebe in Reihe | Vereinfachung | mittel |
| Nur ein Kontaktpunkt je Paar (Resultierende): keine Verteilung der Last auf der Fläche | technisch (Grenze des Lösers) | gering |
| Hüfte beim Knieanprall nur ab 60° Beugung gewertet; NIC nur, wenn der Rumpf nach vorn beschleunigt wird (Heckanprall) | Geltungsbereich der Versuche (Rupp 2002/2003, Boström 1996) | gering |
| Hände/Füße 30 % Fett, Kopf ohne Fett, höchstens 3 mm Abnahme | Darstellung | Darstellung |
| Fettsteifigkeit bei niedrigen Dehnraten | offen (Roadmap) | mittel |

## G. Wunden, Frakturen, Darstellung

Fast alles hier ist **Darstellung** bzw. Wundgeometrie; die Reißschwellen selbst sind belegt (Sharkey 2012, Gadd 1970, Bolliger 2020).

- Platzwunde: Schwelle der Kopfschwarte (Schwein) auf das Schienbein übertragen; Kantenschwelle 1800 N für stumpfe Kanten; Länge 3 cm, wächst mit √(F/Schwelle), höchstens 8 cm; klafft halb so weit wie ein Schnitt; Kante bis 15 cm²; Knochen ≤ 12 mm unter der Haut
- Schnitt klafft 15 % der Länge (≤ 1,2 cm je Seite); entlang der Spaltlinie 40 % so weit wie quer; Spaltlinie = Faserrichtung des Muskels darunter; Klingenstellung unbekannt
- Muskelretraktion 5 % der Faszikellänge (Faszikel = halbe Muskellänge, ≤ 15 cm); Faserrichtung = Hauptachse des Muskelnetzes
- Schnitttiefe 0,3 mm je N über der Schwelle; Gefäßtiefen Unterarm 5 mm, A. femoralis 2,5 cm (wo kein Anatomiemodell genutzt wird); Trefferwahrscheinlichkeiten 50 %
- OP-Zugänge: Tiefe Brustwand +3 mm, Bauchwand +2 mm, Haken 4 cm
- Blutung aus durchtrenntem Gefäß ≈ Ruhedurchfluss (Durchflüsse belegt, die Gleichsetzung angenommen); Jugularis je Seite die Hälfte
- Schürfung ab 1 m/s Gleiten; Frakturfehlstellung (Winkel, Verkürzung, 0,5 s Entwicklung); Galeaschwellung; Blut: Kontaktwinkel, Trocknung 15 min, Fließgrenze 5°; Marmorierung/Zyanose-Schwellen; Hämatom-Anstieg Halbwert 45 min
- Wundort-Linien: Axillarlinien 62°/90°/118°, Bauchwand 12 cm vor dem Wirbelkörper

**Darstellung vom 23.12.2026** — belegt sind die optischen Kennwerte des Bluts (Prahl, Bosschaart 2014, Saiko 2025), die Fleckgröße von Tropfen (Laan 2014) und der Trend der Zacken (Hulse-Smith 2005). Gesetzt sind:

- Wundrand: gezackt bis 2,6 mm (offene Fraktur 3,4 mm); 3–9 Gewebebrücken; Klaffen 0,55–0,60 des Schnittwerts; gezeigte Stichtiefe 4,5 cm; Hautwunde der offenen Fraktur 2,6 cm breit; Blutspiegel 10 % (Platzwunde), 58 % (Fraktur), 62 % (Stich) der Tiefe
- Beule am Kopf höchstens 12 mm hoch, Rest breiter
- Stumpf: Muskeln −9…+4 mm um die Schnittebene, Knochen ragt 16/9 mm vor (Tibia/Fibula), Kortikalis 4,8/2,6 mm, Gefäß- und Nervenstümpfe 11/16 mm. Querschnitt, Muskeln und Gefäße selbst stammen aus dem Anatomiemodell
- Spritzer: Tropfenradius 0,6–2,2 mm, Geschwindigkeit 45–100 % des Bernoulli-Werts, Streuung ±6°, Faktor der Zackenzahl 0,55, keine Zacken unter We 120; Gerinnung 2–10 min; Sättigung der Lache 0,72 (arteriell), 0,5 (venös); Rinnsal 2,5–7 mm breit und höchstens 0,7 mm hoch (≈ 40° Kontaktwinkel); eingetrocknetes Blut streut stärker im Roten (Faktoren gesetzt)
- OP-Zugang: gezeigte Höhle 7 cm (Bauch) und 9 cm (Brust), Brustkorb 3 cm je Seite gespreizt, Herz in der Systole 6 % kleiner
- Augen: Pupille 3,2 mm, einseitig 6,8, stecknadelkopfgroß 1,9, Kreislaufstillstand 6,5 mm (innerhalb 60 s); Lidspalte nach GCS; Iris 11,7 mm; Haar 8–21 mm
- Beckengurt 14 cm hoch auf Trochanterhöhe, Tourniquet 38 mm, Verband blutet im Umkreis von 26 mm durch
- Farben von Fett, Faszie, Muskel, Knochen und Organen, Hautglanz, Lichtstärken: nach Augenmaß
- Fahrzeug: Form von Radläufen, Felgen, Fugen, Lampen; Bodenhöhe 27 cm; Befestigungspunkte des gezeichneten Gurts (Umlenker 64 cm über, 30 cm hinter der Hüfte)

## H. Allgemein (außerhalb der Anatomie, kurz)

| Bereich | Umfang | Wichtigste Annahmen |
|---|---|---|
| Verletzungsrisiko (`injury_risk.json`) | 32 Messgrößen mit Annahmen | Formparameter, didaktische Kurven, Anteile (`share`) und Schweregrade je Verletzung; „ein starres Ragdoll misst keine Dummy-Werte“ |
| Fahrzeuge (`vehicle_model.json`, Gerüst) | 17 | Innenraumsteifigkeiten, Fußraum 150 kN/m auf 25 mm (2 cm Abstand zum Fuß; Schuhe, daher keine Zeichen am Fuß), Motorradtank 120 kN/m auf 10 cm, vorn um 35° geneigt, Haube 8 cm bis Motorblock, einzelne Fließkräfte des Gerüsts (nur die Summe ist kalibriert), Heckpuls als Halbsinus, Kopfstütze 6 cm, Auffahrer 2·Δv, Helm nur als Faktor 0,6 |
| Gegenstände (`objects.json`) | 9 | Wurf- und Schlaggeschwindigkeiten, wirksame Massen |
| Mechanismen (`mechanisms.json`) | 10 | Verletzungswahrscheinlichkeiten der Zufallsfälle, Faktor präklinischer Blutverlust |
| Verletzungen (`injuries.json`) | 36 Hinweise in Verletzungen | Blutungskinetik (`baseRate`, `maxTotalLoss`) geschätzt; 128 Zeitziele der Bewertung „didaktisch“ |
| Maßnahmen (`interventions.json`) | 24 | Dauer/Versuche, Wirkfaktoren (z. B. Schienung 0,7, Kompression Hals 30 %), INR-Formel |
| Physiologie (`MockPhysiologyEngine`) | 15 Stellen | Tamponade-Druckkurve, Pleura kubisch, Auskühlung, Gerinnungswirkung, Kalzium je Gramm, Intubationsdauer, Herzhöhe 0,72·H |
| Kinder/Ältere (`body_variants.json`) | 2 | Thoraxfaktoren Kind, Alarmgrenzen, Blutfluss ∝ Blutvolumen |

## Nächste Schritte (Vorschlag)

1. ~~Trägheit der Segmente nach de Leva~~ — erledigt 23.12.
2. **Anschlagsteifigkeit**: Knie (seitlich, Überstreckung, Drehung), Sprunggelenk (mit Axiallast) und Hals erledigt 23.12.; offen Ellbogen, Schulter,
   Hüfte, BWS/LWS — oder die Bänder als Kräfte wirken lassen und den Anschlag entschärfen.
   ~~Nachgeben längs und Knochen, die nach dem Bruch weiter tragen~~ — erledigt 23.12. ~~Weichteile als eigene, federnd angehängte Masse~~ — für die Beine erledigt 23.12., offen Rumpf und Arme (Nr. 1b).
3. **Brustkorb**: Kennlinie, Gurtanteil und Risikokurve erledigt 23.12.; offen vordere Brustwand als eigener Kollider (stumpfer Anprall) und Kroell 1974 bei hoher Geschwindigkeit.
4. **Risikokurven** mit Originalparametern (NCAP 2008 Anhang C, Eppinger 1999).
5. Sprunggelenkachse nach Inman (durch die Malleolenspitzen) und Drehzentren der Wirbelsäule aus Bildgebungsstudien.
6. Gewebe ohne Daten: Herzmuskel (Sommer 2015), Rückenmark (Bilston 1996), Extremitätenmuskel, menschliche Lunge.

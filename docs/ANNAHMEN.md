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
- Die **größten Lücken für die Physik**: Steifigkeit der Gelenkanschläge jenseits des
  Bewegungsumfangs (Schulter, Hüfte, Ellbogen, Wirbelsäule), die Ratenabhängigkeit des Brustkorbs, Lage einiger Drehpunkte (Sprunggelenk, Wirbelsäule) und die Formparameter
  vieler Risikokurven.

## Größter Einfluss auf Kräfte — zuerst belegen

| # | Annahme | Wo | Einfluss |
|---|---|---|---|
| 1 | Weicher Gelenkanschlag jenseits des Bewegungsumfangs: Eigenfrequenz 100 rad/s, Dämpfungsgrad 0,5 — seit 23.12. **gemessen** für Knie seitlich (Kajzer 1993), Knie-Überstreckung (J Biomech Eng 2011) und -Drehung (Ahrens 2011, nur Laxität) und Sprunggelenk (Funk 2002 mit Axiallast, Parenteau 1998); weiter Annahme für Hüfte, Schulter, Ellbogen, Handgelenk, Wirbelsäule, Fußdrehung | `RagdollBuilder.StopFrequency_rad_s`, `joint_ranges.json › stops` | hoch (teilweise erledigt) |
| 2 | ~~Trägheit der Segmente aus den Kollidern~~ — seit 23.12. nach de Leva 1996 (Schwerpunkt und Trägheitsradien); offen nur noch Hals (Kollider) und die Lage vorn/hinten der Rumpfschwerpunkte | `segment_inertia.json` | erledigt |
| 3 | ~~Brustkorb als Feder 26 kN/m, Dämpfung 520 Ns/m („Größenordnung, nicht validiert“)~~ — seit 23.12. Lobdell 1973 mit Originalparametern (zweite Feder ab 31,8 mm, Dämpfung je Richtung, Maxwell-Glied); nachgerechnet 64 mm / 4,97 kN im Hybrid-III-Pendelversuch. Offen: zweite Feder parallel gelesen, harter Anschlag 9 cm, Weichteilfeder vor dem Brustbein über den Kontakt | `ThoraxModel`, `ThoraxDriver` | mittel (weitgehend erledigt) |
| 4 | ~~20 % der Schultergurtkraft am Brustbein~~ — seit 23.12. 50 % aus Kent 2004 (Gurt braucht am selben Brustkorb die doppelte Kraft des Stempels für 4,6 cm); Spanne 33–50 % (Kent 2003). Offen: Lobdells Versteifung ab 31,8 mm passt nicht zu Kents langsamerer Gurtbelastung (Modell dort eher zu steif) | `ThoraxModel.BeltSternumShare` | mittel |
| 5 | Formparameter vieler Risikokurven (50-%-Wert belegt, Steilheit angenommen) und „didaktische“ Kurven (Thoraxdeflexion x50 55 mm, Femur, VC-Form) | `injury_risk.json` | hoch |
| 6 | Kontaktsteifigkeiten: Restitution aller Körperregionen, Weichteile über Becken/Femur/Schienbein, Fahrzeuginnenraum (Lenkrad, Sitzschaum, Verkleidung) | `impact_model.json`, `vehicle_model.json` | hoch |
| 7 | Sprunggelenk dreht um den Schwerpunkt des Talus und um die Querachse des Körpers (echte Knöchelachse ~20° gedreht, kein unteres Sprunggelenk) | `build_anatomy.py`, `joint_ranges.json` | mittel |
| 8 | Wirbelsäulengelenke in der Mitte zwischen den Schwerpunkten zweier Wirbel; nur LWS (L4/L5), Th12/L1, C7/T1, C0/C1 beweglich | `build_anatomy.py`, `add_neck.py` | mittel |
| 9 | Knie seitlich ±5° (Drehung seit 23.12. 11,3° nach Ahrens 2011), Fuß Ab-/Adduktion ±10°, Ellbogen seitlich ±10°, Handgelenk Drehung ±5° | `joint_ranges.json` | mittel |
| 10 | Haltetonus: 2 % MVC im Fahrzeug, 12 % MVC im Stand für alle Gelenke (gemessen nur am Soleus), Anstiegszeit 50 ms | `muscle_tone.json` | mittel |

## A. Anatomie — Geometrie und Aufbau

| Annahme | Belegt durch / Bemerkung | Einfluss |
|---|---|---|
| Ein Körper (BodyParts3D, Mann) für alle Patienten; Größe durch gleichmäßiges Skalieren mit Körpergröße/Modellhöhe | Proportionen von Frauen und Kindern nicht abgebildet (Kopf beim Kind zu klein, Jensen 1989 noch nicht übernommen) | mittel |
| Keine weiblichen Organe, kein weibliches Becken | BodyParts3D enthält sie nicht | mittel (Becken), Darstellung |
| Periphere Nerven und Extremitätengefäße als Röhren, Verlauf über Wegpunkte in Muskellücken geschätzt | `pathways.py`; Lage aus Querschnitten der Nachbarmuskeln, nicht aus Bildgebung | mittel (welches Gefäß eine Wunde trifft) |
| Bänder schematisch: gerade Röhren, Ansatzpunkte aus Knochenextrempunkten | `add_ligaments.py`; CFL 1,7 statt 2–3 cm, Außenband am längsten in Beugung (anatomisch in Streckung) | mittel |
| Überschneidungen aufgelöst: die weichere Struktur weicht aus (Reihenfolge der Festigkeit festgelegt) | `collide.py`; anatomisch begründet (Impressionen), Reihenfolge selbst gesetzt | gering |
| Haut neu gebaut (A-Pose, Glättung, Gewichtszonen um die Gelenke, z. B. Hand −1…+2,5 cm, Fuß −1,5…+2 cm, Hals) | `apose_skin.py`, `add_hands_feet.py`, `add_neck.py`; technisch, Ruhehaltung im Median 1,7 mm von der Rohhaut | Darstellung |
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
| Schulter ohne Schlüsselbein/Schulterblatt als eigenes Segment (Schultergürtel starr am Thorax) | Vereinfachung | mittel |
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
| Unity: seitlich nur symmetrische Grenzen, engere Seite per Feder | technisch | gering |
| Anschlagsteifigkeit jenseits des Umfangs | Knie seitlich 1283 Nm/rad (Kajzer 1993: ≈ 112 Nm bei 10°), Sprunggelenk Inversion 56 / Eversion 171 Nm/rad (Funk 2002, dynamisch ohne Axiallast), Dorsal-/Plantarflexion 61 / 135 Nm/rad (Parenteau 1998), mit 2 kN Axiallast Inversion 226 / Eversion 297 Nm/rad (Funk 2002), Knie-Überstreckung 190 Nm/rad (108 Nm bei 33,6°) — **belegt**; übrige Gelenke Annahme (Nr. 1) | **hoch** für die übrigen |
| Knie: Anschlag beginnt am Rand des Modell-Umfangs (seitlich ±5°, Überstreckung 1°) mit 0 Nm; Varus wie Valgus; Drehsteifigkeit jenseits 11,3° = Sekante der Laxitätskurve (eher zu weich, Versagensdaten fehlen) | Annahme (Kajzers Momentberechnung zudem angezweifelt, Muskelspannung bis +40 %) | mittel |
| Sprunggelenk: zwischen 0 und 2 kN Axiallast linear interpoliert, darüber konstant (nur zwei Stufen gemessen); Moment am Rand der Dorsal-/Plantarflexion 0 Nm; Fußdrehung folgt der Inversionsseite | Annahme | mittel |
| Keine passiven Kurven für Schulter, Ellbogen, Handgelenk, BWS, Hals (nur Anschlag) | Bishop 1994 (Hals) noch nicht erschlossen | mittel |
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

## H. Allgemein (außerhalb der Anatomie, kurz)

| Bereich | Umfang | Wichtigste Annahmen |
|---|---|---|
| Verletzungsrisiko (`injury_risk.json`) | 32 Messgrößen mit Annahmen | Formparameter, didaktische Kurven, Anteile (`share`) und Schweregrade je Verletzung; „ein starres Ragdoll misst keine Dummy-Werte“ |
| Fahrzeuge (`vehicle_model.json`, Gerüst) | 15 | Innenraumsteifigkeiten, Fußgängerfront (Schaum 7 cm, 8 cm bis Motorblock), einzelne Fließkräfte des Gerüsts (nur die Summe ist kalibriert), Heckpuls als Halbsinus, Kopfstütze 6 cm, Auffahrer 2·Δv |
| Gegenstände (`objects.json`) | 9 | Wurf- und Schlaggeschwindigkeiten, wirksame Massen |
| Mechanismen (`mechanisms.json`) | 10 | Verletzungswahrscheinlichkeiten der Zufallsfälle, Faktor präklinischer Blutverlust |
| Verletzungen (`injuries.json`) | 36 Hinweise in Verletzungen | Blutungskinetik (`baseRate`, `maxTotalLoss`) geschätzt; 128 Zeitziele der Bewertung „didaktisch“ |
| Maßnahmen (`interventions.json`) | 24 | Dauer/Versuche, Wirkfaktoren (z. B. Schienung 0,7, Kompression Hals 30 %), INR-Formel |
| Physiologie (`MockPhysiologyEngine`) | 15 Stellen | Tamponade-Druckkurve, Pleura kubisch, Auskühlung, Gerinnungswirkung, Kalzium je Gramm, Intubationsdauer, Herzhöhe 0,72·H |
| Kinder/Ältere (`body_variants.json`) | 2 | Thoraxfaktoren Kind, Alarmgrenzen, Blutfluss ∝ Blutvolumen |

## Nächste Schritte (Vorschlag)

1. ~~Trägheit der Segmente nach de Leva~~ — erledigt 23.12.
2. **Anschlagsteifigkeit**: Knie (seitlich, Überstreckung, Drehung) und Sprunggelenk (mit Axiallast) erledigt 23.12.; offen Ellbogen, Schulter, Hüfte,
   Wirbelsäule — oder die Bänder als Kräfte wirken lassen und den Anschlag entschärfen.
3. ~~**Brustkorb**: Lobdell 1973 übernehmen~~ — erledigt 23.12., Gurtanteil (Nr. 4) ebenfalls; offen ratenabhängige Kennlinie (Kent 2003) und Kroell 1974 bei hoher Geschwindigkeit.
4. **Risikokurven** mit Originalparametern (Laituri 2005, NCAP 2008 Anhang C, Eppinger 1999).
5. Sprunggelenkachse nach Inman (durch die Malleolenspitzen) und Drehzentren der Wirbelsäule aus Bildgebungsstudien.
6. Gewebe ohne Daten: Herzmuskel (Sommer 2015), Rückenmark (Bilston 1996), Extremitätenmuskel, menschliche Lunge.

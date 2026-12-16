# WIP: Körperformen nach Geschlecht und Alter (verworfen am 16.12.2026)

Erster Versuch, das Anatomiemodell (BodyParts3D, erwachsener Mann) mit MakeHuman-Proportionen zu Frau, Kind und
älterem Menschen zu verformen. Ergebnis (`koerperformen.png`) sieht nicht nach Menschen aus — aus dem Spiel genommen,
nichts davon wird kompiliert oder geladen (Ordner liegt außerhalb von `Assets/`).

Inhalt:
- `body_shapes.py` — misst am MakeHuman-Netz je Segment Länge und Querschnittsprofil (Station × Sektor)
- `body_shapes.json` — erzeugte Daten (MakeHuman, CC0)
- `BodyShape.cs` — Verformung zur Laufzeit (Segmentachsen, Profilverhältnisse, Glättung der Hautverschiebung)
- `preview_shapes.py`, `koerperformen.png` — Vorschau
- `einbindung.patch` — die zurückgenommenen Änderungen an AnatomyBuilder, AnatomyPatient, CrashSandbox und Tests

Warum es nicht funktioniert hat (Einschätzung):
- Verhältnisse von Radien je Sektor übertragen keine Form: Gesicht, Brust, Hände bleiben die des Mannes und werden nur
  aufgeblasen/geschrumpft; Kinder sehen wie verkleinerte Erwachsene mit großem Kopf aus.
- Die beiden Netze haben keine Punkt-zu-Punkt-Zuordnung; Haltung (MakeHuman A-Pose) und Gelenke passen nur grob.

Besserer Weg für einen zweiten Anlauf: die MakeHuman-Haut selbst als Hautnetz verwenden (passendes Netz je
Geschlecht/Alter, echte Gesichter und Proportionen) und nur die innere Anatomie (Knochen, Organe) per Landmarken-
Registrierung (Gelenke, Wirbel, Thoraxkontur) in diese Haut einpassen.

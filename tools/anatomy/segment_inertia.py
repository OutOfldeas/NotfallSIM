#!/usr/bin/env python3
"""Schwerpunkt und Hauptträgheitsmomente der Ragdoll-Segmente nach de Leva (1996) → StreamingAssets/NotfallSIM/segment_inertia.json.

Bisher rechnete Unity Schwerpunkt und Trägheit aus den Kollidern (gleichmäßige Dichte in Kapseln und Boxen). Jetzt aus
de Leva 1996, Tabelle 4 (Zatsiorsky-Seluyanov, Gammastrahl-Scan junger Erwachsener, auf Gelenkzentren bezogen):
  - Trägheitsradius in % der Segmentlänge um drei Achsen; Länge = Tabellenlänge × Modellhöhe / Bezugsgröße
    (Männer 1741 mm, Frauen 1735 mm). I = m · r², m = Segmentmasse (ebenfalls de Leva, schon in body.bin).
  - Achsen: „transversal“ = Querachse (rechts–links, Beugeachse), „longitudinal“ = Längsachse des Segments, „sagittal“ =
    die dritte Achse in der Sagittalebene. Zuordnung aus den Zahlen geprüft: Kopf r_trv > r_sag (Kopf tiefer als breit),
    Becken r_sag > r_trv (breiter als tief), Hand r_sag > r_trv (breiter als dick).
  - Schwerpunkt in % der Länge vom ersten Endpunkt:
      Gliedmaßen auf der Linie der Gelenke im Modell (Oberarm Schulter→Ellbogen, Unterarm Ellbogen→Handgelenk,
      Oberschenkel Hüfte→Knie, Unterschenkel Knie→Sprunggelenk (statt Außenknöchel), Fuß Ferse→Zehenspitze),
      Hand Handgelenk→Mittelhand III: Richtung zur Fingerspitze, Länge aus der Tabelle (skaliert),
      Kopf Scheitel→Mitte der Kieferwinkel (Gonion) im Modell,
      Rumpf: Höhe aus Suprasternale (Oberkante Manubrium), Xiphoid (Unterkante Schwertfortsatz) und Hüftmitte
      (Omphalion = Hüftmitte + Länge des unteren Rumpfs, skaliert); Lage vorn/hinten und seitlich = Mitte des
      Hautquerschnitts des Rumpfs in dieser Höhe (Annahme: de Leva gibt nur die Höhe).
  - Zuordnung wie bei den Massen: Becken = unterer Rumpf (LPT), Abdomen = mittlerer (MPT), Thorax = oberer (UPT).
    Kopf: de-Leva-Radien des Kopfes auf das Kopfsegment ohne Hals (Annahme); **Hals ohne Eintrag** — dort bleibt die
    Trägheit aus dem Kollider (keine Tabellenwerte).

Aufruf: python3 tools/anatomy/segment_inertia.py [--check]
"""
import argparse, json, os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import anatomy_io as aio            # noqa: E402

ROOT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'StreamingAssets', 'NotfallSIM')
BIN = os.path.join(ROOT, 'anatomy', 'body.bin')
OUT = os.path.join(ROOT, 'segment_inertia.json')

STATURE = {'male': 1741.0, 'female': 1735.0}   # mm, Bezugsgruppen de Leva 1996
# de Leva 1996, Tabelle 4: Länge (mm), Schwerpunkt (% vom ersten Endpunkt), r_sag, r_trv, r_lon (% der Länge)
DELEVA = {
    'head':     {'endpoints': 'VERT–MIDG', 'male': (203.3, 59.76, 36.2, 37.6, 31.2), 'female': (200.2, 58.94, 33.0, 35.9, 31.8)},
    'upperTrunk':  {'endpoints': 'SUPR–XYPH', 'male': (170.7, 29.99, 71.6, 45.4, 65.9), 'female': (142.5, 20.77, 74.6, 50.2, 71.8)},
    'middleTrunk': {'endpoints': 'XYPH–OMPH', 'male': (215.5, 45.02, 48.2, 38.3, 46.8), 'female': (205.3, 45.12, 43.3, 35.4, 41.5)},
    'lowerTrunk':  {'endpoints': 'OMPH–MIDH', 'male': (145.7, 61.15, 61.5, 55.1, 58.7), 'female': (181.5, 49.20, 43.3, 40.2, 44.4)},
    'upperArm': {'endpoints': 'SJC–EJC', 'male': (281.7, 57.72, 28.5, 26.9, 15.8), 'female': (275.1, 57.54, 27.8, 26.0, 14.8)},
    'forearm':  {'endpoints': 'EJC–WJC', 'male': (268.9, 45.74, 27.6, 26.5, 12.1), 'female': (264.3, 45.59, 26.1, 25.7, 9.4)},
    'hand':     {'endpoints': 'WJC–MET3', 'male': (86.2, 79.00, 62.8, 51.3, 40.1), 'female': (78.0, 74.74, 53.1, 45.4, 33.5)},
    'thigh':    {'endpoints': 'HJC–KJC', 'male': (422.2, 40.95, 32.9, 32.9, 14.9), 'female': (368.5, 36.12, 36.9, 36.4, 16.2)},
    'shank':    {'endpoints': 'KJC–LMAL', 'male': (434.0, 44.59, 25.5, 24.9, 10.3), 'female': (432.3, 44.16, 27.1, 26.7, 9.3)},
    'foot':     {'endpoints': 'HEEL–TTIP', 'male': (258.1, 44.15, 25.7, 24.5, 12.4), 'female': (228.3, 40.14, 29.9, 27.9, 13.9)},
}
SEGMENT_ROW = {'Becken': 'lowerTrunk', 'Abdomen': 'middleTrunk', 'Thorax': 'upperTrunk', 'Kopf': 'head'}
for side in ('rechts', 'links'):
    SEGMENT_ROW.update({f'Oberarm {side}': 'upperArm', f'Unterarm {side}': 'forearm', f'Hand {side}': 'hand',
                        f'Oberschenkel {side}': 'thigh', f'Unterschenkel {side}': 'shank', f'Fuß {side}': 'foot'})


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def frame(long_axis):
    """Achsen (transversal, longitudinal, sagittal): transversal = Modell-x senkrecht zur Längsachse."""
    lon = unit(long_axis)
    trv = np.array([1.0, 0, 0]) - lon[0] * lon
    trv = unit(trv)
    sag = np.cross(trv, lon)   # rechtshändig: x × y = z (vorn) für eine senkrechte Längsachse
    return trv, lon, sag


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--check', action='store_true')
    args = ap.parse_args()
    h, ms = aio.load(BIN)
    H = h['modelHeight']
    J = {j['name']: np.array(j['pos']) for j in h['joints']}
    seg = {s['name']: s for s in h['segments']}
    seg_index = {s['name']: i for i, s in enumerate(h['segments'])}
    M = {m['info']['name']: m for m in ms}
    skin = ms[0]
    trunk_ids = {seg_index[n] for n in ('Becken', 'Abdomen', 'Thorax')}
    dom = skin['bones'][:, 0] if skin.get('bones') is not None else None
    trunk_skin = skin['pos'][np.isin(dom, list(trunk_ids))] if dom is not None else skin['pos']

    supr = M['manubrium']['pos'][:, 1].max()
    xyph = M['xiphoid process']['pos'][:, 1].min()
    midh = J['Hüftmitte']
    mand = M['mandible']['pos']
    gon = {}
    for sgn, key in ((1, 'r'), (-1, 'l')):    # Kieferwinkel: hinterster, unterster Punkt je Seite
        side = mand[sgn * mand[:, 0] > 0.02]
        score = -side[:, 2] - side[:, 1]
        gon[key] = side[np.argmax(score)]
    midg = (gon['r'] + gon['l']) / 2
    vert = J['Scheitel']

    def trunk_center(y):
        band = trunk_skin[np.abs(trunk_skin[:, 1] - y) < 0.01]
        return np.array([(band[:, 0].min() + band[:, 0].max()) / 2, y, (band[:, 2].min() + band[:, 2].max()) / 2])

    out = []
    for name, row in SEGMENT_ROW.items():
        s = seg[name]
        joint, end = np.array(s['joint']), np.array(s['end'])
        entry = {'segment': name, 'deLeva': row, 'endpoints': DELEVA[row]['endpoints']}
        for sex in ('male', 'female'):
            L_mm, cm, r_sag, r_trv, r_lon = DELEVA[row][sex]
            L = L_mm / 1000 * H / (STATURE[sex] / 1000)          # Modellmeter
            if row in ('upperArm', 'forearm', 'thigh', 'shank'):
                a, b = joint, end
                com, lon = a + cm / 100 * (b - a), b - a
            elif row == 'hand':
                d = unit(end - joint)
                com, lon = joint + cm / 100 * L * d, d
            elif row == 'foot':
                side = name.split()[-1]
                a, b = J[f'Ferse {side}'], J[f'Zehe {side}']
                com, lon = a + cm / 100 * (b - a), b - a
            elif row == 'head':
                d = unit(midg - vert)
                com, lon = vert + cm / 100 * L * d, -d
            else:
                L_low = DELEVA['lowerTrunk'][sex][0] / 1000 * H / (STATURE[sex] / 1000)
                omph = midh[1] + L_low
                top = {'upperTrunk': supr, 'middleTrunk': xyph, 'lowerTrunk': omph}[row]
                bot = {'upperTrunk': xyph, 'middleTrunk': omph, 'lowerTrunk': midh[1]}[row]
                y = top - cm / 100 * (top - bot)
                com, lon = trunk_center(y), np.array([0, 1.0, 0])
                # Radien auf die Tabellenlänge bezogen (L oben), nicht auf den Abstand der Landmarken im Modell
            trv, lo, sag = frame(lon)
            entry[sex] = {
                'com': [round(float(x), 5) for x in com],
                'radiusTransverse': round(r_trv / 100 * L, 5), 'radiusLongitudinal': round(r_lon / 100 * L, 5),
                'radiusSagittal': round(r_sag / 100 * L, 5),
            }
        entry['axisLongitudinal'] = [round(float(x), 5) for x in lo]
        entry['axisTransverse'] = [round(float(x), 5) for x in trv]
        out.append(entry)
        if args.check:
            mm = entry['male']
            print(f"{name:22s} Schwerpunkt {np.round(np.array(mm['com']) - joint, 3)} vom Gelenk, r trv/lon/sag "
                  f"{mm['radiusTransverse'] * 100:.1f}/{mm['radiusLongitudinal'] * 100:.1f}/{mm['radiusSagittal'] * 100:.1f} cm")
    if args.check:
        print(f'Landmarken (Modell, m): Suprasternale y {supr:.3f}, Xiphoid y {xyph:.3f}, Hüftmitte y {midh[1]:.3f}, '
              f'Omphalion y {midh[1] + 0.1457 * H / 1.741:.3f}; Xiphoid–Omphalion {xyph - midh[1] - 0.1457 * H / 1.741:.3f} '
              f'(de Leva {0.2155 * H / 1.741:.3f})')
    meta = {
        'version': '1',
        'note': 'Erzeugt von tools/anatomy/segment_inertia.py aus anatomy/body.bin — nicht von Hand ändern. Schwerpunkt (com) in '
                'Modellkoordinaten (Meter, Ruhelage, x rechts, y oben, z vorn); Trägheitsradien in Modellmetern um die Achsen '
                'transversal (axisTransverse), longitudinal (axisLongitudinal) und sagittal (dritte Achse). Im Ragdoll: × '
                'Körpergröße/Modellhöhe; Trägheitsmoment = Segmentmasse × Radius². Hals ohne Eintrag (Kollider).',
        'modelHeight': H,
        'source': {'id': 'deleva1996', 'citation': 'de Leva P. Adjustments to Zatsiorsky-Seluyanov\'s segment inertia parameters. '
                   'J Biomech. 1996;29(9):1223–1230.', 'url': 'https://doi.org/10.1016/0021-9290(95)00178-6',
                   'note': 'Tabelle 4; Bezugsgruppen Männer 73,0 kg / 174,1 cm, Frauen 61,9 kg / 173,5 cm'},
        'segments': out,
    }
    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print(f'{len(out)} Segmente → {os.path.relpath(OUT)}')


if __name__ == '__main__':
    main()

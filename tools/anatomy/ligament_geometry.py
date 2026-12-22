#!/usr/bin/env python3
"""Ansatzpunkte und Bezugslänge der schematischen Bänder für das Kraftkriterium (StreamingAssets/NotfallSIM/ligaments.json).

Je Band (Ebene „ligament“ in body.bin):
  - Ansatzpunkte = Mitte des ersten und letzten Rings der Röhre (add_ligaments.py legt die Röhre gerade von a nach b),
    Elternsegment (proximal) und Kindsegment (distal).
  - Drehpunkt = Gelenk des Kindsegments bzw. dessen „pivot“ (Knie: Epikondylenachse, set_knee_pivot.py), wie im Ragdoll.
  - Bezugslänge L0 = größte Länge, die das Band bei Bewegungen im normalen Bewegungsumfang erreicht (joint_ranges.json,
    Männerwerte). Annahme: Das Band ist am Rand des physiologischen Bewegungsumfangs gerade gespannt, darunter schlaff —
    so reißen die schematischen Bänder nicht schon bei normaler Beugung. Bewegungsraum: Ellipsoid aus Beugung,
    Seitwärtsbewegung und Drehung um die Längsachse (jede Achse auf ihren Umfang normiert, Kombinationen im Ellipsoid).
  - Mechanik (Bruchlast, Steifigkeit) steht in tissues.json, die Messgröße und die Verletzung in injury_risk.json.

Modellkoordinaten: x = rechts, y = oben, z = vorn. Drehsinn (rechtshändig um +x): Kniebeugung +, Hüftbeugung −,
Dorsalextension −. Abduktion um +z: rechts +, links − (am Knie = Valgus); Inversion am Fuß rechts −, links +.

Aufruf: python3 tools/anatomy/ligament_geometry.py [--check]
"""
import argparse, json, math, os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import anatomy_io as aio            # noqa: E402

ROOT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', 'StreamingAssets', 'NotfallSIM')
BIN = os.path.join(ROOT, 'anatomy', 'body.bin')
OUT = os.path.join(ROOT, 'ligaments.json')

# Band (englischer Name ohne Seite) → Gewebe in tissues.json, Messgröße in injury_risk.json (ohne Seite), Gelenk in joint_ranges.json
BANDS = {
    'anterior cruciate ligament':   ('band_vkb', 'Knie {}.VKB', 'Knie'),
    'posterior cruciate ligament':  ('band_hkb', 'Knie {}.HKB', 'Knie'),
    'tibial collateral ligament':   ('band_innenband_knie', 'Knie {}.Innenband', 'Knie'),
    'fibular collateral ligament':  ('band_aussenband_knie', 'Knie {}.Außenband', 'Knie'),
    'anterior talofibular ligament': ('band_atfl', 'Sprunggelenk {}.ATFL', 'Sprunggelenk'),
    'calcaneofibular ligament':     ('band_cfl', 'Sprunggelenk {}.CFL', 'Sprunggelenk'),
    'deltoid ligament':             ('band_deltoid', '', 'Sprunggelenk'),
    'iliofemoral ligament':         ('band_iliofemoral', '', 'Hüfte'),
}


def rx(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[1, 0, 0], [0, c, -s], [0, s, c]])


def ry(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])


def rz(a):
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]])


def rotation(joint, side, flex, abd, rot):
    """Drehung des Kindsegments gegenüber dem Elternsegment aus anatomischen Winkeln (Grad): Beugung (Knie/Hüfte) bzw.
    Dorsalextension (Sprunggelenk), Abduktion/Valgus bzw. Inversion, Drehung um die senkrechte Achse."""
    d = math.radians
    if joint == 'Knie':
        ax = d(flex)
        az = side * d(abd)
    elif joint == 'Hüfte':
        ax = -d(flex)
        az = side * d(abd)
    else:   # Sprunggelenk: flex = Dorsalextension, abd = Inversion
        ax = -d(flex)
        az = -side * d(abd)
    return rz(az) @ rx(ax) @ ry(d(rot))


def envelope(entry):
    """Bewegungsumfang (Männer) als (Beugung, Streckung, Abd, Add, Rot) in Grad."""
    return entry['flex_male'], entry['ext_male'], entry['abd'], entry['add'], entry['rot']


def length(a, b, j, R):
    return float(np.linalg.norm(j + R @ (b - j) - a))


def reference_length(a, b, j, joint, side, env, n=25):
    flex, ext, abd, add, rot = env
    best, arg = 0.0, None
    g = np.linspace(-1, 1, n)
    for u in g:
        for v in g:
            for w in g:
                if u * u + v * v + w * w > 1 + 1e-9:
                    continue
                f = u * (flex if u >= 0 else ext)
                ab = v * (abd if v >= 0 else add)
                L = length(a, b, j, rotation(joint, side, f, ab, w * rot))
                if L > best:
                    best, arg = L, (f, ab, w * rot)
    return best, arg


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--check', action='store_true', help='Dehnung bei Testbewegungen ausgeben')
    args = ap.parse_args()
    h, ms = aio.load(BIN)
    ranges = json.load(open(os.path.join(ROOT, 'joint_ranges.json'), encoding='utf-8'))
    rng = {e['name']: e for e in ranges['joints']}
    segs = h['segments']
    out = []
    for m in ms:
        info = m['info']
        if info['layer'] != 'ligament':
            continue
        name = info['name']
        side_en, base = name.split(' ', 1)
        tissue, metric, joint = BANDS[base]
        side = 1 if side_en == 'right' else -1
        de = 'rechts' if side > 0 else 'links'
        pos = m['pos']
        a, b = pos[:8].mean(0), pos[-8:].mean(0)
        pa, pc = int(m['bones'][0][0]), int(m['bones'][-1][0])
        assert segs[pc]['parent'] == segs[pa]['name'], name
        j = np.array(segs[pc].get('pivot') or segs[pc]['joint'])   # Drehpunkt wie im Ragdoll (Knie: Epikondylenachse)
        L0, arg = reference_length(a, b, j, joint, side, envelope(rng[joint]))
        Lr = float(np.linalg.norm(b - a))
        out.append({
            'mesh': name, 'label': info['label'], 'tissueId': tissue, 'metric': metric.format(de) if metric else '',
            'parentSegment': segs[pa]['name'], 'childSegment': segs[pc]['name'],
            'parentPoint': [round(float(x), 5) for x in a], 'childPoint': [round(float(x), 5) for x in b],
            'pivot': [round(float(x), 5) for x in j],
            'restLength': round(Lr, 5), 'referenceLength': round(L0, 5),
            'referencePose': [round(x, 1) for x in arg],
        })
        if args.check:
            print(f'{info["label"]:52s} L {Lr * 100:5.2f} cm  L0 {L0 * 100:5.2f} cm  (bei Beugung {arg[0]:.0f}°, seitwärts {arg[1]:.0f}°, Drehung {arg[2]:.0f}°)')
            tests = {'Knie': [(20, 10, 0), (20, 15, 0), (20, -15, 0), (-15, 0, 0), (-25, 0, 0), (30, 0, 25)],
                     'Sprunggelenk': [(-20, 30, 0), (-20, 48, 0), (-20, -30, 0), (25, 0, 0)],
                     'Hüfte': [(-30, 0, 0), (-30, 0, 45), (90, -30, 0)]}[joint]
            for t in tests:
                L = length(a, b, j, rotation(joint, side, *t))
                print(f'      {str(t):16s} Dehnung {100 * (L - L0) / L0:+6.1f} %')
    meta = {
        'version': '1',
        'note': 'Erzeugt von tools/anatomy/ligament_geometry.py aus anatomy/body.bin und joint_ranges.json — nicht von Hand ändern. '
                'Punkte in Modellkoordinaten (Meter, x rechts, y oben, z vorn) in der aufrechten Ruhelage; Länge im Ragdoll = '
                'Modelllänge × Körpergröße/Modellhöhe. referenceLength = größte Länge im normalen Bewegungsumfang (Annahme: '
                'dort gerade gespannt). referencePose = Beugung, Seitwärtsbewegung, Drehung (Grad) dieser Länge.',
        'ligaments': out,
    }
    with open(OUT, 'w', encoding='utf-8') as f:
        json.dump(meta, f, ensure_ascii=False, indent=1)
        f.write('\n')
    print(f'{len(out)} Bänder → {os.path.relpath(OUT)}')


if __name__ == '__main__':
    main()

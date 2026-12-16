#!/usr/bin/env python3
"""Körperformen nach Geschlecht und Alter aus MakeHuman (CC0) für NotfallSIM.

Ergebnis: Assets/StreamingAssets/NotfallSIM/anatomy/body_shapes.json — je Variante (männlich/weiblich ×
Baby 1 J. / Kind 11 J. / jung 25 J. / alt 90 J.) und Körpersegment des Anatomiemodells:
  axial    Länge des Segments gegenüber dem jungen Mann (bei gleicher Körpergröße)
  profile  Radius der Körperoberfläche je Station entlang der Segmentachse × Sektor um die Achse,
           gegenüber dem jungen Mann (Verhältnis)
  dazu Hüft- und Schulterbreite (Abstand der Gelenke) als Verhältnis.
Die Laufzeit (BodyShape.cs) verformt damit Haut, Knochen und Organe des BodyParts3D-Modells (ein erwachsener Mann).
Die Körpergröße selbst kommt weiter aus dem Patientenprofil; hier geht es nur um Proportionen und Form.

MakeHuman-Makromodell: Form = Grundnetz + Mittel der drei Ethnien-Targets für Geschlecht und Alter
(<ethnie>-<geschlecht>-<alter>.target), Muskel und Gewicht mittel (universal-…-average… sind null).
Altersstufen nach MakeHuman: baby = 1 Jahr, child = 11 Jahre, young = 25 Jahre, old = 90 Jahre.

Aufruf:  python3 tools/anatomy/body_shapes.py --mh /pfad/zu/makehuman/makehuman/data
(git clone https://github.com/makehumancommunity/makehuman — Daten unter CC0 1.0, LICENSE.ASSETS.md)
Abhängigkeit: numpy
"""
import argparse, json, os
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'StreamingAssets', 'NotfallSIM', 'anatomy', 'body_shapes.json')

STATIONS, SECTORS = 10, 16
AGES = [('baby', 1), ('child', 11), ('young', 25), ('old', 90)]
ETHNIC = ['african', 'asian', 'caucasian']
SEGMENTS = ['Becken', 'Abdomen', 'Thorax', 'Kopf', 'Oberarm rechts', 'Unterarm rechts', 'Oberarm links', 'Unterarm links',
            'Oberschenkel rechts', 'Unterschenkel rechts', 'Oberschenkel links', 'Unterschenkel links']


CHAINS = [['Becken', 'Abdomen', 'Thorax', 'Kopf'], ['Oberarm rechts', 'Unterarm rechts'], ['Oberarm links', 'Unterarm links'],
          ['Oberschenkel rechts', 'Unterschenkel rechts'], ['Oberschenkel links', 'Unterschenkel links']]
SMOOTH_STATIONS, SMOOTH_SECTORS = 0.8, 0.7   # Gauß-Breite in Feldern


def smooth(G, ss, sk):
    """Gauß-Glättung: entlang der Kette (Ränder gespiegelt) und ringförmig über die Sektoren."""
    def kernel(sig):
        r = int(np.ceil(3 * sig)); x = np.arange(-r, r + 1); k = np.exp(-0.5 * (x / sig) ** 2); return k / k.sum(), r
    k, r = kernel(ss)
    P = np.pad(G, ((r, r), (0, 0)), mode='reflect')
    G = sum(k[i] * P[i:i + len(G)] for i in range(len(k)))
    k, r = kernel(sk)
    P = np.concatenate([G[:, -r:], G, G[:, :r]], axis=1)
    return sum(k[i] * P[:, i:i + G.shape[1]] for i in range(len(k)))


def load_obj(path):
    verts, body, tris = [], set(), []
    group = None
    for line in open(path):
        if line.startswith('v '):
            verts.append([float(x) for x in line.split()[1:4]])
        elif line.startswith('g '):
            group = line.split()[1]
        elif line.startswith('f ') and group == 'body':
            ids = [int(tok.split('/')[0]) - 1 for tok in line.split()[1:]]
            body.update(ids)
            for k in range(1, len(ids) - 1):
                tris.append([ids[0], ids[k], ids[k + 1]])
    return np.array(verts), np.array(sorted(body)), np.array(tris)


def surface_samples(V, tris, per_m2=400000, seed=1):
    """Feste Abtastpunkte auf der Oberfläche (Dreieck, baryzentrische Koordinaten) — dieselben für alle Varianten,
    weil die Netze dieselbe Topologie haben. Das MakeHuman-Netz ist am Bauch grob (ca. 300 Punkte im Abdomen)."""
    rng = np.random.default_rng(seed)
    a = np.linalg.norm(np.cross(V[tris[:, 1]] - V[tris[:, 0]], V[tris[:, 2]] - V[tris[:, 0]]), axis=1) / 2
    cnt = rng.poisson(a * per_m2)
    tri = np.repeat(np.arange(len(tris)), cnt)
    u, v = rng.random(len(tri)), rng.random(len(tri))
    flip = u + v > 1
    u[flip], v[flip] = 1 - u[flip], 1 - v[flip]
    return tri, np.c_[1 - u - v, u, v]


def load_target(path, n):
    d = np.zeros((n, 3))
    for line in open(path):
        if line.startswith('#') or not line.strip():
            continue
        p = line.split()
        d[int(p[0])] = [float(p[1]), float(p[2]), float(p[3])]
    return d


def to_unity(v):
    """MakeHuman (Dezimeter; x = linke Körperseite, y oben, z vorn) → Unity-Konvention des Modells (m; x rechts)."""
    return np.c_[-v[:, 0], v[:, 1], v[:, 2]] * 0.1


def segment_of_bone(bone):
    side = 'rechts' if bone.endswith('.R') else 'links' if bone.endswith('.L') else None
    b = bone.split('.')[0]
    if side:
        if b.startswith('upperleg'):
            return 'Oberschenkel ' + side
        if b.startswith(('lowerleg', 'foot', 'toe')):
            return 'Unterschenkel ' + side
        if b.startswith('upperarm'):
            return 'Oberarm ' + side
        if b.startswith(('lowerarm', 'wrist', 'finger', 'metacarpal')):
            return 'Unterarm ' + side
    return 'Rumpf'


def joints(V, sk):
    J = lambda n: V[sk['joints'][n]].mean(0)
    B = lambda b, end='head': J(sk['bones'][b][end])
    sp2h, sp2t = B('spine02'), B('spine02', 'tail')
    j = {
        'Hüfte rechts': B('upperleg01.R'), 'Hüfte links': B('upperleg01.L'),
        'Knie rechts': B('lowerleg01.R'), 'Knie links': B('lowerleg01.L'),
        'Sprunggelenk rechts': B('foot.R'), 'Sprunggelenk links': B('foot.L'),
        'Schulter rechts': B('upperarm01.R'), 'Schulter links': B('upperarm01.L'),
        'Ellbogen rechts': B('lowerarm01.R'), 'Ellbogen links': B('lowerarm01.L'),
        'Fingerspitze rechts': B('finger3-3.R', 'tail'), 'Fingerspitze links': B('finger3-3.L', 'tail'),
        # Wirbelgrenzen wie im Anatomiemodell (Höhe über der Hüfte beim jungen Mann geprüft)
        'L4/L5': B('spine03'), 'T12/L1': sp2h + 0.2 * (sp2t - sp2h), 'C7/T1': B('neck02'),
    }
    j['Hüftmitte'] = (j['Hüfte rechts'] + j['Hüfte links']) / 2
    return j


def segment_axes(j, top):
    return {
        'Becken': (j['Hüftmitte'], j['L4/L5']), 'Abdomen': (j['L4/L5'], j['T12/L1']), 'Thorax': (j['T12/L1'], j['C7/T1']),
        'Kopf': (j['C7/T1'], top),
        'Oberarm rechts': (j['Schulter rechts'], j['Ellbogen rechts']), 'Unterarm rechts': (j['Ellbogen rechts'], j['Fingerspitze rechts']),
        'Oberarm links': (j['Schulter links'], j['Ellbogen links']), 'Unterarm links': (j['Ellbogen links'], j['Fingerspitze links']),
        'Oberschenkel rechts': (j['Hüfte rechts'], j['Knie rechts']), 'Unterschenkel rechts': (j['Knie rechts'], j['Sprunggelenk rechts']),
        'Oberschenkel links': (j['Hüfte links'], j['Knie links']), 'Unterschenkel links': (j['Knie links'], j['Sprunggelenk links']),
    }


def frame(a, b):
    """Segmentachse (normiert), Länge und Bezugsrichtungen: vorn = Körpervorderseite senkrecht zur Achse."""
    ax = b - a
    L = np.linalg.norm(ax)
    ax = ax / L
    fwd = np.array([0.0, 0.0, 1.0]) - ax[2] * ax
    if np.linalg.norm(fwd) < 1e-6:
        fwd = np.array([1.0, 0.0, 0.0]) - ax[0] * ax
    fwd /= np.linalg.norm(fwd)
    side = np.cross(ax, fwd)
    return ax, L, fwd, side


def profile(P, a, b):
    """Mittlerer Radius je Station × Sektor (Punkte außerhalb von t ∈ [0, 1] in die Randstation). Gemessen von der Achse
    durch die Mitte des Querschnitts (Gelenkachse + mittlerer Querversatz der Oberfläche): am Rumpf liegt die
    Wirbelsäule hinten, von ihr aus wären die Radien am Rücken klein und ihre Verhältnisse unruhig."""
    ax, L, fwd, side = frame(a, b)
    d = P - a
    t = d @ ax / L
    r = d - np.outer(d @ ax, ax)
    r = r - r.mean(0)
    rad = np.linalg.norm(r, axis=1)
    th = np.arctan2(r @ side, r @ fwd)
    si = np.clip((t * STATIONS).astype(int), 0, STATIONS - 1)
    ki = ((th + np.pi) / (2 * np.pi) * SECTORS).astype(int) % SECTORS
    s = np.zeros((STATIONS, SECTORS)); c = np.zeros((STATIONS, SECTORS))
    np.add.at(s, (si, ki), rad); np.add.at(c, (si, ki), 1)
    return s, c, L


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--mh', required=True, help='makehuman/data (mit 3dobjs, targets, rigs)')
    args = ap.parse_args()
    base, body, tris = load_obj(os.path.join(args.mh, '3dobjs', 'base.obj'))
    n = len(base)
    sk = json.load(open(os.path.join(args.mh, 'rigs', 'default.mhskel')))
    wts = json.load(open(os.path.join(args.mh, 'rigs', 'default_weights.mhw')))['weights']
    # Segment je Netzpunkt aus den Skinning-Gewichten (Summe je Segment, größte gewinnt)
    acc = {}
    for bone, lst in wts.items():
        seg = segment_of_bone(bone)
        for vi, w in lst:
            acc.setdefault(vi, {}).setdefault(seg, 0.0)
            acc[vi][seg] += w
    vseg = np.array(['Rumpf'] * n, dtype=object)
    for vi, d in acc.items():
        vseg[vi] = max(d.items(), key=lambda x: x[1])[0]

    macro = os.path.join(args.mh, 'targets', 'macrodetails')
    variants = {}
    for sex in ('male', 'female'):
        for age, years in AGES:
            off = sum(load_target(os.path.join(macro, f'{e}-{sex}-{age}.target'), n) for e in ETHNIC) / len(ETHNIC)
            V = to_unity(base + off)
            variants[(sex, age)] = V

    # Wirbelgrenzen L4/L5 und T12/L1 in allen Varianten beim selben Anteil der Strecke Hüftmitte → C7/T1 wie beim
    # jungen Mann (die Rumpfknochen des MakeHuman-Skeletts sind je Variante anders geteilt, das Abdomen wäre sonst verrauscht)
    jr = joints(variants[('male', 'young')], sk)
    span = jr['C7/T1'] - jr['Hüftmitte']
    frac = {k: float((jr[k] - jr['Hüftmitte']) @ span / (span @ span)) for k in ('L4/L5', 'T12/L1')}

    s_tri, s_bary = surface_samples(to_unity(base), tris)
    s_seg = vseg[tris[s_tri, 0]]
    print(len(s_tri), 'Abtastpunkte auf der Oberfläche')

    def samples(V):
        T = V[tris[s_tri]]
        return np.einsum('nk,nkd->nd', s_bary, T)

    def measure(V):
        Pb = V[body]
        S = samples(V)
        floor, top = Pb[:, 1].min(), Pb[:, 1].max()
        j = joints(V, sk)
        for key, f in frac.items():
            j[key] = j['Hüftmitte'] + f * (j['C7/T1'] - j['Hüftmitte'])
        topPt = np.array([j['C7/T1'][0], top, j['C7/T1'][2]])
        axes = segment_axes(j, topPt)
        prof = {}
        for seg, (a, b) in axes.items():
            if seg in ('Becken', 'Abdomen', 'Thorax', 'Kopf'):
                sel = np.nonzero(s_seg == 'Rumpf')[0]
                y = S[sel, 1]
                lo = {'Becken': -1e9, 'Abdomen': j['L4/L5'][1], 'Thorax': j['T12/L1'][1], 'Kopf': j['C7/T1'][1]}[seg]
                hi = {'Becken': j['L4/L5'][1], 'Abdomen': j['T12/L1'][1], 'Thorax': j['C7/T1'][1], 'Kopf': 1e9}[seg]
                sel = sel[(y >= lo) & (y < hi)]
                if seg == 'Becken':   # Gesäß und Leiste bis zur Hüfte, nicht tiefer
                    sel = sel[S[sel, 1] > j['Hüftmitte'][1] - 0.6 * (j['L4/L5'][1] - j['Hüftmitte'][1])]
            else:
                sel = np.nonzero(s_seg == seg)[0]
            prof[seg] = profile(S[sel], a, b)
        return dict(stature=top - floor, joints=j, profiles=prof)

    ref = measure(variants[('male', 'young')])
    out = {'format': 'NotfallSIM.BodyShapes', 'version': 1, 'stations': STATIONS, 'sectors': SECTORS,
           'reference': 'male-young',
           'source': 'MakeHuman 1.1 (makehumancommunity/makehuman), Grundnetz und Makro-Targets, CC0 1.0; Mittel der Ethnien, Muskel/Gewicht mittel',
           'note': 'Verhältnisse gegenüber dem jungen Mann bei gleicher Körpergröße, je Kette geglättet; Sektor k: Winkel um die Segmentachse ab vorn (atan2(seitlich, vorn)), Station s: t = (s + 0,5) / stations',
           'variants': []}
    for (sex, age), V in variants.items():
        m = measure(V)
        k = ref['stature'] / m['stature']
        segs = []
        for seg in SEGMENTS:
            s0, c0, L0 = ref['profiles'][seg]
            s1, c1, L1 = m['profiles'][seg]
            r0 = np.where(c0 > 0, s0 / np.maximum(c0, 1), np.nan)
            r1 = np.where(c1 > 0, s1 / np.maximum(c1, 1), np.nan) * k
            ratio = r1 / r0
            # Lücken (zu wenige Punkte) mit dem Mittel der Station, dann des Segments füllen
            for si in range(STATIONS):
                row = ratio[si]
                good = np.isfinite(row) & (c0[si] >= 20) & (c1[si] >= 20)
                fill = np.nanmean(row[good]) if good.any() else np.nan
                row[~good] = fill
            ratio[~np.isfinite(ratio)] = np.nanmean(ratio)
            segs.append({'name': seg, 'axial': round(float(L1 * k / L0), 4), 'ratio': ratio})
        # Glätten je Kette (Rumpf, Arme, Beine): über die Stationen auch über die Segmentgrenzen hinweg, über die Sektoren
        # ringförmig — sonst entstehen an den Grenzen Stufen und im Abdomen (wenige Punkte je Feld) Rillen
        by = {x['name']: x for x in segs}
        for chain in CHAINS:
            G = np.vstack([by[c]['ratio'] for c in chain])
            limb = chain[0] != 'Becken'
            if limb:
                # Gliedmaßen: Form um die Achse auf ±20 % / −15 % vom Stationsmittel begrenzen (Kniefalte, A-Haltung
                # der MakeHuman-Beine und Arme erzeugen sonst einzelne Ausreißer), stärker glätten
                mean = G.mean(1, keepdims=True)
                G = np.clip(G, mean * 0.85, mean * 1.2)
            G = smooth(G, SMOOTH_STATIONS * (1.5 if limb else 1), SMOOTH_SECTORS * (2 if limb else 1))
            for ci, c in enumerate(chain):
                by[c]['profile'] = [round(float(x), 4) for x in np.clip(G[ci * STATIONS:(ci + 1) * STATIONS], 0.5, 2.0).ravel()]
        for x in segs:
            del x['ratio']
        jw = lambda mm, a, b: np.linalg.norm(mm['joints'][a] - mm['joints'][b])
        out['variants'].append({
            'id': f'{sex}-{age}', 'male': sex == 'male', 'age': next(y for a, y in AGES if a == age),
            'statureMakeHuman_m': round(float(m['stature']), 3),
            'hipWidth': round(float(jw(m, 'Hüfte rechts', 'Hüfte links') * k / jw(ref, 'Hüfte rechts', 'Hüfte links')), 4),
            'shoulderWidth': round(float(jw(m, 'Schulter rechts', 'Schulter links') * k / jw(ref, 'Schulter rechts', 'Schulter links')), 4),
            'segments': segs})
        v = out['variants'][-1]
        print(f"{v['id']:14s} MH-Größe {v['statureMakeHuman_m']:.2f} m · Hüfte ×{v['hipWidth']:.2f} · Schulter ×{v['shoulderWidth']:.2f} · "
              + ' '.join(f"{s['name'].split()[0][:5]} {s['axial']:.2f}" for s in segs[:4] + segs[8:10] + segs[4:6]))
    json.dump(out, open(OUT, 'w'), ensure_ascii=False, separators=(',', ':'))
    print('geschrieben:', OUT, os.path.getsize(OUT) // 1024, 'KB')


if __name__ == '__main__':
    main()

#!/usr/bin/env python3
"""Fügt einer vorhandenen body.bin das Segment „Hals“ zwischen Thorax und Kopf hinzu.

Bisher reichte der Kopf von C7/T1 bis zum Scheitel; der Hals bewegte sich fast ganz mit dem Thorax. Neu:
  Thorax → Hals (Gelenk C7/T1, unterer Halsabschnitt C2–T1) → Kopf (Gelenk C0/C1, oberer Abschnitt C0–C2).

Schritte:
 1. Gelenk C0/C1: Mitte zwischen Atlas und den Kondylen des Hinterhauptbeins (tiefste Punkte des Os occipitale über dem Atlas).
 2. Segment Hals an Index 3 (Eltern vor Kindern), alle späteren Segmentindizes +1 (Haut, Muskeln, innere Teile).
 3. Hautgewichte im Hals: Lage t entlang C7/T1→C0/C1, Abstand d zur Achse. Untere Hälfte Hals/Thorax, obere Hals/Kopf, weich;
    außerhalb des Halsquerschnitts (Schultern) und am Unterkiefer (Kinn) bleibt es beim alten Segment.
 4. Innere Teile ohne Gewichte, die ganz im Hals liegen (Halswirbel, Kehlkopf, Zungenbein) → Hals; Unterkiefer bleibt am Kopf.
 5. Kopf: Gelenk C0/C1, Kollisionsbox aus seiner Haut. Massen: Kopf+Hals nach de Leva (1996) im Verhältnis des Hybrid III
    (Kopf 4,9 kg, Hals 1,54 kg) geteilt.

Aufruf: python3 tools/anatomy/add_neck.py --in body.bin --out body.bin
"""
import argparse, os, sys
import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(__file__))
import anatomy_io as aio            # noqa: E402
import build_anatomy as B           # noqa: E402

HEAD_SHARE = 4.9 / (4.9 + 1.54)     # Hybrid III 50 %: Kopf 4,9 kg, Hals 1,54 kg


def sm(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--in', dest='inp', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--smooth', type=int, default=40, help='Glättungsschritte der Halsgewichte über die Haut')
    args = ap.parse_args()
    h, ms = aio.load(args.inp)
    names = [s['name'] for s in h['segments']]
    assert 'Hals' not in names, 'Hals ist schon vorhanden'
    iT, iK = names.index('Thorax'), names.index('Kopf')
    assert iK == 3 and iT == 2
    M = {m['info']['name']: m for m in ms}
    J = {j['name']: np.array(j['pos']) for j in h['joints']}

    # 1. C0/C1
    atlas = M['atlas']['pos']; ac = atlas.mean(0)
    occ = M['occipital bone']['pos']
    near = occ[np.hypot(occ[:, 0] - ac[0], occ[:, 2] - ac[2]) < 0.03]
    cond = near[near[:, 1] <= np.percentile(near[:, 1], 5)].mean(0)
    c01 = (ac + cond) / 2
    A, Bk = J['C7/T1'], c01
    ab = Bk - A; L2 = ab @ ab
    print(f'C0/C1 {np.round(c01, 3)}, Halslänge {np.sqrt(L2) * 100:.1f} cm')

    skin = ms[0]; p = skin['pos']
    def axis_coords(q):
        t = ((q - A) @ ab) / L2
        d = np.linalg.norm(q - (A + np.clip(t, 0, 1)[:, None] * ab), axis=1)
        return t, d
    t, d = axis_coords(p)
    sel = (t > 0.3) & (t < 0.7) & (d < 0.09)
    r = float(np.median(d[sel]))
    print(f'Halsradius (Haut, Median) {r * 100:.1f} cm')

    # 2. Indizes verschieben
    remap = lambda i: i if i < 3 else i + 1
    for m in ms:
        if m['info']['segment'] >= 0: m['info']['segment'] = remap(m['info']['segment'])
        if m.get('bones') is not None: m['bones'] = np.vectorize(remap)(m['bones'])
    iH, iK = 3, 4

    # 3. Gewichte (Haut und gewichtete Muskeln)
    mand = cKDTree(M['mandible']['pos']) if 'mandible' in M else None
    def reweight(m, label, smooth=0):
        q = m['pos']; tq, dq = axis_coords(q)
        b = m['bones']; w0 = m['w0']
        ok = np.isin(b, (iT, iK)).all(1)               # nur Thorax/Kopf (Arme bleiben unberührt)
        R = 1 - sm(1.25 * r, 1.8 * r, dq)
        face = np.zeros(len(q))
        if mand is not None: face = 1 - sm(0.008, 0.025, mand.query(q)[0])
        lower = ok & (tq < 0.5) & (R > 0.02) & (tq > -0.3)
        upper = ok & (tq >= 0.5) & (R > 0.02) & (tq < 1.25)
        wl = sm(-0.25, 0.2, tq) * R
        wu = (1 - sm(0.8, 1.2, tq)) * R * (1 - face)
        nb = b.copy(); nw = w0.copy()
        nb[lower] = np.c_[np.full(lower.sum(), iH), np.full(lower.sum(), iT)]; nw[lower] = wl[lower]
        nb[upper] = np.c_[np.full(upper.sum(), iH), np.full(upper.sum(), iK)]; nw[upper] = wu[upper]
        if smooth and m.get('tri') is not None:
            # Gewichte über die Oberfläche glätten (Thorax/Hals/Kopf als Vektor), nur im Halsbereich: harte Sprünge reißen
            # beim Drehen sichtbar auf
            W = np.zeros((len(q), 3)); col = {iT: 0, iH: 1, iK: 2}
            for c_, ww in ((0, nw), (1, 1 - nw)):
                for seg_, ci in col.items():
                    mm = ok & (nb[:, c_] == seg_); W[mm, ci] += ww[mm]
            zone = ok & (tq > -0.6) & (tq < 1.45) & (dq < 2.2 * r)
            tri = m['tri']
            import scipy.sparse as sp
            e = np.r_[tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]
            Adj = sp.coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), shape=(len(q), len(q))).tocsr()
            Adj.data[:] = 1; deg = np.asarray(Adj.sum(1)).ravel() + 1
            for _ in range(smooth):
                Wn = (Adj @ W + W) / deg[:, None]
                W[zone] = Wn[zone]
            top = np.argsort(-W, axis=1)[:, :2]
            segof = np.array([iT, iH, iK])
            w1 = W[np.arange(len(q)), top[:, 0]]; w2 = W[np.arange(len(q)), top[:, 1]]
            ssum = np.maximum(w1 + w2, 1e-9)
            nb[zone] = np.c_[segof[top[zone, 0]], segof[top[zone, 1]]]; nw[zone] = (w1 / ssum)[zone]
        # Thorax und Kopf sind keine Nachbarn mehr: verbliebene Mischungen über den Hals führen
        tk = (np.sort(nb, 1) == np.sort([iT, iK])).all(1)
        dom0 = nw >= 0.5
        for c_ in (0, 1):
            other = 1 - c_
            # nicht dominante Seite durch den Hals ersetzen
            mm = tk & ((dom0 & (c_ == 1)) | (~dom0 & (c_ == 0)))
            nb[mm, c_] = iH
        # dominantes Segment zuerst (Gewicht ≥ 0,5 an Knochen 0)
        flip = nw < 0.5
        nb[flip] = nb[flip][:, ::-1]; nw[flip] = 1 - nw[flip]
        m['bones'] = nb; m['w0'] = nw
        dom = np.where(nw >= 0.5, nb[:, 0], nb[:, 1])
        if label: print(f'{label}: {int((lower | upper).sum())} Ecken neu gewichtet, {int((dom == iH).sum())} mit Hals dominant')
    reweight(skin, 'Haut', smooth=args.smooth)
    nmus = 0
    for m in ms[1:]:
        if m.get('bones') is not None:
            before = m['bones'].copy(); reweight(m, None); nmus += int((m['bones'] != before).any(1).sum())
    print(f'Muskeln: {nmus} Ecken neu gewichtet')

    # 4. innere Teile ohne Gewichte
    moved = []
    for m in ms[1:]:
        if m.get('bones') is not None or m['info']['segment'] not in (iT, iK): continue
        if m['info']['name'] in ('mandible',) or m['info']['layer'] == 'brain': continue   # Unterkiefer bewegt sich mit dem Kopf
        tc, dc = axis_coords(m['pos'].mean(0)[None])
        tv, _ = axis_coords(m['pos'])
        # ganz im Hals (Teile, die durch den Hals ziehen — Rückenmark, Plexus, lange Bahnen — bleiben, wo sie waren)
        if 0.0 <= tc[0] <= 1.0 and dc[0] < 1.2 * r and tv.min() > -0.35 and tv.max() < 1.35:
            m['info']['segment'] = iH; moved.append(m['info'].get('label') or m['info']['name'])
    print(f'{len(moved)} Teile zum Hals: {", ".join(sorted(moved)[:40])}')

    # 5. Kopf und Hals im Header
    dom = np.where(skin['w0'] >= 0.5, skin['bones'][:, 0], skin['bones'][:, 1])
    segs = h['segments']
    kopf = segs[iK - 1]                                 # noch an alter Stelle (Index 3)
    def box(k, joint):
        pts = p[dom == k]; q = np.percentile(pts, [3, 97], axis=0)
        return ((q[0] + q[1]) / 2 - joint).tolist(), (q[1] - q[0]).tolist()
    hc, hs = box(iH, A)
    hals = {'name': 'Hals', 'region': 'Hals', 'parent': 'Thorax', 'joint': A.tolist(), 'end': c01.tolist(),
            'massMale': round(kopf['massMale'] * (1 - HEAD_SHARE), 4), 'massFemale': round(kopf['massFemale'] * (1 - HEAD_SHARE), 4),
            'radius': r * 0.92, 'capsule': True, 'boxCenter': hc, 'boxSize': hs}
    kc, ks = box(iK, c01)
    kopf.update({'parent': 'Hals', 'joint': c01.tolist(), 'massMale': round(kopf['massMale'] * HEAD_SHARE, 4),
                 'massFemale': round(kopf['massFemale'] * HEAD_SHARE, 4), 'boxCenter': kc, 'boxSize': ks})
    segs.insert(iH, hals)
    h['joints'].append({'name': 'C0/C1', 'pos': c01.tolist()})
    print(f'Massen Kopf {kopf["massMale"]}/{kopf["massFemale"]}, Hals {hals["massMale"]}/{hals["massFemale"]}; '
          f'Kopf-Box {np.round(ks, 3)}, Hals-Box {np.round(hs, 3)}')

    out = [{'pos': m['pos'], 'idx': m['tri'].reshape(-1), 'short': m['info']['shortIndex'],
            'bones': m.get('bones'), 'w0': m.get('w0'), 'shapes': m['shapes']} for m in ms]
    h['meshes'] = [m['info'] for m in ms]
    B.write_bin(args.out, h, out)
    print(f'geschrieben: {args.out} ({os.path.getsize(args.out) / 1e6:.1f} MB)')


if __name__ == '__main__':
    main()

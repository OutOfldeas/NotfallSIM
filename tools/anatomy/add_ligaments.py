#!/usr/bin/env python3
"""Fügt einer vorhandenen body.bin schematische Bänder hinzu (BodyParts3D enthält keine Bänder).

Je Seite, als Röhren zwischen Knochenpunkten (Ansatz und Ursprung aus der Lage der Knochen im Modell, schematisch):
  Knie:  Lig. collaterale tibiale (Innenband), Lig. collaterale fibulare (Außenband), Lig. cruciatum anterius und posterius
  OSG:   Lig. talofibulare anterius, Lig. calcaneofibulare, Lig. deltoideum (Pars tibiotalaris)
  Hüfte: Lig. iliofemorale
Jedes Band hängt mit weichen Gewichten an den beiden Segmenten, die es verbindet (dehnt sich mit dem Gelenk). Ebene „ligament“.

Aufruf: python3 tools/anatomy/add_ligaments.py --in body.bin --out body.bin
"""
import argparse, os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import anatomy_io as aio            # noqa: E402
import build_anatomy as B           # noqa: E402

COLOR = [0.86, 0.83, 0.74, 1]


def sm(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--in', dest='inp', required=True)
    ap.add_argument('--out', required=True)
    args = ap.parse_args()
    h, ms = aio.load(args.inp)
    assert not any(m['info']['layer'] == 'ligament' for m in ms), 'Bänder sind schon vorhanden'
    names = [s['name'] for s in h['segments']]
    M = {m['info']['name']: m['pos'] for m in ms[1:]}
    J = {j['name']: np.array(j['pos']) for j in h['joints']}
    new = []

    def band(name, label, a, b, seg_a, seg_b, r):
        n = 12
        path = np.linspace(a, b, n)
        v, f = B.tube(path, np.full(n, r), sides=8)
        t = np.repeat(np.linspace(0, 1, n), 8)
        w_a = 1 - sm(0.3, 0.7, t)
        bones = np.c_[np.full(len(v), seg_a), np.full(len(v), seg_b)]
        w0 = w_a.copy()
        flip = w0 < 0.5
        bones[flip] = bones[flip][:, ::-1]; w0[flip] = 1 - w0[flip]
        info = {'name': name, 'label': label, 'layer': 'ligament', 'segment': seg_a, 'color': COLOR, 'weights': True,
                'blendShapes': [], 'schematic': True, 'vertexCount': len(v), 'indexCount': f.size, 'shortIndex': True, 'submeshes': [int(f.size)]}
        new.append({'info': info, 'pos': v, 'tri': f, 'bones': bones, 'w0': w0, 'shapes': []})
        print(f'  {label}: {np.linalg.norm(b - a) * 100:.1f} cm')

    for side, en, de in ((1, 'right', 'rechts'), (-1, 'left', 'links')):
        fem, tib, fib = M[f'{en} femur'], M[f'{en} tibia'], M[f'{en} fibula']
        tal, cal, hip = M[f'{en} talus'], M[f'{en} calcaneus'], M[f'{en} hip bone']
        knee, ank, hj = J['Knie ' + de], J['Sprunggelenk ' + de], J['Hüfte ' + de]
        iO, iU, iF, iB = names.index('Oberschenkel ' + de), names.index('Unterschenkel ' + de), names.index('Fuß ' + de), names.index('Becken')
        lat = lambda p: side * p[:, 0]
        # Knie
        fd = fem[fem[:, 1] < knee[1] + 0.06]
        fd_low = fd[fd[:, 1] > knee[1] + 0.005]
        med_epi, lat_epi = fd_low[np.argmin(lat(fd_low))], fd_low[np.argmax(lat(fd_low))]
        tp = tib[np.abs(tib[:, 1] - (knee[1] - 0.065)) < 0.01]
        mcl_dist = tp[np.argmin(lat(tp))]
        fh = fib[fib[:, 1] > fib[:, 1].max() - 0.02]
        fib_head = fh[np.argmax(lat(fh))]
        cx, ylo, zlo, zhi = fd[:, 0].mean(), fd[:, 1].min(), fd[:, 2].min(), fd[:, 2].max()
        tt = tib[tib[:, 1] > tib[:, 1].max() - 0.02]
        tcx, ttop, tzlo, tzhi = tt[:, 0].mean(), tt[:, 1].max(), tt[:, 2].min(), tt[:, 2].max()
        band(f'{en} tibial collateral ligament', f'Lig. collaterale tibiale (Innenband) {de}', med_epi, mcl_dist, iO, iU, 0.0035)
        band(f'{en} fibular collateral ligament', f'Lig. collaterale fibulare (Außenband) {de}', lat_epi, fib_head, iO, iU, 0.0025)
        band(f'{en} anterior cruciate ligament', f'Lig. cruciatum anterius (vorderes Kreuzband) {de}',
             np.array([cx + side * 0.012, ylo + 0.02, zlo + 0.015]), np.array([tcx, ttop - 0.004, tcx * 0 + (tzlo + tzhi) / 2 + 0.012]), iO, iU, 0.004)
        band(f'{en} posterior cruciate ligament', f'Lig. cruciatum posterius (hinteres Kreuzband) {de}',
             np.array([cx - side * 0.012, ylo + 0.022, (zlo + zhi) / 2 + 0.008]), np.array([tcx, ttop - 0.012, tzlo + 0.006]), iO, iU, 0.0045)
        # Oberes Sprunggelenk
        tip = fib[np.argmin(fib[:, 1])]
        ft = fib[(fib[:, 1] < tip[1] + 0.03) & (fib[:, 1] > tip[1] + 0.01)]
        fib_ant = ft[np.argmax(ft[:, 2])]
        tc = tal.mean(0)
        ta = tal[(tal[:, 2] > tc[2] + 0.01) & (tal[:, 1] < tc[1] + 0.01)]
        talus_neck_lat = ta[np.argmax(lat(ta))]
        cl = cal[np.abs(cal[:, 2] - (tip[2] - 0.01)) < 0.012]
        cl = cl[cl[:, 1] < tip[1] - 0.015]
        calc_lat = cl[np.argmax(lat(cl))] if len(cl) else cal[np.argmax(lat(cal))]
        tm = tib[lat(tib) < np.median(lat(tib[tib[:, 1] < ank[1] + 0.05]))]
        tm = tm[tm[:, 1] < ank[1] + 0.05]
        med_mall = tm[np.argmin(tm[:, 1])]
        talus_med = tal[np.argmin(lat(tal))]
        band(f'{en} anterior talofibular ligament', f'Lig. talofibulare anterius {de}', fib_ant, talus_neck_lat, iU, iF, 0.003)
        band(f'{en} calcaneofibular ligament', f'Lig. calcaneofibulare {de}', tip, calc_lat, iU, iF, 0.003)
        band(f'{en} deltoid ligament', f'Lig. deltoideum (Innenband OSG) {de}', med_mall, talus_med, iU, iF, 0.004)
        # Hüfte: Lig. iliofemorale (vorn, von der Spina iliaca anterior inferior zur Linea intertrochanterica)
        hb = hip[(hip[:, 1] > hj[1] + 0.025) & (hip[:, 1] < hj[1] + 0.05) & (np.abs(hip[:, 0] - hj[0]) < 0.03)]
        aiis = hb[np.argmax(hb[:, 2])]
        fp = fem[(fem[:, 1] > hj[1] - 0.075) & (fem[:, 1] < hj[1] - 0.04) & (side * (fem[:, 0] - hj[0]) > 0)]
        inter = fp[np.argmax(fp[:, 2])]
        band(f'{en} iliofemoral ligament', f'Lig. iliofemorale {de}', aiis, inter, iB, iO, 0.006)

    ms.extend(new)
    out = [{'pos': m['pos'], 'idx': m['tri'].reshape(-1), 'short': m['info']['shortIndex'],
            'bones': m.get('bones'), 'w0': m.get('w0'), 'shapes': m['shapes']} for m in ms]
    h['meshes'] = [m['info'] for m in ms]
    B.write_bin(args.out, h, out)
    print(f'{len(new)} Bänder; geschrieben: {args.out} ({os.path.getsize(args.out) / 1e6:.1f} MB)')


if __name__ == '__main__':
    main()

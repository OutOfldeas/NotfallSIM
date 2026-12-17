#!/usr/bin/env python3
"""Fügt einer vorhandenen body.bin die Segmente Hand und Fuß hinzu (Handgelenk, Sprunggelenk).

Bisher gehörte die Hand zum Unterarm und der Fuß zum Unterschenkel (starr). Neu, hinten angehängt (Eltern vor Kindern,
die bisherigen Indizes bleiben):
  13 Hand rechts (an Unterarm rechts, Gelenk Handgelenk), 14 Hand links,
  15 Fuß rechts (an Unterschenkel rechts, Gelenk Sprunggelenk), 16 Fuß links.

Schritte:
 1. Lage s entlang der Achse: Hand = Handgelenk → Fingerspitze, Fuß = Unterschenkelachse nach unten ab dem Sprunggelenk.
 2. Hautgewichte: Ecken, deren dominantes Segment Unterarm/Unterschenkel ist, bekommen Hand/Fuß mit weichem Übergang um das
    Gelenk (Hand −1…+2,5 cm, Fuß −1,5…+2 cm), danach über die Haut geglättet. Gewichtete Muskeln ebenso, ohne Glätten.
 3. Innere Teile ohne Gewichte mit Schwerpunkt jenseits des Gelenks (Hand- und Fußwurzel, Mittelhand/-fuß, Finger, Zehen,
    Talus) → Hand/Fuß; Radius, Ulna, Tibia, Fibula bleiben.
 4. Massen nach de Leva (1996): Hand 0,61 % / 0,56 %, Fuß 1,37 % / 1,29 % (Männer/Frauen), vom Elternsegment abgezogen.
    Unterarm endet am Handgelenk. Hand als Kapsel (Handgelenk → Fingerspitze), Fuß als Box aus seiner Haut.

Aufruf: python3 tools/anatomy/add_hands_feet.py --in body.bin --out body.bin
"""
import argparse, os, sys
import numpy as np
import scipy.sparse as sp

sys.path.insert(0, os.path.dirname(__file__))
import anatomy_io as aio            # noqa: E402
import build_anatomy as B           # noqa: E402

DE_LEVA = {'Hand': (0.0061, 0.0056), 'Fuß': (0.0137, 0.0129)}


def sm(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def adjacency(tri, n):
    e = np.r_[tri[:, [0, 1]], tri[:, [1, 2]], tri[:, [2, 0]]]
    A = sp.coo_matrix((np.ones(len(e) * 2), (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), shape=(n, n)).tocsr()
    A.data[:] = 1
    return A


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--in', dest='inp', required=True)
    ap.add_argument('--out', required=True)
    ap.add_argument('--smooth', type=int, default=20)
    args = ap.parse_args()
    h, ms = aio.load(args.inp)
    segs = h['segments']
    names = [s['name'] for s in segs]
    assert 'Hand rechts' not in names, 'Hände/Füße sind schon vorhanden'
    J = {j['name']: np.array(j['pos']) for j in h['joints']}
    skin = ms[0]
    A = adjacency(skin['tri'], len(skin['pos']))
    deg = np.asarray(A.sum(1)).ravel() + 1

    plan = []   # (Name, Elternindex, Gelenk, Ende, Achse, Band)
    for side in ('rechts', 'links'):
        wr, tip = J['Handgelenk ' + side], J['Fingerspitze ' + side]
        plan.append(('Hand ' + side, names.index('Unterarm ' + side), wr, tip, (tip - wr) / np.linalg.norm(tip - wr), (-0.01, 0.025)))
    for side in ('rechts', 'links'):
        an, kn = J['Sprunggelenk ' + side], J['Knie ' + side]
        plan.append(('Fuß ' + side, names.index('Unterschenkel ' + side), an, J['Zehe ' + side], (an - kn) / np.linalg.norm(an - kn), (-0.015, 0.02)))

    for name, ip, joint, end, axis, band in plan:
        ic = len(segs)
        kind = name.split()[0]

        def reweight(m, smooth):
            q = m['pos']; b = m['bones'].copy(); w = m['w0'].copy()
            dom = np.where(w >= 0.5, b[:, 0], b[:, 1])
            s = (q - joint) @ axis
            hit = (dom == ip) & (s > band[0] - 0.02)
            if not hit.any(): return 0
            wc = sm(band[0], band[1], s)
            if smooth and m.get('tri') is not None:
                zone = (dom == ip) & (s > band[0] - 0.03) & (s < band[1] + 0.03)
                W = np.where(hit, wc, 0.0)
                for _ in range(smooth):
                    Wn = (A @ W + W) / deg
                    W[zone] = Wn[zone]
                wc = W
                hit = zone | ((dom == ip) & (s >= band[1] + 0.03))
                wc[(dom == ip) & (s >= band[1] + 0.03)] = 1.0
            b[hit] = np.c_[np.full(hit.sum(), ic), np.full(hit.sum(), ip)]
            w[hit] = wc[hit]
            flip = w < 0.5
            b[flip] = b[flip][:, ::-1]; w[flip] = 1 - w[flip]
            m['bones'] = b; m['w0'] = w
            return int(hit.sum())

        n = reweight(skin, args.smooth)
        nm = sum(reweight(m, 0) for m in ms[1:] if m.get('bones') is not None)
        moved = []
        for m in ms[1:]:
            if m.get('bones') is not None or m['info']['segment'] != ip: continue
            # Talus: Schwerpunkt liegt auf dem Gelenkpunkt (Mitte des oberen Sprunggelenks), gehört zum Fuß
            if (m['pos'].mean(0) - joint) @ axis > -0.01:
                m['info']['segment'] = ic; moved.append(m['info'].get('label') or m['info']['name'])

        dom = np.where(skin['w0'] >= 0.5, skin['bones'][:, 0], skin['bones'][:, 1])
        pts = skin['pos'][dom == ic]
        q = np.percentile(pts, [2, 98], axis=0)
        d = np.linalg.norm(np.cross(pts - joint, axis), axis=1)
        parent = segs[ip]
        mm, mf = DE_LEVA[kind]
        seg = {'name': name, 'region': parent['region'], 'parent': parent['name'], 'joint': joint.tolist(), 'end': end.tolist(),
               'massMale': mm, 'massFemale': mf, 'radius': float(np.median(d)), 'capsule': kind == 'Hand',
               'boxCenter': ((q[0] + q[1]) / 2 - joint).tolist(), 'boxSize': (q[1] - q[0]).tolist()}
        parent['massMale'] = round(parent['massMale'] - mm, 4); parent['massFemale'] = round(parent['massFemale'] - mf, 4)
        if kind == 'Hand':
            parent['end'] = joint.tolist()
            # Achsen des Handgelenks: Handfläche aus dem Erbsenbein (liegt palmar auf dem Dreiecksbein), Beugeachse so, dass
            # die Beugung (Finger zur Handfläche) eine Drehung nach der rechten Hand ist; radial aus Kahnbein − Dreiecksbein
            en = 'right' if name.endswith('rechts') else 'left'
            M = {mm_['info']['name']: mm_['pos'].mean(0) for mm_ in ms[1:]}
            palm = M[f'{en} pisiform'] - M[f'{en} triquetral']
            palm -= (palm @ axis) * axis; palm /= np.linalg.norm(palm)
            flex = np.cross(axis, palm)
            radial = M[f'{en} scaphoid'] - M[f'{en} triquetral']
            seg['flexAxis'] = flex.tolist(); seg['secondAxis'] = palm.tolist(); seg['radialAxis'] = (radial / np.linalg.norm(radial)).tolist()
            print(f'  Handfläche {np.round(palm, 2)}, Beugeachse {np.round(flex, 2)}, radial {np.round(radial / np.linalg.norm(radial), 2)}')
        segs.append(seg)
        print(f'{name} (Index {ic}): Haut {n} Ecken, {int((dom == ic).sum())} dominant; Muskeln {nm} Ecken; '
              f'{len(moved)} Teile: {", ".join(sorted(moved)[:12])}{" …" if len(moved) > 12 else ""}; '
              f'Masse {mm}/{mf}, Eltern {parent["massMale"]}/{parent["massFemale"]}; Radius {seg["radius"] * 100:.1f} cm, '
              f'Box {np.round(seg["boxSize"], 3)}')

    out = [{'pos': m['pos'], 'idx': m['tri'].reshape(-1), 'short': m['info']['shortIndex'],
            'bones': m.get('bones'), 'w0': m.get('w0'), 'shapes': m['shapes']} for m in ms]
    h['meshes'] = [m['info'] for m in ms]
    B.write_bin(args.out, h, out)
    print(f'geschrieben: {args.out} ({os.path.getsize(args.out) / 1e6:.1f} MB)')


if __name__ == '__main__':
    main()

#!/usr/bin/env python3
"""Setzt den Drehpunkt der Knie in body.bin (Feld „pivot“ der Unterschenkelsegmente) auf die transepikondyläre Achse.

Das Kniegelenk des Modells liegt im Gelenkspalt (tiefster Punkt des Femurs). Die Beugeachse des Knies verläuft aber durch
die Femurkondylen, nahe der Verbindungslinie der Epikondylen (Churchill 1998: die transepikondyläre Achse nähert die
optimale Beugeachse an; Hollister 1993). Dreht das Ragdoll um den Gelenkspalt, erschlaffen die Kollateralbänder beim Beugen
um 25–45 % und das vordere Kreuzband entspannt sich bei Überstreckung — anatomisch umgekehrt. Um die Epikondylenachse
bleiben die Kollateralbänder nahezu längenkonstant und das vordere Kreuzband spannt sich bei Überstreckung, das hintere in
Beugung (siehe ligament_geometry.py --check).

Pivot = Mitte zwischen medialem und lateralem Epikondylus (äußerste Femurpunkte 0,5–6 cm über dem Gelenkspalt, wie in
add_ligaments.py), x vom Gelenk übernommen. Das Segment bleibt am Gelenkspalt verankert (Haut, Kollider); nur das
Unity-Gelenk und die Haltungsdrehungen nutzen den Pivot.

Aufruf: python3 tools/anatomy/set_knee_pivot.py --in body.bin --out body.bin
"""
import argparse, os, sys
import numpy as np

sys.path.insert(0, os.path.dirname(__file__))
import anatomy_io as aio            # noqa: E402
import build_anatomy as B           # noqa: E402


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--in', dest='inp', required=True)
    ap.add_argument('--out', required=True)
    args = ap.parse_args()
    h, ms = aio.load(args.inp)
    M = {m['info']['name']: m['pos'] for m in ms[1:]}
    for side, en, de in ((1, 'right', 'rechts'), (-1, 'left', 'links')):
        seg = next(s for s in h['segments'] if s['name'] == 'Unterschenkel ' + de)
        knee = np.array(seg['joint'])
        fem = M[f'{en} femur']
        band = fem[(fem[:, 1] < knee[1] + 0.06) & (fem[:, 1] > knee[1] + 0.005)]
        lat = side * band[:, 0]
        mid = (band[np.argmin(lat)] + band[np.argmax(lat)]) / 2
        pivot = [float(knee[0]), float(mid[1]), float(mid[2])]
        seg['pivot'] = [round(v, 5) for v in pivot]
        print(f'Knie {de}: Pivot {np.round(np.array(pivot) - knee, 4)} m gegenüber dem Gelenkspalt')
    out = [{'pos': m['pos'], 'idx': m['tri'].reshape(-1), 'short': m['info']['shortIndex'],
            'bones': m.get('bones'), 'w0': m.get('w0'), 'shapes': m['shapes']} for m in ms]
    h['meshes'] = [m['info'] for m in ms]
    B.write_bin(args.out, h, out)
    print(f'geschrieben: {args.out}')


if __name__ == '__main__':
    main()

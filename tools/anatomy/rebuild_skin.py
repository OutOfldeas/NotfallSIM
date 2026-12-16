#!/usr/bin/env python3
"""Nur die Haut in body.bin neu bauen — feiner als bisher — aus der BodyParts3D-Haut FMA7163 (95-%-Datensatz).

Die übrige Anatomie (Knochen, Organe, Muskeln, Bahnen, Gelenke) bleibt unverändert; Gewichte, Kollisionsformen,
Atmungs-Blendshapes und Unterhose werden für die neue Haut wie in build_anatomy.py berechnet.

Aufruf:  python3 tools/anatomy/rebuild_skin.py --obj /pfad/FMA7163.obj [--pitch 1.5] [--faces 160000]
Ausgabe: Assets/StreamingAssets/NotfallSIM/anatomy/body.bin (vorher als body_alt.bin gesichert, wenn --keep)
Abhängigkeiten: numpy, scipy, trimesh, scikit-image, fast-simplification
"""
import argparse, os, sys, time
import numpy as np
import trimesh

sys.path.insert(0, os.path.dirname(__file__))
import build_anatomy as B          # noqa: E402
from anatomy_io import load as load_bin   # noqa: E402

BIN = os.path.join(B.OUT, 'body.bin')


# Abstandsabfragen in Stücken (die feine Haut mit allen hautnahen Punkten sprengt sonst den Speicher)
_sd, _cp = trimesh.proximity.signed_distance, trimesh.proximity.closest_point
def _chunked(fn, n_out):
    def run(mesh, pts, step=4000):
        parts = [fn(mesh, pts[i:i + step]) for i in range(0, len(pts), step)]
        if n_out == 1: return np.concatenate(parts) if parts else np.zeros(0)
        return tuple(np.concatenate([q[k] for q in parts]) for k in range(n_out))
    return run
trimesh.proximity.signed_distance = _chunked(_sd, 1)
trimesh.proximity.closest_point = _chunked(_cp, 3)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--obj', required=True, help='FMA7163.obj aus BodyParts3D_3.0_obj_95.zip')
    ap.add_argument('--pitch', type=float, default=2.0, help='Voxelgröße der Säuberung (mm), bisher 3')
    ap.add_argument('--faces', type=int, default=150000, help='Dreiecke der fertigen Haut, bisher 60000')
    ap.add_argument('--dilate', type=int, default=4, help='Schließen von Lücken der Rohhaut (Voxel), bisher 3 bei 3 mm')
    ap.add_argument('--sigma', type=float, default=1.4, help='Glättung des Volumens (Voxel)')
    ap.add_argument('--taubin', type=int, default=20)
    ap.add_argument('--out', default=BIN)
    args = ap.parse_args()
    t0 = time.time()
    h, meshes = load_bin(BIN)
    old_skin = meshes[0]
    assert old_skin['info']['layer'] == 'skin'
    J = {j['name']: np.array(j['pos']) for j in h['joints']}

    raw = trimesh.load(args.obj, process=True)
    print(f'Rohhaut {len(raw.vertices)} Ecken, {len(raw.faces)} Dreiecke, {time.time() - t0:.0f} s')
    # Ursprung (Hüftmitte) der vorhandenen Datei: Verschiebung, die die neue Haut auf die alte legt
    rv = B.to_unity(raw.vertices)
    from scipy.spatial import cKDTree
    # Mitte des umschließenden Quaders; die Rohhaut enthält auch innere Flächen, ein Abgleich Punkt zu Punkt wäre verzerrt
    off = (rv.min(0) + rv.max(0)) / 2 - (old_skin['pos'].min(0) + old_skin['pos'].max(0)) / 2
    tree = cKDTree(old_skin['pos'])
    print(f'Ursprung {np.round(off, 4)} m')
    del rv, tree

    skin_bp = B.clean_skin(raw, pitch=args.pitch, faces=args.faces, dilate=args.dilate, sigma=args.sigma, taubin=args.taubin)
    sv = B.to_unity(skin_bp.vertices) - off
    skin = trimesh.Trimesh(sv, B.orient_outward(sv, np.asarray(skin_bp.faces)), process=False)
    assert skin.volume > 0, 'Haut falsch orientiert'
    dd, _ = cKDTree(old_skin['pos']).query(skin.vertices[::10])
    print(f'Abstand neue zu alter Haut: Median {np.median(dd) * 1000:.1f} mm, 95 % {np.percentile(dd, 95) * 1000:.1f} mm')
    others = np.vstack([m['pos'] for m in meshes[1:] if m['info']['layer'] in ('bone', 'organ', 'muscle')])
    skin, n_near = B.inflate_skin(skin, others)
    print(f'Haut {len(skin.vertices)} Ecken, {len(skin.faces)} Dreiecke (an {n_near} hautnahen Punkten geprüft), {time.time() - t0:.0f} s')

    p = skin.vertices
    radii = B.segment_radii(p, J)
    bones_idx, w = B.skin_weights(p, J, radii)
    dominant = bones_idx[:, 0]
    for k, (name, region, parent, a_, b_, mm, mf) in enumerate(B.SEGMENTS):
        pts = p[dominant == k]
        A = J[a_]
        q = np.percentile(pts, [3, 97], axis=0)
        s = h['segments'][k]
        assert s['name'] == name
        s.update({'radius': radii[name] * 0.92, 'boxCenter': ((q[0] + q[1]) / 2 - A).tolist(), 'boxSize': (q[1] - q[0]).tolist()})

    n = skin.vertex_normals
    sm = B.smoothstep
    def band(y, a, b): return sm(a - 0.03, a + 0.03, y) * (1 - sm(b - 0.03, b + 0.03, y))
    front = np.clip(n[:, 2], 0, 1) ** 0.7
    chest = band(p[:, 1], J['T12/L1'][1] - 0.02, J['C7/T1'][1] - 0.04) * front * (w[:, 0] * (dominant == 2) + 0.3 * (dominant == 1))
    side = sm(-0.03, 0.03, p[:, 0])
    belly = band(p[:, 1], J['L4/L5'][1] - 0.06, J['T12/L1'][1] + 0.02) * front * ((dominant == 1) | (dominant == 0))
    shapes = {'AtmungThoraxRechts': n * (chest * side * 0.009)[:, None], 'AtmungThoraxLinks': n * (chest * (1 - side) * 0.009)[:, None],
              'AtmungAbdomen': n * (belly * 0.012)[:, None]}
    assert list(shapes) == old_skin['info']['blendShapes']

    fc = skin.faces; fcen = p[fc].mean(1)
    hy = J['Hüftmitte'][1]
    face_dom = dominant[fc].max(1)
    arm = (face_dom >= 4) & (face_dom <= 7)
    shorts = (fcen[:, 1] < hy + 0.10) & (fcen[:, 1] > hy - 0.17) & (np.abs(fcen[:, 0]) < 0.24) & ~arm
    faces = np.vstack([fc[~shorts], fc[shorts]])
    short = len(p) < 65535
    e = h['meshes'][0]
    e.update({'vertexCount': int(len(p)), 'indexCount': int(faces.size), 'shortIndex': short,
              'submeshes': [int(fc[~shorts].size), int(fc[shorts].size)]})
    h['modelHeight'] = float(p[:, 1].max() - p[:, 1].min())
    h['floorY'] = float(p[:, 1].min())
    out = [{'pos': p, 'idx': faces.reshape(-1), 'short': short, 'bones': bones_idx, 'w0': w[:, 0], 'shapes': list(shapes.values())}]
    for m in meshes[1:]:
        out.append({'pos': m['pos'], 'idx': m['tri'].reshape(-1), 'short': m['info']['shortIndex'],
                    'bones': m.get('bones'), 'w0': m.get('w0'), 'shapes': m['shapes']})
    B.write_bin(args.out, h, out)
    print(f'geschrieben: {args.out} ({os.path.getsize(args.out) / 1e6:.1f} MB), Modellhöhe {h["modelHeight"]:.4f} m, {time.time() - t0:.0f} s')


if __name__ == '__main__':
    main()

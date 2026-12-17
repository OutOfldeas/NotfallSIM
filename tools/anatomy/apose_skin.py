#!/usr/bin/env python3
"""Haut in body.bin neu bauen — in leicht abgespreizter Haltung (A-Pose) und danach exakt in die Ruhehaltung
zurückgerechnet.

Warum: In BodyParts3D liegen die Oberarme am Rumpf und die Oberschenkel aneinander. Schon die Rohhaut (FMA7163) ist
dort verwachsen: In Achselhöhe umschließt eine einzige Kontur Arm und Rumpf. Eine daraus gebaute Haut reißt beim
Abspreizen als Segel auf; nachträgliches Schneiden und Flicken (separate_limbs.py) hinterlässt Beulen und Stufen,
weil die vorhandene Haut dort die Form der Verwachsung hat.

Vorgehen (wie bei Spielfiguren, die in A-Pose modelliert werden):
 1. Gefülltes Körpervolumen aus der Rohhaut (wie build_anatomy.clean_skin), in Unity-Koordinaten.
 2. Jeder Voxel gehört zur Gruppe (Rumpf, Arm rechts/links, Bein rechts/links), deren Gewebe (Knochen, Muskeln,
    Organe, Bahnen aus body.bin) am nächsten liegt.
 3. Kontaktzone (unterhalb der Achsel bzw. des Damms, wo beide Gruppen nah sind): jede Seite endet in der
    Weichteildicke, die an ihrer freien Seite gemessen wird (Median je Höhe) — der Oberarm wird innen rund, die
    Brustwand glatt.
 4. Voxel mit den Hautgewichten (build_anatomy.skin_weights; in der Kontaktzone hart der eigenen Gruppe) in die
    A-Pose bewegen (Arme 30° abgespreizt, Beine 10°), dort Oberfläche bilden, vereinfachen, glätten.
 5. Jede Hautecke übernimmt Gewichte des nächsten bewegten Voxels und wird mit der Umkehrung der gemischten
    Transformation in die Ruhehaltung zurückgerechnet: Die Figur sieht in Ruhehaltung aus wie bisher und in der A-Pose
    genau wie die dort gebaute Haut.
Gelenke, Kollisionsformen und Massen (Kopf von body.bin) bleiben unverändert — die Physik ändert sich nicht.

Aufruf:  python3 tools/anatomy/apose_skin.py --obj /pfad/FMA7163.obj --in body.bin --inner body.bin --out body.bin
Abhängigkeiten: numpy, scipy, trimesh, scikit-image, fast-simplification
"""
import argparse, os, sys, time, gc
import numpy as np
import trimesh
from scipy import ndimage
from scipy.spatial import cKDTree
from skimage import measure
import fast_simplification

sys.path.insert(0, os.path.dirname(__file__))
import build_anatomy as B          # noqa: E402
from anatomy_io import load as load_bin   # noqa: E402

BIN = os.path.join(B.OUT, 'body.bin')
# Muskeln, deren Bauch auf dem Rumpf liegt, auch wenn sie am Oberarm/Oberschenkel ansetzen: zählen für die Zuordnung der
# Voxel zum Rumpf (sonst hängen die Achselfalten als Lappen am abgespreizten Arm)
TRUNK_BELLY = ('latissimus', 'pectoralis major', 'pectoralis minor', 'teres major', 'teres minor', 'subscapularis',
               'infraspinatus', 'supraspinatus', 'serratus', 'trapezius', 'rhomboid', 'gluteus')
FOLD = ('latissimus', 'teres major', 'pectoralis major')   # bilden die Achselfalten: Haut darüber mischt Rumpf und Arm
GROUPS = ('rumpf', 'arm rechts', 'arm links', 'bein rechts', 'bein links')

_sd, _cp = trimesh.proximity.signed_distance, trimesh.proximity.closest_point
def _chunked(fn, n_out):
    def run(mesh, pts, step=None):
        step = step or max(500, int(4000 * 60000 / max(len(mesh.faces), 1)))
        parts = [fn(mesh, pts[i:i + step]) for i in range(0, len(pts), step)]
        if n_out == 1: return np.concatenate(parts) if parts else np.zeros(0)
        return tuple(np.concatenate([q[k] for q in parts]) for k in range(n_out))
    return run
trimesh.proximity.signed_distance = _chunked(_sd, 1)
trimesh.proximity.closest_point = _chunked(_cp, 3)


def group_of(segname):
    if segname.startswith(('Oberarm', 'Unterarm')): return GROUPS.index('arm ' + segname.split()[-1])
    if segname.startswith(('Oberschenkel', 'Unterschenkel')): return GROUPS.index('bein ' + segname.split()[-1])
    return 0


def rot(axis, deg):
    a = np.radians(deg); x, y, z = np.asarray(axis, float) / np.linalg.norm(axis); c, s = np.cos(a), np.sin(a); C = 1 - c
    return np.array([[c + x * x * C, x * y * C - z * s, x * z * C + y * s], [y * x * C + z * s, c + y * y * C, y * z * C - x * s],
                     [z * x * C - y * s, z * y * C + x * s, c + z * z * C]])


def inflate_capped(skin_tm, points, margin=0.0015, radius=0.015, rounds=3, cap=0.006, ignore=0.015):
    """Wie build_anatomy.inflate_skin, aber höchstens cap je Runde und ohne Punkte, die mehr als ignore außerhalb liegen
    (dort ist das Vorzeichen des Abstands an Selbstberührungen der Haut unzuverlässig; einzelne Ausreißer schoben die
    Haut sonst um mehrere Zentimeter)."""
    v = skin_tm.vertices.copy()
    near = cKDTree(v).query(points)[0] < 0.02
    pts = points[near]
    for _ in range(rounds):
        tm = trimesh.Trimesh(v, skin_tm.faces, process=False)
        sd = trimesh.proximity.signed_distance(tm, pts)
        out = (sd < margin) & (sd > -ignore)
        if not out.any(): break
        c, _, _ = trimesh.proximity.closest_point(tm, pts[out])
        push = np.minimum(margin - sd[out], cap)
        tree = cKDTree(v); vn = tm.vertex_normals
        disp = np.zeros(len(v))
        for ci, pu in zip(c, push):
            idx = tree.query_ball_point(ci, radius)
            if not idx: continue
            dd = np.linalg.norm(v[idx] - ci, axis=1) / radius
            disp[idx] = np.maximum(disp[idx], pu * (1 - B.smoothstep(0, 1, dd)) * 1.2)
        v = v + vn * disp[:, None]
    return trimesh.Trimesh(v, skin_tm.faces, process=False), int(near.sum())


def cut_levelset(P, F, fval, bones, w0, shapes, labs):
    """Dreiecke entlang fval = 0 aufschneiden (neue Ecken auf den Kanten, Gewichte/Blendshapes interpoliert bzw. vom
    näheren Endpunkt): ergibt eine glatte Grenzlinie statt einer Zickzackkante aus ganzen Dreiecken."""
    fv = fval.copy(); fv[np.abs(fv) < 1e-7] = 1e-7
    newP, newB, newW, newS, newL = [], [], [], [], []
    edge_id = {}
    def vert_on(a, b):
        key = (min(a, b), max(a, b))
        if key in edge_id: return edge_id[key]
        t = fv[a] / (fv[a] - fv[b])
        newP.append(P[a] + t * (P[b] - P[a]))
        near = a if t < 0.5 else b
        newB.append(bones[near]); newW.append(w0[near]); newL.append(labs[near])
        newS.append([sh[a] + t * (sh[b] - sh[a]) for sh in shapes])
        edge_id[key] = len(P) + len(newP) - 1
        return edge_id[key]
    out = []
    sg = fv[F] > 0
    mixed = sg.any(1) & ~sg.all(1)
    for tri, sgn in zip(F[mixed], sg[mixed]):
        # die einzelne Ecke (anderes Vorzeichen) nach vorn drehen
        i = int(np.nonzero(sgn != (sgn.sum() >= 2))[0][0])
        a, b, c = tri[i], tri[(i + 1) % 3], tri[(i + 2) % 3]
        ab, ac = vert_on(a, b), vert_on(a, c)
        out += [[a, ab, ac], [ab, b, c], [ab, c, ac]]
    F2 = np.vstack([F[~mixed], np.array(out, dtype=F.dtype).reshape(-1, 3)])
    if not newP: return P, F, bones, w0, shapes, labs
    P2 = np.vstack([P, newP]); B2 = np.vstack([bones, newB]); W2 = np.r_[w0, newW]; L2 = np.r_[labs, newL]
    S2 = [np.vstack([sh, np.array([ns[k] for ns in newS])]) for k, sh in enumerate(shapes)]
    return P2, F2, B2, W2, S2, L2


def solid_volume(V, F, pitch, dilate):
    """Gefülltes Volumen (wie build_anatomy.clean_skin bis vor dem Glätten); V in m, Achse 1 = oben."""
    lo = V.min(0) - 4 * pitch
    edges = np.unique(np.sort(np.vstack([F[:, [0, 1]], F[:, [1, 2]], F[:, [2, 0]]]), axis=1), axis=0)
    mid = (V[edges[:, 0]] + V[edges[:, 1]]) / 2
    idx = np.vstack([np.floor((V - lo) / pitch), np.floor((mid - lo) / pitch)]).astype(int)
    del mid, edges
    g = np.zeros(idx.max(0) + 8, bool)
    g[idx[:, 0], idx[:, 1], idx[:, 2]] = True
    g = ndimage.binary_dilation(g, iterations=dilate)
    f = ndimage.binary_fill_holes(g)
    for k in range(g.shape[1]): f[:, k, :] |= ndimage.binary_fill_holes(g[:, k, :])
    for k in range(g.shape[0]): f[k, :, :] |= ndimage.binary_fill_holes(g[k, :, :])
    for k in range(g.shape[2]): f[:, :, k] |= ndimage.binary_fill_holes(g[:, :, k])
    del g
    f = ndimage.binary_closing(f, structure=np.ones((1, 3, 1), bool), iterations=3)
    f = ndimage.binary_fill_holes(f)
    f = ndimage.binary_erosion(f, iterations=dilate)
    f = ndimage.binary_opening(f, iterations=1)
    return f, lo


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--obj', required=True, help='FMA7163.obj aus BodyParts3D_3.0_obj_95.zip')
    ap.add_argument('--in', dest='inp', default=BIN, help='body.bin, deren Kopf (Gelenke, Kollisionsformen) bleibt')
    ap.add_argument('--inner', default=None, help='body.bin, aus der die innere Anatomie übernommen wird (Standard: --in)')
    ap.add_argument('--out', default=BIN)
    ap.add_argument('--pitch', type=float, default=3.0, help='Voxelgröße (mm)')
    ap.add_argument('--dilate', type=int, default=3)
    ap.add_argument('--sigma', type=float, default=1.0)
    ap.add_argument('--faces', type=int, default=60000)
    ap.add_argument('--taubin', type=int, default=12)
    ap.add_argument('--arm', type=float, default=30.0, help='Abspreizen der Arme in der Bau-Haltung (Grad)')
    ap.add_argument('--leg', type=float, default=10.0, help='Abspreizen der Beine in der Bau-Haltung (Grad)')
    ap.add_argument('--axilla', type=float, default=0.06, help='Kontaktzone beginnt so weit unter dem Schultergelenk (m)')
    ap.add_argument('--perineum', type=float, default=0.0, help='Kontaktzone der Beine beginnt so weit unter der Hüftmitte (m)')
    ap.add_argument('--contact', type=float, default=0.05, help='Kontaktzone: Abstand zum Gewebe der anderen Gruppe (m)')
    ap.add_argument('--fold-depth', type=float, default=0.06, help='Unterkante der Achselfalten unterhalb des Kontaktbeginns (m)')
    ap.add_argument('--weight-smooth', type=int, default=20, help='Glättungsschritte der Gewichte über die Haut')
    ap.add_argument('--debug', default=None)
    ap.add_argument('--no-inflate', action='store_true')
    ap.add_argument('--apose-out', default=None, help='zusätzlich die Haut in A-Pose als .ply speichern')
    args = ap.parse_args()
    t0 = time.time()
    pitch = args.pitch / 1000.0
    h, meshes = load_bin(args.inp)
    inner_meshes = load_bin(args.inner)[1] if args.inner else meshes
    old = meshes[0]; assert old['info']['layer'] == 'skin'
    segs = h['segments']; names = [s['name'] for s in segs]
    assert 'Hals' not in names, ('Eingabe hat schon das Halssegment: die Hautgewichte hier kennen nur die Segmente von '
                                 'build_anatomy.py — mit einer body.bin ohne Hals bauen und danach tools/anatomy/add_neck.py laufen lassen')
    J = {j['name']: np.array(j['pos']) for j in h['joints']}
    seg_group = np.array([group_of(n) for n in names])
    radii = B.segment_radii(old['pos'], J)

    # 1. Volumen
    raw = trimesh.load(args.obj, process=True)
    V = B.to_unity(raw.vertices); F = np.asarray(raw.faces)
    off = (V.min(0) + V.max(0)) / 2 - (old['pos'].min(0) + old['pos'].max(0)) / 2
    V -= off
    del raw; gc.collect()
    f, lo = solid_volume(V, F, pitch, args.dilate)
    if args.pitch < 3.0:
        # Löcher der Rohhaut (kastenförmige Lücken an den Oberschenkeln) schließen sich erst bei 3 mm: das 3-mm-Volumen,
        # um eine feine Voxelbreite verkleinert, darunterlegen — feine Details bleiben, die Löcher werden gefüllt
        fc_, loc_ = solid_volume(V, F, 0.003, 3)
        ii = np.indices(f.shape).reshape(3, -1).T
        src = np.floor((lo + (ii + 0.5) * pitch - loc_) / 0.003).astype(int)
        ok = np.all((src >= 0) & (src < fc_.shape), axis=1)
        full = np.zeros(f.size, bool); full[ok] = fc_[tuple(src[ok].T)]; full = full.reshape(f.shape)
        sup = ndimage.binary_erosion(full, iterations=1)
        # tiefe Löcher (mehr als zwei feine Voxel unter der 3-mm-Fläche): dort das volle 3-mm-Volumen
        deep = ndimage.binary_erosion(full, iterations=2) & ~f
        region = ndimage.binary_dilation(deep, iterations=4)
        print(f'Stütze aus dem 3-mm-Volumen: {int((sup & ~f).sum())} Voxel ergänzt, {int(deep.sum())} in tiefen Löchern')
        f |= sup | (full & region)
        del fc_, ii, src, ok, sup, full, deep, region
    del V, F; gc.collect()
    print(f'Volumen {f.shape}, {f.sum()} Voxel, {time.time() - t0:.0f} s', flush=True)

    # 2. Gruppen nach nächstem Gewebe
    dist = np.full((len(GROUPS),) + f.shape, np.inf, np.float32)
    fold = np.ones(f.shape, bool)
    for m in inner_meshes[1:]:
        # schematische Bahnen (Gefäße, Nerven) laufen durch die Übergänge — nicht für die Zuordnung
        if m['info']['layer'] in ('skin', 'artery', 'vein', 'nerve'): continue
        if m.get('bones') is not None:
            dom = np.where(m['w0'] >= 0.5, m['bones'][:, 0], m['bones'][:, 1]); gr = seg_group[dom]
            if any(k_ in m['info']['name'].lower() for k_ in TRUNK_BELLY) and 'pronator' not in m['info']['name']:
                # Bauch am Rumpf, nur der Ansatz innerhalb des Oberarmquerschnitts gehört zum Arm
                gr = np.zeros_like(gr)
                for side, gi in (('rechts', 1), ('links', 2)):
                    A_, B_ = J['Schulter ' + side], J['Ellbogen ' + side]; ab = B_ - A_
                    t_ = np.clip((m['pos'] - A_) @ ab / (ab @ ab), 0, 1)
                    d_ = np.linalg.norm(m['pos'] - (A_ + t_[:, None] * ab), axis=1)
                    gr[(d_ < 0.8 * radii['Oberarm ' + side]) & (t_ > 0.05)] = gi
        else:
            gr = np.full(len(m['pos']), seg_group[m['info']['segment']])
        tri_ = m['tri']
        pts = np.vstack([m['pos'], m['pos'][tri_].mean(1)])
        gr = np.r_[gr, gr[tri_[:, 0]]]
        ii = np.floor((pts - lo) / pitch).astype(int)
        ok = np.all((ii >= 0) & (ii < f.shape), axis=1)
        for g in range(len(GROUPS)):
            s = ok & (gr == g)
            dist[g][tuple(ii[s].T)] = 0
        if any(k_ in m['info']['name'].lower() for k_ in FOLD):
            fold[tuple(ii[ok].T)] = False
    for g in range(len(GROUPS)):
        dist[g] = ndimage.gaussian_filter(ndimage.distance_transform_edt(dist[g] != 0).astype(np.float32) * pitch, 1.5)
    label = np.argmin(dist, axis=0).astype(np.int8)
    # Äußeres Genitale: ohne inneres Gewebe, vor dem Damm zwischen den Oberschenkeln — gehört zum Becken
    yy = lo[1] + (np.arange(f.shape[1]) + 0.5) * pitch
    xx = lo[0] + (np.arange(f.shape[0]) + 0.5) * pitch; zz = lo[2] + (np.arange(f.shape[2]) + 0.5) * pitch
    py0 = J['Hüftmitte'][1]
    genital = (f & (np.abs(xx)[:, None, None] < 0.05) & (yy[None, :, None] < py0 + 0.02) & (yy[None, :, None] > py0 - 0.25)
               & (zz[None, None, :] > J['Hüftmitte'][2] - 0.01) & (dist.min(0) > 0.02))
    genital = ndimage.binary_dilation(genital, iterations=2) & f & (np.abs(xx)[:, None, None] < 0.05) & (zz[None, None, :] > J['Hüftmitte'][2] - 0.02)
    label[genital] = 0
    print(f'Genitale: {int(genital.sum())} Voxel zum Becken')
    dfold = ndimage.distance_transform_edt(fold).astype(np.float32) * pitch
    del fold
    print(f'Gruppen bestimmt, {time.time() - t0:.0f} s', flush=True)

    # Koordinaten der Voxelmitten
    yy = lo[1] + (np.arange(f.shape[1]) + 0.5) * pitch
    sy = min(J['Schulter rechts'][1], J['Schulter links'][1]) - args.axilla
    py = J['Hüftmitte'][1] - args.perineum
    ycol = yy[None, :, None]

    # 3. Kontaktzone: jede Seite endet in ihrer Weichteildicke
    surf = f & ~ndimage.binary_erosion(f)
    nb = 60
    ybins = np.clip(((yy - yy[0]) / (yy[-1] - yy[0]) * nb).astype(int), 0, nb - 1)
    keep = f.copy()
    for g in range(len(GROUPS)):
        # verwachsen sind nur Oberarm–Rumpf und Oberschenkel–Oberschenkel (Rumpf–Bein ist echte Verbindung)
        others = {0: [1, 2], 1: [0], 2: [0], 3: [4], 4: [3]}[g]
        d_other = np.min(dist[others], axis=0)
        limit_y = sy if g in (1, 2) else py if g in (3, 4) else sy
        lowmask = ycol < limit_y
        if g == 0:
            # Rumpf: Kontakt zu Armen (unter der Achsel) und Beinen (unter dem Damm)
            d_arm = np.minimum(dist[1], dist[2]); d_leg = np.minimum(dist[3], dist[4])
            contact = (label == 0) & f & (d_arm < args.contact) & (ycol < sy)
            free = surf & (label == 0) & (d_arm > 2 * args.contact) & (d_leg > 2 * args.contact)
        elif g in (1, 2):
            # Arm: unterhalb der Achsel alles, was dicker ist als an der freien Seite (Platten der früheren Verwachsung
            # hängen sonst als Lappen am hinteren Oberarm, auch wenn sie weiter als 5 cm vom Rumpfgewebe liegen)
            contact = (label == g) & f & lowmask
            free = surf & (label == g) & (d_other > 2 * args.contact)
        else:
            contact = (label == g) & f & (d_other < args.contact) & lowmask
            free = surf & (label == g) & (d_other > 2 * args.contact)
        q = 90 if g in (0, 1, 2) else 50
        thick = np.full(nb, np.nan)
        fy = np.nonzero(free)[1]
        dg = dist[g][free]
        for b in range(nb):
            sel = ybins[fy] == b
            if sel.sum() > 30: thick[b] = np.percentile(dg[sel], q)
        if np.isnan(thick).all(): continue
        idx_ok = np.nonzero(np.isfinite(thick))[0]
        thick = np.interp(np.arange(nb), idx_ok, thick[idx_ok])
        thick = ndimage.uniform_filter1d(thick, 5)
        ramp = B.smoothstep(limit_y - 0.08, limit_y, yy)[None, :, None] * 0.06
        tcol = thick[ybins][None, :, None] + ramp
        # zum Rand der Kontaktzone hin stufenlos: je weiter vom Gewebe der anderen Gruppe, desto mehr Weichteil bleibt
        d_near = d_arm if g == 0 else d_other
        edge = B.smoothstep(0.5 * args.contact, args.contact, d_near) * 0.06 if g not in (1, 2) else 0.0
        cut = contact & (dist[g] > tcol + 0.003 + edge)
        keep &= ~cut
        print(f'{GROUPS[g]}: Weichteildicke {np.nanmin(thick) * 1000:.0f}–{np.nanmax(thick) * 1000:.0f} mm, '
              f'{int(cut.sum())} Voxel der Kontaktzone entfernt', flush=True)
        del d_other, contact, free, cut
    # Löcher je Gruppe schließen (Inneres dicker Muskeln liegt weiter als die Weichteildicke vom nächsten Gewebepunkt)
    for g in range(len(GROUPS)):
        mg = keep & (label == g)
        filled = ndimage.binary_fill_holes(mg) & f & (label == g)
        keep |= filled
    del surf
    gc.collect()
    if args.debug:
        np.savez_compressed(args.debug, f=f, label=label, keep=keep, lo=lo, pitch=pitch, sy=sy,
                            d0=dist[0].astype(np.float16), d1=dist[1].astype(np.float16), dfold=dfold.astype(np.float16))

    # 4. Gewichte der Voxel, in der Kontaktzone hart der eigenen Gruppe
    vox = np.argwhere(keep).astype(np.int32)
    P = lo + (vox + 0.5) * pitch
    lab = label[tuple(vox.T)]
    dist_v = dist[:, vox[:, 0], vox[:, 1], vox[:, 2]]      # G×N
    dist_v[lab, np.arange(len(lab))] = np.inf
    dother_v = dist_v.min(0)
    darm_v = np.minimum(dist[1][tuple(vox.T)], dist[2][tuple(vox.T)])
    dfold_v = dfold[tuple(vox.T)]
    gen_v = genital[tuple(vox.T)]
    del dist, label, keep, f, dist_v, dfold, genital
    gc.collect()
    bones = np.zeros((len(P), 2), np.uint8); w = np.zeros(len(P))
    for i in range(0, len(P), 400000):
        b_, w_ = B.skin_weights(P[i:i + 400000], J, radii)
        bones[i:i + 400000] = b_; w[i:i + 400000] = w_[:, 0]
    def seg_for(g, y):
        if g in (1, 2):
            side = GROUPS[g].split()[-1]
            return np.where(y > J['Ellbogen ' + side][1], names.index('Oberarm ' + side), names.index('Unterarm ' + side))
        if g in (3, 4):
            side = GROUPS[g].split()[-1]
            return np.where(y > J['Knie ' + side][1], names.index('Oberschenkel ' + side), names.index('Unterschenkel ' + side))
        return np.select([y > J['C7/T1'][1], y > J['T12/L1'][1], y > J['L4/L5'][1]],
                         [names.index('Kopf'), names.index('Thorax'), names.index('Abdomen')], names.index('Becken'))
    # Anteil einer fremden Gruppe stufenlos ausblenden: unterhalb der Achsel bzw. des Damms und nahe am Gewebe der
    # fremden Gruppe (Kontaktzone) auf null, weit weg und oberhalb unverändert — Mischungen innerhalb der Gruppe
    # (Ellbogen, Knie, Wirbelsäule) bleiben. Sprünge in den Gewichten würden die Haut beim Bewegen aufreißen.
    sm = B.smoothstep
    d_oth = dother_v
    # k je fremdem Segment: Arm↔Rumpf unterhalb der Achsel aus (außer Achselfalten); Rumpf↔Bein ist eine echte
    # Verbindung (Leiste, Gesäß) und bleibt weich — außer am äußeren Genitale, das fest am Becken hängt
    # Arm: Rumpfanteil läuft aus, wo der Zuschnitt voll greift (Lücke). Rumpf: Armanteil nur in der Achselkuppel
    # (oberhalb des Kontaktbeginns) und an den Falten — sonst bekäme die seitliche Brustwand Armgewicht, nur weil sie
    # nahe an der Armachse liegt (Querfalte am Pectoralis-Unterrand)
    k_arm = np.where(lab == 0, sm(sy - 0.02, sy + 0.02, P[:, 1]), sm(sy - 0.09, sy - 0.05, P[:, 1]))
    ylow_fold = sy - args.fold_depth
    # nur die Falte selbst (nahe am Arm), nicht der ganze Muskelbauch von Pectoralis/Latissimus
    k_arm = np.maximum(k_arm, (1 - sm(0.012, 0.03, dfold_v)) * sm(ylow_fold - 0.02, ylow_fold + 0.02, P[:, 1])
                       * (1 - sm(0.03, 0.07, darm_v)) * np.isin(lab, (0, 1, 2)))
    k_leg = np.where(gen_v, 0.0, 1.0)
    def kfor(bn):
        fg = seg_group[bn]
        return np.where(np.isin(fg, (1, 2)) | np.isin(lab, (1, 2)), k_arm, np.where(np.isin(fg, (3, 4)) & (lab == 0), k_leg, 1.0))
    k0 = kfor(bones[:, 0]); k1 = kfor(bones[:, 1])
    k = np.minimum(k0, k1)
    g0 = seg_group[bones[:, 0]] == lab; g1 = seg_group[bones[:, 1]] == lab
    w0f = np.where(g0, w, w * k0); w1f = np.where(g1, 1 - w, (1 - w) * k1)
    tot = w0f + w1f
    none = tot < 1e-6
    fallback = np.zeros(len(P), np.int32)
    for g in range(len(GROUPS)):
        s_ = lab == g
        fallback[s_] = seg_for(g, P[s_, 1])
    w = np.where(none, 1.0, w0f / np.maximum(tot, 1e-9))
    bones[none] = fallback[none, None]
    hard = (k < 0.5) & ~(g0 & g1)
    kvox = k
    # Muskeln unter den Achselfalten und am Rumpf mit Ansatz am Arm bewegen sich wie das Gewebe um sie: Gewichte des
    # nächsten Voxels (sonst stoßen Teile des Latissimus beim Abspreizen durch die Haut)
    vtree = cKDTree(P)
    n_m = 0
    for mm in inner_meshes[1:]:
        if mm.get('bones') is None: continue
        if True:   # alle gewichteten Muskeln: wie das Gewebe um sie
            _, j_ = vtree.query(mm['pos'])
            mm['bones'] = bones[j_].copy(); mm['w0'] = w[j_].copy(); n_m += len(j_)
    print(f'Muskeln: {n_m} Ecken mit den Gewichten des umgebenden Gewebes')
    print(f'Gewichte: {len(P)} Voxel, {hard.sum()} hart der eigenen Gruppe, {time.time() - t0:.0f} s', flush=True)

    # Transformation je Segment in der Bau-Haltung
    T = [(np.eye(3), np.zeros(3)) for _ in segs]
    def chain(name, R):
        Jn = np.array(segs[names.index(name)]['joint'])
        for k, s in enumerate(segs):
            if s['name'] == name or s['parent'] == name: T[k] = (R, Jn - R @ Jn)
    chain('Oberarm rechts', rot([0, 0, 1], args.arm)); chain('Oberarm links', rot([0, 0, 1], -args.arm))
    chain('Oberschenkel rechts', rot([0, 0, 1], args.leg)); chain('Oberschenkel links', rot([0, 0, 1], -args.leg))
    Ms = np.array([np.c_[R, t] for R, t in T])     # S×3×4

    def blend(bn, ww):
        return ww[:, None, None] * Ms[bn[:, 0]] + (1 - ww)[:, None, None] * Ms[bn[:, 1]]

    # Voxel bewegen (8 Unterpunkte je Voxel gegen Lücken) und in ein neues Gitter eintragen
    sub = (np.array(np.meshgrid([-0.25, 0.25], [-0.25, 0.25], [-0.25, 0.25], indexing='ij')).reshape(3, -1).T) * pitch
    Q = np.einsum('nij,nj->ni', blend(bones, w), np.c_[P, np.ones(len(P))])
    lo2 = lo + (np.floor((Q.min(0) - lo) / pitch) - 6) * pitch      # am Ausgangsgitter ausgerichtet: Unbewegtes bleibt exakt
    hi2 = Q.max(0) + 6 * pitch
    shape2 = np.ceil((hi2 - lo2) / pitch).astype(int) + 1
    g2 = np.zeros(shape2, bool)
    for i in range(0, len(P), 300000):
        M = blend(bones[i:i + 300000], w[i:i + 300000])
        for s in sub:
            q = np.einsum('nij,nj->ni', M, np.c_[P[i:i + 300000] + s, np.ones(len(M))])
            ii = np.floor((q - lo2) / pitch).astype(int)
            g2[tuple(ii.T)] = True
    del P, vtree
    gc.collect()
    g2 = ndimage.binary_closing(g2, iterations=1)
    g2 = ndimage.binary_fill_holes(g2)
    print(f'A-Pose-Volumen {g2.shape}, {g2.sum()} Voxel, {time.time() - t0:.0f} s', flush=True)

    s = ndimage.gaussian_filter(g2.astype(np.float32), args.sigma)
    del g2; gc.collect()
    verts, tri, _, _ = measure.marching_cubes(s, 0.5)
    del s; gc.collect()
    m = trimesh.Trimesh(verts * pitch + lo2, tri)
    m = max(m.split(only_watertight=False), key=lambda x: len(x.faces))
    if m.volume < 0: m.invert()      # Normalen außen VOR dem Vereinfachen (es verwirft Kanten, die Flächen umklappen)
    # in Millimetern vereinfachen: fast_simplification arbeitet mit absoluten Fehlerschwellen (in Metern zu grob)
    pv, fc = fast_simplification.simplify(m.vertices * 1000.0, m.faces, target_reduction=max(0.0, 1 - args.faces / len(m.faces)))
    m = trimesh.Trimesh(pv / 1000.0, fc)
    trimesh.smoothing.filter_taubin(m, iterations=args.taubin)
    Sa = np.asarray(m.vertices); Fa = B.orient_outward(Sa, np.asarray(m.faces))
    if args.apose_out:
        trimesh.Trimesh(Sa, Fa, process=False).export(args.apose_out)
    print(f'Haut in A-Pose: {len(Sa)} Ecken, {len(Fa)} Dreiecke, {time.time() - t0:.0f} s', flush=True)

    # Haut in der A-Pose über die (mitbewegte) innere Anatomie heben
    inner_pts = []; inner_names = []
    for mm in inner_meshes[1:]:
        if mm['info']['layer'] in ('skin', 'artery', 'vein', 'nerve'): continue
        X = mm['pos']
        if mm.get('bones') is not None:
            Mi = blend(mm['bones'], mm['w0'])
        else:
            Mi = np.broadcast_to(Ms[mm['info']['segment']], (len(X), 3, 4))
        inner_pts.append(np.einsum('nij,nj->ni', Mi, np.c_[X, np.ones(len(X))]))
        inner_names.extend([mm['info']['label']] * len(X))
    inner_pts = np.vstack(inner_pts)
    if args.no_inflate:
        sk_a, n_near = trimesh.Trimesh(Sa, Fa, process=False), 0
    else:
        sk_a, n_near = inflate_capped(trimesh.Trimesh(Sa, Fa, process=False), inner_pts)
    if args.debug:
        sdq = trimesh.proximity.signed_distance(trimesh.Trimesh(Sa, Fa, process=False), inner_pts[::3])
        bad = inner_pts[::3][sdq < -0.005]
        np.save(args.debug + '.out.npy', bad)
        from collections import Counter
        nm = np.array(inner_names)[::3][sdq < -0.005]
        print(Counter(nm).most_common(12))
        print(f'A-Pose: {len(bad)} innere Punkte >5 mm außerhalb der Haut (vor dem Heben)')
    moved_a = np.linalg.norm(np.asarray(sk_a.vertices) - Sa, axis=1)
    Sa = np.asarray(sk_a.vertices)
    print(f'A-Pose: Haut an {n_near} nahen inneren Punkten geprüft, {(moved_a > 1e-5).sum()} Ecken gehoben (max {moved_a.max() * 1000:.1f} mm)')
    del inner_pts
    if args.apose_out:
        trimesh.Trimesh(Sa, Fa, process=False).export(args.apose_out)

    # 5. Gewichte vom nächsten bewegten Voxel, zurück in die Ruhehaltung
    tree = cKDTree(Q)
    _, nn = tree.query(Sa, k=8)
    # Mehrheit der Gruppe unter den 8 Nachbarn, dann Gewichte des nächsten Nachbarn dieser Gruppe
    labs = lab[nn]
    maj = np.array([np.bincount(r, minlength=len(GROUPS)).argmax() for r in labs])
    first = np.argmax(labs == maj[:, None], axis=1)
    src = nn[np.arange(len(Sa)), first]
    vb = bones[src].copy(); vw = w[src].copy(); vlab = lab[src]
    # Gewichte über die Haut (in A-Pose: Arm und Rumpf nur über die Achselkuppel verbunden) glätten: Sprünge zwischen
    # Nachbarecken würden beim Zurückrechnen und jeder anderen Haltung Falten und Risse erzeugen
    nS = len(segs)
    W = np.zeros((len(Sa), nS))
    np.add.at(W, (np.arange(len(Sa)), vb[:, 0]), vw); np.add.at(W, (np.arange(len(Sa)), vb[:, 1]), 1 - vw)
    import scipy.sparse as sp
    E = np.vstack([Fa[:, [0, 1]], Fa[:, [1, 2]], Fa[:, [2, 0]]])
    Adj = sp.coo_matrix((np.ones(len(E)), (E[:, 0], E[:, 1])), shape=(len(Sa),) * 2).tocsr()
    Adj = ((Adj + Adj.T) > 0).astype(float)
    Dinv = sp.diags(1.0 / np.maximum(np.asarray(Adj.sum(1)).ravel(), 1))
    Lw = Dinv @ Adj
    for _ in range(args.weight_smooth):
        W = 0.5 * W + 0.5 * (Lw @ W)
    # fremde Gruppe nur, wo das Volumen sie erlaubt hat (Achselkuppel, Falten, oberhalb der Achsel); stufenlos
    kv = kvox[src].astype(float)
    for _ in range(max(1, args.weight_smooth // 2)):
        kv = 0.5 * kv + 0.5 * (Lw @ kv)
    own = seg_group[None, :] == vlab[:, None]
    W = np.where(own, W, W * kv[:, None])
    W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
    adj_s = B.adjacency()
    first = W.argmax(1)
    W2 = W * adj_s[first]
    second = W2.argmax(1)
    a_ = W[np.arange(len(Sa)), first]; b_ = W2[np.arange(len(Sa)), second]
    vb = np.c_[first, second].astype(np.uint8); vw = a_ / np.maximum(a_ + b_, 1e-9)
    vw = np.round(vw * 255) / 255                       # wie in body.bin gespeichert
    Mv = blend(vb, vw)
    H = np.zeros((len(Sa), 4, 4)); H[:, :3, :] = Mv; H[:, 3, 3] = 1
    Hi = np.linalg.inv(H)
    Pr = np.einsum('nij,nj->ni', Hi, np.c_[Sa, np.ones(len(Sa))])[:, :3]
    print(f'zurückgerechnet, Verschiebung Median {np.median(np.linalg.norm(Pr - Sa, axis=1)) * 1000:.1f} mm, '
          f'{time.time() - t0:.0f} s', flush=True)

    skin = trimesh.Trimesh(Pr, Fa, process=False)
    p = np.asarray(skin.vertices)
    dd = np.abs(trimesh.proximity.signed_distance(trimesh.Trimesh(old['pos'], old['tri'], process=False), p[::12]))
    print(f'Abstand zur alten Haut (Ruhehaltung): Median {np.median(dd) * 1000:.1f} mm, 95 % {np.percentile(dd, 95) * 1000:.1f} mm, '
          f'max {dd.max() * 1000:.0f} mm')

    # Atmung und Unterhose wie build_anatomy (mit den eigenen Gewichten)
    dominant = np.where(vw >= 0.5, vb[:, 0], vb[:, 1])
    wd = np.maximum(vw, 1 - vw)
    n = skin.vertex_normals
    sm = B.smoothstep
    def band(y, a, b): return sm(a - 0.03, a + 0.03, y) * (1 - sm(b - 0.03, b + 0.03, y))
    front = np.clip(n[:, 2], 0, 1) ** 0.7
    chest = band(p[:, 1], J['T12/L1'][1] - 0.02, J['C7/T1'][1] - 0.04) * front * (wd * (dominant == 2) + 0.3 * (dominant == 1))
    side = sm(-0.03, 0.03, p[:, 0])
    belly = band(p[:, 1], J['L4/L5'][1] - 0.06, J['T12/L1'][1] + 0.02) * front * ((dominant == 1) | (dominant == 0))
    shapes = {'AtmungThoraxRechts': n * (chest * side * 0.009)[:, None], 'AtmungThoraxLinks': n * (chest * (1 - side) * 0.009)[:, None],
              'AtmungAbdomen': n * (belly * 0.012)[:, None]}
    assert list(shapes) == old['info']['blendShapes']
    # Unterhose: Bund und Beinsaum als glatte Linien (Dreiecke an der Grenze aufgeschnitten)
    hy = J['Hüftmitte'][1]
    shp = list(shapes.values()); fcn = np.asarray(skin.faces)
    for fv_fn in (lambda q: q[:, 1] - (hy - 0.17), lambda q: (hy + 0.10) - q[:, 1]):
        p, fcn, vb, vw, shp, vlab = cut_levelset(p, fcn, fv_fn(p), vb, vw, shp, vlab)
    shapes = dict(zip(shapes.keys(), shp))
    fcen = p[fcn].mean(1)
    arm = np.isin(vlab[fcn], (1, 2)).any(1)
    shorts = (fcen[:, 1] < hy + 0.10) & (fcen[:, 1] > hy - 0.17) & ~arm
    faces = np.vstack([fcn[~shorts], fcn[shorts]])
    short = len(p) < 65535
    e = h['meshes'][0]
    e.update({'vertexCount': int(len(p)), 'indexCount': int(faces.size), 'shortIndex': short,
              'submeshes': [int(fcn[~shorts].size), int(fcn[shorts].size)]})
    out = [{'pos': p, 'idx': faces.reshape(-1), 'short': short, 'bones': vb, 'w0': vw, 'shapes': list(shapes.values())}]
    for mm in inner_meshes[1:]:
        out.append({'pos': mm['pos'], 'idx': mm['tri'].reshape(-1), 'short': mm['info']['shortIndex'],
                    'bones': mm.get('bones'), 'w0': mm.get('w0'), 'shapes': mm['shapes']})
    hin = load_bin(args.inner)[0] if args.inner else h
    h['meshes'] = [e] + hin['meshes'][1:]
    B.write_bin(args.out, h, out)
    print(f'geschrieben: {args.out} ({os.path.getsize(args.out) / 1e6:.1f} MB), {time.time() - t0:.0f} s')


if __name__ == '__main__':
    main()

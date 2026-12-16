#!/usr/bin/env python3
"""(Abgelöst durch apose_skin.py — Beulen in Ruhehaltung.) Verwachsene Haut zwischen Oberarm und Rumpf sowie zwischen den Oberschenkeln in body.bin trennen.

In BodyParts3D liegen die Oberarme am Rumpf und die Oberschenkel aneinander; beim Aufbau der Haut ist die Fläche dort
zusammengewachsen: Dreiecke verbinden direkt Ecken des Arms mit Ecken des Rumpfs. Beim Abspreizen werden sie zu
langen Hautsegeln (Arme 20°: Kanten bis 10 cm, 70°: bis 34 cm).

Vorgehen am Dreiecksnetz (die übrige Anatomie, Gelenke und Kollisionsformen bleiben unverändert — die Physik ändert
sich nicht):
 1. Gruppen je Hautecke nach dem dominanten Segment: Arm rechts/links, Bein rechts/links, Rumpf.
 2. Brückendreiecke entfernen: Ecken aus Arm und Rumpf unterhalb der Achsel, aus beiden Beinen unterhalb des Damms.
 3. Jedes Loch je Seite getrennt schließen (Lochrand an den Wechseln der Gruppe geteilt): Ringe zum Mittelpunkt,
    Membran-Glättung bei festem Rand; am Arm danach auf den Radius der freien Außenseite geschoben (rundes Glied).
 4. Neue Ecken erben Gewichte und Atmungs-Blendshapes vom nächsten Randpunkt ihrer Seite; Teilmesh (Haut/Unterhose)
    nach den angrenzenden Dreiecken.

Aufruf:  python3 tools/anatomy/separate_limbs.py [--in body.bin] [--out body.bin]
Abhängigkeiten: numpy, scipy
"""
import argparse, os, sys
from collections import defaultdict
import numpy as np
from scipy.spatial import cKDTree

sys.path.insert(0, os.path.dirname(__file__))
from anatomy_io import load    # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
BIN = os.path.join(ROOT, 'Assets', 'StreamingAssets', 'NotfallSIM', 'anatomy', 'body.bin')
RINGS = 4            # Ringe im Füllstück
SMOOTH_ITERS = 80    # Membran-Glättung
RELAX_RINGS = 6      # Ringe um den Schnitt, die geglättet werden
RELAX_ITERS = 25
TRUNK_MUSCLES = ('serratus', 'obliquus', 'oblique', 'transvers', 'rectus abdominis', 'intercost', 'erector', 'quadratus lumborum',
                 'iliocostalis', 'longissimus', 'spinalis', 'multifid', 'pyramidalis', 'diaphragm')
# Muskeln mit Ansatz an Oberarm/Schulterblatt: dürfen dem Arm folgen
ARM_CROSSING = ('latissimus', 'pectoralis', 'teres', 'deltoid', 'coracobrachialis', 'biceps', 'triceps', 'subscapularis',
                'supraspinatus', 'infraspinatus', 'brachialis', 'brachioradialis', 'Latissimus', 'Pectoralis', 'Teres', 'Deltoideus',
                'Coracobrachialis', 'Biceps', 'Triceps', 'Subscapularis', 'Supraspinatus', 'Infraspinatus', 'Brachialis', 'Brachioradialis')


def write_bin(path, header, meshes):
    import json, struct
    js = json.dumps(header, ensure_ascii=False, separators=(',', ':')).encode('utf-8')
    with open(path, 'wb') as f:
        f.write(b'NSAN'); f.write(struct.pack('<ii', 1, len(js))); f.write(js)
        for m in meshes:
            f.write(np.asarray(m['pos']).astype('<f4').tobytes())
            f.write(np.asarray(m['idx']).astype('<u2' if m['short'] else '<u4').tobytes())
            if m.get('bones') is not None:
                f.write(np.asarray(m['bones']).astype(np.uint8).tobytes())
                f.write(np.round(np.asarray(m['w0']) * 255).astype(np.uint8).tobytes())
            for d in m.get('shapes', []):
                f.write(np.asarray(d).astype('<f4').tobytes())


def boundary_loops(tris):
    """Randschleifen (gerichtet wie die Dreiecke) einer Dreiecksmenge."""
    cnt = defaultdict(int); directed = {}
    for t in tris:
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            key = (min(a, b), max(a, b)); cnt[key] += 1; directed[key] = (a, b)
    nxt = {}
    for key, c in cnt.items():
        if c == 1:
            a, b = directed[key]
            nxt.setdefault(a, []).append(b)
    loops, used = [], set()
    for s in list(nxt):
        for first in nxt[s]:
            if (s, first) in used: continue
            loop = [s]; a, b = s, first
            while True:
                used.add((a, b))
                if b == s: break
                loop.append(b)
                cands = [c for c in nxt.get(b, []) if (b, c) not in used]
                if not cands: loop = None; break
                a, b = b, cands[0]
                if len(loop) > 20000: loop = None; break
            if loop: loops.append(loop)
    return loops


def axis_frame(pts, P):
    """Abstand zur Polylinie pts, Parameter t (0..1 über die Länge), Vektor von der Achse zum Punkt."""
    best_d = np.full(len(P), np.inf); best_t = np.zeros(len(P)); best_c = np.zeros((len(P), 3))
    acc = 0.0; total = sum(np.linalg.norm(pts[i + 1] - pts[i]) for i in range(len(pts) - 1))
    for i in range(len(pts) - 1):
        a, b = pts[i], pts[i + 1]; ab = b - a; L = np.linalg.norm(ab)
        t = np.clip((P - a) @ ab / (L * L), 0, 1)
        c = a + t[:, None] * ab; d = np.linalg.norm(P - c, axis=1)
        m = d < best_d
        best_d[m], best_t[m], best_c[m] = d[m], (acc + t[m] * L) / total, c[m]
        acc += L
    return best_d, best_t, best_c


def zipper(A, B, idxA, idxB):
    """Dreiecksstreifen zwischen zwei Polylinien (gleiche Laufrichtung), Indizes je Punkt."""
    def cum(X):
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X, axis=0), axis=1))]
        return d / max(d[-1], 1e-9)
    ua, ub = cum(A), cum(B)
    i = j = 0; tris = []
    while i < len(A) - 1 or j < len(B) - 1:
        if j >= len(B) - 1 or (i < len(A) - 1 and ua[i + 1] <= ub[j + 1]):
            tris.append([idxA[i], idxA[i + 1], idxB[j]]); i += 1
        else:
            tris.append([idxA[i], idxB[j + 1], idxB[j]]); j += 1
    return tris


def zip_patch(P, run, base, cols=3):
    """Langes, schmales Loch schließen: Rand an den Enden der Hauptachse in zwei Seiten teilen, Zwischenlinien
    einfügen (gleichmäßig zwischen den Seiten) und Streifen dazwischen bilden."""
    B = P[run]; n = len(run)
    c = B.mean(0)
    ax = np.linalg.svd(B - c, full_matrices=False)[2][0]
    t = (B - c) @ ax
    i_min, i_max = int(np.argmin(t)), int(np.argmax(t))
    sideA = [(i_min + k) % n for k in range(((i_max - i_min) % n) + 1)]
    sideB = [(i_min - k) % n for k in range(((i_min - i_max) % n) + 1)]
    A = B[sideA]; Bb = B[sideB]
    M = max(len(A), len(Bb), 3)
    def resample(X, m):
        d = np.r_[0, np.cumsum(np.linalg.norm(np.diff(X, axis=0), axis=1))]; d /= max(d[-1], 1e-9)
        u = np.linspace(0, 1, m)
        return np.c_[[np.interp(u, d, X[:, k]) for k in range(3)]].T
    Ar, Br = resample(A, M), resample(Bb, M)
    lines = [(A, [run[k] for k in sideA])]
    verts, srcs = [], []
    for k in range(1, cols + 1):
        L = Ar + (Br - Ar) * k / (cols + 1)
        ids = list(range(base + len(verts), base + len(verts) + M))
        # Mittelpunkte der Enden sind die Randpunkte selbst — die Zwischenlinien starten und enden dort
        L[0], L[-1] = B[i_min], B[i_max]
        verts.extend(list(L[1:-1])); srcs.extend([run[sideA[min(len(sideA) - 1, int(q * (len(sideA) - 1)))]] for q in np.linspace(0, 1, M)[1:-1]])
        ids = [run[i_min]] + list(range(base + len(verts) - (M - 2), base + len(verts))) + [run[i_max]]
        lines.append((L, ids))
    lines.append((Bb, [run[k] for k in sideB]))
    tris = []
    for (X1, i1), (X2, i2) in zip(lines[:-1], lines[1:]):
        tris.extend(t_ for t_ in zipper(X1, X2, i1, i2) if len(set(t_)) == 3)
    return tris, verts, srcs


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--in', dest='inp', default=BIN)
    ap.add_argument('--out', default=BIN)
    ap.add_argument('--steps', default='push,clamp,relax,lift', help='Verformungsschritte (Komma-Liste, leer = keine)')
    ap.add_argument('--inflate', action='store_true', help='Haut über durchstoßenden Strukturen nach außen schieben (experimentell)')
    ap.add_argument('--axilla', type=float, default=0.06, help='Schnitt unterhalb der Schulter (m)')
    ap.add_argument('--perineum', type=float, default=0.06, help='Schnitt unterhalb der Hüftmitte (m)')
    args = ap.parse_args()
    h, meshes = load(args.inp)
    sk = meshes[0]; info = h['meshes'][0]
    P = sk['pos'].copy(); I = sk['tri'].copy(); bones = sk['bones'].copy(); w0 = sk['w0'].copy(); shapes = [s.copy() for s in sk['shapes']]
    sub0 = info['submeshes'][0] // 3
    face_sub = np.r_[np.zeros(sub0, int), np.ones(len(I) - sub0, int)]
    names = [s['name'] for s in h['segments']]
    J = {j['name']: np.array(j['pos']) for j in h['joints']}
    dom = np.where(w0 >= 0.5, bones[:, 0], bones[:, 1])

    def grp(segname):
        if segname.startswith(('Oberarm', 'Unterarm')): return 'arm ' + segname.split()[-1]
        if segname.startswith(('Oberschenkel', 'Unterschenkel')): return 'bein ' + segname.split()[-1]
        return 'rumpf'
    G = np.array([grp(names[d]) for d in dom])
    # Gruppengrenze glätten (Mehrheit der Nachbarn, nur Arm/Rumpf/Bein-Wechsel): sonst zackige Schnittkanten
    nb = defaultdict(set)
    for t in I:
        for a_ in t: nb[a_].update(t)
    nbl = [np.array(sorted(nb[i] - {i})) for i in range(len(P))]
    for _ in range(4):
        G2 = G.copy()
        for i in range(len(P)):
            labs, cnts = np.unique(G[nbl[i]], return_counts=True)
            if len(labs) > 1:
                best = labs[np.argmax(cnts)]
                if cnts.max() > len(nbl[i]) / 2: G2[i] = best
        G = G2
    # Ecken, deren Gruppe sich beim Glätten geändert hat, ganz dem passenden Segment der neuen Gruppe geben
    changed = np.nonzero(np.array([grp(names[d]) for d in dom]) != G)[0]
    def seg_for(i):
        g = G[i]; yy = P[i, 1]
        if g.startswith('arm'):
            side = g.split()[-1]; return names.index(('Oberarm ' if yy > J['Ellbogen ' + side][1] else 'Unterarm ') + side)
        if g.startswith('bein'):
            side = g.split()[-1]; return names.index(('Oberschenkel ' if yy > J['Knie ' + side][1] else 'Unterschenkel ') + side)
        if yy > J['C7/T1'][1]: return names.index('Kopf')
        if yy > J['T12/L1'][1]: return names.index('Thorax')
        if yy > J['L4/L5'][1]: return names.index('Abdomen')
        return names.index('Becken')
    for i in changed:
        k = seg_for(i); bones[i] = [k, k]; w0[i] = 1.0; dom[i] = k
    print(f'Gruppe geglättet: {len(changed)} Hautecken umgehängt')
    gf = G[I]
    y = P[I].mean(1)[:, 1]
    axilla = min(J['Schulter rechts'][1], J['Schulter links'][1]) - args.axilla
    perineum = J['Hüftmitte'][1] - args.perineum
    has = lambda g: (gf == g).any(1)
    arm_trunk = (has('arm rechts') | has('arm links')) & has('rumpf') & (y < axilla)
    leg_leg = has('bein rechts') & has('bein links') & (y < perineum)
    arm_leg = (has('arm rechts') | has('arm links')) & (has('bein rechts') | has('bein links'))
    bridge = arm_trunk | leg_leg | arm_leg
    print(f'Brückendreiecke: Arm–Rumpf {arm_trunk.sum()}, Bein–Bein {leg_leg.sum()}, Arm–Bein {arm_leg.sum()}')

    # Gewichte entmischen: unterhalb der Achsel bewegt sich die Rumpfhaut nicht mehr mit dem Arm (und umgekehrt),
    # zwischen den Oberschenkeln nicht mit dem anderen Bein — sonst dehnen sich dort Kanten innerhalb einer Seite
    seg_grp = np.array([grp(n) for n in names])
    other = np.where(w0 >= 0.5, bones[:, 1], bones[:, 0])
    g2 = seg_grp[other]
    vy = P[:, 1]
    unmix = (((G == 'rumpf') & np.char.startswith(g2.astype(str), 'arm')) | (np.char.startswith(G.astype(str), 'arm') & (g2 == 'rumpf'))) & (vy < axilla)
    unmix |= np.char.startswith(G.astype(str), 'bein') & np.char.startswith(g2.astype(str), 'bein') & (G != g2) & (vy < perineum)
    bones[unmix, 0] = dom[unmix]; bones[unmix, 1] = dom[unmix]; w0[unmix] = 1.0
    print(f'Gewichte entmischt: {unmix.sum()} Hautecken')

    keep = ~bridge
    I2 = I[keep]; fsub = face_sub[keep]
    loops = boundary_loops(I2)
    print(f'{len(loops)} Löcher')

    # Radius der freien Außenseite je Arm (für runde Füllstücke)
    limb_axes = {}
    for side, sx in (('rechts', 1), ('links', -1)):
        pts = [J['Schulter ' + side], J['Ellbogen ' + side], J['Handgelenk ' + side]]
        sel = np.nonzero(G == 'arm ' + side)[0]
        d, t, c = axis_frame(pts, P[sel])
        lateral = (P[sel, 0] - c[:, 0]) * sx > 0.5 * d
        bins = np.clip((t * 20).astype(int), 0, 19)
        R = np.array([np.median(d[lateral & (bins == k)]) if (lateral & (bins == k)).sum() > 10 else np.nan for k in range(20)])
        R = np.where(np.isfinite(R), R, np.nanmedian(R))
        limb_axes['arm ' + side] = (pts, R)
        pts = [J['Hüfte ' + side], J['Knie ' + side], J['Sprunggelenk ' + side]]
        sel = np.nonzero(G == 'bein ' + side)[0]
        d, t, c = axis_frame(pts, P[sel])
        lateral = (P[sel, 0] - c[:, 0]) * sx > 0.5 * d
        bins = np.clip((t * 20).astype(int), 0, 19)
        R = np.array([np.median(d[lateral & (bins == k)]) if (lateral & (bins == k)).sum() > 10 else np.nan for k in range(20)])
        R = np.where(np.isfinite(R), R, np.nanmedian(R))
        limb_axes['bein ' + side] = (pts, R)

    # Nachbarflächen je Kante (für das Teilmesh der Füllstücke)
    edge_face = {}
    for fi, t in enumerate(I2):
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            edge_face[(min(a, b), max(a, b))] = fi

    newP, newTris, newSub, newSrc, patch_of = [], [], [], [], []
    nP = len(P)
    patches = 0
    for loop in loops:
        L = len(loop)
        lab = G[loop]
        # Lauf je Gruppe: an Gruppenwechseln teilen (mehrere Läufe derselben Gruppe bleiben getrennt)
        starts = [i for i in range(L) if lab[i] != lab[i - 1]]
        runs = []
        if not starts:
            runs = [loop]
        else:
            for k, s in enumerate(starts):
                e = starts[(k + 1) % len(starts)]
                idx = [(s + j) % L for j in range((e - s) % L or L)]
                runs.append([loop[i] for i in idx])
        for run in runs:
            if len(run) < 3: continue
            g = G[run[0]]
            tri, verts, srcs = zip_patch(P, run, len(newP) + nP)
            newP.extend(verts); newSrc.extend(srcs)
            n = len(run)
            subs = [fsub[edge_face[(min(run[i], run[(i + 1) % n]), max(run[i], run[(i + 1) % n]))]]
                    for i in range(n) if (min(run[i], run[(i + 1) % n]), max(run[i], run[(i + 1) % n])) in edge_face]
            s_ = int(round(np.mean(subs))) if subs else 0
            newTris.extend(tri); newSub.extend([s_] * len(tri))
            patch_of.extend([(patches, g)] * len(tri))
            patches += 1

    if not newP:
        print('nichts zu schließen'); return
    newP = np.array(newP); newTris = np.array(newTris); newSrc = np.array(newSrc)
    allP = np.vstack([P, newP])
    # Membran-Glättung der neuen Ecken (alte bleiben fest)
    nbr = defaultdict(set)
    for t in newTris:
        for a in t:
            nbr[a].update(t)
    movable = np.arange(nP, len(allP))
    nb_list = [np.array([b for b in nbr[a] if b != a]) for a in movable]
    for _ in range(SMOOTH_ITERS):
        allP[movable] = np.array([allP[nb].mean(0) for nb in nb_list])
    # Gliedmaßen-Füllstücke auf den Radius der Außenseite schieben (rund statt flach)
    steps = set(args.steps.split(','))
    for gname, (pts, R) in (limb_axes.items() if 'push' in steps else []):
        sel = movable[G[newSrc] == gname]
        if len(sel) == 0: continue
        d, t, c = axis_frame(pts, allP[sel])
        Rt = np.interp(t, (np.arange(20) + 0.5) / 20, R)
        v = allP[sel] - c
        dn = np.maximum(d, 1e-6)
        target = np.maximum(d, 0.97 * Rt)
        allP[sel] = c + v / dn[:, None] * target[:, None]
    # ein paar Glättungsschritte danach (Übergang zum Rand)
    for _ in range(8):
        allP[movable] = 0.5 * allP[movable] + 0.5 * np.array([allP[nb].mean(0) for nb in nb_list])

    # Reste der verwachsenen Fläche glätten: Am Arm stehen Hautstücke als Flosse zur Körpermitte ab (sie lagen am Rumpf),
    # am Rumpf zum Arm hin. Arm: innen auf den Radius der Außenseite ziehen; beide Seiten: Glättung nahe dem Schnitt.
    allSet = np.arange(len(allP))
    triAll = np.vstack([I2, np.array(newTris)])
    nbA = defaultdict(set)
    for t in triAll:
        for a_ in t: nbA[a_].update(t)
    cut_v = set(np.unique(np.array(newTris)).tolist())
    ring = set(cut_v); front = set(cut_v)
    for _ in range(RELAX_RINGS):
        nxt = set()
        for v in front: nxt |= nbA[v]
        front = nxt - ring; ring |= nxt
    ring = np.array(sorted(ring))
    Gall = np.r_[G, G[newSrc]]
    for gname, (pts, R) in (limb_axes.items() if 'clamp' in steps else []):
        if not gname.startswith('arm'): continue
        sx = 1 if gname.endswith('rechts') else -1
        sel = ring[(Gall[ring] == gname) & (allP[ring, 1] < axilla - 0.02)]
        if len(sel) == 0: continue
        d, t, c = axis_frame(pts, allP[sel])
        Rt = np.interp(t, (np.arange(20) + 0.5) / 20, R)
        medial = (allP[sel, 0] - c[:, 0]) * sx < 0
        over = medial & (d > 1.2 * Rt)
        v = allP[sel] - c
        allP[sel[over]] = c[over] + v[over] / d[over, None] * (1.2 * Rt[over, None])
        print(f'{gname}: {over.sum()} Ecken der Innenseite auf den Gliedradius gezogen')
    fixed = np.ones(len(allP), bool); fixed[ring] = False
    # äußerste Ring-Ecken fest (Übergang)
    mov = ring[[len(nbA[v] - set(ring.tolist())) == 0 for v in ring]]
    # nur Gliedmaßen-Seite und Füllstücke glätten: die Rumpfhaut würde beim Glätten einsinken (Latissimus, Serratus darunter)
    mov = mov[(mov >= nP) | np.char.startswith(Gall[mov].astype(str), 'arm') | np.char.startswith(Gall[mov].astype(str), 'bein')]
    nbm = [np.array(sorted(nbA[v] - {v})) for v in mov]
    for _ in range(RELAX_ITERS if 'relax' in steps else 0):
        allP[mov] = 0.5 * allP[mov] + 0.5 * np.array([allP[nb].mean(0) for nb in nbm])
    print(f'geglättet: {len(mov)} Ecken nahe dem Schnitt')

    # Orientierung je Füllstück: Normale nach außen (weg von der Gliedachse bzw. der Rumpfmitte)
    newTris = np.array(newTris)
    pof = np.array([p_[0] for p_ in patch_of]); pg = [p_[1] for p_ in patch_of]
    for pid in np.unique(pof):
        sel = np.nonzero(pof == pid)[0]
        T = allP[newTris[sel]]
        nrm = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]).sum(0)
        cen = T.reshape(-1, 3).mean(0)
        gname = pg[sel[0]]
        if gname in limb_axes:
            _, _, c = axis_frame(limb_axes[gname][0], cen[None]); ref = c[0]
        else:
            ref = np.array([0.0, cen[1], cen[2]])
        if nrm @ (cen - ref) < 0:
            newTris[sel] = newTris[sel][:, ::-1]

    # Restlöcher an den Stoßstellen zweier Füllstücke (wenige Ecken) mit einem Fächer schließen
    triAll = np.vstack([I2, newTris])
    small = [l for l in boundary_loops(triAll) if len(l) <= 40]
    extra = []
    for l in small:
        for k in range(1, len(l) - 1):
            extra.append([l[0], l[k + 1], l[k]])          # gegen die Randrichtung = passend zur Nachbarfläche
    if extra:
        newTris = np.vstack([newTris, np.array(extra)])
        newSub = list(newSub) + [0] * len(extra)
        print(f'{len(small)} Restlöcher geschlossen')

    # Wo Muskeln, Nerven, Gefäße oder Knochen nach dem Trennen und Glätten durch die Haut stoßen: Haut dort leicht
    # nach außen schieben (wie build_anatomy.inflate_skin)
    import trimesh
    sys.path.insert(0, os.path.dirname(__file__))
    import build_anatomy as BA
    _sd, _cp = trimesh.proximity.signed_distance, trimesh.proximity.closest_point
    def _chunk(fn, k):
        def run(mesh, pts, step=4000):
            parts = [fn(mesh, pts[i:i + step]) for i in range(0, len(pts), step)]
            if k == 1: return np.concatenate(parts) if parts else np.zeros(0)
            return tuple(np.concatenate([q[j] for q in parts]) for j in range(k))
        return run
    trimesh.proximity.signed_distance = _chunk(_sd, 1); trimesh.proximity.closest_point = _chunk(_cp, 3)
    region_lo = allP[ring].min(0) - 0.03; region_hi = allP[ring].max(0) + 0.03
    inner = np.vstack([mm['pos'] for mm in meshes[1:] if mm['info']['layer'] in ('bone', 'muscle', 'artery', 'vein', 'nerve')])
    inner = inner[np.all((inner > region_lo) & (inner < region_hi), axis=1)]
    tm = trimesh.Trimesh(allP, np.vstack([I2, newTris]), process=False)
    if not args.inflate:
        tm2, n_near = tm, 0
    else:
        tm2, n_near = BA.inflate_skin(tm, inner, margin=0.0015, radius=0.02, rounds=4)
    # Rumpfseite gezielt: Füllstück und Schnittnähe des Rumpfs über Latissimus/Serratus/Nerven heben, höchstens 8 mm
    # (allgemeines Aufblasen schiebt Rumpfhaut in den anliegenden Arm und verschlimmert es)
    trunk_v = ring[Gall[ring] == 'rumpf']
    trunk_v = np.r_[trunk_v, movable[Gall[movable] == 'rumpf']]
    if len(trunk_v) and 'lift' in steps:
        tmesh = trimesh.Trimesh(np.asarray(tm2.vertices), tm2.faces, process=False)
        pts_t = np.vstack([mm['pos'] for mm in meshes[1:] if mm['info']['layer'] in ('muscle', 'nerve', 'artery', 'bone')
                           and not mm['info']['label'].startswith(('M. biceps', 'M. triceps', 'M. brachialis', 'M. coracobrachialis', 'M. deltoideus'))])
        lo_t = tmesh.vertices[trunk_v].min(0) - 0.02; hi_t = tmesh.vertices[trunk_v].max(0) + 0.02
        pts_t = pts_t[np.all((pts_t > lo_t) & (pts_t < hi_t), axis=1)]
        vt = np.asarray(tmesh.vertices).copy(); vn = tmesh.vertex_normals
        tree_t = cKDTree(vt[trunk_v])
        for _ in range(3):
            tmesh = trimesh.Trimesh(vt, tm2.faces, process=False)
            sd = trimesh.proximity.signed_distance(tmesh, pts_t)
            out = sd < 0.0015
            if not out.any(): break
            disp = np.zeros(len(vt))
            for p_, need in zip(pts_t[out], 0.0015 - sd[out]):
                ids = tree_t.query_ball_point(p_, 0.02)
                if not ids: continue
                vv = trunk_v[ids]; dd = np.linalg.norm(vt[vv] - p_, axis=1) / 0.02
                disp[vv] = np.maximum(disp[vv], np.minimum(need * 1.2, 0.008) * (1 - BA.smoothstep(0, 1, dd)))
            vt = vt + vn * disp[:, None]
        print(f'Rumpfseite gehoben: {int((np.linalg.norm(vt - tmesh.vertices, axis=1) > 1e-6).sum())} Ecken')
        tm2 = trimesh.Trimesh(vt, tm2.faces, process=False)
    moved = np.linalg.norm(tm2.vertices - allP, axis=1)
    print(f'Haut über {n_near} nahen inneren Punkten geprüft, {int((moved > 1e-5).sum())} Ecken nach außen geschoben (max {moved.max() * 1000:.1f} mm)')
    allP = np.asarray(tm2.vertices)

    # Gewichte, Blendshapes vom Randpunkt
    allBones = np.vstack([bones, bones[newSrc]]); allW0 = np.r_[w0, w0[newSrc]]
    allShapes = [np.vstack([s, s[newSrc]]) for s in shapes]
    allTris = np.vstack([I2, newTris]); allSub = np.r_[fsub, np.array(newSub)]
    # unbenutzte Ecken (nur in Brückendreiecken) bleiben drin — harmlos, aber zählen
    order = np.argsort(allSub, kind='stable')
    allTris = allTris[order]; allSub = allSub[order]
    cnt0 = int((allSub == 0).sum())
    # Orientierung prüfen: Füllstücke nach außen (gegen das Gliedinnere)
    print(f'{patches} Füllstücke, {len(newP)} neue Ecken, {len(newTris)} neue Dreiecke')
    info.update({'vertexCount': int(len(allP)), 'indexCount': int(allTris.size), 'shortIndex': len(allP) < 65535,
                 'submeshes': [cnt0 * 3, int(allTris.size - cnt0 * 3)]})
    out = [{'pos': allP, 'idx': allTris.reshape(-1), 'short': len(allP) < 65535, 'bones': allBones, 'w0': allW0, 'shapes': allShapes}]
    # Gewichtete Muskeln ebenso entmischen: Rumpfmuskeln (Serratus, Obliquus, Latissimus unten) hingen anteilig am Oberarm
    # und schwangen beim Abspreizen bis 9 cm mit dem Arm aus — von den Hautsegeln verdeckt
    n_unmix = 0
    for m in meshes[1:]:
        if m.get('bones') is None: continue
        mb, mw = m['bones'].copy(), m['w0'].copy()
        mdom = np.where(mw >= 0.5, mb[:, 0], mb[:, 1]); moth = np.where(mw >= 0.5, mb[:, 1], mb[:, 0])
        gd, go = seg_grp[mdom], seg_grp[moth]
        my = m['pos'][:, 1]
        um = ((((gd == 'rumpf') & np.char.startswith(go.astype(str), 'arm')) | (np.char.startswith(gd.astype(str), 'arm') & (go == 'rumpf'))) & (my < axilla)) \
             | (np.char.startswith(gd.astype(str), 'bein') & np.char.startswith(go.astype(str), 'bein') & (gd != go) & (my < perineum))
        # Rumpfmuskeln ohne Ansatz am Arm folgen dem Arm überhaupt nicht (auch oberhalb des Schnitts)
        lab_m = m['info'].get('name', '') + ' ' + m['info'].get('label', '')
        if any(k in lab_m.lower() for k in TRUNK_MUSCLES) and not any(k.lower() in lab_m.lower() for k in ARM_CROSSING):
            um |= (gd == 'rumpf') & np.char.startswith(go.astype(str), 'arm')
            ua = np.nonzero(np.char.startswith(gd.astype(str), 'arm'))[0]
            for i in ua:                                   # dominant Arm, aber Rumpfmuskel: zum Rumpfsegment der Höhe
                yy = m['pos'][i, 1]
                k = names.index('Kopf' if yy > J['C7/T1'][1] else 'Thorax' if yy > J['T12/L1'][1] else 'Abdomen' if yy > J['L4/L5'][1] else 'Becken')
                mb[i] = [k, k]; mw[i] = 1.0
            um[ua] = False
        if any(k in lab_m.lower() for k in ('latissimus', 'pectoralis major', 'teres major')):
            # Muskeln mit Ansatz am Oberarm: nur nahe dem Arm mit dem Arm, der Bauch am Rumpf bleibt am Rumpf
            side = 'rechts' if ('right' in lab_m or 'rechts' in lab_m) else 'links'
            dd, _, _ = axis_frame(limb_axes['arm ' + side][0], m['pos'])
            far = dd > 0.07
            fa = far & np.char.startswith(gd.astype(str), 'arm') & (go == 'rumpf')
            mb[fa, 0] = moth[fa]; mb[fa, 1] = moth[fa]; mw[fa] = 1.0
            um |= far & (gd == 'rumpf') & np.char.startswith(go.astype(str), 'arm')
        mb[um, 0] = mdom[um]; mb[um, 1] = mdom[um]; mw[um] = 1.0
        m['bones'], m['w0'] = mb, mw
        n_unmix += int(um.sum())
    print(f'Muskeln: {n_unmix} Ecken entmischt')
    for m in meshes[1:]:
        out.append({'pos': m['pos'], 'idx': m['tri'].reshape(-1), 'short': m['info']['shortIndex'],
                    'bones': m.get('bones'), 'w0': m.get('w0'), 'shapes': m['shapes']})
    write_bin(args.out, h, out)
    print('geschrieben:', args.out, flush=True)


if __name__ == '__main__':
    main()

#!/usr/bin/env python3
"""Haut zwischen Arm und Brustwand (Achsel) und zwischen den Oberschenkeln: Gewichte trennen, Achsel neu spannen.

Warum: In der Ruhehaltung liegen Arm und Brustwand sowie beide Oberschenkel aneinander.
 - detail_skin.py nahm die Knochengewichte vom räumlich nächsten Punkt des alten Netzes. Wo sich zwei Hautflächen berühren, war das
   an 17 Ecken die falsche Seite: Beim Abspreizen standen dort Hautzipfel zwischen Arm und Brust bzw. zwischen den Beinen.
 - Die Vorlage ist in der Achsel verwachsen; auch die in A-Pose gebaute Haut (apose_skin.py) hatte dort Beulen und Kniffe.

Ablauf (auf der fertigen body.bin, Netz und Reihenfolge der Ecken bleiben):
 1. Gewichte und Atmungsformen erneut übertragen, jetzt nur von gleich gerichteten Flächen (die gegenüberliegende Haut zeigt
    in die Gegenrichtung).
 2. Kontaktzone Arm/Brustwand: Ecken, vor denen innerhalb von 5 cm entgegengesetzt gerichtete Haut liegt.
 3. In der A-Pose (Arme 40° abgespreizt) wird die Haut dort als gespannte Membran gelöst (Summe der Kantenquadrate plus kleiner
    Biegeanteil, Rand fest, Übergang weich); vordere Achselfalte mitgeglättet.
 4. Armanteil der Gewichte auf der neuen Fläche harmonisch gemischt (nur um die Achsel), dann zurück in die Ruhehaltung.
 5. Muskeln und Knochen müssen in Ruhehaltung unter der Haut liegen (Windungszahl); sonst wird die Haut dort sanft angehoben.
Gelenke, Kollisionsformen und Massen bleiben unverändert — die Physik ändert sich nicht.

Aufruf: python3 tools/anatomy/limb_skin.py --in body.bin --weights <body.bin vor detail_skin> --out body.bin
Abhängigkeiten: numpy, scipy, trimesh
"""
import argparse, os, sys, time
import numpy as np
from scipy.sparse import csr_matrix, diags, identity
from scipy.sparse.csgraph import dijkstra
from scipy.sparse.linalg import splu
from scipy.spatial import cKDTree

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import anatomy_io                                   # noqa: E402
from detail_skin import transfer, vnormals, closest_on_tri, ss   # noqa: E402

T0 = time.time()
APOSE_DEG = 40; BEND = 0.5                          # A-Pose; Biegeanteil der Membran (Ringe²)


def log(*a): print(f'[{time.time() - T0:5.0f} s]', *a, flush=True)


def rot_z(deg): a = np.radians(deg); return np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1.0]])


def blended(h, bones, w0, rots):
    """Gemischte Transformation je Ecke (wie Unity, zwei Knochen) für Drehungen um die Gelenke: Matrix, Verschiebung."""
    segs = h['segments']; T = []; at = {s['name']: i for i, s in enumerate(segs)}
    for s in segs:
        r = rots.get(s['name'], np.eye(3)); p = np.array(s.get('pivot') or s['joint'], float); Q, b = T[at[s['parent']]] if s['parent'] else (np.eye(3), np.zeros(3)); T.append((Q @ r, Q @ (p - r @ p) + b))
    M = np.array([t[0] for t in T]); B = np.array([t[1] for t in T]); w = w0[:, None]
    return M[bones[:, 0]] * w[:, None] + M[bones[:, 1]] * (1 - w[:, None]), B[bones[:, 0]] * w + B[bones[:, 1]] * (1 - w)


def solve(x0, c, free, K):
    """Minimum von xᵀKx + c·|x − x0|² über die freien Ecken, die übrigen fest."""
    u = np.flatnonzero(free); KU = K[u]; M = (KU[:, u] + diags(c[u])).tocsc(); near = np.unique(KU.indices); near = near[~free[near]]
    x = x0.copy(); x[u] = splu(M).solve(c[u, None] * x0[u] - KU[:, near] @ x0[near]); return x


def contact_zone(v, n):
    t = cKDTree(v); z = np.zeros(len(v), bool); i = np.flatnonzero((np.abs(v[:, 0]) > .07) & (np.abs(v[:, 0]) < .24) & (v[:, 1] > .18) & (v[:, 1] < .50))
    for s, dists, r in ((1, np.arange(.002, .05, .004), .006), (-1, np.arange(.002, .02, .003), .004)):    # davor; bei Durchdringung auch dahinter
        for d in dists: q, j = t.query(v[i] + s * n[i] * d, workers=-1); z[i[(q < r) & (np.einsum('ij,ij->i', n[j], n[i]) < -.2)]] = True
    return z


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('--in', dest='inp', required=True); ap.add_argument('--weights', required=True); ap.add_argument('--out', required=True); a = ap.parse_args()
    h, ms = anatomy_io.load(a.inp); m = ms[0]; v, f = m['pos'], m['tri']; N = len(v); names = [s['name'] for s in h['segments']]; n = vnormals(v, f)
    h0, m0 = anatomy_io.load(a.weights); S = m0[0]
    e = np.unique(np.sort(np.vstack([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1), axis=0); ii, jj = np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]]
    dense = lambda b, w: (lambda W: (np.add.at(W, (np.arange(N), b[:, 0]), w), np.add.at(W, (np.arange(N), b[:, 1]), 1 - w), W)[2])(np.zeros((N, len(names))))
    # 1. Gewichte von der richtigen Seite
    B, w0, shapes, _, _ = transfer(v, n, S, h); old = dense(m['bones'], m['w0']); W = dense(B, w0); ch = np.abs(W - old).sum(1) / 2
    log('Gewichte: andere Seite an', int((ch > .5).sum()), 'Ecken, Abweichung über 0,1 an', int((ch > .1).sum()))
    wrong = ch > .02; B = np.where(wrong[:, None], B, m['bones']); w0 = np.where(wrong, w0, m['w0']); W = dense(B, w0); sh = [np.where(wrong[:, None], s, t) for s, t in zip(shapes[:3], m['shapes'][:3])] + list(m['shapes'][3:])
    # 2. Kontaktzone und Abstand auf der Haut dazu
    z = contact_zone(v, n); L = np.linalg.norm(v[e[:, 0]] - v[e[:, 1]], axis=1); gd = dijkstra(csr_matrix((np.r_[L, L], (ii, jj)), shape=(N, N)), indices=np.flatnonzero(z), min_only=True, limit=.12); gd[~np.isfinite(gd)] = 1; log('Kontaktzone', int(z.sum()), 'Ecken')
    A = csr_matrix((np.ones(len(ii)), (ii, jj)), shape=(N, N)); deg = np.asarray(A.sum(1)).ravel(); Av = (diags(1 / deg) @ A).tocsr(); I = identity(N, format='csr'); Lap = (I - Av).tocsr(); K = ((diags(deg) - A) / 6 + BEND * (Lap.T @ Lap)).tocsr()
    # 3. Membran in der A-Pose
    rA = {'Oberarm rechts': rot_z(APOSE_DEG), 'Oberarm links': rot_z(-APOSE_DEG)}; M, b = blended(h, B, w0, rA); xA = np.einsum('nij,nj->ni', M, v) + b
    arm = W[:, [i for i, s in enumerate(names) if 'arm' in s or 'Hand' in s]].sum(1); side = np.sign(v[:, 0]); at = lambda x, y, zz: np.stack([side * x, np.full(N, y), np.full(N, zz)], 1)
    apex = at(.150, .395, -.030); free = np.where(arm > .5, ss(.115, .055, np.linalg.norm(xA - apex, axis=1)), ss(.205, .245, v[:, 1]))       # an der Achsel frei, sonst am Bestand
    c = 10 ** (-4 * free + np.log10(.08) * (1 - free)) + .6 * ss(.010, .040, gd) ** 2; U = gd < .040
    fold = ss(.055, .035, np.linalg.norm((v - at(.138, .385, .052)) * [1, .9, .7], axis=1)) * (arm < .8); U |= fold > 0; c = np.where(fold > 0, np.minimum(c, 10 ** (np.log10(.6) * (1 - fold) + np.log10(.012) * fold)), c)
    x = solve(xA, c, U, K); log('Membran gelöst,', int(U.sum()), 'Ecken, größter Weg', round(float(np.linalg.norm(x - xA, axis=1).max() * 1000), 1), 'mm')
    # 4. Armanteil harmonisch über die neue Fläche (Kantenlängen der A-Pose)
    g = .004 / np.maximum(np.linalg.norm(x[e[:, 0]] - x[e[:, 1]], axis=1), 5e-4); Aw = csr_matrix((np.r_[g, g], (ii, jj)), shape=(N, N)); dw = np.asarray(Aw.sum(1)).ravel(); Lw = (I - diags(1 / dw) @ Aw).tocsr()
    W = solve(W, 1e-4 + .5 * ss(.05, .085, np.linalg.norm(x - apex, axis=1)) + .5 * ss(.02, .040, gd) ** 2, U, ((diags(dw) - Aw) / 6 + 4 * (Lw.T @ Lw)).tocsr()); W = np.clip(W, 0, 1)
    o = np.argsort(-W, 1)[:, :2]; w = np.take_along_axis(W, o, 1); w = np.round(w[:, 0] / w.sum(1) * 255) / 255; B = np.where(U[:, None], o, B); w0 = np.where(U, w, w0); B[w0 > .996, 1] = B[w0 > .996, 0]
    M, b = blended(h, B, w0, rA); x = np.where(U[:, None], np.einsum('nij,nj->ni', np.linalg.inv(M), x - b), v)
    # 5. nichts darf vor der Haut liegen
    moved = np.linalg.norm(x - v, axis=1) > .0004; tm = cKDTree(np.concatenate([x[moved], v[moved]])); q = np.concatenate([p['pos'] for p, i in zip(ms[1:], h['meshes'][1:]) if i['layer'] in ('muscle', 'bone')]); q = q[tm.query(q, distance_upper_bound=.03, workers=-1)[0] < .03]
    for _ in range(6):
        nx = vnormals(x, f); c_, cn, d = nearest_any(x, f, q); near = q[(np.einsum('ij,ij->i', q - c_, cn) > -.001) & (d < .02)]
        out = near[anatomy_io.winding(near, x, f) < .5] if len(near) else near
        if not len(out): log('Muskeln und Knochen: alle unter der Haut'); break
        d, j = cKDTree(x).query(out, k=3); log('vor der Haut:', len(out), 'Ecken, bis', round(float(d[:, 0].max() * 1000), 1), 'mm'); lift = np.zeros(N)
        for k in range(3): np.maximum.at(lift, j[:, k], d[:, 0] + .0015)
        for _ in range(4): lift = np.maximum(lift, .75 * np.asarray(A.multiply(lift[None, :]).tocsr().max(1).todense()).ravel())
        for _ in range(3): lift = .5 * lift + .5 * (Av @ lift)
        x = x + nx * np.minimum(lift, .006)[:, None] * U[:, None]
    log('Ruhehaltung: größter Weg', round(float(np.linalg.norm(x - v, axis=1).max() * 1000), 1), 'mm, Median in der Zone', round(float(np.median(np.linalg.norm(x - v, axis=1)[U]) * 1000), 1), 'mm')
    out = [dict(pos=x, idx=f.ravel(), short=h['meshes'][0]['shortIndex'], bones=B, w0=w0, shapes=sh, detail=m.get('detail'))]
    for p, i in zip(ms[1:], h['meshes'][1:]): out.append(dict(pos=p['pos'], idx=p['tri'].ravel(), short=i['shortIndex'], bones=p.get('bones'), w0=p.get('w0'), shapes=p['shapes'], detail=p.get('detail')))
    anatomy_io.save(a.out, h, out); log('geschrieben', a.out)


def nearest_any(v, f, p, cand=8):
    """Nächster Punkt auf dem Netz (über die Ecken gesucht, an ihren Dreiecken genau gerechnet): Punkt, Dreiecksnormale, Abstand."""
    order = np.argsort(f.ravel(), kind='stable'); start = np.searchsorted(f.ravel()[order], np.arange(len(v) + 1)); inc = order // 3; _, i = cKDTree(v).query(p, k=cand, workers=-1)
    t = v[f]; tn = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); tn /= np.linalg.norm(tn, axis=1, keepdims=True) + 1e-20; best = np.full(len(p), 1e9); q = p.copy(); qn = np.zeros_like(p); most = int((start[1:] - start[:-1]).max())
    for c in range(cand):
        for k in range(most):
            s = start[i[:, c]] + k; has = np.flatnonzero(s < start[i[:, c] + 1])
            if not len(has): break
            tri = inc[s[has]]; y = closest_on_tri(p[has], t[tri]); d = np.linalg.norm(y - p[has], axis=1); b = d < best[has]; best[has[b]] = d[b]; q[has[b]] = y[b]; qn[has[b]] = tn[tri[b]]
    return q, qn, best


if __name__ == '__main__': main()

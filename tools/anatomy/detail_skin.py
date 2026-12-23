#!/usr/bin/env python3
"""Feine Haut an Kopf, Händen und Füßen — aus der Originalhaut von BodyParts3D (FMA7163), nicht aus dem geglätteten Volumen.

Warum: build_anatomy/apose_skin bauen die Haut aus einem 2-mm-Volumen mit 4 Voxeln Schließung. Das trennt Arme und Beine sauber,
verschluckt aber Lider, Nasenlöcher, Lippen, Fingerzwischenräume, Zehen, Brustwarzen und Nabel. Das Original hat sie, und es
passt ohne Verschiebung zu Schädel, Handskelett und Muskeln (gleicher Datensatz).

Ablauf (auf der fertigen body.bin):
 1. Ursprung der Modellkoordinaten im Original aus zwei Schädelknochen (Unterkiefer, Stirnbein), Restfehler 0,2 mm.
 2. Kopf, Hände, Füße: Abstandsfeld mit 0,6–0,7 mm Raster, von außen geflutet, Schließradius 1 mm (skinvol.cpp). Ohren fehlen in
    BodyParts3D: Ohrmuscheln aus dem MakeHuman-Grundnetz (CC0), auf 62 mm Höhe skaliert, an den Gehörgang gesetzt, weich
    vereinigt. Oberfläche bilden, auf das Original zurückschieben (Unterraster-Genauigkeit), neu vernetzen: Gesicht und
    Ohren 1,3 mm, Finger/Zehen 1,8–2 mm, sonst 3–4,5 mm.
 3. Übrige Haut: Ecken auf das Original schieben, wo es näher als 4 mm und gleich gerichtet liegt (nicht in Achsel und
    Schritt, dort bleibt die getrennte Haut aus apose_skin.py); Brustwarzen und Nabel örtlich feiner.
 4. An Hals, Unterarm und Unterschenkel eben geschnitten und Ecke auf Ecke verschweißt (wasserdicht).
 5. Gewichte, Teilnetze (Haut/Unterhose) und Atmungs-Formen vom bisherigen Netz (nächster Punkt, baryzentrisch).
 6. Neue Formen „Lidschluss rechts/links“: Oberlid gleitet auf der Augapfelkugel zum Unterlid.
 7. Merkmale je Ecke (Haut-Shader): Schleimhaut/Lippen, Haar (Kopf, Brauen, Bart), Dicke, Hohlraum — aus Geometrie und Lage.

Aufruf: python3 tools/anatomy/detail_skin.py --raw DIR (FMA7163/FMA52748/FMA52734.stl) --mh makehuman/data --in body.bin --out body.bin
Abhängigkeiten: numpy, scipy, trimesh, scikit-image, pymeshlab, g++
"""
import argparse, os, subprocess, sys, tempfile, time
import numpy as np
import trimesh
from scipy.optimize import minimize
from scipy.spatial import cKDTree
from skimage import measure
from scipy.ndimage import distance_transform_edt as edt

HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import anatomy_io                      # noqa: E402

T0 = time.time()
def log(*a): print(f'[{time.time() - T0:5.0f} s]', *a, flush=True)


def bp(v): return np.stack([-v[:, 0], v[:, 2], -v[:, 1]], 1) / 1000     # BodyParts3D (mm) → Unity-Achsen (m)


# ---------------------------------------------------------------- Oberflächen

class Surface:
    """Dichte Stichprobe eines Netzes mit Normalen: nächster gleich gerichteter Punkt (Ort und Normale im Suchbaum)."""
    def __init__(self, v, f, n, seed=1, lam=0.004):
        t = v[f]; nn = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); a = np.linalg.norm(nn, axis=1); ok = a > 1e-14; t, nn, a = t[ok], nn[ok] / a[ok, None], a[ok]
        rng = np.random.default_rng(seed); k = rng.choice(len(t), n, p=a / a.sum()); r = rng.random((n, 2)); s = r.sum(1) > 1; r[s] = 1 - r[s]
        self.t, self.tn, self.k, self.lam = t, nn, k, lam
        p = t[k, 0] + (t[k, 1] - t[k, 0]) * r[:, :1] + (t[k, 2] - t[k, 0]) * r[:, 1:]
        self.tree = cKDTree(np.concatenate([p, nn[k] * lam], 1))

    def nearest(self, p, n, cand=6):
        """Nächster Punkt je Anfrage: Punkt, Normale, Abstand (unter den Dreiecken der nächsten Stichproben genau gerechnet)."""
        _, i = self.tree.query(np.concatenate([p, n * self.lam], 1), k=cand, workers=-1)
        best = np.full(len(p), 1e9); q = p.copy(); qn = n.copy()
        for c in range(cand):
            t = self.t[self.k[i[:, c]]]; x = closest_on_tri(p, t); d = np.linalg.norm(x - p, axis=1); tn = self.tn[self.k[i[:, c]]]
            b = (d < best) & (np.einsum('ij,ij->i', tn, n) > 0.2); best[b] = d[b]; q[b] = x[b]; qn[b] = tn[b]
        return q, qn, best


def closest_on_tri(p, t):
    a, b, c = t[:, 0], t[:, 1], t[:, 2]; ab, ac, ap = b - a, c - a, p - a; D = lambda x, y: np.einsum('ij,ij->i', x, y)
    d1, d2 = D(ab, ap), D(ac, ap); bp_ = p - b; d3, d4 = D(ab, bp_), D(ac, bp_); cp = p - c; d5, d6 = D(ab, cp), D(ac, cp)
    va, vb, vc = d3 * d6 - d5 * d4, d5 * d2 - d1 * d6, d1 * d4 - d3 * d2; s = va + vb + vc; s = np.where(np.abs(s) < 1e-30, 1e-30, s)
    v, w = vb / s, vc / s; r = a + ab * v[:, None] + ac * w[:, None]
    def put(m, x): r[m] = x[m]
    e = np.clip(d1 / np.where(d1 - d3 == 0, 1, d1 - d3), 0, 1); put((vc <= 0) & (d1 >= 0) & (d3 <= 0), a + ab * e[:, None])
    e = np.clip(d2 / np.where(d2 - d6 == 0, 1, d2 - d6), 0, 1); put((vb <= 0) & (d2 >= 0) & (d6 <= 0), a + ac * e[:, None])
    q = (d4 - d3) + (d5 - d6); e = np.clip((d4 - d3) / np.where(q == 0, 1, q), 0, 1); put((va <= 0) & (d4 - d3 >= 0) & (d5 - d6 >= 0), b + (c - b) * e[:, None])
    put((d1 <= 0) & (d2 <= 0), a); put((d3 >= 0) & (d4 <= d3), b); put((d6 >= 0) & (d5 <= d6), c)
    return r


def vnormals(v, f):
    n = np.zeros_like(v); t = v[f]; k = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0])
    for i in range(3): np.add.at(n, f[:, i], k)
    return n / (np.linalg.norm(n, axis=1, keepdims=True) + 1e-20)


def adjacency(f, n):
    from scipy.sparse import coo_matrix
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); e = np.concatenate([e, e[:, ::-1]]); a = coo_matrix((np.ones(len(e)), (e[:, 0], e[:, 1])), (n, n)).tocsr(); a.data[:] = 1
    from scipy.sparse import diags
    return diags(1 / np.maximum(1, np.asarray(a.sum(1)).ravel())) @ a


def taubin(v, f, it=6, lam=0.5, mu=-0.52, fix=None):
    A = adjacency(f, len(v)); v = v.copy()
    for _ in range(it):
        for s in (lam, mu):
            d = (A @ v - v) * s
            if fix is not None: d[fix] = 0
            v += d
    return v


def cleaned(v, f):
    m = trimesh.Trimesh(v, f, process=False); m.merge_vertices(digits_vertex=8); m.update_faces(m.nondegenerate_faces(height=1e-9)); m.update_faces(m.unique_faces()); m.remove_unreferenced_vertices()
    return np.asarray(m.vertices), np.asarray(m.faces)


def largest(v, f):
    m = trimesh.Trimesh(v, f, process=False); c = trimesh.graph.connected_components(m.face_adjacency, min_len=1, nodes=np.arange(len(f))); k = max(c, key=len); f = f[np.sort(k)]
    u, i = np.unique(f, return_inverse=True); return v[u], i.reshape(f.shape)


def remesh(v, f, zones, it=6):
    """Gleichmäßig neu vernetzen, je Zone eigene Kantenlänge: zones = [(Funktion Punkt → bool, Kante m)], später = Vorrang."""
    import pymeshlab
    for fn, ln in zones:
        ms = pymeshlab.MeshSet(verbose=False); sel = fn(v[f].mean(1)).astype(np.float64)
        ms.add_mesh(pymeshlab.Mesh(v, f, f_scalar_array=sel)); ms.compute_selection_by_condition_per_face(condselect='fq > 0.5')
        ms.meshing_isotropic_explicit_remeshing(iterations=it, targetlen=pymeshlab.PureValue(ln), selectedonly=True, checksurfdist=False, adaptive=False, featuredeg=60)
        m = ms.current_mesh(); v, f = m.vertex_matrix().copy(), m.face_matrix().copy().astype(np.int64)
    return v, f


# ---------------------------------------------------------------- Volumen

class Volume:
    def __init__(self, exe, tmp): self.exe, self.tmp = exe, tmp

    def field(self, tri, lo, hi, pitch, r, test, start_top=True, plane=None):
        lo, hi = np.asarray(lo, float), np.asarray(hi, float); n = np.ceil((hi - lo) / pitch).astype(int)
        k = ((tri.max(1) > lo) & (tri.min(1) < hi)).all(1); t = tri[k]
        if plane is not None:
            a, w = plane; b = [i for i in range(3) if i != a]; q = np.zeros((4, 3)); q[:, a] = w
            q[:, b[0]] = [lo[b[0]], hi[b[0]], hi[b[0]], lo[b[0]]]; q[:, b[1]] = [lo[b[1]], lo[b[1]], hi[b[1]], hi[b[1]]]; t = np.concatenate([t, q[[[0, 1, 2], [0, 2, 3]]]])
        p = lambda s: os.path.join(self.tmp, s)
        t.astype(np.float32).tofile(p('tri')); test = np.asarray(test).reshape(-1, 3); test = test[((test > lo + .003) & (test < hi - .003)).all(1)]
        if plane is not None: test = test[test[:, plane[0]] > plane[1] + .004] if start_top else test[test[:, plane[0]] < plane[1] - .004]
        test.astype(np.float32).tofile(p('tst')); env = dict(os.environ)
        if start_top: env['OBEN'] = '1'
        o = subprocess.run([self.exe, p('tri'), str(len(t)), *map(str, lo), str(pitch), *map(str, n), p('tst'), str(len(test)), p('vol'), str(r)], env=env, capture_output=True, text=True, check=True).stdout.strip()
        return np.fromfile(p('vol'), np.float32).reshape(n[2], n[1], n[0]), o


def surface_of(V, lo, pitch):
    v, f, _, _ = measure.marching_cubes(V.transpose(2, 1, 0), 0.0); v = v * pitch + lo + pitch / 2
    if trimesh.Trimesh(v, f, process=False).volume < 0: f = f[:, ::-1]
    return largest(v, f.astype(np.int64))


def smooth_union(a, b, k):
    h = np.clip(0.5 + 0.5 * (a - b) / k, 0, 1); return b + (a - b) * h + k * h * (1 - h)


# ---------------------------------------------------------------- Schneiden und Verschweißen

def cut(v, f, normal, origin, mask=None):
    """Teil auf der Normalenseite der Ebene (nur Dreiecke in mask werden geschnitten, die übrigen bleiben)."""
    normal = np.asarray(normal, float) / np.linalg.norm(normal); d = (v - origin) @ normal; d[np.abs(d) < 1e-7] = 1e-7; mask = np.ones(len(f), bool) if mask is None else mask
    s = d[f] > 0; k = s.sum(1); keep = [f[~mask], f[mask & (k == 3)]]; nv = list(v); idx = {}
    def X(a, b):
        key = (a, b) if a < b else (b, a)
        if key not in idx: t = d[a] / (d[a] - d[b]); idx[key] = len(nv); nv.append(v[a] + (v[b] - v[a]) * t)
        return idx[key]
    new = []
    for q in f[mask & (k == 1)]:
        i = int(np.argmax(d[q] > 0)); a, b, c = q[i], q[(i + 1) % 3], q[(i + 2) % 3]; new.append((a, X(a, b), X(a, c)))
    for q in f[mask & (k == 2)]:
        i = int(np.argmin(d[q] > 0)); a, b, c = q[i], q[(i + 1) % 3], q[(i + 2) % 3]; ab, ac = X(a, b), X(a, c); new += [(ab, b, c), (ab, c, ac)]
    f2 = np.concatenate(keep + [np.array(new, int).reshape(-1, 3)]); nv = np.array(nv); u, i = np.unique(f2, return_inverse=True)
    rim = np.isin(u, np.array(list(idx.values()), int)); return nv[u], i.reshape(f2.shape), rim


def rim_loop(v, f, rim):
    """Größter geschlossener Rand aus Ecken in rim, in Laufrichtung der Randkanten."""
    e = np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]); key = {(a, b) for a, b in e.tolist()}
    nx = {a: b for a, b in e.tolist() if (b, a) not in key and rim[a] and rim[b]}; seen = set(); best = []
    for s in list(nx):
        if s in seen: continue
        l = []; x = s
        while x in nx and x not in seen: seen.add(x); l.append(x); x = nx[x]
        if x == s and len(l) > len(best): best = l
    return best


def weld(va, fa, ra, vb, fb, rb, tol=0.00025):
    """Zwei Netze an ihren (nahezu gleichen) ebenen Rändern verschweißen: Ecken beider Ränder auf eine gemeinsame Linie."""
    la, lb = rim_loop(va, fa, ra), rim_loop(vb, fb, rb)[::-1]; A = va[la]; n = len(la); L = np.linalg.norm(np.roll(A, -1, 0) - A, axis=1); S = np.concatenate([[0], np.cumsum(L)]); tot = S[-1]
    def param(p):
        a, b = A, np.roll(A, -1, 0); t = np.clip(np.einsum('ij,ij->i', p - a, b - a) / np.maximum(L * L, 1e-18), 0, 1); q = a + (b - a) * t[:, None]; k = int(np.argmin(((q - p) ** 2).sum(1))); return S[k] + t[k] * L[k], q[k]
    pb = [param(p) for p in vb[lb]]; sb = np.array([x[0] for x in pb]) % tot; moved = max(np.linalg.norm(x[1] - p) for x, p in zip(pb, vb[lb]))
    # B läuft in derselben Richtung: monoton machen
    k0 = int(np.argmin(sb)); lb = lb[k0:] + lb[:k0]; sb = np.concatenate([sb[k0:], sb[:k0]])
    if (np.diff(sb) < 0).mean() > 0.5: lb = lb[::-1]; sb = sb[::-1]; k0 = int(np.argmin(sb)); lb = lb[k0:] + lb[:k0]; sb = np.concatenate([sb[k0:], sb[:k0]])
    sb = np.maximum.accumulate(sb); sa = S[:-1].copy()
    at = lambda s: A[min(n - 1, np.searchsorted(S, s, 'right') - 1)] + (np.roll(A, -1, 0)[min(n - 1, np.searchsorted(S, s, 'right') - 1)] - A[min(n - 1, np.searchsorted(S, s, 'right') - 1)]) * ((s - S[min(n - 1, np.searchsorted(S, s, 'right') - 1)]) / max(1e-12, L[min(n - 1, np.searchsorted(S, s, 'right') - 1)]))
    # nahe Paare zusammenlegen, sonst beide Ecken in beide Ränder
    ev = sorted([(s, 0, i) for i, s in enumerate(sa)] + [(s, 1, i) for i, s in enumerate(sb)]); pts = []; ida = {}; idb = {}
    for s, w, i in ev:
        if pts and s - pts[-1][0] < tol and w not in pts[-1][1]: pts[-1][1].add(w)
        else: pts.append([s, {w}])
        (ida if w == 0 else idb)[i] = len(pts) - 1
    P = np.array([at(s) for s, _ in pts]); m = len(P); off = len(va); base = off + len(vb); V = np.concatenate([va, vb, P])
    def rebuild(f, loop, ids, o):
        g = f + o; mp = {loop[i] + o: ids[i] for i in ids}; nxt = {loop[i]: loop[(i + 1) % len(loop)] for i in range(len(loop))}; out = []
        for t in f.tolist():
            e = [(t[k], t[(k + 1) % 3], t[(k + 2) % 3]) for k in range(3) if nxt.get(t[k]) == t[(k + 1) % 3] or nxt.get(t[(k + 1) % 3]) == t[k]]
            if len(e) == 1:
                a, b, c = e[0]; ia, ib = mp[a + o], mp[b + o]; fw = nxt.get(a) == b; seq = []; k = ia
                while True:
                    seq.append(k)
                    if k == ib: break
                    k = (k + (1 if fw else -1)) % m
                    if len(seq) > m: raise RuntimeError('Naht läuft falsch')
                cc = base + mp[c + o] if c + o in mp else c + o
                out += [(base + seq[j], base + seq[j + 1], cc) for j in range(len(seq) - 1)]
            else: out.append(tuple(base + mp[x + o] if x + o in mp else x + o for x in t))
        return out
    F = np.array(rebuild(fa, la, ida, 0) + rebuild(fb, lb, idb, off)); F = F[(F[:, 0] != F[:, 1]) & (F[:, 1] != F[:, 2]) & (F[:, 0] != F[:, 2])]
    u, i = np.unique(F, return_inverse=True); return V[u], i.reshape(F.shape), moved, P


def open_edges(f):
    e = np.sort(np.concatenate([f[:, [0, 1]], f[:, [1, 2]], f[:, [2, 0]]]), 1); _, c = np.unique(e, axis=0, return_counts=True); return int((c == 1).sum()), int((c > 2).sum())


# ---------------------------------------------------------------- MakeHuman-Ohr

def makehuman_head(data):
    v = []; q = []; g = ''
    for l in open(os.path.join(data, '3dobjs/base.obj')):
        if l.startswith('v '): v.append([float(x) for x in l.split()[1:4]])
        elif l.startswith('g '): g = l[2:].strip()
        elif l.startswith('f ') and g == 'body': q.append([int(x.split('/')[0]) - 1 for x in l.split()[1:]])
    v = np.array(v)
    for n in ('macrodetails/caucasian-male-young', 'macrodetails/universal-male-young-averagemuscle-averageweight'):
        for l in open(os.path.join(data, 'targets', n + '.target')):
            if l[0] not in '#\n': p = l.split(); v[int(p[0])] += [float(x) for x in p[1:4]]
    f = np.array([t for p in q for t in ([p[0], p[1], p[2]],) + (([p[0], p[2], p[3]],) if len(p) == 4 else ())])
    v = v * 0.1 * [-1, 1, 1]; f = f[:, ::-1]                     # dm → m; Seite spiegeln (Unity: x = rechts)
    k = v[f][:, :, 1].min(1) > 0.64; f = f[k]; u, i = np.unique(f, return_inverse=True); return trimesh.remesh.subdivide_loop(v[u], i.reshape(f.shape), 2)


# ---------------------------------------------------------------- Teile

EYE_R = 0.0154
FACE = lambda p: (p[:, 2] > 0.040) & (p[:, 1] > 0.600) & (p[:, 1] < 0.748) & (np.abs(p[:, 0]) < 0.056)
EAR = lambda p: (np.abs(p[:, 0]) > 0.061) & (p[:, 1] > 0.660) & (p[:, 1] < 0.735) & (p[:, 2] > -0.038) & (p[:, 2] < 0.014)


def fine_part(vol, tri, src, lo, hi, pitch, r, test, top, plane, extra=None):
    V, o = vol.field(tri, lo, hi, pitch, r, test, top, plane); lo = np.asarray(lo, float); log(o)
    if extra is not None: V = extra(V, lo, pitch)
    v, f = surface_of(V, lo, pitch); v = taubin(v, f, 4); n = vnormals(v, f); log(f'Oberfläche {len(v)} Ecken')
    q, _, d = src.nearest(v, n); ok = d < 1.6 * pitch; w = np.where(ok, 1.0, 0.0); A = adjacency(f, len(v)); disp = (q - v) * w[:, None]
    for _ in range(2): disp = np.where(ok[:, None], disp, A @ disp)
    v = taubin(v + disp, f, 3); return v, f, V, lo


def project(v, f, src, maxd=0.004, it=2, keep=None):
    """Ecken auf das Original schieben; Verschiebung an ungültigen Stellen aus den Nachbarn, zum Kontaktbereich hin auslaufend."""
    A = adjacency(f, len(v))
    for _ in range(it):
        n = vnormals(v, f); q, qn, d = src.nearest(v, n); ok = (d < maxd) & (np.einsum('ij,ij->i', qn, n) > 0.6)
        if keep is not None: ok &= ~keep
        w = np.ones(len(v)); far = d > 0.0045; w[far] = 0                  # Achsel, Schritt: hier ist das Original verwachsen
        for _ in range(7): w = np.where((A @ (w < .5)) > 0, 0, w)         # sieben Ringe (≈ 3 cm) aussparen, dann weich auslaufen
        for _ in range(5): w = np.minimum(w, A @ w)
        disp = np.where(ok[:, None], q - v, 0) * w[:, None]
        for _ in range(2): disp = np.where(ok[:, None], disp, 0.8 * (A @ disp) * (w > 0)[:, None])
        v = v + disp
    return v


def transfer(v, n, S, h, lam=0.02):
    """Knochengewichte und Atmungsformen vom bisherigen Netz (nächster Punkt, baryzentrisch). Gegenläufige Normalen zählen wie bis zu
    2·lam Abstand: Wo Arm und Brustwand oder beide Oberschenkel sich berühren, käme das Gewicht sonst von der falschen Seite."""
    src = Surface(S['pos'], S['tri'], 1500000, lam=lam); _, i = src.tree.query(np.concatenate([v, n * lam], 1), k=6, workers=-1)
    tn = np.cross(S['pos'][S['tri'][:, 1]] - S['pos'][S['tri'][:, 0]], S['pos'][S['tri'][:, 2]] - S['pos'][S['tri'][:, 0]]); ln = np.linalg.norm(tn, axis=1); tn /= ln[:, None] + 1e-20; ids = np.flatnonzero(ln > 1e-14)
    best = np.full(len(v), 1e9); T = np.zeros(len(v), int); Q = v.copy(); cost = best.copy()
    for c in range(6):
        k = ids[src.k[i[:, c]]]; x = closest_on_tri(v, S['pos'][S['tri'][k]]); d = np.linalg.norm(x - v, axis=1); q = d + .5 * lam * np.linalg.norm(tn[k] - n, axis=1); b = q < cost; cost[b] = q[b]; best[b] = d[b]; T[b] = k[b]; Q[b] = x[b]
    t = S['pos'][S['tri'][T]]; bc = trimesh.triangles.points_to_barycentric(t, Q); bc = np.clip(np.nan_to_num(bc, nan=1 / 3), 0, 1); bc /= bc.sum(1, keepdims=True); tv = S['tri'][T]
    ns = len(h['segments']); W = np.zeros((len(v), ns))
    for c in range(3):
        for b, w in ((0, S['w0'][tv[:, c]]), (1, 1 - S['w0'][tv[:, c]])): np.add.at(W, (np.arange(len(v)), S['bones'][tv[:, c], b]), bc[:, c] * w)
    o = np.argsort(-W, 1)[:, :2]; w = np.take_along_axis(W, o, 1); w0 = w[:, 0] / np.maximum(1e-9, w.sum(1)); o[w0 > 0.996, 1] = o[w0 > 0.996, 0]
    shapes = [sum(s[tv[:, c]] * bc[:, c:c + 1] for c in range(3)) for s in S['shapes']]
    return o, w0, shapes, best, T


def lid_shape(v, f, C, side):
    """Lidschluss: Oberlid dreht um die Querachse durch den Augapfel nach unten, bis sein Rand das Unterlid berührt."""
    p = (v - C) * [side, 1, 1]; r = np.linalg.norm(p, axis=1); az = np.degrees(np.arctan2(p[:, 0], p[:, 2])); el = np.degrees(np.arctan2(p[:, 1], np.hypot(p[:, 0], p[:, 2])))
    lid = (r > EYE_R + 0.0002) & (r < EYE_R + 0.010) & (np.abs(az) < 62) & (p[:, 2] > 0) & (np.abs(p[:, 0]) < .0225)
    # Lidränder je Azimut: tiefster Punkt des Oberlids, höchster des Unterlids vor der Augapfelfläche
    up, lo = {}, {}; bins = np.arange(-56, 57, 4)
    for b in bins:
        k = lid & (np.abs(az - b) < 3.0) & (r < EYE_R + 0.0055); e = np.sort(el[k])
        if len(e) < 6: continue
        g = np.diff(e); mid = (e[1:] + e[:-1]) / 2; j = np.where((np.abs(mid + 2) < 22))[0]
        if len(j) == 0: continue
        i = j[np.argmax(g[j])]
        if g[i] > 3: up[b] = e[i + 1]; lo[b] = e[i]
    if len(up) < 5: raise RuntimeError(f'Lidspalte nicht gefunden ({side}): {len(up)}')
    bs = np.array(sorted(up)); U = np.interp(az, bs, [up[b] for b in bs]); L = np.interp(az, bs, [lo[b] for b in bs]); out = np.clip(np.maximum(bs.min() - az, az - bs.max()) / 8, 0, 1)
    crease = 34.0; t = np.clip((el - U) / np.maximum(4, crease - U), 0, 1); s = 1 - t * t * (3 - 2 * t); s = np.where(el < U, np.where(el > U - 6, 1.0, 0), s) * (1 - out)
    s *= lid | ((r > EYE_R - 0.004) & (el > U - 4) & (el < crease) & (np.abs(az) < 62) & (p[:, 2] > 0) & (np.abs(p[:, 0]) < .0225))
    gap = np.maximum(0, U - L); a = np.radians(gap * 1.04) * s; el2 = np.radians(el) - a; rr = np.maximum(r, EYE_R + 0.0012 * s) + 0.0004 * s
    q = np.stack([rr * np.cos(el2) * np.sin(np.radians(az)), rr * np.sin(el2), rr * np.cos(el2) * np.cos(np.radians(az))], 1)
    d = np.where((s > 1e-3)[:, None], (q - p) * [side, 1, 1], 0); A = adjacency(f, len(v)); m = np.abs(d).sum(1) > 0
    for _ in range(3): d = np.where(m[:, None], 0.5 * d + 0.5 * (A @ d), d)
    return d.astype(np.float32), dict(zip(bs.tolist(), zip([round(up[b], 1) for b in bs], [round(lo[b], 1) for b in bs])))


def field_sample(V, lo, pitch, p):
    from scipy.ndimage import map_coordinates
    c = (p - lo) / pitch - 0.5; return map_coordinates(V, [c[:, 2], c[:, 1], c[:, 0]], order=1, mode='nearest')


def thickness(V, lo, pitch, v, n, maxd=0.03):
    d = np.full(len(v), maxd); live = np.ones(len(v), bool)
    for s in np.arange(0.0015, maxd, pitch):
        k = np.flatnonzero(live); x = field_sample(V, lo, pitch, v[k] - n[k] * s); h = x < 0; d[k[h]] = s; live[k[h]] = False
    return d


def openness(V, lo, pitch, v, n, rays=40, maxd=0.025):
    i = np.arange(rays) + .5; ph = np.arccos(np.sqrt(1 - i / rays)); th = np.pi * (1 + 5 ** .5) * i; L = np.stack([np.cos(th) * np.sin(ph), np.sin(th) * np.sin(ph), np.cos(ph)], 1)
    a = np.where(np.abs(n[:, 1:2]) < .9, [[0, 1., 0]], [[1., 0, 0]]); T = np.cross(a, n); T /= np.linalg.norm(T, axis=1, keepdims=True); B = np.cross(n, T); o = np.zeros(len(v))
    for l in L:
        dr = T * l[0] + B * l[1] + n * l[2]; live = np.ones(len(v), bool)
        for s in np.arange(0.0015, maxd, 0.0012):
            k = np.flatnonzero(live); h = field_sample(V, lo, pitch, v[k] + dr[k] * s + n[k] * 0.0006) > 0.0002; live[k[h]] = False
        o += live
    return o / rays


def main():
    ap = argparse.ArgumentParser(); ap.add_argument('--raw', required=True); ap.add_argument('--mh', required=True); ap.add_argument('--in', dest='inp', required=True); ap.add_argument('--out', required=True); ap.add_argument('--keep'); a = ap.parse_args()
    h, ms = anatomy_io.load(a.inp); S = ms[0]; names = [i['name'] for i in h['meshes']]; tmp = tempfile.mkdtemp()
    exe = os.path.join(tmp, 'skinvol'); subprocess.check_call(['g++', '-O3', '-march=native', '-fopenmp', os.path.join(HERE, 'skinvol.cpp'), '-o', exe]); vol = Volume(exe, tmp)
    # 1. Ursprung
    org = []
    for fid, n in (('FMA52748', 'mandible'), ('FMA52734', 'frontal bone')):
        m = trimesh.load(os.path.join(a.raw, fid + '.stl')); m = trimesh.Trimesh(bp(np.asarray(m.vertices)), m.faces); t = cKDTree(np.asarray(trimesh.sample.sample_surface(m, 600000, seed=1)[0])); p = ms[names.index(n)]['pos']; o0 = np.array([.0007, .8201, .0929])
        r = minimize(lambda o: np.sqrt((t.query(p + o, workers=-1)[0] ** 2).mean()), o0, method='Nelder-Mead', options=dict(xatol=1e-6, fatol=1e-10, initial_simplex=np.array([o0, o0 + [.003, 0, 0], o0 + [0, .003, 0], o0 + [0, 0, .004]]))); org.append(r.x); log(n, 'Restfehler', round(r.fun * 1000, 2), 'mm')
    org = np.mean(org, 0); m = trimesh.load(os.path.join(a.raw, 'FMA7163.stl'), process=True); rv, rf = bp(np.asarray(m.vertices)) - org, np.asarray(m.faces)
    if trimesh.Trimesh(rv, rf, process=False).volume < 0: rf = rf[:, ::-1]
    raw = rv[rf]; src = Surface(rv, rf, 6000000); log('Original', len(rf), 'Dreiecke, Ursprung', np.round(org, 5))
    test = np.concatenate([x['pos'] for x, i in zip(ms, h['meshes']) if i['layer'] in ('bone', 'brain')]); J = {j['name']: np.array(j['pos']) for j in h['joints']}
    seg = [s['name'] for s in h['segments']]
    ev = ms[names.index('eyeball')]['pos']; eyes = []
    for s in (1, -1):
        q = ev[ev[:, 0] * s > 0]; x = np.linalg.lstsq(np.c_[2 * q, np.ones(len(q))], (q ** 2).sum(1), rcond=None)[0]; eyes.append(x[:3])
    # 2. Kopf mit Ohren
    mv, mf = makehuman_head(a.mh); can_mh = np.array([0.0, 0.799, 0.053]); can = np.array([0.0, 0.692, -0.003]); k = 1.07; parts = []
    ear = (mv - can_mh) * k + can; ear[:, 0] = mv[:, 0] * k - np.sign(mv[:, 0]) * 0.0080
    ev2, ef2 = ear, mf; ef2 = ef2[(np.abs(ear[mf].mean(1) - [0, .697, -.012]) < [1, .075, .075]).all(1)]; esrc = Surface(ev2, ef2, 1500000)
    def add_ears(V, lo, pitch):
        for s in (1, -1):
            b0 = np.array([.022 if s > 0 else -.0985, .652, -.045]); b1 = np.array([.0985 if s > 0 else -.022, .742, .021]); i0 = np.round((b0 - lo) / pitch).astype(int); lo2 = lo + i0 * pitch; hi2 = lo2 + np.floor((b1 - lo2) / pitch) * pitch
            t = ev2[ef2]; E, o = vol.field(t, lo2, hi2, pitch, 0.0006, np.array([[s * .045, .69, -.01]]), s > 0); log('Ohr', o); n = E.shape; sl = tuple(slice(i0[2 - q], i0[2 - q] + n[q]) for q in range(3)); W = V[sl]
            E = E[:W.shape[0], :W.shape[1], :W.shape[2]]; z, y, x = np.meshgrid(*[np.arange(q) for q in E.shape], indexing='ij'); P = lo2 + (np.stack([x, y, z], -1) + .5) * pitch
            c = np.maximum(np.abs(P[..., 1] - .697) / .036, np.abs(P[..., 2] + .012) / .0245); E = np.where(c > 1, -.01, E); sd = lambda F: np.where(F > 0, F, -edt(F <= 0) * pitch); q = np.hypot((P[..., 1] - .697) / .0345, (P[..., 2] + .012) / .0215); q = np.clip((q - .98) / .32, 0, 1); A_, B_ = sd(W), sd(E) - .008 * q * q * (3 - 2 * q); u = smooth_union(A_, B_, .0020); near = (A_ > -.004) & (B_ > -.004) & (c < 1); W[:] = np.where(near, u, np.maximum(A_, B_))
        return V
    # seitliche Kopfgrenze: Box breiter wegen der Ohren
    hv, hf, HV, hlo = fine_part(vol, raw, src, [-.1, .54, -.125], [.1, .835, .14], .0007, .0010, test, True, (1, .545), add_ears)
    e = EAR(hv); n = vnormals(hv, hf); q, _, d = esrc.nearest(hv[e], n[e]); ok = d < .0012; x = hv[e]; x[ok] = q[ok]; hv[e] = x; hv = taubin(hv, hf, 2); np.savez(os.path.join(tmp, 'kopf.npz'), v=hv, f=hf)
    near_eye = lambda p, r: np.min([np.linalg.norm(p - c, axis=1) for c in eyes], 0) < r
    mouth = lambda p: (np.abs(p[:, 0]) < .032) & (p[:, 1] > .636) & (p[:, 1] < .676) & (p[:, 2] > .07)
    hv, hf = remesh(hv, hf, [(lambda p: ~FACE(p) & ~EAR(p), .0042), (lambda p: FACE(p) & ~near_eye(p, .024) & ~mouth(p), .0021), (EAR, .0016), (lambda p: near_eye(p, .024) | mouth(p), .0012)]); log('Kopf neu vernetzt', len(hv), 'Ecken')
    # Hände, Füße
    P = [(hv, hf, HV, hlo, .0007)]; joins = []
    for s, sn in ((1, 'rechts'), (-1, 'links')):
        for kind in ('Hand', 'Fuß'):
            if kind == 'Hand': w, t = J['Handgelenk ' + sn], J['Fingerspitze ' + sn]; lo, hi = np.minimum(w, t) - [.064, .03, .06], np.maximum(w, t) + [.064, .06, .055]; pl = (1, w[1] + .045); p_, r_ = .0006, .0008
            else: w = J['Sprunggelenk ' + sn]; lo, hi = np.array([.012 if s > 0 else -.172, -.838, -.11]), np.array([.172 if s > 0 else -.012, -.70, .165]); pl = (1, -.705); p_, r_ = .0007, .0008
            fv, ff, FV, flo = fine_part(vol, raw, src, lo, hi, p_, r_, test, False, pl)
            if kind == 'Hand':
                ax = t - w; ax /= np.linalg.norm(ax); fing = lambda p, w=w, ax=ax: (p - w) @ ax > .075; fv, ff = remesh(fv, ff, [(lambda p: ~fing(p), .0030), (fing, .0021)])
            else: toe = lambda p: (p[:, 2] > .075); fv, ff = remesh(fv, ff, [(lambda p: ~toe(p), .0040), (toe, .0023)])
            log(kind, sn, len(fv), 'Ecken'); P.append((fv, ff, FV, flo, p_)); joins.append((kind, sn))
    if os.environ.get('CACHE'): import pickle; pickle.dump((P, joins, S, h, eyes, rv, rf), open(os.environ['CACHE'], 'wb'))   # für Versuche an den späteren Schritten
    return assemble(a, h, S, seg, J, P, joins, eyes, rv, rf, src, names, ms, tmp)


def assemble(a, h, S, seg, J, P, joins, eyes, rv, rf, src, names, ms, tmp):
    # 3. übrige Haut
    sv, sf = S['pos'].copy(), S['tri'].copy(); dom = np.where(S['w0'] >= .5, S['bones'][:, 0], S['bones'][:, 1]); sv = project(sv, sf, src); log('Übrige Haut auf das Original geschoben, Median', round(float(np.median(np.linalg.norm(sv - S['pos'], axis=1)) * 1000), 2), 'mm')
    ff_dom = dom[sf]
    def zone(names_): ids = [seg.index(x) for x in names_]; return np.isin(ff_dom, ids).any(1)
    # 4. schneiden und verschweißen
    planes = [((0, -1, 0), np.array([0, .590, 0]), zone(['Kopf', 'Hals', 'Thorax']) & (sv[sf][:, :, 1].min(1) > .56), P[0])]
    for (kind, sn), part in zip(joins, P[1:]):
        if kind == 'Hand': w, e = J['Handgelenk ' + sn], J['Ellbogen ' + sn]; u = (e - w) / np.linalg.norm(e - w); planes.append((u, w + u * .022, zone(['Hand ' + sn, 'Unterarm ' + sn]), part))
        else: planes.append(((0, 1, 0), np.array([0, -.732, 0]), zone(['Fuß ' + sn, 'Unterschenkel ' + sn]) & (np.sign(sv[sf][:, :, 0].mean(1)) == (1 if sn == 'rechts' else -1)), part))
    # Maske je Dreieck über alle Schnitte mitführen: Markierung als Eckenfeld geht beim Schneiden verloren → je Schnitt neu über Nachbarschaft zum Teil
    bodyv, bodyf = sv, sf
    for nrm, org_, mask0, part in planes:
        nrm = np.asarray(nrm, float); pt = cKDTree(part[0]); c = bodyv[bodyf].mean(1); near = pt.query(c, workers=-1)[0] < .012; ext = near | ((c - org_) @ nrm < 0) & (pt.query(c, workers=-1)[0] < .03)
        bodyv, bodyf, rb = cut(bodyv, bodyf, nrm, org_, ext); bodyv, bodyf, rb = keep_component(bodyv, bodyf, rb, nrm, org_)
        pv, pf, rp = cut(part[0], part[1], -nrm, org_); pv, pf, rp = keep_component(pv, pf, rp, -nrm, org_)
        bodyv, bodyf, mv_, seam = weld(bodyv, bodyf, rb, pv, pf, rp); log('Naht', np.round(org_, 3), 'Versatz höchstens', round(mv_ * 1000, 2), 'mm, offen/mehrfach', open_edges(bodyf))
        if os.environ.get('CACHE'): log('  vor dem Vernetzen', open_edges(bodyf))
        st = cKDTree(seam); bodyv, bodyf = remesh(bodyv, bodyf, [(lambda p, st=st: st.query(p, workers=-1)[0] < .007, .0034)], 4)
    v, f = cleaned(bodyv, bodyf); v, f = largest(v, f); log('Haut zusammen', len(v), 'Ecken', len(f), 'Dreiecke, offen/mehrfach', open_edges(f))
    # Brustwarzen und Nabel örtlich feiner, danach alles noch einmal auf das Original
    pts = landmarks(v, f, src); log('Merkpunkte', {k_: np.round(x, 3).tolist() for k_, x in pts.items()})
    v, f = remesh(v, f, [(lambda p: np.min([np.linalg.norm(p - x, axis=1) for x in pts.values()], 0) < .022, .0022)], 5)
    ears = EAR(v); v = project(v, f, src, .0035, 2, keep=ears | (np.abs(v[:, 1] - .59) < 0)); v, f = cleaned(v, f); log('Fertig', len(v), 'Ecken, offen/mehrfach', open_edges(f), 'Volumen', round(trimesh.Trimesh(v, f, process=False).volume * 1000, 2), 'L (bisher', round(trimesh.Trimesh(S['pos'], S['tri'], process=False).volume * 1000, 2), 'L)')
    if a.keep: np.savez(a.keep, v=v, f=f, eyes=np.array(eyes))
    return finish(a, h, ms, S, seg, J, P, joins, eyes, names, v, f, pts)


def keep_component(v, f, rim, nrm, org):
    """Nach dem Schnitt nur das große Stück behalten (Splitter jenseits der Ebene fallen weg)."""
    m = trimesh.Trimesh(v, f, process=False); c = max(trimesh.graph.connected_components(m.face_adjacency, min_len=1, nodes=np.arange(len(f))), key=len); f = f[np.sort(c)]; u, i = np.unique(f, return_inverse=True); return v[u], i.reshape(f.shape), rim[u]


def landmarks(v, f, src):
    """Brustwarzen (größte örtliche Erhebung vorn auf der Brust) und Nabel (tiefste Stelle auf der Mittellinie) am Original."""
    c = src.t.mean(1); n = src.tn; out = {}
    for s, k in ((1, 'Mamille rechts'), (-1, 'Mamille links')):
        q = (c[:, 0] * s > .06) & (c[:, 0] * s < .13) & (c[:, 1] > .36) & (c[:, 1] < .46) & (c[:, 2] > .05) & (n[:, 2] > .2); p = c[q]; t = cKDTree(p[:, :2]); i = t.query_ball_point(p[:, :2], .012); base = np.array([np.percentile(p[j, 2], 20) if len(j) > 8 else p[a, 2] for a, j in enumerate(i)]); out[k] = p[np.argmax(p[:, 2] - base)]
    q = (np.abs(c[:, 0]) < .012) & (c[:, 1] > .08) & (c[:, 1] < .2) & (c[:, 2] > .04); p = c[q]; t = cKDTree(p[:, :2]); i = t.query_ball_point(p[:, :2], .015); top = np.array([np.percentile(p[j, 2], 85) if len(j) > 8 else p[a, 2] for a, j in enumerate(i)]); out['Nabel'] = p[np.argmax(top - p[:, 2])]
    return out


def split_at(v, f, y, mask):
    """Dreiecke an der Ebene y teilen, beide Seiten behalten (glatter Hosensaum); nur Dreiecke in mask."""
    d = v[:, 1] - y; d[np.abs(d) < 1e-6] = 1e-6; idx = {}; nv = list(v); keep = []; s = d[f] > 0; c = mask & (s.any(1) & ~s.all(1)); keep = [f[~c]]; new = []
    def X(a, b):
        k = (a, b) if a < b else (b, a)
        if k not in idx: t = d[a] / (d[a] - d[b]); idx[k] = len(nv); nv.append(v[a] + (v[b] - v[a]) * t)
        return idx[k]
    for q in f[c]:
        t = d[q] > 0; i = int(np.argmax(t if t.sum() == 1 else ~t)); a, b, e = q[i], q[(i + 1) % 3], q[(i + 2) % 3]; ab, ae = X(a, b), X(a, e); new += [(a, ab, ae), (ab, b, e), (ab, e, ae)]
    return np.array(nv), np.concatenate(keep + [np.array(new, int).reshape(-1, 3)])


def ss(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


# Lippen (Meter, Modellkoordinaten; am Profil des Originals gemessen): Mundspalte y = 0,6475, Mundwinkel |x| = 26,5 mm
def lips(p):
    u = np.clip(np.abs(p[:, 0]) / .0265, 0, 1); x = np.abs(p[:, 0]); slit = .6475 + .0012 * u * u
    up = slit + (.0088 + .0016 * np.exp(-((x - .0062) / .0035) ** 2)) * np.sqrt(np.maximum(0, 1 - u ** 1.9)); lo = slit - .0112 * np.sqrt(np.maximum(0, 1 - u ** 2.3))
    return ss(-.0007, .0007, up - p[:, 1]) * ss(-.0007, .0007, p[:, 1] - lo) * (x < .0268) * ss(.078, .081, p[:, 2])


def brows(p):
    x = np.abs(p[:, 0]); c = np.interp(x, [.011, .020, .034, .045, .054], [.7305, .7335, .7368, .7352, .7302]); w = np.interp(x, [.009, .013, .030, .045, .055], [.0010, .0042, .0040, .0028, .0010])
    return ss(1.15, .75, np.abs(p[:, 1] - c) / w) * ss(.0085, .0125, x) * ss(.057, .053, x) * (p[:, 2] > .05)


def scalp(p):
    """Behaarte Kopfhaut (Abstand zur Haargrenze, > 0 behaart): vorn Stirn-Haaransatz über |x|, seitlich ein Linienzug in der
    Seitenansicht (z, y): Schläfe, Kotelette, Bogen über dem Ohr, hinter dem Ohr hinab, Nacken."""
    from matplotlib.path import Path
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]
    front = y - np.interp(x, [0, .02, .035, .045, .052, .060, .066, .075], [.7835, .7840, .7825, .776, .764, .748, .736, .726])
    L = np.array([(.060, .790), (.046, .772), (.034, .750), (.024, .732), (.0165, .716), (.0145, .700), (.012, .692), (.0075, .692), (.0065, .704), (.0055, .718), (.001, .729), (-.006, .7345), (-.014, .736), (-.023, .7335), (-.031, .727),
                  (-.037, .716), (-.0395, .702), (-.0405, .688), (-.044, .672), (-.051, .657), (-.062, .645), (-.078, .638), (-.115, .636)])
    q = np.c_[z, y]; a, b = L[:-1], L[1:]; t = np.clip(((q[:, None] - a) * (b - a)).sum(2) / ((b - a) ** 2).sum(1), 0, 1); d = np.linalg.norm(q[:, None] - (a + (b - a) * t[..., None]), axis=2).min(1)
    inside = Path(np.vstack([L, [(-.2, .636), (-.2, .9), (.060, .9)]])).contains_points(q); side = np.where(inside, d, -d); w = ss(.020, .046, z); return front * w + side * (1 - w)


def beard(p):
    x, y, z = np.abs(p[:, 0]), p[:, 1], p[:, 2]; top = np.interp(x, [0, .012, .022, .032, .045, .060, .070], [.6645, .6640, .661, .664, .672, .688, .705]); bot = np.interp(z, [-.02, .0, .02, .05, .09], [.655, .640, .618, .600, .596])
    m = ss(-.002, .004, top - y) * ss(-.006, .006, y - bot) * ss(-.006, .006, z - .0); nose = (np.abs(p[:, 0]) < .020) & (y > .6655); return np.where(nose, 0, m)


def finish(a, h, ms, S, seg, J, P, joins, eyes, names, v, f, pts):
    seg_of = lambda W0, B: np.where(W0 >= .5, B[:, 0], B[:, 1]); arms = [i for i, n in enumerate(seg) if 'arm' in n or 'Hand' in n]
    B, w0, _, _, _ = transfer(v, vnormals(v, f), S, h); arm = np.isin(seg_of(w0, B), arms)
    for y in (.10, -.17): v, f = split_at(v, f, y, ~arm[f].any(1) if len(v) == len(arm) else np.abs(v[f][:, :, 0]).max(1) < .19)
    B, w0, shapes, dist, _ = transfer(v, vnormals(v, f), S, h); dom = seg_of(w0, B); arm = np.isin(dom, arms); log('Gewichte übernommen, Abstand zum alten Netz Median/größter', np.round(np.median(dist) * 1000, 2), np.round(dist.max() * 1000, 1), 'mm')
    c = v[f].mean(1); sh = (c[:, 1] < .10) & (c[:, 1] > -.17) & ~arm[f].any(1); f = np.concatenate([f[~sh], f[sh]]); sub = [int((~sh).sum() * 3), int(sh.sum() * 3)]
    n = vnormals(v, f)
    # Lidschluss
    lid = {}
    for C, s, nme in ((eyes[0], 1, 'LidschlussRechts'), (eyes[1], -1, 'LidschlussLinks')): lid[nme], rim = lid_shape(v, f, C, s); log(nme, 'größter Weg', round(float(np.linalg.norm(lid[nme], axis=1).max() * 1000), 1), 'mm, Ränder', rim)
    # Dicke und Öffnung aus den Volumen von Kopf, Händen, Füßen
    th = np.full(len(v), .03); op = np.ones(len(v))
    for (pv, pf, V, lo, pitch) in P:
        k = np.flatnonzero(cKDTree(pv).query(v, workers=-1)[0] < .006); th[k] = thickness(V, lo, pitch, v[k], n[k]); op[k] = openness(V, lo, pitch, v[k], n[k])
    A = adjacency(f, len(v))
    for _ in range(2): th = A @ th; op = .5 * op + .5 * (A @ op)
    head = dom == seg.index('Kopf'); face = head | (dom == seg.index('Hals')); at = np.zeros((len(v), 8))
    G = lambda x, r: np.exp(-(np.linalg.norm(v - np.asarray(x), axis=1) / r) ** 2)
    nip = np.max([ss(.0135, .0105, np.linalg.norm(v - pts[k], axis=1)) for k in ('Mamille rechts', 'Mamille links')], 0)
    at[:, 0] = np.where(face, lips(v), 0) + nip; at[:, 1] = np.where(face, ss(-.004, .004, scalp(v)), 0); at[:, 2] = np.where(face, np.maximum(brows(v), beard(v)), 0)
    # Nägel und Leisten: Endglied-Knochen geben Achse, die dünnste Weichteilseite zeigt nach dorsal
    palm = np.zeros(len(v)); red = np.zeros(len(v)); nails = 0
    for s, sn, en in ((1, 'rechts', 'right'), (-1, 'links', 'left')):
        i = seg.index('Hand ' + sn); pn = np.array(h['segments'][i]['secondAxis']); hd = dom == i; palm[hd] = ss(.05, .5, n[hd] @ pn); fo = dom == seg.index('Fuß ' + sn); palm[fo] = np.maximum(palm[fo], ss(-.35, -.75, n[fo][:, 1]))
        wr = J['Handgelenk ' + sn]
        fins = ('thumb', 'index finger', 'middle finger', 'ring finger', 'little finger', 'big toe', 'second toe', 'third toe', 'fourth toe', 'little toe'); tips = {x: ms[names.index(f'distal phalanx of {en} {x}')]['pos'] for x in fins}; own = np.argmin([cKDTree(tips[x]).query(v)[0] for x in fins], 0)
        for fi, fin in enumerate(fins):
            q = tips[fin]; toe = 'toe' in fin; cen = q.mean(0); ax = np.linalg.svd(q - cen)[2][0]; ref = J['Sprunggelenk ' + sn] if toe else wr; ax *= np.sign((cen - ref) @ ax); t = (q - cen) @ ax; L0, L1 = t.min(), t.max(); ln = L1 - L0
            k = np.flatnonzero((np.linalg.norm(v - cen, axis=1) < ln * 1.6) & (own == fi) & (fo if toe else hd)); r = v[k] - cen; al = r @ ax; rad = r - al[:, None] * ax; rl = np.linalg.norm(rad, axis=1); u = rad / (rl[:, None] + 1e-9)
            if toe: dors = np.array([0, 1., 0]) - ax * ax[1]; dors /= np.linalg.norm(dors)
            else:
                m_ = (al > L0 * .3) & (al < L1 * .8); best = None; e1 = np.cross(ax, [0, 1., 0]); e1 /= np.linalg.norm(e1); e2 = np.cross(ax, e1)
                for g in np.radians(np.arange(0, 360, 15)):
                    dd = e1 * np.cos(g) + e2 * np.sin(g); z = m_ & (u @ dd > .85)
                    if z.sum() > 3 and (best is None or rl[z].mean() < best[0]): best = (rl[z].mean(), dd)
                dors = best[1]
            tip = np.percentile(al[(u @ dors) > .3], 99); half = np.percentile(np.abs(rad @ np.cross(ax, dors)), 92); side = np.abs(rad @ np.cross(ax, dors)) / half; back = tip - (.55 if not toe else .5) * ln * (1.15 if fin in ('thumb', 'big toe') else 1.0)
            m_ = ss(.35, .6, n[k] @ dors) * ss(.80, .66, side) * ss(back - .0006, back + .0006, al) * ss(tip + .001, tip - .0004, al); at[k, 3] = np.maximum(at[k, 3], m_); nails += int((m_ > .5).sum() > 2)
            red[k] = np.maximum(red[k], .55 * ss(L0, L1, al))
        for jn, r, w in (('Ellbogen ' + sn, .03, .5), ('Knie ' + sn, .045, .4)): red = np.maximum(red, w * G(J[jn] + [0, 0, -.03 if 'Ell' in jn else .04], r))
    for x in ((.036, .688, .078), (-.036, .688, .078)): red = np.maximum(red, .75 * G(x, .021))
    red = np.maximum(red, .7 * G((0, .676, .112), .015)); red = np.maximum(red, np.where(EAR(v) & (np.abs(v[:, 0]) > .071), .65, 0)); red = np.maximum(red, .45 * palm)
    for _ in range(3): red = A @ red
    at[:, 4] = np.clip(th / .03, 0, 1); at[:, 5] = np.clip(op, 0, 1); at[:, 6] = np.clip(red, 0, 1); at[:, 7] = palm; log('Nägel', nails, 'von 20; Lippen', int((at[:, 0] > .5).sum()), 'Kopfhaut', int((at[:, 1] > .5).sum()), 'Ecken')
    e = h['meshes'][0]; e.update(vertexCount=len(v), indexCount=int(f.size), submeshes=sub, blendShapes=e['blendShapes'][:3] + list(lid), shortIndex=False, detail=True); h['version'] = 2
    if 'MakeHuman' not in h['attribution']: h['attribution'] += ' Ohrmuscheln: MakeHuman (CC0).'
    out = [dict(pos=v, idx=f.ravel(), short=False, bones=B, w0=w0, shapes=shapes[:3] + list(lid.values()), detail=np.round(np.clip(at, 0, 1) * 255).astype(np.uint8))]
    for m, i in zip(ms[1:], h['meshes'][1:]): out.append(dict(pos=m['pos'], idx=m['tri'].ravel(), short=i['shortIndex'], bones=m.get('bones'), w0=m.get('w0'), shapes=m['shapes'], detail=None))
    anatomy_io.save(a.out, h, out); log('geschrieben', a.out, round(os.path.getsize(a.out) / 1e6, 1), 'MB')


if __name__ == '__main__': main()

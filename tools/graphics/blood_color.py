#!/usr/bin/env python3
"""Blutfarbe aus gemessenen Größen statt nach Augenmaß — liefert die Zahlen für NsBlood.hlsl.

Schicht der Dicke X über Haut oder Matratze nach Kubelka–Munk, spektral 400–700 nm, dann nach linearem sRGB (CIE 1931, D65):
  µa  Extinktion von HbO2 und Hb (Prahl, omlc.org), 150 g Hb/L: µa = 2,303·ε·150/64500 cm⁻¹; K = 2 µa
  µs' 13 cm⁻¹ im ganzen sichtbaren Bereich (Saiko 2025); S = 3/4 µs'
  Grenzfläche zu Luft mit n = 1,39 (Saunderson: k2 = innere Reflexion eines diffusen Felds)
Ausgabe: je Farbkanal wirksames K (oxygeniert, desoxygeniert) und S, angepasst an die spektrale Rechnung von 5 µm bis 5 mm."""
import numpy as np
from scipy.optimize import least_squares
T = np.array([[400, 266232, 223296], [410, 466840, 303956], [420, 480360, 407560], [430, 246072, 528600], [440, 102580, 413280], [450, 62816, 103292], [460, 44480, 23388.8], [470, 33209.2, 16156.4], [480, 26629.2, 14550], [490, 23684.4, 16684],
              [500, 20932.8, 20862], [510, 20035.2, 25773.6], [520, 24202.4, 31589.6], [530, 39956.8, 39036.4], [540, 53236, 46592], [550, 43016, 53412], [560, 32613.2, 53788], [570, 44496, 45072], [576, 55540, 40092], [580, 50104, 37020],
              [590, 14400.8, 28324.4], [600, 3200, 14677.2], [610, 1506, 9443.6], [620, 942, 6509.6], [630, 610, 5148.8], [640, 442, 4345.2], [650, 368, 3750.12], [660, 319.6, 3226.56], [680, 277.6, 2407.92], [700, 290, 1794.28]])
L = np.arange(400, 701, 2.0); eo, ed = np.exp(np.interp(L, T[:, 0], np.log(T[:, 1]))), np.exp(np.interp(L, T[:, 0], np.log(T[:, 2])))
G = lambda m, a, b: np.exp(-.5 * ((L - m) * np.where(L < m, a, b)) ** 2)                      # CMF nach Wyman 2013
X_ = 1.056 * G(599.8, .0264, .0323) + .362 * G(442, .0624, .0374) - .065 * G(501.1, .0490, .0382); Y_ = .821 * G(568.8, .0213, .0247) + .286 * G(530.9, .0613, .0322); Z_ = 1.217 * G(437, .0845, .0278) + .681 * G(459, .0385, .0725)
D65 = np.interp(L, [400, 420, 440, 460, 480, 500, 520, 540, 560, 580, 600, 620, 640, 660, 680, 700], [82.8, 93.4, 104.9, 117.8, 115.9, 109.4, 104.8, 104.4, 100, 95.8, 90.0, 87.7, 83.7, 80.2, 78.3, 71.6])
M = np.array([[3.2406, -1.5372, -.4986], [-.9689, 1.8758, .0415], [.0557, -.2040, 1.0570]])
def rgb(R): w = np.array([(R * D65 * c).sum() for c in (X_, Y_, Z_)]) / (D65 * Y_).sum(); n = np.array([(D65 * c).sum() for c in (X_, Y_, Z_)]) / (D65 * Y_).sum(); return M @ (w / n * [.9505, 1, 1.089])
def km(K, S, x, Rg): a = 1 + K / S; b = np.sqrt(a * a - 1); t = np.tanh(b * S * x); r0 = t / (a * t + b); tr = b / ((a * t + b) * np.cosh(np.minimum(b * S * x, 300))); return r0 + tr * tr * Rg / (1 - r0 * Rg)
K2 = .55                                                                                     # innere Reflexion diffus, n = 1,39
sau = lambda R: (1 - K2) * R / (1 - K2 * R)
mu = lambda so2, hb=150: 2.303 * (so2 * eo + (1 - so2) * ed) * hb / 64500 / 10                # mm⁻¹
S0 = .75 * 1.3
def layer(so2, x, Rg, hb=150): return rgb(sau(km(2 * mu(so2, hb), S0, x, np.full(len(L), Rg))))
xs = np.array([.005, .01, .02, .04, .08, .15, .3, .6, 1.2, 2.5, 5])
srgb = lambda c: np.round(255 * np.where(np.clip(c, 0, 1) <= .0031308, 12.92 * np.clip(c, 0, 1), 1.055 * np.clip(c, 1e-9, 1) ** (1 / 2.4) - .055)).astype(int)
if __name__ == '__main__':
    for so2, n in ((.98, 'arteriell'), (.65, 'venös'), (.0, 'desoxygeniert')):
        print(n, 'über Rg 0,6:', '  '.join(f'{x * 1000:.0f}µm {tuple(int(q) for q in srgb(layer(so2, x, .6)))}' for x in (.01, .04, .15, .6, 3)))
    fit = []
    for c in range(3):
        def err(p):
            Ko, Kd, S = np.exp(p); e = []
            for so2 in (1., .65, .3, 0.):
                for Rg in (.05, .6):
                    e += [np.log((sau(km(so2 * Ko + (1 - so2) * Kd, S, x, Rg)) + .004) / (max(0, layer(so2, x, Rg)[c]) + .004)) for x in xs]
            return e
        r = least_squares(err, np.log([[.6, 10, 1], [40, 45, 1], [60, 60, 1]][c])); fit.append(np.exp(r.x)); print('RGB'[c], 'K_oxy %.2f  K_desoxy %.2f  S %.3f /mm, Abweichung (log) %.2f' % (*np.exp(r.x), np.sqrt(np.mean(np.square(r.fun)))))
    f = np.array(fit)
    for so2 in (.98, .65): print('Shader', so2, '  '.join(f'{x * 1000:.0f}µm {tuple(int(q) for q in srgb(np.array([sau(km(so2 * a + (1 - so2) * b, s, x, .6)) for a, b, s in f])))}' for x in (.01, .04, .15, .6, 3)))

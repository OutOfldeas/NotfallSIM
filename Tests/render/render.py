#!/usr/bin/env python3
"""Bilder aus dem echten Projektcode ohne Unity: Die Offline-Bühne (Buehne.cs) führt Simulation, Patient und Verletzungszeichen
aus, dieses Skript übersetzt die Projekt-Shader und URP/Lit mit der URP-Bibliothek des Projekts und rendert die Szene mit Vulkan
auf der CPU (lavapipe): Schatten der OP-Leuchte, Reflexionsprobe, SSAO, Tonemapping wie in TraumaRoomSetup.

Aufruf:  python3 Tests/render/render.py aus=bild.png szenario=motorrad_beckenfraktur zeit=60 kamera=x,y,z ziel=x,y,z fov=35 groesse=1200x800
Ziel/Kamera: Weltkoordinaten, oder ziel=@Name (Mitte eines Netzes, dessen Name so beginnt) und kamera=+dx,dy,dz (vom Ziel aus).
Weitere Angaben gehen an die Bühne (verletzungen=id:schwere,…  massnahmen=id@sekunde,…  ohne=Name,…).
Grenzen: keine Physik, kein UI, keine Partikel; Licht und Material wie in Unity, Kantenglättung durch Überabtastung statt SMAA."""
import glob, json, os, subprocess, sys, struct
import numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); REPO = os.path.abspath(os.path.join(HERE, '..', '..'))
sys.path.insert(0, HERE)
import shaderlab as sl

WORK = os.environ.get('NOTFALLSIM_RENDER', '/tmp/nsim_render')
URP = os.path.join(sl.GRAPHICS, 'Packages', 'com.unity.render-pipelines.universal')
GLOBAL_KW = ['_MAIN_LIGHT_SHADOWS', '_ADDITIONAL_LIGHTS', '_ADDITIONAL_LIGHT_SHADOWS', '_SHADOWS_SOFT', '_SHADOWS_SOFT_HIGH', '_SCREEN_SPACE_OCCLUSION',
             '_REFLECTION_PROBE_BOX_PROJECTION']


# ---------------------------------------------------------------- Bauen

def newer(out, srcs):
    return os.path.exists(out) and all(os.path.getmtime(out) >= os.path.getmtime(s) for s in srcs)


def build_stage():
    S = os.path.join(REPO, 'Assets/NotfallSIM/Scripts')
    crash = 'Biomechanics InjuryRisk OrganMechanics MuscleTone ImpactModel TrafficSim VehicleShape VehicleVisual MotorcycleSim FractureSpecs SoftBody JointStops JointRange SoftImpact MeshPick Ligaments SegmentInertia ThoraxModel CrashPhysics InteriorLook BeltVisual'.split()
    src = [os.path.join(HERE, f) for f in ('MiniUnity.cs', 'Buehne.cs', 'Unfall.cs')] + sorted(glob.glob(S + '/Core/*.cs') + glob.glob(S + '/Data/*.cs') + glob.glob(S + '/Anatomy/*.cs'))
    src += [S + '/' + f for f in ('Engines/MockPhysiologyEngine.cs', 'Simulation/SimulationManager.cs', 'Simulation/SessionSetup.cs', 'Interaction/BodyRegion.cs', 'Rooms/TraumaRoom.cs', 'Rooms/Stretcher.cs')]
    src += sorted(f for f in glob.glob(S + '/Rooms/*.cs') if os.path.basename(f) not in ('TraumaRoomSetup.cs', 'TraumaRoom.cs', 'Stretcher.cs'))
    src += [f'{S}/Crash/{c}.cs' for c in crash if os.path.exists(f'{S}/Crash/{c}.cs')]
    out = os.path.join(WORK, 'buehne.exe')
    if not newer(out, src):
        r = subprocess.run(['mcs', '-nologo', '-langversion:7.2', '-optimize+', '-nowarn:0168,0219,0414,0649,0169,0162,0108,0660,0661,0067', '-r:System.Runtime.Serialization.dll', '-r:System.Core.dll', '-out:' + out] + src, capture_output=True, text=True)
        if r.returncode: print('\n'.join(l for l in (r.stdout + r.stderr).splitlines() if 'error' in l)[:4000]); sys.exit(1)
    return out


def build_vk():
    out = os.path.join(WORK, 'vkrender'); src = os.path.join(HERE, 'vkrender.cpp')
    hdr = os.path.join(sl.TOOLS, 'dl', 'vkh')
    if not os.path.isdir(hdr):
        os.makedirs(os.path.dirname(hdr), exist_ok=True)
        subprocess.check_call(['git', 'clone', '-q', '--depth', '1', 'https://github.com/KhronosGroup/Vulkan-Headers.git', hdr])
    if not newer(out, [src]):
        subprocess.check_call(['g++', '-O2', '-std=c++17', '-I', os.path.join(hdr, 'include'), src, '-o', out, '-l:libvulkan.so.1'])
    return out


# ---------------------------------------------------------------- Mathematik (wie Unity: Zeilen × Spaltenvektor)

def norm(v): v = np.asarray(v, float); return v / np.linalg.norm(v)


def look(eye, fwd, up=(0, 1, 0)):
    f = norm(fwd); r = np.cross(up, f)
    if np.linalg.norm(r) < 1e-6: r = np.cross((0, 0, 1), f)
    r = norm(r); u = np.cross(f, r)
    v = np.eye(4); v[0, :3] = r; v[1, :3] = u; v[2, :3] = -f
    v[:3, 3] = -v[:3, :3] @ np.asarray(eye, float)
    return v


def persp(fov, aspect, n, f):
    t = 1 / np.tan(np.radians(fov) / 2); p = np.zeros((4, 4))
    p[0, 0] = t / aspect; p[1, 1] = t; p[2, 2] = n / (f - n); p[2, 3] = n * f / (f - n); p[3, 2] = -1
    return p


def ortho(h, n, f):
    p = np.eye(4); p[0, 0] = p[1, 1] = 1 / h; p[2, 2] = 1 / (f - n); p[2, 3] = f / (f - n); return p


TEXSCALE = np.array([[.5, 0, 0, .5], [0, -.5, 0, .5], [0, 0, 1, 0], [0, 0, 0, 1]])


def lin(c): c = np.asarray(c, float); return np.where(c <= 0.04045, c / 12.92, ((np.maximum(c, 0) + 0.055) / 1.055) ** 2.4)


def trilight_sh(sky, eq, ground):
    """Umgebungslicht „Trilight“ als SH (unity_SHA*/SHB*/SHC), Projektion per Abtastung der Kugel."""
    n = 4000; i = np.arange(n) + .5; ph = np.arccos(1 - 2 * i / n); th = np.pi * (1 + 5 ** .5) * i
    d = np.stack([np.cos(th) * np.sin(ph), np.cos(ph), np.sin(th) * np.sin(ph)], 1); y = d[:, 1:2]
    col = np.where(y > 0, eq + (sky - eq) * y, eq + (ground - eq) * -y)
    x, yy, z = d.T
    B = np.stack([0.282095 * np.ones(n), 0.488603 * yy, 0.488603 * z, 0.488603 * x, 1.092548 * x * yy, 1.092548 * yy * z, 0.315392 * (3 * z * z - 1), 1.092548 * x * z, 0.546274 * (x * x - yy * yy)])
    c = B @ col * 4 * np.pi / n                      # 9×3
    A = [np.pi, 2 * np.pi / 3, np.pi / 4]; c = c * np.array([A[0]] + [A[1]] * 3 + [A[2]] * 5)[:, None] / np.pi
    out = {}
    for k, s in enumerate('rgb'):
        q = c[:, k]
        out['unity_SHA' + s] = [0.488603 * q[3], 0.488603 * q[1], 0.488603 * q[2], 0.282095 * q[0] - 0.315392 * q[6]]
        out['unity_SHB' + s] = [1.092548 * q[4], 1.092548 * q[5], 3 * 0.315392 * q[6], 1.092548 * q[7]]
    out['unity_SHC'] = list(0.546274 * c[8]) + [1]
    return out


# ---------------------------------------------------------------- Befehlsliste

UTIL = r'''
struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
V fsv(uint i : SV_VertexID) { V o; o.uv = float2((i << 1) & 2, i & 2); o.p = float4(o.uv * float2(2, -2) + float2(-1, 1), 0.5, 1); return o; }
cbuffer P { float4x4 Proj; float4x4 InvProj; float4x4 View; float4 Size; float4 Par; float4 F, U, R; };
Texture2D<float> Depth; Texture2D Nrm; Texture2D<float> AO; TextureCube Env; SamplerState sPoint; SamplerState sLin;
float3 VP(float2 uv) { float d = Depth.SampleLevel(sPoint, uv, 0); float4 v = mul(InvProj, float4(uv * float2(2, -2) + float2(-1, 1), d, 1)); return v.xyz / v.w; }
float Sq(float x) { return x * x; }
float ign(float2 p) { return frac(52.9829189 * frac(dot(p, float2(0.06711056, 0.00583715)))); }
// Umgebungsverdeckung: Halbkugel-Abtastung mit Radius und Stärke des SSAO-Renderer-Features (PC_Renderer)
float ssao(V i) : SV_Target
{
    if (Depth.SampleLevel(sPoint, i.uv, 0) <= 0) return 1;
    float3 p = VP(i.uv), n = normalize(mul((float3x3)View, Nrm.SampleLevel(sPoint, i.uv, 0).xyz));
    // Formel aus SSAO.hlsl (Blue-Noise-Modus): v·lerp(0,1; 1; t²)·Radius, nur Treffer innerhalb des Radius, Kontrast 0,6 — mit mehr Abtastungen statt Rauschen
    float a = ign(i.p.xy), occ = 0; const int N = 32;
    [loop] for (int k = 0; k < N; k++)
    {
        float t = (k + .5) / N, z = 1 - 2 * frac((k + a) * 0.61803), r = sqrt(max(0, 1 - z * z)), ph = (k * 0.7548 + a) * 6.2831853; float3 d = float3(r * cos(ph), r * sin(ph), z);
        if (dot(d, n) < 0) d = -d; float3 s = p + d * Par.x * lerp(0.1, 1, t * t);
        float4 c = mul(Proj, float4(s, 1)); float2 u = saturate(c.xy / c.w * float2(.5, -.5) + .5); if (Depth.SampleLevel(sPoint, u, 0) <= 0) continue;
        float3 q = VP(u); if (abs(q.z - s.z) >= Par.x) continue; float3 v = q - p; occ += max(0, dot(v, n) - 0.004 * -p.z) / (dot(v, v) + 1e-4);
    }
    return 1 - pow(saturate(occ * Par.x * Par.y * Sq(1 + p.z / 100) / N), 0.6);
}
float blur(V i) : SV_Target
{
    float d0 = VP(i.uv).z, s = 0, w = 0; float3 n0 = Nrm.SampleLevel(sPoint, i.uv, 0).xyz;
    [loop] for (int y = -3; y <= 3; y++) [loop] for (int x = -3; x <= 3; x++) { float2 u = i.uv + float2(x, y) * Size.zw; float g = exp(-abs(VP(u).z - d0) * 120) * saturate(dot(n0, Nrm.SampleLevel(sPoint, u, 0).xyz)); s += AO.SampleLevel(sPoint, u, 0) * g; w += g; }
    return w > 0 ? s / w : 1;
}
// Faltung der Reflexionsprobe je Mip (GGX)
float4 conv(V i) : SV_Target
{
    float2 c = i.uv * 2 - 1; float3 N = normalize(F.xyz + R.xyz * c.x - U.xyz * c.y); float a = max(Par.x * Par.x, 1e-3); float4 s = 0; float3 T = normalize(cross(abs(N.y) < .9 ? float3(0, 1, 0) : float3(1, 0, 0), N)), B = cross(N, T);
    const int K = 256; [loop] for (int k = 0; k < K; k++) { float u = (k + .5) / K, v = frac(k * 0.61803399); float ct = sqrt((1 - u) / (1 + (a * a - 1) * u)), st = sqrt(1 - ct * ct), ph = 6.2831853 * v; float3 H = T * st * cos(ph) + B * st * sin(ph) + N * ct; float3 L = reflect(-N, H); float nl = dot(N, L); if (nl > 0) { s += float4(min(Env.SampleLevel(sLin, L, Par.y).rgb, 30), 1) * nl; } }
    return float4(s.rgb / max(s.a * 1.0, 1e-4) , 1);
}
'''


class Renderer:
    def __init__(self, scene_dir, w, h, ss):
        self.dir = scene_dir; self.sc = json.load(open(os.path.join(scene_dir, 'scene.json'))); self.W, self.H, self.ss = w * ss, h * ss, ss
        self.cmd = [f'blob {scene_dir}/data.bin']; self.ubo = bytearray(); self.nb = 1; self.ni = 0; self.shid = {}; self.pipes = {}; self.shaders = {}; self.spv = {}; self.warn = set(); self.attr = {}
        self.draws_fix = []
        self.cmd += ['buffer 0 -1 0 1048576', 'sampler 0 lin clamp 0', 'sampler 1 pt clamp 0', 'sampler 2 tri repeat 0', 'sampler 3 lin clamp 1', 'sampler 4 pt repeat 0', 'sampler 5 lin repeat 0']
        self.extra = open(os.path.join(scene_dir, 'extra.bin'), 'wb'); self.epos = 0; self.cmd.append(f'blob {scene_dir}/extra.bin')
        self.tex = {'white': self.image2d(np.full((4, 4, 4), 255, np.uint8)), 'black': self.image2d(np.zeros((4, 4, 4), np.uint8)), 'bump': self.image2d(np.tile(np.array([128, 128, 255, 255], np.uint8), (4, 4, 1))), 'gray': self.image2d(np.full((4, 4, 4), 128, np.uint8))}
        for k, t in enumerate(self.sc['textures']):
            i = self.new_image(t['w'], t['h'], 1, int(np.log2(max(t['w'], t['h']))) + 1, 'srgba8' if t['srgb'] else 'rgba8', 's')
            self.cmd += [f'upload {i} 0 0 0 {t["pos"]}', f'genmips {i}']; self.tex[k] = i
        self.meshbuf = {}

    # ---- Ressourcen
    def new_image(self, w, h, l, m, f, fl): i = self.ni; self.ni += 1; self.cmd.append(f'image {i} {w} {h} {l} {m} {f} {fl}'); return i

    def put(self, b): p = self.epos; self.extra.write(b); self.epos += len(b); return p

    def image2d(self, a, srgb=False):
        i = self.new_image(a.shape[1], a.shape[0], 1, 1, 'srgba8' if srgb else 'rgba8', 's'); self.cmd.append(f'upload {i} 0 0 1 {self.put(a.tobytes())}'); return i

    def mesh(self, k):
        if k in self.meshbuf: return self.meshbuf[k]
        m = self.sc['meshes'][k]; n = m['n']; r = {}
        for a, s, sem in (('pos', 12, 'POSITION'), ('nrm', 12, 'NORMAL'), ('tan', 16, 'TANGENT'), ('col', 16, 'COLOR'), ('uv0', 16, 'TEXCOORD0'), ('uv1', 16, 'TEXCOORD1'), ('uv2', 16, 'TEXCOORD2'), ('uv3', 16, 'TEXCOORD3'), ('uv4', 16, 'TEXCOORD4'), ('uv5', 16, 'TEXCOORD5'), ('uv6', 16, 'TEXCOORD6')):
            if a in m: b = self.nb; self.nb += 1; self.cmd.append(f'buffer {b} 0 {m[a]} {n * s}'); r[sem] = (b, s)
        r['sub'] = []
        for p, c in m['sub']: b = self.nb; self.nb += 1; self.cmd.append(f'buffer {b} 0 {p} {max(4, c * 4)}'); r['sub'].append((b, c))
        self.meshbuf[k] = r; return r

    # ---- Shader
    def shader(self, path):
        if path not in self.shaders: self.shaders[path] = sl.ShaderFile(path)
        return self.shaders[path]

    def module(self, data, tag):
        if tag in self.shid: return self.shid[tag]
        i = len(self.shid); p = os.path.join(self.dir, f'sh{i}.spv'); open(p, 'wb').write(data); self.cmd.append(f'shader {i} {p}'); self.shid[tag] = i; return i

    def program(self, sh, p, kws):
        key = (sh.path, p.name, tuple(kws))
        if key in self.spv: return self.spv[key]
        v, f, avail = sl.pragmas(p.hlsl, sh.dir); av = {x for o in avail for x in o}; use = [k for k in kws if k in av]
        if '_SHADOWS_SOFT_HIGH' in use and '_SHADOWS_SOFT' in use: use.remove('_SHADOWS_SOFT')
        res = []
        for st, e in (('vertex', v), ('fragment', f)):
            b, msg = sl.compile_stage(sh, p, st, e, use)
            if b is None: print(f'{sh.name}/{p.name} {st}:\n{msg[:1500]}'); sys.exit(1)
            sp = sl.Spirv(b); res += [self.module(sp.with_set(0 if st == 'vertex' else 1), (key, st)), e, sp]
        self.spv[key] = res; return res

    def pipeline(self, prog, attrs, cf, df, state):
        key = (prog[0], prog[3], tuple(attrs), cf, df, tuple(state))
        if key in self.pipes: return self.pipes[key]
        i = len(self.pipes); vs, ve, vsp, ps, pe, psp = prog
        b = []
        for sp in (vsp, psp):
            l = [(x[0], 'b' if x[2] < 0 else 'u') for x in sp.buffers.values()] + [(x[0], 't') for x in sp.textures.values()] + [(x, 's') for x in sp.samplers.values()]
            b.append(f'{len(l)} ' + ' '.join(f'{x} {t}' for x, t in l))
        self.cmd.append(f'pipeline {i} {vs} {ve} {ps} {pe} {len(attrs)} ' + ' '.join(f'{l} {n} {s}' for l, n, s in attrs) + f' {cf} {df} ' + ' '.join(str(x) for x in state) + ' ' + ' '.join(b))
        self.pipes[key] = i; return i

    # ---- Uniforms
    def ubuf(self, sp, name, env, who):
        bind, mem, size = sp.buffers[name]; b = bytearray(max(16, size))
        for m, (off, sz, cnt, stride) in mem.items():
            if '.' in m or '[' in m: continue
            v = next((e[m] for e in env if m in e), None)
            if v is None:
                self.warn.add(m); continue
            a = np.asarray(v, np.float32)
            if a.shape == (4, 4): d = a.T.tobytes()
            elif a.ndim == 3: d = np.transpose(a, (0, 2, 1)).tobytes()
            else: d = a.tobytes()
            b[off:off + min(sz, len(d))] = d[:sz]
        while len(self.ubo) % 256: self.ubo.append(0)
        o = len(self.ubo); self.ubo += b; return o, len(b)

    def draw(self, prog, mesh, sub, env, texenv, cf, df, state, who):
        vs, ve, vsp, ps, pe, psp = prog; at = []; vb = []
        for sem, (loc, n) in sorted(vsp.inputs.items(), key=lambda x: x[1][0]):
            s = {'TEXCOORD': 'TEXCOORD0', 'COLOR0': 'COLOR', 'POSITION0': 'POSITION', 'NORMAL0': 'NORMAL'}.get(sem, sem)
            if mesh and s in mesh: b, st = mesh[s]; at.append((loc, min(n, st // 4), st)); vb.append((b, 0))
            else: at.append((loc, n, 0)); vb.append((0, 0)); self.warn.add(f'{who}: Eingang {sem} fehlt') if sem.startswith('TEXCOORD') and 'Lit' not in who else None
        p = self.pipeline(prog, at, cf, df, state); d = []
        for k, sp in ((0, vsp), (1, psp)):
            for nme, x in sp.buffers.items(): o, z = self.ubuf(sp, nme, env, who); d.append(f'{k} {x[0]} u -7 {o} {z}')
            for nme, x in sp.textures.items(): d.append(f'{k} {x[0]} t {self.texture(nme, texenv, x, who)}')
            for nme, x in sp.samplers.items():
                l = nme.lower(); sid = 3 if 'compare' in l or 'shadow' in l else 4 if 'pointrepeat' in l else 1 if 'point' in l else 5 if 'linearrepeat' in l else 0 if 'clamp' in l or 'speccube' in l or 'bluenoise' in l or l == 'slin' else 2
                d.append(f'{k} {x} s {sid}')
        ib, cnt = mesh['sub'][sub] if mesh else (-1, 3)
        self.cmd.append(f'draw {p} {ib} 0 {cnt} {len(vb)} ' + ' '.join(f'{b} {o}' for b, o in vb) + f' {len(d)} ' + ' '.join(d))

    def texture(self, n, env, info, who):
        for e in env:
            if n in e:
                v = e[n]
                if isinstance(v, dict): v = v['tex']
                return self.tex[v] if v in self.tex else v
        dim = info[1]
        if dim == 3: return self.blackcube
        self.warn.add(f'{who}: Textur {n}'); return self.tex['white']

    def run(self, out_names):
        self.extra.close(); u = os.path.join(self.dir, 'ubo.bin'); open(u, 'wb').write(self.ubo)
        head = [f'blob {u}', f'buffer 999999 2 0 {len(self.ubo)}']
        # Reihenfolge der Blobs: 0 Szene, 1 Zusatz, 2 Uniforms
        cmds = [c for c in self.cmd]; blobs = [c for c in cmds if c.startswith('blob')]; rest = [c for c in cmds if not c.startswith('blob')]
        res = [c for c in rest if c.split()[0] in ('buffer', 'image', 'upload', 'genmips', 'sampler', 'shader')]; other = [c for c in rest if c.split()[0] not in ('buffer', 'image', 'upload', 'genmips', 'sampler', 'shader')]
        pip = [c for c in other if c.startswith('pipeline')]; other = [c.replace(' u -7 ', ' u 999999 ') for c in other if not c.startswith('pipeline')]
        f = os.path.join(self.dir, 'cmd.txt'); open(f, 'w').write('\n'.join(blobs + head + res + pip + other) + '\n')
        env = dict(os.environ, VK_ICD_FILENAMES='/opt/lavapipe/lvp_icd.json', GALLIVM_PERF='no_aos_sampling'); env.pop('VK_DRIVER_FILES', None)
        r = subprocess.run([build_vk(), f], env=env, capture_output=True, text=True)
        if r.returncode: print('Renderer:', r.returncode, r.stderr[-1500:]); sys.exit(1)


def state_of(p, props, color=True):
    """Renderzustand eines Passes (mit [_Eigenschaft]-Verweisen) → Angaben für den Ausführer."""
    BL = ['Zero', 'One', 'DstColor', 'SrcColor', 'OneMinusDstColor', 'SrcAlpha', 'OneMinusSrcColor', 'DstAlpha', 'OneMinusDstAlpha', 'SrcAlphaSaturate', 'OneMinusSrcAlpha']
    def val(s, tab=None):
        s = s.strip()
        if s.startswith('['): v = props.get(s[1:-1], 0); v = int(v if not isinstance(v, list) else v[0]); return tab[v] if tab else v
        return s
    st = p.state; b = st.get('Blend', 'Off').replace('][', '] ['); bl = ['0']
    if b != 'Off':
        q = [x for x in b.replace(',', ' ').split() if x]; q = [val(x, BL) for x in q]
        if len(q) == 2: q = q + q
        if q[:2] != ['One', 'Zero']: bl = q
    cull = {0: 'Off', 1: 'Front', 2: 'Back'}.get(val(st.get('Cull', 'Back')), None) if st.get('Cull', '').startswith('[') else st.get('Cull', 'Back')
    zw = val(st.get('ZWrite', 'On')); zw = 1 if zw in ('On', 1) else 0
    zt = st.get('ZTest', 'LEqual'); zt = 'Always' if zt == 'Always' else 'LEqual'
    off = [float(x) for x in st.get('Offset', '0,0').replace(',', ' ').split()]
    # Offset -1,-1 zieht nach vorn; bei umgekehrter Tiefe ist vorn größer
    return bl + [zt, zw, 'all' if color else '0', -off[1] * 40, -off[0]] if False else [cull] + bl + [zt, zw, 'all' if color else '0', -off[1] * 2.0, -off[0]]


def render(scene_dir, out, eye, target, fov, w, h, ss=2, probe=True, post=True, exposure=0.15, ambient_scale=1.0, near=0.05, hdr_out=None, lights_override=None):
    R = Renderer(scene_dir, w, h, ss); sc = R.sc; W, H = R.W, R.H
    eye = np.asarray(eye, float); target = np.asarray(target, float)
    R.blackcube = R.new_image(4, 4, 6, 1, 'rgba8', 'sc')
    z = R.put(bytes(4 * 4 * 4))
    for k in range(6): R.cmd.append(f'upload {R.blackcube} 0 {k} 1 {z}')
    far = 60.0

    # ---- Lichter
    L = [l for l in sc['lights']]
    main = next((l for l in L if l['type'] == 'Directional'), None); add = [l for l in L if l['type'] != 'Directional'][:32]
    # wie Unity: Lichter mit Schatten zuerst (Slice 0 für die OP-Leuchte)
    G = {}; A = lambda: np.zeros((32, 4), np.float32); LP, LC, LA, LS, SP = A(), A(), A(), A(), A(); LW = np.tile(np.eye(4, dtype=np.float32), (32, 1, 1)); SP[:, 3] = -1
    shadowed = []
    for i, l in enumerate(add):
        LP[i] = l['pos'] + [1]; c = np.array(l['color']) * l['intensity']; LC[i, :3] = c
        r2 = l['range'] ** 2; LA[i, 0] = 1 / max(1e-4, r2); LA[i, 1] = -r2 / (0.64 * r2 - r2); LA[i, 2:] = 0, 1; LS[i] = 0, 0, 1, 0
        if l['type'] == 'Spot':
            co, ci = np.cos(np.radians(l['spot'] / 2)), np.cos(np.radians(l['inner'] / 2)); iv = 1 / max(0.001, ci - co); LA[i, 2:] = iv, -co * iv; LS[i] = list(-np.array(l['dir'])) + [0]
            if l['shadows']: shadowed.append((i, l))
    shadowed = shadowed[:4]
    SM = 4096; tile = SM if len(shadowed) <= 1 else SM // 2
    sm_add = R.new_image(SM, SM, 1, 1, 'd32', 's'); sm_main = R.new_image(4096, 4096, 1, 1, 'd32', 's')
    sl_views = []
    for k, (i, l) in enumerate(shadowed):
        v = look(l['pos'], l['dir'], (0, 0, 1)); p = persp(l['spot'], 1, 0.2, l['range']); x, y = (k % 2) * tile, (k // 2) * tile
        ts = np.eye(4); ts[0, 0] = ts[1, 1] = tile / SM; ts[0, 3] = x / SM; ts[1, 3] = y / SM
        LW[k] = ts @ TEXSCALE @ p @ v; SP[i] = l['strength'], 3 if l['shadows'] == 2 else 0, 0, k; sl_views.append((l, v, p, x, y))
    md = np.array(main['dir']) if main else np.array([0, -1, 0]); mv = look(-md * 8, md, (0, 0, 1)); mp = ortho(6, 0.1, 20)
    G.update({
        '_MainLightPosition': list(-md) + [0], '_MainLightColor': list(np.array(main['color']) * main['intensity']) + [1] if main else [0, 0, 0, 0], '_MainLightOcclusionProbes': [0] * 4, '_MainLightLayerMask': struct.unpack('f', struct.pack('I', 1))[0],
        '_AdditionalLightsCount': [len(add), 0, 0, 0], '_AdditionalLightsPosition': LP, '_AdditionalLightsColor': LC, '_AdditionalLightsAttenuation': LA, '_AdditionalLightsSpotDir': LS, '_AdditionalLightsOcclusionProbes': A(), '_AdditionalLightsLayerMasks': np.zeros(32, np.float32),
        '_AdditionalShadowParams': SP, '_AdditionalLightsWorldToShadow': LW, '_AdditionalShadowFadeParams': [0, 0, 0, 0], '_AdditionalShadowmapSize': [1 / SM, 1 / SM, SM, SM],
        '_AdditionalShadowOffset0': [-.5 / SM, -.5 / SM, .5 / SM, -.5 / SM], '_AdditionalShadowOffset1': [-.5 / SM, .5 / SM, .5 / SM, .5 / SM],
        '_MainLightWorldToShadow': np.tile((TEXSCALE @ mp @ mv).astype(np.float32), (5, 1, 1)), '_MainLightShadowParams': [1, 3, 0, 0], '_MainLightShadowmapSize': [1 / 4096, 1 / 4096, 4096, 4096], '_MainLightShadowOffset0': [-.5 / 4096, -.5 / 4096, .5 / 4096, -.5 / 4096], '_MainLightShadowOffset1': [-.5 / 4096, .5 / 4096, .5 / 4096, .5 / 4096],
        '_CascadeShadowSplitSpheres0': [0, 0, 0, 1e6], '_CascadeShadowSplitSpheres1': [0] * 4, '_CascadeShadowSplitSpheres2': [0] * 4, '_CascadeShadowSplitSpheres3': [0] * 4, '_CascadeShadowSplitSphereRadii': [1e12, 0, 0, 0],
        '_AmbientOcclusionParam': [1, 0, 0, 0.25], 'unity_FogParams': [0, 0, 0, 1], 'unity_FogColor': [0, 0, 0, 0], '_GlobalMipBias': [0, 1], '_Time': [0.05, 1, 2, 3], '_GlossyEnvironmentColor': [0.2, 0.2, 0.2, 1], '_SubtractiveShadowColor': [0, 0, 0, 0],
        'unity_OrthoParams': [0, 0, 0, 0], '_ScaleBiasRt': [-1, 1, -1, 1], '_AlphaToMaskAvailable': 0, '_RenderingLayerMaxInt': 255, '_RenderingLayerRcpMaxInt': 1 / 255, '_DitheringTexture_TexelSize': [.25, .25, 4, 4]})
    for k, v in sc['globals'].items(): G[k] = v
    amb = [np.array(a) * ambient_scale for a in sc['ambient']]; sh = trilight_sh(*amb)
    PD = {'unity_LODFade': [1, 0, 0, 0], 'unity_WorldTransformParams': [0, 0, 0, 1], 'unity_RenderingLayer': [struct.unpack('f', struct.pack('I', 1))[0], 0, 0, 0], 'unity_LightData': [0, min(8, len(add)), 1, 0], 'unity_ProbesOcclusion': [1] * 4,
          'unity_PackedLightIndices': np.frombuffer(np.array([0 | 1 << 16, 2 | 3 << 16, 4 | 5 << 16, 6 | 7 << 16], np.uint32).tobytes(), np.float32),
          'unity_SpecCube0_HDR': [1, 1, 0, 0], 'unity_SpecCube1_HDR': [1, 1, 0, 0], 'unity_SpecCube0_BoxMax': [4, 2.95, 4, 0], 'unity_SpecCube0_BoxMin': [-4, -0.55, -4, 0], 'unity_SpecCube0_ProbePosition': [0, 1.2, 0, 1], 'unity_SpecCube0_Rotation': [0, 0, 0, 1],
          'unity_SpecCube1_BoxMax': [0] * 4, 'unity_SpecCube1_BoxMin': [0] * 4, 'unity_SpecCube1_ProbePosition': [0] * 4, 'unity_SpecCube1_Rotation': [0, 0, 0, 1], 'unity_LightmapST': [1, 1, 0, 0], 'unity_DynamicLightmapST': [1, 1, 0, 0], 'unity_RendererBounds_Min': [-9] * 4, 'unity_RendererBounds_Max': [9] * 4, 'unity_MotionVectorsParams': [0] * 4, 'unity_SpriteColor': [1] * 4, 'unity_SpriteProps': [1, 1, 0, 0], **sh}

    def cam(eye, v, p, w, h, n, f):
        vp = p @ v; iv = np.linalg.inv(v)
        return {'unity_MatrixVP': vp, 'unity_MatrixV': v, 'unity_MatrixInvV': iv, 'glstate_matrix_projection': p, 'unity_MatrixInvP': np.linalg.inv(p), 'unity_MatrixInvVP': np.linalg.inv(vp), 'unity_CameraToWorld': iv, 'unity_CameraProjection': p, 'unity_CameraInvProjection': np.linalg.inv(p), 'unity_WorldToCamera': v,
                '_WorldSpaceCameraPos': list(eye), '_ScreenParams': [w, h, 1 + 1 / w, 1 + 1 / h], '_ScaledScreenParams': [w, h, 1 + 1 / w, 1 + 1 / h], '_ProjectionParams': [1, n, f, 1 / f], '_ZBufferParams': [-1 + f / n, 1, (-1 + f / n) / f, 1 / f], '_NonJitteredViewProjMatrix': vp, '_PrevViewProjMatrix': vp, '_ViewProjMatrix': vp, '_ViewMatrix': v}

    mats = []
    for m in sc['materials']:
        shf = R.shader(m['path']); pr = {}
        raw = open(m['path'], encoding='utf-8-sig').read()
        import re
        cols = set(re.findall(r'([A-Za-z_]\w*)\s*\(\s*"[^"]*"\s*,\s*Color\s*\)', raw))
        for k, v in shf.props.items(): pr[k] = v if isinstance(v, str) else (list(lin(v[:3])) + [v[3] if len(v) > 3 else 1.0] if k in cols else v)
        for k, v in list(pr.items()):
            if isinstance(v, str): pr.setdefault(k + '_ST', [1, 1, 0, 0]); pr[k + '_TexelSize'] = [.25, .25, 4, 4]
        pr.update({k: v for k, v in m['props'].items() if v is not None}); mats.append((m, shf, pr))

    def queue(m, shf):
        if m['queue'] >= 0: return m['queue']
        q = shf.tags.get('Queue', 'Geometry'); b = q.split('+')[0].split('-')[0]; o = int(q[len(b):] or 0)
        return {'Background': 1000, 'Geometry': 2000, 'AlphaTest': 2450, 'Transparent': 3000, 'Overlay': 4000}[b] + o

    draws = []
    for r in sc['renderers']:
        m, shf, pr = mats[r['mat']]; M = np.array(r['m']).reshape(4, 4); me = sc['meshes'][r['mesh']]
        draws.append(dict(r=r, m=m, sh=shf, pr={**pr, **{k: v for k, v in r['block'].items() if v is not None}}, M=M, q=queue(m, shf), c=M[:3, 3]))

    def do_pass(lightmodes, env, tex, cf, df, sel, kws, color=True, cull=None):
        for d in sel:
            for lm in lightmodes:
                for p in [p for p in d['sh'].passes if p.tags.get('LightMode', 'SRPDefaultUnlit') == lm]:
                    prog = R.program(d['sh'], p, tuple(list(kws) + d['m']['keywords'])); M = d['M']
                    pd = dict(PD, unity_ObjectToWorld=M, unity_WorldToObject=np.linalg.inv(M)); st = state_of(p, d['pr'], color)
                    if cull: st[0] = cull
                    t = [d['pr'], tex]; R.draw(prog, R.mesh(d['r']['mesh']), d['r']['sub'], [d['pr'], pd, env, G], t, cf, df, st, d['sh'].name + '/' + p.name)

    opaque = [d for d in draws if d['q'] <= 2500]; trans = sorted([d for d in draws if d['q'] > 2500], key=lambda d: (d['q'], d['r']['order']))
    casters = [d for d in draws if d['r']['cast'] and d['q'] <= 2500]

    # ---- Schatten
    R.cmd.append(f'begin - 0 0 {sm_add} 0 {SM} {SM} load clear 0')
    for l, v, p, x, y in sl_views:
        R.cmd.append(f'viewport {x} {y} {tile} {tile}'); tx = np.tan(np.radians(l['spot'] / 2)) * l['range'] / tile
        do_pass(['ShadowCaster'], {**cam(l['pos'], v, p, tile, tile, 0.2, l['range']), '_ShadowBias': [-1.0 * tx * 3.5, -1.0 * tx * 3.5, 0, 0], '_LightDirection': list(-np.array(l['dir'])), '_LightPosition': l['pos']}, {}, '-', 'd32', casters, ['_CASTING_PUNCTUAL_LIGHT_SHADOW'], False)
    R.cmd.append('end')
    R.cmd.append(f'begin - 0 0 {sm_main} 0 4096 4096 load clear 0')
    do_pass(['ShadowCaster'], {**cam(-md * 8, mv, mp, 4096, 4096, 0.1, 20), '_ShadowBias': [-0.01, -0.005, 0, 0], '_LightDirection': list(-md), '_LightPosition': [0, 0, 0]}, {}, '-', 'd32', casters, [], False)
    R.cmd.append('end')
    white = R.tex['white']; base_tex = {'_MainLightShadowmapTexture': sm_main, '_AdditionalLightsShadowmapTexture': sm_add, '_GlossyEnvironmentCubeMap': R.blackcube, 'unity_SpecCube1': R.blackcube}
    util = os.path.join(WORK, 'util.shader'); open(util, 'w').write('Shader "Util" { SubShader { ' + ' '.join(f'Pass {{ Name "{n}" ZTest Always Cull Off HLSLPROGRAM\n#pragma vertex fsv\n#pragma fragment {n}\n{UTIL}\nENDHLSL }}' for n in ('ssao', 'blur', 'conv')) + ' } }')
    us = R.shader(util)

    # ---- Reflexionsprobe (ohne Patient), wie TraumaRoomSetup: Mitte 1,2 m, Quader 8 × 3,5 × 8 m, Stärke 0,8
    cube = R.blackcube
    if probe:
        N = 256; cdir = [((1, 0, 0), (0, 1, 0)), ((-1, 0, 0), (0, 1, 0)), ((0, 1, 0), (0, 0, -1)), ((0, -1, 0), (0, 0, 1)), ((0, 0, 1), (0, 1, 0)), ((0, 0, -1), (0, 1, 0))]
        raw = R.new_image(N, N, 6, 1, 'rgba16f', 'sct'); cd = R.new_image(N, N, 1, 1, 'd32', 'sd'); cube = R.new_image(N, N, 6, 7, 'rgba16f', 'sct'); room = [d for d in opaque if 'Lit' in d['sh'].name and d['r']['name'] not in ('Haut',)]; sky = [d for d in room if d['r']['name'] == 'Himmel']; room = sky + [d for d in room if d['r']['name'] in ('Fahrbahn', 'Barriere')] if sky else room
        for f, (fd, up) in enumerate(cdir):
            pp = np.array([0, 1.2, 0]); v = look(pp, fd, up); p = persp(90, 1, 0.05, far)
            R.cmd.append(f'begin {raw} 0 {f} {cd} 0 {N} {N} clear 0.12 0.14 0.16 1 clear 0')
            do_pass(['UniversalForward'], cam(pp, v, p, N, N, 0.05, far), {**base_tex, '_ScreenSpaceOcclusionTexture': white, 'unity_SpecCube0': R.blackcube}, 'rgba16f', 'd32', room, [k for k in GLOBAL_KW if k != '_SCREEN_SPACE_OCCLUSION'])
            R.cmd.append('end')
        for m in range(7):
            pr_ = min(1, max(0, 1.7 / 1.4 - np.sqrt(max(0, 2.89 / 1.96 - (2.8 / 1.96) * m / 6)))); n = N >> m
            for f, (fd, up) in enumerate(cdir):
                r_ = np.cross(up, fd); R.cmd.append(f'begin {cube} {m} {f} - 0 {n} {n} clear 0 0 0 1 load'); prog = R.program(us, us.passes[2], ())
                R.draw(prog, None, 0, [{'F': list(fd) + [0], 'U': list(up) + [0], 'R': list(r_) + [0], 'Par': [pr_, 0, 0, 0], 'Proj': np.eye(4), 'InvProj': np.eye(4), 'View': np.eye(4), 'Size': [0] * 4}], [{'Env': raw, 'Depth': white, 'Nrm': white, 'AO': white}], 'rgba16f', '-', ['Off', '0', 'Always', 0, 'all', 0, 0], 'Util'); R.cmd.append('end')
        PD['unity_SpecCube0_HDR'] = [0.8, 1, 0, 0]

    # ---- Tiefe + Normalen, SSAO
    v = look(eye, target - eye); p = persp(fov, W / H, near, far); C = cam(eye, v, p, W, H, near, far)
    col = R.new_image(W, H, 1, 1, 'rgba16f', 'st'); dep = R.new_image(W, H, 1, 1, 'd32', 'sd'); nrm = R.new_image(W, H, 1, 1, 'rgba16f', 'st'); ao0 = R.new_image(W, H, 1, 1, 'r32f', 'st'); ao = R.new_image(W, H, 1, 1, 'r32f', 'st'); dep2 = R.new_image(W, H, 1, 1, 'd32', 'sd'); opq = R.new_image(W, H, 1, 1, 'rgba16f', 'st')
    R.cmd.append(f'begin {nrm} 0 0 {dep} 0 {W} {H} clear 0 0 0 0 clear 0'); do_pass(['DepthNormals'], C, base_tex, 'rgba16f', 'd32', opaque, []); R.cmd.append('end')
    par = {'Proj': p, 'InvProj': np.linalg.inv(p), 'View': v, 'Size': [W, H, 1 / W, 1 / H], 'Par': [0.15, 0.7, 0, 0], 'F': [0] * 4, 'U': [0] * 4, 'R': [0] * 4}
    for k, (dst, src) in enumerate(((ao0, white), (ao, ao0))):
        R.cmd.append(f'begin {dst} 0 0 - 0 {W} {H} clear 1 1 1 1 load'); R.draw(R.program(us, us.passes[k], ()), None, 0, [par], [{'Depth': dep, 'Nrm': nrm, 'AO': src, 'Env': R.blackcube}], 'r32f', '-', ['Off', '0', 'Always', 0, 'all', 0, 0], 'Util'); R.cmd.append('end')
    tex = {**base_tex, '_ScreenSpaceOcclusionTexture': ao, 'unity_SpecCube0': cube, '_CameraDepthTexture': dep2, '_CameraNormalsTexture': nrm, '_CameraOpaqueTexture': opq}
    # ---- Hauptbild
    R.cmd.append(f'begin {col} 0 0 {dep} 0 {W} {H} clear 0.0137 0.0177 0.0222 1 clear 0'); do_pass(['UniversalForward', 'UniversalForwardOnly', 'SRPDefaultUnlit'], C, tex, 'rgba16f', 'd32', opaque, GLOBAL_KW); R.cmd.append('end')
    R.cmd += [f'copy {dep} {dep2}', f'copy {col} {opq}']
    if trans:
        R.cmd.append(f'begin {col} 0 0 {dep} 0 {W} {H} load load'); do_pass(['SRPDefaultUnlit', 'UniversalForward', 'UniversalForwardOnly'], C, tex, 'rgba16f', 'd32', trans, GLOBAL_KW); R.cmd.append('end')
    f = os.path.join(scene_dir, 'col.bin'); R.cmd.append(f'readback {col} 0 0 {f}'); R.run([])
    a = np.fromfile(f, np.float16).reshape(H, W, 4)[..., :3].astype(np.float32); bad = ~np.isfinite(a)
    if bad.any(): print(f'  {bad.any(-1).sum()} Pixel ohne gültige Zahl (NaN/Inf)'); a[bad] = 0
    if hdr_out: np.save(hdr_out, a)
    img = postprocess(a, ss, exposure) if post else (np.clip(a, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)
    import cv2; cv2.imwrite(out, img[..., ::-1])
    w_ = sorted(x for x in R.warn if ':' in x)
    if w_: print('  offen:', '; '.join(w_[:8]))
    return R


def postprocess(a, ss, exposure):
    """Bloom, Belichtung, Kontrast, Sättigung, Tonemapping „Neutral“, Vignette — Werte aus TraumaRoomSetup.SetupPostProcessing."""
    import cv2
    H, W = a.shape[:2]
    # Überabtastung vor dem Tonemapping mit Gewichtung (sonst flimmern Glanzlichter)
    lum = a.max(-1, keepdims=True); wgt = 1 / (1 + lum); s = cv2.resize(a * wgt, (W // ss, H // ss), interpolation=cv2.INTER_AREA); g = cv2.resize(wgt, (W // ss, H // ss), interpolation=cv2.INTER_AREA); a = s / (g[..., None] if g.ndim == 2 else g)
    br = np.maximum(a - 1.05, 0); lv = [br]
    for _ in range(5): lv.append(cv2.GaussianBlur(cv2.resize(lv[-1], None, fx=.5, fy=.5, interpolation=cv2.INTER_AREA), (0, 0), 1.6))
    b = lv[-1]
    for k in range(4, 0, -1): b = lv[k] * 0.4 + cv2.resize(b, (lv[k].shape[1], lv[k].shape[0])) * 0.6
    a = a + 0.35 * 0.35 * cv2.resize(b, (a.shape[1], a.shape[0]))
    a = a * 2 ** exposure
    h, w = a.shape[:2]; y, x = np.mgrid[0:h, 0:w].astype(np.float32); d = np.stack([(x / w - .5) * w / h * 1.0, y / h - .5], -1) * 0.22 * 3; v = np.clip(1 - (d ** 2).sum(-1), 0, 1) ** (0.45 * 5); a = a * v[..., None]
    lc = 0.244161 * np.log10(np.maximum(5.555556 * a + 0.047996, 1e-6)) + 0.386036; lc = (lc - 0.4135884) * 1.08 + 0.4135884; a = np.maximum((10 ** ((lc - 0.386036) / 0.244161) - 0.047996) / 5.555556, 0)
    lu = (a * [0.2126729, 0.7151522, 0.0721750]).sum(-1, keepdims=True); a = np.maximum(lu + (a - lu) * 0.96, 0)
    A, B, Cc, D, E, F = 0.2, 0.29, 0.24, 0.272, 0.02, 0.3; wl, wc = 5.3, 1.0
    cu = lambda x: ((x * (A * x + Cc * B) + D * E) / (x * (A * x + B) + D * F)) - E / F
    ws = 1 / cu(wl); a = cu(a * ws) * ws / wc
    a = np.clip(a, 0, 1); a = np.where(a <= 0.0031308, a * 12.92, 1.055 * a ** (1 / 2.4) - 0.055)
    rng = np.random.default_rng(1); return np.clip(a * 255 + rng.random(a.shape[:2])[..., None], 0, 255).astype(np.uint8)


# ---------------------------------------------------------------- Aufruf

def center_of(sc_dir, name):
    sc = json.load(open(os.path.join(sc_dir, 'scene.json'))); blob = np.memmap(os.path.join(sc_dir, 'data.bin'), np.uint8, 'r')
    for r in sc['renderers']:
        if r['name'].startswith(name):
            m = sc['meshes'][r['mesh']]; v = np.frombuffer(blob[m['pos']:m['pos'] + 12 * m['n']].tobytes(), np.float32).reshape(-1, 3); idx = np.frombuffer(blob[m['sub'][r['sub']][0]:][:4 * m['sub'][r['sub']][1]].tobytes(), np.int32)
            n = np.frombuffer(blob[m['nrm']:m['nrm'] + 12 * m['n']].tobytes(), np.float32).reshape(-1, 3)
            M = np.array(r['m']).reshape(4, 4); u = v[np.unique(idx)] @ M[:3, :3].T + M[:3, 3]; q = n[np.unique(idx)].mean(0) @ M[:3, :3].T
            return (u.min(0) + u.max(0)) / 2, q
    raise SystemExit('Kein Netz mit Namen ' + name + ': ' + ', '.join(sorted({r['name'] for r in sc['renderers']})))


def stage(args, scene_dir):
    exe = build_stage(); a = [f'{k}={v}' for k, v in args.items()]
    r = subprocess.run(['mono', exe, 'repo=' + REPO, 'urp=' + URP, 'aus=' + scene_dir] + a, capture_output=True, text=True)
    t = '\n'.join(l for l in r.stdout.splitlines() if '[DB]' not in l)
    if r.returncode: print(t[-3000:], r.stderr[-3000:]); sys.exit(1)
    return t


def vec(s): return np.array([float(x) for x in s.split(',')])


def shot(scene_dir, out, a):
    w, h = (int(x) for x in a.get('groesse', '1200x800').split('x')); t = a.get('ziel', '0,0.95,0.05'); k = a.get('kamera', '1.6,2.1,-1.2')
    if t.startswith('@'): t, n = center_of(scene_dir, t[1:])
    else: t = vec(t); n = np.array([0, 1, 0])
    if k.startswith('+'): e = t + vec(k[1:])
    elif k.startswith('n'): e = t + norm(n) * float(k[1:])          # aus Richtung der Oberfläche
    else: e = vec(k)
    if 'versatz' in a: t = t + vec(a['versatz'])
    return render(scene_dir, out, e, t, float(a.get('fov', 35)), w, h, int(a.get('ss', 2)), exposure=float(a.get('belichtung', 0.15)))


def main():
    a = dict(x.split('=', 1) for x in sys.argv[1:]); sl.ensure_tools(); os.makedirs(WORK, exist_ok=True)
    own = ('aus', 'kamera', 'ziel', 'fov', 'groesse', 'ss', 'belichtung', 'versatz', 'szene')
    d = a.get('szene', os.path.join(WORK, 'szene')); st = {k: v for k, v in a.items() if k not in own}
    if 'szene' not in a or set(st) - {'still'}: print(stage(st, d))
    shot(d, a.get('aus', '/tmp/bild.png'), a); print('Bild:', a.get('aus', '/tmp/bild.png'))


if __name__ == '__main__': main()

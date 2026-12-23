#!/usr/bin/env python3
"""Unity-Shader (ShaderLab) ohne Unity übersetzen: zerlegt .shader-Dateien in Passes, setzt die URP-Bibliothek in genau der
Version des Projekts ein und übersetzt Vertex- und Pixelprogramm mit dem DirectX-Compiler (dxc) nach SPIR-V.

Werkzeuge (einmalig, werden bei Bedarf von GitHub geladen, Ordner: $NOTFALLSIM_SHADERTOOLS oder /opt/shadertools):
  dxc       https://github.com/microsoft/DirectXShaderCompiler (Release v1.8.2407)
  Graphics  https://github.com/Unity-Technologies/Graphics (nur die URP-Pakete, Zweig 6000.6/staging = URP 17.6.0)
"""
import os, re, subprocess, hashlib, struct, sys

TOOLS = os.environ.get('NOTFALLSIM_SHADERTOOLS', '/opt/shadertools')
DXC = os.path.join(TOOLS, 'dxc', 'bin', 'dxc')
GRAPHICS = os.path.join(TOOLS, 'Graphics')
CACHE = os.environ.get('NOTFALLSIM_SHADERCACHE', os.path.join('/tmp', 'nsim_shadercache'))
DXC_URL = 'https://github.com/microsoft/DirectXShaderCompiler/releases/download/v1.8.2407/linux_dxc_2024_07_31.x86_64.tar.gz'


def ensure_tools():
    """Compiler und URP-Quellen holen, wenn sie fehlen."""
    if not os.path.exists(DXC):
        d = os.path.join(TOOLS, 'dxc'); os.makedirs(d, exist_ok=True)
        subprocess.check_call(f'curl -sSL {DXC_URL} | tar xz -C {d}', shell=True)
    if not os.path.isdir(os.path.join(GRAPHICS, 'Packages', 'com.unity.render-pipelines.universal')):
        os.makedirs(TOOLS, exist_ok=True)
        subprocess.check_call(['git', 'clone', '-q', '--depth', '1', '--filter=blob:none', '--sparse', '-b', '6000.6/staging',
                               'https://github.com/Unity-Technologies/Graphics.git', GRAPHICS])
        subprocess.check_call(['git', '-C', GRAPHICS, 'sparse-checkout', 'set', 'Packages/com.unity.render-pipelines.core',
                               'Packages/com.unity.render-pipelines.universal', 'Packages/com.unity.render-pipelines.universal-config'])


# ---------------------------------------------------------------- ShaderLab

def strip_comments(s):
    out = []; i = 0; n = len(s)
    while i < n:
        if s[i] == '"':
            j = s.find('"', i + 1); j = n if j < 0 else j + 1
            out.append(s[i:j]); i = j
        elif s.startswith('//', i):
            j = s.find('\n', i); i = n if j < 0 else j
        elif s.startswith('/*', i):
            j = s.find('*/', i + 2); j = n if j < 0 else j + 2
            out.append('\n' * s.count('\n', i, j)); i = j
        else:
            out.append(s[i]); i += 1
    return ''.join(out)


def match_brace(s, i):
    """Index hinter der schließenden Klammer zu s[i] == '{' (HLSL-Blöcke und Zeichenketten werden übersprungen)."""
    d = 0; n = len(s)
    while i < n:
        c = s[i]
        if c == '"':
            i = s.index('"', i + 1)
        elif c == '{': d += 1
        elif c == '}':
            d -= 1
            if d == 0: return i + 1
        elif s.startswith('HLSLPROGRAM', i) or s.startswith('HLSLINCLUDE', i):
            i = s.index('ENDHLSL', i) + 6
        i += 1
    raise ValueError('Klammer nicht geschlossen')


class ShaderPass:
    def __init__(self): self.name = ''; self.tags = {}; self.state = {}; self.hlsl = ''; self.line = 0


class ShaderFile:
    """Name, Eigenschaften mit Vorgabewerten und Passes einer .shader-Datei."""
    def __init__(self, path):
        self.path = path; self.dir = os.path.dirname(os.path.abspath(path))
        raw = open(path, encoding='utf-8-sig').read()
        # Kommentare nur außerhalb der HLSL-Blöcke entfernen (dort zählt die Zeilennummer für Fehlermeldungen)
        parts = re.split(r'(HLSLPROGRAM.*?ENDHLSL|HLSLINCLUDE.*?ENDHLSL)', raw, flags=re.S)
        s = ''.join(p if p.startswith('HLSL') else strip_comments(p) for p in parts)
        self.name = re.search(r'Shader\s+"([^"]+)"', s).group(1)
        self.props = {}
        m = re.search(r'Properties\s*\{', s)
        if m:
            e = match_brace(s, m.end() - 1)
            for pm in re.finditer(r'(?:\[[^\]]*\]\s*)*([A-Za-z_]\w*)\s*\(\s*"[^"]*"\s*,\s*([^=]+?)\)\s*=\s*(\([^)]*\)|"[^"]*"\s*(?:\{[^}]*\})?|[-+.\deE]+)', s[m.end():e]):
                n, t, v = pm.group(1), pm.group(2).strip(), pm.group(3).strip()
                if v.startswith('('): self.props[n] = [float(x) for x in v[1:-1].split(',')]
                elif v.startswith('"'): self.props[n] = v.split('"')[1] or 'white'
                else: self.props[n] = float(v)
            s = s[:m.start()] + re.sub(r'[^\n]', ' ', s[m.start():e]) + s[e:]
        sm = re.search(r'SubShader\s*\{', s)
        e = match_brace(s, sm.end() - 1)
        sub = s[sm.end():e - 1]
        base_line = s.count('\n', 0, sm.end())
        self.tags = self._tags(sub[:sub.index('Pass')] if 'Pass' in sub else sub)
        self.include = '\n'.join(x for x in re.findall(r'HLSLINCLUDE(.*?)ENDHLSL', s, flags=re.S))
        self.passes = []
        i = 0
        while True:
            pm = re.compile(r'(?<![A-Za-z_"])Pass\s*\{').search(sub, i)
            if not pm: break
            pe = match_brace(sub, pm.end() - 1)
            body = sub[pm.end():pe - 1]
            p = ShaderPass()
            hm = re.search(r'HLSLPROGRAM(.*?)ENDHLSL', body, flags=re.S)
            p.hlsl = hm.group(1) if hm else ''
            p.line = base_line + sub.count('\n', 0, pm.end()) + (body.count('\n', 0, hm.start(1)) if hm else 0) + 1
            head = body[:hm.start()] if hm else body
            nm = re.search(r'Name\s+"([^"]*)"', head); p.name = nm.group(1) if nm else ''
            p.tags = self._tags(head)
            for k in ('Blend', 'BlendOp', 'ZWrite', 'ZTest', 'Cull', 'ColorMask', 'Offset', 'ZClip'):
                km = re.search(r'(?m)^\s*(?:.*?\s)?' + k + r'(?:\s+|(?=\[))([^\n{}"]+?)\s*(?=$|\bZWrite|\bCull|\bZTest|\bBlend|\bColorMask|\bOffset)', head)
                if km: p.state[k] = km.group(1).strip()
            i = pe
            self.passes.append(p)

    @staticmethod
    def _tags(s):
        m = re.search(r'Tags\s*\{([^}]*)\}', s)
        return dict(re.findall(r'"([^"]+)"\s*=\s*"([^"]*)"', m.group(1))) if m else {}

    def find_pass(self, lightmode):
        return next((p for p in self.passes if p.tags.get('LightMode') == lightmode), None)


def pragmas(hlsl, directory=None):
    """(vertex, fragment, [Schlüsselwort-Listen je multi_compile/shader_feature]); eigene #include_with_pragmas eingeschlossen"""
    def inc(m):
        f = os.path.join(directory, m.group(1)) if directory else ''
        return open(f, encoding='utf-8').read() if os.path.exists(f) else m.group(0)
    hlsl = re.sub(r'#include_with_pragmas\s+"([^"]+)"', inc, hlsl)
    v = re.search(r'#pragma\s+vertex\s+(\w+)', hlsl); f = re.search(r'#pragma\s+fragment\s+(\w+)', hlsl)
    kw = []
    for m in re.finditer(r'(?m)^[ \t]*#pragma[ \t]+(multi_compile\w*|shader_feature\w*)[ \t]*([^\n/]*)', hlsl):
        opts = m.group(2).split() or {'multi_compile_instancing': ['_', 'INSTANCING_ON'], 'multi_compile_fog': ['_', 'FOG_LINEAR', 'FOG_EXP', 'FOG_EXP2']}.get(m.group(1), ['_'])
        if m.group(1).startswith('shader_feature') and len(opts) == 1: opts = ['_'] + opts
        kw.append(opts)
    return v.group(1) if v else None, f.group(1) if f else None, kw


API = {
    'vulkan': ['SHADER_API_VULKAN=1', 'UNITY_COMPILER_DXC=1'],
    'd3d11': ['SHADER_API_D3D11=1'],
    'metal': ['SHADER_API_METAL=1', 'UNITY_COMPILER_DXC=1'],
}


def source(shader, p, stage, keywords, api):
    """Vollständiger HLSL-Text eines Programms, so wie Unity ihn dem Compiler gibt (Schlüsselwörter als Makros)."""
    head = ['#define UNITY_VERSION 60006000', '#define UNITY_REVERSED_Z 1' if api == 'none' else '',
            f'#define SHADER_STAGE_{stage.upper()} 1', '#define SHADER_TARGET 45', '#define SHADER_AVAILABLE_COMPUTE 1']
    head += ['#define ' + d.replace('=', ' ') for d in API[api]]
    head += [f'#define {k} 1' for k in keywords if k != '_']
    body = re.sub(r'(?m)^\s*#pragma\s+(?!once|warning).*$', '', shader.include + f'\n#line {p.line} "{os.path.basename(shader.path)}"\n' + p.hlsl)
    body = body.replace('#include_with_pragmas', '#include')
    return '\n'.join(head) + '\n' + body


def includes_hash(directory):
    """Änderungsstand der .hlsl-Dateien neben dem Shader (für den Zwischenspeicher)."""
    h = hashlib.sha1()
    for f in sorted(os.listdir(directory)):
        if f.endswith('.hlsl'): h.update(open(os.path.join(directory, f), 'rb').read())
    return h.hexdigest()


def compile_stage(shader, p, stage, entry, keywords, api='vulkan', spirv=True):
    """Übersetzt ein Programm; gibt (Bytes oder None, Meldungen) zurück."""
    src = source(shader, p, stage, keywords, api)
    os.makedirs(CACHE, exist_ok=True)
    key = hashlib.sha1((src + includes_hash(shader.dir) + entry + stage + str(spirv) + 'v3').encode()).hexdigest()
    out = os.path.join(CACHE, key + '.bin'); msg = os.path.join(CACHE, key + '.txt')
    if os.path.exists(msg) and (os.path.exists(out) or open(msg).read().startswith('FEHLER')):
        t = open(msg).read()
        return (None, t[7:]) if t.startswith('FEHLER') else (open(out, 'rb').read(), t)
    f = os.path.join(CACHE, key + '.hlsl'); open(f, 'w').write(src)
    prof = {'vertex': 'vs_6_0', 'fragment': 'ps_6_0'}[stage]
    cmd = [DXC, '-T', prof, '-E', entry, '-I', GRAPHICS, '-I', shader.dir, '-HV', '2018', '-Wno-conversion', '-Wno-parameter-usage',
           '-Wno-ignored-attributes', '-Wno-for-redefinition', '-Wno-unknown-pragmas', '-Fo', out, f]
    if spirv: cmd[1:1] = ['-spirv', '-fvk-use-dx-layout', '-fspv-target-env=vulkan1.1', '-O3']
    r = subprocess.run(cmd, capture_output=True, text=True)
    text = r.stdout + r.stderr
    if r.returncode != 0:
        open(msg, 'w').write('FEHLER\n' + text); return None, text
    open(msg, 'w').write(text)
    return open(out, 'rb').read(), text


# ---------------------------------------------------------------- SPIR-V lesen (Bindungen, Uniform-Offsets)

class Spirv:
    """Kleine Reflexion: Eingänge (Semantik → Location), Uniform-Puffer (Name → Offset), Texturen, Sampler; setzt den Descriptor-Set."""
    def __init__(self, data):
        self.w = list(struct.unpack('<%dI' % (len(data) // 4), data))
        self.names = {}; self.mnames = {}; self.deco = {}; self.mdeco = {}; self.types = {}; self.vars = []; self.const = {}
        i = 5
        while i < len(self.w):
            op = self.w[i] & 0xffff; ln = self.w[i] >> 16; a = self.w[i + 1:i + ln]
            if op == 5: self.names[a[0]] = self._str(a[1:])
            elif op == 6: self.mnames[(a[0], a[1])] = self._str(a[2:])
            elif op == 71: self.deco.setdefault(a[0], {})[a[1]] = (a[2] if len(a) > 2 else 1, i)
            elif op == 72: self.mdeco.setdefault((a[0], a[1]), {})[a[2]] = a[3] if len(a) > 3 else 1
            elif op == 43: self.const[a[1]] = a[2]
            elif op in (19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 32): self.types[a[0]] = (op, a[1:])
            elif op == 59: self.vars.append((a[1], a[0], a[2]))
            i += ln
        self.inputs = {}; self.buffers = {}; self.textures = {}; self.samplers = {}
        for vid, tid, sc in self.vars:
            base = self.types[tid][1][1] if tid in self.types else None
            name = self.names.get(vid, '')
            if sc == 1 and 30 in self.deco.get(vid, {}):
                self.inputs[name.replace('in.var.', '')] = (self.deco[vid][30][0], self._comps(base))
            elif sc == 2:
                self.buffers[self.names.get(vid)] = (self.deco[vid][33][0], self._struct(base), self._size(base))
            elif sc == 12:   # StorageBuffer
                self.buffers[self.names.get(vid)] = (self.deco[vid][33][0], {}, -1)
            elif sc == 0:
                op, ar = self.types[base]
                if op == 26: self.samplers[name] = self.deco[vid][33][0]
                elif op == 25: self.textures[name] = (self.deco[vid][33][0], ar[1], ar[3], ar[2])   # Dim, Arrayed, Depth
                elif op == 27: self.textures[name] = (self.deco[vid][33][0], self.types[ar[0]][1][1], self.types[ar[0]][1][3], 0)

    @staticmethod
    def _str(ws):
        b = struct.pack('<%dI' % len(ws), *ws); return b[:b.index(0)].decode('utf-8', 'replace')

    def _comps(self, t):
        op, a = self.types[t]; return a[1] if op == 23 else 1

    def _size(self, t):
        op, a = self.types[t]
        if op == 30:
            m = 0
            for k, mt in enumerate(a):
                m = max(m, self.mdeco.get((t, k), {}).get(35, 0) + self._size(mt))
            return m
        if op == 28: return self.const[a[1]] * self.deco.get(t, {}).get(6, (16, 0))[0]
        if op == 24: return 16 * a[1] - (16 - 4 * self._comps(a[0]))
        if op == 23: return 4 * a[1]
        return 4

    def _struct(self, t, prefix='', base=0):
        """Mitglied → (Offset, Größe, Feldlänge, Schrittweite, Zeilen, Spalten)"""
        res = {}; op, a = self.types[t]
        for k, mt in enumerate(a):
            off = base + self.mdeco.get((t, k), {}).get(35, 0); nm = prefix + self.mnames.get((t, k), str(k))
            mo, ma = self.types[mt]
            if mo == 28:
                stride = self.deco.get(mt, {}).get(6, (16, 0))[0]; cnt = self.const[ma[1]]
                if self.types[ma[0]][0] == 30:
                    for e in range(min(cnt, 8)): res.update(self._struct(ma[0], f'{nm}[{e}].', off + e * stride))
                res[nm] = (off, self._size(mt), cnt, stride)
            elif mo == 30: res.update(self._struct(mt, nm + '.', off))
            else: res[nm] = (off, self._size(mt), 1, 0)
        return res

    def with_set(self, s):
        """SPIR-V-Bytes mit allen Ressourcen im Descriptor-Set s (Vertex 0, Pixel 1 — beide zählen ihre Bindungen ab 0)."""
        w = list(self.w)
        for d in self.deco.values():
            if 34 in d: w[d[34][1] + 3] = s
        return struct.pack('<%dI' % len(w), *w)

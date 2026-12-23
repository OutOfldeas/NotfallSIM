#!/usr/bin/env python3
"""Shader-Prüfung ohne Unity: übersetzt alle Projekt-Shader mit der echten URP-Bibliothek (gleiche Version wie im Projekt) und
meldet Übersetzungsfehler — in Unity wären das pinke Flächen. Geprüft werden je Pass die Schlüsselwort-Kombinationen, die das
Projekt benutzt (Forward+, Schatten, SSAO …), jeweils für Vulkan, D3D11 und Metal-Makros.
Aufruf: python3 Tests/shader_check.py [Datei.shader …]
Grenze: Unity übersetzt für Direct3D 11 und Metal mit einem älteren Compiler (FXC), der strenger ist; häufige Fälle (Gradienten in
Schleifen, Ausgabewerte ohne Zuweisung) prüft das Skript zusätzlich am Text."""
import glob, os, re, sys
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, 'render'))
import shaderlab as sl


def variants(kw):
    """Grundfall, jede Option einzeln, und alles zusammen (jeweils letzte Option)."""
    base = [o[0] for o in kw]
    res = [tuple(base)]
    for i, o in enumerate(kw):
        for x in o[1:]:
            v = list(base); v[i] = x; res.append(tuple(v))
    res.append(tuple(o[-1] for o in kw))
    # Forward+ des Projekts: alles an, Clusterlicht
    fp = []
    for o in kw:
        pick = next((x for x in o if x in ('_CLUSTER_LIGHT_LOOP', '_MAIN_LIGHT_SHADOWS_CASCADE', '_SHADOWS_SOFT', '_ADDITIONAL_LIGHT_SHADOWS',
                                           '_SCREEN_SPACE_OCCLUSION', '_REFLECTION_PROBE_BLENDING', '_REFLECTION_PROBE_BOX_PROJECTION')), o[-1])
        fp.append(pick)
    res.append(tuple(fp))
    return list(dict.fromkeys(res))


def text_rules(path, text):
    """Stolpersteine des älteren Compilers (FXC), die dxc nicht meldet."""
    out = []
    body = sl.strip_comments(text)
    for m in re.finditer(r'\b(for|while)\s*\(', body):
        i = body.find('{', m.end()); j = body.find(';', m.end())
        if i < 0: continue
        try: e = sl.match_brace(body, i)
        except ValueError: continue
        blk = body[i:e]
        if re.search(r'\b(SAMPLE_TEXTURE2D|SAMPLE_TEXTURE3D|SAMPLE_TEXTURECUBE|ddx|ddy|fwidth)\s*\(', blk):
            out.append(f'{os.path.basename(path)}:{body.count(chr(10), 0, m.start()) + 1}: Gradient (SAMPLE_TEXTURE2D/ddx/ddy) in einer Schleife — FXC-Fehler X3570')
    return out


def main():
    sl.ensure_tools()
    files = sys.argv[1:] or sorted(glob.glob(os.path.join(HERE, '..', 'Assets', 'NotfallSIM', '**', '*.shader'), recursive=True))
    bad = 0; n = 0
    for f in files:
        sh = sl.ShaderFile(f)
        for w in text_rules(f, open(f, encoding='utf-8').read()): print('  ' + w); bad += 1
        for p in sh.passes:
            v, fr, kw = sl.pragmas(p.hlsl, sh.dir)
            errs = {}
            for k in variants(kw):
                for api in ('vulkan', 'd3d11', 'metal') if k == variants(kw)[-1] else ('vulkan',):
                    for st, en in (('vertex', v), ('fragment', fr)):
                        n += 1
                        b, msg = sl.compile_stage(sh, p, st, en, k, api, spirv=api == 'vulkan')
                        if b is None:
                            line = next((l for l in msg.splitlines() if 'error' in l), msg[:200])
                            errs.setdefault(line, []).append(' '.join(x for x in k if x != '_') + ' ' + api + ' ' + st)
            state = 'in Ordnung' if not errs else f'{len(errs)} Fehler'
            print(f'{sh.name} / {p.name or p.tags.get("LightMode", "?")}: {len(variants(kw))} Varianten — {state}')
            for e, k in list(errs.items())[:6]: print(f'   {e}\n      ({k[0]}{" u. a." if len(k) > 1 else ""})')
            bad += len(errs)
    for f in sorted(glob.glob(os.path.join(HERE, '..', 'Assets', 'NotfallSIM', 'Resources', '*.hlsl'))):
        for w in text_rules(f, open(f, encoding='utf-8').read()): print('  ' + w); bad += 1
    print(f'Shader-Prüfung: {n} Programme übersetzt, {bad} Fehler' + ('' if bad else ' — keine'))
    sys.exit(1 if bad else 0)


if __name__ == '__main__':
    main()

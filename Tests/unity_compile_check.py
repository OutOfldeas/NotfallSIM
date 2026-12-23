#!/usr/bin/env python3
"""Kompiliert den Unity-Code mit demselben Compiler und denselben Schnittstellen wie Unity (Roslyn, C# 9, .NET Standard 2.1) —
Laufzeit- und Editor-Skripte. Findet damit alles, was auch der Editor melden würde, ohne ihn zu starten.
Braucht die Schnittstellen-DLLs einer Unity-Installation in einem Ordner (nicht im Repository, gehören Unity):
  Editor/Data/Managed/UnityEngine/*.dll, dazu aus dem Projekt Library/ScriptAssemblies die Pakete (URP, TMP, UI, Input System …)
  und defines.rsp (Zeilen „-define:…“ aus Library/Bee/artifacts/*/Assembly-CSharp.rsp).
Ordner: Umgebungsvariable NSIM_UNITY_REF, sonst ~/unityref oder /home/claude/unityref. Fehlt er, meldet das Skript das und endet mit 0
(dann bleibt nur die gröbere Platzhalterprüfung unity_stub_check.py). Außerdem nötig: .NET SDK (Ubuntu: apt install dotnet-sdk-8.0).
"""
import glob, os, re, subprocess, sys, tempfile
ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
REF = next((d for d in (os.environ.get('NSIM_UNITY_REF', ''), os.path.expanduser('~/unityref'), '/home/claude/unityref') if d and os.path.isdir(d)), None)
csc = sorted(glob.glob('/usr/lib/dotnet/sdk/*/Roslyn/bincore/csc.dll') + glob.glob('/usr/share/dotnet/sdk/*/Roslyn/bincore/csc.dll'))
std = sorted(glob.glob('/usr/l*/dotnet/packs/NETStandard.Library.Ref/*/ref/netstandard2.1') + glob.glob('/usr/share/dotnet/packs/NETStandard.Library.Ref/*/ref/netstandard2.1'))
if not REF or not csc or not std:
    print('Kompilierprüfung übersprungen: ' + ('keine Unity-Schnittstellen' if not REF else 'kein .NET SDK') + ' (siehe Kopf von Tests/unity_compile_check.py)')
    sys.exit(0)
tmp = tempfile.mkdtemp()
refs = ['-r:' + f for f in glob.glob(REF + '/*.dll')] + ['-r:' + f for f in glob.glob(std[-1] + '/*.dll')]
defs = [l.strip() for l in open(os.path.join(REF, 'defines.rsp'))] if os.path.exists(os.path.join(REF, 'defines.rsp')) else ['-define:UNITY_EDITOR', '-define:ENABLE_INPUT_SYSTEM', '-define:UNITY_6000_0_OR_NEWER']
def run(name, files, extra=()):
    cmd = ['dotnet', csc[-1], '-nologo', '-target:library', '-langversion:9.0', '-nostdlib', '-noconfig', '-utf8output', '-preferreduilang:en-US',
           '-nowarn:0169,0649,0282,1701,1702', '-out:' + os.path.join(tmp, name)] + defs + refs + list(extra) + files
    rsp = os.path.join(tmp, name + '.rsp'); open(rsp, 'w').write('\n'.join('"' + c + '"' if ' ' in c else c for c in cmd[2:]))
    out = subprocess.run(['dotnet', csc[-1], '-noconfig', '@' + rsp], capture_output=True, text=True).stdout
    err = [l for l in out.splitlines() if ': error ' in l or l.startswith('error')]
    warn = [l for l in out.splitlines() if ': warning ' in l]
    for l in err + warn: print(re.sub(r'^.*?/Assets/', 'Assets/', l))
    print(f'{name}: {len(err)} Fehler, {len(warn)} Warnungen')
    return err
os.chdir(ROOT)
A = os.path.abspath('Assets/NotfallSIM')
err = run('Assembly-CSharp.dll', glob.glob(A + '/Scripts/**/*.cs', recursive=True))
if not err: err += run('Assembly-CSharp-Editor.dll', glob.glob(A + '/Editor/*.cs'), ['-r:' + os.path.join(tmp, 'Assembly-CSharp.dll')])
sys.exit(1 if err else 0)

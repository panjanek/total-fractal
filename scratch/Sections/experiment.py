"""Numerical recipes. Run from repository root after dotnet build -c Release."""
from cloud import out, pick, read, meta
from pathlib import Path
import numpy as np
import sys
import subprocess
import json

exe = Path(__file__).parent / 'bin/Release/net8.0/Sections.dll'
runs = {
    'binary': '--mu .02 --c 3.235 --t 400000 --ids 100 --guard .000005 --tangent 1',
    'slice': '--mu .02 --c 3.235 --t 120000 --ids 100 --guard .000005 --tangent 1 --planes 181 --low 0 --high .56 --axis x',
    'ring': '--third .3333333333333333 --c 3.405 --dim 3 --guard .00002 --t 32000 --ids 10 --tangent 1 --planes 181 --axis z --low -.18 --high .18',
    'triad': '--third .3333333333333333 --c 3.365 --dim 3 --guard .00002 --t 42000 --ids 23 --tangent 1',
    'shortcheck': '--mu .02 --c 3.235 --t 120000 --ids 100,3 --guard .000005 --tangent 1 --step .065',
    'highcheck': '--third .3333333333333333 --c 3.365 --dim 3 --guard .00002 --t 42000 --ids 23 --step .065 --tangent 1',
    'regular': '--mu .02 --c 3.235 --t 120000 --ids 3 --guard .000005 --tangent 1 --save 0',
    'spatial': '--mu .02 --c 3.235 --t 45000 --ids 100 --dim 3 --guard .00002 --tangent 1',
    'multiple': '--third .3333333333333333 --c 3.365 --dim 3 --guard .00002 --t 700 --n 384',
    'ri': '--c 3.54 --t 210 --n 1024 --guard .00002',
    'exchange': '--third .3333333333333333 --c 3.405 --dim 3 --guard .00002 --t 78000 --ids 45 --tangent 1',
    'alternate': '--mu .17 --c 3.65 --t 10000 --ids 100 --guard .00002 --tangent 1',
}

def run(name, args, quiet=False):
    subprocess.run(['dotnet',str(exe),'--out',str(out/name),*args.split()],
                   check=True, stdout=subprocess.DEVNULL if quiet else None)

def jacobi_frames():
    # Keep only the speed minima and aggregate diagnostics for each frame.
    # This sweep changes the ensemble between frames, never during a flight.
    folder = out / 'energy'
    folder.mkdir(parents=True,exist_ok=True)
    stats=[]
    name = 'energy/frame'
    for i,c in enumerate(3.865-.395*np.cos(np.linspace(0,np.pi,181))):
        run(name,f'--c {c:.12f} --t 40 --n 1280 --guard .00002',True)
        data = pick(read(name),7)
        np.save(folder/f'{i:03}.npy',np.stack([data.x,data.y,np.hypot(data.u,data.v)]))
        m=meta(name)
        ok=[r for r in m['reports'] if r['Stop']=='ok']
        stats.append(dict(C=m['C'], accepted=len(ok), minima=len(data),
                          approaches=sum(r['Stop']=='approach' for r in m['reports']),
                          errors=sum(r['Stop']=='error' for r in m['reports']),
                          peak=max(r['MaxError'] for r in ok)))
        if i%20==0: print('Jacobi sweep',i,'of 180',stats[-1],flush=True)
    (folder/'summary.json').write_text(json.dumps(stats,indent=2))

if __name__=='__main__':
    out.mkdir(parents=True,exist_ok=True)
    for name in (sys.argv[1:] or [*runs,'energy']):
        if name=='energy': jacobi_frames()
        else: run(name,runs[name])

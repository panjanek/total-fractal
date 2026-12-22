"""Render only missing intermediates. Reuse shared integrations across views."""
import argparse
import concurrent.futures
import json
import subprocess
import time
from plan import ROOT, WORK, RECIPES, PLANS
from pathlib import Path

CLI=ROOT/'src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe'
RAWS=WORK/'raw'
CACHE=ROOT/'runs/movie1/cache'  # The same physical samples serve both cuts.

def frames(p):
    cmd=['ffprobe','-v','error','-select_streams','v:0','-show_entries','stream=nb_frames','-of','csv=p=0',str(p)]
    return int(subprocess.check_output(cmd))

def shoot(i):
    path=next(RECIPES.glob(f'{i:02}-*.json'))
    data=json.loads(path.read_text())
    stem=path.name.split('.')[0]
    out=RAWS/(stem+'.mp4')
    part=RAWS/(stem+'.part.mp4')
    if not args.redo and out.is_file() and (RAWS/(stem+'.json')).is_file() and json.loads((RAWS/(stem+'.json')).read_text())==data and frames(out)==data['frames']:
        return
    print(time.strftime('%H:%M:%S'),stem,'start',flush=True)
    t0=time.monotonic()
    with (RAWS/(stem+'.log')).open('wb') as log:
        proc=subprocess.run([CLI,'section',path,'--cache',CACHE,'--video',part,'--profile','--crf','12','--workers',str(args.workers)],stdout=log,stderr=subprocess.STDOUT)
    if proc.returncode or frames(part)!=data['frames']:
        print(time.strftime('%H:%M:%S'),stem,'FAILED',flush=True)
        return i
    part.replace(out)
    (RAWS/(stem+'.json')).write_text(json.dumps(data))
    print(time.strftime('%H:%M:%S'),stem,'finished',round(time.monotonic()-t0,1),flush=True)

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('ids',nargs='*',type=int)
    parser.add_argument('--jobs',type=int,default=1)
    parser.add_argument('--workers',type=int,default=14)
    parser.add_argument('--redo',action='store_true')
    args=parser.parse_args()
    RAWS.mkdir(parents=True,exist_ok=True)
    ids=args.ids or [11,10,43,23,1,3,14,17,34,38,39,40,31,33,42,30,44,24]
    with concurrent.futures.ThreadPoolExecutor(args.jobs) as pool:
        failures=[i for i in pool.map(shoot,ids) if i]
    if failures: raise SystemExit(f'Failed clips: {failures}')

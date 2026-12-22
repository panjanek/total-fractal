"""Build the second film cut from the 18 original flight recipes."""
from pathlib import Path
import json
from flights import PATHS

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ORIGINAL = ROOT/'examples/sections/flights'
WORK = ROOT/'runs/movie2'
RECIPES = HERE/'recipes'
FPS = 30
BEAT = 18
BAR = 4*BEAT
FADE = 2*BEAT
FIRST = 18*BAR
RESTART = 315*BEAT
DOUBLE = {10,30,14,34,42}

# Source fractions of the physical sweep, gain multiplier and zoom, in order.
PLANS = {
    10: (.32 , .996, .68, 1.02),
    30: (.32 , .996, .75, .97),
     1: (.12 , .93 , .74, .96),
     3: (.08 , .596, .78, .94),
    11: (.32 , .996, .77, .98),
    14: (.13 , .995, .79, .98),
    17: (.37 , .995, .83, 1.06),
    23: (.36 , .995, .79, 1.05),
    24: (.36 , .995, .74, .98),
    31: (.32 , .996, .81, .94),
    33: (.32 , .996, .80, 1.00),
    34: (.32 , .996, .77, 1.03),
    38: (.025, .78 , .76, .93),
    39: (.08 , .91 , .81, 1.02),
    40: (.14 , .98 , .81, .95),
    42: (.32 , .996, .76, .99),
    43: (.32 , .996, .69, 1.03),
    44: (.32 , .996, .69, .97),
}

# For three straight approaches, keep the fractional yaw interval, starting
# fraction along the original approach and time of arrival from the first edit.
STRAIGHT = {
     1: (.26, .91, .36, .58),
    40: (.28, .98, .31, .59),
    44: (.33, .99, .36, .58),
}

def cuts():
    # Keep both occurrences of the two-beat pickup. Allow a beat for the
    # original recording to decay fully before the downbeat in Dragonfly.
    marks=[FIRST]
    for k in PLANS:
        extra={30:2,34:1,40:2}.get(k,0)
        if k==34: assert marks[-1]+4*BAR+BEAT==RESTART
        marks.append(marks[-1]+(8 if k in DOUBLE else 4)*BAR+extra*BEAT)
    return marks

def build():
    RECIPES.mkdir(parents=True,exist_ok=True)
    for i,(ident,plan) in enumerate(PLANS.items()):
        source=next(ORIGINAL.glob(f'{ident:02}-*.json'))
        r=json.loads(source.read_text(encoding='utf-8-sig'))
        p,q,gain,zoom=plan
        r['orbits']*=2
        r['samples']={'triangle':181,'binary':211,'square':151}[r['system']]
        if ident==3: r['samples']=127  # First 60% of the earlier grid, before the wings flatten.
        # Both adjacent takes run for half a dissolve on either side of the mark.
        r['frames']=cuts()[i+1]-cuts()[i]+(FADE if i+1<len(PLANS) else FADE//2)
        r['fps']=FPS
        r['poster']=round(.69*r['frames'])
        r['gain']=round(gain*r['gain'],3)
        r['zoom']=zoom
        cam=r['flight']
        if ident in STRAIGHT:
            a,b,k,arrive=STRAIGHT[ident]
            cam['from']=[round(x+k*(y-x),6) for x,y in zip(cam['from'],cam['to'])]
            cam['arrive']=arrive
        else:
            for key in ('yaw','pitch','roll'):
                r.pop(key,None)
                r['to'].pop(key,None)
            for key in ('from','to','arrive'):
                del cam[key]
            cam['path']=[dict(at=t,eye=[x,y,z],yaw=yaw,pitch=pitch,roll=roll)
                         for t,x,y,z,yaw,pitch,roll in PATHS[ident]]
        for key,end in r['to'].items():
            lo,hi=(a,b) if key=='yaw' else (p,q)
            start=r[key]
            r[key]=round(start+(end-start)*lo,10)
            r['to'][key]=round(start+(end-start)*hi,10)
        (RECIPES/source.name).write_text(json.dumps(r,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')

if __name__=='__main__':
    build()

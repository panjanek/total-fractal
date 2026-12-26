"""Build the eighth film edit from the section catalogues."""
from pathlib import Path
import json
import os
from flights import PATHS

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
ORIGINAL = ROOT/'examples/sections'
PROFILE = os.getenv('SECTION_FILM_PROFILE', '1080p30')
SCALE = {'1080p30':1, '4k60':2}[PROFILE]
WORK = ROOT/'runs'/('movie8' if SCALE==1 else 'movie8-4k60')
RECIPES = (HERE if SCALE==1 else WORK)/'recipes'
FPS = 30*SCALE
WIDTH,HEIGHT = 1920*SCALE,1080*SCALE
BEAT = 18*SCALE
BAR = 4*BEAT
FADE = 2*BEAT
FIRST = 18*BAR
RESTART = 315*BEAT
# Round the audio tail once on the approved 30 fps grid, including its silence.
TRACK_SAMPLES = 8326656
END = RESTART-FIRST+SCALE*((TRACK_SAMPLES*30+44099)//44100)
# N endpoint-inclusive samples span N-1 intervals. Split those intervals
# at 60 fps and hold the final sample for the last half of its preview frame.
HOLD = SCALE-1
FINALE = (20,36,26,18)
DOUBLE = {10,40,14,33,42,*FINALE}
THREE_BARS = {17,23,24,31}
FADE_OUT = BAR*2
PICKUP = 4*SCALE
# The closest approaches benefit most from extra hits at UHD.
DETAIL = {26,30,33,36,42}

def sampling(ident):
    return 4 if SCALE==2 and ident in DETAIL else 2

# Physical sweep fractions, gain, zoom, vertical field of view, depth falloff.
PLANS = {
    10: (.32,  .996, 63.92, 1.02,  78, .63),
    40: (.14,  .98,  31.59,  .95,  93, .64),
     1: (.12,  .93, 122.10,  .96,  92, .48),
     3: (.08,  .596, 71.76,  .94, 105, .70),
    11: (0,    1,    63.91,  .98,  87, .73),
    14: (.13,  .649, 93.00,  .98,  85, .72),
    17: (.37,  .995, 74.70, 1.06,  66, .75),
    23: (.36,  .995, 90.85, 1.05,  80, .74),
    24: (.36,  .995, 99.16,  .98,  93, .68),
    31: (.32,  .996, 57.51,  .94,  94, .78),
    33: (.32,  .996, 90.00, 1.00,  78, .96),
    34: (.32,  .996, 69.00, 1.03,  82, .79),
    38: (.025, .78,  18.24,  .93,  92, .58),
    39: (.08,  .91,  24.30, 1.02,  71, .61),
    30: (.32,  .996, 84.00,  .97,  78, .97),
    42: (.32,  .996, 78.00,  .99,  89, .71),
    43: (.32,  .996, 46.23, 1.03,  67, .63),
    44: (.32,  .996, 84.00,  .97,  66, .65),
    20: (14/73,72/73,55.00, 1.00,  80, .74),
    36: (0,    1,    78.00, 1.00,  81, 1.0),
    26: (0, 256/295, 42.00, 1.00,  79, .87),
    18: (73/111, 0,  24.00, 1.00,  66, 1.1),
}

# Fractional yaw interval, starting fraction along the approach, arrival time.
STRAIGHT = {
     1: (.26, .91, .36, .58),
    40: (.28, .98, .31, .59),
}

def cuts():
    marks=[FIRST]
    for k in PLANS:
        # Keep both occurrences of the two-beat pickup. Quadrant starts on
        # the reprise after the original recording decays in Dragonfly.
        extra={40:2,34:1,42:2}.get(k,0)
        if k==38: assert marks[-1]==RESTART
        bars=8 if k in DOUBLE else 3 if k in THREE_BARS else 4
        marks.append(marks[-1]+bars*BAR+extra*BEAT)
    assert 0<=END-marks[-1]<BEAT
    marks[-1]=END
    return marks

def source(ident):
    folder={18:'evolution',20:'extended',26:'evolution',36:'evolution'}.get(ident,'flights')
    return next((ORIGINAL/folder).glob(f'{ident:02}-*.json'))

def load(path):
    return json.loads(path.read_text(encoding='utf-8-sig'))

def sweep_start(r, key):
    return r['initial'][2] if key=='initialZ' else r[key]

def build():
    RECIPES.mkdir(parents=True,exist_ok=True)
    for i,(ident,plan) in enumerate(PLANS.items()):
        r=load(source(ident))
        p,q,gain,zoom,fov,fade=plan
        r['orbits']=2*r.get('orbits',1)
        r['samples']={'triangle':181,'binary':211,'square':151}[r['system']]
        # Cut the physical sweeps short of the broken or thin branches.
        if ident==3: r['samples']=127
        if ident==14:
            r.update(samples=109,description="Reduce the upper mass while following the connected rings at z = 0.059.")
        if ident==20: r.update(size=1.42)
        if ident==18:
            r.update(orbits=480,samples=181,size=1.43,retries=12,interlace=True,
                     blend='density',fitAxes=True,
                     description="Lower C to open the two velocity fans at y = 0 as the camera pulls back.")
        if ident==26:
            r.update(orbits=1080,time=44,window=13,samples=181,blend='density',fitAxes=True,
                     size=1.36,retries=12,interlace=True)
        if ident in (11,36):
            # Use the tested launch coordinates with the film's integration
            # length and density. Both views share the same speed minima.
            name='silk-curtain' if ident==11 else 'northern-lights'
            study=load(HERE/'launch-studies'/f'{name}-height-at-constant-C.section.json')
            for key in ('initial','jacobi','third','to'):
                r[key]=study[key]
            r['description']=("Raise the launch point at fixed C to spread the folds in height and horizontal velocity."
                              if ident==11 else "Raise the launch point at fixed C to separate the velocity bands at speed minima.")
            if ident==36:
                silk=load(source(11))
                for key in ('time','fan','retries','window','blend','fitAxes'):
                    r[key]=silk[key]
                r.update(orbits=2*silk['orbits'],size=1.42)
        count=cuts()[i+1]-cuts()[i]+(FADE if i+1<len(PLANS) else FADE//2)
        # Refine the physical grid without changing the Hann kernel's
        # zero-to-zero width in parameter space or total exposure.
        n=sampling(ident)
        r['samples']=n*(r['samples']-1)+1
        r['window']=n*(r['window']+1)-1
        if SCALE==1:
            r['size']=round(r['size']*(.90 if r['system']=='square' else .94),2)
        else:
            r['size']=1.02 if n==4 else 1.15
        # Keep the poster on the old slot clock, excluding the final silent pad.
        poster=round(.69*(count-HOLD if ident==FINALE[-1] else count))
        r.update(width=WIDTH,height=HEIGHT,frames=count-HOLD,fps=FPS,poster=poster,gain=gain,zoom=zoom)
        cam=r.setdefault('flight',{})
        cam.update(fov=fov,fade=fade)
        r['to'].pop('zoom',None)
        if ident in STRAIGHT:
            a,b,k,arrive=STRAIGHT[ident]
            cam['from']=[round(x+k*(y-x),6) for x,y in zip(cam['from'],cam['to'])]
            cam['arrive']=arrive
        else:
            for key in ('yaw','pitch','roll'):
                r.pop(key,None)
                r['to'].pop(key,None)
            for key in ('from','to','arrive'):
                cam.pop(key,None)
            cam['path']=[dict(at=t,eye=[x,y,z],yaw=yaw,pitch=pitch,roll=roll)
                         for t,x,y,z,yaw,pitch,roll in PATHS[ident]]
        for key,end in r['to'].items():
            lo,hi=(a,b) if key=='yaw' else (p,q)
            start=sweep_start(r,key)
            first=round(start+(end-start)*lo,10)
            if key=='initialZ':
                r['initial'][2]=first
            else:
                r[key]=first
            r['to'][key]=round(start+(end-start)*hi,10)
        (RECIPES/source(ident).name).write_text(json.dumps(r,indent=2,ensure_ascii=False)+'\n',encoding='utf-8')

if __name__=='__main__':
    build()

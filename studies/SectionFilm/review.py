"""Build the local shot table and extract real frames from the encoded film."""
import csv
from html import escape
import re
import subprocess as sp
from PIL import Image, ImageDraw, ImageFont
from plan import WORK, HERE, FPS, WIDTH, HEIGHT, PROFILE, cuts, sweep_start
from edit import KEYS, MOVIE, length, part, recipe, start, take
from captions import TITLES, SYMBOLS, reading, parameter

OUTPUT=WORK/'review'
STILLS=OUTPUT/'stills'
# Times relative to the first frame of the incoming dissolve.
PICKS={0:20.8,1:5.52,3:4.7,10:12.6,11:5.4,14:16.05,17:4.86,23:5.98,
       24:4.9,30:4.75,31:5.92,33:15.72,34:5.7,38:3.18,39:3.25,40:14.6,
       42:12.45,43:7.44,44:7.5,20:12.5,36:8.37,26:4.1,18:13.3}

def timestamp(frame):
    ds=round(10*frame/FPS)
    return f'{ds//600:02}:{ds//10%60:02}.{ds%10}'

def mean_points(k):
    # Counts in the CLI profile are averaged over the entire take, including
    # the material on either side of the edit used for the dissolves.
    log=take(k).with_suffix('.log')
    if not log.is_file():return ''
    profile=re.search(r'section profile: (\d+) frames \| (\d+) points/frame',log.read_text(errors='replace'))
    return int(profile[2]) if profile and int(profile[1])==length(k) else ''

def info(index,k):
    cue=([0]+cuts())[index]
    fn=start(k)+round(PICKS[k]*FPS)
    if not k:
        return dict(shot='00',name='The Gate',cue=timestamp(cue),still=timestamp(fn),
                    flight='',event='Introduction',coordinates='Both directions through a plane',
                    system='triangle',dimensions=3,parameter='playback speed',initial='',final='',
                    trajectories=1,frames=length(0),first_frame=0,still_frame=fn,readout='',
                    samples='',window_radius='',mean_projected_points='')
    r=recipe(k)
    param=parameter(r)
    return dict(shot=f'{index:02}',name=r['name'],cue=timestamp(cue),still=timestamp(fn),
                flight=f'{k:02}',event=TITLES[k][0],coordinates=TITLES[k][2],
                system=r['system'],dimensions=r['dimensions'],parameter=param,initial=sweep_start(r,param),final=r['to'][param],
                trajectories=r['orbits'],frames=r['frames'],first_frame=start(k),still_frame=fn,
                readout=SYMBOLS[param][1]+' = '+reading(r,fn-start(k)),
                samples=r['samples'],window_radius=r['window'],mean_projected_points=mean_points(k))

def shot(path,frame,output):
    sp.run(['ffmpeg','-v','error','-y','-threads','3','-ss',str(frame/FPS),'-i',str(path),'-frames:v','1',
            '-vf','scale=in_color_matrix=bt709:flags=accurate_rnd+full_chroma_int','-q:v','1','-pix_fmt','yuvj444p',str(output)],check=True)
    if Image.open(output).size!=(WIDTH,HEIGHT):raise RuntimeError(output)

def table_row(row):
    name=escape(row['name'])
    idx=row['shot']
    def pretty(s):
        return escape(s).replace('_z','<sub>z</sub>')
    value=f" <span class='value'> · {row['readout']}</span>" if row['readout'] else ''
    return f'''<tr data-name="{idx}  {name}" data-start="{([0]+cuts())[int(idx)]/FPS:.3f}" data-still="{(row['still_frame']+.20)/FPS:.6f}">
    <td><button class="still" title="Pause on {name}"><img width="320" height="180" src="stills/{idx}.jpg" alt="{name} at {row['still']}"></button></td>
    <td><button class="play"><em>{idx} &nbsp; / &nbsp; {row['cue']} &nbsp; ▶</em><strong>{name}</strong>
    <small>{pretty(row['event'])}</small><span class="math">{pretty(row['coordinates'])}{value}</span></button>
    <a class="sub" href="stills/{idx}.jpg" target="_blank">Still at {row['still']} ↗</a></td></tr>'''

def contact(rows):
    # Two parallel lists, each in playback order from top to bottom.
    bg='#090c11'
    W=1488
    top=146
    H=178
    count=(len(rows)+2)//2  # Reserve a cell at the bottom for the music credit.
    canvas=Image.new('RGB',(W,top+H*count+24),bg)
    draw=ImageDraw.Draw(canvas)
    def write(x,y,s,size=22,color='#e7eaf0',bold=True):
        font=ImageFont.truetype('seguisb.ttf' if bold else 'segoeui.ttf',size)
        draw.text((x,y),s,font=font,fill=color,anchor='lt')
    write(38,28,'Order From Chaos',48)
    write(40,93,f'DRAFT 08      /      SHOT LIST               {HEIGHT}p     ·     {FPS} fps     ·     '+timestamp(cuts()[-1]),21,'#8bd3d9')
    write(862,41,'Select a shot by number or name.',25)
    write(862,83,'Times mark the center of each dissolve.',22,'#acb8c5',False)
    for i,r in enumerate(rows):
        x=32+(i//count)*734
        y=top+(i%count)*H
        draw.line((x,y,x+689,y),fill='#24323f',width=1)
        p=STILLS/(r['shot']+'.jpg')
        if p.is_file():
            with Image.open(p) as thumb:
                canvas.paste(thumb.resize((288,162),Image.Resampling.LANCZOS),(x,y+8))
        x+=310
        write(x,y+30,r['shot']+'     /     '+r['cue'],22,'#ebba7c')
        write(x,y+69,r['name'],30)
        write(x,y+119,r['event'],20,'#b3c5d5',False)
    x,y=766,top+(count-1)*H
    draw.line((x,y,x+689,y),fill='#24323f')
    write(x+8,y+30,'GREENLAND     /     ALEX-PRODUCTIONS',21,'#8bd3d9')
    write(x+8,y+73,'The theme returns at 03:09.0.',23)
    write(x+8,y+113,'Double Mirror fades with the score.',22,'#acb8c5',False)
    canvas.save(OUTPUT/'shot-list.jpg',quality=96,subsampling=0)

def main(preview=False):
    STILLS.mkdir(exist_ok=True,parents=True)
    rows=[]
    for i,k in enumerate(KEYS):
        row=info(i,k)
        dest=STILLS/(row['shot']+'.jpg')
        if preview:
            if part(k).exists() and (not dest.exists() or part(k).stat().st_mtime>dest.stat().st_mtime):
                shot(part(k),row['still_frame']-start(k),dest)
        else:
            shot(OUTPUT/MOVIE,row['still_frame'],dest)
        rows.append(row)
    with (OUTPUT/'shots.csv').open('w',encoding='utf-8-sig',newline='') as stream:
        writer=csv.DictWriter(stream,fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
    template=(HERE/'review.html').read_text(encoding='utf-8')
    content='\n'.join(table_row(r) for r in rows)
    samples=[('compare-07-08.mp4','Compare cuts 7 and 8'),
             ('launch-studies/index.html','Launch studies'),
             ('ribbons-4k60.mp4','Ribbons in 4K60'),
             ('density-comparison.png','Compare point density')]
    links=''.join(f'<a href="{file}" target="_blank">{title} ↗</a>'
                  for file,title in samples if (OUTPUT/file).is_file())
    (OUTPUT/'index.html').write_text(template.replace('@@MOVIE@@',MOVIE).replace('@@ROWS@@',content)
                                     .replace('@@SAMPLES@@',links)
                                     .replace('@@FORMAT@@',f'{HEIGHT}p · {FPS} fps').replace('@@PROFILE@@',PROFILE)
                                     .replace('@@LENGTH@@',timestamp(cuts()[-1])),encoding='utf-8')
    contact(rows)

if __name__=='__main__':
    import sys
    main('--preview' in sys.argv)

"""Make silent H.264 clips directly from the section samples."""
from cloud import *
import subprocess
import sys
import math

size = (854,480)
fps = 30
films = {
    'crossing': ('Velocity at a moving cut','One planar orbit. Both directions, with dx and dy divided by the speed allowed at (x, 0). Color gives y.'),
    'delay': ('Three consecutive x maxima','A rotating view of (xₙ, xₙ₊₁, xₙ₊₂) on the same orbit. Warmer points took longer between the first two peaks.'),
    'neck': ('Closing the passage','Positions at speed minima. Each frame launches 1,280 orbits of an equal-mass binary at a new Jacobi constant. At C = 4 the central passage closes.'),
    'height': ('A vertical sweep','Upward crossings around the left primary of the rotating triangle. The cut moves vertically through one near-regular orbit. Color gives dz.'),
    'turn': ('Three gravity wells','Positions at speed minima in the rotating triangle. The camera orbits the 361 completed spatial trajectories at C = 3.365. Color gives height.')
}

def viewport(half_height,center=0):
    # Equal physical lengths on both screen axes.
    half_width=half_height*size[0]/size[1]
    return (-half_width,half_width,center-half_height,center+half_height)

def frames(key):
    if key=='crossing':
        axis,slices=cuts('slice')
        for s,e in zip(axis,slices):
            cap=math.sqrt(s*s+2*(.98/(s+.02)+.02/(.98-s))-3.235)
            yield cloud(e.u/cap,e.v/cap,.5-.8*e.y,viewport(.86,.206),
                        size,1.9,prism), f'x = {s:+.3f}'
    if key=='delay':
        peaks=pick(read('slice'),-4)
        a,b,c=peaks.x[:-2]-.36,peaks.x[1:-1]-.36,peaks.x[2:]-.36
        hue=np.diff(peaks.t)[:-1]/4.3
        for i in range(240):
            yaw=2*np.pi*i/240
            tilt=.58*math.sin(2*yaw)
            u=a*math.cos(yaw)+c*math.sin(yaw)
            depth=c*math.cos(yaw)-a*math.sin(yaw)
            v=b*math.cos(tilt)+depth*math.sin(tilt)
            yield cloud(u,v,hue,viewport(1.15,.135),size,2.15,prism),f'yaw  {i*1.5:03.0f}°'
    if key=='neck':
        folder=out/'energy'
        stats=json.loads((folder/'summary.json').read_text())
        for i,row in enumerate(stats):
            x,y,v=np.load(folder/f'{i:03}.npy')
            yield cloud(x,y,v/1.18,(-1.22,1.22,-.686,.686),size,2.3,lagoon), f"C = {row['C']:.3f}"
    if key=='height':
        axis,slices=cuts('ring')
        for s,e in zip(axis,slices):
            e=e[e.w>0]
            yield cloud(e.x+.5,e.y+math.sqrt(3)/6,np.log1p(e.w)/1.44,
                        (-.601,.601,-.338,.338),size,2.55,lagoon),f'z = {s:+.3f}'
    if key=='turn':
        e=pick(read('multiple'),7)
        hue=.5+e.z*2
        for i in range(240):
            yaw=2*np.pi*i/240
            tilt=.88-1.10*math.cos(yaw)
            u=e.x*math.cos(yaw)+e.y*math.sin(yaw)
            depth=e.y*math.cos(yaw)-e.x*math.sin(yaw)
            v=depth*math.cos(tilt)+e.z*math.sin(tilt)
            box=viewport(.75+.448*math.cos(tilt)**2)
            yield cloud(u,v,hue,box,size,.82,prism),f'yaw  {i*1.5:03.0f}°'

def encoder(name):
    return subprocess.Popen(['ffmpeg','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24',
        '-s','854x480','-r',str(fps),'-i','-','-vcodec','libx264','-threads','4','-preset','medium',
        '-pix_fmt','yuv420p','-crf','15','-movflags','+faststart',str(out/(name+'.mp4'))],
        stdin=subprocess.PIPE)

def close(proc):
    proc.stdin.close()
    if proc.wait(): raise RuntimeError('ffmpeg encoding failed')

def render(keys,combine):
    reel=encoder('sections') if combine else None
    title=font(18,True)
    number=font(17)
    for name in keys:
        proc=encoder(name)
        shots=Image.new('RGB',(960,360))
        n=0
        for i,(rgb,value) in enumerate(frames(name)):
            proc.stdin.write(rgb.tobytes())
            if i in ([0,14,39,75,117,175] if name=='crossing' else
                     [0,40,80,120,160,200] if name in ('turn','delay') else [0,36,72,108,144,180]):
                img=Image.fromarray(rgb)
                shots.paste(img.resize((320,180),Image.Resampling.LANCZOS),(320*(n%3),180*(n//3)))
                if n==2: img.save(out/(name+'-poster.png'))
                n+=1
            if reel:
                canvas=Image.new('RGB',size)
                canvas.paste(Image.fromarray(rgb).resize((765,430),Image.Resampling.LANCZOS),(44,46))
                draw=ImageDraw.Draw(canvas)
                draw.text((24,12),films[name][0],font=title,fill='#d1dfed')
                draw.text((830,12),value,font=number,fill='#72e7dc',anchor='ra')
                reel.stdin.write(canvas.tobytes())
        close(proc)
        shots.save(out/(name+'-strip.png'))
        print(name, i+1, 'frames',flush=True)
    if reel: close(reel)

if __name__=='__main__':
    render(sys.argv[1:] or films,not sys.argv[1:])

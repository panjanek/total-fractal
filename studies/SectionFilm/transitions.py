from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw
import subprocess as sp
from plan import WORK, FPS, FADE, HOLD
from edit import KEYS, take, part, span, start, label, MOVIE
def fetch(p,f,n=1,hold=0):
    filters='scale=240:134:flags=area'
    if hold: filters+=f',tpad=stop_mode=clone:stop={hold}'
    raw=sp.check_output(['ffmpeg','-v','error','-xerror','-threads','2','-ss',str(f/FPS),'-i',str(p),'-vf',filters,'-pix_fmt','rgb24','-frames:v',str(n),'-f','rawvideo','-'])
    return np.frombuffer(raw,'uint8').reshape((n,134,240,3)).astype('float32')
def check(k):
    src=part(k)
    if not src.exists(): return
    prev=KEYS[KEYS.index(k)-1]
    result=WORK/'qc'/(label(k)+'.fade.jpg')
    if result.is_file() and result.stat().st_mtime>src.stat().st_mtime:return
    old=fetch(take(prev),span(prev),FADE,HOLD if prev else 0)
    new=fetch(take(k),0,FADE)
    tst=fetch(src,0,FADE)
    w=np.arange(FADE).reshape((-1,1,1,1))/FADE
    err=np.abs(tst-(old*(1-w)+new*w)).mean((1,2,3))
    print('%02d'%k,'blend error %.3f / %.3f'%(err.mean(),err.max()),flush=True)
    assert err.max()<5
    strip=np.concatenate(tst[[0,FADE//4,FADE//2,3*FADE//4,FADE-1]],axis=1).astype('uint8')
    Image.fromarray(strip).save(result,quality=95,subsampling=0)
if __name__=='__main__':
    (WORK/'qc').mkdir(exist_ok=True)
    for k in KEYS[1:]:check(k)

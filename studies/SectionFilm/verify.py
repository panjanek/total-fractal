"""Verify the assembled MP4 and the links and cues in its offline shot list."""
import argparse
import csv
from html.parser import HTMLParser
import json
from pathlib import Path
import subprocess as sp
import numpy as np
from plan import (WORK, FPS, FIRST, RESTART, BAR, cuts, source, FINALE, FADE, FADE_OUT,
                  TRACK_SAMPLES, PICKUP, SCALE, WIDTH, HEIGHT, sampling, sweep_start)
from edit import KEYS, MOVIE, TOP, label, recipe, start, span, length
from render import RAWS

folder=WORK/'review'
movie=folder/MOVIE

def check_plan():
    cursor=0
    assert tuple(KEYS[-len(FINALE):])==FINALE
    assert start(38)+FADE//2==RESTART
    assert span(33)==8*BAR
    assert KEYS[2]==40 and span(40)==8*BAR+FADE
    assert KEYS[15]==30 and span(30)==4*BAR
    for k in KEYS:
        if k:
            old=json.loads(source(k).read_text(encoding='utf-8-sig'))
            r=recipe(k)
            assert (r['width'],r['height'],r['fps'])==(WIDTH,HEIGHT,FPS)
            assert all(old[p]==r[p] for p in ('axes','event','system','dimensions')),label(k)
            assert r==json.loads((RAWS/(label(k)+'.json')).read_text()),label(k)
            if k in (11,36):
                # Both views sweep launch height at fixed mass and Jacobi constant.
                assert r['to']=={'initialZ':.037} and r['initial'][2]==.009
                assert r['third']==.3315 and r['jacobi']==3.405 and 'initialSpeed' not in r
                assert r['samples']==180*sampling(k)+1
            if k==11:
                assert start(k)+FADE//2==102*FPS and span(k)==4*BAR
                assert any(p['at']==.5 for p in r['flight']['path'])
            if k in FINALE:
                # The last four are new ensembles. The final shot also covers
                # the recording's fractional bar of reverb.
                assert r['orbits']=={20:12,36:12,26:1080,18:480}[k]
                assert 8*BAR<=span(k)<9*BAR
            else:
                assert old['orbits']*2==r['orbits']
                assert r['time']==old['time']
                assert r['window']+1==sampling(k)*(old['window']+1),label(k)
                if k!=11:
                    # The other flights retain the catalogue's sweep parameter.
                    param=next(key for key in r['to'] if key!='yaw')
                    new_delta=abs(r[param]-r['to'][param])*FPS/(length(k)-1)
                    old_delta=abs(old[param]-old['to'][param])*old['fps']/(old['frames']-1)
                    assert new_delta>old_delta,label(k)
        assert cursor==start(k)
        cursor+=span(k)
    assert cursor==cuts()[-1]

def verify_movie(track):
    check_plan()
    total=cuts()[-1]
    info=json.loads(sp.check_output(['ffprobe','-v','error','-show_format','-show_streams',
                                    '-show_chapters','-of','json',movie]))
    video,audio=info['streams'][:2]
    assert video['width']==WIDTH and video['height']==HEIGHT
    assert video['codec_name']=='h264' and video['avg_frame_rate']==f'{FPS}/1'
    assert int(video['nb_frames'])==total
    assert audio['codec_name']=='aac' and audio['channels']==2
    for item in [info['format'],video,audio]:
        assert float(item['start_time'])==0 and abs(float(item['duration'])-total/FPS)<.001,item
    assert len(info['chapters'])==len(KEYS)
    for c,t in zip(info['chapters'],[0]+cuts()):
        assert abs(float(c['start_time'])-t/FPS)<.002
    print('Duration, formats and chapter marks OK',flush=True)
    # Decode every frame without frame rate conversion, including open GOP joins.
    raw=sp.check_output(['ffmpeg','-v','error','-xerror','-threads','5','-i',movie,'-an',
                         '-vf','scale=224:126:flags=area','-fps_mode','passthrough',
                         '-pix_fmt','gray','-f','rawvideo','-'])
    img=np.frombuffer(raw,'uint8').reshape((total,126,224))
    delta=np.concatenate([np.abs(np.diff(img[max(0,i-1):i+120].astype('int16'),axis=0)).mean((1,2))
                          for i in range(0,total,120)])
    assert len(delta)==total-1
    print('Decoded',len(img),'frames. Peak luminance floor',img.max((1,2)).min(),
          'duplicates',np.sum(delta==0),'peak change',round(delta.max(),2),'at',delta.argmax()/FPS,flush=True)
    assert img[:-FADE_OUT].max((1,2)).min()>20 and not (delta[:-FADE_OUT]==0).any()
    assert img[-1].max()<10
    assert img[-FPS:].mean()<.25*img[-FADE_OUT:-FADE_OUT+FPS].mean()
    assert np.max([delta[start(k)-1] for k in KEYS[1:]]) < 35
    hz=int(audio['sample_rate'])
    def pcm(path):
        buf=sp.check_output(['ffmpeg','-v','error','-xerror','-i',path,'-vn','-ar',str(hz),'-ac','2','-f','f32le','-'])
        return np.frombuffer(buf,dtype='<f4').reshape(-1,2)
    src=pcm(track)
    dst=pcm(movie)
    assert abs(len(dst)-round(total*hz/FPS))<1025
    step=hz//FPS
    assert len(src)==TRACK_SAMPLES and len(src)<(RESTART-PICKUP)*step
    def correlation(a,b):
        return min(np.corrcoef(a[::19,i],b[::19,i])[0,1] for i in [0,1])
    first=correlation(src,dst[:len(src)])
    end=(RESTART-FIRST)*step+len(src)
    assert 0<=total*step-end<step*SCALE
    second=correlation(src[FIRST*step:],dst[RESTART*step:end])
    # AAC's overlapped transform can spread a little energy backwards from
    # the pickup. Exclude one AAC frame at either edge of the quiet gap.
    gap=np.max(np.abs(dst[len(src)+1024:(RESTART-PICKUP)*step-1024]))
    print('Original track ends',round(len(src)/hz,3),'s. Correlations',round(first,6),round(second,6),
          'peak',float(np.abs(dst).max()),'peak in pause',float(gap))
    assert min(first,second)>.995 and gap<1.e-5 and np.abs(dst).max()<1
    assert np.abs(dst[total*step-1024:]).max()<.001

def verify_titles():
    # Compare the visible gold digits with the scheduled frame, including
    # frames late in each shot where an incorrect dissolve offset would show.
    from captions import lettering, parameter, reading
    cues=[(k,i) for k in KEYS[1:] for i in [2*FPS,span(k)//2,span(k)-40*SCALE-(FADE_OUT if k==KEYS[-1] else 0)]]
    condition='+'.join(f'eq(n,{start(k)+i})' for k,i in cues)
    out=sp.check_output(['ffmpeg','-v','error','-xerror','-threads','5','-i',movie,'-an',
                         '-vf',f"select='{condition}',extractplanes=y",'-fps_mode','passthrough',
                         '-pix_fmt','gray','-f','rawvideo','-'])
    frames=np.frombuffer(out,'uint8').reshape((len(cues),HEIGHT,WIDTH))
    worst=1.
    for j,((key,i),image) in enumerate(zip(cues,frames)):
        if j%3==0:
            draw=lettering(key)
            r=recipe(key)
            value=parameter(r)
            assert sweep_start(r,value)!=r['to'][value]
        # The neutral veil behind the text keeps background luma below the
        # character threshold. Ignore the region outside the veil.
        center=(92 if key in TOP else 988)*SCALE
        expected=np.asarray(draw(i).convert('L'))[102*SCALE:162*SCALE]
        right=np.nonzero(expected>128)[1].max()+3*SCALE
        box=slice(right-145*SCALE,right)
        mask=expected[:,box]>128
        got=image[center-30*SCALE:center+30*SCALE,box]>115
        overlap=(mask & got).sum()/(mask | got).sum()
        assert overlap>.91,(key,i,reading(r,i),overlap)
        worst=min(worst,overlap)
    print(len(cues),'live title readings checked against the movie. Minimum mask overlap',round(worst,3))

def verify_review():
    class Check(HTMLParser):
        def __init__(self):
            super().__init__()
            self.items=[]
        def handle_starttag(self,tag,attrs):
            d=dict(attrs)
            for attr in ['href','src','poster']:
                if attr in d: assert (folder/d[attr]).is_file(),d[attr]
            if 'data-still' in d:self.items.append(d)
    check=Check()
    check.feed((folder/'index.html').read_text(encoding='utf-8'))
    assert len(check.items)==len(KEYS)
    with (folder/'shots.csv').open(encoding='utf-8-sig') as f: rows=list(csv.DictReader(f))
    assert len(rows)==len(KEYS)
    for j,k in enumerate(KEYS):
        row=rows[j]
        assert int(row['shot'])==j
        assert row['name'] in check.items[j]['data-name']
        f=int(row['still_frame'])
        assert start(k)<=f<start(k)+span(k)
        assert f==int(float(check.items[j]['data-still'])*FPS)
    print('All stills, chapter links and shot IDs OK')

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--music',type=Path)
    parser.add_argument('--review',action='store_true')
    parser.add_argument('--titles',action='store_true')
    args=parser.parse_args()
    if args.music:verify_movie(args.music)
    if args.review:verify_review()
    if args.titles:verify_titles()

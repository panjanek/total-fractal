"""Assemble the film at integer frame boundaries. All intermediates are local."""
import argparse
import json
from pathlib import Path
import subprocess as sp
from plan import WORK, PLANS, RECIPES, FPS, FADE, FIRST, RESTART, FADE_OUT, cuts, SCALE, PICKUP, PROFILE, HOLD
from render import RAWS, frames

KEYS=[0,*PLANS]
PARTS=WORK/'parts'
NAME='Order From Chaos: The 3-Body Problem & Strange Attractors'
MOVIE='order-from-chaos-draft-08.mp4' if SCALE==1 else f'order-from-chaos-{PROFILE}.mp4'
TOP={30,42,43,44}
H264=['-c:v','libx264','-preset','medium','-threads','5','-crf','14','-g',str(4*FPS),
      '-colorspace','bt709','-color_primaries','bt709','-color_trc','bt709',
      '-pix_fmt','yuv420p','-video_track_timescale',str(1000*FPS),'-fps_mode','passthrough']
def label(key):
    return next(RECIPES.glob(f'{key:02}-*.json')).name.split('.')[0] if key else '00-intro'
def take(key):
    return RAWS/(label(key)+'.mp4') if key else WORK/'intro/the-gate-opening.mp4'
def part(key):
    return PARTS/(label(key)+'.mp4')
def recipe(key):
    return json.loads((RECIPES/(label(key)+'.section.json')).read_text())
def length(key):
    return recipe(key)['frames'] if key else cuts()[0]+FADE//2
def start(key):
    return (cuts()[KEYS.index(key)-1]-FADE//2) if key else 0
def span(key):
    # The opening is timed in seconds and already includes every output frame.
    return length(key)+(HOLD if key else 0)-(0 if key==KEYS[-1] else FADE)
def run(*cmd):
    sp.run(['ffmpeg','-hide_banner','-v','error','-y','-filter_complex_threads','3',*map(str,cmd)],check=True)
def source(key):
    # The CLI encoder uses the swscale default RGB->YUV matrix. Convert once
    # so that the intro, titles and all study frames are delivered in BT.709.
    standard='bt601' if key else 'bt709'
    pad=f',tpad=stop_mode=clone:stop={HOLD}' if key and HOLD else ''
    return (f'settb=1/{FPS},setpts=N,scale=in_color_matrix='+standard+':out_color_matrix=bt709:'
            'flags=bicubic+accurate_rnd,format=yuv444p'+pad)
def assemble(key,redo=False):
    target=part(key)
    tmp=target.with_suffix('.tmp.mp4')
    n=span(key)
    if frames(take(key))!=length(key):
        raise ValueError(f'Check frame count: {label(key)}')
    deps=[take(key),Path(__file__)]
    if not key:
        if target.exists() and not redo and target.stat().st_mtime>max(x.stat().st_mtime for x in deps):return
        run('-threads',3,'-i',take(0),'-frames:v',n,'-an',*H264,tmp)
    else:
        prev=KEYS[KEYS.index(key)-1]
        title=WORK/'captions'/f'{key:02}.mov'
        deps.extend([take(prev),title])
        if target.exists() and not redo and target.stat().st_mtime>max(x.stat().st_mtime for x in deps):return
        # Each part starts with the complete dissolve. The outgoing shot has
        # FADE frames left, including the endpoint hold at 60 fps.
        if frames(title)!=n: raise ValueError(f'Rebuild captions for {label(key)}')
        tail=FADE_OUT if key==KEYS[-1] else 0
        caption_out=(n-tail)/FPS-1.1
        fade=f',fade=t=out:start_frame={n-tail}:nb_frames={tail-SCALE}' if tail else ''
        filters=(
            f'[0:v]{source(prev)}[old];[1:v]{source(key)}[new];'
            f'[old][new]xfade=transition=fade:duration={FADE/FPS}:offset=0[world];'
            '[2:v]scale=out_color_matrix=bt709,format=yuva444p,fade=in:st=1.2:d=0.4:alpha=1,'
            f'fade=out:st={caption_out}:d=0.5:alpha=1[title];'
            f'[world][title]overlay=x=0:y={SCALE*(-40 if key in TOP else 856)}:format=yuv444,format=yuv420p{fade}[out]')
        run('-threads',2,'-ss',span(prev)/FPS,'-i',take(prev),'-threads',3,'-i',take(key),
            '-threads',2,'-i',title,
            '-filter_complex',filters,'-map','[out]','-frames:v',n,'-an',*H264,tmp)
    if frames(tmp)!=n: raise RuntimeError(f'Bad part length in {tmp}')
    tmp.replace(target)
    print(label(key),n,'frames',flush=True)

def score():
    # Let the recording play out before bringing the opening accent back.
    # Preserve the attack with a 133 ms pickup and a 67 ms fade-in.
    rate=44100
    step=rate//FPS
    pickup=PICKUP
    first=(RESTART-pickup)*step
    offset=(FIRST-pickup)*step
    end=cuts()[-1]*step
    return (f'aresample={rate},asplit=2[main][copy];'
            f'[main]apad=whole_len={first},atrim=end_sample={first},asetpts=N/SR/TB[a];'
            f'[copy]atrim=start_sample={offset}:end_sample={offset+end-first},asetpts=N/SR/TB,'
            f'afade=t=in:ns={pickup*step//2}:curve=hsin[b];'
            f'[a][b]concat=n=2:v=0:a=1,apad=whole_len={end},atrim=end_sample={end}')

def mux(track,copy_audio=False):
    listing=PARTS/'segments.txt'
    listing.write_text(''.join(f"file '{part(key).name}'\n" for key in KEYS),encoding='utf-8')
    chapters=PARTS/'chapters.txt'
    ends=cuts()
    spans=[0]+ends
    meta=[';FFMETADATA1','title='+NAME]
    for i,k in enumerate(KEYS):
        title=recipe(k)['name'] if k else 'Introduction'
        meta+=['[CHAPTER]',f'TIMEBASE=1/{FPS}',f'START={spans[i]}',f'END={spans[i+1]}','title='+title]
        if frames(part(k))!=span(k): raise ValueError(label(k))
    chapters.write_text('\n'.join(meta)+'\n',encoding='utf-8')
    dest=WORK/'review'
    dest.mkdir(exist_ok=True)
    assert sum(map(span,KEYS))==ends[-1]
    audio=['-c:a','copy'] if copy_audio else ['-af',score(),'-c:a','aac','-b:a','320k']
    run('-f','concat','-safe',1,'-i',listing,'-i',track,'-f','ffmetadata','-i',chapters,
        '-map','0:v:0','-c:v','copy','-map','1:a:0','-map_metadata',2,'-map_chapters',2,
        *audio,'-movflags','+faststart',dest/MOVIE)
    if frames(dest/MOVIE)!=ends[-1]:raise ValueError('Wrong number of frames in assembled movie')
    print(dest/MOVIE)

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('ids',type=int,nargs='*')
    parser.add_argument('--ready',action='store_true',help='Only cut the pairs already rendered')
    parser.add_argument('--redo',action='store_true')
    audio=parser.add_mutually_exclusive_group()
    audio.add_argument('--music',type=Path,help='Mux the complete film with the original recording and its reprise')
    audio.add_argument('--preview-audio',type=Path,help='Copy the already edited AAC track from the draft 08 preview')
    args=parser.parse_args()
    if args.preview_audio and (SCALE!=2 or frames(args.preview_audio)*SCALE!=cuts()[-1]):
        parser.error('--preview-audio requires the draft 08 preview and the 4k60 profile')
    PARTS.mkdir(parents=True,exist_ok=True)
    for k in args.ids or KEYS:
        if args.ready and (not take(k).is_file() or k and not take(KEYS[KEYS.index(k)-1]).is_file()):continue
        assemble(k,args.redo)
    if args.music: mux(args.music)
    if args.preview_audio: mux(args.preview_audio,copy_audio=True)

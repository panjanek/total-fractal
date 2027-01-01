"""Put a 4.8 s opening of four shots before the finished 4K film: python opening.py --music greenland.mp3"""
import argparse
import os
from pathlib import Path
import sys

from media import FILM, HZ, ROOT, SHOTS, WORK, local, probe, sp, take

os.environ['SECTION_FILM_PROFILE'] = '4k60'
sys.path.insert(0, str(ROOT / 'studies/SectionFilm'))
import edit

# Study and time on the film's clock. Each shot lasts two beats at 100 BPM.
PULSES = [(10, 52.0), (1, 85.55), (33, 175.7), (38, 192.8)]
EACH, FRAMES, CUE, BLACK = 72, 288, 82.8, 9
MOVIE = FILM / 'review/order-from-chaos-4k60.mp4'
FINAL = Path('order-from-chaos-final-4k60.mp4')


def excerpt(source):
    """The music of the opening, from 82.8 s of the song, faded at both ends."""
    start, size, rise, fall = round(CUE * HZ), FRAMES * HZ // 60, round(HZ * .028), round(HZ * .34)
    return (f'{source}aresample={HZ},atrim=start_sample={start}:end_sample={start+size},asetpts=N/SR/TB,'
            f'afade=t=in:ns={rise}:curve=qsin,afade=t=out:ss={size-fall}:ns={fall-1}:curve=hsin')


def pulses(music):
    inputs, chain = [], []
    for j, (key, seconds) in enumerate(PULSES):
        start = local(key, seconds)
        assert start + EACH <= int(SHOTS[key]['frames'])
        inputs += ['-threads', 2, '-ss', f'{start/60:.9f}', '-t', f'{EACH/60:.9f}', '-i', take(key)]
        chain.append(f'[{j}:v]trim=end_frame={EACH},settb=1/60,setpts=N,scale=in_color_matrix=bt601:out_color_matrix=bt709:'
                     f'flags=bicubic+accurate_rnd,format=yuv444p[v{j}]')
    chain.append(''.join(f'[v{j}]' for j in range(len(PULSES))) + f'concat=n={len(PULSES)}:v=1:a=0[shots]')
    chain.append(f'[shots]settb=1/60,setpts=N,format=yuv420p,fade=t=out:start_frame={FRAMES-BLACK}:nb_frames={BLACK-1}[video]')
    chain.append(excerpt(f'[{len(PULSES)}:a:0]') + '[audio]')
    args = ['-filter_complex_threads', 3, '-filter_threads', 3, *inputs, '-i', music, '-filter_complex', ';'.join(chain),
            '-map', '[video]', '-map', '[audio]', '-map_metadata', -1, '-c:v', 'libx264', '-preset', 'medium', '-crf', 14,
            '-threads:v', 6, '-g', 240, '-fps_mode', 'passthrough', '-colorspace', 'bt709', '-color_primaries', 'bt709',
            '-color_trc', 'bt709', '-pix_fmt', 'yuv420p', '-video_track_timescale', 60000, '-c:a', 'aac', '-b:a', '320k',
            '-movflags', '+faststart', 'four-pulses.mp4']
    sp.run(['ffmpeg', '-hide_banner', '-v', 'error', '-y', *map(str, args)], check=True)


def join(music):
    """Copy both pictures, move the chapters and build the whole soundtrack from the song."""
    film = probe(MOVIE)
    shift = FRAMES * 1000 // 60
    chapters = [(0, shift, 'Opening')] + [(c['start'] + shift, c['end'] + shift, c['tags']['title']) for c in film['chapters']]
    meta = ';FFMETADATA1\ntitle=' + film['format']['tags']['title'] + '\n'
    for a, b, name in chapters:
        meta += f'[CHAPTER]\nTIMEBASE=1/1000\nSTART={a}\nEND={b}\ntitle={name}\n'
    Path('chapters.txt').write_text(meta, encoding='utf8')
    Path('final.ffconcat').write_text("ffconcat version 1.0\nfile 'four-pulses.mp4'\nduration 4.800000\n"
                                      f"file '{MOVIE.as_posix()}'\n", encoding='utf8')
    sound = (f'[1:a]asplit=2[clip][full];{excerpt("[clip]")}[opening];[full]{edit.score()}[movie];'
             f'[opening][movie]concat=n=2:v=0:a=1,asettb=1/{HZ},asetpts=N[sound]')
    sp.run(['ffmpeg', '-hide_banner', '-v', 'warning', '-y', '-xerror', '-copyts', '-f', 'concat', '-safe', '0',
            '-auto_convert', '0', '-an', '-dn', '-i', 'final.ffconcat', '-i', music, '-f', 'ffmetadata', '-i', 'chapters.txt',
            '-filter_complex', sound, '-map', '0:v:0', '-map', '[sound]', '-map_metadata', '2', '-map_chapters', '2',
            '-c:v', 'copy', '-video_track_timescale', '60000', '-movie_timescale', '60000', '-c:a', 'aac', '-b:a', '320k',
            '-movflags', '+faststart', FINAL], check=True)
    print(WORK / FINAL)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--music', type=Path, required=True, help='Greenland by Alex-Productions')
    args = parser.parse_args()
    music = args.music.resolve()
    pulses(music)
    join(music)

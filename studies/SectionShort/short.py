"""The final 60 fps short, 28.8 s: python short.py --music greenland.mp3

It is cut A of drafts.py with every frame taken from the 4K60 takes and the first and fifth studies swapped.
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from drafts import sound
from media import FILM, HZ, ROOT, SHOTS, WORK, ffmpeg, sp, take
from picture import graph, read

NAME = 'order-in-chaos-short-1080x1920-60fps.mp4'
SILENT = 'order-in-chaos-1080x1920-60fps-no-music.mp4'
QUADRANT = Path('quadrant60.mp4')
SWAP = {1: 5, 5: 1}
CUT = read('A')
X264 = ('-c:v', 'libx264', '-preset', 'medium', '-crf', 14, '-pix_fmt', 'yuv420p', '-bf', 2, '-g', 60,
        '-x264-params', 'open-gop=0:colorprim=bt709:transfer=bt709:colormatrix=bt709',
        '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709')


def quadrant():
    """Shot 3 runs at 1.5x, which falls between the 60 fps frames of its take. Render those moments themselves:
    the same flight split into twice as many frames, every third one of them. About three minutes."""
    recipe = next((FILM / 'recipes').glob('38-*.section.json'))
    frames = 2 * int(SHOTS[38]['frames']) - 1
    first = 2 * CUT[2]['start']
    cli = ROOT / 'src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe'
    sp.run([cli, 'section', recipe, '--frames', str(frames), '--start', str(first), '--end', str(first + 3 * 144),
            '--every', '3', '--cache', ROOT / 'runs/movie1/cache', '--crf', '12', '--video', QUADRANT, '--overwrite'], check=True)


def shot(number, lead=0):
    """Take, first frame, number of frames and filters. `lead` frames before the cut are for the last dissolve."""
    slot, source = CUT[number - 1], CUT[SWAP.get(number, number) - 1]
    frames = 2 * slot['count']
    path, start, step, position = take(source['key']), source['start'], source['step'] // 2, f"n/{2*source['count']}"
    if number == 3:
        path, start, step = QUADRANT, 0, 1
    if number == 1:
        # The opening starts 36 output frames into the fifth shot of cut A.
        start += (36 - lead) * step
        position = f'(n+{36-lead})/144'
    return path, start, lead or frames, graph(source, lead or frames, step, 60, position)


def encode(number):
    path, start, frames, filters = shot(number)
    # The CLI labels every third frame of a 60 fps recipe as 20 fps. Read them as 60.
    seek = ['-r', 60] if number == 3 else ['-ss', f'{start/60:.9f}']
    ffmpeg('-threads', 4, *seek, '-i', path, '-vf', filters, '-an', '-frames:v', frames, '-r', 60, '-fps_mode', 'cfr',
           '-video_track_timescale', 60000, *X264, '-threads:v', 4, f'V{number:02}.mp4')


def ending():
    """The last shot dissolves into the 18 frames before the first one, for the replay."""
    path, start, frames, filters = shot(12)
    path2, start2, _, filters2 = shot(1, lead=18)
    ffmpeg('-threads', 4, '-ss', f'{start/60:.9f}', '-i', path, '-threads', 4, '-ss', f'{start2/60:.9f}', '-i', path2,
           '-filter_complex', f'[0:v]{filters}[tail];[1:v]{filters2}[pre];'
           f'[tail][pre]xfade=transition=fade:duration=0.3:offset={(frames-18)/60:.9f},format=yuv420p[out]',
           '-map', '[out]', '-an', '-frames:v', frames, '-r', 60, '-fps_mode', 'cfr', '-video_track_timescale', 60000,
           *X264, '-threads:v', 6, 'V12.mp4')


def join(music):
    frames = 2 * sum(s['count'] for s in CUT)
    audio, parts = Path('short.f32le'), Path('short.ffconcat')
    audio.write_bytes(sound('A', music, frames // 2).astype('<f4').tobytes())
    parts.write_text('ffconcat version 1.0\n' + ''.join(f"file 'V{i:02}.mp4'\n" for i in range(1, 13)))
    ffmpeg('-f', 'concat', '-safe', 1, '-auto_convert', 0, '-i', parts, '-f', 'f32le', '-ar', HZ, '-ac', 2, '-i', audio,
           '-map', '0:v:0', '-map', '1:a:0', '-c:v', 'copy', '-c:a', 'aac', '-b:a', '320k', '-map_metadata', -1,
           '-metadata', 'title=Order in Chaos', '-video_track_timescale', 60000, '-movie_timescale', 60000,
           '-movflags', '+faststart', NAME)
    ffmpeg('-i', NAME, '-map', '0:v:0', '-c', 'copy', '-video_track_timescale', 60000, '-movie_timescale', 60000,
           '-movflags', '+faststart', SILENT)
    print(WORK / NAME, WORK / SILENT, sep='\n')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--music', type=Path, required=True, help='Greenland by Alex-Productions')
    args = parser.parse_args()
    if not QUADRANT.exists():
        quadrant()
    with ThreadPoolExecutor(2) as pool:
        list(pool.map(encode, range(1, 12)))
    ending()
    join(args.music.resolve())

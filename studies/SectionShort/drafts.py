"""The three 30 fps cuts A, B and C: python drafts.py --music greenland.mp3 [A B C]"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from cuts import plans
from media import HZ, WORK, ffmpeg, looped, pcm, take
from picture import graph, read


def sound(letter, music, frames):
    start = round(plans[letter]['music'] * HZ)
    return looped(pcm(music), start, frames * HZ // 30, round((.24 if letter == 'C' else .34) * HZ))


def encode(job):
    path, shot = job
    n = shot['count']
    ffmpeg('-threads', 4, '-ss', f"{shot['start']/60:.9f}", '-i', take(shot['key']),
           '-vf', graph(shot, n, shot['step'], 30, f'n/{n}', label=False), '-an', '-frames:v', n,
           '-r', 30, '-fps_mode', 'cfr', '-video_track_timescale', 30000, '-c:v', 'libx264', '-preset', 'fast',
           '-crf', 14, '-threads:v', 4, '-pix_fmt', 'yuv420p', '-bf', 3,
           '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709', path)


def make(letter, music):
    shots = read(letter)
    jobs = [(Path(f'{letter}{i:02}.mp4'), shot) for i, shot in enumerate(shots, 1)]
    with ThreadPoolExecutor(2) as pool:
        list(pool.map(encode, jobs))
    frames = sum(shot['count'] for shot in shots)
    audio, parts = Path(f'{letter}.f32le'), Path(f'{letter}.ffconcat')
    audio.write_bytes(sound(letter, music, frames).astype('<f4').tobytes())
    parts.write_text('ffconcat version 1.0\n' + ''.join(f"file '{path}'\n" for path, _ in jobs))
    film = Path(plans[letter]['file'] + '.mp4')
    ffmpeg('-f', 'concat', '-safe', 1, '-auto_convert', 0, '-i', parts, '-f', 'f32le', '-ar', HZ, '-ac', 2, '-i', audio,
           '-map', '0:v:0', '-map', '1:a:0', '-map_metadata', -1, '-metadata', f"title=Order in Chaos | {plans[letter]['name']}",
           '-c:v', 'copy', '-bsf:v', 'h264_metadata=colour_primaries=1:transfer_characteristics=1:matrix_coefficients=1',
           '-color_primaries', 'bt709', '-color_trc', 'bt709', '-colorspace', 'bt709', '-video_track_timescale', 30000,
           '-movie_timescale', 30000, '-c:a', 'aac', '-b:a', '320k', '-movflags', '+faststart', film)
    print(WORK / film)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('cuts', nargs='*', help='A, B, C or several of them (default: all)')
    parser.add_argument('--music', type=Path, required=True, help='Greenland by Alex-Productions')
    args = parser.parse_args()
    for letter in args.cuts or 'ABC':
        make(letter, args.music.resolve())

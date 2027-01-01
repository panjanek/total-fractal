"""The same studies cut to the 85 BPM of Sacred Heart, 28.2 s: python sacred_heart.py --music sacred-heart.mp3"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from media import HZ, WORK, SHOTS, ffmpeg, looped, pcm, take
from picture import graph
from short import CUT, SWAP, X264

NAME = 'order-in-chaos-sacred-heart-1080x1920-60fps.mp4'
BEAT = 60 / 85
FIRST_BEAT = 30                                       # where the excerpt starts in the song
BEATS = [0, 2, 6, 10, 14, 18, 22, 26, 30, 34, 36, 38, 40]
MARKS = [round(b * BEAT * 60) for b in BEATS]         # cuts in frames, each within half a frame of its beat
STARTS = [255, 315, 198, 822, 225, 124, 52, 949, 130, 67, 374, 65]
STEPS = [2, 2, 1, 2, 1, 2, 2, 2, 2, 2, 2, 2]
SEAM = 16                                             # frames of the dissolve back into the first shot


def shot(number, lead=0):
    source, step = CUT[SWAP.get(number, number) - 1], STEPS[number - 1]
    frames = lead or MARKS[number] - MARKS[number - 1]
    start = STARTS[number - 1] - lead * step
    assert 0 <= start and start + (frames - 1) * step < int(SHOTS[source['key']]['frames'])
    # The crop keeps the speed it has in the Greenland cut.
    position = f"({start-source['start']}+{step}*n)/{108 if number == 5 else 288}"
    return ['-threads', 4, '-ss', f'{start/60:.9f}', '-i', take(source['key'])], graph(source, frames, step, 60, position)


def encode(number):
    frames = MARKS[number] - MARKS[number - 1]
    source, filters = shot(number)
    picture = ['-vf', filters]
    if number == 12:
        ahead, filters2 = shot(1, SEAM)
        source += ahead
        picture = ['-filter_complex', f'[0:v]{filters}[last];[1:v]{filters2}[next];[last][next]xfade=transition=fade:'
                   f'duration={SEAM/60:.9f}:offset={(frames-SEAM)/60:.9f},format=yuv420p[out]', '-map', '[out]']
    ffmpeg(*source, *picture, '-an', '-frames:v', frames, '-r', 60, '-fps_mode', 'cfr', '-video_track_timescale', 60000,
           '-movie_timescale', 60000, *X264, '-threads:v', 4, f'S{number:02}.mp4')


def sound(music):
    return looped(pcm(music), round(FIRST_BEAT * BEAT * HZ), MARKS[-1] * HZ // 60, round(BEAT * .5 * HZ)) * 10 ** (-6 / 20)


def join(music):
    audio, parts = Path('sacred.f32le'), Path('sacred.ffconcat')
    audio.write_bytes(sound(music).astype('<f4').tobytes())
    at = [round(m * 1e6 / 60) for m in MARKS]
    parts.write_text('ffconcat version 1.0\n' + ''.join(
        f"file 'S{i:02}.mp4'\nduration {(at[i]-at[i-1])/1e6:.6f}\n" for i in range(1, 13)))
    ffmpeg('-f', 'concat', '-safe', 1, '-auto_convert', 0, '-i', parts, '-f', 'f32le', '-ar', HZ, '-ac', 2, '-i', audio,
           '-map', '0:v:0', '-map', '1:a:0', '-map_metadata', -1, '-metadata', 'title=Order in Chaos', '-metadata',
           'comment=Music: Sacred Heart by Mehul Choudhary (excerpt, level adjusted and looped).',
           '-video_track_timescale', 60000, '-movie_timescale', 60000, '-c:v', 'copy', '-c:a', 'aac', '-b:a', '320k',
           '-movflags', '+faststart', NAME)
    print(WORK / NAME)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--music', type=Path, required=True, help='Sacred Heart by Mehul Choudhary')
    args = parser.parse_args()
    with ThreadPoolExecutor(2) as pool:
        list(pool.map(encode, range(1, 13)))
    join(args.music.resolve())

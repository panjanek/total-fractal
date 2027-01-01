"""Check finished cuts: python verify.py short sacred [--greenland FILE] [--sacred-heart FILE]

Size, frame rate, colour labels, every time stamp, a key frame at every cut, the soundtrack against the song,
steady motion and the join between the last and the first frame.
"""
import argparse
import json
from pathlib import Path

import numpy as np

from media import ffmpeg, pcm, probe, sp


def check(path, cuts, sound):
    frames = cuts[-1]
    streams = probe(path)['streams']
    video = streams[0]
    assert (video['width'], video['height'], video['avg_frame_rate'], video['nb_frames']) == (1080, 1920, '60/1', str(frames))
    assert {video['color_space'], video['color_primaries'], video['color_transfer']} == {'bt709'}
    for stream in streams:
        assert float(stream['start_time']) == 0 and abs(float(stream['duration']) - frames / 60) < 3e-5
    packets = json.loads(sp.check_output(['ffprobe', '-v', 'error', '-select_streams', 'v', '-show_packets', '-show_entries',
                                          'packet=pts,flags', '-of', 'json', path]))['packets']
    assert sorted(p['pts'] for p in packets) == list(range(0, frames * 1000, 1000))
    assert {c * 1000 for c in cuts[:-1]} <= {p['pts'] for p in packets if 'K' in p['flags']}
    match = 'no sound'
    if sound is None:
        assert len(streams) == 1
    else:
        heard = pcm(path)[:len(sound)]
        score = min(np.corrcoef(sound[:, c], heard[:, c])[0, 1] for c in (0, 1))
        assert heard.shape == sound.shape and score > .99 and abs(heard).max() < 1
        match = f'sound matches the song ({score:.4f})'
    small = np.frombuffer(ffmpeg('-i', path, '-map', '0:v:0', '-vf', 'scale=108:192:flags=area', '-fps_mode', 'passthrough',
                                 '-pix_fmt', 'gray', '-f', 'rawvideo', '-', pipe=True), 'u1').reshape(frames, 192, 108)
    small = small.astype('f4')
    motion = abs(np.diff(small, axis=0)).mean((1, 2))
    seam = abs(small[-1] - small[0]).mean()
    assert motion.min() > .15 and small.mean((1, 2)).min() > 3, 'a frozen or black frame'
    assert motion[np.array(cuts[1:-1]) - 1].min() > 6, 'a cut is missing'
    assert seam < 2.5 * max(motion[0], motion[-1]), 'the loop jumps'
    print(f'{path}: {frames} frames, {len(cuts)-1} shots, {match}')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('cuts', nargs='+', choices=['short', 'sacred'])
    parser.add_argument('--greenland', type=Path)
    parser.add_argument('--sacred-heart', type=Path)
    args = parser.parse_args()
    songs = {k: v.resolve() for k, v in vars(args).items() if isinstance(v, Path)}
    if 'short' in args.cuts:
        import short
        cuts = [2 * s['first'] for s in short.CUT] + [2 * sum(s['count'] for s in short.CUT)]
        check(Path(short.NAME), cuts, short.sound('A', songs['greenland'], cuts[-1] // 2))
        check(Path(short.SILENT), cuts, None)
    if 'sacred' in args.cuts:
        import sacred_heart
        check(Path(sacred_heart.NAME), sacred_heart.MARKS, sacred_heart.sound(songs['sacred_heart']))

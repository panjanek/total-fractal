"""Paths, clean 4K takes and FFmpeg helpers shared by the cuts of the section film."""
import csv
import json
import os
from pathlib import Path
import subprocess as sp

import numpy as np

ROOT = Path(__file__).resolve().parents[2]
FILM = ROOT / 'runs/movie8-4k60'          # the finished 4K60 profile of studies/SectionFilm
WORK = ROOT / 'runs/section-short'
HZ = 44100
WORK.mkdir(parents=True, exist_ok=True)
os.chdir(WORK)                            # filter graphs name the title files relative to this folder

with (FILM / 'review/shots.csv').open(encoding='utf-8-sig') as f:
    SHOTS = {int(s['flight']): s for s in csv.DictReader(f) if s['flight']}


def take(key):
    """The clean render of one study, without captions or dissolves."""
    path, = [p for p in (FILM / 'raw').glob(f'{key:02}-*.mp4') if '.part.' not in p.name]
    return path


def local(key, seconds):
    """Frame inside the take for a time on the film's clock, which excludes the 4.8 s opening."""
    frame = round(seconds * 60) - int(SHOTS[key]['first_frame'])
    if not 0 <= frame < int(SHOTS[key]['frames']):
        raise ValueError((key, seconds, frame))
    return frame


def ffmpeg(*args, pipe=False):
    return sp.run(['ffmpeg', '-hide_banner', '-v', 'error', '-y', '-xerror', '-filter_threads', '2',
                   '-filter_complex_threads', '2', *map(str, args)],
                  check=True, stdout=sp.PIPE if pipe else None).stdout


def probe(path):
    return json.loads(sp.check_output(['ffprobe', '-v', 'error', '-show_format', '-show_streams',
                                       '-show_chapters', '-of', 'json', path]))


def pcm(path):
    return np.frombuffer(ffmpeg('-i', path, '-map', '0:a:0', '-ar', HZ, '-ac', 2, '-f', 'f32le', '-', pipe=True),
                         '<f4').reshape(-1, 2)


def looped(song, start, samples, blend):
    """An excerpt whose end blends into the moment just before its start, so a replay has no gap."""
    out = song[start:start + samples].copy()
    t = np.linspace(0, np.pi / 2, blend)[:, None]
    out[-blend:] = np.cos(t) * out[-blend:] + np.sin(t) * song[start - blend:start]
    return out

"""Frame and bar conventions shared by the portrait cuts."""

import json
import subprocess as sp
from pathlib import Path

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
WORK = REPO / "runs" / "billiard-short"
MEDIA = REPO / "runs" / "billiard-film-09-uhd-high" / "raw"
RECIPE = json.loads((HERE / "cuts.json").read_text(encoding="utf-8"))
FPS = 60
BAR = 240 / RECIPE["bpm"]
CUTS = RECIPE["cuts"]
NAMES = {key: spec["name"] for key, spec in CUTS.items()}
NAMES.update({"02": "Three-Flights-02", "final": "Three-Flights-1080x1920-60fps"})


def bars(count):
    return round(count * BAR * FPS)


def template(key):
    return key if key in CUTS else "A"


def layout(key):
    """Round absolute bar boundaries so fractional frames never accumulate."""
    spec = CUTS[template(key)]
    pos = spec["introBars"]
    yield None, 0, bars(pos)
    for shot in spec["shots"]:
        start = bars(pos)
        pos += shot["bars"]
        yield shot, start, bars(pos) - start


def call(args):
    sp.run(["ffmpeg", "-hide_banner", "-v", "error", "-y", *args], check=True)


def probe(file):
    return json.loads(sp.check_output(["ffprobe", "-v", "error", "-show_streams", "-of", "json", file]))[
        "streams"
    ]

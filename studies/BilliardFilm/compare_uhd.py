"""Short, matching 4K60 renders for the two sampling presets. No full-film mode."""

import argparse
import json
import subprocess as sp
import time

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from render import EXE, REPO, SHOTS, high_shot

OUT = REPO / "runs/billiard-film-09-comparison"
# Absolute 60 Hz frame, then native crop origin. Use identical views in each column.
CLOUDS = {
    "doublet": (655, 1790, 880),
    "orchid": (782, 1240, 624),
    "crossing": (660, 1340, 520),
    "nautilus": (404, 1240, 1270),
    "square-nautilus": (422, 1350, 1060),
}
MAPS = {"pearl": (148, 1850, 640), "undertow": (295, 1020, 220), "pinwheel": (257, 150, 510)}
# Smooth 64 x 48 patches, avoiding moving edges in all five frames.
PATCHES = {
    "doublet": [(2180, 916), (1584, 1174), (1616, 338)],
    "orchid": [(1480, 670), (2520, 784), (2810, 1170), (416, 586)],
    "crossing": [(1400, 540), (1550, 670), (1810, 912)],
}


def sample(shot, start, high, reuse):
    profile = "high" if high else "standard"
    clip = OUT / f"{profile}-{shot['id']}-{start}.mp4"
    if not reuse or not clip.exists():
        spec = clip.with_suffix(".json")
        spec.write_text(json.dumps([high_shot(shot) if high else shot]), encoding="utf-8")
        temp = clip.with_suffix(".tmp.mp4")
        begin = time.perf_counter()
        sp.run([EXE, spec, shot["id"], temp, "--range", "3840", "60", str(start), "5"],
               check=True, cwd=REPO)
        temp.replace(clip)
        print(clip.stem, f"{time.perf_counter()-begin:.1f} s")
    return clip


def decode(clip, count, fmt):
    return sp.check_output(["ffmpeg", "-v", "error", "-xerror", "-i", clip, "-frames:v", str(count),
                            "-f", "rawvideo", "-pix_fmt", fmt, "-"])


def grain(clip, patches):
    """Mean residual luma SD after removing a quadratic gradient per patch and frame."""
    data = np.frombuffer(decode(clip, 5, "gray"), dtype=np.uint8).reshape(5, 2160, 3840)
    y, x = np.mgrid[-1:1:48j, -1:1:64j]
    basis = np.stack([np.ones_like(x), x, y, x*y, x*x, y*y]).reshape(6, -1).T
    values = np.vstack([data[:, j:j+48, i:i+64].reshape(5, -1) for i, j in patches]).T
    trend = basis @ np.linalg.lstsq(basis, values, rcond=None)[0]
    return float((values-trend).std(axis=0).mean())


def setting(shot, frame):
    detail = high_shot(shot)
    if "points" not in detail:
        return f"{shot.get('ss', 1)**2} → {detail['ss']**2} samples per pixel"
    # The selected frames are on the final plateau of each count ramp.
    if "deepPoints" in shot:
        assert frame >= shot["rampTo"]*(shot.get("seconds", 8)*60-1)
    standard = shot.get("deepPoints", shot["points"])*shot.get("uhdDeepScale", shot["uhdScale"])
    return f"{standard/1e6:g} → {detail['points']/1e6:g} million points"


def sheet(cases, name, reuse):
    width, height, margin = 536, 216, 16
    image = Image.new("RGB", (2*width+3*margin, 70+(height+48)*len(cases)), "#090f1b")
    pen = ImageDraw.Draw(image)
    title = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 24)
    label = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 19)
    for i, heading in enumerate(("Standard 4K", "High sampling")):
        pen.text((margin+i*(width+margin), 18), heading, font=title, fill=("#cad7e7", "#72e9d8")[i])
    for row, (slug, (frame, left, top)) in enumerate(cases.items()):
        shot = next(s for s in SHOTS if s["id"] == slug)
        dest = 64+(height+48)*row
        pen.text((margin, dest), f"{shot['name']}    /    {setting(shot, frame)}", font=label, fill="#dce6f6")
        for col in (0, 1):
            clip = sample(shot, frame, col, reuse)
            if slug in PATCHES:
                print(clip.stem, f"residual luma SD {grain(clip, PATCHES[slug]):.3f}")
            with Image.frombytes("RGB", (3840, 2160), decode(clip, 1, "rgb24")) as full:
                crop = full.crop((left, top, left+width, top+height))
                image.paste(crop, (margin+col*(width+margin), dest+32))
    image.save(OUT / name)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--reuse", action="store_true", help="Reuse probes from unchanged recipes")
    args = parser.parse_args()
    OUT.mkdir(exist_ok=True, parents=True)
    sheet(CLOUDS, "clouds.png", args.reuse)
    sheet(MAPS, "maps.png", args.reuse)
    print(OUT)

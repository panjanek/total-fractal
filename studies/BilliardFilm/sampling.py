"""Native crops and a split-screen loop for the Doublet launch experiment."""

import argparse
import json
from pathlib import Path
import subprocess as sp

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from render import EXE, GALLERY, REPO, SCALE, SHOTS, WORK

FRAME = 330  # 0:51 in the film, eleven seconds into Doublet at 30 fps
PATCHES = [(1090, 458), (792, 587), (808, 169)]


def roughness(image):
    """Residual luma variation in three smooth regions after removing their gradients."""
    gray = np.asarray(image.convert("L"), dtype="f")
    y, x = np.mgrid[-1:1:48j, -1:1:64j]
    basis = np.array([np.ones_like(x), x, y, x*y, x*x, y*y]).reshape(6, -1).T
    values = []
    for left, top in PATCHES:
        patch = gray[top:top+48, left:left+64].ravel()
        trend = basis @ np.linalg.lstsq(basis, patch, rcond=None)[0]
        values.append(np.std(patch - trend))
    return float(np.mean(values))


def compare():
    shot = next(s for s in SHOTS if s["id"] == "doublet")
    trials = WORK / "trials"
    trials.mkdir(parents=True, exist_ok=True)
    GALLERY.mkdir(parents=True, exist_ok=True)
    tests = [("Draft 05", "r2"), ("Independent random", "random"),
             ("Stratified random", "stratified"), ("Draft 06", shot["pattern"])]
    sheet = Image.new("RGB", (1488, 976), "#090e18")
    pen = ImageDraw.Draw(sheet)
    face = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 24)
    small = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 20)
    for i, (title, pattern) in enumerate(tests):
        config = dict(shot, pattern=pattern, points=9_500_000, splatSigma=.94) if i < 3 else shot
        spec = trials / f"launch-{i}.json"
        spec.write_text(json.dumps([config]), encoding="utf-8")
        path = spec.with_suffix(".png")
        sp.run([EXE, spec, "doublet", path, str(FRAME)], cwd=REPO, check=True)
        x, y = 16+736*(i%2), 8+484*(i//2)
        with Image.open(path) as image:
            sheet.paste(image.crop((600,116,1320,532)), (x,y+56))
            score = roughness(image)
        pen.text((x+4,y+12), title, font=face, fill="#ecf7ff")
        detail = f"{config['points']/1e6:g} M    /    σ {config['splatSigma']:.2f} px"
        pen.text((x+716,y+17), detail, anchor="ra", font=small, fill="#8de5d8")
        print(f"{title}   residual luma SD {score:.3f}")
    sheet.save(GALLERY/"sampling.png")


def motion(previous):
    """Compare without rescaling either image. Both inputs are standalone 1080p takes."""
    if SCALE != 1:
        raise ValueError("This comparison needs native 1080p clips")
    strip = Image.new("RGB", (1920,80), "#090e18")
    pen = ImageDraw.Draw(strip)
    face = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 31)
    for i, title in enumerate(["Draft 05    /    9.5 million points", "Draft 06    /    32 million stratified points"]):
        pen.text((480+960*i,40), title, font=face, fill="#9aecdf", anchor="mm")
    strip.save(WORK/"label.png")
    inputs = []
    for path in (previous, GALLERY/"doublet.mp4"):
        inputs.extend(["-ss", "8.5", "-threads", "3", "-i", path])
    filters = ("[0:v]crop=960:1000:480:40[a];[1:v]crop=960:1000:480:40[b];"
               "[a][b]hstack=shortest=1,pad=1920:1080:0:80[body];[body][2]overlay=0:0")
    sp.run(["ffmpeg", "-y", "-v", "error", *inputs, "-i", WORK/"label.png", "-filter_complex", filters,
            "-an", "-frames:v", "180", "-c:v", "libx264", "-threads", "5", "-crf", "12", "-pix_fmt", "yuv420p",
            "-movflags", "+faststart", GALLERY/"sampling.mp4"], check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--previous", type=Path, help="Optional Draft 05 doublet.mp4 for a split-screen loop")
    args = parser.parse_args()
    compare()
    if args.previous:
        motion(args.previous)

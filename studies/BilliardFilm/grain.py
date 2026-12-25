"""Compare six density settings on the same Three Flights frame at 0:39."""

import argparse
import json
from pathlib import Path
import subprocess as sp

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from render import CLI, GALLERY, HERE, WORK

TRIALS = [(10, None), (40, None), (10, 1.15), (20, 1.05), (20, 1.40), (30, 1.20)]


def compare():
    job = json.loads((HERE / "recipes/stretch.billiard.json").read_text(encoding="utf-8-sig"))
    trials = WORK / "trials"
    trials.mkdir(parents=True, exist_ok=True)
    GALLERY.mkdir(parents=True, exist_ok=True)
    sheet = Image.new("RGB", (1488,874), "#080d17")
    pen = ImageDraw.Draw(sheet)
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 22)
    for j, (count, sigma) in enumerate(TRIALS):
        job["sampling"]["points"] = count*1_000_000
        job["plot"].pop("splatSigma", None)
        if sigma:
            job["plot"]["splatSigma"] = sigma
        else:
            job["plot"]["blur"] = .2
        spec = trials / f"{count}m-{sigma or 'base'}.json"
        spec.write_text(json.dumps(job), encoding="utf-8")
        path = spec.with_suffix(".png")
        sp.run([CLI, "billiard", spec, "--frame", "90", "--out", path, "--overwrite"],
               check=True, stdout=sp.DEVNULL)
        x, y = 12+j%3*492, 14+j//3*430
        with Image.open(path) as im:
            sheet.paste(im.crop((730,176,1210,554)), (x,y+35))
            # Fixed, flat blue region. Edges contribute to this roughness measure.
            patch = np.asarray(im.convert("L"), dtype="f")[390:445,960:1020]
        setting = f"Gaussian {sigma:.2f}" if sigma else ("Draft 04" if not j else "More points")
        pen.text((x+4,y), f"{count}M    /    {setting}", font=font, fill="#9aecdf")
        print(count, setting, "mean luma", round(float(patch.mean()), 2),
              "second difference SD", round(float(np.std(np.diff(patch, n=2, axis=1))), 2))
    sheet.save(GALLERY/"grain.png")


def motion(previous):
    """Compare native 1080p crops without scaling the fine texture."""
    strip = Image.new("RGB", (1920,120), "#080d17")
    pen = ImageDraw.Draw(strip)
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 32)
    for i, label in enumerate(["Draft 04    /    10 million points", "Draft 05    /    30 million points + Gaussian splats"]):
        pen.text((480+960*i,60), label, font=font, fill="#9aecdf", anchor="mm")
    strip.save(WORK/"label.png")
    inputs = []
    for path in (previous, GALLERY/"opening.mp4"):
        inputs.extend(["-ss", "37", "-i", path])
    filters = ("[0:v]crop=960:960:480:0[a];[1:v]crop=960:960:480:0[b];"
               "[a][b]hstack=shortest=1,pad=1920:1080:0:120[body];[body][2]overlay=0:0")
    sp.run(["ffmpeg", "-y", "-v", "error", *inputs, "-i", WORK/"label.png", "-filter_complex", filters,
            "-an", "-frames:v", "90", "-c:v", "libx264", "-threads", "5", "-crf", "12", "-pix_fmt", "yuv420p",
            "-movflags", "+faststart", GALLERY/"grain.mp4"], check=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--previous", type=Path, help="Optional Draft 04 opening.mp4 for a split-screen loop")
    args = parser.parse_args()
    compare()
    if args.previous:
        motion(args.previous)

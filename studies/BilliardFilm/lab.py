"""Short, native clean-master renders for colour and sampling decisions."""

import argparse
import io
import json
from pathlib import Path
import subprocess as sp
import time

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from inset import SIZE, MARGIN, diagram
from tracer import trace
from render import CUT, EXE, REPO, GALLERY, WORK, ENCODER

LAB = GALLERY / "lab"
GRADES = ["opal", "prism", "sunrise", "laguna"]
SCALES = [1, 2, 4]
# Representative 4K frames. Use a longer run for Citadel's nine-frame window.
PROBES = [
    ("doublet", 460, 12, 2), ("orchid", 276, 12, 2),
    ("crossing", 538, 16, 2), ("nautilus", 358, 12, 2),
    ("pearl", 195, 10, 1), ("undertow", 283, 10, 1),
    ("square-orchid", 180, 12, 2), ("square-nautilus", 152, 12, 2),
    ("turning-star", 245, 12, 3), ("pinwheel", 272, 10, 1),
    ("citadel-return", 242, 22, 1), ("glass-marble-end", 324, 12, 3)
]


def sample(shot, path, width, fps, start, length, scale=1, palette=None):
    if path.exists():
        return
    temp = path.with_suffix(".tmp.mp4")
    log = WORK / (path.stem + ".log")
    # Lab multipliers are relative to the draft, independent of production UHD settings.
    spec = WORK / "lab-cut.json"
    shots = json.loads(CUT.read_text(encoding="utf-8-sig"))
    spec.write_text(json.dumps([dict(s, uhdScale=1, uhdDeepScale=1) for s in shots]), encoding="utf-8")
    cmd = [EXE, spec, shot, temp, "--range", str(width), str(fps), str(start), str(length), str(scale)]
    if palette:
        cmd.append(palette)
    print("Rendering", path.name, flush=True)
    t = time.perf_counter()
    with log.open("wb") as out:
        sp.run(cmd, check=True, stdout=out, stderr=sp.STDOUT, cwd=REPO)
    elapsed = time.perf_counter() - t
    info = json.loads(sp.check_output(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_streams",
                                      "-of", "json", temp]))["streams"][0]
    if (info["width"], info["height"], info["r_frame_rate"], int(info["nb_frames"])) != (
            width, width*9//16, f"{fps}/1", length):
        raise ValueError(f"Bad format or duration for {path.name}")
    temp.replace(path)
    measurement = dict(name=path.stem, shot=shot, width=width, fps=fps, start=start, frames=length,
                       scale=scale, seconds=elapsed, ms=round(elapsed*1000/length, 2))
    print(measurement, flush=True)
    with (WORK / "bench.jsonl").open("a", encoding="utf-8") as out:
        print(json.dumps(measurement), file=out)


def colours():
    for grade in GRADES:
        sample("orchid", LAB / (grade + ".mp4"), 1920, 30, 300, 120, 1, grade)


def native():
    for scale in SCALES:
        sample("orchid", LAB / f"orchid-{scale}x.mp4", 3840, 60, 744, 60, scale)


def probes():
    for shot, start, length, scale in PROBES:
        sample(shot, WORK / ("probe-" + shot + ".mp4"), 3840, 60, start, length, scale)


def overlay():
    """Add the live guide to the 2x trial, preserving the original 60 Hz simulation clock."""
    fps, scale, start, length = 60, 2, 744, 60
    shot = next(s for s in json.loads(CUT.read_text(encoding="utf-8-sig")) if s["id"] == "orchid")
    spec = WORK / "native-cut.json"
    target = WORK / "native-tables.json"
    spec.write_text(json.dumps([dict(shot, fps=fps)]), encoding="utf-8")
    sp.run([EXE, spec, "--outlines", target], check=True, cwd=REPO)
    tables = json.loads(target.read_text(encoding="utf-8-sig"))[shot["id"]][:start+length]
    paths = trace(tables, shot["seed"], fps)
    for _ in range(start):
        next(paths)
    width, height = (n*scale for n in SIZE)
    x, y = (n*scale for n in MARGIN)
    tmp = WORK / "guide.tmp.mp4"
    source = LAB / "orchid-2x.mp4"
    cmd = ["ffmpeg", "-v", "error", "-y", "-threads", "4", "-i", source,
           "-f", "rawvideo", "-pixel_format", "rgba", "-video_size", f"{width}x{height}",
           "-framerate", str(fps), "-i", "-", "-filter_complex",
           f"[0:v][1:v]overlay=W-w-{x}:H-h-{y}:shortest=1", "-an", "-frames:v", str(length),
           *ENCODER, "-crf", "14", tmp]
    begin = time.perf_counter()
    with sp.Popen(cmd, stdin=sp.PIPE) as job:
        for table, trail in zip(tables[start:], paths, strict=True):
            job.stdin.write(diagram(shot, table, trail, scale).tobytes())
        job.stdin.close()
        if job.wait():
            raise RuntimeError("Failed to render the native guide")
    print(f"Guide and re-encode, {length} UHD frames in {time.perf_counter()-begin:.2f} s")
    tmp.replace(LAB/"guide.mp4")


def still(name, t):
    image = sp.check_output(["ffmpeg", "-v", "error", "-ss", str(t), "-threads", "3",
                             "-i", LAB / (name+".mp4"), "-frames:v", "1",
                             "-c:v", "png", "-f", "image2pipe", "-"])
    return Image.open(io.BytesIO(image)).convert("RGB")


def colour_grid():
    image = Image.new("RGB", (1488, 938), "#0b111c")
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 23)
    draw = ImageDraw.Draw(image)
    cmd = ["ffmpeg", "-v", "error", "-y"]
    inputs = []
    for i, grade in enumerate(GRADES):
        frame = still(grade, 2.9)
        frame.resize((880,495), Image.Resampling.LANCZOS).save(LAB/(grade+".jpg"), quality=95)
        x, y = 16+736*(i%2), 14+456*(i//2)
        image.paste(frame.resize((720,405), Image.Resampling.LANCZOS), (x,y))
        draw.text((x+4, y+414), grade.title() + ("   /   film" if grade == "prism" else ""), font=font, fill="#dbf9f4")
        cmd.extend(["-threads", "2", "-i", LAB / (grade+".mp4")])
        inputs.append(f"[{i}:v]scale=960:540:flags=lanczos[t{i}]")
    image.save(LAB/"colour.jpg", quality=96, subsampling=0)
    grid = "[t0][t1][t2][t3]xstack=inputs=4:layout=0_0|960_0|0_540|960_540"
    sp.run([*cmd, "-filter_complex", ";".join([*inputs, grid]), "-c:v", "libx264",
            "-threads", "6", "-crf", "14", "-movflags", "+faststart", LAB/"grades.mp4"], check=True)


def density_grid():
    image = Image.new("RGB", (1488, 800), "#0b111c")
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 24)
    draw = ImageDraw.Draw(image)
    crops = []
    for i, scale in enumerate(SCALES):
        name = f"orchid-{scale}x"
        frame = still(name, .5)
        x = 12+i*492
        frame.resize((880,495), Image.Resampling.LANCZOS).save(LAB/(name+".jpg"), quality=95)
        low = frame.crop((1090,710,1570,1050))
        high = frame.crop((2070,825,2550,1165))
        image.paste(low, (x,62))
        image.paste(high, (x,414))
        draw.text((x+4, 15), f"{scale*24.192:.1f} million points", font=font, fill="#dbf9f4")
        crops.append(np.asarray(low.convert("L"), dtype="f"))
    draw.text((16,760), "Orchid    /    4K    /    native pixels at the same camera position",
              font=font, fill="#93b9ce")
    image.save(LAB/"density.png")
    mid = crops[-1][:,1:-1]
    mask = (mid > 45) & (mid < 210)
    print("Midtone roughness in upper crop", [float(np.abs(np.diff(c, n=2, axis=1))[mask].mean()) for c in crops])


def page():
    colour_grid()
    density_grid()
    still("guide", .5).resize((880,495), Image.Resampling.LANCZOS).save(LAB/"guide.jpg", quality=93)
    still("launch", 1.65).resize((880,495), Image.Resampling.LANCZOS).save(LAB/"launch.jpg", quality=93)
    (LAB/"index.html").write_bytes(Path(__file__).with_name("lab.html").read_bytes())


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("tasks", nargs="*", metavar="TASK", help="colours, native, probes, overlay, page")
    LAB.mkdir(parents=True, exist_ok=True)
    tasks = {"colours": colours, "native": native, "probes": probes, "overlay": overlay, "page": page}
    for task in parser.parse_args().tasks or tasks:
        if task not in tasks:
            parser.error(f"Invalid task {task}")
        tasks[task]()

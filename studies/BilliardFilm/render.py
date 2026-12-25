"""Generate cloud masters and composite the explanatory guides at either film resolution."""

import argparse
import json
from pathlib import Path
from math import sin, tau
import os
import sys
import subprocess as sp

from inset import SIZE, MARGIN, caption, diagram
from tracer import trace

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
EXE = HERE / "bin/Release/net8.0-windows/BilliardFilm.exe"
CLI = REPO / "src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe"
CUT = HERE / "recipes/cut.json"
SHOTS = json.loads(CUT.read_text(encoding="utf-8-sig"))
PROFILE = os.environ.get("BILLIARD_PROFILE", "draft")
if PROFILE not in ("draft", "uhd", "smoke"):
    raise ValueError(f"Unknown film profile {PROFILE}")
SCALE = 1 if PROFILE == "draft" else 2
WIDTH, HEIGHT, FPS = 1920*SCALE, 1080*SCALE, 30*SCALE
WORK = REPO / "runs" / ("billiard-film-05" + ("" if SCALE == 1 else "-" + PROFILE))
GALLERY = WORK / "gallery"
OPENING = {"id":"opening", "name":"Three Flights", "seconds":40, "poster":755}
FILM = [OPENING, *SHOTS]
DRAFT = "billiards-draft-05.mp4" if SCALE == 1 else "billiards-05-4k60.mp4"
FADE = 4
ENCODER = ["-c:v", "libx264", "-preset", "medium", "-threads", "6",
           "-pix_fmt", "yuv420p", "-movflags", "+faststart"]


def frames(shot):
    return shot.get("seconds", 8) * FPS


def outlines():
    target = WORK / "tables.json"
    spec = WORK / "outline-cut.json"
    spec.write_text(json.dumps([dict(s, fps=FPS) for s in SHOTS]), encoding="utf-8")
    sp.run([EXE, spec, "--outlines", target], check=True, cwd=REPO)
    return json.loads(target.read_text(encoding="utf-8-sig"))


def source(shot, reuse=False, start=0, length=None):
    out = WORK / "raw" / (shot["id"] + ".mp4")
    if reuse and out.exists():
        return out
    out.parent.mkdir(parents=True, exist_ok=True)
    temp = out.with_suffix(".tmp.mp4")
    sp.run([EXE, CUT, shot["id"], temp, "--range", str(WIDTH), str(FPS), str(start),
            str(frames(shot) if length is None else length)], check=True, cwd=REPO)
    temp.replace(out)
    return out


def composite(shot, original, out, tables, start=0, length=None):
    """For a short probe, advance the guide and title clocks to the same shot time as its master."""
    info = json.loads(sp.check_output(["ffprobe", "-loglevel", "error", "-select_streams", "v:0",
                                      "-show_streams", "-of", "json", original]))["streams"][0]
    n = frames(shot) if length is None else length
    if (info["width"], info["height"], info["r_frame_rate"], int(info["nb_frames"])) != (
            WIDTH, HEIGHT, f"{FPS}/1", n):
        raise ValueError(f"Unexpected source dimensions, rate or duration in {original}")
    tmp = out.with_suffix(".tmp.mp4")
    x, y = (v*SCALE for v in MARGIN)
    w, h = (v*SCALE for v in SIZE)
    label = WORK / (shot["id"] + "-subtitle.png")
    caption(shot["caption"], label, SCALE)
    fade = ""
    if frames(shot) > 8*FPS:
        fade = f",setpts=PTS+{start}/{FPS}/TB,fade=t=out:st=5:d=0.65:alpha=1,setpts=PTS-STARTPTS"
    command = ["ffmpeg", "-y", "-loglevel", "error", "-threads", "4", "-i", original,
               "-f", "rawvideo", "-pixel_format", "rgba", "-video_size", f"{w}x{h}",
               "-framerate", str(FPS), "-i", "-", "-loop", "1", "-framerate", str(FPS), "-i", label, "-filter_complex",
               f"[0:v][1:v]overlay=W-w-{x}:H-h-{y}:shortest=1[inset];"
               f"[2:v]format=rgba{fade}[text];[inset][text]overlay={54*SCALE}:H-h-{46*SCALE}:shortest=1",
               "-an", "-frames:v", str(n), *ENCODER, "-crf", "14", tmp]
    tables = tables[:start+n]
    trails = trace(tables, shot["seed"], FPS)
    for _ in range(start):
        next(trails)
    with sp.Popen(command, stdin=sp.PIPE) as process:
        for table, trail in zip(tables[start:], trails, strict=True):
            process.stdin.write(diagram(shot, table, trail, SCALE).tobytes())
        process.stdin.close()
        if process.wait():
            raise RuntimeError(f"Failed to composite {out}")
    tmp.replace(out)


def stretch(reuse=False, length=None):
    """Match the fixed-stadium explanation to the CLI's moving three-flight surface."""
    spec = HERE / "recipes/stretch.billiard.json"
    job = json.loads(spec.read_text(encoding="utf-8-sig"))
    clip = WORK / "raw/stretch.mp4"
    clip.parent.mkdir(exist_ok=True, parents=True)
    total = job["frames"]*SCALE
    n = total if length is None else length
    if not reuse or not clip.exists():
        sp.run([CLI, "billiard", spec, "--video", clip, "--width", str(WIDTH), "--height", str(HEIGHT),
                "--fps", str(FPS), "--frames", str(total), "--end", str(n),
                "--points", str(job["sampling"]["points"]*SCALE), "--crf", "12", "--overwrite"], check=True)
    tables = []
    for i in range(n):
        u = i/(total-1)
        t = u - job["ease"] * sin(tau*u) / tau
        half = (1-t)*job["table"]["halfLength"] + t*job["to"]["table"]["halfLength"]
        tables.append({"Wall":[1+half, 1, 1, 1], "Obstacles":[]})
    overlay = dict(id="stretch", caption="The pattern changes as the stadium stretches", seconds=4, seed=10)
    composite(overlay, clip, WORK / "stretch.mp4", tables, length=n)


def opening(reuse=False, probe=None):
    stretch(reuse, probe)
    sp.run([sys.executable, HERE.parent / "BilliardIntro/film.py", "--work", WORK, "--scale", str(SCALE),
            *(["--probe", str(probe)] if probe else [])], check=True)


def render(only=None, keep=False, reuse_raw=False):
    GALLERY.mkdir(parents=True, exist_ok=True)
    if (not only or "opening" in only) and not (keep and (GALLERY / "opening.mp4").exists()):
        opening(reuse_raw)
    tables = outlines()
    for shot in SHOTS:
        name = shot["id"]
        out = GALLERY / (name + ".mp4")
        if (only and name not in only) or (keep and out.exists()):
            continue
        print("Rendering", name, flush=True)
        composite(shot, source(shot, reuse_raw), out, tables[name])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", nargs="+", choices=[s["id"] for s in FILM])
    parser.add_argument("--reuse-raw", action="store_true", help="Reuse matching clean masters in raw/")
    parser.add_argument("--keep", action="store_true", help="Resume a partial render with unchanged settings")
    args = parser.parse_args()
    render(args.only, args.keep, args.reuse_raw)

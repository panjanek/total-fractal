"""Render clean sources or use the original gallery masters, then composite the live insets."""

import argparse
import json
from pathlib import Path
from math import sin, tau
import sys
import subprocess as sp

from inset import SIZE, MARGIN, caption, diagram
from tracer import trace

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
EXE = HERE / "bin/Release/net8.0-windows/BilliardFilm.exe"
CUT = HERE / "recipes/cut.json"
SHOTS = json.loads(CUT.read_text(encoding="utf-8-sig"))
WORK = REPO / "runs/billiard-film-04"
GALLERY = WORK / "gallery"
FPS = 30
OPENING = {"id":"opening", "name":"Three Flights", "seconds":40, "poster":755}
FILM = [OPENING, *SHOTS]
DRAFT = "billiards-draft-04.mp4"
FADE = 4
ENCODER = ["-c:v", "libx264", "-preset", "medium", "-threads", "6",
           "-pix_fmt", "yuv420p", "-movflags", "+faststart"]


def frames(shot):
    return shot.get("seconds", 8) * FPS


def outlines():
    target = WORK / "tables.json"
    sp.run([EXE, CUT, "--outlines", target], check=True, cwd=REPO)
    return json.loads(target.read_text(encoding="utf-8-sig"))


def source(shot, originals, reuse=False):
    # Only use previous renders for the unchanged takes. Render all new colours from physics.
    if originals and shot["kind"] == "stadium" and not shot.get("points") and frames(shot) == 240:
        return originals / (shot["source"] + ".mp4"), 0
    if originals and shot["kind"] == "bounce":
        name = shot["source"]
        directory = "square-orchid-orbit" if name == "square-orchid" else "rounded-corners"
        return originals / directory / (name + "-56.mp4"), shot["start"]
    out = WORK / "raw" / (shot["id"] + ".mp4")
    if reuse and out.exists():
        return out, 0
    out.parent.mkdir(parents=True, exist_ok=True)
    temp = out.with_suffix(".tmp.mp4")
    sp.run([EXE, CUT, shot["id"], temp], check=True, cwd=REPO)
    temp.replace(out)
    return out, 0


def composite(shot, original, start, out, tables):
    info = json.loads(sp.check_output(["ffprobe", "-loglevel", "error", "-select_streams", "v:0",
                                      "-show_streams", "-of", "json", original]))["streams"][0]
    n = frames(shot)
    if (info["width"], info["height"], info["r_frame_rate"]) != (1920, 1080, "30/1") or int(info["nb_frames"]) < n+start:
        raise ValueError(f"Unexpected source dimensions, rate or duration in {original}")
    tmp = out.with_suffix(".tmp.mp4")
    x, y = MARGIN
    label = WORK / (shot["id"] + "-subtitle.png")
    caption(shot["caption"], label)
    fade = ",fade=t=out:st=5:d=0.65:alpha=1" if n > 8*FPS else ""
    command = ["ffmpeg", "-y", "-loglevel", "error", "-ss", str(start / FPS), "-threads", "4", "-i", original,
               "-f", "rawvideo", "-pixel_format", "rgba", "-video_size", f"{SIZE[0]}x{SIZE[1]}",
               "-framerate", str(FPS), "-i", "-", "-loop", "1", "-framerate", str(FPS), "-i", label, "-filter_complex",
               f"[0:v][1:v]overlay=W-w-{x}:H-h-{y}:shortest=1[inset];"
               f"[2:v]format=rgba{fade}[text];[inset][text]overlay=54:H-h-46:shortest=1", "-an", "-frames:v", str(n),
               *ENCODER, "-crf", "14", tmp]
    with sp.Popen(command, stdin=sp.PIPE) as process:
        for table, trail in zip(tables, trace(tables, shot["seed"]), strict=True):
            process.stdin.write(diagram(shot, table, trail).tobytes())
        process.stdin.close()
        if process.wait():
            raise RuntimeError(f"Failed to composite {out}")
    tmp.replace(out)


def stretch(reuse=False):
    """Match the fixed-stadium explanation to the CLI's moving three-flight surface."""
    spec = HERE / "recipes/stretch.billiard.json"
    job = json.loads(spec.read_text(encoding="utf-8-sig"))
    clip = WORK / "raw/stretch.mp4"
    clip.parent.mkdir(exist_ok=True, parents=True)
    cli = REPO / "src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe"
    if not reuse or not clip.exists():
        sp.run([cli, "billiard", spec, "--video", clip, "--crf", "12", "--overwrite"], check=True)
    tables = []
    for i in range(job["frames"]):
        u = i/(job["frames"]-1)
        t = u - job["ease"] * sin(tau*u) / tau
        half = (1-t)*job["table"]["halfLength"] + t*job["to"]["table"]["halfLength"]
        tables.append({"Wall":[1+half, 1, 1, 1], "Obstacles":[]})
    overlay = dict(id="stretch", caption="The pattern changes as the stadium stretches", seconds=4, seed=10)
    composite(overlay, clip, 0, WORK / "stretch.mp4", tables)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--originals", type=Path, help="Optional original billiards-cli-1080p directory")
    parser.add_argument("--only", nargs="+", choices=[s["id"] for s in FILM])
    parser.add_argument("--reuse-raw", action="store_true", help="Reuse matching clean masters in raw/")
    parser.add_argument("--keep", action="store_true", help="Resume a partial render with unchanged settings")
    args = parser.parse_args()
    GALLERY.mkdir(parents=True, exist_ok=True)
    if (not args.only or "opening" in args.only) and not (args.keep and (GALLERY / "opening.mp4").exists()):
        stretch(args.reuse_raw)
        sp.run([sys.executable, HERE.parent / "BilliardIntro/film.py"], check=True)
    tables = outlines()
    for shot in SHOTS:
        name = shot["id"]
        out = GALLERY / (name + ".mp4")
        if (args.only and name not in args.only) or (args.keep and out.exists()):
            continue
        print("Rendering", name, flush=True)
        composite(shot, *source(shot, args.originals, args.reuse_raw), out, tables[name])


if __name__ == "__main__":
    main()

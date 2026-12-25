"""Decode the draft, compare it with the edited clips, and check the local soundtrack."""

import argparse
import json
from pathlib import Path
import subprocess as sp

import numpy as np

from edit import check_video, stream
from gallery import rows
from render import DRAFT, FADE, FILM, FPS, GALLERY, OPENING, SHOTS, frames


def audio(path):
    raw = sp.check_output(["ffmpeg", "-v", "error", "-xerror", "-i", path, "-vn",
                           "-ar", "12000", "-ac", "1", "-f", "f32le", "-"])
    return np.frombuffer(raw, "<f4")


def pictures(path, *args, width=240, height=134):
    raw = sp.check_output(["ffmpeg", "-v", "error", "-xerror", "-threads", "5", *args, "-i", path,
                           "-an", "-vf", f"scale={width}:{height}:flags=area,format=gray", "-fps_mode", "passthrough",
                           "-f", "rawvideo", "-"])
    return np.frombuffer(raw, np.uint8).reshape(-1, height, width)


def compare_citadel(previous):
    """Match the rounding range of the original 14 s study. Includes actual motion."""
    def changes(y):
        # Exclude the guide, then normalise rapid luma changes by overall contrast.
        field = y[:, :, :400].astype("f")
        return np.abs(np.diff(field, n=2, axis=0)).mean() / field.std()

    old = pictures(previous, width=480, height=270)
    if len(old) != 420:
        raise ValueError("Expected the original 420-frame Citadel")
    t = np.linspace(0, 1, len(old))
    radius = .74 + (.993 - .74) * (t - .74 * np.sin(2*np.pi*t) / (2*np.pi))
    for shot in SHOTS:
        name = shot["id"]
        if not name.startswith("citadel"):
            continue
        match = (radius >= shot["a"]) & (radius <= shot["b"])
        current = pictures(GALLERY / (name + ".mp4"), width=480, height=270)
        ratio = changes(current) / changes(old[match])
        print(f"{name} change in rapid luma variation {ratio - 1:+.1%}")


def verify(music):
    film = GALLERY / DRAFT
    total = sum(map(frames, FILM)) + FADE*FPS
    check_video(film, total)
    v, a = stream(film)
    for s in (v, a):
        if float(s["start_time"]) != 0 or abs(float(s["duration"]) - total/FPS) > .001:
            raise ValueError(f"Bad start or duration in {s['codec_name']}")
    if a["codec_name"] != "aac" or a["sample_rate"] != "48000" or a["channels"] != 2:
        raise ValueError("Expected stereo 48 kHz AAC")
    data = (GALLERY / "index.html").read_text(encoding="utf-8").split("const shots = ")[1].split(";\n")[0]
    if json.loads(data) != list(rows()):
        raise ValueError("Gallery does not match the current edit")

    y = pictures(film)
    if len(y) != total or y[-1].max() > 5 or y[:-FPS].max((1, 2)).min() < 15:
        raise ValueError("Unexpected frame count, blank frames or missing fade")
    for row, shot in zip(rows(), FILM, strict=True):
        name = shot["id"]
        clip = GALLERY / (name + ".mp4")
        check_video(clip, frames(shot))
        if len(stream(clip)) != 1:
            raise ValueError(f"Expected just one video track in {clip}")
        for suffix in (".jpg", "-sm.jpg"):
            if not (GALLERY / (name + suffix)).is_file():
                raise FileNotFoundError(name + suffix)
        start = row["start"] * FPS
        # Compare actual pixels, including the first frame directly on each edit.
        # The coda's first second is re-encoded for the final fade to black.
        first = pictures(clip, "-t", "1")
        delta = np.abs(first.astype("f") - y[start:start+FPS]).mean((1, 2))
        if delta.max() > (1 if shot is SHOTS[-1] else 0):
            raise ValueError(f"Unexpected frames at {name}, worst difference {delta.max():.4f}")
        if shot is OPENING:
            if frames(shot) != 40*FPS or min(y[i*FPS, 6:20].max() for i in (2,6,11,14)) < 100:
                raise ValueError("Check opening length and titles")
            continue
        if frames(shot) not in (8*FPS, 16*FPS) or start % (8*FPS):
            raise ValueError(f"Off-grid study {name}")
        sample = y[start+shot["poster"]*FPS//30, 103:129, 192:234]
        if y[start+2*FPS, 121:128, 9:102].max() < 100:
            raise ValueError(f"Unreadable subtitle in {name}")
        if "guideFade" in shot:
            # At seven seconds the sphere should be free of both overlays.
            raw = pictures(GALLERY.parent / "raw" / clip.name, "-ss", "5", "-t", "3")
            difference = np.abs(raw.astype("f") - y[start+5*FPS:start+8*FPS])
            if difference[:FPS, 120:128, 7:178].mean() > 2:
                raise ValueError(f"Check the caption fade in {name}")
            diff = difference[2*FPS:].mean(axis=0)
            if diff[103:129, 192:234].mean() > 2 or diff[120:128, 7:178].mean() > 2:
                raise ValueError(f"Check the coda overlays in {name}")
        if frames(shot) > 8*FPS:
            # At seven seconds the text region should match the clean master.
            bare = pictures(GALLERY.parent / "raw" / clip.name, "-ss", "7", "-t", "1")
            delta = bare[:, 120:128, 7:178].astype("f") - y[start+7*FPS:start+8*FPS, 120:128, 7:178]
            if np.mean(np.abs(delta)) > 2:
                raise ValueError(f"Check subtitle fade in {name}")
        if sample.max() < 42:
            raise ValueError(f"Missing lower-right diagram in {name}")
    levels = y[-FADE*FPS:].mean((1,2))
    if np.max(np.diff(levels)) > .2 or levels[-1] > .2:
        raise ValueError("Unexpected change in final fade")
    print(f"Checked {len(FILM)} cuts and {total} frames including diagrams and fade")

    original, scored = audio(music), audio(film)
    if len(original) != total * 12000 // FPS or abs(len(original) - len(scored)) >= 300:
        raise ValueError("Recording length changed")
    n = min(len(original), len(scored))
    original, scored = original[:n], scored[:n]
    gain = 20 * np.log10(np.linalg.norm(scored) / np.linalg.norm(original))
    # Compare every four seconds at the same sample offset to catch cumulative drift.
    blocks = np.array_split(np.stack([original, scored]), total // (4*FPS), axis=1)
    worst = min(np.corrcoef(pair)[0, 1] for pair in blocks)
    if not (.98 < worst <= 1 and -3.1 < gain < -2.9):
        raise ValueError(f"Unexpected audio match {worst:.5f} or gain {gain:.2f} dB")
    print(f"Audio OK at {gain:.2f} dB relative to source, lowest 4 s correlation {worst:.5f}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("music", type=Path)
    parser.add_argument("--previous-citadel", type=Path, help="Optional original 14 s Citadel MP4")
    args = parser.parse_args()
    verify(args.music)
    if args.previous_citadel:
        compare_citadel(args.previous_citadel)

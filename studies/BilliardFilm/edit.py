"""Edit the 40-second opening and 12 silent studies to the local soundtrack."""

import argparse
import json
from pathlib import Path
import subprocess as sp

from render import WIDTH, HEIGHT, DRAFT, ENCODER, FADE, FILM, FPS, GALLERY, WORK, frames
from rhythm import measure


def stream(path):
    data = sp.check_output(["ffprobe", "-loglevel", "error", "-show_streams", "-of", "json", path])
    return json.loads(data)["streams"]


def check_video(path, n):
    [v] = [s for s in stream(path) if s["codec_type"] == "video"]
    if (v["width"], v["height"], v["codec_name"], v["pix_fmt"], v["r_frame_rate"], int(v["nb_frames"])) != (
            WIDTH, HEIGHT, "h264", "yuv420p", f"{FPS}/1", n):
        raise ValueError(f"Unexpected video format or frame count for {path}")


def assemble(music):
    report = measure(music)
    duration = sum(map(frames, FILM)) / FPS + FADE
    if (abs(report["seconds"] - duration) > .01 or abs(report["pulse_hz"] - 1) > .01
            or report["group_seconds"] != 4):
        raise ValueError(f"Check the cut against this recording. Measured {report}")
    (WORK / "rhythm.json").write_text(json.dumps(report, indent=2))
    parts, markers = [], []
    start = 0
    for shot in FILM:
        n = frames(shot)
        path = GALLERY / (shot["id"] + ".mp4")
        check_video(path, n)
        seconds = start // FPS
        markers.append(f"{seconds//60}:{seconds%60:02} {shot['name']}")
        start += n
        if shot is FILM[-1]:
            # Fade the annotations before the last downbeat. Only the sphere remains
            # during the four seconds of reverb following the final eight-second take.
            end = WORK / "end.mp4"
            bare = WORK / "raw" / path.name
            stop = n/FPS
            dissolve = (f"[0:v][1:v]blend=all_expr='A+(B-A)*clip((T-{stop-.75})/.70,0,1)',"
                        f"tpad=stop_mode=clone:stop={FADE*FPS},fade=out:st={stop}:d={FADE-.1}")
            sp.run(["ffmpeg", "-y", "-loglevel", "error", "-i", path, "-i", bare,
                    "-an", "-filter_complex", dissolve, *ENCODER, "-crf", "13", end], check=True)
            start += FADE*FPS
            check_video(end, n+FADE*FPS)
            path = end
        parts.append("file '" + path.relative_to(WORK).as_posix() + "'")
    playlist = WORK / "cut.ffconcat"
    playlist.write_text("ffconcat version 1.0\n" + "\n".join(parts) + "\n", encoding="utf-8")
    (GALLERY / "timings.txt").write_text("\n".join(markers) + "\n", encoding="utf-8")
    # H.264 edits on keyframes keep the gallery quality through the final mux.
    out = GALLERY / DRAFT
    temp = WORK / "draft.tmp.mp4"
    sp.run(["ffmpeg", "-y", "-loglevel", "error", "-f", "concat", "-safe", "1", "-i", playlist,
            "-i", music, "-map", "0:v:0", "-map", "1:a:0", "-map_metadata", "-1",
            "-metadata", "title=Billiards in Motion", "-metadata", "comment=Music by Nico Staf, Interstellar Mood",
            "-c:v", "copy", "-c:a", "aac", "-b:a", "320k", "-ar", "48000", "-af", "volume=-3dB",
            "-movflags", "+faststart", temp], check=True)
    check_video(temp, start)
    temp.replace(out)
    print(out, report)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("music", type=Path)
    assemble(parser.parse_args().music)

"""Verify every video timestamp and decode both streams before publishing."""

import argparse
import subprocess as sp
from pathlib import Path

from settings import FPS, NAMES, WORK, call, layout, probe


def verify(path, jobs):
    count = sum(j[-1] for j in jobs)
    v, a = probe(path)[:2]
    assert (v["width"], v["height"], v["r_frame_rate"], v["nb_frames"]) == (1080, 1920, "60/1", str(count))
    assert (v["codec_name"], v["pix_fmt"], v["color_space"]) == ("h264", "yuv420p", "bt709")
    assert (a["codec_name"], a["channels"], a["sample_rate"]) == ("aac", 2, "48000")
    assert all(abs(float(s["duration"]) - count / FPS) < 0.001 for s in (v, a))
    packets = sp.check_output(
        [
            "ffprobe",
            "-v",
            "error",
            "-select_streams",
            "v",
            "-show_entries",
            "packet=pts,flags",
            "-of",
            "csv=p=0",
            path,
        ],
        text=True,
    )
    pts = {int(line.split(",")[0]): line.split(",")[1] for line in packets.splitlines()}
    assert v["time_base"] == "1/60000"
    assert sorted(pts) == list(range(0, count * 1000, 1000))
    assert all("K" in pts[start * 1000] for _, start, _ in jobs)
    call(["-xerror", "-i", path, "-f", "null", "-"])
    print(count, "frames. Timing, cuts and audio verified.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cut", choices=NAMES, default="final")
    parser.add_argument("--video", type=Path)
    args = parser.parse_args()
    verify(args.video or WORK / (NAMES[args.cut] + ".mp4"), list(layout(args.cut)))

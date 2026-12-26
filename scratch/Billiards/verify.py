"""Check the full-size Square Orchid clips and their comparison."""

import json
import subprocess as sp
from pathlib import Path

import numpy as np

p = Path(__file__).resolve().parents[2] / "runs/billiards-lab"
for size in ("30", "56", "78", "comparison"):
    v = (p if size == "comparison" else p / "renders") / f"square-orchid-{size}.mp4"
    meta = json.loads(
        sp.check_output(["ffprobe", "-loglevel", "error", "-show_streams", "-of", "json", v])
    )["streams"][0]
    assert (
        meta["width"],
        meta["height"],
        meta["r_frame_rate"],
        meta["nb_frames"],
        float(meta["duration"]),
    ) == (1920, 1080, "30/1", "900", 30.0)
    if size != "comparison":
        data = np.genfromtxt(v.with_suffix(".csv"), delimiter=",", skip_header=1)
        assert len(data) == 900
        assert np.allclose(data[:, 0], np.arange(900))
        assert np.allclose(np.diff(data[:, 3]), 0.4)
        assert data[:151, 1:3].max() == data[:151, 1:3].min() == 0
        assert abs(data[:, 1:3]).max() + int(size) / 100 < 1
        assert np.linalg.norm(data[-1, 1:3]) < 1e-4
        assert data[:, 4].min() > 5
        turns = []
        for k in range(1, 3):
            ds = np.diff(data[:, k])
            active = np.where(abs(ds) > 1.0e-10)[0]
            turns.extend((1 + active[:-1][ds[active[1:]] * ds[active[:-1]] < 0]).tolist())
        assert len(turns) == 5
        print(
            "size",
            size,
            "nearest bounce frames",
            sorted(turns),
            "min vertical margin",
            int(data[:, 4].min()),
        )
    buf = sp.check_output(
        [
            "ffmpeg",
            "-loglevel",
            "error",
            "-xerror",
            "-i",
            v,
            "-vf",
            "scale=240:134:flags=area",
            "-pix_fmt",
            "gray",
            "-f",
            "rawvideo",
            "-",
        ]
    )
    frames = np.frombuffer(buf, np.uint8).reshape((900, 134, 240))
    assert frames[:, 22:94, :].max(axis=(1, 2)).min() > 95
    if size != "comparison":
        assert np.max(frames[:, :, [0, 50, 189, 239]]) < 25
        assert np.max(frames[:, [0, -1], :]) < 25
    diff = np.abs(np.diff(frames.astype("i2"), axis=0, append=frames[:1])).mean(axis=(1, 2))
    print(
        v.name,
        "min, median, max, loop delta",
        np.round([diff.min(), np.median(diff), diff.max(), diff[-1]], 3),
        flush=True,
    )
    assert diff.min() > 0 and diff[-1] < 3 * np.median(diff)
    time = "15.70" if size == "comparison" else "3.2"
    sp.run(
        [
            "ffmpeg",
            "-y",
            "-loglevel",
            "error",
            "-ss",
            time,
            "-i",
            v,
            "-frames:v",
            "1",
            "-pix_fmt",
            "yuvj444p",
            "-q:v",
            "1",
            p / (v.stem + ".jpg"),
        ],
        check=True,
    )

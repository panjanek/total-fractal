"""Build the Three Flights short or an earlier cut from the clean 4K60 studies."""

import argparse
import subprocess as sp
from pathlib import Path

import numpy as np
from settings import (
    CUTS,
    FPS,
    MEDIA,
    NAMES,
    RECIPE,
    WORK,
    call,
    layout,
    probe,
    template,
)

# A single lossy encode at delivery, after portrait framing and any title work.
LOSSLESS = [
    "-an",
    "-c:v",
    "libx264",
    "-preset",
    "ultrafast",
    "-threads",
    "5",
    "-qp",
    "0",
    "-pix_fmt",
    "yuv420p",
    "-colorspace",
    "bt709",
    "-color_primaries",
    "bt709",
    "-color_trc",
    "bt709",
    "-video_track_timescale",
    "60000",
]


def scale(width, height):
    return f"scale={width}:{height}:flags=lanczos+accurate_rnd:in_color_matrix=bt601:out_color_matrix=bt709"


def framing(mode):
    if mode in ("cw", "ccw", "marble", "quiet", "snap"):
        # Landscape studies without a preferred up direction can use the entire 4K field.
        return scale(1920, 1080) + ",transpose=" + ("cclock" if mode == "ccw" else "clock")
    if mode in ["gate", "whole"]:
        crop, h = (2320, 1004) if mode == "gate" else (2152, 1084)
        t = (1920 - h) // 2
        return (
            f"crop={crop}:2160,"
            + scale(1080, h)
            + f",pad=1080:1920:0:{t},fillborders=top={t}:bottom={t}:mode=smear"
        )
    if mode == "prism":
        return (
            "split=3[l][c][r];[l]crop=400:2160:1040:0," + scale(356, 1920) + "[left];"
            "[c]crop=400:2160:1720:0," + scale(356, 1920) + "[mid];"
            "[r]crop=400:2160:2400:0," + scale(356, 1920) + "[right];"
            "[left][mid][right]xstack=inputs=3:layout=0_0|362_0|724_0:fill=0x010512"
        )
    if mode in ("close", "tight"):
        return "crop=1216:2160," + scale(1080, 1920)
    raise ValueError(mode)


def preflight(media, jobs):
    for shot, _, count in jobs[1:]:
        framing(shot["view"])
        file = media / (shot["source"] + ".mp4")
        if not file.is_file():
            raise FileNotFoundError(f"Generate the clean BilliardFilm masters first. Missing {file}")
        stream = probe(file)[0]
        if (stream["width"], stream["height"], stream["r_frame_rate"]) != (3840, 2160, "60/1"):
            raise ValueError(f"Expected a clean 3840 × 2160 60 fps source in {file}")
        a, b = shot["inFrame"], shot["endFrame"]
        # A rounded bar boundary can add one output frame (Nautilus in B).
        # The filter below pads the final frame if retiming falls short.
        if not 0 <= a < b <= int(stream["nb_frames"]) or not 0 < count <= b - a + 1:
            raise ValueError(f"Invalid source interval for {file}")


def segment(media, shot, n, target):
    a, b = shot["inFrame"], shot["endFrame"]
    mode = shot["view"]
    filt = f"trim=start_frame={a}:end_frame={b},setpts=(PTS-STARTPTS)*{n}/{b - a},fps=60:round=near,tpad=stop_mode=clone:stop=1,trim=end_frame={n},"
    filt += framing(mode) + ",setsar=1,format=yuv420p"
    if mode == "quiet":
        filt += f",fade=out:s={n - 48}:n=48"
    call(
        [
            "-threads",
            "5",
            "-i",
            media / (shot["source"] + ".mp4"),
            "-filter_complex_threads",
            "4",
            "-filter_complex",
            filt,
            "-frames:v",
            str(n),
            *LOSSLESS,
            target,
        ]
    )


def intro(key, count, first, target):
    from opening import Aligned, Intro, Revision, Studio

    if key == "final":
        anim = Aligned(Studio)
    elif key == "02":
        anim = Revision()
    else:
        anim = Intro()
    size = anim.s.scale
    w, h = 1080 * size, 1920 * size
    flags = "flags=lanczos+accurate_rnd:"
    data = sp.check_output(
        [
            "ffmpeg",
            "-v",
            "error",
            "-i",
            first,
            "-frames:v",
            "1",
            "-vf",
            f"scale={w}:{h}:{flags}in_color_matrix=bt709",
            "-pix_fmt",
            "rgba",
            "-f",
            "rawvideo",
            "-",
        ]
    )
    anim.target = np.frombuffer(data, dtype=np.uint8).reshape((h, w, 4))
    vf = "scale=1080:1920:flags=lanczos+accurate_rnd+full_chroma_inp:out_color_matrix=bt709:out_range=tv,format=yuv420p,setsar=1"
    cmd = [
        "ffmpeg",
        "-loglevel",
        "error",
        "-y",
        "-f",
        "rawvideo",
        "-pixel_format",
        "rgba",
        "-video_size",
        f"{w}x{h}",
        "-framerate",
        str(FPS),
        "-i",
        "-",
        "-filter_threads",
        "6",
        "-vf",
        vf,
        *LOSSLESS,
        target,
    ]
    with sp.Popen(cmd, stdin=sp.PIPE) as job:
        with job.stdin as stream:
            for i in range(count):
                stream.write(memoryview(anim.draw(template(key), i, count)))
        if job.wait():
            raise RuntimeError("Opening encode failed")


def encode(key, jobs, parts, track, dest):
    listing = parts[0].parent / "shots.ffconcat"
    for path, (_, _, n) in zip(parts, jobs, strict=True):
        stream = probe(path)[0]
        if int(stream["nb_frames"]) != n or stream["r_frame_rate"] != "60/1":
            raise ValueError(f"Check frame count in {path}")
    listing.write_text(
        "ffconcat version 1.0\n"
        + "".join(
            f"file '{p.name}'\nduration {n / FPS:.9f}\n" for p, (_, _, n) in zip(parts, jobs, strict=True)
        )
    )
    duration = sum(j[-1] for j in jobs) / FPS
    outtime = CUTS[template(key)]["fadeOut"]
    af = f"atrim=start={RECIPE['start']}:duration={duration:.9f},asetpts=PTS-STARTPTS,aresample=48000,afade=in:st=0:d=0.009,afade=out:st={duration - outtime:.7f}:d={outtime},volume=-0.7dB"
    starts = ",".join(f"{j[1] / FPS:.8f}" for j in jobs)
    final = key == "final"
    settings = [
        "-c:v",
        "libx264",
        "-preset",
        "slow" if final else "veryfast",
        "-crf",
        "10" if final else "15",
        "-profile:v",
        "high",
        "-level:v",
        "4.2",
        "-threads",
        "12",
        "-refs",
        "4",
        "-g",
        "120",
        "-bf",
        "3",
        "-keyint_min",
        "1",
        "-sc_threshold",
        "0",
        "-force_key_frames",
        starts,
        "-maxrate",
        "60000k",
        "-bufsize",
        "75000k",
        "-x264-params",
        "aq-mode=3:aq-strength=0.85:colorprim=bt709:transfer=bt709:colormatrix=bt709",
        "-pix_fmt",
        "yuv420p",
        "-colorspace",
        "bt709",
        "-color_range",
        "tv",
        "-color_primaries",
        "bt709",
        "-color_trc",
        "bt709",
        "-fps_mode",
        "cfr",
        "-r",
        "60",
        "-video_track_timescale",
        "60000",
        "-movflags",
        "+faststart",
        "-af",
        af,
        "-c:a",
        "aac",
        "-b:a",
        "256k",
        "-metadata",
        "title=Three Flights" if final else f"title={NAMES[key]}",
    ]
    call(
        [
            "-threads",
            "5",
            "-f",
            "concat",
            "-safe",
            "0",
            "-i",
            listing,
            "-i",
            track,
            "-map",
            "0:v:0",
            "-map",
            "1:a:0",
            *settings,
            dest,
        ]
    )


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cut", choices=NAMES, default="final")
    parser.add_argument("--music", type=Path, help="Local Run by KV recording")
    parser.add_argument("--media", type=Path, default=MEDIA)
    parser.add_argument(
        "--check", action="store_true", help="Check the edit and 4K sources without rendering"
    )
    args = parser.parse_args()
    key = args.cut
    jobs = list(layout(key))
    total = sum(j[-1] for j in jobs)
    preflight(args.media, jobs)
    print(key, len(jobs), "shots", total, "frames", total / FPS, "seconds")
    if args.check:
        return
    if not args.music or not args.music.is_file():
        parser.error("Provide the local soundtrack with --music")
    streams = probe(args.music)
    if not any(
        s["codec_type"] == "audio" and float(s["duration"]) >= RECIPE["start"] + total / FPS
        for s in streams
    ):
        parser.error("Recording too short for the selected cut")
    base = WORK / key
    base.mkdir(exist_ok=True, parents=True)
    parts = [base / f"{i:02}.mp4" for i in range(len(jobs))]
    for (shot, start, n), target in zip(jobs[1:], parts[1:], strict=True):
        print(start, shot["source"], n, flush=True)
        segment(args.media, shot, n, target)
    if key == "C":
        from loop import finish

        target = base / "loop.mp4"
        finish(parts[-1], target, jobs[-1][-1], LOSSLESS)
        parts[-1] = target
    print("Opening", flush=True)
    intro(key, jobs[0][-1], parts[1], parts[0])
    tmp = base / "edit.mp4"
    print("Encoding", flush=True)
    encode(key, jobs, parts, args.music, tmp)
    from verify import verify

    verify(tmp, jobs)
    dest = WORK / (NAMES[key] + ".mp4")
    tmp.replace(dest)
    print(dest)


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""Cut a vertical 9:16 short (1080x1920) from a reel's rendered clips, to a stretch of its music.

    python examples/short/make_short.py examples/short/v1-drop-dive.short.json [more.short.json ...]
           [--scale 0.5] [--out DIR] [--board-only] [--profile 4k60 --fps 60]

Nothing is rendered here: the shots come from the clips `tfractal reel` left in its work folder.

Sources, per shot ("src"):
  "fhd"       (default) the reel clip <work>/<clip>_<profile>.mp4, the whole 1920x1080 frame turned a quarter
              ("rotate": "cw", the default, or "ccw") - exactly 1080x1920, no scaling.
  "portrait"  <portraitDir>/<clip>_portrait.mp4, a 1080x1920 render of the take from the reel's own bake:
                  tfractal take <work>/<clip>.take.json --frozen --bake <work>/<clip>.bake.json
                      --profile fhd30 --profiles examples/reels/profiles.json --width 1080 --height 1920
                      --video <portraitDir>/<clip>_portrait.mp4
              Framing keeps the half-height, so this is the middle vertical band of the reel frame at full
              resolution, for the cost of a 1080p frame. Use it for takes whose subject stands upright.
              When the reel clip's own band is at least as wide as the short (1215x2160 in a 4K clip), the
              band is cut from the clip instead and no portrait render is needed.
  "band"      the middle vertical band (608x1080 of a 1080p clip, "x" its centre as a fraction of the width,
              default 0.5) of the reel clip, scaled to the short's size (up 1.78x from 1080p: a quick stand-in
              before a portrait render; down from 4K).
Clips of any size work: a 4K reel's frames are turned and scaled down to 1080x1920 (--profile 4k60 --fps 60;
"t" stays in seconds, so the same compositions cut the same moments at 60 fps; flashes and dissolves keep
their length in seconds).

Timing: every shot lasts "beats" beats of the music (fractions allowed); the cuts land on
round(beats so far * 60 / bpm * fps), so they sit on the beat however the shots are split.
  "t"        the time in the clip (seconds; the clip's cross-fade handles included, 8 frames at 30 fps and
             15 at 60) where the shot starts.
  "end"      instead of "t": where it ends (the clip time just after its last frame). A last shot with
             "end" equal to the hook's "t" leads exactly into the hook, so the platform's loop has no seam.
  "speed"    steps through the clip faster (2 = every other frame); keep it whole to avoid judder.
  "reverse"  plays the window t .. t + duration * speed backwards (a pull-out becomes a dive).
  "in"       how the shot comes in: "cut" (default), "flash" (a white flash fading over 4 frames at 30 fps)
             or "dissolve" ("frames" long, default 6 at 30 fps, centred on the cut).
Title ("title", optional): text over the opening, drawn by examples/common/titles.py (see there for the
style fields: font, colors, align, x, y, width, outline, halo, glow ...), with
  "lines"    the lines of text, fitted to one width.
  "beats"    [from, to] in beats of the short (e.g. [0, 8]: from the first frame to the drop).
  "fadeIn", "fadeOut"  seconds (default 0: on from the first frame, gone on the cut).
Music: the mp3 from "musicBar" bars in (default 7: 40.24 s for vortex), for the length of the shots, with a
few-millisecond fade at each end so the loop does not click.
"""
import argparse
import json
import os
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "common"))
import titles  # noqa: E402

DEFAULTS = {
    "reel": os.path.join(HERE, "..", "reels", "vortex.reel.json"),
    "profile": "fhd30",
    "musicBar": 7,
    "width": 1080,
    "height": 1920,
    "crf": 16,
    "audioBitrate": "192k",
}
FLASH = [0.85, 0.55, 0.3, 0.12]


def load_spec(path, profile=None, fps=None):
    with open(path, encoding="utf-8") as f:
        spec = json.load(f)
    s = dict(DEFAULTS)
    s.update({k: v for k, v in spec.items() if k != "shots"})
    s["shots"] = spec["shots"]
    s.setdefault("name", os.path.basename(path).replace(".short.json", ""))
    reel_path = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(path)), s["reel"]))
    with open(reel_path, encoding="utf-8") as f:
        reel = json.load(f)
    s["_reel"] = reel
    s.setdefault("music", reel["music"]["file"])
    s.setdefault("bpm", reel["music"]["bpm"])
    s.setdefault("beatsPerBar", reel["music"].get("beatsPerBar", 4))
    s.setdefault("fps", reel.get("fps", 30))
    if profile:
        s["profile"] = profile
    if fps:
        s["fps"] = fps
    # clips at another rate than the reel's carry its tag, as tfractal reel names them (NN-name_60fps_4k60.mp4)
    s["_rateTag"] = "" if s["fps"] == reel.get("fps", 30) else f"_{s['fps']:g}fps"
    s.setdefault("work", reel["work"])
    s.setdefault("portraitDir", os.path.join(s["work"], "short", "src"))
    s.setdefault("out", os.path.join(s["work"], "short"))
    if "musicFrom" not in s:
        s["musicFrom"] = s["musicBar"] * s["beatsPerBar"] * 60.0 / s["bpm"]
    return s


def reel_clip_starts(s):
    """Reel time (s) of each clip's first frame, by its NN- prefix: cut frame minus the handle."""
    reel, fps = s["_reel"], s["fps"]
    bar = s["beatsPerBar"] * 60.0 / s["bpm"]
    h = round(reel.get("xfade", 0.5) * fps / 2)
    starts, acc = {}, 0.0
    for i, t in enumerate(reel["takes"]):
        cut = round(acc * bar * fps)
        starts[i + 1] = (cut - (h if i > 0 else 0)) / fps
        acc += t.get("bars", 0)
    return starts


_counts = {}


def frame_count(path):
    if path not in _counts:
        r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-count_packets",
                            "-show_entries", "stream=nb_read_packets", "-of", "csv=p=0", path],
                           capture_output=True, text=True, check=True)
        _counts[path] = int(r.stdout.strip())
    return _counts[path]


_dims = {}


def dims(path):
    if path not in _dims:
        r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "v:0", "-show_entries",
                            "stream=width,height", "-of", "csv=p=0", path], capture_output=True, text=True, check=True)
        _dims[path] = tuple(int(v) for v in r.stdout.strip().split(",")[:2])
    return _dims[path]


def fit(w, h, W, H):
    """A scale to W x H when the frame is another size: area when shrinking, lanczos when growing."""
    if (w, h) == (W, H):
        return []
    return [f"scale={W}:{H}:flags={'area' if w >= W else 'lanczos'}"]


def flash_alphas(fps):
    """The flash's white per frame: FLASH at 30 fps, the same curve and length in seconds at other rates."""
    k = fps / 30.0
    xs, ys = np.arange(len(FLASH) + 1), FLASH + [0.0]
    return [float(np.interp(i / k, xs, ys)) for i in range(int(round(len(FLASH) * k)))]


def effective_src(s, shot):
    """The shot's source; "portrait" becomes "band" when the reel clip's band already has the short's width."""
    src = shot.get("src", "fhd")
    if src == "portrait":
        clip = os.path.join(s["work"], f"{shot['clip']}{s['_rateTag']}_{s['profile']}.mp4")
        if os.path.exists(clip):
            w, h = dims(clip)
            if 2 * round(h * s["width"] / s["height"] / 2) >= s["width"]:
                return "band"
    return src


def source(s, shot, W, H):
    """(path, ffmpeg filter that turns a decoded frame into a W x H portrait frame), whatever the clip's size."""
    src = effective_src(s, shot)
    rate = s["_rateTag"]
    if src == "portrait":
        path = os.path.join(s["portraitDir"], f"{shot['clip']}{rate}_portrait.mp4")
    elif src in ("fhd", "band"):
        path = os.path.join(s["work"], f"{shot['clip']}{rate}_{s['profile']}.mp4")
    else:
        raise SystemExit(f"{shot['clip']}: src must be fhd, portrait or band, got {src!r}")
    if not os.path.exists(path):
        raise SystemExit(f"missing source {path}")
    w, h = dims(path)
    if src == "portrait":
        vf = fit(w, h, W, H)
    elif src == "fhd":
        rot = shot.get("rotate", "cw")
        if rot not in ("cw", "ccw"):
            raise SystemExit(f"{shot['clip']}: rotate must be cw or ccw, got {rot!r}")
        vf = ["transpose=1" if rot == "cw" else "transpose=2"] + fit(h, w, W, H)
    else:
        bw = 2 * round(h * W / H / 2)
        x0 = int(round(shot.get("x", 0.5) * w - bw / 2))
        x0 = max(0, min(w - bw, x0))
        vf = [f"crop={bw}:{h}:{x0}:0"] + fit(bw, h, W, H)
    return path, ",".join(vf)


def read_frames(path, vf, idxs, W, H):
    """The frames at idxs (any order, repeats allowed), decoded once in a run over their range."""
    a, b = min(idxs), max(idxs)
    graph = f"select='between(n,{a},{b})'" + ("," + vf if vf else "")
    p = subprocess.Popen(["ffmpeg", "-v", "error", "-i", path, "-vf", graph, "-fps_mode", "passthrough",
                          "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    need, got, size = set(idxs), {}, W * H * 3
    for k in range(a, b + 1):
        buf = p.stdout.read(size)
        if len(buf) < size:
            raise SystemExit(f"{path}: ran out of frames at {k} (wanted {a}..{b})")
        if k in need:
            got[k] = np.frombuffer(buf, np.uint8).reshape(H, W, 3)
    p.stdout.close()
    p.wait()
    return [got[i] for i in idxs]


def plan(s):
    fps, beat = s["fps"], 60.0 / s["bpm"]
    acc, cuts = 0.0, [0]
    for sh in s["shots"]:
        acc += sh["beats"]
        cuts.append(round(acc * beat * fps))
    return cuts, acc


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("specs", nargs="+")
    ap.add_argument("--scale", type=float, default=1.0, help="render smaller, for a quick look (0.5 = 540x960)")
    ap.add_argument("--out", help="output folder (default <work>/short)")
    ap.add_argument("--board-only", action="store_true", help="only the storyboard picture, no video")
    ap.add_argument("--profile", help="cut from the clips of another reel profile (default fhd30), e.g. 4k60")
    ap.add_argument("--fps", type=float, help="frame rate of those clips and of the short (default the reel's)")
    args = ap.parse_args()
    for sp in args.specs:
        make(sp, args)


def make(spec_path, args):
    s = load_spec(spec_path, args.profile, args.fps)
    fps = s["fps"]
    W = int(round(s["width"] * args.scale / 2)) * 2
    H = int(round(s["height"] * args.scale / 2)) * 2
    out_dir = args.out or s["out"]
    os.makedirs(out_dir, exist_ok=True)
    suffix = ("" if s["profile"] == DEFAULTS["profile"] and not s["_rateTag"] else f"_{s['profile']}") + \
             ("" if args.scale == 1 else f"_{W}x{H}")
    video = os.path.join(out_dir, f"{s['name']}{suffix}.mp4")
    cuts, beats = plan(s)
    total = cuts[-1]
    dur = total / fps
    starts = reel_clip_starts(s)
    shots = s["shots"]
    halves = [0] * (len(shots) + 1)  # dissolve half-length at each cut
    for k, sh in enumerate(shots):
        if sh.get("in") == "dissolve":
            halves[k] = sh.get("frames", round(6 * fps / 30)) // 2

    print(f"{s['name']}: {len(shots)} shots, {beats:g} beats = {total} frames = {dur:.2f} s at {W}x{H}; "
          f"music {s['musicFrom']:.2f}-{s['musicFrom'] + dur:.2f} s")
    print(f"  {'at':>6} {'beats':>5}  {'clip':34s} {'src':8s} {'from':>6} {'reel':>7} speed in")
    jobs = []
    for k, sh in enumerate(shots):
        n = cuts[k + 1] - cuts[k]
        pre, post = halves[k], halves[k + 1]
        speed = sh.get("speed", 1)
        if ("t" in sh) == ("end" in sh):
            raise SystemExit(f"shot {k + 1} ({sh['clip']}): give either t or end")
        f0 = sh["t"] * fps if "t" in sh else sh["end"] * fps - n * speed
        ms = list(range(-pre, n + post))
        if sh.get("reverse"):
            idxs = [int(round(f0 + (n - 1 - m) * speed)) for m in ms]
        else:
            idxs = [int(round(f0 + m * speed)) for m in ms]
        path, vf = source(s, sh, W, H)
        N = frame_count(path)
        if min(idxs) < 0 or max(idxs) >= N:
            raise SystemExit(f"shot {k + 1} ({sh['clip']}): frames {min(idxs)}..{max(idxs)} outside the clip's 0..{N - 1}")
        nn = int(sh["clip"][:2])
        reel_t = starts.get(nn, float("nan")) + f0 / fps
        eff = effective_src(s, sh)
        src = eff + ("/" + sh.get("rotate", "cw") if eff == "fhd" else "") + ("*" if eff != sh.get("src", "fhd") else "")
        print(f"  {cuts[k] / fps:6.2f} {sh['beats']:5g}  {sh['clip'][:34]:34s} {src:8s} {f0 / fps:6.2f} "
              f"{int(reel_t // 60)}:{reel_t % 60:04.1f} {speed:>4g}{'r' if sh.get('reverse') else ' '} {sh.get('in', 'cut')}")
        jobs.append((sh, n, pre, post, idxs, path, vf))

    board(s, jobs, cuts, os.path.join(out_dir, f"{s['name']}{suffix}_board.jpg"))
    if args.board_only:
        return

    a0 = s["musicFrom"]
    enc = subprocess.Popen([
        "ffmpeg", "-v", "error", "-y",
        "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{W}x{H}", "-r", str(fps), "-i", "-",
        "-ss", f"{a0:.4f}", "-t", f"{dur:.4f}", "-i", s["music"],
        "-map", "0:v", "-map", "1:a",
        "-af", f"afade=t=in:d=0.01,afade=t=out:st={dur - 0.04:.4f}:d=0.04",
        "-c:v", "libx264", "-preset", "slow", "-crf", str(s["crf"]), "-pix_fmt", "yuv420p",
        "-c:a", "aac", "-b:a", s["audioBitrate"], "-movflags", "+faststart", "-t", f"{dur:.4f}", video],
        stdin=subprocess.PIPE)
    written, tail = 0, []
    title = title_track(s, W, H)
    for k, (sh, n, pre, post, idxs, path, vf) in enumerate(jobs):
        frames = read_frames(path, vf, idxs, W, H)
        if sh.get("in") == "flash":
            for i, a in enumerate(flash_alphas(fps)[:n]):
                fr = frames[pre + i].astype(np.float32)
                frames[pre + i] = (fr + (255 - fr) * a).astype(np.uint8)
        if pre:  # blend the dissolve with the previous shot's tail
            assert len(tail) == 2 * pre
            for i in range(2 * pre):
                w = (i + 0.5) / (2 * pre)
                frames[i] = (tail[i].astype(np.float32) * (1 - w) + frames[i].astype(np.float32) * w).astype(np.uint8)
        body = frames[: len(frames) - 2 * post] if post else frames
        tail = frames[len(frames) - 2 * post:] if post else []
        for fr in body:
            if title and title[0] <= written < title[1]:
                fr = titles.apply(fr, title[2], title_opacity(title, written, fps))
            enc.stdin.write(np.ascontiguousarray(fr).tobytes())
            written += 1
        print(f"\r  shot {k + 1}/{len(jobs)}", end="", flush=True)
    enc.stdin.close()
    enc.wait()
    print(f"\r  wrote {video}: {written} frames ({dur:.2f} s)")
    if written != total:
        raise SystemExit(f"frame count {written} != {total}")


def title_track(s, W, H):
    """(first frame, end frame, layers, fade-in frames, fade-out frames) of the spec's title, or None."""
    t = s.get("title")
    if not t or not t.get("lines"):
        return None
    fps, beat = s["fps"], 60.0 / s["bpm"]
    b0, b1 = t.get("beats", [0, 8])
    a, b = round(b0 * beat * fps), round(b1 * beat * fps)
    return a, b, titles.layers((W, H), t), t.get("fadeIn", 0) * fps, t.get("fadeOut", 0) * fps


def title_opacity(title, k, fps):
    a, b, _, fi, fo = title
    o = 1.0
    if fi > 0:
        o = min(o, (k - a + 1) / fi)
    if fo > 0:
        o = min(o, (b - k) / fo)
    return max(0.0, min(1.0, o))


def board(s, jobs, cuts, path):
    """One picture of the cut: the middle frame of every shot, with its time, beats and clip."""
    tw, th = 180, 320
    cols = min(len(jobs), 10)
    rows = (len(jobs) + cols - 1) // cols
    img = Image.new("RGB", (cols * tw, rows * (th + 30)), (16, 16, 16))
    d = ImageDraw.Draw(img)
    for k, (sh, n, pre, post, idxs, _, _) in enumerate(jobs):
        mid = idxs[pre + n // 2]
        src, vf = source(s, sh, tw, th)
        fr = read_frames(src, vf, [mid], tw, th)[0]
        x, y = (k % cols) * tw, (k // cols) * (th + 30)
        img.paste(Image.fromarray(fr), (x, y + 30))
        d.text((x + 3, y + 2), f"{cuts[k] / s['fps']:.1f}s  {sh['beats']:g}b  {sh.get('in', '')}", fill=(255, 220, 0))
        d.text((x + 3, y + 15), sh["clip"][3:30], fill=(230, 230, 230))
    img.save(path, quality=88)


if __name__ == "__main__":
    main()

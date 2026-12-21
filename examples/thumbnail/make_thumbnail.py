"""Video thumbnail from one frame of a reel, re-rendered with thicker lines, with a title on top.

    python examples/thumbnail/make_thumbnail.py examples/thumbnail/vortex.thumb.json

The frame is not grabbed from the video: the spec's reel time ("at") is mapped to the clip and frame
`tfractal reel` rendered there, and that frame is rendered again from the clip's bake
(tfractal take --frozen) with the spec's look overrides. Fine orbit lines that work in a 4K video turn
to haze at thumbnail size, so the frame is rendered twice: at full size and at 1/"thick" of it, and the
small one, scaled up, is mixed in with a per-pixel maximum. The lines get the small render's width and
keep the full render's crisp detail.

The title is drawn by examples/common/titles.py: lines fitted to one width (a short first word comes
out bigger), in a variable font's named style, made heavier with a stroke in the letter colour, over a
soft dark halo and a faint coloured glow; "align": "right" puts x at the block's right edge.

Instead of "at", "clip" (a reel clip, e.g. "04-e01-halo-rings-ice") and "t" (seconds into it, as in the
shorts specs) pick the frame directly. "rotate": "cw" or "ccw" turns the rendered frame upright, as the
shorts show landscape takes, for a 9:16 cover; the title is then placed on the upright image.
"viewShift": [dcx, dcy, k] scales the view by k and moves its centre by dcx, dcy times its half-height, in a
copy of the bake (every frame, since the renderer smooths the camera), to make room for the title.

Writes <out>/<name>.png (full size), <name>_<jpegWidth>.jpg (1280 wide for a landscape image, full size
for an upright one; under 2 MB) and <name>_frame.png (the frame without the title).
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile

from PIL import Image, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "common"))
import titles  # noqa: E402

REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
TFRACTAL = os.path.join(REPO, "src", "TotalFractal.Cli", "bin", "Release", "net8.0-windows", "tfractal.exe")

DEFAULTS = {
    "size": [1920, 1080],
    "thick": 3,
    "ss": 2,
    "ppp": 512,
    "look": {},
}


def load_spec(path):
    with open(path, encoding="utf-8") as f:
        spec = json.load(f)
    s = dict(DEFAULTS)
    s.update(spec)
    s["title"] = titles.style(spec.get("title"))
    s.setdefault("name", os.path.basename(path).replace(".thumb.json", ""))
    reel_path = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(path)), s["reel"]))
    with open(reel_path, encoding="utf-8") as f:
        s["_reel"] = json.load(f)
    s.setdefault("fps", s["_reel"].get("fps", 30))
    s.setdefault("work", s["_reel"]["work"])
    s.setdefault("out", os.path.join(s["work"], "thumbnail"))
    return s


def locate(s):
    """The clip stem and its frame index for reel time s["at"], as tfractal reel cut them (or s["clip"], s["t"])."""
    reel, fps = s["_reel"], s["fps"]
    if "clip" in s:
        rate = "" if fps == reel.get("fps", 30) else f"_{fps:g}fps"
        return s["clip"] + rate, round(s["t"] * fps)
    m = reel["music"]
    bar = m.get("beatsPerBar", 4) * 60.0 / m["bpm"]
    h = round(reel.get("xfade", 0.5) * fps / 2)
    frame = round(s["at"] * fps)
    rate = "" if fps == reel.get("fps", 30) else f"_{fps:g}fps"
    acc, found = 0.0, None
    cuts = []
    for i, t in enumerate(reel["takes"]):
        cuts.append(round(acc * bar * fps))
        acc += t.get("bars", 0)
    for i, cut in enumerate(cuts):
        if cut <= frame:
            found = i
    i = found
    stem = os.path.basename(reel["takes"][i]["take"]).replace(".take.json", "")
    clip = f"{i + 1:02d}-{stem}{rate}"
    first = cuts[i] - (h if i > 0 else 0)
    near = [c for c in cuts[1:] if abs(frame - c) < h]
    if near:
        print(f"note: {s['at']} s is inside the cross-fade at {near[0] / fps:.2f} s; the reel shows a blend there")
    return clip, frame - first


def reframe(bake, idx, shift, tmp):
    """A copy of the bake with every frame's view [cx, cy, scale] changed by shift = [dcx, dcy, factor]
    (the centre moves by dcx, dcy times the scale). Every frame, since the renderer smooths the camera
    over the neighbouring ones."""
    with open(bake, encoding="utf-8") as f:
        b = json.load(f)
    dcx, dcy, k = shift
    for fr in b["frames"]:
        v = fr["view"]
        fr["view"] = [v[0] + dcx * v[2], v[1] + dcy * v[2], v[2] * k]
    out = os.path.join(tmp, "reframed.bake.json")
    with open(out, "w", encoding="utf-8") as f:
        json.dump(b, f)
    return out


def render(s, clip, idx, w, h, tmp):
    """Render frame idx of the clip at w x h from its bake, with the spec's look overrides."""
    with open(os.path.join(s["work"], clip + ".take.json"), encoding="utf-8") as f:
        recipe = json.load(f)
    recipe.setdefault("look", {}).update(s["look"])
    rp = os.path.join(tmp, "thumb.take.json")
    with open(rp, "w", encoding="utf-8") as f:
        json.dump(recipe, f, indent=2)
    out = os.path.join(tmp, f"f{w}")
    bake = os.path.join(s["work"], clip + ".bake.json")
    if s.get("viewShift"):
        bake = reframe(bake, idx, s["viewShift"], tmp)
    cmd = [s.get("tfractal") or TFRACTAL, "take", rp, "--bake", bake, "--frozen",
           "--start", str(idx), "--end", str(idx + 1), "--width", str(w), "--height", str(h),
           "--ss", str(s["ss"]), "--ppp", str(s["ppp"]), "--out", out, "--overwrite"]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"tfractal failed ({r.returncode}):\n{r.stdout[-2000:]}\n{r.stderr[-2000:]}")
    return Image.open(os.path.join(out, f"frame_{idx:05d}.png")).convert("RGB")


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("spec")
    ap.add_argument("--out", help="output folder (default <work>/thumbnail)")
    ap.add_argument("--tfractal", help="path to tfractal.exe")
    a = ap.parse_args()
    s = load_spec(a.spec)
    if a.out:
        s["out"] = a.out
    if a.tfractal:
        s["tfractal"] = a.tfractal
    clip, idx = locate(s)
    W, H = s["size"]
    k = s["thick"]
    print(f"{s.get('at', '')} s -> {clip} frame {idx}; look {s['look']}; {W}x{H}, thick x{k}")
    tmp = tempfile.mkdtemp(prefix="thumb_")
    try:
        frame = render(s, clip, idx, W, H, tmp)
        if k and k > 1:
            small = render(s, clip, idx, round(W / k), round(H / k), tmp)
            frame = ImageChops.lighter(frame, small.resize((W, H), Image.LANCZOS))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    rot = s.get("rotate")
    if rot:
        if rot not in ("cw", "ccw"):
            sys.exit(f"rotate must be cw or ccw, got {rot!r}")
        frame = frame.transpose(Image.Transpose.ROTATE_270 if rot == "cw" else Image.Transpose.ROTATE_90)
    W, H = frame.size
    os.makedirs(s["out"], exist_ok=True)
    base = os.path.join(s["out"], s["name"])
    frame.save(base + "_frame.png")
    img = titles.draw(frame, s["title"]) if s["title"].get("lines") else frame
    img.save(base + ".png")
    jw = s.get("jpegWidth") or (1280 if W > H else W)
    small = img.resize((jw, round(jw * H / W)), Image.LANCZOS)
    for q in (93, 90, 86, 80):
        small.save(base + f"_{jw}.jpg", quality=q, subsampling=0 if q >= 90 else 2, optimize=True)
        if os.path.getsize(base + f"_{jw}.jpg") < 2_000_000:
            break
    print(f"wrote {base}.png, {base}_{jw}.jpg ({os.path.getsize(base + f'_{jw}.jpg') / 1e6:.2f} MB), {base}_frame.png")


if __name__ == "__main__":
    main()

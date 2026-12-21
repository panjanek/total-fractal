"""Video thumbnail from one frame of a reel, re-rendered with thicker lines, with a title on top.

    python examples/thumbnail/make_thumbnail.py examples/thumbnail/vortex.thumb.json

The frame is not grabbed from the video: the spec's reel time ("at") is mapped to the clip and frame
`tfractal reel` rendered there, and that frame is rendered again from the clip's bake
(tfractal take --frozen) with the spec's look overrides. Fine orbit lines that work in a 4K video turn
to haze at thumbnail size, so the frame is rendered twice: at full size and at 1/"thick" of it, and the
small one, scaled up, is mixed in with a per-pixel maximum. The lines get the small render's width and
keep the full render's crisp detail.

The title lines are fitted to one width (a short first word comes out bigger), drawn in the given
font (a variable font's named style, e.g. Bahnschrift "Bold Condensed"), made heavier with a stroke in
the letter colour, over a soft dark halo and a faint coloured glow.

Writes <out>/<name>.png (full size), <name>_1280.jpg (1280x720, under 2 MB for YouTube) and
<name>_frame.png (the frame without the title).
"""
import argparse
import json
import os
import shutil
import subprocess
import sys
import tempfile

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
TFRACTAL = os.path.join(REPO, "src", "TotalFractal.Cli", "bin", "Release", "net8.0-windows", "tfractal.exe")
FONT_DIR = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts")

DEFAULTS = {
    "size": [1920, 1080],
    "thick": 3,
    "ss": 2,
    "ppp": 512,
    "look": {},
    "jpegWidth": 1280,
}
TITLE_DEFAULTS = {
    "font": "bahnschrift.ttf",
    "variation": "Bold Condensed",
    "colors": ["#ffffff", "#a8e6ff"],
    "x": 0.034,          # left edge, fraction of the width
    "y": 0.056,          # top of the first line, fraction of the height
    "width": 0.41,       # every line is fitted to this width, fraction of the width
    "gap": 0.12,         # space between lines, fraction of the line above's height
    "embolden": 0.0028,  # stroke in the letter colour, fraction of the height
    "halo": 0.85,        # opacity of the dark halo behind the letters
    "glow": "#2a8cff",
    "glowOpacity": 0.55,
}


def load_spec(path):
    with open(path, encoding="utf-8") as f:
        spec = json.load(f)
    s = dict(DEFAULTS)
    s.update(spec)
    s["title"] = dict(TITLE_DEFAULTS, **spec.get("title", {}))
    s.setdefault("name", os.path.basename(path).replace(".thumb.json", ""))
    reel_path = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(path)), s["reel"]))
    with open(reel_path, encoding="utf-8") as f:
        s["_reel"] = json.load(f)
    s.setdefault("fps", s["_reel"].get("fps", 30))
    s.setdefault("work", s["_reel"]["work"])
    s.setdefault("out", os.path.join(s["work"], "thumbnail"))
    return s


def locate(s):
    """The clip stem and its frame index for reel time s["at"], as tfractal reel cut them."""
    reel, fps = s["_reel"], s["fps"]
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


def render(s, clip, idx, w, h, tmp):
    """Render frame idx of the clip at w x h from its bake, with the spec's look overrides."""
    with open(os.path.join(s["work"], clip + ".take.json"), encoding="utf-8") as f:
        recipe = json.load(f)
    recipe.setdefault("look", {}).update(s["look"])
    rp = os.path.join(tmp, "thumb.take.json")
    with open(rp, "w", encoding="utf-8") as f:
        json.dump(recipe, f, indent=2)
    out = os.path.join(tmp, f"f{w}")
    cmd = [s.get("tfractal") or TFRACTAL, "take", rp, "--bake", os.path.join(s["work"], clip + ".bake.json"), "--frozen",
           "--start", str(idx), "--end", str(idx + 1), "--width", str(w), "--height", str(h),
           "--ss", str(s["ss"]), "--ppp", str(s["ppp"]), "--out", out, "--overwrite"]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode != 0:
        sys.exit(f"tfractal failed ({r.returncode}):\n{r.stdout[-2000:]}\n{r.stderr[-2000:]}")
    return Image.open(os.path.join(out, f"frame_{idx:05d}.png")).convert("RGB")


def font(t, size):
    path = t["font"] if os.path.isabs(t["font"]) else os.path.join(FONT_DIR, t["font"])
    f = ImageFont.truetype(path, size)
    if t.get("variation"):
        f.set_variation_by_name(t["variation"])
    return f


def fit(t, text, width, stroke):
    lo, hi = 8, 2000
    while hi - lo > 1:
        m = (lo + hi) // 2
        b = font(t, m).getbbox(text, stroke_width=stroke)
        lo, hi = (m, hi) if b[2] - b[0] <= width else (lo, m)
    return lo


def title(img, t):
    W, H = img.size
    stroke = max(1, round(t["embolden"] * H))
    x, y, width = round(t["x"] * W), round(t["y"] * H), round(t["width"] * W)
    mask = Image.new("L", img.size, 0)
    fill = Image.new("RGB", img.size, 0)
    dm, df = ImageDraw.Draw(mask), ImageDraw.Draw(fill)
    colors = t["colors"]
    for k, line in enumerate(t["lines"]):
        f = font(t, fit(t, line, width, stroke))
        b = f.getbbox(line, stroke_width=stroke)
        pos = (x - b[0], y - b[1])
        c = colors[min(k, len(colors) - 1)]
        dm.text(pos, line, font=f, fill=255, stroke_width=stroke, stroke_fill=255)
        df.text(pos, line, font=f, fill=c, stroke_width=stroke, stroke_fill=c)
        y += round((b[3] - b[1]) * (1 + t["gap"]))
    u = H / 720
    halo = mask.filter(ImageFilter.MaxFilter(2 * round(3 * u) + 1)).filter(ImageFilter.GaussianBlur(10 * u))
    out = Image.composite(Image.new("RGB", img.size, 0), img, halo.point(lambda v: round(v * t["halo"])))
    glow = mask.filter(ImageFilter.GaussianBlur(16 * u)).point(lambda v: round(v * t["glowOpacity"]))
    out = ImageChops.add(out, Image.composite(Image.new("RGB", img.size, t["glow"]), Image.new("RGB", img.size, 0), glow))
    return Image.composite(fill, out, mask)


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
    print(f"{s['at']} s -> {clip} frame {idx}; look {s['look']}; {W}x{H}, thick x{k}")
    tmp = tempfile.mkdtemp(prefix="thumb_")
    try:
        frame = render(s, clip, idx, W, H, tmp)
        if k and k > 1:
            small = render(s, clip, idx, round(W / k), round(H / k), tmp)
            frame = ImageChops.lighter(frame, small.resize((W, H), Image.LANCZOS))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    os.makedirs(s["out"], exist_ok=True)
    base = os.path.join(s["out"], s["name"])
    frame.save(base + "_frame.png")
    img = title(frame, s["title"]) if s["title"].get("lines") else frame
    img.save(base + ".png")
    jw = s["jpegWidth"]
    small = img.resize((jw, round(jw * H / W)), Image.LANCZOS)
    for q in (93, 90, 86, 80):
        small.save(base + f"_{jw}.jpg", quality=q, subsampling=0 if q >= 90 else 2, optimize=True)
        if os.path.getsize(base + f"_{jw}.jpg") < 2_000_000:
            break
    print(f"wrote {base}.png, {base}_{jw}.jpg ({os.path.getsize(base + f'_{jw}.jpg') / 1e6:.2f} MB), {base}_frame.png")


if __name__ == "__main__":
    main()

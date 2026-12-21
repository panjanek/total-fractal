"""Title text over a frame, shared by the thumbnail and shorts scripts.

The lines are fitted to one width (a short first word comes out bigger), drawn in the given font (a
variable font's named style, e.g. Bahnschrift "Bold Condensed"), made heavier with a stroke in the
letter colour, over a soft dark halo, an optional hard dark outline and a faint coloured glow.

Sizes are fractions of the image: x and width of its width, y of its height, the stroke widths of its
shorter side. "align" says what x is: the left edge (default), the right edge or the centre of the block.
"""
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT_DIR = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts")

DEFAULTS = {
    "font": "bahnschrift.ttf",
    "variation": "Bold Condensed",
    "colors": ["#ffffff", "#a8e6ff"],
    "align": "left",
    "x": 0.034,
    "y": 0.056,
    "width": 0.41,
    "gap": 0.12,          # space between lines, fraction of the line above's height
    "embolden": 0.0028,   # stroke in the letter colour
    "outline": 0.0,       # hard dark stroke around the letters (0 = none)
    "outlineColor": "#000000",
    "outlineOpacity": 0.9,
    "halo": 0.85,         # opacity of the soft dark halo
    "glow": "#2a8cff",
    "glowOpacity": 0.55,
}


def style(t):
    return dict(DEFAULTS, **(t or {}))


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


def layers(size, t):
    """The title's layers for a W x H image, as float arrays in 0..1 (colours in 0..255):
    halo (H, W), outline (H, W), glow (H, W, 3), mask (H, W) and fill (H, W, 3)."""
    t = style(t)
    W, H = size
    S = min(W, H)
    u = S / 720
    stroke = max(1, round(t["embolden"] * S))
    outline = round(t["outline"] * S)
    width = round(t["width"] * W)
    mask = Image.new("L", size, 0)
    ring = Image.new("L", size, 0)
    fill = Image.new("RGB", size, 0)
    dm, dr, df = ImageDraw.Draw(mask), ImageDraw.Draw(ring), ImageDraw.Draw(fill)
    colors = t["colors"]
    y = round(t["y"] * H)
    for k, line in enumerate(t["lines"]):
        f = font(t, fit(t, line, width, stroke))
        b = f.getbbox(line, stroke_width=stroke)
        w = b[2] - b[0]
        x = round(t["x"] * W)
        x = x - w if t["align"] == "right" else x - w // 2 if t["align"] == "center" else x
        pos = (x - b[0], y - b[1])
        c = colors[min(k, len(colors) - 1)]
        dm.text(pos, line, font=f, fill=255, stroke_width=stroke, stroke_fill=255)
        df.text(pos, line, font=f, fill=c, stroke_width=stroke, stroke_fill=c)
        if outline:
            dr.text(pos, line, font=f, fill=255, stroke_width=stroke + outline, stroke_fill=255)
        y += round((b[3] - b[1]) * (1 + t["gap"]))
    halo = mask.filter(ImageFilter.MaxFilter(2 * round(3 * u) + 1)).filter(ImageFilter.GaussianBlur(10 * u))
    glow = mask.filter(ImageFilter.GaussianBlur(16 * u))
    a = lambda im: np.asarray(im, np.float32) / 255.0
    glow_rgb = np.asarray(Image.new("RGB", size, t["glow"]), np.float32)
    return {
        "halo": a(halo) * t["halo"],
        "outline": a(ring) * t["outlineOpacity"],
        "outlineColor": np.asarray(Image.new("RGB", (1, 1), t["outlineColor"]), np.float32)[0, 0],
        "glow": glow_rgb * (a(glow) * t["glowOpacity"])[..., None],
        "mask": a(mask),
        "fill": np.asarray(fill, np.float32),
    }


def apply(frame, L, opacity=1.0):
    """frame (H, W, 3) uint8 with the title layers on it, the whole title at the given opacity."""
    f = frame.astype(np.float32)
    o = opacity
    f *= 1 - L["halo"][..., None] * o
    oc = L["outline"][..., None] * o
    f = f * (1 - oc) + L["outlineColor"] * oc
    f = np.minimum(f + L["glow"] * o, 255)
    m = L["mask"][..., None] * o
    f = f * (1 - m) + L["fill"] * m
    return np.clip(f + 0.5, 0, 255).astype(np.uint8)


def draw(img, t):
    """A PIL image with the title on it."""
    return Image.fromarray(apply(np.asarray(img.convert("RGB")), layers(img.size, t)))

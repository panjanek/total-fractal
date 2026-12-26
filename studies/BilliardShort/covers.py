"""Generate alternative diagram covers with the same simulated bounces and point projections as the film."""

import subprocess as sp
import sys
from math import cos, radians, sin

import numpy as np
from matplotlib.font_manager import FontProperties
from matplotlib.textpath import TextPath
from matplotlib.transforms import Affine2D
from opening import CLOUD, Aligned, Studio
from settings import REPO, WORK

sys.path.insert(0, str(REPO / "studies/BilliardIntro"))
from drawing import WHITE, mix, palette, rgba
from render import vec

TARGET = WORK / "covers"


def title(s, lines, face, theta=0, cx=540, cy=728):
    layers = []
    for text, x, y, w, h, tint in lines:
        path = TextPath(
            (0, 0), text, prop=FontProperties(fname="C:/Windows/Fonts/" + face + ".ttf"), size=150
        )
        b = path.get_extents()
        place = (
            Affine2D()
            .translate(-b.x0, -b.y1)
            .scale(w / b.width, -h / b.height)
            .translate(x - 540, y - cy)
            .rotate_deg(theta)
            .translate(cx, cy)
        )
        layers.append((path, place, tint))
    s.gc.set_dashes(0, None)
    for linewidth, offset, tone in [(26, 5, "#010614"), (0, 0, None)]:
        s.gc.set_linewidth(linewidth)
        for p, m, tint in layers:
            c = rgba(tone or tint, 1)
            s.gc.set_foreground(c, isRGBA=True)
            s.r.draw_path(s.gc, p, m + Affine2D().translate(0, offset) + s.xy, c)


def render(anim, name, style, flight, yaw, amount, tilt, words, face, skew, cy, extent=950):
    s = anim.s
    s.start()
    red = style == "prism"
    center = vec(540, 314)
    scl = vec(1, -1) * (955 / anim.scene.width)
    boundary = anim.scene.boundary * scl + center
    for stroke, power, col in [
        (64, 0.04, "#0084fb"),
        (32, 0.11, "#07d6ff"),
        (16, 0.24, "#1cf7ff"),
        (8, 1, "#43eeff"),
        (3.75, 1, "#cafcff"),
    ]:
        s.line(boundary, col, stroke, power, fill="#031629" if stroke == 8 else None)
    t = flight / 60
    length = anim.total[15] + 0.34 + 3.5 * (6.9 * t + 0.15 * t * t)
    head = np.searchsorted(anim.total, length) - 1
    mixv = (length - anim.total[head]) / (anim.total[head + 1] - anim.total[head])
    ball = center + scl * mix(anim.points[head], anim.points[head + 1], mixv)
    color = "#ff2248" if red else "#ffae20"
    shine = "#ff8991" if red else "#ffde71"
    for i in range(head - 4, head + 1):
        p = center + scl * anim.points[i]
        q = center + scl * anim.points[i + 1] if i < head else ball
        brightness = (0.18, 0.44, 0.69, 0.92, 1)[i - head + 4]
        for w, opacity, hue in [
            (36, 0.09, color),
            (20, 0.19, color),
            (10, 0.92, color),
            (5.5, 0.92, shine),
            (2.4, 0.95, "#fffada"),
        ]:
            s.line([p, q], hue, w, brightness * opacity)
        if i < head:
            s.glow(q, 45, color, 0.76 * brightness)
            s.circle(q, 6, shine, brightness)
    for r, a in [(134, 0.44), (82, 0.87), (55, 1)]:
        s.glow(ball, r, color, a)
    s.circle(ball, 31, shine)
    s.circle(ball, 26, WHITE if red else "#fffee6")
    # Use the original three-flight sample sequence in a rotated unit cube.
    u, v = radians(yaw), radians(tilt)
    basis = np.array([(cos(u), -sin(v) * sin(u)), (0, -cos(v)), (-sin(u), -sin(v) * cos(u))])
    basis *= extent / np.abs(basis).sum(0).max()
    origin = vec(540, 1394 if red else 1392) - 0.5 * basis.sum(axis=0)
    if red:
        anim.luts[0] = palette(
            [
                "#000000",
                "#152068",
                "#0a7acc",
                "#05e8f7",
                "#996bfc",
                "#fa3fca",
                "#fd1b69",
                "#ff7967",
                "#fffbd9",
            ]
        )
    else:
        anim.luts[0] = palette(CLOUD)
    anim.cube("A", basis, origin, amount, 4.35, 0)
    title(s, words, face, skew, 540, cy)
    sp.run(
        [
            "ffmpeg",
            "-v",
            "error",
            "-y",
            "-f",
            "rawvideo",
            "-s",
            "2160x3840",
            "-pix_fmt",
            "rgba",
            "-i",
            "-",
            "-frames:v",
            "1",
            "-vf",
            "scale=1080:1920:flags=lanczos+accurate_rnd",
            "-pix_fmt",
            "yuvj444p",
            "-q:v",
            "1",
            TARGET / (name + ".jpg"),
        ],
        input=memoryview(s.frame),
        check=True,
    )


def energy(anim, t=261):
    render(
        anim,
        "C-Electric",
        "prism",
        t,
        122,
        171000,
        21,
        [
            ("HIDDEN", 115, 495, 520, 114, WHITE),
            ("GEOMETRY", 66, 630, 944, 152, WHITE),
            ("OF CHAOS", 59, 806, 896, 159, "#4fffb0"),
        ],
        "seguibli",
        -7,
        688,
        938,
    )


def pure(anim, t=261):
    render(
        anim,
        "D-Three-Flights",
        "original",
        t,
        112,
        174000,
        22,
        [("Hidden Geometry", 66, 596, 948, 126, WHITE), ("of Chaos", 111, 748, 858, 158, "#77f2ed")],
        "seguibl",
        0,
        730,
        942,
    )


if __name__ == "__main__":
    TARGET.mkdir(parents=True, exist_ok=True)
    anim = Aligned(Studio)
    energy(anim)
    pure(anim)

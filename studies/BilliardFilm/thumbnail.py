"""Draw landscape covers from the film's rebound coordinates and three-flight samples."""

import subprocess as sp
import sys
from itertools import product
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "BilliardIntro"))
from drawing import AXES, WHITE, font, palette
from film import Opening, vec


def caption(text, x, y, width, color, face="impact"):
    size = round(width * 200 / font(face, 200).getlength(text))
    s.text((x, y), text, size, color, face=face)


def box(time, points, cx, cy, extent=897):
    scene.geometry(time)
    axes = scene.axes.copy()
    axes *= extent / np.abs(axes).sum(0)[0]
    o = vec(cx, cy) - 0.5 * axes.sum(0)
    # Locate rear edges by the least camera depth.
    depth = np.cross(axes[:, 0], axes[:, 1])
    rear = (depth > 0).astype(int)
    far = o + rear @ axes
    near = o + (1 - rear) @ axes
    corners = []
    for vertex in product((0, 1), repeat=3):
        at = np.array(vertex)
        p = o + at @ axes
        for i in range(3):
            if at[i]:
                continue
            q = p + axes[i]
            behind = min(np.linalg.norm(p - far), np.linalg.norm(q - far)) < 1e-4
            front = min(np.linalg.norm(p - near), np.linalg.norm(q - near)) < 1e-4
            corners.append((p, q, behind, front))
            if behind:
                s.line([p, q], "#73b9e8", 3.15, 0.85)
    ramp = palette(
        ["#000000", "#003276", "#007ac6", "#00c7f5", "#52eeff", "#c6fff7", "#ffcf54", "#ff7629", "#fffed7"]
    )
    s.plot(scene.coords[:points], o, axes, ramp)
    for p, q, behind, front in corners:
        if behind:
            continue
        s.line([p, q], "#508acc", 9, 0.14)
        s.line([p, q], "#b8eeff", 4.25, 0.84 if front else 0.88)
    for k in range(3):
        p, q = o, o + axes[k]
        tint = AXES[k]
        s.line([p, q], tint, 3.8, 0.89)
        u = (q - p) / np.linalg.norm(q - p)
        for t in range(1, 10):
            a = p + (q - p) * t / 10
            v = vec(-u[1], u[0]) * (6 if t != 5 else 9)
            s.line([a + v, a - v], tint, 2.4, 0.85)
    s.circle(o, 5.0, WHITE)


def billiard(x, y, w, first=0, n=5, frac=0.62):
    ctr = vec(x, y)
    scale = vec(1, -1) * w / scene.width
    wall = scene.boundary * scale + ctr
    for tint, width, op in [
        ("#00b8ff", 42, 0.045),
        ("#00dcff", 22, 0.11),
        ("#00f2ff", 11, 0.22),
        ("#63feff", 6.0, 1),
        ("#c8ffff", 2.25, 1),
    ]:
        s.line(wall, tint, width, op, fill="#061d31" if width == 6.0 else None)
    a = first + n
    pos = scene.track[first:a, :2].copy()
    final = scene.track[a - 1, :2] * (1 - frac) + scene.track[a, :2] * frac
    pts = ctr + np.vstack((pos, final)) * scale
    for j, (p, q) in enumerate(zip(pts[:-1], pts[1:])):
        bright = 0.35 + 0.65 * j / (n - 1)
        for tint, width, strength in [
            ("#ff7400", 30, 0.09),
            ("#ff8c09", 17, 0.19),
            ("#ffae27", 8, 1.0),
            ("#fffbc9", 3.3, 0.96),
        ]:
            s.line([p, q], tint, width, bright * strength)
        if j > 0:
            s.glow(p, 35, "#ffa72f", bright * 0.68)
            s.circle(p, 6.0, "#fff9cd", bright)
    p = pts[-1]
    s.glow(p, 123, "#ff7600", 0.58)
    s.glow(p, 77, "#ff9b00", 0.77)
    s.glow(p, 50, "#ffdd5b", 0.85)
    s.circle(p, 32, "#ffb11b")
    s.circle(p, 28, "#fff1a1")
    s.circle(p, 23.0, "#fffef3")


def render(fn, tm, points, pt):
    s.start()
    box(tm, points, 1410, 540, 875)
    caption("CHAOS", 485, 266, 852, "#ffba31")
    caption("IN THE BUNIMOVICH STADIUM", 485, 491, 850, WHITE)
    billiard(485, 782, 832, *pt)
    sp.run(
        [
            "ffmpeg",
            "-loglevel",
            "error",
            "-y",
            "-f",
            "rawvideo",
            "-s",
            "1920x1080",
            "-pix_fmt",
            "rgba",
            "-i",
            "-",
            "-frames:v",
            "1",
            "-c:v",
            "mjpeg",
            "-q:v",
            "1",
            "-pix_fmt",
            "yuvj444p",
            dest / (fn + ".jpg"),
        ],
        input=s.frame.tobytes(),
        check=True,
    )


if __name__ == "__main__":
    scene = Opening()
    s = scene.s
    dest = Path(__file__).resolve().parents[2] / "runs/billiard-film-09-thumbnails"
    dest.mkdir(parents=True, exist_ok=True)
    render("D-simulation", 33.15, 112000, (12, 6, 0.55))
    render("early", 34.99, 124000, (0, 5, 0.36))
    render("crossing", 35.12, 216000, (10, 6, 0.5))
    render("rim", 34.7, 218000, (14, 5, 0.46))

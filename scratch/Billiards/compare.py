"""Compare Square Orchid at three disk diameters using the saved centre tracks."""

import subprocess as sp
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parents[2] / "runs/billiards-lab"
sample = "--sample" in sys.argv
folder = root / ("test" if sample else "renders")
sizes = (30, 56, 78)


def name(s):
    return folder / f"square-orchid-{s}"


tracks = {s: np.loadtxt(name(s).with_suffix(".csv"), delimiter=",", skiprows=1) for s in sizes}
bg = (1, 6, 20)
mint = "#73eadf"
ice = "#edf5ff"
slate = "#a5bacf"


def font(f, n):
    return ImageFont.truetype(f + ".ttf", n)


header = Image.new("RGB", (1920, 108), bg)
d = ImageDraw.Draw(header)
d.text((54, 53), "Square Orchid", font=font("seguisb", 48), anchor="lm", fill=ice)
d.text(
    (1866, 58),
    "Circle diameter relative to the width of the square",
    font=font("segoeui", 28),
    anchor="rm",
    fill=slate,
)
d.line((54, 106, 1866, 106), fill="#24334c", width=2)
header.save(root / "heading.png")
lower = Image.new("RGB", (1920, 332), bg)
d = ImageDraw.Draw(lower)
for col, s in enumerate(sizes):
    d.text((320 + 640 * col, 258), f"{s}%", font=font("seguisb", 43), anchor="mm", fill=ice)


def diagram(col, s, i):
    k = 4
    image = Image.new("RGB", (k * 210, k * 210), bg)
    d = ImageDraw.Draw(image)

    def xy(q):
        return 105 + q[1] * 89, 105 - q[2] * 89

    u, v = xy(tracks[s][i])
    r = 89 * s / 100

    def box(x, y, rad):
        return [round(k * a) for a in (x - rad, y - rad, x + rad, y + rad)]

    d.rectangle(box(105, 105, 90), fill="#07132b", outline="#7493b6", width=2 * k)
    d.ellipse(box(u, v, r), fill="#123756")
    # A short tail follows the centre and bends as it reflects.
    hist = [xy(p) for p in tracks[s][max(0, i - (9 if sample else 45)) : i + 1]]
    for j, (a, b) in enumerate(zip(hist, hist[1:])):
        q = (j + 1) / (len(hist) - 1)
        rgb = tuple(round(aa + (bb - aa) * q) for aa, bb in zip((15, 47, 75), (110, 203, 222)))
        d.line(tuple(round(k * z) for z in (*a, *b)), fill=rgb, width=2 * k)
    d.ellipse(box(u, v, r), outline=mint, width=3 * k)
    d.ellipse(box(u, v, 4), fill="#ecfbff")
    # Highlight the brief point of contact.
    for sign in (-1, 1):
        for j, q in enumerate([u, v]):
            gap = 89 - r - sign * (q - 105)
            if gap < 5:
                intensity = max(0, 1 - gap / 5)
                coord = 105 + sign * 89
                boxpoint = (coord, v) if j == 0 else (u, coord)
                color = tuple(
                    round(a + (b - a) * intensity) for a, b in zip((116, 147, 182), (255, 212, 129))
                )
                d.ellipse(box(*boxpoint, 1 + 4 * intensity), fill=color)
    return image.resize((210, 210), Image.Resampling.LANCZOS)


def footer(i):
    frame = lower.copy()
    for col, s in enumerate(sizes):
        frame.paste(diagram(col, s, i), (320 + 640 * col - 105, 16))
    return frame


def build():
    fps = 6 if sample else 30
    video = root / ("sample.mp4" if sample else "square-orchid-comparison.mp4")
    args = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y"]
    for s in sizes:
        args += ["-i", str(name(s).with_suffix(".mp4"))]
    args += [
        "-f",
        "rawvideo",
        "-pix_fmt",
        "rgb24",
        "-s",
        "1920x332",
        "-framerate",
        str(fps),
        "-i",
        "-",
        "-loop",
        "1",
        "-framerate",
        str(fps),
        "-i",
        str(root / "heading.png"),
    ]
    filters = [f"[{n}:v]crop=ih:ih,scale=640:640:flags=lanczos,setsar=1[v{n}]" for n in range(3)]
    filters += [
        "[v0][v1][v2]hstack=inputs=3[mid]",
        "[3:v]format=yuv420p,setsar=1[bottom]",
        "[4:v]format=yuv420p,setsar=1[top]",
        "[top][mid][bottom]vstack=inputs=3:shortest=1[final]",
    ]
    args += [
        "-filter_complex",
        ";".join(filters),
        "-map",
        "[final]",
        "-c:v",
        "libx264",
        "-preset",
        "medium",
        "-crf",
        "14",
        "-pix_fmt",
        "yuv420p",
        "-frames:v",
        str(fps * 30),
        "-movflags",
        "+faststart",
        str(video),
    ]
    p = sp.Popen(args, stdin=sp.PIPE)
    for i in range(fps * 30):
        p.stdin.write(footer(i).tobytes())
    p.stdin.close()
    if p.wait():
        raise RuntimeError("Comparison encode failed")
    print(video)


if __name__ == "__main__":
    build()

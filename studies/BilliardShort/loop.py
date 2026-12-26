"""Animate the sphere-to-ball loop for the experimental C cut."""

import subprocess as sp

import numpy as np
from matplotlib import _image
from matplotlib.transforms import Affine2D
from opening import Intro, ease, vec
from settings import layout


def finish(orig, target, n, encoder):
    anim = Intro()
    frames = next(layout("C"))[-1]
    cut = 44
    join = 12
    width, height = 1080, 1920
    p0, p1, p2, p3 = vec(540, 960), vec(540, 800), vec(469, 169), vec(250.6, 330.3)
    dec = [
        "ffmpeg",
        "-v",
        "error",
        "-i",
        orig,
        "-vf",
        "scale=in_color_matrix=bt709",
        "-pix_fmt",
        "rgba",
        "-f",
        "rawvideo",
        "-",
    ]
    enc = [
        "ffmpeg",
        "-v",
        "error",
        "-y",
        "-f",
        "rawvideo",
        "-pix_fmt",
        "rgba",
        "-r",
        "60",
        "-s",
        "1080x1920",
        "-i",
        "-",
        "-vf",
        "scale=1080:1920:out_color_matrix=bt709,format=yuv420p",
        *encoder,
        target,
    ]
    with sp.Popen(dec, stdout=sp.PIPE) as src, sp.Popen(enc, stdin=sp.PIPE) as dest:
        for frame in range(n):
            buf = src.stdout.read(width * height * 4)
            remain = n - frame
            if remain >= cut:
                dest.stdin.write(buf)
                continue
            v = min(1.0, (cut - remain) / (cut - join))
            anim.balllevel = ease((v - 0.905) / 0.095)
            anim.traillevel = ease((v - 0.64) / 0.36)
            out = anim.draw("C", -remain, frames)
            if v < 1.0:
                arrival = ease((v - 0.16) / 0.65)
                if arrival < 1:
                    out[:, :, :3] = (
                        np.array([0, 4, 18], dtype="f") * (1 - arrival) + out[:, :, :3] * arrival
                    )
                pt = (1 - v) ** 3 * p0 + 3 * (1 - v) ** 2 * v * p1 + 3 * (1 - v) * v * v * p2 + v**3 * p3
                # Soft rim, then collapse into the luminous ball. Use the actual 60 Hz layer.
                scale = 1 - 0.958 * ease(v)
                layer = np.frombuffer(buf, np.uint8).reshape((height, width, 4))[540:1380, 120:960].copy()
                y, x = np.ogrid[-420:420, -420:420]
                layer[:, :, 3] = (np.clip((415**2 - x * x - y * y) / (415**2 - 395**2), 0, 1) * 255).astype(
                    "uint8"
                )
                size = int(np.ceil(840 * scale)) + 4
                sprite = np.zeros((size, size, 4), dtype="uint8")
                transform = (
                    Affine2D()
                    .scale(scale)
                    .translate((size - 840 * scale) * 0.5, (size - 840 * scale) * 0.5)
                )
                _image.resample(layer, sprite, transform, interpolation=_image.BILINEAR, resample=True)
                anim.s.sprite(pt, np.ascontiguousarray(sprite[::-1]))
                tint = ease((v - 0.44) / 0.55)
                anim.s.glow(pt, int(525 * scale) + 25, "#ffc450", 0.85 * tint)
                anim.s.circle(pt, 375 * scale, "#ffd595", tint)
                anim.s.circle(pt, 327 * scale, "#ffffed", tint**1.8)
            dest.stdin.write(out.tobytes())
        dest.stdin.close()
        if src.wait() or dest.wait():
            raise ValueError("bad frames")

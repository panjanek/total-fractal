"""Antialiased drawing in 1920 × 1080 design units, transposed for the portrait canvas."""

from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from matplotlib.backends.backend_agg import RendererAgg
from matplotlib.path import Path as Curve
from matplotlib.transforms import Affine2D

WHITE = '#f2f8ff'
MUTED = '#9bafcb'
MINT, GOLD, LILAC = '#63f1d8', '#ffbc68', '#be9bff'
AXES = [MINT, GOLD, LILAC]
FONTS = Path("C:/Windows/Fonts")


def ease(x):
    x = min(1., max(0., x))
    return x*x*(3-2*x)


def mix(a, b, t):
    return a+(b-a)*t


@lru_cache(maxsize=256)
def rgb(value):
    return tuple(bytes.fromhex(value[1:]))


def rgba(value, alpha):
    return tuple(c/255 for c in rgb(value)) + (min(1., max(0., float(alpha))),)


@lru_cache(maxsize=64)
def font(face, size):
    return ImageFont.truetype(str(FONTS / (face+'.ttf')), size)


@lru_cache(maxsize=96)
def label(value, size, face, color):
    f = font(face, size)
    x0, y0, x1, y1 = f.getbbox(value, anchor='mm')
    im = Image.new("RGBA", (x1-x0+8, y1-y0+8))
    ImageDraw.Draw(im).text((4-x0, 4-y0), value, anchor="mm", font=f, fill=color)
    return np.ascontiguousarray(np.array(im)[::-1])


@lru_cache(maxsize=16)
def halo(size, color):
    y, x = np.mgrid[-size:size+1, -size:size+1]
    img = np.empty(x.shape + (4,), dtype=np.uint8)
    img[:, :, :3] = rgb(color)
    img[:, :, 3] = (230 * np.exp(-5*(x*x+y*y)/(size*size))).astype('uint8')
    return img


class Canvas:
    def __init__(self, scale=1):
        self.scale = scale
        w, h = 1920*scale, 1080*scale
        self.r = RendererAgg(w, h, 72*scale)
        self.gc = self.r.new_gc()
        self.gc.set_capstyle("round")
        self.gc.set_joinstyle("round")
        self.gc.set_snap(False)
        self.frame = np.asarray(self.r.buffer_rgba())
        self.xy = Affine2D().scale(scale, -scale).translate(0, h)
        self.background = np.empty_like(self.frame)
        y, x = np.ogrid[-1:1:h*1j, -1:1:w*1j]
        glow = np.exp(-1.6*x*x-1.6*y*y)
        for channel, (base, add) in enumerate(((2, 4), (5, 10), (15, 17))):
            self.background[:, :, channel] = base + glow*add
        self.background[:, :, 3] = 255
        self.background[19*scale::40*scale, 19*scale::40*scale, :3] += np.array([7, 10, 14], dtype="uint8")

    def start(self):
        self.frame[:] = self.background

    def line(self, points, color, width=2, alpha=1., dash=None, fill=None):
        if alpha <= .001:
            return
        self.gc.set_linewidth(width)
        self.gc.set_foreground(rgba(color, alpha), isRGBA=True)
        self.gc.set_dashes(0, dash)
        self.r.draw_path(self.gc, Curve(points), self.xy, rgba(fill, alpha) if fill else None)

    def trail_segment(self, p, q, color, start, end, alpha):
        """Draw a single flight with continuous taper and distance-based fading."""
        if end <= 0 or alpha <= .001:
            return
        a, b = np.asarray(p)*self.scale, np.asarray(q)*self.scale
        pixels = self.frame
        # Scan a narrow strip along the longer axis, even for near-vertical flights.
        if abs(b[1]-a[1]) > abs(b[0]-a[0]):
            a, b = a[::-1], b[::-1]
            pixels = pixels.swapaxes(0, 1)
        dx, dy = b-a
        if abs(dx) < 1e-8:
            return
        pad = 3*self.scale+2
        left = max(0, int(np.floor(min(a[0], b[0])))-pad)
        right = min(pixels.shape[1], int(np.ceil(max(a[0], b[0])))+pad)
        x = np.arange(left, right)
        u = x+.5-a[0]
        y = np.floor(a[1]+u*(dy/dx)).astype(int) + np.arange(-pad, pad+1)[:, None]
        v = y+.5-a[1]

        # Project each pixel centre onto the flight. Blending once per pixel
        # avoids bright joints from overlapping round caps along the line.
        t = np.clip((u*dx+v*dy)/(dx*dx+dy*dy), 0, 1)
        weight = np.clip(mix(start, end, t), 0, 1)
        radius = (1+weight)*self.scale
        coverage = np.clip(radius+.5-np.hypot(u-t*dx, v-t*dy), 0, 1)
        opacity = coverage*alpha*weight**1.5
        row, col = np.nonzero((opacity > 0) & (y >= 0) & (y < pixels.shape[0]))
        ix, iy = x[col], y[row, col]
        base = pixels[iy, ix, :3]
        pixels[iy, ix, :3] = np.rint(mix(base, np.asarray(rgb(color), dtype=float), opacity[row, col, None]))

    def circle(self, pos, radius, color, alpha=1, outline=0):
        if alpha <= .001 or radius <= 0:
            return
        self.gc.set_dashes(0, None)
        self.gc.set_linewidth(outline)
        face = rgba(color, alpha)
        self.gc.set_foreground(face, isRGBA=True)
        trans = Affine2D().scale(radius).translate(*pos) + self.xy
        self.r.draw_path(self.gc, Curve.unit_circle(), trans, face if not outline else None)

    def sprite(self, pos, img, alpha=1):
        if alpha <= .001:
            return
        h, w = img.shape[:2]
        if alpha < .999:
            img = img.copy()
            img[:, :, 3] = (img[:, :, 3] * alpha).astype('uint8')
        # Agg counts up from the bottom. The Short uses a taller canvas.
        self.r.draw_image(self.gc, round(pos[0]*self.scale-w/2), round(self.frame.shape[0]-pos[1]*self.scale-h/2), img)

    def glow(self, pos, radius, color, alpha=1):
        if alpha > .001:
            self.sprite(pos, halo(radius*self.scale, color), alpha)

    def text(self, pos, value, size=34, color=WHITE, alpha=1., face="seguisb"):
        if alpha > .001:
            self.sprite(pos, label(str(value), size*self.scale, face, color), alpha)

    def ball(self, p, color, alpha=1, radius=10):
        self.glow(p, 46, color, .58*alpha)
        self.circle(p, radius+2., color, .9*alpha)
        self.circle(p, radius, WHITE, alpha)

    def plot(self, coords, origin, axes, lut):
        """Project the actual preceding samples. Bilinearly splat and colour density."""
        n = len(coords)
        x = np.full(n, origin[0], dtype='f')
        y = np.full(n, origin[1], dtype='f')
        for d, (u, v) in enumerate(axes):
            x += coords[:, d]*float(u)
            y += coords[:, d]*float(v)
        if n < 800:
            radius = 4.1 - 2.45 * ease(n/800)
            for pt in zip(x, y):
                self.circle(pt, radius, '#94f5ed', .94)
            return
        x *= self.scale
        y *= self.scale
        x0, y0 = int(x.min())-3, int(y.min())-3
        w, h = int(x.max())+5-x0, int(y.max())+5-y0
        if x0 < 0 or y0 < 0 or x0+w > self.frame.shape[1] or y0+h > self.frame.shape[0]:
            raise ValueError(f"Clipped cloud at {(x0, y0, w, h)}")
        x -= x0
        y -= y0
        ix, iy = x.astype('i'), y.astype('i')
        offset = ix+w*iy
        x -= ix
        y -= iy
        bins = np.zeros(w*h, dtype='f')
        for j, weight in [(0, (1-x)*(1-y)), (1, x*(1-y)), (w, (1-x)*y), (w+1, x*y)]:
            bins += np.bincount(offset+j, weight, minlength=w*h)
        bins = bins.reshape(h, w)
        def spread(im):
            blurred = .48*im
            blurred[:, :-1] += .26*im[:, 1:]
            blurred[:, 1:] += .26*im[:, :-1]
            return blurred
        density = spread(spread(bins).T).T
        # Broaden the footprint as the cloud fills, before applying the logarithmic palette.
        blend = ease((n-50000)/300000)
        if blend:
            soft = density
            for _ in range(2 if self.scale == 1 else 6):
                soft = spread(spread(soft).T).T
            density += (soft-density)*blend
        level = np.log1p(density * (4.7*self.scale**2) / ((n/1_600_000)**.75+.047))
        idx = np.clip(level*147, 0, len(lut)-1).astype('i')
        layer = self.frame[y0:y0+h, x0:x0+w, :3]
        np.add(layer, np.minimum(255-layer, lut[idx]), out=layer)


def palette(colors):
    keys = np.array([rgb(c) for c in colors])
    xp = np.linspace(0, 1, len(keys))
    return np.column_stack([np.interp(np.linspace(0, 1, 768), xp, line) for line in keys.T]).astype('uint8')

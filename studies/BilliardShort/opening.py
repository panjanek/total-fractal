"""Vertical Three Flights opening, in the same coordinates as the draft 09 4K takes."""

import sys
from itertools import product
from math import cos, exp, log, pi, radians, sin

import numpy as np
from matplotlib.backends.backend_agg import RendererAgg
from matplotlib.transforms import Affine2D
from settings import BAR, FPS, RECIPE, REPO

sys.path.insert(0, str(REPO / "studies/BilliardIntro"))
from drawing import AXES, WHITE, Canvas, ease, mix, palette
from film import Opening, vec


class Phone(Canvas):
    def __init__(self, scale=1):
        self.scale = scale
        w, h = 1080 * scale, 1920 * scale
        self.r = RendererAgg(w, h, 72 * scale)
        self.gc = self.r.new_gc()
        self.gc.set_capstyle("round")
        self.gc.set_joinstyle("round")
        self.gc.set_snap(False)
        self.frame = np.asarray(self.r.buffer_rgba())
        self.xy = Affine2D().scale(scale, -scale).translate(0, h)
        self.background = np.empty_like(self.frame)
        y, x = np.ogrid[-1 : 1 : h * 1j, -1 : 1 : w * 1j]
        glow = np.exp(-1.85 * x * x - 1.6 * y * y)
        for channel, (base, add) in enumerate(((0, 3), (3, 7), (11, 12))):
            self.background[:, :, channel] = base + glow * add
        self.background[:, :, 3] = 255


BALL = "#ffb543"
EDGE = "#77f7ff"
CLOUD = ["#000000", "#00306f", "#007dbe", "#00b9d8", "#4de8f7", "#a8f5e4", "#ffcb6e", "#ff8d38", "#fffed7"]
MAGIC = ["#000000", "#251463", "#3d42ce", "#3572f5", "#4deaff", "#affbff", "#ffbf80", "#ff7559", "#fffed7"]


class Intro:
    fast = False

    def __init__(self, canvas=Phone):
        self.scene = Opening()
        self.s = canvas()
        self.luts = [palette(CLOUD), palette(MAGIC), self.scene.palette]
        self.target = None
        self.points = self.scene.track[:150, :2]
        self.total = self.scene.distance[:150]

    def stadium(self, k, dist, t, exit):
        scene, s = self.scene, self.s
        alpha = 1 - ease(exit * 1.52)
        if alpha <= 0.001:
            return
        fast = self.fast
        if fast:
            # Follow the same simulated orbit at the approved higher playback speed.
            start = self.total[15] + 0.34
            dist = start + SPEED * (dist - start)
        center = vec(540, (345 if fast else 373 if k == "B" else 403) - 200 * exit)
        scl = vec(1, -1) * ((926 if fast else 902 if k == "B" else 938) / scene.width)
        line = scene.boundary * scl + center
        glow = "#39c9f8" if k != "C" else "#8b94fd"
        for width, op in [(52, 0.03), (23, 0.07), (13, 0.10), (6, 1), (2, 0.96)]:
            s.line(
                line,
                glow if width > 6 else EDGE if width == 6 else WHITE,
                width,
                op * alpha,
                fill="#03182c" if width == 6 else None,
            )
        i = int(np.searchsorted(self.total, dist, side="right") - 1)
        frac = (dist - self.total[i]) / (self.total[i + 1] - self.total[i])
        head = center + scl * mix(self.points[i], self.points[i + 1], frac)
        self.head = head
        first = max(0, i - (10 if fast else 8))
        tail = 13.2 if fast else 12.4 if k != "B" else 9.6
        for j in range(first, i + 1):
            p = center + scl * self.points[j]
            q = center + scl * self.points[j + 1] if j < i else head
            age = dist - min(dist, self.total[j + 1])
            power = alpha * max(0, 1 - age / tail) ** 1.85 * getattr(self, "traillevel", 1.0)
            tint = BALL if k != "C" else "#ff915c"
            if k == "B" and t < 2.8:
                if j < 4:
                    power *= 0.08
                elif 4 <= j <= 6:
                    tint = AXES[j - 4]
                    power = mix(alpha, power, ease((t - 2.0) / 0.8))
            if power < 0.008:
                continue
            for w, g in ((25, 0.07), (13, 0.16), (6, 1)):
                s.line([p, q], tint, w, power * g)
            s.line([p, q], WHITE, 2, power * 0.72)
            if j < i:
                s.glow(q, 34, tint, power * 0.68)
                s.circle(q, 5, tint, power)
                pulse = 1 - ease(age / (1.26 if fast else 1.05))
                s.circle(q, 6 + (30 if fast else 32) * (1 - pulse), tint, pulse * power, 3)
        if fast:
            # Partial-frame exposure follows the reflected path even at the curved ends.
            step = SPEED * (6.9 + 0.3 * t) / FPS
            for h in range(10, 0, -1):
                trail = dist - step * h * 0.0625
                j = int(np.searchsorted(self.total, trail, side="right") - 1)
                u = (trail - self.total[j]) / (self.total[j + 1] - self.total[j])
                trailhead = center + scl * mix(self.points[j], self.points[j + 1], u)
                s.circle(trailhead, 18, "#ffb545", alpha * 0.25 * (1 - h / 11) ** 1.35)
        alpha *= getattr(self, "balllevel", 1.0)
        s.glow(head, 94, "#ff7600", 0.46 * alpha)
        s.glow(head, 52, BALL, 0.98 * alpha)
        s.circle(head, 21.5 if fast else 19, BALL, alpha)
        s.circle(head, 16.3 if fast else 14.4, "#ffffe4", alpha)

    def geometry(self, k, u, t, exit):
        if k == "B":
            f = ease((t - 1.65) / 6.7)
            yaw = 32 + 93 * f
        else:
            yaw = mix(18 if k == "A" else -24, 125, 1 - (1 - u) ** 1.35)
        pitch = radians(22 + 6 * sin(2 * pi * u) * (1 - exit))
        yaw = radians(yaw)
        axes = np.array(
            [(cos(yaw), -sin(pitch) * sin(yaw)), (0, -cos(pitch)), (-sin(yaw), -sin(pitch) * cos(yaw))]
        )
        axes[:, 1] *= 0.47 / 0.48
        dim = mix(595 if k == "B" else 640, 1004 * 0.96 * 0.72, exit)
        axes *= dim
        center = vec(540, mix(1220 if k == "B" else 1188, 960, exit))
        return axes, center - axes.sum(axis=0) * 0.5

    def cube(self, k, axes, o, n, t, exit):
        s = self.s
        a = 1 - ease((exit - 0.18) / 0.77)
        far = o + (np.cross(axes[:, 0], axes[:, 1]) > 0).astype(int) @ axes
        fronts = []
        if a > 0.001:
            for v in product((0, 1), repeat=3):
                p = o + np.array(v) @ axes
                for d in range(3):
                    if v[d]:
                        continue
                    q = p + axes[d]
                    if min(np.linalg.norm(p - far), np.linalg.norm(q - far)) < 1e-4:
                        s.line([p, q], "#77bbec", 2.5, a * 0.60)
                    else:
                        fronts.append((p, q))
        coords = self.scene.coords
        if n > 0:
            lut = self.luts[1 if k == "C" else 0]
            if exit > 0:
                lut = mix(lut.astype(float), self.luts[2].astype(float), exit).astype("uint8")
            s.plot(coords[:n], o, axes, lut)
            if 800 <= n < 1650:
                fill = 1 - ease((n - 800) / 850)
                for p in o + coords[:n] @ axes:
                    s.circle(p, 1.65, "#94f5ed", fill * 0.85)
        for p, q in fronts:
            s.line([p, q], "#4599c6", 10, 0.105 * a)
            s.line([p, q], "#bbe8ff", 3.3, 0.89 * a)
        if a > 0:
            for j, axis in enumerate(axes):
                s.line([o, o + axis], AXES[j], 4, a * 0.89)
                norm = vec(-axis[1], axis[0]) / np.linalg.norm(axis)
                for z in range(1, 10):
                    pt = o + z * 0.1 * axis
                    off = norm * (8 if z == 5 else 5)
                    s.line([pt - off, pt + off], AXES[j], 2.75, 0.88 * a)
            s.circle(o, 5.0, WHITE, a)
        if k == "B" and t < 2.45:
            pulse = 1 - ease((t - 1.82) / 0.62)
            durations = [
                (self.total[4 + j] - self.total[4]) / (self.total[7] - self.total[4]) * 1.46
                for j in range(4)
            ]
            target = o + coords[0] @ axes
            for j in range(3):
                frac = min(1.0, max(0.0, (t - durations[j]) / (durations[j + 1] - durations[j])))
                leg = axes[j] * coords[0, j] * frac
                other = o + leg
                s.line([o, other], AXES[j], 17, pulse * 0.18)
                s.line([o, other], AXES[j], 8, pulse)
                s.circle(other, 7, AXES[j], pulse)
                b = ease((t - 1.30) / 0.18)
                s.line([target - leg, target], AXES[j], 4, b * pulse, (10, 6))
                for i in range(3):
                    if i != j:
                        s.line(
                            [o + axes[i] * coords[0, i], target - leg], WHITE, 2.4, 0.74 * b * pulse, (6, 9)
                        )
            if t >= 1.46:
                r = ease((t - 1.46) / 0.6)
                s.glow(target, 70, BALL, pulse)
                s.circle(target, 16, WHITE, pulse)
                s.circle(target, 18 + 66 * r, BALL, (1 - r) * pulse, 4)
        elif 0 < n < 3800:
            for idx in range(max(n - 6, 0), n):
                p = o + coords[idx] @ axes
                fade = (1 - (n - 1 - idx) / 6) * (1 - ease(n / 3800))
                s.glow(p, 35, BALL, 0.83 * fade)
                s.circle(p, 8.5, WHITE, fade)

    def draw(self, k, index, frames):
        s = self.s
        s.start()
        t = index / FPS
        u = index / (frames - 1)
        leave = ease((u - 0.754) / 0.246)
        if k == "B":
            # Real flight clock for the measurements. Then show the cloud in time lapse.
            dist = mix(self.total[4], self.total[7], min(1, t / 1.46)) + 6.95 * max(0, t - 2.03)
            v = max(0, (t - 2.03) / ((frames - 1) / FPS - 2.03))
            n = 0 if t < 1.46 else 1 + round(2399999 * np.expm1(15.62 * v) / np.expm1(15.62))
            if t >= 2.03:
                n = max(n, int(np.searchsorted(self.total, dist, side="right") - 7))
            n = min(2400000, n)
        else:
            start = 78 if k == "A" else 2650
            dist = self.total[15] + 0.34 + 6.9 * t + 0.15 * t * t
            if k == "C":
                dist += 4.93
            n = round(exp(mix(log(start), log(2400000), u)))
        self.stadium(k, dist, t, leave)
        self.cube(k, *self.geometry(k, u, t, leave), n, t, leave)
        if k == "B":
            for txt, in_time, out_time, color in [
                ("Three flight lengths", -0.2, 1.53, WHITE),
                ("One point in 3D", 1.53, 3.0, "#ffcb71"),
                ("Repeat at every bounce", 3.0, 4.87, WHITE),
                (f"{n:,} points", 4.87, 6.49, "#7dfce6"),
            ]:
                alpha = ease((t - in_time) / 0.115) * ease((out_time - t) / 0.125)
                if alpha > 0.001:
                    s.text((540, 699), txt, 64, color, alpha, face="segoeuib")
        # Last portion becomes the 120M-point clean master at the exact same camera angle.
        weight = ease(1 - (frames - index) / min(26, 0.07 * frames))
        if weight > 0 and self.target is not None:
            s.frame[:] = mix(s.frame.astype("f"), self.target, weight).astype("uint8")
        return s.frame


SPEED = RECIPE["ballSpeed"]


class Revision(Intro):
    """Draft 02 uses A's cloud clock, a faster independent tracer and two captions."""

    fast = True

    def geometry(self, k, u, t, exit):
        axes, o = super().geometry(k, u, t, exit)
        center = o + 0.5 * axes.sum(axis=0) + vec(0, 112 * (1 - exit))
        axes *= 1 - 0.035 * (1 - exit)
        return axes, center - 0.5 * axes.sum(axis=0)

    def draw(self, k, index, frames):
        frame = super().draw(k, index, frames)
        t = index / FPS
        switch = BAR * 1.25
        for line1, line2, start, end, color in [
            (*RECIPE["titles"][0], -0.16, switch, "#ffc56c"),
            (*RECIPE["titles"][1], switch, 5.04, "#77f2ed"),
        ]:
            alpha = ease((t - start) / 0.135) * ease((end - t) / 0.125)
            if alpha > 0.001:
                for text, y, c in [(line1, 664, WHITE), (line2, 739, color)]:
                    self.s.text((540, y), text, 67, c, alpha, "segoeuib")
        return frame


class Studio(Phone):
    def __init__(self):
        super().__init__(scale=2)

    def plot(self, coords, origin, axes, lut):
        n = len(coords)
        if n < 800:
            return Canvas.plot(self, coords, origin, axes, lut)
        # Match the physical footprint in the draft. Deposits are bilinear at 2x.
        x = np.full(n, origin[0] * 2, dtype="f")
        y = np.full(n, origin[1] * 2, dtype="f")
        for d, (u, v) in enumerate(axes):
            x += coords[:, d] * float(2 * u)
            y += coords[:, d] * float(2 * v)
        x0, y0 = int(x.min()) - 15, int(y.min()) - 15
        w, h = int(x.max()) + 17 - x0, int(y.max()) + 17 - y0
        assert min(x0, y0) > 0 and x0 + w < 2160 and y0 + h < 3840
        x -= x0 + 0.5
        y -= y0 + 0.5
        ix, iy = x.astype("i"), y.astype("i")
        offset = ix + w * iy
        x -= ix
        y -= iy
        bins = np.zeros(w * h, dtype="f")
        for j, wgt in [(0, (1 - x) * (1 - y)), (1, x * (1 - y)), (w, (1 - x) * y), (w + 1, x * y)]:
            bins += np.bincount(offset + j, wgt, minlength=w * h)

        def spread(im):
            blurred = 0.48 * im
            blurred[:, 1:] += 0.26 * im[:, :-1]
            blurred[:, :-1] += 0.26 * im[:, 1:]
            return blurred

        density = bins.reshape(h, w)
        for _ in range(5):
            density = spread(spread(density).T).T
        blend = ease((n - 50000) / 300000)
        if blend:
            soft = density
            for _ in range(8):
                soft = spread(spread(soft).T).T
            density += (soft - density) * blend
        level = np.log1p(density * 18.8 / ((n / 1_600_000) ** 0.75 + 0.047))
        idx = np.clip(level * 147, 0, len(lut) - 1).astype("i")
        layer = self.frame[y0 : y0 + h, x0 : x0 + w, :3]
        np.add(layer, np.minimum(255 - layer, lut[idx]), out=layer)


class Aligned(Revision):
    def geometry(self, k, u, t, exit):
        # Arrive at the matching projection before the old dots dissolve into the
        # fully sampled surface. Otherwise two slightly offset outlines appear.
        stop = 0.937
        arrival = ease((u - 0.765) / (stop - 0.765))
        clock = min(1.0, u + (1 - stop) * ease((u - 0.788) / (stop - 0.788)))
        axes, o = super().geometry(k, clock, t, arrival)
        center = o + 0.5 * axes.sum(axis=0)
        axes[:, 0] *= mix(1.0, (2160.0 * 1080.0 / 2320.0) / 1004.0, arrival)
        return axes, center - 0.5 * axes.sum(axis=0)

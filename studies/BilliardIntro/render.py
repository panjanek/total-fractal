"""Silent stadium introductions. Project successive measurements of one ray."""

import argparse
import json
from itertools import product
from math import atan2, cos, expm1, pi, radians, sin
from pathlib import Path
import subprocess as sp

import numpy as np
from PIL import Image

from drawing import AXES, GOLD, MINT, MUTED, WHITE, Canvas, ease, mix, palette
from orbit import orbit, wall

HERE = Path(__file__).resolve().parent
WORK = HERE.parents[1] / "runs/billiard-intro"
GALLERY = HERE.parents[1] / "runs/billiard-film-02/gallery/introductions"
SHOTS = json.loads((HERE / "shots.json").read_text(encoding="utf-8-sig"))
FPS = 30
START = 4.8
SLOT = 3.25
FLIGHT = 1.28
SKIP = 4

COOL = ['#000000', '#091439', '#173a7d', '#2d7cb9', '#26c4c0', '#8affeb', '#ffefaf', '#ffffff']
AMBER = ['#000000', '#06213f', '#0a5778', '#1d99a0', '#63ebe8', '#fed886', '#fe7c47', '#fffdeb']
IRIS = ['#000000', '#130d42', '#353286', '#6253d7', '#ae8ff5', '#71dbfa', '#81fae9', '#ffffff']


def vec(x, y):
    return np.array([x, y], dtype=float)


def norm(p):
    return float(np.hypot(*p))


def trajectory(shot):
    key = [shot[k] for k in ("half", "start", "tangent", "points")]
    f = WORK / ("track-" + "-".join(map(str, key)) + ".npy")
    if not f.exists():
        a, start, p, n = key
        path = orbit(a, start, p, n+SKIP+4)
        distance = np.hypot(np.diff(path[:, 0]), np.diff(path[:, 1]))
        if (not np.isfinite(path).all() or distance.min() <= 0 or
                np.max(np.abs(distance-path[1:, 3])) > 1e-8):
            raise ValueError("Invalid impact sequence")
        np.save(f, path)
    return np.load(f, mmap_mode='r')


class Scene:
    def __init__(self, shot, scale=1):
        self.shot = shot
        self.s = Canvas(scale)
        self.a = shot['half']
        self.width = 2*(self.a+1)
        self.dim = shot['dimensions']
        self.perimeter = shot["mode"] == "position"
        self.duration = shot['seconds']
        self.number = shot['points']
        self.palette = palette(IRIS if self.perimeter else AMBER if self.dim == 3 else COOL)
        self.track = trajectory(shot)
        self.distance = np.cumsum(self.track[:, 3])
        # Each successive bounce advances the observation window by one.
        values = self.track[SKIP+1:, 2] if self.perimeter else self.track[SKIP+1:, 3] / self.width
        self.coords = np.lib.stride_tricks.sliding_window_view(values.astype('f'), self.dim)[:self.number]
        self.boundary = np.array([wall(z, self.a) for z in np.linspace(0, 1, 481)])
        self.point_time = START + SLOT*self.dim
        self.last = SKIP + self.dim
        self.rush = self.point_time + 1.45
        self.period = self.duration - 1/FPS - self.rush
        self.path_length = self.distance[self.last+self.number-1] - self.distance[self.last]
        self.growth = 1.81
        self.normalization = 1 + self.path_length / (1.2 * expm1(self.growth * self.period))

    def clock(self, t):
        """Arc length travelled, including deliberate pauses at the first measured hits."""
        if t < START:
            return self.distance[SKIP] * t / START
        if t < self.point_time:
            k = min(self.dim-1, int((t-START)/SLOT))
            frac = min(1., (t-START-SLOT*k)/FLIGHT)
            return mix(self.distance[SKIP+k], self.distance[SKIP+k+1], frac)
        dt = max(0, t-self.rush)
        if dt >= self.period:
            return self.distance[self.last+self.number-1]
        run = 1.2 * expm1(self.growth*dt)
        return self.distance[self.last] + self.path_length * self.normalization * run / (self.path_length + run)

    def geometry(self, t):
        self.t = t
        self.age = t - self.rush
        self.spread = ease((self.age-1.6)/2.4)
        self.split = ease((t-3.15)/1.62)
        self.visibility = 1-ease((self.age-1.38)/1.12)
        self.guide = ease((t-3.95)/1.1) * (1-ease((self.age-.65)/1.15))
        self.radius = mix(1340, 796, self.split)/self.width
        self.centre = vec(960-490*self.split-220*self.spread, 568-52*self.split)
        self.scale = vec(self.radius, -self.radius)
        # In the flight example the square opens up when the third distance arrives.
        unfold = 0 if self.dim == 2 else 1 if self.perimeter else ease((t-10.87)/1.37)
        spin = max(0, self.age-2)
        yaw = radians(32*unfold + (0 if self.dim == 2 else (12.7 if self.perimeter else 16.4)*spin*ease(spin/2.5)))
        pitch = radians((23 + 5*sin(spin*.75))*unfold)
        side = mix(568, 454, unfold) * mix(1, 1.42 if self.dim == 2 else 1.29, self.spread)
        axes = [vec(cos(yaw), -sin(pitch)*sin(yaw)), vec(0, -cos(pitch))]
        if self.dim == 3:
            axes.append(unfold * vec(-sin(yaw), -sin(pitch)*cos(yaw)))
        self.axes = np.array(axes)*side
        centre = vec(mix(1412, 960, self.spread), mix(528, 532, self.spread))
        self.origin = centre - self.axes.sum(axis=0)*.5
        self.dist = self.clock(t)
        self.hit = np.searchsorted(self.distance, self.dist, side='right')-1
        self.count = max(0, self.hit-self.last+1) if t >= self.point_time else 0

    def trail(self, track, distance, dist, color, alpha):
        s = self.s
        # Only draw the last few flights, with constant-distance fading behind the ball.
        pts = track[:, :2]
        head = np.searchsorted(distance, dist, side='right')-1
        fraction = (dist-distance[head]) / track[head+1, 3]
        pos = mix(pts[head], pts[head+1], fraction)
        ball = self.centre + pos*self.scale
        reach = 1.65*self.width
        start = int(np.searchsorted(distance, dist-reach, side="left"))
        for i in range(max(start-1, 0), head+1):
            end = dist if i == head else distance[i+1]
            p = self.centre + pts[i]*self.scale
            q = ball if i == head else self.centre + pts[i+1]*self.scale
            for j in range(54):
                weight = max(0, 1-(dist-mix(distance[i], end, (j+.5)/54))/reach)
                s.line([mix(p, q, j/54), mix(p, q, (j+1)/54)], color, 2+2*weight,
                       alpha*.78*weight**1.5)
            if i < head:
                weight = max(0, 1-(dist-end)/reach)
                s.circle(q, 4.5, WHITE, weight*alpha)
        return ball

    def trails(self, alpha):
        return self.trail(self.track, self.distance, self.dist, '#61cafa', alpha)

    def table(self):
        s, t, alpha = self.s, self.t, self.visibility
        if alpha <= .001:
            return
        path = self.boundary * self.scale + self.centre
        s.line(path, '#339cf9', 26, .035*alpha)
        s.line(path, '#55c9ff', 11, .13*alpha)
        s.line(path, '#71dcd2', 4.5, alpha, fill='#081d2e')
        s.line(path, '#e3ffff', 1.4, .94*alpha)
        self.head = self.trails(alpha)
        if self.perimeter:
            origin = self.centre + vec(self.width/2*self.radius, 0)
            s.circle(origin, 6, WHITE, self.guide)
            s.text(origin + vec(22,-6), "0", 25, WHITE, self.guide, "consola")
        else:
            width = self.width*self.radius
            y = self.centre[1] + self.radius + 78
            a, b = self.centre[0] - width/2, self.centre[0] + width/2
            for x1, x2 in ((a, self.centre[0]-113), (self.centre[0]+113, b)):
                s.line([(x1,y),(x2,y)], MUTED, 1.7, self.guide*.75)
            for x in (a,b):
                s.line([(x,y-8),(x,y+8)], MUTED, 2, self.guide)
            s.text((self.centre[0],y), "Width = 1.00", 30, MUTED, self.guide)
        s.ball(self.head, MINT, alpha, 13-3*self.split)
        if self.perimeter:
            s.text((self.centre[0], 801), "One lap = 1.00", 30, MUTED, self.guide)

    def grid(self):
        s = self.s
        alpha = ease((self.t-3.85)/1.18) * (1-ease((self.age-2.7)/2.65))
        if alpha <= 0:
            return
        o = self.origin
        axes = self.axes
        cube = self.dim == 3 and norm(axes[2]) > 1
        n = 3 if cube else 2
        for bit in product((0,1), repeat=n):
            if not any(bit):
                continue
            start = o + np.array(bit) @ axes[:n]
            for i in range(n):
                if not bit[i]:
                    s.line([start, start+axes[i]], '#80b2db', 1.8, alpha*(.38 if cube else .66))
        if not cube:
            for i in (0,1):
                for f in (.2,.4,.6,.8):
                    p = o + axes[i]*f
                    s.line([p,p+axes[1-i]], '#77aeed', 1, alpha*.24, [3,7])
        for i, d in enumerate(axes[:n]):
            v = d/norm(d)
            a = alpha * min(1, norm(d)/122)
            s.line([o, o+d], AXES[i], 2.4, a*.65)
            tick = vec(-v[1],v[0])
            for j in range(1,11):
                p = o + d*(j/10)
                h = 6 if j%5 == 0 else 3
                s.line([p-tick*h, p+tick*h], AXES[i], 1.45, a*.63)
            s.text(o+d+v*30, 'xyz'[i], 36, AXES[i], a, 'consolab')
        s.circle(o, 4, WHITE, alpha)

    def measure(self):
        s, t, o = self.s, self.t, self.origin
        if self.guide <= 0:
            return
        axes = self.axes
        vals = self.coords[0]
        ends = axes * vals[:,None]
        for k in range(self.dim):
            dt = t-START-k*SLOT
            if dt < 0:
                continue
            color = AXES[k]
            value = vals[k]
            idx = SKIP+k+1
            q = self.centre + self.track[idx,:2]*self.scale
            u = ease((dt-FLIGHT-.62)/1.03)
            lit = self.guide * (1-ease((dt-SLOT+.12)/.42))
            end = o + ends[k]
            if dt >= FLIGHT:
                if self.perimeter:
                    f = ease((dt-FLIGHT)/.58)
                    src = np.array([wall(z,self.a) for z in np.linspace(0, value*f, 125)])
                    src = self.centre + src*self.scale
                    # Unroll the measured arc into its own straight, graduated segment.
                    edges = np.diff(src, axis=0)
                    angles = np.unwrap(np.arctan2(edges[:, 1], edges[:, 0]))
                    target = atan2(*ends[k][::-1])
                    target += 2*pi*round((angles.mean()-target)/(2*pi))
                    theta = mix(angles, target, u)
                    # Preserve the order along the arc as its curvature tends to zero.
                    step = mix(np.hypot(*edges.T), norm(ends[k])/len(edges), u**.61)
                    straight = step[:,None] * np.column_stack((np.cos(theta), np.sin(theta)))
                    rail = np.vstack((vec(0,0), straight.cumsum(axis=0)))
                    rail -= rail.mean(axis=0)
                    rail += mix(src.mean(axis=0), (o+end)/2, u) - vec(0, 40*sin(pi*u))
                else:
                    p = self.centre + self.track[idx-1,:2]*self.scale
                    mid = mix((p+q)/2, (o+end)/2, u) - vec(0, 115*sin(pi*u))
                    start_angle, target = atan2(*(q-p)[::-1]), atan2(*ends[k][::-1])
                    angle = start_angle + ((target-start_angle+pi)%(2*pi)-pi)*u
                    half = vec(cos(angle), sin(angle))*mix(norm(q-p), norm(ends[k]), u)*.5
                    rail = np.stack([mid-half, mid+half])
                    s.line([p,q], color, 3, lit*.42)
                opacity = self.guide*ease((dt-FLIGHT)/.13)
                s.line(rail, color, 12, .17*opacity)
                s.line(rail, color, 5, opacity)
                s.circle(rail[0], 5, color, opacity)
                s.circle(rail[-1], 7, color, opacity)
                if lit > 0:
                    s.circle(q, 18, color, lit, 2.8)
                    s.ball(q, color, lit)
                s.text((1412+(k-(self.dim-1)/2)*212, 948), f"{'xyz'[k]} = {value:.2f}", 35, color,
                       self.guide*ease((dt-FLIGHT-.18)/.36), "consolab")
            elif not self.perimeter:
                p = self.centre + self.track[idx-1,:2]*self.scale
                s.line([p, self.head], color, 4, lit)
                s.circle(p, 5, color, lit)
            if u > .98 and self.t < self.point_time:
                # The last measured axis meets the previous ones at the sample.
                if k == 1 and self.dim == 3 and self.t > START+2*SLOT:
                    base = o+ends[0]+ends[1]
                    for j in (0,1):
                        s.line([o+ends[j], base], WHITE, 1.8, self.guide*.32, (4,7))

        guide = ease((t-self.point_time+.34)/.45)*self.guide
        if guide > 0:
            target = o+ends.sum(axis=0)
            if self.dim == 2:
                for j in (0,1):
                    s.line([o+ends[j],target], AXES[1-j], 2.6, guide, (6,7))
            else:
                for j in range(3):
                    corner = target-ends[j]
                    for i in range(3):
                        if i != j:
                            s.line([o+ends[i], corner], WHITE, 1.65, guide*.53, (4,7))
                    s.line([corner,target], AXES[j], 2.6, guide, (5,6))
            flash = ease((t-self.point_time)/.14)*self.guide
            s.ball(target, GOLD, flash, 9.5)
            f = ease((t-self.point_time)/.92)
            s.circle(target, 13+35*f, GOLD, (1-f)*flash, 2.7)

    def titles(self):
        t = self.t
        s = self.s
        def title(text, a, b):
            alpha = ease((t-a)/.33) * ease((b-t)/.33)
            s.text((960, 105+8*(1-alpha)), text, 53, WHITE, alpha)

        title("Chaos in a Bunimovich stadium", -.35, 3.98)
        title("Measure from zero along the wall" if self.perimeter else "The first flight length sets x",
              4, 8.08)
        title("The next bounce sets y" if self.perimeter else "The next flight length sets y", 8.08, 11.07)
        if self.dim == 3:
            title("A third measurement adds depth", 11.07, self.point_time-.10)
        unit = "positions" if self.perimeter else "lengths"
        title(("Three " if self.dim == 3 else "Two ") + unit + " make one point", self.point_time-.10, self.rush+.88)
        title("Plot a new point at every bounce", self.rush+.9, self.rush+3.45)
        if self.age > 1.85:
            s.text((960, 1000), f"{self.count:,} points", 32, MUTED, ease((self.age-1.85)/.64), "consola")

    def draw(self, t):
        self.s.start()
        self.geometry(t)
        self.table()
        self.grid()
        if self.count > 0:
            self.s.plot(self.coords[:self.count], self.origin, self.axes, self.palette)
        self.measure()
        self.titles()
        return self.s.frame


def movie(scene):
    slug = scene.shot['id']
    path = GALLERY / (slug+".mp4")
    tmp = WORK / (slug+".tmp.mp4")
    command = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pixel_format", "rgba",
               "-video_size", "1920x1080", "-framerate", str(FPS), "-i", "-", "-an", "-c:v",
               "libx264", "-pix_fmt", "yuv420p", "-preset", "medium", "-threads", "7",
               "-crf", "14", "-movflags", "+faststart", tmp]
    with sp.Popen(command, stdin=sp.PIPE) as proc:
        for i in range(scene.duration*FPS):
            if i % 120 == 0:
                print(slug, i//FPS, flush=True)
            proc.stdin.write(scene.draw(i/FPS))
        proc.stdin.close()
        if proc.wait():
            raise RuntimeError(f"Encoding failed for {slug}")
    tmp.replace(path)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", nargs="+", choices=[s["id"] for s in SHOTS])
    parser.add_argument("--frames", type=float, nargs="+", help="Render selected seconds to the work folder")
    args = parser.parse_args()
    GALLERY.mkdir(exist_ok=True, parents=True)
    WORK.mkdir(exist_ok=True, parents=True)
    for shot in SHOTS:
        if args.only and shot['id'] not in args.only:
            continue
        scene = Scene(shot)
        if args.frames:
            for t in args.frames:
                frame = scene.draw(t)
                Image.fromarray(frame).convert("RGB").save(WORK / f"{shot['id']}-{t:g}.jpg", quality=96, subsampling=0)
        else:
            movie(scene)

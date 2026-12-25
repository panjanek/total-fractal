"""32-second Three Flights opener for the scored billiards edit."""

from math import cos, expm1, pi, radians, sin, tau
import json
import subprocess as sp

import numpy as np
from PIL import Image

from drawing import AXES, WHITE, MUTED, GOLD, ease, mix
from render import Scene, FPS, HERE, WORK, SHOTS, SKIP, START, SLOT, vec, norm

CUT = HERE.parents[1] / "runs/billiard-film-03"
STRETCH = json.loads((HERE.parent/"BilliardFilm/recipes/stretch.billiard.json").read_text(encoding="utf-8-sig"))
FIRST_FLIGHT = 8.5
SAMPLE = 2.75
FIRST = FIRST_FLIGHT + 3*SAMPLE
SHIFT = 17.98
FOURTH = 18.77
CONTACT = 19.58
SECOND = 20.60
RUN = 21.48
HANDOFF = 28
BLEND = .68
END = 32


def color_mix(a, b, t):
    parts = zip(bytes.fromhex(a[1:]), bytes.fromhex(b[1:]))
    return "#" + "".join(f"{round(mix(x,y,t)):02x}" for x,y in parts)


class Opening(Scene):
    def __init__(self):
        shot = next(s for s in SHOTS if s["id"] == "three-flights")
        super().__init__(dict(shot, seconds=END, points=2_400_000))
        if self.a != STRETCH["table"]["halfLength"] or STRETCH["frames"] != FPS*(END-HANDOFF):
            raise ValueError("Check handoff geometry and frame count")
        self.final_distance = self.distance[self.last+self.number-1]

    def clock(self, t):
        now = self.time
        if now < FIRST_FLIGHT:
            return self.distance[SKIP] * now / FIRST_FLIGHT
        if now < FIRST:
            return super().clock(t)
        if now < RUN:
            f = min(1., max(0., (now-FOURTH)/(CONTACT-FOURTH)))
            return mix(self.distance[self.last], self.distance[self.last+1], f)
        start = self.distance[self.last+1]
        if now >= HANDOFF:
            return self.final_distance
        # An exponential clock, eased into the last section of the stored trajectory.
        rate = 2.64
        span = self.final_distance-start
        run = 1.15*expm1(rate*(now-RUN))
        maximum = 1.15*expm1(rate*(HANDOFF-RUN))
        return start + (span+span*span/maximum) * run/(span+run)

    def geometry(self, now):
        self.time = now
        # Keep the original demonstration's rail animation on a local clock.
        if now < FIRST_FLIGHT:
            t = max(0, START + now - FIRST_FLIGHT)
        elif now < FIRST:
            t = START + (now-FIRST_FLIGHT)*SLOT/SAMPLE
        else:
            t = min(self.point_time+now-FIRST, self.rush) if now < RUN else self.rush+now-RUN
        super().geometry(t)
        if FIRST <= now < SECOND:
            self.count = 1
        if now < FIRST:
            return

        # Rotate into the same orthographic projection and pixel aspect as the CLI.
        spread = ease((self.age-.95)/2.35)
        self.spread = spread
        self.visibility = 1-ease((self.age-.93)/1.20)
        self.guide = 1-ease((self.age-.26)/.90)
        self.centre = vec(470-240*spread, 516)
        a, b = STRETCH["camera"], STRETCH["to"]["camera"]
        u = max(0, (now-HANDOFF)*FPS/(STRETCH["frames"]-1))
        alpha = u-STRETCH["ease"]*sin(tau*u)/tau
        move = ease((now-RUN-1.6)/(HANDOFF-RUN-1.6))
        yaw = radians(mix(32, -mix(a["yaw"], b["yaw"], alpha), move))
        pitch = radians(mix(23, -mix(a["pitch"], b["pitch"], alpha), move))
        # Leave space for the point count while the cube is still visible.
        growth = ease((self.age-3.1)/(HANDOFF-RUN-3.1))
        size = mix(mix(454, 568, spread), 1080*.96*mix(a["zoom"], b["zoom"], alpha), growth)
        self.axes = size*np.array([(cos(yaw), -sin(pitch)*sin(yaw)),
                                   (0, -cos(pitch)), (-sin(yaw), -sin(pitch)*cos(yaw))])
        self.axes[:,1] *= mix(1, .47/.48, spread)
        self.origin = vec(mix(1412, 960, spread), mix(528, 540, growth)) - self.axes.sum(axis=0)*.5

    def guide_point(self, lengths, alpha, pulse):
        if alpha <= .001:
            return
        s, o = self.s, self.origin
        ends = self.axes*lengths[:,None]
        target = o+ends.sum(axis=0)
        for j in range(3):
            corner = target-ends[j]
            for i in range(3):
                if i != j:
                    s.line([o+ends[i], corner], WHITE, 1.65, alpha*.5, (4,7))
            s.line([corner,target], AXES[j], 2.6, alpha, (5,6))
        s.ball(target, GOLD, alpha, 9.5)
        s.circle(target, 13+35*pulse, GOLD, (1-pulse)*alpha, 2.7)

    def measure(self):
        now = self.time
        if now < SHIFT:
            super().measure()
            return
        if self.guide <= .001:
            return
        s, o = self.s, self.origin
        first, second = self.coords[:2]
        shift = ease((now-SHIFT)/.80)
        # Discard x. Carry y and z onto their new axes without changing either length.
        self.guide_point(first, 1-shift, 1)
        for j in range(3):
            dest = max(0, j-1)
            alpha = self.guide*(1-shift if j == 0 else 1)
            col = color_mix(AXES[j], AXES[dest], shift)
            rail = mix(self.axes[j], self.axes[dest], shift)*first[j]
            if j == 0:
                rail *= 1-shift
                alpha *= 1-ease(shift*1.6)
            s.line([o, o+rail], col, 11, .13*alpha)
            s.line([o, o+rail], col, 5, alpha)
            s.circle(o+rail, 7, col, alpha)
            x = 1412+(j-shift-1)*212
            axis = 'xyz'[dest if shift > .5 else j]
            s.text((x,948), f"{axis} = {first[j]:.2f}",35,col,alpha,"consolab")
        s.circle(o, 5, WHITE, self.guide)
        if now < FOURTH:
            return
        color = AXES[2]
        p, q = self.centre + self.track[self.last:self.last+2,:2]*self.scale
        s.line([p, self.head if now < CONTACT else q], color, 4, self.guide)
        if now < CONTACT:
            return
        u = ease((now-CONTACT-.19)/.72)
        v = self.axes[2]*second[2]
        mid = mix((p+q)/2, o+v/2, u) - vec(0, 90*sin(pi*u))
        theta = np.arctan2(*(q-p)[::-1])
        theta += ((np.arctan2(*v[::-1])-theta+pi)%tau-pi)*u
        half = vec(cos(theta), sin(theta))*mix(norm(q-p), norm(v), u)/2
        s.line([mid-half, mid+half], color, 12, self.guide*.16)
        s.line([mid-half, mid+half], color, 5, self.guide)
        s.circle(mid-half, 5, color, self.guide)
        s.circle(mid+half, 7, color, self.guide)
        s.text((1624,948),f"z = {second[2]:.2f}",35,color,self.guide*ease((now-CONTACT)/.27),"consolab")
        self.guide_point(second, ease((now-SECOND+.06)/.15)*self.guide, ease((now-SECOND)/.76))

    def titles(self):
        t = self.time
        def title(text, a, b, y=105, size=53, color=WHITE):
            opacity = ease((t-a)/.28)*ease((b-t)/.28)
            self.s.text((960,y), text, size, color, opacity)

        title("This shape is called a Bunimovich stadium.", -.3, 7.60)
        title("The ball bounces in a seemingly random pattern.", .15, 3.92, 982, 46)
        title("This is deterministic chaos.", 3.92, 7.60, 982, 48, AXES[0])
        title("The first flight length sets x", 7.70, 11.22)
        title("The next flight length sets y", 11.22, 13.95)
        title("A third flight adds depth", 13.95, 16.41)
        title("Three lengths make one point", 16.41, 17.96)
        title("Keep the last two lengths", 17.96, 19.64)
        title("One new flight gives the next point", 19.64, 21.72)
        title("Plot a point at every bounce", 21.72, 24.02)
        if 22.95 < t < HANDOFF+.18:
            opacity = ease((t-22.95)/.6)*ease((HANDOFF+.18-t)/.5)
            self.s.text((960,1006),f"{self.count:,} points",32,MUTED,opacity,"consola")


def render():
    WORK.mkdir(exist_ok=True, parents=True)
    scene = Opening()
    path = CUT/"gallery/opening.mp4"
    out = CUT/"opening.tmp.mp4"
    raw = ["-f", "rawvideo", "-pix_fmt", "rgba"]
    decode = ["ffmpeg", "-v", "error", "-i", CUT/"stretch.mp4", *raw, "-"]
    encode = ["ffmpeg", "-y", "-v", "error", *raw, "-s", "1920x1080", "-r", str(FPS), "-i", "-",
              "-an", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "medium", "-threads", "6",
              "-crf", "14", "-movflags", "+faststart", out]
    with sp.Popen(decode, stdout=sp.PIPE) as source, sp.Popen(encode, stdin=sp.PIPE) as job:
        for i in range(END*FPS):
            t = i/FPS
            if t < HANDOFF:
                job.stdin.write(scene.draw(t))
                continue
            data = source.stdout.read(1920*1080*4)
            if len(data) != 1920*1080*4:
                raise RuntimeError("Missing frames from the closing Three Flights surface")
            if t < HANDOFF+BLEND:
                surface = Image.frombytes("RGBA", (1920,1080), data)
                data = Image.blend(Image.fromarray(scene.draw(t)), surface, ease((t-HANDOFF)/BLEND)).tobytes()
            job.stdin.write(data)
        job.stdin.close()
        if job.wait() or source.wait():
            raise RuntimeError("Failed to render opening")
    out.replace(path)


if __name__ == "__main__":
    render()

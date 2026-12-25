"""40-second Three Flights opener for the scored billiards edit."""

from pathlib import Path
from math import cos, expm1, pi, radians, sin, tau
import json
import subprocess as sp

import numpy as np
from PIL import Image

from orbit import orbit, trace
from drawing import AXES, WHITE, MUTED, GOLD, ease, mix
from render import Scene, FPS, HERE, WORK, SHOTS, SKIP, START, SLOT, vec, norm

CUT = HERE.parents[1] / "runs/billiard-film-09"
STRETCH = json.loads((HERE.parent/"BilliardFilm/recipes/stretch.billiard.json").read_text(encoding="utf-8-sig"))
LEAD = 8
OFFSET_WIDTH = .0001
FIRST_FLIGHT = LEAD + 8.5
SAMPLE = 2.75
FIRST = FIRST_FLIGHT + 3*SAMPLE
SHIFT = LEAD + 17.98
FOURTH = LEAD + 18.77
CONTACT = LEAD + 19.58
SECOND = LEAD + 20.60
RUN = LEAD + 21.48
HANDOFF = LEAD + 28
BLEND = .68
END = LEAD + 32


def color_mix(a, b, t):
    parts = zip(bytes.fromhex(a[1:]), bytes.fromhex(b[1:]))
    return "#" + "".join(f"{round(mix(x,y,t)):02x}" for x,y in parts)


class Opening(Scene):
    def __init__(self, scale=1):
        shot = next(s for s in SHOTS if s["id"] == "three-flights")
        super().__init__(dict(shot, seconds=END, points=2_400_000), scale)
        if self.a != STRETCH["table"]["halfLength"] or STRETCH["frames"] != FPS*(END-HANDOFF):
            raise ValueError("Check handoff geometry and frame count")
        self.final_distance = self.distance[self.last+self.number-1]

        # Reverse the existing ray through eleven impacts. The cyan launch
        # then runs continuously into the very same measured flights.
        back = orbit(self.a, shot["start"], -shot["tangent"], 12)
        launch = np.vstack((back[:0:-1], self.track[:SKIP+1]))
        launch[1:, 3] = np.linalg.norm(np.diff(launch[:, :2], axis=0), axis=1)
        launch[0, 3] = 0
        self.lead = launch
        self.lead_distance = np.cumsum(launch[:, 3])

        # Both rays leave the same flat wall at time zero with one shared
        # outgoing velocity. The second starting point is just to the right.
        self.velocity = (launch[1, :2]-launch[0, :2])/launch[1, 3]
        self.other, self.other_distance = self.companion(OFFSET_WIDTH)

    def companion(self, gap):
        shifted = self.lead[0, :2] + vec(self.width*gap, 0)
        if abs(shifted[0]) > self.a or shifted[1] != -1:
            raise ValueError("Both launches must be on the lower straight wall")
        other = trace(self.a, shifted, self.velocity, 80)
        return other, np.cumsum(other[:, 3])

    def trails(self, alpha):
        if self.time >= FIRST_FLIGHT:
            return super().trails(alpha)
        d = self.lead_distance[-1]*self.time/FIRST_FLIGHT
        head = self.trail(self.lead, self.lead_distance, d, '#61cafa', alpha)
        opacity = ease((14.95-self.time)/.95)
        if opacity > .001:
            other = self.trail(self.other, self.other_distance, d, GOLD, opacity)
            self.s.glow(other, 50, GOLD, .66*opacity)
            self.s.circle(other, 17, GOLD, opacity)
            self.s.circle(other, 10.5, '#fff0cb', opacity)
        return head

    def clock(self, t):
        now = self.time
        if now < FIRST_FLIGHT:
            return max(0, self.distance[SKIP] - self.lead_distance[-1]*(1-now/FIRST_FLIGHT))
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
            t = max(0, START + 1.65*(now - FIRST_FLIGHT))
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
        u = max(0, (now-HANDOFF)*FPS*self.s.scale/(STRETCH["frames"]*self.s.scale-1))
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

        title("This shape is called a Bunimovich stadium.", -.3, 15.60)
        title("Two balls. Same speed. Same direction.", .05, 3.55, 982, 46)
        title(f"They start just {100*OFFSET_WIDTH:g}% of the stadium width apart.", 3.55, 7.30, 982, 46, GOLD)
        title("Curved walls magnify that tiny difference.", 7.30, 12.30, 982, 46)
        title("This is deterministic chaos.", 12.30, 15.60, 982, 48, AXES[0])
        t -= LEAD
        title("The first flight length sets x", 7.70, 11.22)
        title("The next flight length sets y", 11.22, 13.95)
        title("A third flight adds depth", 13.95, 16.41)
        title("Three lengths make one point", 16.41, 17.96)
        title("Keep the last two lengths", 17.96, 19.64)
        title("One new flight gives the next point", 19.64, 21.72)
        title("Plot a point at every bounce", 21.72, 24.02)
        if 22.95 < t < HANDOFF-LEAD+.18:
            opacity = ease((t-22.95)/.6)*ease((HANDOFF-LEAD+.18-t)/.5)
            self.s.text((960,1006),f"{self.count:,} points",32,MUTED,opacity,"consola")


def render(cut, scale, probe=None, crf=14):
    WORK.mkdir(exist_ok=True, parents=True)
    scene = Opening(scale)
    fps, size = FPS*scale, (1920*scale, 1080*scale)
    path = cut/"gallery/opening.mp4"
    out = cut/"opening.tmp.mp4"
    raw = ["-f", "rawvideo", "-pix_fmt", "rgba"]
    decode = ["ffmpeg", "-v", "error", "-i", cut/"stretch.mp4", *raw, "-"]
    encode = ["ffmpeg", "-y", "-v", "error", *raw, "-s", f"{size[0]}x{size[1]}", "-r", str(fps), "-i", "-",
              "-an", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-preset", "medium", "-threads", "6",
              "-crf", str(crf), "-movflags", "+faststart", out]
    with sp.Popen(decode, stdout=sp.PIPE) as source, sp.Popen(encode, stdin=sp.PIPE) as job:
        indices = range(END*fps) if not probe else range(HANDOFF*fps-probe, HANDOFF*fps+probe)
        for i in indices:
            t = i/fps
            if t < HANDOFF:
                job.stdin.write(scene.draw(t))
                continue
            data = source.stdout.read(size[0]*size[1]*4)
            if len(data) != size[0]*size[1]*4:
                raise RuntimeError("Missing frames from the closing Three Flights surface")
            if t < HANDOFF+BLEND:
                surface = Image.frombytes("RGBA", size, data)
                data = Image.blend(Image.fromarray(scene.draw(t)), surface, ease((t-HANDOFF)/BLEND)).tobytes()
            job.stdin.write(data)
        job.stdin.close()
        if job.wait() or source.wait():
            raise RuntimeError("Failed to render opening")
    out.replace(path)


def native_trial():
    """Benchmark two seconds of the divergence at native UHD and 60 distinct frames/s."""
    import time
    destination = CUT/"gallery/lab"
    destination.mkdir(parents=True, exist_ok=True)
    out = CUT/"intro-4k.tmp.mp4"
    scene = Opening(scale=2)
    command = ["ffmpeg", "-y", "-v", "error", "-f", "rawvideo", "-pix_fmt", "rgba",
               "-s", "3840x2160", "-r", "60", "-i", "-", "-an", "-c:v", "libx264",
               "-pix_fmt", "yuv420p", "-preset", "medium", "-threads", "6",
               "-crf", "14", "-movflags", "+faststart", out]
    start = time.perf_counter()
    with sp.Popen(command, stdin=sp.PIPE) as job:
        for i in range(120):
            job.stdin.write(scene.draw(9+i/60))
        job.stdin.close()
        if job.wait():
            raise RuntimeError("Failed to render opening test")
    elapsed = time.perf_counter()-start
    print(f"UHD opening, 120 frames in {elapsed:.2f} s ({elapsed/120:.3f} s per frame)")
    out.replace(destination/"launch.mp4")


if __name__ == "__main__":
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--native-trial", action="store_true", help="Render a short 4K60 opening test")
    parser.add_argument("--scale", type=int, choices=[1, 2], default=1)
    parser.add_argument("--work", type=Path, default=CUT)
    parser.add_argument("--probe", type=int, help="Draw this many frames either side of the handoff")
    parser.add_argument("--crf", type=int, default=14, help="H.264 constant rate factor for the opening")
    args = parser.parse_args()
    if args.native_trial:
        native_trial()
    else:
        render(args.work, args.scale, args.probe, args.crf)

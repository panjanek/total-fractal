"""Compare four horizontal offsets at synchronous unit speed in the same stadium."""

import argparse
import subprocess as sp

import numpy as np

from drawing import GOLD, MINT, MUTED, WHITE
from film import CUT, FIRST_FLIGHT, FPS, Opening, WORK, norm, vec

SECONDS = 15
GAPS = (1e-3, 1e-4, 1e-5, 1e-6)


def check(scene, cases):
    """Check equal launch vectors, constant initial gaps and specular reflections."""
    distances = np.arange(SECONDS*FPS)*scene.lead_distance[-1]/(FIRST_FLIGHT*FPS)

    def sample(track, distance):
        return np.stack([np.interp(distances, distance, track[:, i]) for i in (0, 1)], axis=1)

    lead = sample(scene.lead, scene.lead_distance)
    for gap, track, arc in cases:
        velocity = np.diff(track[:, :2], axis=0)/track[1:, 3, None]
        np.testing.assert_allclose(velocity[0], scene.velocity, rtol=0, atol=2e-15)
        assert track[0, 1] == scene.lead[0, 1] == -1 and arc[-1] > distances[-1]
        delta = np.linalg.norm(sample(track, arc)-lead, axis=1)/scene.width
        before = distances < min(scene.lead_distance[1], arc[1])
        np.testing.assert_allclose(delta[before], gap, rtol=0, atol=1e-15)
        normals = track[1:, :2].copy()
        normals[:, 0] -= np.clip(normals[:, 0], -scene.a, scene.a)
        np.testing.assert_allclose(np.linalg.norm(normals, axis=1), 1)
        np.testing.assert_allclose(np.linalg.norm(velocity, axis=1), 1)
        n, v = normals[:-1], velocity[:-1]
        np.testing.assert_allclose(v-2*n*(n*v).sum(axis=1, keepdims=True), velocity[1:], atol=1e-12)
        first = np.flatnonzero(delta >= .1)[0]
        hits = np.searchsorted(arc, distances[first], side="right")-1
        print(f"From {100*gap:g}% to 10% of the width in {first/FPS:.2f} s after {hits} gold impacts")


def number(x):
    digits = 1 if x >= 1 else 2 if x >= .1 else 3 if x >= .01 else 4
    return f"{x:.{digits}f}%"


def frame(scene, cases, i):
    s = scene.s
    s.start()
    t = i/FPS
    s.text((490, 53), "Same speed and direction, four starting gaps", 40, WHITE)
    s.text((1335, 54), "Gaps as a percentage of stadium width", 30, MUTED)
    s.text((1760, 55), f"{t:4.1f} s", 34, WHITE, face="consolab")
    s.line([(84, 101), (1836, 101)], '#435972', 1.6, .75)
    s.line([(84, 101), (84+(1836-84)*i/(SECONDS*FPS-1), 101)], MINT, 2.8)
    s.line([(960, 138), (960, 1015)], '#435972', 1, .52)
    dist = (scene.lead_distance[-1]/FIRST_FLIGHT)*t
    for j, (gap, other, od) in enumerate(cases):
        x, y = 507+906*(j%2), 372+466*(j//2)
        scene.centre = vec(x, y)
        scene.radius = 786/scene.width
        scene.scale = vec(scene.radius, -scene.radius)
        path = scene.boundary*scene.scale + scene.centre
        s.line(path, '#339cf9', 18, .045)
        s.line(path, '#55c9ff', 8, .14)
        s.line(path, '#71dcd2', 2.9, .92, fill='#081d2e')
        s.line(path, '#e3ffff', 1., .92)
        p = scene.trail(scene.lead, scene.lead_distance, dist, '#61cafa', 1.)
        q = scene.trail(other, od, dist, GOLD, 1.)
        s.glow(q, 34, GOLD, .66)
        s.circle(q, 11.8, GOLD)
        s.circle(q, 7.3, '#fff0cb')
        s.ball(p, MINT, 1, 7.4)
        sep = norm(q-p)/786
        s.text((x-241, y-230), "Start", 27, MUTED)
        s.text((x-106, y-228), f"{gap*100:g}%", 33, GOLD, face="consolab")
        s.text((x+120, y-230), "Now", 27, MUTED)
        s.text((x+247, y-228), number(100*sep), 33, WHITE, face="consolab")
    return s.frame


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Only check the dynamics")
    args = parser.parse_args()
    WORK.mkdir(exist_ok=True, parents=True)
    scene = Opening()
    cases = [(gap, *scene.companion(gap)) for gap in GAPS]
    check(scene, cases)
    if args.check:
        return

    out = CUT/"gallery/starting-gaps.mp4"
    out.parent.mkdir(parents=True, exist_ok=True)
    tmp = out.with_suffix(".tmp.mp4")
    cmd = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgba", "-s", "1920x1080",
           "-r", str(FPS), "-i", "-", "-an", "-c:v", "libx264", "-preset", "medium", "-crf", "14",
           "-threads", "6", "-pix_fmt", "yuv420p", "-movflags", "+faststart", tmp]
    with sp.Popen(cmd, stdin=sp.PIPE) as writer:
        for i in range(SECONDS*FPS):
            writer.stdin.write(frame(scene, cases, i))
        writer.stdin.close()
        if writer.wait():
            raise RuntimeError("Comparison encode failed")
    tmp.replace(out)
    sp.run(["ffmpeg", "-v", "error", "-y", "-ss", "7", "-i", out, "-frames:v", "1", "-q:v", "1",
            "-pix_fmt", "yuvj444p", out.with_suffix(".jpg")], check=True)


if __name__ == "__main__":
    main()

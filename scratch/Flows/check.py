"""Numerical spot checks and optional full movie decodes. Requires numpy, Pillow and a Release build."""
from pathlib import Path
import json
import subprocess as sp
import sys
import time

import numpy as np
from PIL import Image

HERE = Path(__file__).resolve().parent
EXE = HERE / "bin/Release/net8.0-windows/Flows.exe"
RUN = HERE.parents[1] / "runs/flows"
CHECK = RUN / "checks"
W, H = 320, 180


def render(name, args, dt):
    path = CHECK / f"{name}-{dt}.png"
    log = sp.check_output([EXE, *args.split(), "--dt", str(dt), "--height", str(H),
                           "--width", str(W), "--out", path, "--repeat", "2"], text=True)
    with Image.open(path) as im:
        rgb = np.asarray(im.convert("RGB"), dtype=np.int16)
    assert rgb.shape == (H, W, 3) and np.std(rgb) > 5, name
    if args.startswith(("binary", "scattering")):
        assert not np.any((rgb == [0, 255, 0]).all(-1)), "binary step budget exhausted"
    return rgb, log


def lorenz_reference():
    # Match the default camera and the x,z plane, y=0. Top row of a PNG is high z.
    def rhs(s):
        x, y, z = s
        return np.stack((10*(y-x), x*(28-z)-y, x*y-8*z/3))

    j, i = np.indices((H, W), dtype=np.float64)
    s = np.stack(((2*i+1-W)*24/H, 0*i, 27+(H-2*j-1)*24/H))
    h = .008
    start = time.perf_counter()
    for _ in range(400):
        a = rhs(s)
        b = rhs(s+h*a/2)
        c = rhs(s+h*b/2)
        d = rhs(s+h*c)
        s += h*(a+2*(b+c)+d)/6
    elapsed = time.perf_counter()-start
    rgb, log = render("reference", "lorenz", h)
    print(f"NumPy float64 {W}x{H} 400 RK4 steps {elapsed:.3f}s")
    print(log.strip())
    # Ember is redder than blue and ice bluer than red. Ignore near-black samples.
    r, _, b = rgb.transpose(2, 0, 1)
    mask = abs(r-b) > 6
    accuracy = ((r > b) == (s[0] > 0))[mask].mean()
    print(f"Lorenz x sign {accuracy:.4%} agreement over {mask.sum()} samples")
    assert mask.mean() > .85 and accuracy > .99


def convergence():
    tests = [
        ("pendulum", "pendulum", .016),
        ("flip", "flip", .016),
        ("gravity", "binary", .012),
        ("magnets", "magnets --params .14,.215,.3,0 --time 55 --view 0,.26,1.9", .012),
        ("gyre", "gyre --params .25,.1,10,.12", .08),
        ("lorenz", "lorenz --params 28,6,.45,0 --time 3.32", .006),
        ("long", "lorenz --params 28,6,.45,0 --time 12", .006),
        ("average", "lorenz --params 28,6,.45,1 --time 12", .006),
        ("stability", "stability --params .2,1,0,.4 --view 1.15,.428,.352 --time 360", .06),
        ("exits", "exits --params .234,0,0,0 --time 65 --view .36,0,.82", .02),
    ]
    print("field       step   mean |RGB diff| /255    pixels max |channel diff| > 24")
    for name, args, dt in tests:
        a, _ = render(name, args, dt)
        b, _ = render(name, args, dt/2)
        d = np.abs(a-b)
        print(f"{name:10} {dt:6}        {d.mean()/255:8.4%}              {(d.max(2)>24).mean():8.4%}")
    for dt in [.06, .03]:
        _, log = render("section", "section --orbits 96 --hits 3000 --params .114,0,0,0", dt)
        print(dt, next(line for line in log.splitlines() if "crossings" in line))


def studies():
    # Keep launch counts and horizons fixed, including for the ABC section.
    cases = {s["id"]: s["render"].split() for s in json.loads((HERE / "studies.json").read_text(encoding="utf-8"))}
    print("study          dt      mean RGB diff    pixels max |channel diff| > 24     8x8-block correlation")
    for name in ("folds", "braids", "exchange", "locks", "flybys", "delay", "plumes", "detuning"):
        args = cases[name]
        for key in ("--ss", "--dt"):
            if key in args:
                i = args.index(key)
                del args[i:i+2]
        dt = {"rotation": .06, "scattering": .016, "exchange": .025, "abc": .071, "rossler": .024}[args[0]]
        if name == "braids":
            # Each retained ABC segment contains four RK4 steps. Double the
            # number of segments in the refined run to keep elapsed time fixed.
            i = args.index("--hits") + 1
            args[i] = "8192"
        a, _ = render(name, " ".join(args), dt)
        if name == "braids":
            args[i] = "16383"  # match 8191 intervals
        b, _ = render(name, " ".join(args), dt/2)
        d = np.abs(a-b)
        def blocks(im):
            return im[:176].reshape(22, 8, 40, 8, 3).mean(axis=(1, 3)).ravel()
        corr = np.corrcoef(blocks(a), blocks(b))[0, 1]
        print(f"{name:12} {dt:6}        {d.mean():7.3f}           {(d.max(2)>24).mean():8.4%}                 {corr:.4f}")
        assert corr > .8


def movies(second=False):
    if second:
        manifest = json.loads((HERE / "studies.json").read_text(encoding="utf-8"))
        clips = [s for s in manifest if "clip" in s]
        gallery = RUN / "gallery"
        for s in manifest:
            with Image.open(gallery / (s["id"]+".png")) as im:
                assert im.height == 480 and np.asarray(im.convert("RGB")).std() > 5
        expected = {gallery / (s["clip"]+".mp4"): int(s["video"].split("--frames ")[1].split()[0]) for s in clips}
        expected[RUN / "returns-and-resonances.mp4"] = sum(expected[gallery / (s["clip"]+".mp4")] for s in clips if "chapter" in s)
    else:
        expected = dict.fromkeys(sorted((RUN/"gallery").glob("*.mp4")))
    for path, frames in expected.items():
        data = sp.check_output(["ffprobe", "-v", "error", "-select_streams", "v:0",
                                "-show_streams", "-of", "json", path])
        v = json.loads(data)["streams"][0]
        w, h = v["width"], v["height"]
        assert h == 480 and v["avg_frame_rate"] == "30/1"
        cmd = ["ffmpeg", "-v", "error", "-xerror", "-i", path, "-f", "rawvideo", "-pix_fmt", "gray", "-"]
        changes, borders = [], []
        first = prev = None
        with sp.Popen(cmd, stdout=sp.PIPE) as proc:
            while raw := proc.stdout.read(w*h):
                frame = np.frombuffer(raw, np.uint8).reshape(h, w).astype(np.int16)
                assert frame.std() > 5, path
                if prev is None:
                    first = frame
                else:
                    changes.append(abs(frame-prev).mean())
                borders.append(max(frame[0].max(), frame[-1].max(), frame[:,0].max(), frame[:,-1].max()))
                prev = frame
        assert proc.returncode == 0 and len(changes)+1 == int(v["nb_frames"])
        if frames:
            assert len(changes)+1 == frames and w == 854 and np.mean(changes) > .2
        print(f"{path.name} {len(changes)+1} frames | mean luma change {np.mean(changes):.2f}"
              f" max {max(changes):.2f} last to first {abs(prev-first).mean():.2f}"
              f" brightest border {max(borders)}")


if __name__ == "__main__":
    second = "--studies" in sys.argv
    if second:
        RUN = HERE.parents[1] / "runs/flows2"
        CHECK = RUN / "checks"
    if "--movies" in sys.argv:
        movies(second)
    elif second:
        studies()
    else:
        lorenz_reference()
        convergence()

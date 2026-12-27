"""Vertical short: three black holes in orbit, then the picture that bent light makes of them.

  python -B examples/short/black-holes/make.py --stills 0,4,12      # frames at these seconds, on one sheet
  python -B examples/short/black-holes/make.py                      # the whole short with its music, as a draft
  python -B examples/short/black-holes/make.py --size 2160x3840 --fps 60 --ss 3 --blur .5 --copy 1080x1920 --name final
"""
import argparse, hashlib, math, shutil, subprocess, sys, time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import numpy as np

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[2]
LAB = REPO / "scratch/Inventions/bin/Release/net8.0-windows/lab.exe"
PRELUDE = REPO / "scratch/Inventions/fields/_prelude.glsl"
ROW = 128
BAR, FIRST = 4 * 60 / 128, .047          # seconds in a bar of the song, and its first downbeat
BARS = 24
VIVID = .7                               # share of white taken out of the sky colours
PALETTES = ["ultra", "moon", "bronze", "tulip", "night", "dusk", "opal", "copper", "prism", "sunrise", "laguna",
            "ember", "ice", "candy", "forest", "mono"]


def rgb(code):
    return np.array([int(code[i:i + 2], 16) / 255 for i in (0, 2, 4)])


def smooth(a, b, x):
    x = min(max((x - a) / (b - a), 0.), 1.)
    return x * x * (3 - 2 * x)


def keys(x, *points):
    """Smooth curve (monotone cubic) through (x, value) points, flat outside."""
    xs, ys = np.array([p[0] for p in points], float), np.array([p[1] for p in points], float)
    if x <= xs[0]: return ys[0]
    if x >= xs[-1]: return ys[-1]
    h, s = np.diff(xs), np.diff(ys) / np.diff(xs)
    m = np.zeros(len(xs))
    for i in range(1, len(xs) - 1):
        if s[i - 1] * s[i] > 0:
            a, b = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (a + b) / (a / s[i - 1] + b / s[i])
    i = int(np.searchsorted(xs, x) - 1)
    t = (x - xs[i]) / h[i]
    return ((1 + 2 * t) * (1 - t) ** 2 * ys[i] + t * (1 - t) ** 2 * h[i] * m[i]
            + t * t * (3 - 2 * t) * ys[i + 1] + t * t * (t - 1) * h[i] * m[i + 1])


def figure_eight(n=2400):
    """One period of the three-body figure eight (Chenciner and Montgomery), its long axis along y."""
    x = np.array([[.97000436, -.24308753], [-.97000436, .24308753], [0, 0]])
    v3 = np.array([-.93240737, -.86473146])
    v = np.array([-v3 / 2, -v3 / 2, v3])
    period = 6.32591398
    h = period / n

    def pull(x):
        a = np.zeros_like(x)
        for i in range(3):
            for j in range(3):
                if i != j:
                    e = x[j] - x[i]
                    a[i] += e / np.dot(e, e) ** 1.5
        return a

    path = []
    for _ in range(n):
        path.append(x.copy())
        k1, l1 = v, pull(x)
        k2, l2 = v + h / 2 * l1, pull(x + h / 2 * k1)
        k3, l3 = v + h / 2 * l2, pull(x + h / 2 * k2)
        k4, l4 = v + h * l3, pull(x + h * k3)
        x = x + h / 6 * (k1 + 2 * k2 + 2 * k3 + k4)
        v = v + h / 6 * (l1 + 2 * l2 + 2 * l3 + l4)
    assert np.abs(x - path[0]).max() < 1e-4, "the orbit does not close"
    return np.array(path)[:, :, ::-1]


EIGHT = figure_eight()


def eight(turns):
    """Places of the three holes after this many periods."""
    f = (turns % 1) * len(EIGHT)
    i = int(f)
    a, b = EIGHT[i % len(EIGHT)], EIGHT[(i + 1) % len(EIGHT)]
    return np.pad(a + (f - i) * (b - a), ((0, 0), (0, 1)))


def camera(row, eye, target=(0, 0, 0), up=(0, 1, 0), roll=0., half=.5):
    eye, target, up = (np.asarray(v, float) for v in (eye, target, up))
    f = target - eye; f /= np.linalg.norm(f)
    r = np.cross(f, up); r /= np.linalg.norm(r)
    u = np.cross(r, f)
    c, s = math.cos(roll), math.sin(roll)
    row[8:11], row[20:23], row[12:15], row[16:19], row[23] = eye, f, c * r + s * u, c * u - s * r, half
    return f


def place(row, points, mass, colours, lit):
    row[0] = len(points)
    for i, x in enumerate(points):
        row[28 + 4 * i:31 + 4 * i], row[31 + 4 * i] = x, mass
        row[60 + 4 * i:63 + 4 * i], row[63 + 4 * i] = colours[i], lit[i] if np.ndim(lit) else lit


def sky(row, palette="cyclic", chequer=.66, axes=np.eye(3), phase=0.):
    row[6] = -1 if palette == "cyclic" else PALETTES.index(palette)
    row[5], row[100:103], row[104:107], row[108:111], row[111] = chequer, axes[0], axes[1], axes[2], phase


def blank():
    row = np.zeros(ROW)
    row[2], row[7], row[15] = .1, 60, 1
    row[92:95] = 60, 1, .05
    row[112], row[121] = .55, VIVID
    return row


# ---------------------------------------------------------------------------------------------------------
# The film. Time B is in bars of the song: 8 the groove, 15 the hush, 16 the drop, 23.5 the gap at the end.

GOLD, CYAN, PINK, CORAL, VIOLET, MINT, CREAM, BLUE = (rgb(c) for c in (
    "ffa200", "0093ff", "ff1f8f", "ff4a12", "7a2cff", "00d890", "ffe23a", "2f52ff"))
THREE = [GOLD, CYAN, PINK]
MASS = .3


def beat(b):
    """1 on every beat, dying away before the next."""
    return math.exp(-5 * (b * 4 % 1))


def step(b):
    """Bars turned into beats that start fast and settle."""
    n = math.floor(b * 4)
    return (n + 1 - (1 - (b * 4 - n)) ** 3) / 4


def orbit_camera(row, b_el, b_az, distance, half=.5, roll=0.):
    """A camera looking at the centre, el degrees above the orbital plane. At 90 the long axis stands upright."""
    e, a = math.radians(b_el), math.radians(b_az)
    eye = distance * np.array([math.sin(a) * math.cos(e), -math.cos(a) * math.cos(e), math.sin(e)])
    return camera(row, eye, up=(-math.sin(a) * math.sin(e), math.cos(a) * math.sin(e), math.cos(e)), half=half, roll=roll)


def own_axes(row):
    return np.array([row[12:15], row[16:19], row[20:23]])


def turns(b):
    """Periods of the figure eight since the start. One hole crosses the centre on every bar, later two."""
    if b >= 22: return (b - 24) / 6
    f = lambda x: x / 6 if x <= 11 else 11 / 6 + (x - 11) / 6 + (x - 11) ** 2 / 60
    return f(b)


def orbits(row, b):
    """Bars 0 to 16: stars, then colour, then the three holes fall together. Bars 22 to 24 lead back."""
    back = b >= 22
    if back:
        size = keys(b, (22, .9), (22.6, 1.7), (23.3, 4.2), (23.85, 5.4))
        el, az = keys(b, (22, 74), (23, 58), (24, 13)), keys(b, (22, 6), (24, -24))
        distance = keys(b, (22, 9.5), (23.2, 16), (24, 13))
        front, disc, trail = 1 - smooth(23.42, 23.85, b), smooth(23.45, 23.9, b), smooth(23.5, 24, b)
        lit = [1 - smooth(23.4, 23.55, b)] * 3
    else:
        size = keys(b, (8.6, 5.4), (11, 3.5), (13, 2.3), (14.5, 1.3), (16, .42))
        el, az = keys(b, (0, 13), (2, 24), (4, 46), (8, 82), (12, 74), (16, 82)), keys(b, (0, -24), (8, 0), (12, 12), (16, 0))
        distance = keys(b, (0, 13), (3, 18.5), (8, 19.5), (11, 14.5), (14.5, 12.5), (16, 8.2))
        front, disc, trail = keys(b, (7.75, 0), (8, .54), (9, .75), (10, 1)), 1 - smooth(8.4, 10.5, b), 1 - smooth(8.2, 9.8, b)
        lit = [smooth(12 + i / 4, 12.06 + i / 4, b) for i in range(3)]
        row[15] = 1 - .72 * smooth(14.6, 15.97, b)
    pulse = .05 * beat(b) * (smooth(7.9, 8, b) - smooth(14.4, 14.6, b) if not back else 1 - smooth(23.3, 23.5, b))
    place(row, size * eight(turns(b)), MASS * (1 + pulse), THREE, lit)
    orbit_camera(row, el, az, distance, keys(b % 23, (.3, .5), (2, .55), (6, .5)))
    row[1], row[3], row[4] = max(front, 0.), disc, trail
    look = blank(); orbit_camera(look, 23.6 if back else 78, -14 if back else 4, 1)
    row[24:27] = -look[20:23]
    fixed = blank(); orbit_camera(fixed, 78, 4, 1)
    sky(row, axes=own_axes(fixed))


def solid(points, spin, tilt):
    """Turn points about y by spin, then about x by tilt."""
    c, s, k, t = math.cos(spin), math.sin(spin), math.cos(tilt), math.sin(tilt)
    m = np.array([[1, 0, 0], [0, k, -t], [0, t, k]]) @ np.array([[c, 0, s], [0, 1, 0], [-s, 0, c]])
    return [m @ np.asarray(p, float) for p in points]


def ring(n, radius, spin):
    return [radius * np.array([math.cos(math.tau * i / n + spin), math.sin(math.tau * i / n + spin), 0]) for i in range(n)]


CUBE = [np.array((a, b, c)) / 3 ** .5 for a in (1, -1) for b in (1, -1) for c in (1, -1)]
TETRA = [np.array(v) / 3 ** .5 for v in ((1, 1, 1), (1, -1, -1), (-1, 1, -1), (-1, -1, 1))]


def cube(row, b):
    turn = .6 + 1.1 * (.4 * b + .6 * step(b))
    place(row, solid([2.5 * p for p in CUBE], turn, .5), .25 * (1 + .1 * beat(b)),
          [GOLD, CORAL, PINK, VIOLET, CYAN, MINT, CREAM, BLUE], 1)
    orbit_camera(row, 90, 0, 14.5 - 2.5 * b, .5)
    sky(row, "laguna", axes=own_axes(row))


def five(row, b):
    place(row, ring(5, 2.3 - .3 * b, math.pi / 2 + .9 * (.4 * b + .6 * step(b))), .32 * (1 + .1 * beat(b)),
          [GOLD, CORAL, PINK, VIOLET, CYAN], 1)
    orbit_camera(row, 62 + 14 * b, 10, 13 - 2.5 * b, .5)
    sky(row, "bronze", axes=own_axes(row))


def tetra(row, b):
    place(row, solid([(1.9 - .7 * b) * p for p in TETRA], .5 + 1.3 * (.4 * b + .6 * step(b)), .42), .4 * (1 + .08 * beat(b)),
          [GOLD, PINK, CYAN, MINT], 1)
    orbit_camera(row, 90, 0, 14, .5)
    sky(row, "prism", axes=own_axes(row))


def dive(row, b):
    place(row, ring(6, 2.6, math.pi / 2 + .5 * b), .3, [GOLD, CORAL, PINK, VIOLET, CYAN, MINT], 1)
    orbit_camera(row, 90, 0, 3.3 + 10 * (1 - b) ** 1.6, .55 + .5 * b * b)
    sky(row, "ice", axes=own_axes(row))


def zoom(row, b):
    """Into the seam where the shadows of three merged holes meet. The target was found by a search."""
    target, wide, deep = np.array([-.0525, .0432]), .46, .0062
    u = .5 * b
    u = u + .08 * math.sin(math.tau * u) / math.tau
    half = wide * (deep / wide) ** u
    place(row, .5 * eight(.07), MASS, THREE, 1)
    orbit_camera(row, 80, 0, 12, half)
    row[95:97] = target * (1 - (half / wide) ** 1.5)
    row[98], row[2] = .9 * b, .05
    sky(row, axes=own_axes(row))


SHOTS = [(0, orbits), (16, cube), (17, five), (18, tetra), (19, dive), (20, zoom), (22, orbits)]


def frame_row(t):
    b = ((t - FIRST) / BAR) % BARS
    row = blank()
    row[1] = 1
    start, shot = [s for s in SHOTS if s[0] <= b][-1]
    shot(row, b if shot is orbits else b - start)
    row[11] = t
    if b >= 16: row[97] = max(row[97], .9 * math.exp(-(b - 16) * 11))      # the flash on the drop
    return row


LEAD = 90          # thirtieths of a second before the first frame, for the trails
PART = 2           # seconds in one rendered part
# With motion blur the samples of a pixel take the moments of the exposure in steps of this many, by samples per side.
SCATTER = {2: 1, 3: 4, 4: 7, 5: 7, 6: 13}


def exposure(t, fps, moments, blur):
    """The moments at which the samples of the frame at t are taken. The shutter closes early at a cut."""
    b = ((t - FIRST) / BAR) % BARS
    cut = min([(s[0] - b) * BAR for s in SHOTS if s[0] > b], default=9)
    return [t + min(blur * (m + .5) / moments / fps, cut - 1e-6) for m in range(moments)] if blur else [t]


def build(fps, seconds, ss=1, blur=0.):
    """All rows, the rows per frame, the frames before the first one and the number of frames."""
    n, stride, moments = round(seconds * fps), max(1, round(fps / 30)), ss * ss if blur else 1
    rows = []
    for i in range(-LEAD * stride, n):
        for t in exposure(i / fps, fps, moments, blur):
            row, b = frame_row(t), ((t - FIRST) / BAR) % BARS
            since = (b - 22) * BAR * 30 if b >= 22 else 80
            row[92], row[93], row[94] = min(80, max(1, since)), stride * moments, .055
            rows.append(row)
    return np.array(rows), moments, LEAD * stride, n


# Texts over the picture, drawn by examples/common/titles.py: bars on screen, fades in seconds, lines.
# The first one is there from frame 0, so it is also on the cover. The second fades in as the bass enters.
TITLES = [
    {"bars": (-1, 2.6), "fadeIn": 0, "fadeOut": .8, "lines": ["ORBITING", "BLACK HOLES"]},
    {"bars": (7.95, 10.5), "fadeIn": 1., "fadeOut": 1., "lines": ["TRACING", "RAYS OF LIGHT"]},
]
TITLE_STYLE = {"align": "center", "x": .5, "y": .32, "width": .8, "outline": .007, "halo": .6, "colors": ["#ffffff", "#ffd23f"]}


class Titles:
    """Puts the texts on frames, given as (height, width, 3) arrays."""

    def __init__(self, size):
        sys.path.insert(0, str(REPO / "examples/common"))
        import titles
        self.apply = titles.apply
        self.items = [(t, titles.layers(size, {**TITLE_STYLE, "lines": t["lines"]})) for t in TITLES]

    def __call__(self, frame, seconds):
        for t, layers in self.items:
            begin, end = (FIRST + b * BAR for b in t["bars"])
            opacity = smooth(end, end - t["fadeOut"], seconds)
            if t["fadeIn"]: opacity *= smooth(begin, begin + t["fadeIn"], seconds)
            if begin <= seconds + 1e-6 and opacity > 0:
                frame = self.apply(frame, layers, opacity)
        return frame


def finish(listing, target, size, fps, first, count, music, titled, copy=None):
    """Titles, HD colour (the lab encodes with the older BT.601 matrix and no label), the song, and a smaller copy."""
    (w, h), exact = size, "bicubic+accurate_rnd+full_chroma_int"
    read = subprocess.Popen(["ffmpeg", "-v", "error", "-f", "concat", "-safe", "0", "-i", str(listing), "-vf", "scale=in_color_matrix=bt601:flags=" + exact,
                             "-f", "rawvideo", "-pix_fmt", "rgb24", "-"], stdout=subprocess.PIPE)
    cmd = ["ffmpeg", "-v", "error", "-y", "-f", "rawvideo", "-pix_fmt", "rgb24", "-s", f"{w}x{h}", "-r", str(fps), "-i", "-"]
    if music: cmd += ["-t", str(count / fps), "-i", music]
    # The copy is averaged in squared values, as the lab does with the samples of a pixel.
    shrink = "format=gbrp16le,lutrgb=r='val*val/65535':g='val*val/65535':b='val*val/65535',scale={}:{}:flags=area+accurate_rnd," \
             "lutrgb=r='sqrt(val*65535)':g='sqrt(val*65535)':b='sqrt(val*65535)',"
    for file, crf, before in [(target, 16, "")] + ([(target.with_name(f"{target.stem}_{copy[0]}x{copy[1]}.mp4"), 18, shrink.format(*copy))] if copy else []):
        cmd += ["-map", "0:v", "-vf", f"{before}scale=out_color_matrix=bt709:out_range=tv:flags={exact},format=yuv420p,"
                "setparams=colorspace=bt709:color_primaries=bt709:color_trc=bt709:range=tv", "-c:v", "libx264", "-preset", "slow", "-crf", str(crf),
                "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv"]
        # The song is mastered above full scale. 3.5 dB less leaves headroom and lands near -14 LUFS.
        if music: cmd += ["-map", "1:a", "-af", f"volume=-3.5dB,afade=t=out:st={count / fps - .04:.3f}:d=0.04", "-c:a", "aac", "-b:a", "256k"]
        cmd += ["-movflags", "+faststart", str(file)]
    write = subprocess.Popen(cmd, stdin=subprocess.PIPE)
    texts, done = Titles(size) if titled else None, 0
    while len(raw := read.stdout.read(w * h * 3)) == w * h * 3:
        frame = np.frombuffer(raw, np.uint8).reshape(h, w, 3)
        shown = texts(frame, (first + done) / fps) if texts else frame
        write.stdin.write(raw if shown is frame else shown.tobytes())
        done += 1
    write.stdin.close()
    if read.wait() or write.wait() or done != count:
        raise SystemExit(f"finishing failed: {done} of {count} frames")


def prepare(table, work):
    """Shader, prelude and rows in one folder, where the lab looks for them."""
    shutil.copy(HERE / "black_holes.glsl", work)
    shutil.copy(PRELUDE, work)
    table.astype("<f4").tofile(work / "rows.f32")


def run(work, size, ss, moments, first, count, fps, out, crf=10):
    p = lambda frame: f"{frame},{moments},{SCATTER.get(ss, 1)}"
    cmd = [str(LAB), "gpu", str(work / "black_holes.glsl"), "--data", str(work / "rows.f32"), "--size", f"{size[0]}x{size[1]}",
           "--ss", str(ss), "--view", "0,0,1", "--p", p(first), "--tile", "256", "--out", str(out)]
    if count > 1:
        cmd += ["--to", p(first + count), "--motion", "cycle", "--frames", str(count), "--fps", str(fps), "--crf", str(crf)]
    r = subprocess.run(cmd, capture_output=True, text=True)
    if r.returncode or not Path(out).exists():
        raise SystemExit(r.stdout + r.stderr)


def sheet(files, labels, out, columns):
    from PIL import Image, ImageDraw
    ims = [Image.open(f).convert("RGB") for f in files]
    w, h = ims[0].size
    s = Image.new("RGB", (columns * (w + 4), -(-len(ims) // columns) * (h + 4)))
    for i, (im, text) in enumerate(zip(ims, labels)):
        ImageDraw.Draw(im).text((6, 5), text, fill="white", stroke_width=2, stroke_fill="black")
        s.paste(im, (i % columns * (w + 4), i // columns * (h + 4)))
    s.save(out, quality=92)


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--out", default="D:/tmp/total-fractal-files/black-holes-short")
    a.add_argument("--music", default="D:/tmp/free-music/other/just-dance-by-next-route.mp3")
    a.add_argument("--name", default="black-holes-short-draft")
    a.add_argument("--size", default="1080x1920")
    a.add_argument("--fps", type=int, default=30)
    a.add_argument("--ss", type=int, default=2)
    a.add_argument("--blur", type=float, default=0, help="motion blur: share of the frame time the shutter is open, .5 is natural")
    a.add_argument("--copy", default="", help="also write a smaller version, as 1080x1920")
    a.add_argument("--seconds", type=float, default=45)
    a.add_argument("--range", default="", help="only render from,to in seconds, without music")
    a.add_argument("--stills", default="", help="comma separated seconds, or bars as b8.5")
    a.add_argument("--columns", type=int, default=8)
    a.add_argument("--clean", action="store_true", help="without the titles")
    a = a.parse_args()
    size = tuple(int(x) for x in a.size.split("x"))
    out = Path(a.out); work = out / "work"; work.mkdir(parents=True, exist_ok=True)
    if a.blur and a.ss not in SCATTER: raise SystemExit("motion blur needs --ss 2 to 6")
    table, moments, lead, n = build(a.fps, a.seconds, a.ss, a.blur)
    if a.stills:
        times = [FIRST + float(x[1:]) * BAR if x[0] == "b" else float(x) for x in a.stills.split(",")]
        frames = [min(n - 1, round(t * a.fps)) for t in times]
        files = [work / f"still_{i:05d}.png" for i in frames]
        prepare(table, work)
        with ThreadPoolExecutor(3) as pool:
            list(pool.map(lambda i, f: run(work, size, a.ss, moments, lead + i, 1, a.fps, f), frames, files))
        if not a.clean:
            from PIL import Image
            texts = Titles(size)
            for i, f in zip(frames, files):
                Image.fromarray(texts(np.asarray(Image.open(f).convert("RGB")), i / a.fps)).save(f)
        sheet(files, [f"{t:.2f} s  bar {(t - FIRST) / BAR:.2f}" for t in times], out / f"{a.name}_board.jpg", a.columns)
        return print(out / f"{a.name}_board.jpg")
    first, last = [round(float(x) * a.fps) for x in a.range.split(",")] if a.range else (0, n)
    began = time.time()
    # Parts have no titles. They survive an interrupted run and are kept until the shader or their rows change.
    prepare(table, work)
    look = (HERE / "black_holes.glsl").read_bytes() + PRELUDE.read_bytes() + f"{size}{a.ss}{a.fps}".encode()

    def chunk(i):
        count = min(PART * a.fps, last - i)
        key = hashlib.sha1(look + table[max(0, lead + i - LEAD * a.fps // 30) * moments:(lead + i + count) * moments].astype("<f4").tobytes()).hexdigest()[:12]
        part = work / f"part_{i:05d}_{key}.mp4"
        if not part.exists():
            temp = work / f"_{i:05d}.mp4"
            run(work, size, a.ss, moments, lead + i, count, a.fps, temp)
            temp.replace(part)
            print(f"frames {i} to {i + count} done, {time.time() - began:.0f} s", flush=True)
        return part

    with ThreadPoolExecutor(2) as pool:
        parts = list(pool.map(chunk, range(first, last, PART * a.fps)))
    listing = work / "parts.txt"
    listing.write_text("".join(f"file '{p.as_posix()}'\n" for p in parts))
    target = out / f"{a.name}.mp4"
    finish(listing, target, size, a.fps, first, last - first, None if a.range else a.music, not a.clean,
           tuple(int(x) for x in a.copy.split("x")) if a.copy else None)
    print(target)


if __name__ == "__main__":
    main()

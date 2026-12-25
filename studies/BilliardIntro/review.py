"""Decode and check the three introductions, then build the offline comparison."""

import json
import subprocess as sp

import numpy as np
from PIL import Image, ImageDraw

from drawing import font
from orbit import wall
from render import FPS, GALLERY, HERE, SHOTS, SKIP, Scene

NOTES = {
    "two-flights": ("Two Flights", "Two consecutive distances become x and y. Watch the second flight move from the wall to the vertical axis."),
    "three-flights": ("Three Flights", "The same two distances start on a square. A third flight opens the plot into a cube and gives the point depth."),
    "staircase": ("Along the Wall", "Measure counterclockwise from the right tip. Three successive arcs unroll onto the axes to build Staircase.")
}


def check(scene, path):
    tracks = json.loads(sp.check_output(["ffprobe", "-v", "error", "-show_streams", "-of", "json", path]))
    [v] = tracks["streams"]
    n = scene.duration * FPS
    if (v["codec_name"], v["width"], v["height"], v["r_frame_rate"], int(v["nb_frames"])) != (
            "h264", 1920, 1080, "30/1", n):
        raise ValueError(f"Expected a single silent video stream for {path}")
    raw = sp.check_output(["ffmpeg", "-v", "error", "-xerror", "-i", path, "-vf",
                           "scale=240:134:flags=area,format=gray", "-f", "rawvideo", "-"])
    frames = np.frombuffer(raw, np.uint8).reshape(-1, 134, 240)
    if len(frames) != n or frames.max((1, 2)).min() < 65:
        raise ValueError(f"Blank or missing frames in {path}")
    # Check flight lengths and perimeter readings directly against impact coordinates.
    path = scene.track
    x, y = path[:, :2].T
    nx = x - x.clip(-scene.a, scene.a)
    np.testing.assert_allclose(np.hypot(nx, y), 1, atol=1e-8, rtol=0)
    np.testing.assert_allclose(np.hypot(np.diff(x), np.diff(y)), path[1:, 3], atol=1e-8, rtol=0)
    for i in range(0, len(path), 2497):
        np.testing.assert_allclose(wall(path[i, 2], scene.a), path[i, :2], atol=1e-8)
    d = scene.dim
    if scene.perimeter:
        expected = path[SKIP+1:SKIP+d+1, 2]
    else:
        expected = np.linalg.norm(np.diff(path[SKIP:SKIP+d+1, :2], axis=0), axis=1) / scene.width
    np.testing.assert_allclose(scene.coords[0], expected)
    counts = []
    for frame in range(n):
        scene.geometry(frame / FPS)
        counts.append(scene.count)
    if counts[-1] != scene.number or min(np.diff(counts)) < 0:
        raise ValueError("Check the point clock")
    print(scene.shot['name'], n, 'frames, first point', scene.coords[0], 'total', counts[-1])


def still(path, time, suffix):
    out = path.with_name(path.stem+suffix+'.jpg')
    sp.run(["ffmpeg", "-y", "-v", "error", "-ss", str(time), "-i", path, "-frames:v", "1",
            "-q:v", "1", "-pix_fmt", "yuvj444p", out], check=True)
    return out


def build():
    cards = []
    poster = Image.new("RGB", (1320, 1246), "#090e19")
    pen = ImageDraw.Draw(poster)
    for i, shot in enumerate(SHOTS):
        scene = Scene(shot)
        slug, duration = shot["id"], shot["seconds"]
        name, note = NOTES[slug]
        movie = GALLERY / (slug+".mp4")
        check(scene, movie)
        first = scene.point_time+.4
        last = duration-.2
        y = 12 + i*412
        pen.text((16, y), f"0{i+1}   {name}", font=font("seguisb", 25), fill="#e1fff7")
        pen.text((1206, y+5), f"{duration} sec", font=font("consola", 19), fill="#91b4ca")
        for j, (time, tag) in enumerate(((first, "-point"), (last, "-cloud"))):
            with Image.open(still(movie, time, tag)) as im:
                poster.paste(im.resize((640, 360), Image.Resampling.LANCZOS), (14+j*652,y+38))
        cards.append(f"""
        <article id="{slug}">
          <div class="top"><h2><span>0{i+1}</span> {name}</h2><span>{duration} s</span></div>
          <div class="layout">
            <video controls playsinline preload="none" poster="{slug}-point.jpg" src="{slug}.mp4"></video>
            <aside>
              <a href="{slug}-cloud.jpg"><img src="{slug}-cloud.jpg" width="640" height="360" alt="Result of {name}"></a>
              <p>{note}</p>
              <div class="links"><button data-seek="0">Start</button>
                <button data-seek="{first}">First point</button>
                <button data-seek="{duration-5}">Reveal</button>
                <a href="{slug}.mp4">MP4 ↗</a></div>
            </aside>
          </div>
        </article>""")
    poster.save(GALLERY/"comparison.jpg", quality=94, subsampling=0)
    page = (HERE / "review.html").read_text(encoding="utf-8-sig")
    (GALLERY / "index.html").write_text(page.replace("<!-- CLIPS -->", "".join(cards)), encoding="utf-8")


if __name__ == "__main__":
    build()

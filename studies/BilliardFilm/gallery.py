"""Create an offline review page and frame-accurate stills from the composited clips."""

import io
import json
import subprocess as sp
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

from render import HEIGHT, DRAFT, FILM, FPS, GALLERY, HERE, frames


# Short descriptions for the viewer. Keep the edit order in cut.json only.
NOTES = {
    "opening": ("Opening · Bunimovich stadium", "The balls leave the same straight wall at the same speed and angle. Their starting points are just 0.01% of the stadium width apart. Follow the cyan ball as three flight lengths become one point. At each bounce, keep the last two lengths and measure one more."),
    "lantern": ("Stadium", "Two impacts frame a third. The midpoint of the outer pair gives the position, and the middle impact gives the depth."),
    "three-flights": ("Stadium", "Each axis measures the length of one flight between walls. Three consecutive flights make a point."),
    "staircase": ("Stadium", "Follow three successive impacts around the boundary. Their three positions along the perimeter form a staircase."),
    "nautilus": ("Stadium", "One flight draws a displacement vector. The tangential velocity at the following impact gives it depth."),
    "doublet": ("Twin obstacles", "Two circles expand inside the stadium. The launch conditions are sampled once per equal-area cell. The horizontal positions of two impacts flank the tangential velocity at the impact between them."),
    "orchid": ("Stadium", "Each petal averages the position and tangential velocity of three successive impacts. Prism colours the overlapping folds. The second half takes the camera between the petals."),
    "kite": ("Stadium", "A flight length sits between two successive tangential velocities as the straight walls grow longer."),
    "crossing": ("Stadium", "Two consecutive flights contribute their combined length and their difference. Angular momentum supplies the third coordinate."),
    "square-orchid": ("Moving circle · 56%", "The circle spans 56% of the square and bounces between its walls. Each point averages three successive impacts."),
    "square-nautilus": ("Moving circle · 56%", "A flight vector and a later tangential velocity form a shell. The camera reaches the centre at 2:05.56, leaving 2.44 seconds to watch the rotating folds from inside."),
    "pinwheel": ("Elliptical caps", "Angular momentum after seven impacts. A turquoise ridge separates the blues. The finest bands fade into indigo as the caps stretch."),
    "box-bloom": ("Rounded obstacle", "An inner square rounds into a circle. Each point averages the position and tangential velocity of three impacts."),
    "glass-marble": ("Rounded walls", "The square table becomes circular. The displacement of one flight and the tangential velocity at the following impact trace a shell."),
    "undertow": ("Rounded rectangle", "Each pixel records tangential velocity after six impacts. Coral and violet distinguish the two directions as the oval grows straight walls."),
    "turning-star": ("Tilted obstacle", "The circle sharpens into a square tilted by 27°. The separation of two impacts and the tangential velocity between them draw a star."),
    "pearl": ("Rounded rectangle", "Compare how a small change of aim grows over 22 impacts in either direction. The brightest regions are the least sensitive."),
    "citadel": ("Central section", "Each crossing of the dashed centre line gives a position and horizontal velocity. A slow sweep and a nine-frame exposure bring out the islands."),
    "square-orchid-return": ("Moving circle · 56%", "The circle returns from the opposite corner. A later camera angle reveals how the three-impact averages fold together."),
    "square-nautilus-return": ("Moving circle · 56%", "A second pass follows the final rebounds as the obstacle travels back towards the centre."),
    "citadel-return": ("Central section", "At every centre-line crossing, record position and horizontal velocity. The islands in this section become nested curves when the table reaches an ellipse."),
    "glass-marble-end": ("Rounded walls", "The camera pulls back from the centre for four seconds. The caption and table fade away in turn. One flight’s displacement and a later tangential velocity trace a sphere as the square becomes a circle. In the film the sphere fades with the four-second musical tail.")
}


def rows():
    position = 0
    for shot in FILM:
        name = shot["id"]
        kind, note = NOTES[name]
        seconds = frames(shot) // FPS
        yield dict(id=name, title=shot["name"], kind=kind, note=note, start=position,
                   duration=seconds, clock=f"{position//60}:{position%60:02}")
        position += seconds


def poster(shot):
    slug = shot["id"]
    raw = sp.check_output(["ffmpeg", "-v", "error", "-ss", str(shot["poster"] / 30),
                           "-threads", "3", "-i", GALLERY / (slug + ".mp4"), "-frames:v", "1",
                           "-c:v", "png", "-f", "image2pipe", "-"])
    with Image.open(io.BytesIO(raw)) as im:
        im.save(GALLERY / (slug + ".jpg"), quality=95, subsampling=0)
        im.resize((560, 315), Image.Resampling.LANCZOS).save(GALLERY / (slug + "-sm.jpg"), quality=90)


def sheet(data, name, selection, cols=3):
    width, height, gap, label = 480, 270, 12, 45
    lines = (len(selection) + cols - 1) // cols
    sheet = Image.new("RGB", ((width + gap)*cols + gap, (height + label + gap)*lines + gap), "#0c1017")
    pen = ImageDraw.Draw(sheet)
    fontdir = Path("C:/Windows/Fonts")
    face = ImageFont.truetype(str(fontdir / "seguisb.ttf"), 21)
    mono = ImageFont.truetype(str(fontdir / "consola.ttf"), 19)
    for i, index in enumerate(selection):
        x, y = gap + (i % cols)*(width+gap), gap + (i // cols)*(height+label+gap)
        if index is None:
            pen.text((x+22, y+94), "Billiards in Motion", font=ImageFont.truetype(str(fontdir / "seguisb.ttf"), 41),
                     fill="#f2f7ff")
            pen.text((x+24, y+160), f"13 SCENES    /    {HEIGHT}p    /    2:44", font=mono, fill="#7ce7cd")
            continue
        row = data[index]
        with Image.open(GALLERY / (row["id"]+".jpg")) as im:
            sheet.paste(im.resize((width, height), Image.Resampling.LANCZOS), (x, y))
        y += height + 5
        pen.text((x+6, y+3), f"{index+1:02}", font=mono, fill="#7ce7cd")
        pen.text((x+45, y), row["title"], font=face, fill="#f2f7ff")
        pen.text((x+width-57, y+3), row["clock"], font=mono, fill="#a5b1c2")
    sheet.save(GALLERY / name, quality=93, subsampling=0)


def settled():
    # Film times inside the full-brightness holds.
    panel = Image.new("RGB", (1488, 334), "#0c1017")
    pen = ImageDraw.Draw(panel)
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 20)
    for i, (name, time) in enumerate([("Pearl", 103.5), ("Citadel", 151.5), ("Glass Marble", 159.94)]):
        raw = sp.check_output(["ffmpeg", "-v", "error", "-ss", str(time),
                               "-i", GALLERY / DRAFT, "-frames:v", "1",
                               "-c:v", "png", "-f", "image2pipe", "-"])
        x = 12 + i*492
        with Image.open(io.BytesIO(raw)) as im:
            panel.paste(im.resize((480, 270), Image.Resampling.LANCZOS), (x, 12))
        pen.text((x+4, 292), f"{int(time//60)}:{int(time%60):02}    {name}", fill="#bff7ed", font=font)
    panel.save(GALLERY / "settled.jpg", quality=94, subsampling=0)


def flights(data):
    """Match the two centre views to their time in the edit."""
    image = Image.new("RGB", (1488,666), "#0c1017")
    pen = ImageDraw.Draw(image)
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 21)
    mono = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 20)
    for i, (name, times) in enumerate([("square-nautilus", (1, 5.6, 7.5)), ("glass-marble-end", (0, 4.75, 7.5))]):
        row = next(s for s in data if s["id"] == name)
        for j, t in enumerate(times):
            clock = row["start"] + t
            x, y = 12+j*492, 12+i*327
            raw = sp.check_output(["ffmpeg", "-v", "error", "-ss", str(t), "-threads", "3",
                                   "-i", GALLERY/(name+".mp4"), "-frames:v", "1",
                                   "-vf", "scale=480:270:flags=lanczos", "-c:v", "png", "-f", "image2pipe", "-"])
            with Image.open(io.BytesIO(raw)) as im:
                image.paste(im, (x,y))
            pen.text((x+4,y+280), row["title"], font=font, fill="#ecf7ff")
            pen.text((x+474,y+283), f"{int(clock//60)}:{clock%60:04.1f}", anchor="ra", font=mono, fill="#7ce7cd")
    image.save(GALLERY/"camera-flights.jpg", quality=96, subsampling=0)


def build():
    data = list(rows())
    for shot in FILM:
        poster(shot)
    settled()
    flights(data)
    sheet(data, "all-studies.jpg", [None, *range(len(data))], cols=2)
    sheet(data, "highlights.jpg", [0, 1, 2, 8, 9, 12])
    page = (HERE / "gallery.html").read_text(encoding="utf-8-sig")
    motion = '<a href="sampling.mp4">Watch the split-screen loop ↗</a>' if (GALLERY/"sampling.mp4").is_file() else ""
    page = page.replace("<!-- MOTION -->", motion)
    page = page.replace("/* MOVIE */", DRAFT).replace("/* FORMAT */", f"{HEIGHT}p &nbsp; {FPS} fps")
    if (GALLERY/"starting-gaps.mp4").is_file() and (GALLERY/"starting-gaps.jpg").is_file():
        page = page.replace("<!-- STARTING GAPS -->", """<section>
<div class="row"><h2>Four starting gaps</h2><a class="mono" href="starting-gaps.mp4">Watch the comparison ↗</a></div>
<p>All eight balls leave the lower wall at the same speed and angle. Each gold ball starts ten times closer to its cyan partner than in the previous example. The film uses the top right pair.</p>
<video src="starting-gaps.mp4" poster="starting-gaps.jpg" controls muted loop playsinline preload="metadata" style="width:100%;height:auto"></video>
</section>""")
    payload = json.dumps(data, ensure_ascii=False).replace("<", r"\u003c")
    (GALLERY / "index.html").write_text(page.replace("/* CUT */[]", payload), encoding="utf-8")


if __name__ == "__main__":
    build()

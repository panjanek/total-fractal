"""Transparent lower-right table drawings for the 1080p edit."""

from math import cos, sin, pi

from PIL import Image, ImageDraw, ImageFont

from tracer import BALL, TRAIL, scale as pixels_per_unit

SIZE = (338, 214)
MARGIN = (50, 44)
SCALE = 3
WALL = (189, 216, 242, 255)
ARC = (102, 243, 224, 255)
BODY = (255, 195, 110, 255)


def diagram(shot, outline, trail, resolution=1):
    table, holes = outline["Wall"], outline["Obstacles"]
    w, h = SIZE
    k = SCALE * resolution
    im = Image.new("RGBA", (w * k, h * k))
    pen = ImageDraw.Draw(im)
    # A translucent dark ground keeps the lines readable over full-bleed maps.
    pen.rounded_rectangle((k, k, (w-1)*k, (h-1)*k), radius=17*k,
                          fill=(3, 10, 23, 209), outline=(139, 192, 222, 85), width=k)
    scale = pixels_per_unit(table[0])

    def path(a, b, rx, ry, x=0, y=0, rotation=0):
        c, s = cos(rotation * pi / 180), sin(rotation * pi / 180)
        arcs = []
        for corner, (dx, dy) in enumerate(((1, 1), (-1, 1), (-1, -1), (1, -1))):
            points = []
            for n in range(25):
                angle = (corner + n / 24) * pi / 2
                u = dx * (a - rx) + rx * cos(angle)
                v = dy * (b - ry) + ry * sin(angle)
                points.append((round(k * (w/2 + scale * (x + u*c - v*s))),
                               round(k * (h/2 - scale * (y + u*s + v*c)))))
            arcs.append(points)
        return arcs

    edges = path(*table)
    outline = sum(edges, [])
    # Clip the older, longer trace to the current moving boundary.
    inside = Image.new("RGBA", im.size, (9, 23, 41, 238))
    mask = Image.new("1", im.size)
    ImageDraw.Draw(mask).polygon(outline, fill=1)
    tail = ImageDraw.Draw(inside)
    # Use the same physical coordinates for every trail vertex even as the scale changes.
    def screen(pt):
        return round(k*(w/2 + scale*pt[0])), round(k*(h/2 - scale*pt[1]))

    for j in range(1, len(trail)):
        t = 1 - (len(trail)-1-j) / TRAIL
        v = .25*t**1.25 + .75*t**8
        color = (int(9 + 173*v*v), int(23 + 204*v), int(41 + 214*v), 250)
        tail.line((screen(trail[j-1]), screen(trail[j])), fill=color, width=round((.85+1.6*v)*k))
    im.paste(inside, mask=mask)
    pen.line(outline + outline[:1], fill=WALL, width=2*k, joint="curve")
    for arc in edges:
        pen.line(arc, fill=ARC, width=2*k, joint="curve")
    for x, y, size, r, angle in holes:
        line = sum(path(size, size, r, r, x, y, angle), [])
        pen.polygon(line, fill=(115, 69, 37, 255))
        pen.line(line + line[:1], fill=BODY, width=2*k, joint="curve")
    if shot["id"].startswith("citadel"):
        for i in range(-10, 11):
            a = (w/2 + i * 11.6) * k
            pen.line((a-2*k, h*k/2, a+2*k, h*k/2), fill=BODY, width=2*k)
    u, v = screen(trail[-1])
    for radius, color in [(BALL+1, "#2298cb"), (BALL, "#efffff")]:
        d = radius*k
        pen.ellipse((u-d, v-d, u+d, v+d), fill=color)
    return im.resize((w*resolution, h*resolution), Image.Resampling.LANCZOS)


def caption(text, filename, scale=1):
    # A quiet backing keeps a single line legible over both black and full-frame maps.
    font = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 36*scale)
    width = 2 * round(font.getlength(text)/2) + 60*scale
    if width > 1420*scale:
        raise ValueError(f"Caption would overlap the diagram: {text}")
    image = Image.new("RGBA", (width, 74*scale))
    pen = ImageDraw.Draw(image)
    pen.rounded_rectangle((0, 0, width-1, 74*scale-1), radius=13*scale, fill=(3, 10, 23, 205))
    pen.rounded_rectangle((15*scale, 19*scale, 19*scale, 55*scale), radius=2*scale, fill=ARC)
    pen.text((34*scale, 35*scale), text, anchor="lm", fill=(242, 248, 255, 255), font=font)
    image.save(filename)

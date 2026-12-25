"""Transparent lower-right table drawings for the 1080p edit."""

from math import cos, sin, pi

from PIL import Image, ImageDraw

SIZE = (260, 164)
MARGIN = (50, 44)
SCALE = 4
WALL = (189, 216, 242, 255)
ARC = (102, 243, 224, 255)
BODY = (255, 195, 110, 255)


def diagram(shot, outline):
    table, holes = outline["Wall"], outline["Obstacles"]
    w, h = SIZE
    k = SCALE
    im = Image.new("RGBA", (w * k, h * k))
    pen = ImageDraw.Draw(im)
    # A translucent dark ground keeps the lines readable over full-bleed maps.
    pen.rounded_rectangle((k, k, (w-1)*k, (h-1)*k), radius=17*k,
                          fill=(3, 10, 23, 209), outline=(139, 192, 222, 85), width=k)
    scale = min(111 / table[0], 63)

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
    pen.polygon(outline, fill=(9, 23, 41, 238))
    pen.line(outline + outline[:1], fill=WALL, width=2*k, joint="curve")
    for arc in edges:
        pen.line(arc, fill=ARC, width=2*k, joint="curve")
    for x, y, size, r, angle in holes:
        line = sum(path(size, size, r, r, x, y, angle), [])
        pen.polygon(line, fill=(115, 69, 37, 255))
        pen.line(line + line[:1], fill=BODY, width=2*k, joint="curve")
        if shot["kind"] == "bounce":
            u, v = w/2 + x*scale, h/2 - y*scale
            pen.ellipse(((u-3)*k, (v-3)*k, (u+3)*k, (v+3)*k), fill=(255, 228, 184, 255))
    if shot["id"].startswith("citadel"):
        for i in range(-10, 11):
            a = (w/2 + i * 8.8) * k
            pen.line((a-2*k, h*k/2, a+2*k, h*k/2), fill=BODY, width=2*k)
    return im.resize(SIZE, Image.Resampling.LANCZOS)

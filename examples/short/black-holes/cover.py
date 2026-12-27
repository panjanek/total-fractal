"""Upright thumbnail for the black-hole short: one moment of the film, rendered again with room for the title.

  python -B examples/short/black-holes/cover.py                     # the cover at 1.35 s
  python -B examples/short/black-holes/cover.py --t 1.6 --name try  # another moment

The film's camera stays where it is. Its picture is widened by --widen and moved by --shift (right and up, in half
heights of the film's picture), so the holes sit below the title. Writes <name>.png (2160x3840), <name>_1080.jpg to
upload and <name>_frame.png without the title.
"""
import argparse, tempfile
from pathlib import Path
import numpy as np
from PIL import Image
import make

# Starts below the top eighth, which the 3:4 grid of a profile page cuts off. Not emboldened: at this size the I, T and
# I of the first line would touch.
TITLE = {**make.TITLE_STYLE, "lines": make.TITLES[0]["lines"], "y": .146, "width": .82, "embolden": 0}


def rows(t, shift, widen):
    """The film's rows up to the moment t, for the trails, with the changed view."""
    out = []
    for i in range(-make.LEAD, 1):
        row = make.frame_row(t + i / 30)
        row[92:95] = 80, 1, .055
        row[95:97] += np.array(shift) * row[23]
        row[23] *= widen
        out.append(row)
    return np.array(out)


def main():
    a = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    a.add_argument("--out", default="D:/tmp/total-fractal-files/black-holes-short/thumbnail")
    a.add_argument("--name", default="black-holes-short-cover")
    a.add_argument("--t", type=float, default=1.35, help="seconds into the film")
    a.add_argument("--shift", default=".03,.365")
    a.add_argument("--widen", type=float, default=1.27)
    a.add_argument("--size", default="2160x3840")
    a.add_argument("--ss", type=int, default=4)
    a = a.parse_args()
    size = tuple(int(x) for x in a.size.split("x"))
    out = Path(a.out); out.mkdir(parents=True, exist_ok=True)
    frame = out / f"{a.name}_frame.png"
    with tempfile.TemporaryDirectory() as work:
        make.prepare(rows(a.t, [float(x) for x in a.shift.split(",")], a.widen), Path(work))
        make.run(Path(work), size, a.ss, 1, make.LEAD, 1, 30, frame)
    make.Titles(size)                       # finds examples/common
    import titles
    image = titles.draw(Image.open(frame), TITLE)
    image.save(out / f"{a.name}.png")
    small = out / f"{a.name}_1080.jpg"
    image.resize((1080, round(1080 * size[1] / size[0])), Image.LANCZOS).save(small, quality=93, subsampling=0, optimize=True)
    print(f"{small} ({small.stat().st_size / 1e6:.2f} MB)")


if __name__ == "__main__":
    main()

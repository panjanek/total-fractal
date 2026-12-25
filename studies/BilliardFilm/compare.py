"""Compare sampling and density palettes independently at the same camera pose."""

import json
import subprocess as sp

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from render import EXE, GALLERY, REPO, SHOTS, WORK


def compare():
    GALLERY.mkdir(exist_ok=True, parents=True)
    spec = WORK / "comparison.json"
    title = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 28)
    label = ImageFont.truetype("C:/Windows/Fonts/seguisb.ttf", 21)
    caption = ImageFont.truetype("C:/Windows/Fonts/consola.ttf", 18)
    image = Image.new("RGB", (1488, 1094), "#0a101a")
    pen = ImageDraw.Draw(image)
    pen.text((16,12), "Point density at 1080p", font=title, fill="#ffffff")
    pen.text((988,22), "Same frame  /  same camera  /  1:1 crops", font=caption, fill="#95bacd")
    for col, header in enumerate(["Original count", "Twice the points", "Twice the points + new palette"]):
        pen.text((16+492*col,60), header, font=label, fill="#afc7d7")
    for row, (slug, frame) in enumerate([("crossing",315), ("nautilus",153), ("orchid",385)]):
        shot = next(s for s in SHOTS if s["id"] == slug)
        example = REPO / "examples/billiards" / (slug+".billiard.json")
        source = json.loads(example.read_text(encoding="utf-8-sig"))
        original = source["sampling"]["points"]
        if shot["points"] != 2*original:
            raise ValueError(f"{slug} should have double the original sampling")
        luminance = []
        for col in range(3):
            config = dict(shot)
            config.pop("deepPoints", None)  # compare fixed sample counts
            if col < 2:
                config.pop("grade")
            if col == 0:
                config["points"] = original
            spec.write_text(json.dumps([config]), encoding="utf-8")
            path = WORK / f"{slug}-compare-{col}.png"
            sp.run([EXE, spec, slug, path, str(frame)], cwd=REPO, check=True)
            with Image.open(path) as im:
                crop = im.crop((720,405,1200,675))
                x, y = 12+col*492, 103+row*330
                image.paste(crop, (x, y))
                pen.text((x+3,y+279), shot["name"],font=label,fill="#eef3fc")
                palette = config.get("grade",source["plot"]["palette"])
                detail = f"{config['points']/1e6:.2f} M  /  {palette}"
                pen.text((x+472,y+283), detail, anchor="ra", font=caption,fill="#74e4d3")
                luminance.append(np.asarray(crop.convert('L'),dtype='f'))
        # A local roughness indicator. Use identical pixels and the original palette.
        valid = (luminance[1][:,1:-1] > 45) & (luminance[1][:,1:-1] < 210)
        rough = [float(np.mean(np.abs(np.diff(y,n=2,axis=1))[valid])) for y in luminance[:2]]
        print(f"{slug} mean absolute second difference in midtones {rough[0]:.2f} to {rough[1]:.2f}")
    image.save(GALLERY/"density.jpg",quality=97,subsampling=0)


if __name__ == "__main__":
    compare()

"""Build the portable gallery. The JSON manifest contains argument lists for Flows.exe."""
import argparse
import json
from pathlib import Path
import subprocess as sp

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
EXE = HERE / "bin/Release/net8.0-windows/Flows.exe"


def contact_sheet(out):
    """Make a still index of the second series, one row per system."""
    groups = [
        ("Rössler", "Return maps", ["arch", "fan", "ribbon", "folds"]),
        ("ABC flow", "Poincaré sections", ["vortices", "braids", "islet", "coast"]),
        ("Oscillators", "Energy transfer", ["exchange", "impulse", "dwell", "detuning"]),
        ("Pendulum", "Turns per cycle", ["plumes", "locks", "lobes", "stairs"]),
        ("Scattering", "Binary gravity", ["flybys", "delay", "deflection", "velocity"]),
    ]
    inputs, filters, tiles, coords, labels = [], [], [], [], []

    def label(x, y, text, size, colour, font="segoeui"):
        labels.append(rf"drawtext=fontfile='C\:/Windows/Fonts/{font}.ttf':text='{text}':"
                      f"x={x}:y={y}:fontsize={size}:fontcolor=0x{colour}")

    label(44, 35, "Returns and resonances", 43, "f5f2ea", "segoeuib")
    label("w-tw-44", 55, "TOTAL FRACTAL   /   FLOW STUDIES   02", 18, "86ddca", "consola")
    for row, (name, subtitle, items) in enumerate(groups):
        y = 116 + 222*row
        label(44, y+43, f"0{row+1}", 20, "86ddca", "consola")
        label(44, y+76, name, 32, "f5f2ea", "segoeuib")
        label(44, y+121, subtitle, 20, "adbcc4")
        for col, item in enumerate(items):
            i = len(tiles)
            inputs.extend(["-i", str(out / (item+".png"))])
            filters.append(f"[{i}:v]scale=352:198:force_original_aspect_ratio=decrease:flags=lanczos,"
                           f"pad=352:198:(ow-iw)/2:(oh-ih)/2:0x02040a,setsar=1,format=rgb24[v{i}]")
            tiles.append(f"[v{i}]")
            coords.append(f"{368*col}_{222*row}")
    filters.append("".join(tiles)+f"xstack=inputs={len(tiles)}:layout="+"|".join(coords)
                   +":fill=0x0d1217,pad=1760:1240:260:116:0x0d1217,"+",".join(labels)+"[page]")
    sp.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(filters),
            "-map", "[page]", "-frames:v", "1", str(out.parent / "studies.png")], check=True)


def preview(shots, out, second):
    """Concatenate the selected examples with a caption strip below the mathematics."""
    captions = {
        "unfold": "Final angles   /   Time 5 to 10.6",
        "tides": "Forward and backward stretching   /   One period",
        "strobe": "Stroboscopic section   /   One period",
        "binary-drift": "First contact   /   Mass fraction and launch velocity",
        "islands": "Poincaré section   /   Energy 0.082 to 0.139",
        "wings": "Terminal lobe   /   Moving initial plane",
    }
    inputs, filters, labels = [], [], []
    features = [s for s in shots if "clip" in s and (not second or "chapter" in s)]
    for i, shot in enumerate(features):
        clip = shot["clip"]
        caption = shot.get("chapter") or captions[clip]
        inputs.extend(["-i", str(out / (clip+".mp4"))])
        labels.append(f"[v{i}]")
        filters.append(
            f"[{i}:v]scale=-2:424:flags=lanczos,setsar=1,pad=854:480:(ow-iw)/2:0:black,"
            "drawbox=x=0:y=424:w=854:h=56:c=0x101419:t=fill,"
            rf"drawtext=fontfile='C\:/Windows/Fonts/segoeuib.ttf':text='{i+1:02d}':x=22:y=452-th/2:fontsize=16:fontcolor=0x77e8cd,"
            rf"drawtext=fontfile='C\:/Windows/Fonts/segoeui.ttf':text='{shot['title']}':x=64:y=452-th/2:fontsize=21:fontcolor=0xfffcf6,"
            rf"drawtext=fontfile='C\:/Windows/Fonts/segoeui.ttf':text='{caption}':x=w-tw-22:y=452-th/2:fontsize=16:fontcolor=0xbfd1d3[v{i}]")
    filters.append("".join(labels)+f"concat=n={len(labels)}:v=1:a=0[v]")
    path = out.parent / ("returns-and-resonances.mp4" if second else "continuous-dynamics.mp4")
    sp.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(filters),
            "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "15",
            "-pix_fmt", "yuv420p", "-movflags", "+faststart", path], check=True)
    print(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--series", type=int, choices=[1, 2], default=1, help="1 = original gallery, 2 = returns and resonances")
    parser.add_argument("--render", action="store_true", help="Build and render missing shots")
    parser.add_argument("--force", action="store_true", help="Re-render all, including existing media")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--stills", action="store_true", help="Skip movies")
    group.add_argument("--reel", action="store_true", help="Also make the labelled 39-second preview")
    opts = parser.parse_args()
    second = opts.series == 2
    out = ROOT / ("runs/flows2/gallery" if second else "runs/flows/gallery")
    shots = json.loads((HERE / ("studies.json" if second else "gallery.json")).read_text(encoding="utf-8"))
    out.mkdir(exist_ok=True, parents=True)
    if opts.render or opts.force:
        sp.run(["dotnet", "build", str(HERE), "-c", "Release", "-m:1", "-p:UseSharedCompilation=false"],
               cwd=ROOT, check=True)

    def media(name, args, suffix):
        path = out / (name+suffix)
        if opts.force or (opts.render and not path.exists()):
            temp = path.with_suffix(".partial"+suffix)
            sp.run([EXE, *args.split(), "--out", temp], cwd=ROOT, check=True)
            temp.replace(path)
        if not path.is_file():
            raise SystemExit(f"Missing {path}. Run with --render or --stills.")

    for shot in shots:
        media(shot["id"], shot["render"], ".png")
    for shot in shots:
        if opts.stills:
            for field in ("clip", "video", "move"):
                shot.pop(field, None)
        elif "clip" in shot:
            media(shot["clip"], shot["video"], ".mp4")
    template = (HERE / "gallery.html").read_text(encoding="utf-8")
    if second:
        template = (template.replace("Continuous dynamics", "Returns and resonances")
                    .replace("Flow studies", "Flow studies II").replace("runs/flows/", "runs/flows2/"))
        if opts.reel:
            template = template.replace('<nav aria-label="Browse studies">',
                                        '<nav aria-label="Browse studies"><a id="feature" '
                                        'href="../returns-and-resonances.mp4">Watch all five · 38 s</a>')
    page = template.replace("/* MANIFEST */", json.dumps(shots, ensure_ascii=False))
    index = out / "index.html"
    index.write_text(page, encoding="utf-8")
    print(index)
    if opts.reel:
        if second:
            contact_sheet(out)
        preview(shots, out, second)


if __name__ == "__main__":
    main()

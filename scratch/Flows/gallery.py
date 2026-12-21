"""Build the portable gallery. The JSON manifest contains argument lists for Flows.exe."""
import argparse
import json
from pathlib import Path
import subprocess as sp

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
OUT = ROOT / "runs/flows/gallery"
EXE = HERE / "bin/Release/net8.0-windows/Flows.exe"


def preview(shots):
    """Concatenate the six examples with a caption strip below the mathematics."""
    captions = {
        "unfold": "Final angles   /   Time 5 to 10.6",
        "tides": "Forward and backward stretching   /   One period",
        "strobe": "Stroboscopic section   /   One period",
        "binary-drift": "First contact   /   Mass fraction and launch velocity",
        "islands": "Poincaré section   /   Energy 0.082 to 0.139",
        "wings": "Terminal lobe   /   Moving initial plane",
    }
    inputs, filters, labels = [], [], []
    for i, shot in enumerate(s for s in shots if "clip" in s):
        clip = shot["clip"]
        inputs.extend(["-i", str(OUT / (clip+".mp4"))])
        labels.append(f"[v{i}]")
        filters.append(
            f"[{i}:v]scale=-2:424:flags=lanczos,setsar=1,pad=854:480:(ow-iw)/2:0:black,"
            "drawbox=x=0:y=424:w=854:h=56:c=0x101419:t=fill,"
            rf"drawtext=fontfile='C\:/Windows/Fonts/segoeuib.ttf':text='{i+1:02d}':x=22:y=452-th/2:fontsize=16:fontcolor=0x77e8cd,"
            rf"drawtext=fontfile='C\:/Windows/Fonts/segoeui.ttf':text='{shot['title']}':x=64:y=452-th/2:fontsize=21:fontcolor=0xfffcf6,"
            rf"drawtext=fontfile='C\:/Windows/Fonts/segoeui.ttf':text='{captions[clip]}':x=w-tw-22:y=452-th/2:fontsize=16:fontcolor=0xbfd1d3[v{i}]")
    filters.append("".join(labels)+f"concat=n={len(labels)}:v=1:a=0[v]")
    path = OUT.parent / "continuous-dynamics.mp4"
    sp.run(["ffmpeg", "-v", "error", "-y", *inputs, "-filter_complex", ";".join(filters),
            "-map", "[v]", "-c:v", "libx264", "-preset", "medium", "-crf", "15",
            "-pix_fmt", "yuv420p", "-movflags", "+faststart", path], check=True)
    print(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--render", action="store_true", help="Build and render missing shots")
    parser.add_argument("--force", action="store_true", help="Re-render all, including existing media")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--stills", action="store_true", help="Skip movies")
    group.add_argument("--reel", action="store_true", help="Also make the labelled 39-second preview")
    opts = parser.parse_args()
    shots = json.loads((HERE / "gallery.json").read_text(encoding="utf-8"))
    OUT.mkdir(exist_ok=True, parents=True)
    if opts.render or opts.force:
        sp.run(["dotnet", "build", str(HERE), "-c", "Release", "-m:1", "-p:UseSharedCompilation=false"],
               cwd=ROOT, check=True)

    def media(name, args, suffix):
        path = OUT / (name+suffix)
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
    page = template.replace("/* MANIFEST */", json.dumps(shots, ensure_ascii=False))
    index = OUT / "index.html"
    index.write_text(page, encoding="utf-8")
    print(index)
    if opts.reel:
        preview(shots)


if __name__ == "__main__":
    main()

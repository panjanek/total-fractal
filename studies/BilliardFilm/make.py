"""Build the film and review gallery, or test a few native UHD frames independently."""

import argparse
import os
from pathlib import Path
import subprocess as sp


def smoke():
    from render import GALLERY, SHOTS, FPS, FILM, FADE, WORK, composite, frames, opening, outlines, source
    from edit import check_video

    if FPS != 60 or WORK.name not in ("billiard-film-09-smoke", "billiard-film-09-smoke-high"):
        raise RuntimeError("Run native checks in the isolated smoke directory")
    assert sum(map(frames, FILM)) + FADE*FPS == 9840
    GALLERY.mkdir(parents=True, exist_ok=True)
    tables = outlines()
    for shot in SHOTS:
        assert len(tables[shot["id"]]) == frames(shot)
    # Exercise the actual handoff, the caption, an inside view and the coda's two camera regimes.
    opening(probe=6)
    check_video(GALLERY/"opening.mp4", 12)
    cases = [("doublet", 90), ("orchid", 354), ("square-nautilus", 405),
             ("glass-marble-end", 0), ("glass-marble-end", 240), ("glass-marble-end", 421)]
    for name, first in cases:
        shot = next(s for s in SHOTS if s["id"] == name)
        out = GALLERY/f"{name}-{first}.mp4"
        clip = source(shot, start=first, length=5)
        composite(shot, clip, out, tables[name], start=first, length=5)
        check_video(out, 5)
    for clip in GALLERY.glob("*.mp4"):
        sp.run(["ffmpeg", "-v", "error", "-xerror", "-i", clip, "-f", "null", "-"], check=True)
    print("Native handoff, camera, caption and guide checks passed", GALLERY)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--uhd", action="store_true", help="Render the complete 3840 × 2160 master at 60 fps")
    mode.add_argument("--test-uhd", action="store_true", help="Short 4K60 checks in a separate directory")
    parser.add_argument("--high", action="store_true", help="Use higher sampling for --uhd or --test-uhd")
    parser.add_argument("--music", type=Path, help="Local 164-second Interstellar Mood recording")
    parser.add_argument("--previous", type=Path, help="Draft 05 doublet.mp4 for a 1080p comparison")
    parser.add_argument("--keep", action="store_true", help="Keep already composited clips with unchanged inputs")
    parser.add_argument("--reuse-raw", action="store_true", help="Reuse existing files in raw/ without checking for recipe changes")
    args = parser.parse_args()
    # Initialise the shared format before any render or edit modules are imported.
    os.environ["BILLIARD_PROFILE"] = "smoke" if args.test_uhd else "uhd" if args.uhd else "draft"
    if args.high:
        if not (args.uhd or args.test_uhd):
            parser.error("--high needs --uhd or --test-uhd")
        os.environ["BILLIARD_PROFILE"] += "-high"
    if args.test_uhd:
        smoke()
        return
    if not args.music or not args.music.is_file():
        parser.error("Provide the soundtrack with --music")
    if args.previous and (args.uhd or not args.previous.is_file()):
        parser.error("Use --previous with a 1080p Doublet clip for a draft only")
    from render import render, GALLERY
    from edit import assemble
    from gallery import build
    from sampling import compare, motion
    from verify import verify

    render(keep=args.keep, reuse_raw=args.reuse_raw)
    assemble(args.music)
    compare()
    if args.previous:
        motion(args.previous)
    if not args.uhd:
        import sys
        sp.run([sys.executable, Path(__file__).resolve().parents[1] / "BilliardIntro/starting_gaps.py"], check=True)
    build()
    verify(args.music)
    print(GALLERY / "index.html")


if __name__ == "__main__":
    main()

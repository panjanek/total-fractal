# Thumbnails

The thumbnail script renders a frame from a reel with thicker lines and adds a title.
The three examples use the [Vortex reel](../reels/vortex.reel.json) at 60 fps. Keep the
`_60fps.take.json` and `_60fps.bake.json` files from the [4K60 reel workflow](../../README.md#reels-takes-cut-to-music)
in the folder named by `work` in the reel recipe.

Run from the repository root with Python, NumPy, Pillow, the Windows title fonts and the
[Release CLI](../../README.md#quick-start) with OpenGL 4.5. Use `--tfractal` to specify another
executable or `--out` to choose a different output directory.

```powershell
python examples/thumbnail/make_thumbnail.py examples/thumbnail/vortex.thumb.json
```

`vortex.thumb.json` makes the thumbnail for the 4K60 vortex reel: the quadratic attractor of
`o01-walk-ice` at 0:47, with "STRANGE / ATTRACTORS" in the empty space at the top left. It writes to
`<work>/thumbnail` (here `D:/tmp/total-fractal-files/reels/vortex/thumbnail`):

- `vortex_1280.jpg`: 1280x720, about 0.3 MB, to upload (YouTube takes up to 2 MB).
- `vortex.png`: the same at 1920x1080.
- `vortex_frame.png`: the frame without the title.

`vortex-rings.thumb.json` is a second one: the glowing ring map of `e01-halo-rings-ice` at 0:20, the
title right-aligned in the empty top right (`"align": "right"`, `x` is then the block's right edge). Its
glow lines are already wide, so it keeps `thick` at 1: a smaller render mixed in only blurs them.

`vortex-short-cover.thumb.json` is a 9:16 cover for the v4 short (`vortex-short-cover_1080.jpg`,
1080x1920). It shows the ring map at the short's 0:20 (`"clip"` and `"t"` pick a clip frame directly,
as in the shorts specs), turned upright as the short shows it (`"rotate": "cw"`). The title is in the
short's own style.

At that frame the ring fills the upright image, so it is rendered smaller and lower: `"viewShift":
[-0.75, 0.1, 1.4]` scales the view by 1.4 and moves its centre (by multiples of the view's scale,
applied to every frame of a copied bake because the renderer smooths the camera). That frees the top
third for the title, which starts 13% from the top. That keeps it inside the middle 3:4 that
Instagram's profile grid shows.

The [black-hole short](../short/black-holes/README.md#cover) has its own cover script, since it isn't made from a reel.

## How the frame is made

Nothing is taken from the video. The reel time `at` is mapped to the clip and frame `tfractal reel`
cut there (at the spec's `fps`, so `60` picks the `_60fps` clips of a 4k60 reel), or `clip` and `t`
name the clip frame directly. That frame is rendered again from the clip's bake with
`tfractal take --frozen`, at `ss` 2 and `ppp` 512 by default (a still can afford more than a video
frame). Only the look and, where asked, the framing change:

- `look` overrides the recipe's look. For orbits, `exposureScale` below 1 brightens (it divides the
  density), and `gamma` below 1 lifts the faint sheets. Here `0.5` and `0.7`.
- `thick`: the frame is also rendered at 1/`thick` of the size, scaled up and mixed in with a
  per-pixel maximum. Lines come out about `thick` times wider while the full-size render keeps the
  fine detail. At 1/3 the attractor still reads as lines at 168x94, the smallest size YouTube shows.
- `rotate` (`cw` or `ccw`) turns the frame upright for a 9:16 cover, as the shorts show it.
- `viewShift` `[dcx, dcy, k]` scales the view by k and moves its centre by dcx, dcy times its
  half-height, in a copy of the bake.

Outputs are `<name>.png`, `<name>_frame.png` and a JPEG under 2 MB: 1280 wide for a 16:9 image
(`<name>_1280.jpg`), full size for an upright one (`<name>_1080.jpg`).

A frame takes well under a second per render. The reel time should not be inside a cross-fade (the
script says so if it is), since the video there is a blend of two clips.

## Title

The title is drawn by `examples/common/titles.py`, which the shorts script uses too. `title.lines` are
fitted to one width (`width`, a fraction of the image width), so a shorter word comes out bigger.
They're drawn in `font` (from the Windows font folder, or an absolute path) with an optional named style
of a variable font (`variation`, e.g. Bahnschrift `Bold Condensed`), made heavier by a stroke in the
letter colour (`embolden`). Behind them go a soft dark halo, which keeps them apart from the lines, and
a faint glow in `glow`. `x` and `y` place the top-left corner as fractions of the image size (`align`
`left`, `right` or `center` says which point of the block `x` is). Each line takes its colour from
`colors`. `outline` adds a hard dark stroke for busy backgrounds.

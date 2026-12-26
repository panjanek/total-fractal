# Billiard maps and sections

`tfractal billiard` follows a unit-speed particle from collision to collision on the CPU.
It finds the next intersection analytically using double precision. A reflection reverses
the normal velocity while preserving tangential velocity. Geometry stays fixed during
each simulation. Varying a radius between frames creates a family of tables, with no
energy transfer from a moving wall.

## Try it

Run from the repository root after the [Release build](../../README.md#quick-start).

```powershell
tfractal billiard examples/billiards/lantern.billiard.json --check
tfractal billiard examples/billiards/lantern.billiard.json --frame 414 --out runs/lantern.png
tfractal billiard examples/billiards/square-orchid.billiard.json --duration 8 --video runs/orchid.mp4 --poster runs/orchid.png
tfractal billiard examples/billiards/archipelago.billiard.json --width 960 --height 540 --points 2000000 --frame 267 --out runs/islands.png
tfractal billiard examples/billiards/four-corners.billiard.json --frame 307 --ss 1 --out runs/zoom.png
```

All thirteen recipes use 1920 × 1080 at 30 fps. To reproduce the eight-second previews, pass
`--duration 8` with `--video` and `--poster`. This retimes the full parameter sweep and rescales
the poster index. For a thirty-second 4K60 render use
`--width 3840 --height 2160 --fps 60 --duration 30`. Changing fps alone keeps the frame count.

## Catalogue

| Recipe | Measurement | Motion |
|---|---|---|
| [Lantern](lantern.billiard.json) | Midpoint of first and third hits, tangential speed at the middle hit | The straight sides grow during a 206° turn |
| [Three Flights](three-flights.billiard.json) | Incoming and next two flight lengths | The central fold opens |
| [Staircase](staircase.billiard.json) | Three successive boundary positions | Perimeter wraps create steps |
| [Nautilus](nautilus.billiard.json) | First flight displacement and third tangential speed | Perspective approach |
| [Doublet](doublet.billiard.json) | First x, middle tangential speed, third x | Two internal disks grow |
| [Orchid](orchid.billiard.json) | Centroid of three hits and mean tangential speed | The stadium stretches |
| [Kite](kite.billiard.json) | First tangential speed, length from second to third hit, second tangential speed | Two pointed wings turn |
| [Crossing Interior](crossing.billiard.json) | Angular momentum after the middle hit, sum and difference of adjacent lengths | A camera path passes close to two ridges |
| [Square Orchid](square-orchid.billiard.json) | Orchid launched on the obstacle | The disk opens up a ring |
| [Square Nautilus](square-nautilus.billiard.json) | Nautilus sampled over both boundaries | A circle becomes an ellipse |
| [Archipelago](archipelago.billiard.json) | Long trajectories in wall position and signed tangential speed | Elliptical caps stretch |
| [Pinwheel](pinwheel.billiard.json) | Angular momentum after seven collisions | Cap stretching twists the spiral |
| [Four Corners](four-corners.billiard.json) | Escape through three gates in both time directions | A 65,536× zoom about a four-hit orbit |

For the [film versions](../../studies/BilliardFilm/README.md#gallery-frames), use the separate
`BilliardFilm` executable. It shares the CLI's surface measurements and adds rounded tables,
a tilted rounded obstacle and a moving disk. In particular, the CLI Square Nautilus recipe
changes the disk's aspect ratio at a fixed centre. The film moves a circular disk whose
diameter stays at 56% of the square's side.

## Table and motion

Use a version 1 JSON recipe. Unknown JSON fields and CLI flags fail validation. The
`plot` object selects one of three types. The study is a measurement, so the same
surface can run on a variety of tables.

* `table.shape` defaults to `stadium`. Cap centres sit at ±`halfLength` on the x axis.
  Both `halfLength` and `radius` default to 1. Setting `halfLength` to 0 gives a circle.
  Optional `capX` sets the horizontal semiaxis of each cap. The vertical one is `radius`.
* With `rectangle`, `halfLength` and `radius` are the half-width and half-height.
  A direct hit on a corner reverses both velocity components in a single event.
* `table.obstacles` accepts up to 64 objects with `x`, `y`, `radius` and optional
  `radiusY`. The latter stays fixed when the horizontal radius changes. Omit it for
  circles. Obstacles must stay strictly inside the table and apart from one another.
  Conservative bounds use enclosing circles for separation, the smaller cap radius
  for stadium clearance and the largest obstacle sizes against the smallest table.
  This may reject some valid configurations of long thin ellipses.
* `to.table` interpolates `halfLength`, `radius`, `capX` and obstacle radii. Supply one
  object per obstacle in the same order, using `{}` for an unchanged obstacle.
* `motion` is `linear` by default. `ease` slows both ends using
  `u - ease × sin(2πu)/(2π)`, with strength `ease` between 0 and 1.
  `cycle` omits the duplicate endpoint and `loop` goes out and back with a cosine.
  Frame numbers start at zero. All parameters use absolute frame time.

## Return surfaces

`plot.type: "surface"` launches independent boundary states and follows each for
a few impacts. The eight `plot.study` names are the first eight recipe filenames
without their suffixes. The length of an incoming flight is obtained by reversing
the launch. Coordinates are normalized to the table dimensions before projection.

`sampling.points` sets the point budget and `sampling.seed` changes the deterministic
sampling pattern. For surfaces, `sampling.pattern` selects how wall position
and tangential speed are paired. The default `r2` uses the original jittered
low-discrepancy sequence. Use `stratified` to break up crosshatching on smooth
surfaces. It assigns one independently jittered launch to each equal-area
cell, including when the count has no convenient factors. `random` uses independent
uniform launches and can show more grain. All three are repeatable across frames
and worker counts. Maps and portraits retain their own sampling methods.

The default `boundary` is `outer`. Use `all` for the outer wall and
obstacles, or `obstacle` with a zero-based `sampling.obstacle` index (default 0).
The signed tangential velocity p ranges from −1 to 1. The outer wall coordinate s
runs counterclockwise from the rightmost midpoint and wraps at 1. The combined
chart appends clockwise obstacle perimeters in recipe order. On elliptical stadium
caps the chart retains the original circle's angle parameter. Elliptical obstacle
arc length is tabulated separately.

`camera` supports `yaw`, `pitch` and `roll` in degrees, `zoom` and
`targetX`, `targetY`, `targetZ` in normalized plot coordinates. Set `distance`
on the base camera for perspective and `lens` for the focal scale. Omit
`distance` throughout for an orthographic view. Parameters in `to.camera` change
over time. Alternatively use a top-level `path` of camera poses with strictly
increasing `at` values from 0 to 1. Each segment interpolates linearly in the
motion parameter. Missing fields inherit the base camera.

## Initial-condition maps

`plot.type: "map"` evaluates every subpixel independently. Set `map.x`, `map.y`,
`map.width` and `map.height` for the centre and full spans of the launch window.
`to.map` accepts `x`, `y`, `angle` and a multiplicative `zoom` interpolated
exponentially. Choose one of three values for `map.axes`.

* `s-p` uses outer-wall position and signed tangential speed.
* `xy` starts inside the table with a common heading `angle` in degrees from +x.
* `y-angle` holds x at `lineX`. The horizontal pixel coordinate is a heading
  offset in degrees added to `angle` and the vertical coordinate is y.

Set `map.collisions` for the number of hits. The available studies are `position`
(boundary coordinate), `angle` (signed incidence), `heading` (outgoing direction),
`momentum` (x vᵧ − y vₓ), `length` (last flight) and `sensitivity` (growth of
a small angular perturbation per hit). `timed-position` samples x at `map.time`.
Here the collision count is a safety limit. A launch that misses the time limit
or starts outside the playable region is black.

For `exit`, `escape-time` or `survival`, specify `map.openings`. Each has a
`wall` of `left`, `right`, `top` or `bottom`, a `center` and a `halfWidth`.
The interval uses y on side walls and x on top and bottom. Testing starts at the
next collision. Unescaped rays are black for the first two studies. Two-way
`survival` requires `s-p` and caps both counts at the limit. `meanWeight` mixes
the shorter count (0) with the mean (1). A finite cutoff cannot prove permanent
confinement. The palette cycles with `map.phase` and `plot.gain`.

## Long trajectories

`plot.type: "portrait"` with `study: "archipelago"` divides `sampling.points`
collisions among `portrait.orbits` trajectories. The initial wall coordinates vary
about `start` with amplitude `spread` and signed speeds span `pRange` about zero.
The wall axis is centred at `center`. Use `zoom` and `to.portraitZoom` to change scale.

* `hits` selects `outer`, `obstacle` or `all` contacts. With obstacles, `memory` in
  [0,1] weights points by incidence at the last obstacle hit and how recently it occurred.
* `ringStarts` reserves some starts near the four-hit bow-tie orbit in an empty stadium.
  `ringSpan` controls their spread in p. `symmetry` reflects points about both axes
  for an empty table with the chart centred at 0.25.
* `window` of 0, 1 or 2 gives a centred exposure of one, three or five frames.
  Neighbours outside the clip repeat the end frame. Individual stills and resumed
  sequences use the same neighbours. The finite orbit sample may leave gaps or flicker.

## Output and performance

Use `--check` to validate, `--save-recipe PATH` to save effective settings, and
`--profile` to report average render time excluding encoding. `--workers` limits
parallel computation. Surface and portrait plots use bilinear deposits, separable
blur (`plot.blur` in [0,0.5]) and logarithmic brightness. Set `plot.splatSigma`
to a Gaussian standard deviation in pixels (0.25–3) to replace the three-tap
blur. The normalised filter acts on linear density before colour mapping.
Try 1.0–1.2 pixels for fine-grained surfaces. Maps use their own supersampling.
The density renderer reuses
a bounded number of float buffers and combines them in fixed order. Higher
`--points` reduces grain. Maps use `--ss N` for N × N subpixels. Palettes are
`ultra`, `moon`, `bronze`, `tulip`, `night`, `dusk`, `opal`, `copper`, `prism`, `sunrise` and `laguna`. For projected density,
`opal` runs from blue to cream and `copper` from teal to gold. Both increase in
brightness towards the densest areas. For a wider range of hues try
`prism` (violet to cyan and coral), `sunrise` (plum to rose and amber) or
`laguna` (teal to yellow and coral). Animate exposure with `to.gain`.

`--out FILE.png --frame N` draws a still. `--out DIR` writes resumable PNGs.
`--video FILE.mp4` streams to FFmpeg and accepts `--codec`, `--crf` and `--ffmpeg`.
`--poster FILE.png` saves one video frame. Use `--poster-frame N` to change its index.
`--start` is inclusive, `--end` exclusive, and `--every N` divides the video rate by N.
Use `--overwrite` to replace existing PNG frames when changing a recipe.

# Continuous systems with `tfractal flow`

The command integrates trajectories on the GPU with fourth-order Runge–Kutta, or with a symplectic
method of the same order for the atom chain. Use a system name
for exploration and a `.flow.json` file to repeat a render. Build the [CLI](../../README.md#projects-src)
in Release mode. Rendering needs OpenGL 4.5 on Windows. Video output also needs FFmpeg.

For a **launch map**, each pixel represents an initial condition. Use `flow three-body` to
classify the first contact or exit and `flow scattering` to measure a flyby. For a **return map**
of a gravitational orbit, use [`tfractal section`](../sections/README.md). That command records
crossings and extrema on the CPU. Duffing’s periodic sampling stays in `flow`.

Run these commands from the repository root after the [quick start](../../README.md#quick-start).

```powershell
tfractal flow --help
tfractal flow double-gyre --phase .12 --ss 4 --out runs/gyre.png
tfractal flow examples/flows/three-body.flow.json --check
tfractal flow examples/flows/three-body.flow.json --frame 45 --out runs/binary.png
tfractal flow examples/flows/duffing.flow.json --video runs/section.mp4
```

| Recipe | Plot | What changes |
|---|---|---|
| [Double gyre](double-gyre.flow.json) | Forward and backward stretching | Start phase through one period, 7 s |
| [Restricted three-body problem](three-body.flow.json) | First contact or exit from an initial position | Mass fraction and vertical launch velocity, 6 s |
| [Launch plane](launch.flow.json) | First contact or exit from the origin | Initial velocities across the image |
| [Gravitational scattering](scattering.flow.json) | Outgoing deflection and time delay | Binary mass fraction and entry speed, 7 s |
| [Black-hole orbit](black-holes.flow.json) | Which of five black holes swallows each line of sight | Camera circles once, 16 s |
| [Black-hole dive](black-holes-dive.flow.json) | The same for a ring of six | Camera flies up to the ring and back, 12 s |
| [Tetrahedron](black-holes-tetrahedron.flow.json) | Shadows of four holes on a stretched sky | Half a turn that ends where it began, 8 s |
| [Pair](black-holes-pair.flow.json) | Shadows of two holes on a stretched sky | The holes close in until their shadows merge, then part, 10 s |
| [Breaking chain](chain.flow.json) | Which bond of a pulled row of ten atoms breaks first | Shape of the initial shake, 16 s |
| [Chain stretch](chain-stretch.flow.json) | How far the same chain stretches before it breaks | Shape of the shake, closer view, 12 s |
| [Chain friction](chain-damping.flow.json) | Which bond breaks first | Friction from almost none to strong and back, 12 s |
| [Duffing section](duffing.flow.json) | Position against velocity once per drive period | Sampling phase through one period, 6 s |
| [Duffing bifurcation](duffing-bifurcation.flow.json) | Repeated positions against drive amplitude | Drive amplitude across columns |
| [Duffing stability](duffing-stability.flow.json) | Tangent growth in a parameter plane | Angular frequency across columns, amplitude up the image |

The pictures here and in the [gallery](../../README.md#gallery) are frames of these recipes at 1280 × 720. Use
`--frame 47` for `black-holes`, `80` for `black-holes-tetrahedron`, `90` for `black-holes-dive`, `100` for
`black-holes-pair`, `116` for `chain`, `60` for `chain-stretch` and `0` for the others. For example:

```powershell
tfractal flow examples/flows/black-holes-tetrahedron.flow.json --frame 80 --width 1280 --height 720 --out runs/tetrahedron.png
```

## Save and animate a setup

```powershell
tfractal flow three-body --axes vx,vy --mu .35 --to-mu .48 --loop --duration 6 --fps 30 --save-recipe runs/launch.flow.json
tfractal flow runs/launch.flow.json --frame 90 --out runs/mid.png
tfractal flow runs/launch.flow.json --height 720 --width 1280 --out runs/launch --video runs/launch.mp4
```

A minimal moving recipe looks like this.

```json
{
  "system": "double-gyre",
  "parameters": { "phase": 0 },
  "to": { "phase": 1 },
  "motion": "cycle",
  "frames": 180
}
```

* Recipes use version 1 and camelCase names. For example, `--exit-radius` sets
  `parameters.exitRadius` and `--to-exit-radius` sets `to.exitRadius`. CLI options override the file.
  `--save-recipe` writes resolved settings, including dimensions, but leaves output paths and frame
  selection to the invocation. Used alone it saves without rendering. `--check` validates the recipe
  and reports the requested frame or endpoints without opening a GPU context.
* Choose `--frames N` or `--duration SECONDS`. The latter rounds seconds × fps to a frame count.
  The defaults are one frame and 30 fps. Use at least two frames when giving destinations.
  Physical integration time (`--time`) is independent of playback length.
* All named physical parameters can change together. Use `--to-phase`, `--to-mu`, etc.
  The view and integration horizon use top-level `toView` and `toTime`, or `--to-view` and
  `--to-time`. For frame i of N, linear motion uses i/(N−1), `--cycle` uses i/N for periodic
  sweeps and `--loop` uses (1−cos(2πi/N))/2 for an eased trip out and back.
* `--view cx,cy,halfHeight` sets the centre and half-height in plot coordinates. The horizontal
  extent follows the aspect ratio except on a bifurcation diagram, where `halfRange` sets it.
  The default height is 480. Omitting width gives 2:1 for the gyre and approximately 16:9 otherwise.
  Dimensions must be 16 to 8192 pixels and even for video.
* `--out FILE.png` writes one still, frame zero by default. `--out DIR` writes `frame_00000.png`
  and so on. Existing sequence frames are skipped unless you add `--overwrite`. Use a fresh
  directory when changing settings. `--video FILE.mp4` streams a complete new video and can be
  combined with PNG sequence output. Select a range with `--start`, `--end` (exclusive) and
  `--every N` (also divides the video frame rate by N). The video defaults are
  `--ffmpeg ffmpeg --codec libx264 --crf 18`.
* Fields use `--ss N` for N×N integration samples per pixel (default 2, maximum 8).
  `--dt` sets the nominal time step. A shorter final step reaches the requested horizon.
  Fields allow up to 30,000 nominal steps per trajectory. Density plots use orbits and hits instead.
  `--colormap`, `--secondary` and `--exit-map` accept the CLI's existing palette names.

## Double gyre

```powershell
tfractal flow double-gyre --direction forward --time 10 --to-time 22 --frames 120 --video runs/ridges.mp4
```

At its default 2:1 aspect ratio the `ftle` plot covers x in [0,2] and y in [0,1]. A narrower image at the same half-height crops the horizontal range. For
f = x + ε sin(2π(phase + t/period)) x(x−2), the stream function is A sin(πf) sin(πy).
The velocity is (−∂ψ/∂y, ∂ψ/∂x). Defaults are `--excursion .25` for ε, `--amplitude .1`
for A, `--period 10 --phase 0 --time 17 --dt .08`. Phase is measured in turns.

The shader advances the position and the 2×2 derivative of the flow with respect to the start.
It plots log of the largest singular value divided by elapsed time, the finite-time Lyapunov
exponent. `--direction both` overlays forward stretching (`--colormap ice`) and backward
stretching (`--secondary ember`). Select `forward` or `backward` to isolate either field.

## Circular restricted three-body problem

![Orange and blue regions of launches that hit one of two bodies, on a violet field of escapes](../images/launch.jpg)

The [launch plane](launch.flow.json). Every pixel starts at the origin with its own velocity.

```powershell
tfractal flow three-body --axes x,vy --y .08 --vx -.2 --out runs/mixed.png
tfractal flow three-body --u 1,0,0,-1 --v 0,1,1,0 --out runs/oblique.png
```

The `contact` plot launches a massless particle in a rotating plane. Separation, total GM and angular
speed are one. Masses 1−μ and μ sit at (−μ,0) and (1−μ,0). Defaults are `--mu .5 --radius .05
--exit-radius 4 --time 10 --dt .012`. The solver shortens its steps near the primaries and for
fast launches, and tests for contact along each short chord.

Use `--axes x,y` (default), `--axes vx,vy` or any two distinct state coordinates. For an oblique
plane supply both four-component directions `--u` and `--v`. The initial state at plot coordinates
(p,q) is **(x,y,vx,vy) + p U + q V**. The four offsets default to zero and can be animated.

The left and right absorbing discs use `--colormap ember` and `--secondary ice`. Time and impact
angle affect brightness. The first exit beyond the chosen radial cutoff uses `--exit-map neon`.
Dark pixels had neither event before the horizon. An exit at finite radius does not prove permanent
escape. Use 0 < μ < 1, 0.04 ≤ radius < 0.5, exit radius > 1 + radius and dt ≤ 0.02.

## Gravitational scattering

The [scattering recipe](scattering.flow.json) makes a seven-second loop of the binary flyby
study. The right-hand mass fraction rises from 0.285 to 0.462 as entry speed increases from
0.84 to 0.96, then both return to their starting values. Frame 105 shows the turnaround.

```powershell
tfractal flow examples/flows/scattering.flow.json --frame 105 --out runs/flyby.png
tfractal flow examples/flows/scattering.flow.json --video runs/scattering.mp4
tfractal flow scattering --plot deflection --mu .32 --speed .91 --view .55,.34,.62 --out runs/angle.png
tfractal flow scattering --plot delay --axes angle,speed --impact -.19 --out runs/delay.png
```

The primaries have the same units and orbits as in the circular restricted three-body plot.
A massless particle enters a circle around the barycentre. The horizontal axis is its incoming
inertial heading in radians, measured counterclockwise from the positive x axis. Choose one
of two vertical axes.

* `--axes angle,impact` varies the signed perpendicular offset of the incoming ray from the
  barycentre. Positive values are to the left when facing along the incoming velocity.
  Set the fixed speed with `--speed .84`. The default view is `-.36,-.24,1.38`.
* `--axes angle,speed` varies the entry speed at a fixed `--impact -.19`.
  The default view is `1.05,1.09,.86`. Only the fixed coordinate goes in `parameters` or `to`.

Changing `--axes` on a recipe drops the parameter and destination now supplied by the vertical
axis. The recipe keeps its camera, so set `--view` to frame the new range. Switching between
delay and either angular plot resets the palettes to the new defaults before applying any
command-line colour overrides.

The renderer interpolates the first outward crossing of the same circle. The three plots
use that event in different ways.

| Plot | Colour |
|---|---|
| `combined` (default) | Hue follows deflection. Longer delays increase brightness. |
| `deflection` | Outgoing inertial heading minus incoming heading, wrapped over one turn. |
| `delay` | Flight time minus the free-flight time along the incoming chord. Positive delays use `--colormap ember`, negative delays use `--secondary ice`. |

Both angular plots default to `--colormap cyclic`, the blue, cream and coral ramp from the
prototype. Other CLI palettes also work. Black marks launches outside the valid domain
(speed ≤ 0 or absolute offset ≥ circle radius). Near-black marks no return by `--time 26`.
The measurements are at finite radius. A longer run can resolve more late exits.

Defaults are `--mu .31 --softening .05 --exit-radius 4 --dt .023`. The force from each primary
uses (distance² + softening²) to the power −3/2 as its inverse-cube factor. This allows close
flybys through the softened potential. Steps shorten near each primary. Use 0 < μ < 1,
softening ≥ 0.02, exit radius > 1 and dt ≤ 0.04. Animate these parameters with `--to-mu`,
`--to-softening`, `--to-exit-radius` and the fixed coordinate with `--to-speed` or `--to-impact`.

## Black holes

![Five coloured shadows with repeated crescents on a stretched, spotted sky](../images/black-holes.jpg)

```powershell
tfractal flow black-holes --out runs/holes.png
tfractal flow black-holes --plot lens --layout cube --mass .28 --colormap magma --out runs/cube.png
tfractal flow black-holes --distance 0 --view 0,0,1.2 --out runs/inside.png
tfractal flow examples/flows/black-holes.flow.json --height 720 --width 1280 --video runs/orbit.mp4
```

Each pixel is a line of sight, traced from the camera past up to eight black holes. The holes carry
the largest charge a black hole can have, so their electric repulsion cancels gravity and any
arrangement stays at rest (the Majumdar–Papapetrou solution). With U = 1 + Σ m/r, light moves as it
would through flat space with refractive index U². Between the large shadows sit crescents, which are
further images of the same holes. More copies follow at every scale near the edges.
The [black-hole short](../short/black-holes/README.md) uses the same light paths with a starry sky, glowing discs
and moving holes.

| Plot | Colour |
|---|---|
| `capture` (default) | `--secondary spectral` tells which hole the ray falls into, darker for longer rays. Other rays show the sky in `--colormap cyclic`. |
| `lens` | All holes are black. Only the sky palette applies. |

![Black shadows of four holes, one wrapped around the others, on a violet sky](../images/black-holes-tetrahedron.jpg)

* `--layout ring` (default) and `line` take `--holes 1` to `8` (default 5). `tetrahedron`,
  `octahedron` and `cube` have 4, 6 and 8 holes. One hole sits at the centre. The recipe fields are
  `layout` and `holes`. `--radius 2` is the distance of the outermost holes from the centre and
  `--mass .32` the mass of each hole. `--spin 0` turns the group about the axis of the ring.
* The camera looks at the centre from `--distance 14`, turned by `--yaw 35`, `--pitch 30` and
  `--roll 0`. All angles are in degrees. A distance of zero puts it at the centre and a negative one
  behind it, looking away. `--view cx,cy,halfHeight` is in tangents of the angle from the optical
  axis, so the default `0,0,.45` spans about 48 degrees vertically.
* The sky has a dark chequer every 7.5 degrees. With `--sky camera` it follows the camera and only
  the holes appear to turn. With `--sky world` it stays fixed in space.
* `--dt .1` is the step as a fraction of the distance to the nearest hole. `--time 180` is the
  longest ray and must exceed `--exit-radius 100` plus the camera distance. Beyond the exit radius a
  ray counts as straight.

The layout, number of holes, sky and step stay fixed during a take. Animate the rest with `--to-yaw`,
`--to-distance`, `--to-spin` and so on.

A single hole of mass m must have a shadow of impact parameter 4m, and the renderer meets that within
a pixel. In the default view 99.6 % of pixels agree with an independent double-precision tracer to
within 2 of 255 levels, and 99.9 % at `--dt .05`.

## Breaking chain

![Rounded cells in purple, orange and cream that crowd together towards the slow side](../images/chain.jpg)

```powershell
tfractal flow chain --out runs/chain.png
tfractal flow chain --plot stretch --colormap magma --out runs/stretch.png
tfractal flow chain --atoms 5 --mode 2 --damping .02 --view=-2.5,1.2,1.2 --colormap ember --out runs/five.png
tfractal flow examples/flows/chain.flow.json --height 720 --width 1280 --video runs/chain.mp4
```

A row of equal atoms is held at the left end and pulled at constant speed at the right end until a
bond breaks. Neighbours are joined by Lennard-Jones forces, in units where the atom mass, the depth
of the bond energy and the distance of zero energy are one. The bonds start at rest length and the
atoms get a shake along the row, a standing wave whose strength is the vertical axis. The horizontal
axis is the base-2 logarithm of the pulling speed, so one unit doubles the speed.

| Plot | Colour |
|---|---|
| `snap` (default) | The bond that breaks, from the held end to the pulled end. `cyclic` by default. |
| `stretch` | How much longer the chain was when it broke, `ice` by default. `--gain 4` sets the contrast. |

![Bright web of ridges on dark blue](../images/chain-stretch.jpg)

Fast pulls break the bond next to the pulled end before the rest of the row notices. Slower pulls
leave time for waves to run back and forth, and the cells get smaller and more tangled. The bright
ridges of the `stretch` plot follow the borders between cells. There two bonds share the strain
almost equally and the chain holds out longer. Chains still in one piece after `--time 160` are dark.

* `--atoms 10` accepts 3 to 24 atoms and stays fixed during a take. More atoms take longer to render.
* `--mode 3` is the number of half waves in the shake. Fractions are allowed, which makes it a good
  parameter to animate. `--mixing 0` adds a share of the next mode. A shake with a negative
  strength starts in the opposite direction, so a view centred on zero shows both.
* `--damping .1` is friction against a resting background. Below about .03 much of the slow side
  turns to grain, because there the result depends on tiny differences in the start.
* `--break-length 2.6` is the bond length that counts as broken. At rest a bond has length 1.12.
* `--dt .02` suits shakes up to a strength of about 6. If atoms would pass through each other, the
  render stops with an error. Use a smaller step then.

Pulled slowly without a shake, the chain breaks just past the stretch of 10.9 % at which the force of
a Lennard-Jones bond peaks. In the default view 97 % of the chains break at the same bond as in an
independent double-precision solver, and 99 % at `--dt .01`. The rest lie on cell edges and in the
grain.

## Driven Duffing oscillator

The equation is x″ = x − x³ − δx′ + A cos(ωt). The drive uses angular frequency ω, amplitude A
and damping δ.

```powershell
tfractal flow duffing --phase .13 --view 0,0,1.36 --out runs/section.png
tfractal flow duffing --plot bifurcation --half-range .12 --view .37,0,1.7 --out runs/fork.png
tfractal flow duffing --plot stability --height 180 --ss 1 --out runs/stability.png
```

* **section** (default) plots (x,x′) once per drive period, with `--amplitude .39 --omega 1.2
  --damping .15 --phase 0`. Phase is in turns, from 0 to 1. A phase sweep reuses the same
  phase-zero samples on the GPU, integrating only the fractional period for each frame.
* **bifurcation** varies A across the width from view centre x minus `--half-range .19` to
  centre x plus that value. It plots x vertically at the sampling phase. Defaults include
  `--view .371,0,1.73 --omega 1.2 --damping .2 --phase 0`.
* Both density plots use deterministic starts, `--orbits 65536 --warmup 110 --hits 64 --dt .05`.
  Each orbit discards the warmup periods and contributes one point per subsequent period.
  Step counts round up to fit an integer number per period. Use 8 to 1024 steps per period,
  at most 100,000 steps per orbit and at most 16 million hits in total. Density is weighted
  by this choice of starting states. Adjust brightness with `--exposure` (145 for section, 28
  for bifurcation), `--gamma .86` and `--knee .22`.
* **stability** scans (ω,A) with `--view 1.15,.428,.352 --damping .2 --x 1 --velocity 0
  --time 360 --dt .06 --discard .4`. It evolves a small perturbation at fixed forcing phase,
  renormalises it periodically and averages log growth per unit time after discarding the
  initial fraction of steps. Negative growth uses `--colormap ice`, positive growth uses
  `--secondary ember`. This is a finite-time estimate along one tangent.

| [Bifurcation](duffing-bifurcation.flow.json) | [Stability](duffing-stability.flow.json) |
|:---:|:---:|
| ![Blue bands of chaotic positions with gaps where a few bright lines split in two](../images/duffing-bifurcation.jpg) | ![Orange chaotic wedges and pale stable edges on black](../images/duffing-stability.jpg) |

## Checking results

The shaders use single precision. A numerically finite trajectory can still be inaccurate.
Compare a second render with half the time step before relying on fine structure, particularly
for long integrations and close encounters. Start with `--height 180 --ss 1` for field previews.
For density previews reduce the number of orbits first to preserve the warmup interval.

After a Release build, run `python tests/test_flows.py -v` from the repository root with Python 3
and Pillow. The video test uses ffmpeg and ffprobe when available. Run
`python tests/test_flows.py Recipes -v` to check just the CLI and JSON handling without a GPU.

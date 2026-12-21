# Continuous systems with `tfractal flow`

The command integrates trajectories with fourth-order Runge–Kutta on the GPU. Use a system name
for exploration and a `.flow.json` file to repeat a render. Build the [CLI](../../README.md#projects-src)
in Release mode. Rendering needs OpenGL 4.5 on Windows. Video output also needs ffmpeg.

From the repository root, with `tfractal` on PATH, try these commands.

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
| [Duffing section](duffing.flow.json) | Position against velocity once per drive period | Sampling phase through one period, 6 s |
| [Duffing bifurcation](duffing-bifurcation.flow.json) | Repeated positions against drive amplitude | Drive amplitude across columns |
| [Duffing stability](duffing-stability.flow.json) | Tangent growth in a parameter plane | Angular frequency across columns, amplitude up the image |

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

The `ftle` plot covers x in [0,2] and y in [0,1]. For
f = x + ε sin(2π(phase + t/period)) x(x−2), the stream function is A sin(πf) sin(πy).
The velocity is (−∂ψ/∂y, ∂ψ/∂x). Defaults are `--excursion .25` for ε, `--amplitude .1`
for A, `--period 10 --phase 0 --time 17 --dt .08`. Phase is measured in turns.

The shader advances the position and the 2×2 derivative of the flow with respect to the start.
It plots log of the largest singular value divided by elapsed time, the finite-time Lyapunov
exponent. `--direction both` overlays forward stretching (`--colormap ice`) and backward
stretching (`--secondary ember`). Select `forward` or `backward` to isolate either field.

## Circular restricted three-body problem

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

## Checking results

The shaders use single precision. A numerically finite trajectory can still be inaccurate.
Compare a second render with half the time step before relying on fine structure, particularly
for long integrations and close encounters. Start with `--height 180 --ss 1` for field previews.
For density previews reduce the number of orbits first to preserve the warmup interval.

After a Release build, run `python tests/test_flows.py -v` from the repository root with Python 3
and Pillow. The video test uses ffmpeg and ffprobe when available. Run
`python tests/test_flows.py Recipes -v` to check just the CLI and JSON handling without a GPU.

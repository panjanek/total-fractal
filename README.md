# Total fractal
Generalized quadratic fractal explorer.

The 12 coefficients a1..a12 define the general 2-D quadratic map

```
x' = a1 + a2 x + a3 y + a4 x^2 + a5 xy + a6 y^2
y' = a7 + a8 x + a9 y + a10 x^2 + a11 xy + a12 y^2
```

(a4 = 1, a6 = -1, a11 = 2 is z^2 + c with c = (a1, a7): Julia sets in the escape panel, the Mandelbrot
set in the a1-a7 coefficients panel).

## Projects (`src/`)

| Project | What it is |
|---|---|
| `TotalFractal.Core` | Model, OpenGL pipeline (`Renderer`), shaders, offscreen context, batched GPU evaluator. |
| `TotalFractal` | WPF explorer (sliders, pan/zoom). Still supports `--screenshot` for single headless stills. |
| `TotalFractal.Cli` | `tfractal.exe`: parameter search, trajectory building, frame/video rendering. |

Build: `dotnet build src/TotalFractal.sln -c Release`. The CLI lands in
`src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe` (or use
`dotnet run --project src/TotalFractal.Cli -c Release -- <command> ...`).

## Making a video from the command line

```powershell
# 1. Search: sample the 12-D space, score every sample on the GPU (~1.5 ms each), keep IDs.
tfractal search --prior sprott,nearz2 --n 20000 --out runs/s1
#    -> runs/s1/candidates.csv (all samples, best first) and runs/s1/sheet.png (labelled thumbnails)

# 2. Path: pick keyframe IDs from the sheet (or --auto), build a smooth, paced, auto-framed trajectory.
tfractal path --candidates runs/s1/candidates.csv --keys sprott-1-648,nearz2-1-2921,sprott-1-1134 --loop --duration 60 --out runs/p1/path.json
#    -> path.json (per-frame coefficients + camera), path_strip.png (preview), path_dense.csv (diagnostics)

# 3. Frames: PNG sequence (resumable) and/or straight to video through ffmpeg.
tfractal frames --path runs/p1/path.json --width 1920 --height 1080 --ss 3 --video runs/p1/video_1080p.mp4
tfractal frames --path runs/p1/path.json --width 3840 --height 2160 --ss 3 --out runs/p1/frames_4k
```

`tfractal help` lists every command and option. Other commands: `render` (one still of any panel,
auto-framed by default), `score` (rate coefficient sets you found in the GUI and get a `--view` for
them), `bench` (render timings).

### How it works

- **Search priors.** The GUI slider range [-10, 10] is almost entirely dead (every pixel escapes at
  once). `sprott` (all coefficients in [-1.2, 1.2]) and `nearz2` (z^2 + c with perturbed coefficients)
  give roughly 8-12% interesting samples.
- **Scoring** runs on a small 160x90 escape-count image in each map's own auto-framed view and
  recognises two families: *julia* (a bounded set with a fractal boundary, by box-counting dimension)
  and *halo* (no bounded set but fractal slow-escape bands, e.g. island chains). Smooth blobs, empty
  views and salt-and-pepper "dust" (which shimmers in motion) score low. The score is a filter; pick
  final keyframes by eye from the sheet.
- **Paths.** A centripetal Catmull-Rom spline through the keyframes, where segments that cross dead
  regions get extra waypoints. Time follows visual change rather than parameter distance, since the
  image changes up to ~60x faster in some places. The camera auto-frames every sample and is smoothed
  over ~0.5 s (`--cam-smooth`). `--loop` closes the path for seamless loops.
- **Rendering** uses the GUI's own `Renderer` with in-shader supersampling (`--ss N` = N x N samples
  per pixel) and tiled dispatches, so heavy 4K frames stay under the Windows GPU watchdog.
- **Iteration limit.** Many maps have a long chaotic transient: orbits wander for hundreds or thousands
  of iterations before escaping. With a low limit those points are drawn as "inside", giving clouds
  of black dots; the true picture is a smooth slow-escape glow. Renders default to `--maxiter 5000`
  (scoring to 2000). A periodicity check stops orbits that have settled on a cycle, so solid black
  interiors stay cheap at any limit.

- **Dissolves.** Crossing a bifurcation can change the picture from one frame to the next: an
  attracting cycle vanishes and a black set becomes a glowing slow-escape blob, or the other way
  round. That is a real discontinuity, and no pacing smooths it. `frames` finds these jumps (frame
  steps several times larger than their neighbourhood, confirmed by bisecting between the two frames)
  and replaces each with a 0.5 s cross-dissolve between the states on either side (`--dissolve`,
  0 = off). A 30 s path typically has 3-8.

### Colour maps

`--colormap NAME` on `render`, `path` (stored in the path file) or `frames` (overrides it). All but
`classic` saturate towards one colour near the set, so they don't shimmer in motion.

| Name | Look |
|---|---|
| `magma` (default) | black, purple, salmon, cream |
| `inferno` | black, crimson, orange, yellow |
| `ice` | navy, blue, cyan, white |
| `ember` | black, copper, gold, cream |
| `neon` | midnight, violet, pink, cyan |
| `ink` | dark sepia set on paper |
| `viridis`, `gradient`, `monochrome`, `classic` | the GUI's original maps |

`--color-scale` (default 0.12) sets how quickly the colour ramp reaches its near-set end.

Measured on an Intel Arc 140T iGPU: a 30 s 1080p video at `--ss 3` renders in ~20 s; 4K at `--ss 3`
runs at ~85 ms per frame (PNG encoding on 8 threads).

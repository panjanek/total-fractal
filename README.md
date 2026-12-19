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
| `TotalFractal.Core` | Model, OpenGL pipeline (`Renderer`, `OrbitDensityRenderer`), shaders, offscreen context, batched GPU evaluator, attractor analysis. |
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

## Orbit view: strange-attractor videos

The second kind of video shows the orbits themselves: every frame is a point cloud of many random
starting points iterated through the map, and the coefficients drift slowly, so the attractor morphs.

```powershell
# 1. Search: random coefficient sets, one long orbit each on the CPU (300k sets in ~3 s), keep the chaotic ones.
tfractal search --mode attractor --n 300000 --dmin 1.2 --fmin 0.1 --out runs/a1
#    -> runs/a1/attractors.csv (id, score, lyap, dim, fill, robust, framing, a1..a12) and runs/a1/sheet.png

# 2. Path around one attractor (walk or seamless loop), or a tour of several joined by cross-dissolves.
tfractal path --mode walk --candidates runs/a1/attractors.csv --key att-1-161672 --duration 20 --colormap ember --out runs/w1/path.json
tfractal path --mode loop --candidates runs/a1/attractors.csv --key att-1-87739 --duration 10 --out runs/l1/path.json
tfractal path --mode tour --candidates runs/a1/attractors.csv --keys att-1-87739,att-1-55355,att-1-161672 --duration 24 --out runs/t1/path.json

# 3. Frames: same command as for escape paths (the path file says it is an orbit path).
tfractal frames --path runs/w1/path.json --width 1920 --height 1080 --video runs/w1/walk_1080p.mp4

# A single still, auto-framed:
tfractal render --panel orbits --coeffs a1,...,a12 --width 1920 --height 1080 --colormap ice --out still.png
```

- **Search.** Only ~2% of random coefficient sets in [-1.2, 1.2]^12 have a strange attractor: 73%
  escape and 25% settle on a point or cycle. Each sample is followed for one orbit, from which come its
  Lyapunov exponent (chaos), correlation dimension and frame fill. Score = dimension (capped at 1.9) +
  half the fill. Dimension 1.2-1.6 gives filament and scroll shapes; above ~1.65 the shapes are robust
  "sheets". `robust` is the share of random neighbours at distance 0.15 that are still good attractors
  (computed for the top 500); `--rank robust` sorts by it. Robust attractors allow longer walks and
  larger loops. Coefficient sets from the escape view are a poor source: their orbits are rarely chaotic.
- **Paths.** Attractors are islands in coefficient space: a straight line between two of them stays
  chaotic only ~15% of the way. So paths stay local and switch attractors with dissolves:
  - `walk`: a momentum random walk (`--step 0.005` coefficient units per frame). It turns away from
    escape, periodic windows and collapsed shapes: every step must keep at least half the start's fill
    (`--min-fill`) and Lyapunov exponent (`--min-lyap`, capped at 0.05). Weaker chaos breaks the cloud
    into clumps.
  - `loop`: the largest circle in a random 2-plane (best of `--planes 12`) that stays usable, times
    `--scale 0.9`. Seamless, but the motion is small (median safe radius ~0.04, best ~0.25).
  - `tour`: one walk per `--keys` attractor, joined by `--xfade 1` second cross-dissolves.
  - Every frame's camera comes from the 0.3-99.7 percentile box of a long orbit, and its exposure from
    a small render. Both are smoothed over `--cam-smooth 0.5` seconds.
- **Rendering** (GPU). `--ppp 64` points per output pixel: 600k random seeds at 720p, 5.3M at 4K. Each
  seed runs `--transient 60` steps unplotted, then `--plotted 100` positions are splatted bilinearly
  into a density. Seeds that land on an attracting cycle instead of the attractor are dropped
  (`--cycles show` keeps them as bright dots). The same random seeds are used every frame, so grain
  moves with the picture instead of boiling. Tone map:
  v = log(1 + d/k) / log(1 + q/k), where d is the density per mean point per pixel, k = `--knee 0.6`
  and q is the exposure (99.5th percentile, from the path). Then `--gamma`, then any colour map from
  the table above. `--exposure-scale` brightens (< 1) or darkens (> 1) a whole video.
- **Flashes.** `frames --dissolve 0.5` compares small density renders of consecutive frames and
  dissolves over any step more than 4x its local median (an orbit that escapes for a frame, or a
  periodic window that collapses the cloud). Frames that a single orbit calls periodic usually still
  render fine, because the many seeds show the long chaotic transient.
- **Speed** (Arc 140T, 64 points per pixel): 720p ~50 ms per frame (a 20 s video renders in ~40 s
  including encoding), 1080p ~110 ms, 4K ~560 ms (`tfractal bench`).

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

In the CLI, each kind of picture is a view mode (`src/TotalFractal.Cli/Modes/`): `escape` and `orbits`
today. A `ViewMode` says how it renders (`Gather` modes get supersampling, `Splat` modes a point
budget), which recipe look and render fields it takes, its default palette, how to auto-frame a set
of coefficients, its flash detection and diagnostics. Its `MotionFamily` lists the motion types and
bakes them. `ViewModes` is the registry that recipes, path files and commands look modes up in, so a
new mode is one class plus one line there.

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

`tfractal help` lists every command and option. For a final video made of several scenes, describe
each scene as a recipe instead (see [Recipes](#recipes-one-file-per-camera-take) below). Other commands: `render` (one still of any panel,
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
| `spectral` | blue, cyan, gold, red: no dark end (for orbits coloured by speed or stretch) |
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
- **Colour by an attribute** (`--color-by`, or `look.colorBy` in a recipe). By default the palette
  follows the brightness (`density`). With `speed`, `direction` or `stretch`, every plotted point also
  carries a value; the density still sets the brightness, and the colour is the palette at the mean
  value of the points in each pixel:
  - `speed`: step length |z' - z| (where the orbit crawls, where it races). Default palette `spectral`.
  - `stretch`: the one-step expansion log |J v| along a tangent carried through the map's Jacobian,
    which shows where the attractor folds and stretches. Default palette `spectral`.
  - `direction`: the step's direction, once round the palette (`classic`, the default, is a hue
    wheel; other palettes are mirrored). Pixels where steps point every way fade to grey.

  Speed and stretch are equalised: their values at 65 quantiles are measured on the CPU over 16
  states spread along the whole path (a third of a second), so each part of the palette covers an
  equal share of the points and colours stay put through the video. Split renders (`--start`/`--end`)
  get the same colours. Palettes that start at black (all but `spectral` and `classic`) use their
  brighter 70%, so no value makes the attractor vanish. Cost at 1080p (Arc 140T): 125 ms per frame
  plain; 170 (stretch), 200 (speed) and 255 ms (direction) coloured, from the extra atomic adds.
- **Flashes.** `frames --dissolve 0.5` compares small density renders of consecutive frames and
  dissolves over any step more than 4x its local median (an orbit that escapes for a frame, or a
  periodic window that collapses the cloud). Frames that a single orbit calls periodic usually still
  render fine, because the many seeds show the long chaotic transient.
- **Speed** (Arc 140T, 64 points per pixel): 720p ~50 ms per frame (a 20 s video renders in ~40 s
  including encoding), 1080p ~110 ms, 4K ~560 ms (`tfractal bench`).

## Recipes: one file per camera take

A recipe (`*.take.json`) holds everything that defines one take: mode, keyframes or motion, camera,
colours and timing. It holds only what you ask for, never per-frame data. Rendering quality lives in
profiles, so the same take renders the same picture at 720p preview and at 4K.

```powershell
tfractal recipe check examples/takes/walk-closeup.take.json   # validate, rate the keys, print the timeline
tfractal take examples/takes/walk-closeup.take.json            # bake if needed, render walk-closeup_preview.mp4
tfractal take examples/takes/walk-closeup.take.json --profile final
```

| File | Written by | Holds |
|---|---|---|
| `x.take.json` | you (or `path ... --save-recipe`) | what the take should be |
| `x.bake.json` (+ `x_strip.png`) | `tfractal bake` / `take` | every frame's coefficients, camera and exposure, plus the recipe hash and tool version |
| `profiles.json` (optional) | you | quality: `draft` 640, `preview` 1280, `final` 1920 and `4k` 3840 wide are built in |

- **Rebuilding.** `take` re-bakes only when something that shapes the bake changed (keys, motion,
  camera, timing, orbit sampling). It compares a hash of the resolved recipe, with every default
  filled in, so reformatting, spelling out defaults or changing the look (palette, exposure scale)
  never re-bakes. A key whose candidate file was regenerated with different coefficients does.
  `--frozen` renders the existing bake whatever the recipe says; `--rebake` forces a rebuild.
- **Units.** Times are in seconds and walk speeds in coefficient units per second. Views are centre +
  half-height in world units. Changing fps or the output size does not change the look.
- **Checks.** Unknown or misspelled fields, and fields that the chosen mode or motion does not use,
  are errors. `tfractal recipe schema --out DIR` writes a JSON schema; with `"$schema"` pointing at it,
  editors such as VS Code complete and check recipes as you type.
- The `path` commands are front ends for recipes: they build one in memory and bake it, and
  `--save-recipe` writes it out.

A minimal recipe:

```json
{
  "mode": "orbits",
  "duration": 20,
  "motion": { "type": "walk", "start": "runs/a1/attractors.csv#att-1-161672" },
  "look": { "palette": "ember" }
}
```

### Recipe reference

Top level: `mode` (`escape` | `orbits`), `duration` (s, 30), `fps` (30), `aspect` (`"16:9"`), `seed`
(motion seed), `motion`, `camera`, `look`, `render`, `post`, and optional `name`, `description`, `$schema`.

**Keys** (in `motion.keys` or `motion.start`) are one of:
- `"file.csv#id"`: a candidate from `search` (escape) or `search --mode attractor` (orbits), relative to the recipe;
- a bare id, with `motion.candidates` naming the file(s);
- a preset (`"z2"`) or 12 comma-separated numbers;
- an object `{ "id", "ref" or "coeffs", "set", "t", "hold", "ease", "view" }`:
  - `t` pins the time and `view` adds a camera key;
  - `set` overrides single coefficients, e.g. `{ "a1": -0.75, "a7": 0.1 }`, on top of `ref`/`coeffs`, or on
    `motion.base` when the key has neither (with `"base": "z2"`, a1 and a7 are the real and imaginary
    parts of c in z^2 + c);
  - `hold` (keyframes) stays on the key for that many seconds, and `ease` (keyframes) is `in` (slow
    arrival), `out` (slow departure), `inout` or `none`.

**Motions:**

| Mode | `type` | Fields (defaults) |
|---|---|---|
| escape | `keyframes` | `keys` (>= 2), `closed` (false), `spline` {`type`: `catmull-rom` / `linear`, `alpha` 0.5}, `pace` 0.75, `dead` 0.2, `repairPasses` 6, `scoreMaxIter` 2000, `ease` (default for keys: none), `easeTime` 1 s, `dims`, `base` |
| escape | `curve` | `shape`, `base` (z2), `dims` (a1, a7), `pace`, `scoreMaxIter` |
| escape | `static` | `start`, `scoreMaxIter` |
| orbits | `walk` | `start`, `speed` 0.15/s (number or curve), `jitter` 0.08, `minFill` / `minLyapunov` (auto from the start), `dims` |
| orbits | `loop` | `start`, `planes` 12, `scale` 0.9, `minFill`, `minLyapunov`, `dims` (>= 2) |
| orbits | `tour` | `keys` (>= 2), `speed` (number or curve), `jitter`, `xfade` 1 s, `minFill`, `minLyapunov`, `dims` |
| orbits | `curve` | `shape`, `base` (required), `dims` (a1, a7), `minFill`, `minLyapunov` |
| orbits | `static` | `start` |

- **`dims`** (e.g. `["a1", "a7"]`): only these coefficients move. Walk, loop and tour directions stay
  in them, and so do the keyframe waypoints that repair adds (the keys themselves are where you put them).
- **`curve`** traces a `shape` in two coefficients (`dims`) over fixed `base` coefficients, once per
  take (`turns` times; whole turns loop seamlessly). The shape fields are:
  - `type`: `cardioid` (default) or `circle`;
  - `scale` (cardioid, 0.98): the edge of the Mandelbrot set's main cardioid, times `scale`. With the
    default base z2 and dims a1/a7, every frame is a connected Julia set close to the edge;
  - `center` (circle; default: the base's values) and `radius` (circle, required);
  - `turns` (1) and `start` (degrees; 0 is the cardioid's cusp at c = 1/4);
  - `samples` (escape, 48 per turn): points the paced spline passes through.

  Orbit curves are computed exactly every frame, at a constant angular speed.

Pinned times: in `keyframes`, a key's `t` is when it is reached, and pacing by visual change
distributes the time between pinned keys. The first key is at 0 and the last at the end (minus its
hold), unless the spline is closed. In a `tour`, `t` is when that attractor's segment starts. Frame f
shows time f / fps.

Holds and eases (keyframes): between pinned keys the path runs at one cruise speed. An eased key
slows down to it (or speeds up from it) over `easeTime` seconds, along a smoothstep. The stretches
next to an eased key get the time that slowing down costs, so the speed through the other keys does
not change. A key with a `hold` eases in and out unless its `ease` says otherwise. A camera view on
a key is held through the key's hold.

**Animated numbers.** Where the reference says "number or curve", a field takes a plain number or
`{ "keys": [[t, value], ...], "ease": "smooth" }`:
- `t` is in seconds. Before the first key the value is the first key's, and after the last it is the last key's.
- `ease`: `smooth` (default) eases in and out at every key; `linear`; `spline` is a monotone cubic
  through the keys (no stop at keys, no overshoot); `step` jumps.

Animated fields:
- `motion.speed` (walk, tour; 0 = stand still);
- `camera.zoom`;
- `look.colorScale`, `look.gamma`, `look.knee` and `look.exposureScale`;
- `render.maxIter`.

`look.palette` takes keys too: `{ "keys": [[2, "magma"], [6, "ice"]] }` cross-fades between
consecutive keys with different maps.

**Camera:**
- `type`: `auto` (default), `keys` or `fixed`.
- `smooth` (0.5 s): smoothing of the auto camera.
- `zoom` (1; number or curve): makes the auto camera closer (> 1) or wider (< 1).
- `keys`: `[{ "t": 2, "view": ... }]`, for type `keys`.
- `view`: the single view, for type `fixed`.
- `interp`: `smooth` (eased; stops at each key), `linear`, or `zoom`. `zoom` uses the van Wijk-Nuij
  pan-and-zoom path between explicit views, which zooms out on long pans so the apparent speed stays even.

A view is one of:
- `"auto"`: follow the auto camera;
- `[cx, cy, halfHeight]` or `{ "cx", "cy", "hh" }`;
- `{ "rect": [x0, y0, x1, y1], "fit": "contain" | "cover" }`: `contain` shows the whole rectangle, `cover` fills the frame with it.

Between an `auto` key and an explicit one, the camera blends from following to the fixed view. With
camera type `auto`, motion keys that have a view become camera keys, and the keys without one follow
the auto camera. In the orbit view, exposure is measured in the final camera, so close-ups are not
too dark.

**Look** (render-time; never re-bakes; numbers or curves):
- `palette`: magma for escape; ice for orbits (spectral with `colorBy` speed or stretch, classic with
  direction); or keys, for cross-fades;
- escape: `colorScale` (0.12);
- orbits: `gamma` (1), `knee` (0.6), `exposureScale` (1), and `colorBy` (`density`; or `speed`,
  `direction`, `stretch`: see [Colour by an attribute](#orbit-view-strange-attractor-videos); not
  animated).

`tfractal take` applies animated looks and fades. `frames --path x.bake.json` renders a bake with
the look at t = 0.

**Render:**
- escape: `maxIter` (5000; number or curve);
- orbits: `transient` (60), `plotted` (100), `rngSeed` (12345), `cycles` (`hide`).

**Post:**
- `dissolve` (0.5 s): cross-dissolves over flashes;
- `fadeIn` and `fadeOut` (0 s): fade from and to black.

**Profiles** (`profiles.json` next to the recipe, or `--profiles`): `{ "name": { "width", "height",
"ss", "ppp", "codec", "crf", "every" } }`. Height defaults to width / aspect. A profile with a
built-in's name changes only the fields it gives.

`examples/takes/` has eight recipes with their coefficients inline:
- `julia-pinned`: escape keyframes with a pinned, framed key;
- `julia-holds`: c-plane keys given by `set` on z2, waypoints kept in a1/a7, holds with eased stops, fades;
- `julia-cardioid`: a curve motion around the main cardioid, with a palette cross-fade, an animated colour scale and fades;
- `walk-closeup`: a walk with camera keys;
- `walk-speed`: a walk that starts and ends at rest (speed curve), with a palette cross-fade and an exposure curve;
- `walk-colorby`: a walk coloured by speed, with a palette cross-fade;
- `static-pan-zoom`: one attractor, zoom path;
- `tour-pinned`: a tour with pinned segments.

An orbit curve, for example a small circle in a1/a7 around an attractor:

```json
"motion": { "type": "curve", "base": "runs/a1/attractors.csv#att-1-161672", "dims": ["a1", "a7"],
            "shape": { "type": "circle", "radius": 0.04 } }
```

`recipe check` rates 24 points along the shape: the escape score, or how many are strange attractors.


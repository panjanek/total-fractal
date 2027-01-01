# Total Fractal

Total Fractal renders **discrete maps and continuous dynamical systems** as still images, animations and films.
The Windows command-line tool `tfractal` iterates polynomial maps, traces billiard collisions,
integrates fields of initial conditions and records crossings and extrema of gravitational orbits.

[Quick start](#quick-start) · [Billiards](#billiards) · [Flows](#continuous-systems) · [Poincaré sections](#gravitational-poincaré-sections) · [Polynomial maps](#polynomial-maps) · [Take recipes](#recipes-one-file-per-camera-take) · [Reels](#reels-takes-cut-to-music) · [Shorts and thumbnails](#shorts-and-thumbnails)

**Film projects** · [Order From Chaos](studies/SectionFilm/README.md) · [Billiards in Motion](studies/BilliardFilm/README.md) · [Three Flights](studies/BilliardShort/README.md) · [Order in Chaos](studies/SectionShort/README.md) · [Orbiting Black Holes](examples/short/black-holes/README.md)

## Videos

Three films made with this code, on YouTube in 4K at 60 fps:

| Video | Length | What it shows | Made from |
|---|---|---|---|
| [Journey Through Strange Attractors: Orbits, Cubic Maps and Lyapunov Maps](https://www.youtube.com/watch?v=ZHcidkyQwug) | 3:35 | Quadratic and cubic maps of the plane: attractors, Lyapunov maps, parameter planes and basins | [Vortex reel](examples/reels/vortex.reel.json) |
| [Order in Chaos \| The Three-Body Problem](https://www.youtube.com/watch?v=Bsx2LLjKyFY) | 5:40 | 22 flights through Poincaré sections of a particle moving near two, three or four massive bodies | [Order From Chaos](studies/SectionFilm/README.md) |
| [The Hidden Geometry of Chaos](https://www.youtube.com/watch?v=U-COw3u1a10) | 2:44 | Chaos in the Bunimovich stadium, then 12 studies of billiard tables with changing walls and obstacles | [Billiards in Motion](studies/BilliardFilm/README.md) |

## Gallery

The first three tables and the folded ones link to CLI recipes. The film frames come from separate renderers.

| Polynomial maps | Continuous flows | Gravitational sections |
|:---:|:---:|:---:|
| ![Pink and blue swirls around a cubic halo](examples/images/e05-cubic-swirl-neon.jpg)<br>[Cubic escape](examples/takes-v2/e05-cubic-swirl-neon.take.json) | ![Forward and backward stretching in two moving vortices](examples/images/double-gyre.jpg)<br>[Double gyre](examples/flows/double-gyre.flow.json) | ![Two wings of normalised velocity at crossings of an x plane](examples/images/swallowtail.jpg)<br>[Swallowtail](examples/sections/03-swallowtail.section.json) |
| ![Blue filaments traced by a quadratic map](examples/images/o01-walk-ice.jpg)<br>[Quadratic attractor](examples/takes-v2/o01-walk-ice.take.json) | ![Folded curves of position and velocity sampled once per drive cycle](examples/images/duffing.jpg)<br>[Duffing section](examples/flows/duffing.flow.json) | ![Nested loops of three consecutive return intervals](examples/images/glass-orrery.jpg)<br>[Glass Orrery](examples/sections/extended/42-glass-orrery.section.json) |
| ![The two critical orbits of a cubic map in the complex B plane](examples/images/s03-cubic-split-ink.jpg)<br>[Cubic parameter plane](examples/takes-v2/s03-cubic-split-ink.take.json) | ![Curved bands of deflection and delay after a binary flyby](examples/images/scattering.jpg)<br>[Gravitational scattering](examples/flows/scattering.flow.json) | ![A flight between sheets of points at speed minima](examples/images/silk-curtain.jpg)<br>[Silk Curtain](studies/SectionFilm/recipes/11-silk-curtain.section.json) |
| ![Three regions leading to different attractors](examples/images/b01-basins-three-way.jpg)<br>[Basins of attraction](examples/takes-v2/b01-basins-three-way.take.json) | ![Two absorbing discs and an exit basin in the initial position plane](examples/images/three-body.jpg)<br>[Restricted three-body problem](examples/flows/three-body.flow.json) | ![Four clusters of closest approaches to the barycentre](examples/images/rose-window.jpg)<br>[Rose Window](examples/sections/extended/40-rose-window.section.json) |

| Black holes, one colour each | Black holes as shadows on the sky | Breaking chain of atoms |
|:---:|:---:|:---:|
| ![Five coloured shadows with repeated crescents on a stretched, spotted sky](examples/images/black-holes.jpg)<br>[Orbit around five holes](examples/flows/black-holes.flow.json) | ![Black shadows of four holes, one wrapped around the others, on a violet sky](examples/images/black-holes-tetrahedron.jpg)<br>[Tetrahedron](examples/flows/black-holes-tetrahedron.flow.json) | ![Rounded cells in purple, orange and cream that crowd together towards the slow side](examples/images/chain.jpg)<br>[Which bond breaks first](examples/flows/chain.flow.json) |
| ![Six blue shadows in a ring around a bright patch of sky](examples/images/black-holes-dive.jpg)<br>[Dive into a ring of six](examples/flows/black-holes-dive.flow.json) | ![Two merging black shadows inside a ring of repeated sky](examples/images/black-holes-pair.jpg)<br>[Merging pair](examples/flows/black-holes-pair.flow.json) | ![Bright web of ridges on dark blue](examples/images/chain-stretch.jpg)<br>[How far the chain stretches](examples/flows/chain-stretch.flow.json) |

| Billiard escape map | Billiard return surface | Billiard phase portrait |
|:---:|:---:|:---:|
| ![Interlaced bands near a four-hit orbit](examples/images/billiard-four-corners.jpg)<br>[Four Corners](examples/billiards/four-corners.billiard.json) | ![Translucent folds around the centre of a lantern](examples/images/billiard-lantern.jpg)<br>[Lantern](examples/billiards/lantern.billiard.json) | ![Four islands of nested curves](examples/images/billiard-archipelago.jpg)<br>[Archipelago](examples/billiards/archipelago.billiard.json) |

**Billiards in Motion** · [Render these six frames](studies/BilliardFilm/README.md#gallery-frames) · [Film recipe](studies/BilliardFilm/recipes/cut.json)

| Stadium | Square with a moving disk | Tilted rounded obstacle |
|:---:|:---:|:---:|
| ![Close view of translucent turquoise petals with orange ridges](examples/images/film-orchid.jpg)<br>Orchid | ![Blue sheets spiralling into a luminous centre](examples/images/film-square-nautilus.jpg)<br>Square Nautilus | ![Teal folds meeting in an orange star](examples/images/film-turning-star.jpg)<br>Turning Star |

| Tangential velocity after six bounces | Crossings of the centre line | Square rounding into a circle |
|:---:|:---:|:---:|
| ![Orange and violet bands winding around a central diamond](examples/images/film-undertow.jpg)<br>Undertow | ![Nested turquoise islands around a rectangular core](examples/images/film-citadel-return.jpg)<br>Citadel | ![Cyan arcs wrapping a nearly spherical violet shell](examples/images/film-glass-marble-end.jpg)<br>Glass Marble |

**Orbiting Black Holes** · [A 45-second vertical short](examples/short/black-holes/README.md) · Frames at 0:10, 0:22, 0:28, 0:34 and 0:38

![Five upright frames, from three glowing black holes among stars to flat coloured shadows with finely repeated edges](examples/images/black-hole-short.jpg)

<details>
<summary>Three more flow plots</summary>

| Launch velocities | Bifurcation diagram | Stability map |
|:---:|:---:|:---:|
| ![Orange and blue regions of launches that hit one of two bodies, on a violet field of escapes](examples/images/launch.jpg)<br>[Restricted three-body launch plane](examples/flows/launch.flow.json) | ![Blue bands of chaotic positions with gaps where a few bright lines split in two](examples/images/duffing-bifurcation.jpg)<br>[Duffing bifurcation](examples/flows/duffing-bifurcation.flow.json) | ![Orange chaotic wedges and pale stable edges on black](examples/images/duffing-stability.jpg)<br>[Duffing stability](examples/flows/duffing-stability.flow.json) |

</details>

<details>
<summary>Four more polynomial views</summary>

| Escape and parameter planes | Orbit and stability plots |
|:---:|:---:|
| ![Blue rings around a slow-escape set](examples/images/e01-halo-rings-ice.jpg)<br>[Slow escape](examples/takes-v2/e01-halo-rings-ice.take.json) | ![A fading attractor coloured by direction](examples/images/g01-ghost-walk-direction.jpg)<br>[Ghost orbits](examples/takes-v2/g01-ghost-walk-direction.take.json) |
| ![Two copies of the cubic Multibrot set](examples/images/d04-split-inferno-twins.jpg)<br>[Split Multibrot set](examples/drops/d04-split-inferno-twins.take.json) | ![A stable flame in the a2 and a9 plane](examples/images/l01-lyapunov-flame-zoom.jpg)<br>[Lyapunov plane](examples/takes-v2/l01-lyapunov-flame-zoom.take.json) |

</details>

The polynomial stills come from the [Vortex reel](#reels-takes-cut-to-music). The flow images are
1280 × 720 and use frame 0, except for the orbit (`--frame 47`), tetrahedron (`80`), dive (`90`), merging
pair (`100`), breaking chain (`116`) and its stretch (`60`).
For the sections use `--frame 55` for Swallowtail, `348` for Glass Orrery,
`202` for Silk Curtain and `616` for Rose Window. Frame numbers start at zero. Silk Curtain uses the
camera and launch-height sweep from [Order From Chaos](studies/SectionFilm/README.md).
Four Corners, Lantern and Archipelago are posters from the recipes retimed with `--duration 8`.

## Quick start

Build the CLI from the repository root in PowerShell with the .NET 8 SDK on Windows.
The second line adds the executable to the current session's search path.

```powershell
dotnet build src/TotalFractal.Cli -c Release
$env:Path = "$(Resolve-Path .\src\TotalFractal.Cli\bin\Release\net8.0-windows);$env:Path"
tfractal help
```

| To render | Start with | Requirements |
|---|---|---|
| A quadratic or cubic map | `render` for one image, `take` for a `.take.json` animation | OpenGL 4.5 |
| Stretching, contact, scattering, black-hole, atom-chain or Duffing plots | `flow` with a system name or `.flow.json` | OpenGL 4.5 |
| Crossings, extrema, return maps or flights through point clouds | `section` with options or `.section.json` | CPU, double precision |
| Billiard maps, return surfaces and phase portraits | `billiard` with a `.billiard.json` | CPU, double precision |

Try any of these examples. The first two use only the CPU.

```powershell
tfractal billiard examples/billiards/lantern.billiard.json --frame 414 --out runs/lantern.png
tfractal section examples/sections/03-swallowtail.section.json --frame 55 --out runs/swallowtail.png
tfractal flow examples/flows/scattering.flow.json --width 1280 --height 720 --out runs/flyby.png
tfractal render --panel slice --coeffs z2 --view=-0.6,0,1.25 --width 1280 --height 720 --ss 2 --out runs/mandelbrot.png
```

For MP4 output, install FFmpeg on PATH or pass `--ffmpeg` with its path. Use `--check` to validate
a billiard, flow or section recipe without rendering or creating an OpenGL context.

```powershell
tfractal flow examples/flows/duffing.flow.json --check
tfractal flow examples/flows/duffing.flow.json --video runs/duffing.mp4
tfractal section examples/sections/42-glass-orrery.section.json --video runs/loops.mp4 --poster runs/loops.png
```

## Billiards

The [billiard guide](examples/billiards/README.md) covers thirteen animated studies on stadiums
and rectangular tables, with circular and elliptical obstacles. Each flight ends at the next
analytically computed collision. There are three ways to turn collisions into an image.

| Plot | What a sample represents |
|---|---|
| `map` | A pixel launches a particle. Colour encodes the outcome after a fixed time or collision count, or escape through an opening. |
| `surface` | A point combines successive collision measurements. Rotate the cloud or fly inside it. |
| `portrait` | A long orbit deposits points at each selected boundary hit. Regular orbits can trace nested curves inside chaotic regions. |

```powershell
tfractal billiard examples/billiards/pinwheel.billiard.json --check
tfractal billiard examples/billiards/square-nautilus.billiard.json --duration 8 --video runs/dive.mp4 --poster runs/dive.png
tfractal billiard examples/billiards/archipelago.billiard.json --frame 267 --out runs/islands.png
```

### From bounces to a film

The [Three Flights opening](studies/BilliardIntro/README.md) traces one orbit. Three consecutive
distances between bounces give one point in a cube. At each bounce a new distance replaces the
oldest. The [CLI surface](studies/BilliardFilm/recipes/stretch.billiard.json) samples the same
three quantities from independent launches as the stadium stretches.

[Billiards in Motion](studies/BilliardFilm/README.md) uses the CLI collision engine and adds
rounded rectangles, a tilted obstacle and a disk that changes position between frames. Each
trajectory sees a fixed table. The small inset traces an independent ball.
The [rounded-table experiments](scratch/Billiards/README.md) include eleven original
recipes, orbit diagnostics and a comparison of three disk sizes.

## Continuous systems

### GPU flows

`tfractal flow` uses fourth-order Runge–Kutta integration, or a symplectic method of the same order for
the atom chain. A **field** assigns a trajectory to each
subpixel. A **density plot** accumulates samples from many trajectories. Each output frame has its
own simulation settings, so you can preview any point in a sweep with `--frame`.

| System | What the image measures |
|---|---|
| [Double gyre](examples/flows/README.md#double-gyre) | How fast nearby starting points separate, forward and backward in time |
| [Circular restricted three-body problem](examples/flows/README.md#circular-restricted-three-body-problem) | Which absorbing disc a tracer reaches first, or whether it exits the region |
| [Gravitational scattering](examples/flows/README.md#gravitational-scattering) | Deflection and flight time relative to a straight flyby |
| [Black holes](examples/flows/README.md#black-holes) | Which black hole each line of sight falls into, or how the sky behind is bent |
| [Breaking chain](examples/flows/README.md#breaking-chain) | Which bond of a pulled row of atoms breaks first, or how far the row stretches |
| [Driven Duffing oscillator](examples/flows/README.md#driven-duffing-oscillator) | A stroboscopic section, a bifurcation diagram or a stability map |

```powershell
tfractal flow double-gyre --phase .12 --out runs/gyre.png
tfractal flow three-body --axes vx,vy --mu .35 --view 0,0,1.42 --out runs/launch.png
tfractal flow scattering --plot delay --out runs/delay.png
tfractal flow black-holes --out runs/holes.png
tfractal flow chain --out runs/chain.png
tfractal flow examples/flows/three-body.flow.json --frame 60 --out runs/preview.png
tfractal flow examples/flows/three-body.flow.json --out runs/frames --video runs/binary.mp4
```

See the [flow guide](examples/flows/README.md) for all fourteen recipes and the meaning of each axis.
Run `tfractal flow --help` for command-line options.

### Gravitational Poincaré sections

For a contact map, each pixel represents a different launch. For a section, each **dot** records an
event along an orbit. For example, plot the two velocity components whenever the tracer crosses
x = 0, or plot three successive intervals between speed minima. A 3D plot can show three measured
quantities even when the orbit itself is planar.

`tfractal section` follows a massless tracer in the rotating frame of two, three or four massive bodies.
The adaptive CPU solver checks clearance and the Jacobi constant. It discards a trajectory if a safety
check fails. The [section guide](examples/sections/README.md) explains the event rules and how these
checks affect the sampled population.

```powershell
tfractal section --event x --axes dx,dy --out runs/velocity.png
tfractal section examples/sections/extended/42-glass-orrery.section.json --frame 348 --cache runs/section-cache --out runs/orrery.png
tfractal section studies/SectionFilm/recipes/11-silk-curtain.section.json --frame 202 --cache runs/movie1/cache --out runs/silk.png
```

Use [density blending](examples/sections/density/README.md) to show overlapping points,
[physical sweeps](examples/sections/evolution/README.md) to change the dynamics, and
[perspective flights](examples/sections/flights/README.md) to move the camera. Run
`tfractal section --help` for options.

### From orbits to a film

[The Gate](studies/SectionIntro/README.md) shows a tracer crossing a grid and leaving a dot on each pass.
[Order From Chaos](studies/SectionFilm/README.md) follows that opening with 22 flights, live parameter
values, dissolves and a timed soundtrack. Its Python scripts assemble section clips at 1080p30 or
native 4K60. The [reel command](#reels-takes-cut-to-music) works with polynomial take recipes.

## Examples (`examples/`)

| Folder | What it holds |
|---|---|
| [`billiards/`](examples/billiards/README.md) | thirteen CPU recipes for maps, collision surfaces and phase portraits |
| [`flows/`](examples/flows/README.md) | fourteen continuous-system recipes for `tfractal flow`, including eleven animations |
| [`sections/`](examples/sections/README.md) | 48 original views, 48 physical sweeps, three density studies, 26 [extended films](examples/sections/extended/README.md) and 18 perspective flights |
| [`takes/`](examples/takes) | 40 short recipes, one or two features each ([list](#recipes-one-file-per-camera-take)), with `profiles.json` and the JSON schemas that `tfractal recipe schema` writes |
| [`takes-v2/`](examples/takes-v2) | the 28-take showcase that the reel is cut from |
| [`drops/`](examples/drops) | 15 five-second fast zooms for drops and culminations |
| [`reels/`](examples/reels) | `vortex.reel.json` (the showcase cut to music), its profiles (`draft720`, `fhd30`, `4k60`) and a reel-only take variant ([Reels](#reels-takes-cut-to-music)) |
| [`short/`](examples/short/README.md) | 9:16 shorts cut from a reel’s clips in Python, and the [black-hole short](examples/short/black-holes/README.md) with its own shader |
| [`thumbnail/`](examples/thumbnail/README.md) | Video thumbnails and covers rendered from a reel’s bakes in Python |
| [`common/`](examples/common) | Shared title drawing for shorts and thumbnails |
| [`images/`](examples/images) | Stills in the [gallery](#gallery) and the guides |

The [flow experiments](scratch/Flows/README.md) cover [systems outside the CLI](scratch/Flows/STUDIES.md),
including Rössler, ABC flow and coupled oscillators. The [gravity prototype](scratch/Sections/README.md)
exposes raw crossing records, orbit diagnostics and the original energy sweeps. The
[inventions lab](scratch/Inventions/README.md) runs any picture-plane shader and lists which new systems, from atoms
and games to zeta zeros, gave good pictures. Black holes and the breaking chain started there.

Keep generated frames and caches under `runs/`, which Git ignores. The polynomial take and reel
commands can also write beside their input files. Check the output path before rendering. The
shorts and thumbnail scripts need Python 3, NumPy and Pillow.

## Projects (`src/`)

| Project | What it is |
|---|---|
| `TotalFractal.Core` | Model, OpenGL pipeline (`Renderer`, `OrbitDensityRenderer`, `PlaneRenderer`, `BasinsRenderer`), shaders, offscreen context, batched GPU evaluator, attractor analysis, coefficient planes, basin census. |
| `TotalFractal` | Legacy WPF explorer for quadratic maps, with sliders, pan, zoom and `--screenshot`. Active development focuses on the CLI. |
| `TotalFractal.Cli` | `tfractal.exe` for map searches, paths, takes, reels, GPU flows, CPU sections and billiards. |

In the CLI, each polynomial picture is a view mode (`src/TotalFractal.Cli/Modes/`): `escape`, `orbits`,
`ghost`, `slice`, `lyapunov` and `basins`. A `ViewMode` says how it renders (`Gather` modes get supersampling, `Splat` modes a point
budget), which recipe look and render fields it takes, its default palette, how to auto-frame a set
of coefficients, its flash detection and diagnostics. Its `MotionFamily` lists the motion types and
bakes them. `ViewModes` is the registry that recipes, path files and commands look modes up in, so a
new mode is one class plus one line there.

GPU flows have their own recipe and frame planner in [Flows](src/TotalFractal.Cli/Flows).
Core's `FlowFieldRenderer` integrates one trajectory per subpixel. `DuffingSectionRenderer` accumulates
stroboscopic samples and uses the existing orbit density colour pass. Both reuse the CLI frame writers.

Gravitational sections live in [Sections](src/TotalFractal.Cli/Sections). `SectionRecorder` records
events, `SectionSweep` combines nearby physical samples, and `SectionPlot` projects them into a
density image. All four rendering workflows share [frame output](src/TotalFractal.Cli/Output).
The [introduction](studies/SectionIntro) is a separate executable that shares the gravity model.

[Billiards](src/TotalFractal.Cli/Billiards) has a separate collision engine, recipe planner,
camera and density renderer. It runs without a GL context.

Build the CLI alone as in the [quick start](#quick-start), or build the solution including the WPF
explorer with `dotnet build src/TotalFractal.sln -c Release`. The Python test suites require Pillow.
After a Release build, run `python tests/test_sections.py -v`, `python tests/test_flows.py -v`
and `python tests/test_billiards.py -v`. Run the numerical collision checks with
`dotnet run --project tests/BilliardPhysics -c Release`.
The full flow suite uses the GPU. Use `python tests/test_flows.py Recipes -v` for its recipe tests alone.
Run `python tests/check_section_film.py` with NumPy, Pillow and Matplotlib to compare camera
and parameter timing at 30 and 60 fps across the 22 section shots. It generates recipes
without rendering video.

## Polynomial maps

The 12 coefficients a1..a12 define the general 2-D quadratic map

```
x' = a1 + a2 x + a3 y + a4 x^2 + a5 xy + a6 y^2
y' = a7 + a8 x + a9 y + a10 x^2 + a11 xy + a12 y^2
```

(a4 = 1, a6 = -1, a11 = 2 is z^2 + c with c = (a1, a7): Julia sets in the escape panel, the Mandelbrot
set in the a1-a7 coefficients panel).

Cubic maps have 20 coefficients: a1..a12 as above, plus

```
x' += a13 x^3 + a14 x^2 y + a15 x y^2 + a16 y^3
y' += a17 x^3 + a18 x^2 y + a19 x y^2 + a20 y^3
```

(a13 = 1, a15 = -3, a18 = 3, a20 = -1 is z^3 + c, the preset `z3`.)

The number of coefficients names the map's family (12 quadratic, 20 cubic). Wherever the CLI takes
coefficients (`--coeffs`, key files, recipe keys, path files, CSV files), it accepts either family, one
family per take or path:
- A recipe's `"family": "cubic"` (or `path --family cubic`) lifts quadratic keys and presets to cubic maps
  with zero cubic terms, so a take can start on a quadratic attractor and grow cubic terms
  (`examples/takes/cubic-lift.take.json`). Without it the keys must all be of one family, which is then the
  take's family. Path files record `"family"` (absent = quadratic).
- `search --family cubic` and `search --mode attractor --family cubic` sample cubic maps (see their
  sections). The GUI is quadratic.

**Map families in the code.** `MapFamily` (Core) is the family: its coefficient count and degree, and the
step and Jacobian on the CPU. `Shaders/map.glsl` is the same step and Jacobian on the GPU, in the same
term order. The shader loader defines `MAP_N` and `MAP_DEGREE` in front of it, and `FamilyPrograms`
builds each shader once per family it is used with. A quadratic program does the same arithmetic, in the
same order, as before families existed. Smooth escape counts divide by log(degree). For cubic maps that is the local
degree at the escape (log |f(z)| / log |z|, between 1.5 and 3), so a cubic map with small cubic terms (a lifted
quadratic key, the start of a degree morph) shades exactly like the quadratic map, with no seams. Slice and Lyapunov
views of cubic maps start from critical points found by Newton's method (see [Parameter planes](#parameter-planes-slice-and-lyapunov-videos)).

## Making a video from the command line

This workflow searches for polynomial maps and builds a path through their coefficients. For continuous
systems, use the [flow and section commands](#continuous-systems) above.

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

For a polynomial video with several scenes, describe each scene as a [take](#recipes-one-file-per-camera-take)
and cut the takes to music with a [reel](#reels-takes-cut-to-music). Use `render` for a single panel,
`score` to rate coefficient sets and suggest a view, or `bench` to measure rendering times.
Run `tfractal help` for the command list.

### How it works

- **Search priors.** The GUI slider range [-10, 10] is almost entirely dead (every pixel escapes at
  once). `sprott` (all coefficients in [-1.2, 1.2]) and `nearz2` (z^2 + c with perturbed coefficients)
  give roughly 8-12% interesting samples. Cubic priors (`--family cubic` defaults to all three; about
  11% score above 0.3):
  - `nearz3` is z^3 + c perturbed: dendritic, three-armed sets;
  - `sprott3` is a1..a12 in [-1.2, 1.2] with cubic terms in [-0.6, 0.6];
  - `odd3` has only linear and cubic terms (f(-z) = -f(z)), giving point-symmetric sets.

  The scorer needs no retuning for cubic maps, with one exception. Cubic Julia sets score lower than
  quadratic ones (0.3-0.4), while Cantor dust outside the set can score 0.9 as halo. A keyframe take
  through cubic Julia sets should set `dead` to 0.1, or the waypoint repair chases the dust
  (`examples/takes/cubic-julia.take.json`).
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

The `orbits` view iterates many random starting points through a polynomial map and draws their
positions as a point cloud. As the coefficients drift, the attractor changes shape.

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
- **Cubic attractors** (`--family cubic`, `--prior`):

  | Prior | Samples | Chaotic | Notes |
  |---|---|---|---|
  | `sprott3` (default) | a1..a12 in ±range, cubic terms in ±`--cubic-range` (range/2) | ~1.6% | 77% escape |
  | `odd3` | linear and cubic terms only | ~0.7% | point-symmetric; 71% settle on points or cycles, good for basins |
  | `lift` | each of the top `--library-top` (500) attractors of a quadratic `--library attractors.csv`, plus cubic terms in ±0.2 | ~34% | cubic variants of known attractors |

  Ids are `<prior>-<seed>-<n>` (`att-...` for the quadratic `sprott`).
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

## Ghosts: dying attractors

Push an attractor's map a little along one coefficient and, at some point (a boundary crisis), the
attractor stops existing: every orbit now escapes. Just past that point the orbits still linger
where the attractor was, often for hundreds of steps, before they find the way out. The `ghost`
mode draws that lingering: the attractor's skeleton, fainter where orbits leave early, plus the
trails along which they escape.

- **The push.** Each frame's map is moved along a direction (`along`: a signed coefficient, e.g.
  `-a1`) until the median escape time of starting points spread over the living attractor is
  `escape` steps (300). Higher is closer to the crisis and looks more like the attractor; lower is
  further past it, fainter, with more escape trails. `auto` picks whichever of +-a1, +-a7 reaches a
  crisis soonest (preferring directions where at least 75% of the starting points escape). A fixed
  `push` (in coefficient units) replaces the search. For cubic maps the median counts only the
  starting points that stay bounded before the push (the attractor's basin). Cubic basins are thin,
  and the points outside them escape in a few steps at any push, so without this the search stopped at
  a push of 0 (`examples/takes/cubic-ghost-dying.take.json`).
- **What is drawn.** Seeds start uniformly over the living attractor's frame (x 1.5). Each orbit is run
  to its escape (|z|^2 > 1e4, at most `maxIter` 3000 steps); orbits that leave before `minEscape` (20)
  are dropped, and the rest are run again and every position until the escape is splatted. Orbits
  still bounded at `maxIter` are drawn too, unless they sit on a cycle (period up to 256), so a map
  that has not reached its crisis yet shows its attractor. Brightness is normalised by the points
  drawn, and the exposure is measured per frame and smoothed.
- **Colour:** `colorBy` `density` (ice) or `direction` (classic: hue = direction of motion, as in the
  orbit view). Colouring by escape time or remaining life was tried and dropped: every pixel is
  crossed by orbits of all ages, so the per-pixel means come out flat.
- **The bake** finds the push for every frame on the GPU (64 x 36 starting points, 64 pushes per
  dispatch, ~70 ms a frame), smooths it, then frames each ghost from a coarse render of its density
  (a ghost is often much larger than its attractor) and smooths the camera. A tour is baked walk by
  walk, each with its own direction, so nothing blurs across a cut. Motions are the orbit view's
  (`walk`, `loop`, `tour`, `curve`, `static`). 240 frames bake in ~15-20 s.

```powershell
# A still: find the push and the frame (prints the pushed --coeffs), then render:
tfractal render --panel ghost --coeffs a1,...,a12 --escape 300 --out ghost.png
tfractal render --panel ghost --coeffs a1,...,a12 --along=-a1 --push 0.05 --color-by direction --out ghost.png
```

- **Speed** (Arc 140T, 64 points per pixel of seeds; seeds live ~300 steps, so a frame plots far more
  points than the orbit view): 720p ~170 ms per frame, 1080p ~380 ms (~800 ms by direction), 4K
  ~1.5 s (`tfractal bench`). The preview profile (24 per pixel, 720p) renders at ~110-150 ms.

## Parameter planes: slice and Lyapunov videos

Two more modes look at the coefficient space itself. Every pixel is a map: the frame's map moved
within a plane of the coefficient space (12-D for quadratic maps). Its orbit runs from the map's
critical point.

- **`slice`** colours escaping maps by escape time (the escape palettes) and shades bounded ones by
  how stable their orbit is (`insidePalette`, default ice; `none` = black). On z2 with the plane a1/a7
  it is the Mandelbrot set. Other planes and other maps give the same kind of picture for any of the
  coefficients.
- **`lyapunov`** colours each map by the largest Lyapunov exponent of its orbit:
  - chaotic maps (exponent > 0) take the palette (default ice), brighter as they get more chaotic;
  - stable ones take `insidePalette` (default inferno), brightest at the edge of chaos;
  - escaping ones are a dim blue-grey.

  `colorScale` is the exponent at which colours saturate (0.5). The exponent is averaged over the
  last two thirds of `maxIter` (4000). Orbits that settle on a cycle stop early, once whole periods of
  it (at least 64 steps) have measured its exponent. The a4/a10 and a2/a9 planes around strange
  attractors are the richest.

  `look.edge` (`--edge`) sets how the two sides meet at exponent 0:
  - `glow` (default): the chaotic side starts from the stable side's edge colour, so the edge of chaos
    is a smooth bright band;
  - `split`: the palettes meet with a jump;
  - `dark`: both sides fade to black at 0, the classic Lyapunov-fractal look, with superstable lines
    brightest.

**Why edges used to speckle.** A float64 reference over the speckled band of a Lyapunov map
showed three causes, all fixed by the defaults above:
- About half the maps along the edge of chaos really have an exponent of about 0. Their orbits run
  around an invariant circle, or around a long mode-locked cycle, with periods up to thousands of
  steps. The measured exponent is a tiny number of either sign there, and a colour jump at 0 (`split`)
  paints that sign as salt-and-pepper noise. At low `maxIter` the same sign shows as stripes that
  change with `maxIter`.
- Near the edge, orbits wander for thousands of steps before they settle on a cycle. Near a crisis
  they wander as long before they escape. At 600-900 steps many were cut off and drawn chaotic or
  bounded, which speckled every edge of slices and Lyapunov maps. Wrong pixels: 9-14% at 900, under
  2% at 3600-4000.
- A cycle's exponent was measured over a fixed 64-step window. The stretching varies along a cycle,
  so for longer cycles the window's average depended on where it started, and about one cycle in six
  even came out chaotic.

Supersampling alone only blurs this speckle into a halo.

```powershell
# The Mandelbrot set, as a slice of z2 in a1/a7:
tfractal render --panel slice --coeffs z2 --view=-0.6,0,1.25 --ss 2 --out mandelbrot.png
# Lyapunov map of the a4/a10 plane around an attractor, with a cross on the attractor's own map:
tfractal render --panel lyapunov --coeffs a1,...,a12 --axes a4,a10 --span 0.6 --marker --ss 2 --out lyap.png
```

- **The plane** (`plane` in a recipe, or the `render` options of the same name):
  - `axes` is the pair of coefficients it spans (default a1, a7). Pixel (u, v) is the frame's map with
    those two coefficients set to u and v, so camera views are in coefficient units and the frame's
    own map sits at its own (a_i, a_j).
  - `toward` (two other coefficients, or `"random"`) and `turn` (degrees, a number or a curve) rotate
    the plane over the take: at 90 degrees it spans the toward pair.
  - `span` is the auto camera's half-height (1.2 for slice, 0.3 for lyapunov). The auto camera
    centres on the frame's map, so as the take moves the plane slides and morphs around it. `camera`
    keys and views work as usual, in coefficient units. A fixed camera keeps the plane still, and the
    marker (`look.marker`) then shows where the frame's map moves.
  - `start` replaces the critical point with one fixed point [x, y].
  - `critical` (`one`, or `both` for cubic slices; see below).
- **Critical point.** A map of the plane has a critical curve, det J = 0, a conic. The start point is
  the conic's centre. For z^2 + c that is z = 0 (the Mandelbrot convention), and for z^2 + bz + c it
  is -b/2. The GUI's coefficients panel now starts there too; it used z = 0, which left panels black
  for pairs that keep a1 and a7 at 0 (the origin is then a fixed point of every map).

  For cubic maps det J is a quartic, with up to nine stationary points, and every pixel searches for
  them with Newton's method on grad det J = 0 (12 steps, each at most 0.5 long). It starts from:
  - the quadratic part's conic centre and the origin;
  - eight points on a ring of radius 0.5;
  - the two roots of f' for the complex cubic f(z) = A0 + A1 z + A2 z^2 + A3 z^3 nearest to the map
    (least squares over the coefficients). For complex maps these roots are the critical points exactly.

  The first critical point c1 is the end inside |z| = 10 where |det J| is smallest. The origin beats
  the conic centre if strictly smaller, and the other starts win only if clearly smaller (below half),
  so neighbouring pixels choose alike.
  - For z^3 + c and odd maps c1 is z = 0, which makes the a1/a7 slice of `z3` the cubic Multibrot set
    (`examples/takes/cubic-multibrot-turn.take.json`).
  - For z^3 + Az + B it is one of +-sqrt(-A/3). The conic centre and the origin both end on the
    saddle z = 0 between them; the other starts find the two points.
  - Starting from the conic centre alone, some maps near z^3 + c ended on far stationary points, and
    their slices came out empty.

  Cost: the twelve Newton runs per pixel make a 1080p cubic slice about 155 ms, against 120-135 ms
  with a fixed `start` (measured at the old `maxIter` of 600).
- **Both critical points** (`plane.critical: "both"`, cubic slices). A cubic map has two critical
  points, and a slice through one orbit shows only half the story. With `both`, every pixel also runs
  the orbit of the second critical point c2: the most critical other end, at least 0.05 from c1.
  - Where both orbits stay bounded, the set's interior: `insidePalette`.
  - Where only one does, that point's copy of the set: `look.copyPalettes` (ember for c1, viridis
    for c2), shaded by how long the other orbit takes to escape.
  - Where both escape, the palette by the later escape.

  Points that merge (z^3 + c, where the two coincide) count as one, so the copies thin out to nothing.
  A second point that runs off to infinity (quadratic maps, the start of a degree morph) counts as
  escaping at once, so the whole set is c1's copy. Both limits are continuous, with no pop. In
  z^3 + Az + B's B-plane the Multibrot splits into two Mandelbrot copies as A moves away from 0
  (`examples/takes/cubic-split-slice.take.json`). The second orbit adds only about 5%: the Newton search
  costs more, and bounded orbits stop early once they settle on a cycle.
- **Motions:** every family works.
  - `keyframes` run at constant parameter speed (the escape score's pacing and repair don't apply to
    a plane), with pins, holds and eases.
  - `walk`, `loop` and `tour` keep the frame's map chaotic; tours cross-dissolve between their planes.
  - `curve` and `static` are exact, with no test.
  - `morph` (a [degree morph](#degree-morph-z2--c-into-z3--c)) is exact too.

  `recipe check` rates each key by what the plane shows around it: inside, or chaotic, stable and
  escaping shares.
- **Flashes** are found in small renders of every frame, as in the orbit view.
- **Speed** (Arc 140T, a plane about a third chaotic, which is the slow case):

  | Mode (maxIter 4000) | 1080p ss 1 | 1080p ss 3 | 4K ss 3 |
  |---|---|---|---|
  | slice | 160 ms | 1.5 s | 5.6 s |
  | lyapunov | 175 ms | 1.5 s | 5.6 s |

  Chaotic maps run every iteration, so the cost follows the chaotic share of the plane. Some real takes
  at 1080p ss 3: `slice-turn` 0.8 s, `lyapunov-walk` 1.4 s, `lyapunov-flame-zoom` 3 s a frame (2.5-4
  times the old 600 / 900 iterations). A preview frame (720p ss 1) takes 50-180 ms. A lower
  `render.maxIter` buys speed back at the price of speckled edges. Fine structure still aliases at
  ss 1; the final profiles use ss 3.

## Degree morph: z^2 + c into z^3 + c

A `morph` motion (escape, slice and lyapunov) turns z^2 + c into z^3 + c through the blended family
f_b(z) = (1 - b) z^2 + b z^3 + c. The maps are cubic.

The obvious path, a straight line between the two maps with c fixed, usually turns into dust half
way: c leaves the blended family's connectedness locus. The morph instead chooses c every frame so
that f_b keeps a fixed point z* with one multiplier, f_b'(z*) = lambda = `radius` e^(i `angle`):
- with |lambda| < 1 the fixed point attracts one critical orbit, so the set stays connected around
  its basin, with the arms that lambda's angle gives (p/q of a turn grows q arms, as where the p/q bulb
  attaches to the Mandelbrot set's cardioid);
- at b = 0, c lies on the main cardioid scaled to `radius`, and turning `angle` moves it around.

f_b' = lambda has two roots, z* = lambda / (p +- sqrt(p^2 + 3 b lambda)) with p = 1 - b. The morph
follows one from frame to frame (the root nearer the last frame's) and sets c = z* - p z*^2 - b z*^3.

Fields: `blend` (b, 0..1; default 0 to 1 over the take, eased; a curve such as `[[0, 1], [10, 0]]`
goes back), `radius` (0.97) and `angle` (90 degrees). All three are numbers or curves. A turning
`angle` travels along the cardioid while the degree changes.

What it shows:
- Escape (`examples/takes/cubic-morph.take.json`). The body grows; the other critical point is free,
  so its own piece of the set flies in from the left and joins the body. The whole then contracts into
  the three-fold Julia set of z^3 + c. The auto camera reaches out for the incoming piece, so a fixed
  camera reads better.
- Slice with both critical points (`examples/takes/cubic-morph-slice.take.json`). The Mandelbrot set
  turns into the Multibrot set. The second critical point comes in from infinity, its copy arrives
  along the real axis, and the region where both orbits stay bounded grows out of the meeting. Most of
  this happens for b between 0.05 and 0.45, so the example's blend curve lingers there.

`recipe check` rates 12 frames along the morph.

## Basins of attraction: where each start point ends up

The orbit view draws one attractor, but a map often has several at once: a fixed point, a cycle and
a strange attractor side by side, each pulling in its own region of start points, its basin. The
`basins` mode colours the phase plane (the orbit view's x, y) by where the orbit from each point ends up:

- **Cycles** (attracting fixed points and cycles, period up to 256) take a palette each
  (`cyclePalettes`: ember, ice, viridis, inferno, then round again). A point is brighter the sooner
  its orbit settles (`colorScale` 0.035 per step). Settling time is counted at the cycle's own rate, so a
  weakly attracting cycle near a bifurcation does not go dark.
- **Phases.** A cycle of period p splits its basin into p shades by the point an orbit settles at
  (`phaseShade` 0.7): the split mod 2 (or the period's smallest factor) first, each finer split half
  as strong. Splits fade in as the points of a cycle born by period doubling move apart, so a doubling
  cascade keeps its colours and only adds finer stripes.
- **The strange set** (`palette`, neon): orbits that stay bounded on no cycle. It is one class: strange
  attractors, invariant circles, and cycles too long to detect. Points are brighter the sooner they reach it.
- **Escaping** points: a dim ramp of `escapePalette` by escape time (magma; `none` = black).

How a frame is made:

- **Census (CPU, 5-25 ms).** 2048 start points spread over the view run 1500 steps and are tested for
  a return within 256 steps. Returning orbits are refined to their cycle, which is kept only if it
  attracts (Jacobian test). The other bounded orbits are the set. Their orbits, sampled from early on,
  give a distance field (512 x 512 over the set's box, ~25 ms) whose interpolated 2.5-cell contour is
  the set's neighbourhood, with smooth edges at any zoom.
- **Pixels (GPU).** Each pixel's orbit runs until one of these, at most `maxIter` (1000) steps:
  - it comes within a capture radius of a cycle point (looked up in a grid);
  - it escapes;
  - it stays 128 steps in a row within the set's neighbourhood (`--settle`).

  An orbit that is still settling at `maxIter` takes the nearest cycle's colour, with the rest of its
  settling time extrapolated at that cycle's rate. The early exit saves about 40% and changes well
  under 1% of pixels, mostly a one-pixel seam where a cycle's basin meets the set (orbits that linger by
  the set before falling into the cycle). `--settle 0` runs every orbit to `maxIter`.
- **Framing.** The auto camera frames the start points that stay bounded (a coarse grid, widened until
  no bounded point touches its edge).
- **Tracking (bake).**
  - Each frame's census also starts from the previous frame's attractors.
  - Cycles are matched from frame to frame, period doubling and halving included, so a cycle keeps its
    palette through a take. A new cycle takes the lowest free palette.
  - Cycles that live under 0.2 s (periodic windows inside a strange attractor) fold into the set
    instead of blinking.

  The bake log lists the periods, palettes used, births and deaths.
- **Motions:**
  - `keyframes` run at constant parameter speed. For example, z2 with keys in a1/a7 moves c through the
    Mandelbrot set's bulbs, and every frame is a Julia interior split by its period.
  - `walk`, `loop` and `tour` move around strange attractors (keys must be attractors, as in the orbit view).
  - `curve` and `static` are exact.

  `recipe check` prints each key's census.
- **Flashes.** A cycle that loses stability hands its basin to the set at once. That is a real
  bifurcation; the rendered flash detection dissolves over it.

```powershell
# A still, auto-framed (prints the bounded region, the census and each cycle):
tfractal render --panel basins --coeffs a1,...,a12 --ss 2 --out basins.png
# z^2 + c at c = -1.3: one 4-cycle, whose basin is the Julia set's interior, in four phases:
tfractal render --panel basins --coeffs=-1.3,0,0,1,0,-1,0,0,0,0,2,0 --ss 2 --out julia-4.png
```

- **Speed** (Arc 140T; a fixed point, a 2-cycle and a strange set, `tfractal bench`):

  | 1080p ss 1 | 1080p ss 3 | 4K ss 3 |
  |---|---|---|
  | 60-70 ms (150 ms without the early exit) | 200 ms | 0.65 s |

  Each frame's set field adds ~25 ms on the CPU. A 240-frame take bakes in 1-4 s. Basin edges are fractal more often than not, so the final profiles'
  ss 3 matters.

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

Top level: `mode` (`escape` | `orbits` | `ghost` | `slice` | `lyapunov` | `basins`), `family` (`quadratic` |
`cubic`; default the keys' family), `duration` (s, 30), `fps` (30),
`aspect` (`"16:9"`), `seed` (motion seed), `motion`, `camera`, `look`, `render`, `post`, `ghost` (ghost),
`plane` (slice and lyapunov), and optional `name`, `description`, `$schema`.

**Keys** (in `motion.keys` or `motion.start`) are one of:
- `"file.csv#id"`: a candidate from `search` (escape) or `search --mode attractor` (orbits), relative to the recipe;
- a bare id, with `motion.candidates` naming the file(s);
- a preset (`"z2"`, `"z3"`, `"identity"`) or 12 (quadratic) or 20 (cubic) comma-separated numbers; all
  keys of a take are maps of one family, unless top-level `family` lifts them;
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
| escape | `morph` | `blend` (0 to 1 over the take, eased), `radius` 0.97, `angle` 90 (all numbers or curves), `scoreMaxIter` (cubic maps; see [Degree morph](#degree-morph-z2--c-into-z3--c)) |
| orbits | `walk` | `start`, `speed` 0.15/s (number or curve), `jitter` 0.08, `minFill` / `minLyapunov` (auto from the start), `dims` |
| orbits | `loop` | `start`, `planes` 12, `scale` 0.9, `minFill`, `minLyapunov`, `dims` (>= 2) |
| orbits | `tour` | `keys` (>= 2), `speed` (number or curve), `jitter`, `xfade` 1 s, `minFill`, `minLyapunov`, `dims` |
| orbits | `curve` | `shape`, `base` (required), `dims` (a1, a7), `minFill`, `minLyapunov` |
| orbits | `static` | `start` |
| ghost | `walk`, `loop`, `tour`, `curve`, `static` | as orbits (the walk keeps the living map chaotic; the bake then pushes it) |
| slice, lyapunov | `keyframes` | `keys`, `closed`, `spline`, `ease`, `easeTime`, `dims`, `base` (constant parameter speed) |
| slice, lyapunov | `walk`, `loop`, `tour` | as orbits |
| slice, lyapunov | `curve` | `shape`, `base` (z2), `dims` (a1, a7) (exact at every frame) |
| slice, lyapunov | `static` | `start` |
| slice, lyapunov | `morph` | `blend`, `radius`, `angle` (exact at every frame) |
| basins | `keyframes` | `keys`, `closed`, `spline`, `ease`, `easeTime`, `dims`, `base` (constant parameter speed) |
| basins | `walk`, `loop`, `tour` | as orbits |
| basins | `curve` | `shape`, `base` (z2), `dims` (a1, a7) (exact at every frame) |
| basins | `static` | `start` |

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
- `motion.blend`, `motion.radius` and `motion.angle` (morph);
- `camera.zoom`;
- `look.colorScale`, `look.gamma`, `look.knee` and `look.exposureScale`;
- `render.maxIter` (not in ghost mode);
- `ghost.escape` and `ghost.push`.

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
- escape: `colorScale` (0.12), `edge` (`sharp`; or `soft`: escaping points within a pixel of the set, by a
  distance estimate, blend up to half way to the interior colour. Where the set breaks into islands
  smaller than a pixel, each sample otherwise lands inside one or beside it by chance, and that changes
  every frame of a zoom as flickering pixel noise. More iterations do not help; `soft` halves that flicker
  at 4K ss3, as much as ss6 does, for 1.5x the render time instead of 4x. The dust gets a little darker);
- orbits: `gamma` (1), `knee` (0.6), `exposureScale` (1), and `colorBy` (`density`; or `speed`,
  `direction`, `stretch`: see [Colour by an attribute](#orbit-view-strange-attractor-videos); not
  animated).
- ghost: `gamma` (1), `knee` (0.6), `exposureScale` (1), `colorBy` (`density` or `direction`);
- slice: `colorScale` (0.12), `insidePalette` (ice), `marker` (false), `copyPalettes` (ember, viridis; with
  `plane.critical` `both`: the first and the second critical point's copies of the set);
- lyapunov: `colorScale` (0.5, the exponent at which colours saturate), `insidePalette` (inferno),
  `edge` (`glow`; or `split`, `dark`: how the stable and chaotic sides meet at exponent 0), `marker`
  (false);
- basins: `palette` (neon, the strange set), `colorScale` (0.035), `cyclePalettes` (ember, ice, viridis,
  inferno: one per tracked cycle, round again after the last), `escapePalette` (magma, or `none`),
  `phaseShade` (0.7, 0..1).

`tfractal take` applies animated looks and fades. `frames --path x.bake.json` renders a bake with
the look at t = 0.

**Ghost** (ghost; part of the bake): `along` (`auto`, or a signed coefficient such as `"-a1"`),
`escape` (300, the median escape time to push to, 2-5000; number or curve: a falling curve shows the
attractor dying) or `push` (a fixed push in coefficient units, number or curve; needs `along`).

**Plane** (slice, lyapunov; part of the bake): `axes` (a1, a7), `toward`, `turn` (degrees, number or
curve), `span` (1.2 / 0.3), `start` (each map's critical point), `critical` (`one`; `both` follows both
critical points of cubic maps, slice only).

**Render:**
- escape: `maxIter` (5000; number or curve);
- slice, lyapunov: `maxIter` (4000; number or curve; lower limits speckle the edges);
- basins: `maxIter` (1000; number or curve);
- orbits: `transient` (60), `plotted` (100), `rngSeed` (12345), `cycles` (`hide`);
- ghost: `maxIter` (3000, a number: the bake's push search uses the same orbit length), `minEscape`
  (20), `rngSeed` (12345).

**Post:**
- `dissolve` (0.5 s): cross-dissolves over flashes;
- `fadeIn` and `fadeOut` (0 s): fade from and to black.

**Profiles** (`profiles.json` next to the recipe, or `--profiles`): `{ "name": { "width", "height",
"ss", "ppp", "codec", "crf", "every", "maxIterScale", "fps" } }`. Height defaults to width / aspect. A profile with a
built-in's name changes only the fields it gives. `maxIterScale` (default 1) multiplies the iteration
limit of escape, slice, lyapunov, basins and ghost takes, for quick drafts (`--maxiter-scale` on the
command line); below 1, slice and Lyapunov edges speckle again. `fps` (or `--fps`) renders a take at
another frame rate with the same motion: times, speeds and curves are in seconds, and walks are laid out
on a fixed 30 fps grid of sub-steps that every rate samples, so a 60 fps take follows its 30 fps draft.
The bake at another rate is kept apart (`<recipe>_60fps.bake.json`).

What each quality field costs: `ss` is supersampling per axis for the plane modes (escape, slice,
lyapunov, basins; cost x ss^2, smooths edges and fine detail, and the shimmer they make in motion);
`ppp` is plotted points per output pixel for orbits and ghost (cost x ppp, grain falls as 1/sqrt(ppp));
`maxIterScale` scales iteration limits (clean slice and Lyapunov edges need the full default); `fps`
doubles every cost at 60; `crf` and `codec` only change the encoding.

`examples/takes/` has forty recipes with their coefficients inline:
- `julia-pinned`: escape keyframes with a pinned, framed key;
- `julia-holds`: c-plane keys given by `set` on z2, waypoints kept in a1/a7, holds with eased stops, fades;
- `julia-cardioid`: a curve motion around the main cardioid, with a palette cross-fade, an animated colour scale and fades;
- `halo-rings`: a halo map (no bounded set) circling 0.02 around its candidate, in ice with a lower colour scale;
- `halo-lace`: a lace-like halo map circling in a4/a10, in ember;
- `julia-lace-ink`: one map held still while the auto camera pushes in (a zoom curve), ink on paper;
- `walk-closeup`: a walk with camera keys;
- `walk-speed`: a walk that starts and ends at rest (speed curve), with a palette cross-fade and an exposure curve;
- `walk-colorby`: a walk coloured by speed, with a palette cross-fade;
- `static-pan-zoom`: one attractor, zoom path;
- `tour-pinned`: a tour with pinned segments;
- `loop-ember`: a seamless loop around one attractor, in ember;
- `slice-cardioid`: the Mandelbrot set (slice of z2) held still, with a marker tracing the main cardioid;
- `lyapunov-walk`: the Lyapunov map of the a4/a10 plane following a walk around an attractor;
- `lyapunov-flame-zoom`: a Lyapunov map, zooming from the whole plane into a stable flame along a pan-and-zoom path;
- `slice-turn`: a slice through one attractor's map, turning from a1/a7 to a4/a10;
- `ghost-walk`: the ghost of an attractor following a walk, pushed towards its nearest crisis;
- `ghost-dying`: one attractor dying, its median escape falling from 2000 steps to 60;
- `ghost-tour`: a tour of three ghosts coloured by direction, each pushed its own way;
- `basins-walk`: the basins around an attractor with a fixed point and a 2-cycle beside it, following a walk;
- `basins-doubling`: z^2 + c with c sliding along the real axis: fixed point, 2-cycle, 4-cycle, one colour throughout;
- `basins-zoom`: one map with a 13-cycle inside its strange set, zooming in;
- `basins-tour`: a tour of three attractors' basins;
- `cubic-julia`: Julia sets of z^3 + c, keys by `set` on z3, resting on three of them;
- `cubic-lift`: a tour from a quadratic attractor (lifted by `family`) to a cubic variant of it;
- `cubic-walk`: a cubic strange attractor walking through the 20-coefficient space;
- `cubic-multibrot-turn`: the cubic Multibrot set turning towards two cubic terms;
- `cubic-ghost-dying`: a cubic attractor dying;
- `cubic-odd-basins`: basins of an odd cubic map, point-symmetric throughout;
- `cubic-morph`: a degree morph, the Julia set of z^2 + c turning into one of z^3 + c;
- `cubic-morph-slice`: the Mandelbrot set turning into the Multibrot set, with both critical points;
- `cubic-split-slice`: the Multibrot set splitting into two copies in the B-plane of z^3 + Az + B;
- `cubic-split-ink`: the same B-plane with A moving through the complex plane, in ink, with copy palettes;
- `cubic-swirl`: an odd cubic halo circling in the cubic terms a13/a20, so it stays point-symmetric;
- `cubic-wings`: a cubic Julia-like map with swept wings, with a rising colour scale;
- `cubic-odd-ring`: a ring-shaped odd cubic attractor coloured by speed, walking only in its odd terms;
- `cubic-odd-tour`: a tour of two odd cubic attractors joined by a cross-fade;
- `cubic-mobius-ink`: an odd cubic attractor like a twisted band, in ink on paper;
- `cubic-lyapunov-feathers`: the Lyapunov map of the cubic-term plane a13/a20, following a walk;
- `cubic-basins-three-way`: a strange attractor, a 2-cycle and a 6-cycle side by side, walking slowly.

`examples/takes-v2/` has the whole 28-take showcase those were picked from, as rendered for a 1080p
reel, with keys inline and names in reel order (`e` escape, `o` orbits, `g` ghost, `s` slice,
`l` Lyapunov, `b` basins). Its orbit walks and tours move at a third of the showcase speed
(0.027-0.04/s) and its loop uses `scale` 0.3, for a calmer animation. All 28 at `--profile final`
(165 s) take about 45 minutes on an Arc 140T, two thirds of it in the six slice and Lyapunov takes.

`examples/drops/` has 15 five-second fast zooms (16x to 625x, in or out) made for drops and culminations,
with the coefficients moving during the zoom:
- cubic split slices: the B-plane of z^3 + Az + B with both critical points, while A slides;
- flame slices of quadratic attractor maps, with the plane turning;
- odd cubic escape sets, pulling out;
- Julia sets of z^3 + Az + B whose B sits on the edge of connectedness, with `look.edge` `soft`.

Their zoom targets were found by a probe:
1. Render a frame and score its windows for fine structure. The score is gradient energy after a slight
   blur, so grain and flat or black areas score low.
2. Zoom 5x into the best window and repeat. Each level is scored with the coefficients of the moment the
   camera gets there.
3. Check every finished path at 10 frames for flat stretches.

What holds detail at depth:
- The conformal maps (the split slices and the z^3 + Az + B Julia sets) stay detailed at 625x and more.
- Flame slices go smooth or grainy past about 20x.
- General cubic escape sets turn into smooth stripes by 25x to 125x.

Ease the keyframes into the deep end: give a dive's last key `"ease": "in"` and a pull-out's first key
`"ease": "out"`. Two keys alone move at an even pace to the last frame, so the deep view sweeps through
fast-moving structure.

Tips for short (4-8 s) takes, from making the examples above:
- An escape `curve` circle of radius 0.02-0.035 around a candidate stays alive; at 0.05 and more, circles
  cross dead or dusty stretches and bifurcation bands. `recipe check` scores every halo about the same, so
  look at the rendered strip as well.
- Odd cubic maps stay point-symmetric when `dims` holds only odd terms: a2, a3, a8, a9 and a13-a20 for
  walks and tours, a13/a20 for circles.
- Walks of 0.08-0.12/s give clear change in 6-8 s; for a calm orbit view take a third of that (0.03-0.04/s).
  Basins need slower walks (0.04/s), because cycles beside a strange attractor live only briefly. A map
  with cycles only is best held still and zoomed.
- Lyapunov planes through odd cubic maps are featureless; other cubic maps are rich in a13/a20.
- On halos, ice needs a lower `colorScale` (about 0.06); `ink` suits escape and orbit views alike.

An orbit curve, for example a small circle in a1/a7 around an attractor:

```json
"motion": { "type": "curve", "base": "runs/a1/attractors.csv#att-1-161672", "dims": ["a1", "a7"],
            "shape": { "type": "circle", "radius": 0.04 } }
```

`recipe check` rates 24 points along the shape: the escape score, how many are strange attractors, or
(slice, lyapunov) whether the plane shows structure there.


## Reels: takes cut to music

A reel (`*.reel.json`) lists polynomial takes in order, gives each a length in bars and joins them into
one video with the music as its soundtrack. The example [Vortex recipe](examples/reels/vortex.reel.json)
uses local paths for `music.file` and `work`. Set them to the recording and output directory on your
machine before running the commands below.

```powershell
tfractal reel examples/reels/vortex.reel.json --profile draft720 --check   # print the timeline only
tfractal reel examples/reels/vortex.reel.json --profile draft720           # render the clips and join them
tfractal reel examples/reels/vortex.reel.json --profile final
```

```json
{
  "name": "vortex",
  "music": { "file": "D:/music/vortex.mp3", "bpm": 83.5, "beatsPerBar": 8 },
  "xfade": 0.5, "fadeIn": 1, "fadeOut": 3,
  "work": "D:/renders/vortex",
  "takes": [
    { "take": "../takes-v2/e02-halo-lace-ember.take.json", "bars": 1 },
    { "take": "../takes-v2/e08-cubic-fern-mono.take.json", "bars": 2 },
    { "take": "../takes-v2/g02-ghost-dying-ember.take.json", "toEnd": true }
  ]
}
```

- **Cuts** fall on the bar grid: `music.offset` (the first bar line, default 0 s) plus whole bars of
  `beatsPerBar` beats at `bpm`. They are rounded to frames from their exact times, so they never drift.
  The last take can run `toEnd` (to `music.end`, or the end of the file). Without music, give every take
  in `seconds`.
- **Stretching:** every take is stretched to its slot plus half a cross-fade at each inner cut. Times scale
  (key times, holds, eases, the keys of animated numbers and palettes, camera keys and smoothing, tour
  cross-dissolves), speeds divide, and walk jitter shrinks with the square root. So a take shows the same
  journey, slower or faster; curves, loops and morphs span the take anyway. Fades inside takes are dropped.
- **Transitions:** `xfade` seconds of cross-fade centred on every cut (rounded to an even number of
  frames; 0 = hard cuts), `fadeIn` from black and `fadeOut` to black at the ends. When `music.end` cuts the
  music short, the music fades out with the picture.
- **Work folder** (`work`, or `--work`; default `<reel>_work` next to the reel): each stretched take is
  written there as a recipe of its own (`NN-name.take.json`, file references made absolute), then baked and
  rendered there (`NN-name.bake.json`, `NN-name_<profile>.mp4`). Bakes and clips that are up to date (same
  stretched recipe, same profile) are reused, so changing one take re-renders only that one; `--rebake` and
  `--rerender` force them. The reel video is `<name>_<profile>.mp4` in the work folder (or `--video`).
- **Other fields:** `fps` (30) and `aspect` (`"16:9"`) apply to every take and replace the takes' own;
  `music.beatsPerBar` (4) and `music.offset` set the bar grid; `name` names the video.
- **Profiles** come from `profiles.json` next to the reel (or `--profiles`), with the same overrides as
  `take`. `examples/reels/profiles.json` has `draft720`: 1280x720, ss 1, 16 points per pixel, iterations
  x0.4; `fhd30`: 1920x1080 at the reel's 30 fps, ss 4, 128 points per pixel, full iterations, crf 14 (`vortex`
  took 1 h 52 min on a GPU shared with other work: slices 42 min, Lyapunov 25, ghosts 22, orbits 11, escape 8,
  basins 2, join 2; 576 MB); and
  `4k60`: 3840x2160 at 60 fps, ss 3, 64 points per pixel, full iterations, crf 12 (the clips are
  encoded twice, once on their own and once in the join). A profile whose `fps` differs from the reel's
  keeps the same cuts and has work files of its own (`NN-name_60fps.*`). `vortex` at `4k60` took 9 h 45 min
  on a GPU shared with other work (12,891 frames, 4.2 GB). Per frame: ghost g01 18 s, Lyapunov l01 11 s,
  orbit walk o02 6.4 s, slices and Lyapunov l02 4-5 s, down to 0.25-0.4 s for the d22 drop and basins b03.
  The join took 9 min. Ten frames timed in the middle of each take had predicted 8 h; the ghosts cost more
  than their sample.
- **Walks differ between rates.** Cross-fade handles are rounded per rate (8 frames at 30 fps, 15 at 60), so a
  clip, and with it the stretch, differs a little between rates (l02: x1.05 at 30 fps, x1.042 at 60). A random
  walk at a slightly different speed takes another path after about half a second. Turns, zooms, curves and
  keyframes barely change. So the `4k60` walks are not the same footage as the `fhd30` ones.

To find a song's tempo and bar lines, look for the tempo whose beat grid collects the most onset energy
over the whole song, then check that the song's section changes (jumps in loudness) fall on bar lines.
The phase of such a grid holds still over the song only at the right tempo: for `vortex` that was 83.5
BPM, not 84, which would drift 0.6 s by the middle.

`examples/reels/vortex.reel.json` cuts 18 takes of the showcase, six drops from `examples/drops` and a zooming
variant of the dying ghost (25 slots) to 'Vortex' by Mehul Choudhary (214.8 s, a free piece; not in the
repo). Its bars are 8 beats (5.75 s):
- one-bar takes in the intro;
- two-bar walks in the quiet break (bars 16-19);
- drops on the strong bar lines: bars 2 and 5, bars 14-15, and the two culminations at bars 24 and 28;
- the dying ghost, slowly zooming in, from bar 32 to the end (a variant in `examples/reels/takes/`).

## Shorts and thumbnails

For billiards, [Three Flights](studies/BilliardShort/README.md) builds a 1080 × 1920, 60 fps Short
from the clean 4K studies. Its [edit list](studies/BilliardShort/cuts.json) stores source frames,
framing, bar counts and titles. The [portrait covers](studies/BilliardShort/covers.py) and
[landscape thumbnails](studies/BilliardFilm/thumbnail.py) draw directly from the simulation.

For gravitational sections, [Order in Chaos](studies/SectionShort/README.md) cuts the same kind of Short from the 4K
takes of Order From Chaos, to either of two songs. The folder also has the script for the 4.8-second opening of the
published film.

[Orbiting Black Holes](examples/short/black-holes/README.md) is a 45-second film cut to the bars of a song. Three
holes circle among stars, then the same view turns into the `capture` picture of `flow black-holes`. One Python
script computes the motion and renders it at up to 4K60 with a shader in the inventions lab. A second makes the cover.

For polynomial maps, two Python tools work from a reel's work folder.
- `examples/short/make_short.py` cuts 9:16 shorts (1080x1920, about 29 s) from the reel's clips: whole frames
  turned a quarter, cuts on the beat, a stretch of the song, an optional title over the opening, and a last
  shot that leads into the first so the loop has no seam. It works from the `fhd30` or the `4k60` clips. See
  [examples/short](examples/short/README.md).
- `examples/thumbnail/make_thumbnail.py` re-renders one frame of a reel from its clip's bake
  (`tfractal take --frozen`) with a brighter look and thicker lines, and adds a title: a 16:9 video
  thumbnail, or a 9:16 cover turned upright. See [examples/thumbnail](examples/thumbnail/README.md).

These tools and the black-hole short draw titles with `examples/common/titles.py`: Bahnschrift Bold
Condensed, lines fitted to one width, over
a dark halo with an optional outline and a faint glow.

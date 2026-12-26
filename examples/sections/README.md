# Gravitational Poincaré sections

A **Poincaré section** records a trajectory when it crosses a chosen surface. For example, on
every upward crossing of y = 0, plot x against dx. The same renderer can also record extrema
or plot measurements from successive events. Each dot comes from an event on one trajectory.
For first-contact basins and scattering maps with a different launch at every pixel, see
[`tfractal flow`](../flows/README.md). To inspect individual crossings and integration
errors from the original numerical experiments, see the [gravity prototype](../../scratch/Sections/README.md).

| Collection | What changes | How to render |
|---|---|---|
| [48 original views](#catalogue) | Projection, section, filter or energy, depending on the recipe | `render.py` |
| [48 physical sweeps](evolution/README.md) | Mass, energy or launch direction, with optional fixed-camera comparisons | `render.py --evolution` |
| [Three density studies](density/README.md) | Point size, brightness and colour at overlapping events | `tfractal section` |
| [26 extended films](extended/README.md) | Wider parameter ranges and moving views over 30 seconds | `render.py --extended` |
| [18 camera flights](flights/README.md) | A 40-second approach from outside each cloud to a point inside | `render.py --flights` |
| [12 launch experiments](../../studies/SectionFilm/README.md#fixed-camera-experiments) | Paired tests with a fixed camera, including sweeps of the initial position | `tfractal section` |
| [Order From Chaos](../../studies/SectionFilm/README.md) | The Gate, 22 timed flights, live labels, music and dissolves | Film scripts in `studies/SectionFilm` |

## Render a section

Run from the repository root using the Release CLI. The renderer is native C# and needs no OpenGL context. FFmpeg is needed for MP4. Python is optional for batching and the offline index.

```powershell
dotnet build src/TotalFractal.Cli -c Release
$cli = ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe"
& $cli section --help
& $cli section examples/sections/01-solar-lace.section.json --check
& $cli section examples/sections/01-solar-lace.section.json --cache runs/section-cache --frame 0 --out runs/lace.png
& $cli section examples/sections/04-shifting-crests.section.json --video runs/crests.mp4 --poster runs/crests.png
& $cli section --event y --direction up --axes x,dx --view '-.94,1.32,-3.68,3.68' --color log1p.dy --range 0,1.9 --save-recipe runs/my.section.json
python examples/sections/render.py --out runs/catalogue --ids 1,4,12,15,37
```

Omit `--ids` for the whole catalogue. The helper uses the Release executable and the Python standard library. For the original catalogue it writes one poster PNG and one 1280 × 720, 30 fps movie per recipe and a filterable `index.html`. Use `--stills` for posters only, `--index` to rebuild the index, `--skip` to keep existing results and `--jobs 2` to render two films concurrently. Inspect logs and cached fixed sections in `runs/section-cache`. Re-render changed recipes without `--skip`.

The catalogues share names and numbers, so use a separate output directory for each. The same name can indicate a different experiment. For example, the [40-second Silk Curtain flight](flights/11-silk-curtain.section.json) varies the top mass. The [Draft 8 shot](../../studies/SectionFilm/recipes/11-silk-curtain.section.json) moves the starting height at fixed mass. To reproduce the four shots in the [main gallery](../../README.md#gallery), run these commands after setting `$cli` above.

```powershell
& $cli section examples/sections/03-swallowtail.section.json --frame 55 --out runs/swallowtail.png
& $cli section examples/sections/extended/42-glass-orrery.section.json --frame 348 --cache runs/long/cache --out runs/orrery.png
& $cli section studies/SectionFilm/recipes/11-silk-curtain.section.json --frame 202 --cache runs/movie1/cache --out runs/silk.png
& $cli section examples/sections/extended/40-rose-window.section.json --frame 616 --cache runs/long/cache --out runs/rose.png
```

## Designing a section

The integrator advances a massless particle through a prescribed rigidly rotating field. The system, event, projection and camera can be changed independently. One dot represents one sampled event, except for return plots that consume consecutive events within a flight. All distances and velocities use the rotating frame. Pixel intensity increases when events overlap.

### Simulation

- `system` selects `binary`, `triangle` or `square`. Both 2 and 3 spatial dimensions are supported. Total GM and angular speed are 1, so a revolution takes 2π time units. Binary and equilateral triangle sides are 1. In a binary the right mass fraction is `mu`. In a triangle the upper mass is `third` and the other masses default to half the remainder. For the square there are four equal primaries at (±a, ±a) where a³ = (1 + 1/√8) / 16. This choice balances gravitational and centrifugal acceleration at each vertex. The square plus probe is a restricted five-body problem. The primaries follow the exact configuration even if it would be unstable to perturbations.
- `seed` and `orbits` select consecutive deterministic launch IDs. `launch: "section"` starts on y = 0. `volume` also samples y, useful when the wells separate. Forbidden generated starting points are skipped. The same seed need not give the same position at different energies.
- `initial` specifies [x, y, z, dx, dy, dz] for a single launch or a `fan` of headings. The last three values determine the direction. At fixed `jacobi` the solver computes the allowed speed at each starting point. To specify the speed instead, set `initialSpeed` to a positive value. The solver derives C for each launch. Use `to.initialX`, `to.initialY` and `to.initialZ` to move the launch point. The [launch controls](evolution/README.md#selecting-the-physical-parameter) explain how the two constraints change the result.
- `time` is physical integration time. `step` is the safety factor on local crossing and gravitational timescales for an order-18 Taylor method. The method shortens steps near each primary. `workers` on the command line sets CPU parallelism across flights.
- The conserved Jacobi constant is **C = x² + y² + 2Σ mᵢ/rᵢ − |v|²**. The particle starts inside a cylinder with radius and half-height 1.2. The CLI requires `jacobi` minus `tolerance` to exceed a conservative upper bound for the effective potential term on the entire cylinder. Crossing that boundary would require negative squared speed. For example, use C = 3.235 for μ = 0.02, 3.54 for an equal binary, 3.365 for the equal triangle or 3.345 for the square.
- The solver bounds displacement over each step by summing the norms of the Taylor position terms. If the remaining clearance reaches `guard`, the entire trajectory is discarded. The same applies to a boundary violation or excess Jacobi error. There are no artificial bounces, softened forces or speed resets. Logs report accepted launches, rejections, minimum conservative clearance and peak sampled error. This favors survivors in ensembles. Point densities are not capture probabilities.
- Long chaotic trajectories diverge under roundoff. Check the density and large-scale structure at a smaller step, e.g. `--step .065`. A small energy error alone cannot guarantee pointwise agreement.

### Events and return maps

`event` values `x`, `y`, `z` detect crossings of that coordinate at `level` with `direction` set to `up`, `down` or `both`. Plane intervals split at detected turning points so a shallow double crossing can contribute twice. For extrema, choose `x-max`, `x-min`, `y-max`, `y-min`, `z-max`, `z-min`, `speed-max`, `speed-min`, `radius-max`, `radius-min`, `periapsis` or `apoapsis`. Radius uses the barycenter. The apsides use the first primary. Speed extrema use sign changes of v · acceleration. Near rest, set `event` to `speed-min` and filter with `maxSpeed`. An exact stop requires simultaneous zeros of all velocity components.

For x extrema, `heading` rotates the measured coordinate in the orbital plane by θ degrees. Each event solves dx + tan(θ) dy = 0. Use `along` to plot x cos(θ) + y sin(θ). This changes the peak sequence itself. The camera angles only change the view.

`axes` is a comma-separated pair or triple. `color` selects another coordinate. Prefix either with `next.` or `next2.` to sample one or two events later and optionally transform with `log.`, `log1p.`, `asinh.` or `abs.`. For example, `dt,next.dt,next.x` takes consecutive return intervals and the x coordinate of their common event. `dt,next.dt,next2.dt` consumes four successive events to plot three time gaps. Tuples never span different orbits. Use the event prefix before a transform, as in `next.asinh.dx`. The speed cutoff applies to the first event in each tuple. Offscreen and nonfinite points are skipped.

| Coordinates | Meaning |
| --- | --- |
| x, y, z, dx, dy, dz, speed | Position, velocity and its magnitude |
| t, dt, orbit | Elapsed time, time until the next event and launch ID |
| along, across | Position in the rotated heading basis |
| radius, r, rho | Distance from origin, distance from first primary and horizontal distance from that primary |
| lx, ly, lz | Components of (q − q₁) × v in the rotating frame |
| azimuth, bearing, inclination, vzRatio | Local position angle, horizontal velocity angle, velocity elevation in radians and dz/speed |

### Picture and motion

The [physical sweep guide](evolution/README.md) describes the additional launch controls, quarter-turn fans and optional temporal smoothing. These options work in ordinary section recipes as well.

- `view` gives left, right, bottom and top axis limits. Each axis fills its screen dimension. Choose a matching aspect ratio when physical proportions matter. The depth coordinate is offset by `depthCenter` and multiplied by `depthScale`. The camera rotates about the view center. `normalizeVelocity` scales both binary x-cut velocity axes by the inverse of the allowed speed at (level, 0).
- `palette` selects prism, lagoon, aqua, rose, ice, orchid, white or ember. `range` gives the color bounds, which may be reversed. `size` controls dot width relative to 720p. `gain` changes the exposure before highlight compression.
- `flight` enables [perspective projection](flights/README.md#camera-controls) for triples of coordinates. For a straight approach, set `from` and `to` in unzoomed view heights and `arrive` as a fraction of the film. Mesh angles and simulation parameters can keep changing after arrival. For a curved flight, `flight.path` supplies timed eye positions and yaw, pitch and roll. Both camera types use vertical `fov` in degrees and `fade` as the distance at which a point has half weight.
- `blend` defaults to `additive`, which sums colored light and compresses each channel separately. Try `density` to preserve event colors with brightness from local density, or `heat` to map density to the palette as well. See the [high-density examples](density/README.md) for exposure, splat width and profiling.
- `frames` and `fps` set the movie length. Command-line `--duration` can set frames in seconds. The `to` object can animate `level`, `heading`, `jacobi`, `mu`, `third`, `maxSpeed`, `initialX`, `initialY`, `initialZ`, `launchYaw`, `launchPitch`, `yaw`, `pitch`, `roll`, `zoom` and `gain`. On the command line use e.g. `--to-level .4`. Camera angles are degrees. `rock` adds a sinusoidal pitch swing. `motion` can be linear, ease, cycle (exclude last endpoint) or loop (cosine out and back while yaw advances).
- A fixed section is recorded once. Moving planes and headings use sorted batches of cuts on the same orbit. Changing a mass, C, launch position or direction requires independent integrations. A [smoothing window](evolution/README.md#sampling-and-smoothness) can blend nearby integrations at the current camera. Set `samples` to control the physical grid independently of the movie frame count.
- `--cache DIR` reuses recorded events for fixed sections and windowed sweeps. Changing the camera, axes or exposure can reuse the same files. Unsmoothed physical sweeps and moving cuts bypass the disk cache. Use `--profile` to measure sampling and drawing separately.
- `--out FILE.png --frame N` renders a zero-based still. `--video FILE.mp4 --poster FILE.png` saves the actual selected frame before encoding. Set `poster` in JSON or `--poster-frame N`. Sequences support `--out DIR`, `--start`, `--end` (exclusive), `--every` and `--overwrite`. Video encoding uses the shared `--ffmpeg`, `--codec` and `--crf` controls.

## Catalogue

Recipes 01–06 use planar orbits. Recipes 07–12 use spatial orbits. For the original moving sections, see Swallowtail, Three Gravity Wells, Closing Gate, Rising Tide and Folded Time. The two versions of the rotating peak cloud with changing shape use different controls.

- **Shifting Crests** turns the measurement axis from 0° to 22° and back on the same orbit. Use this for smooth motion. **Folded Time** keeps the axis at 0°.
- **Resonance Drift** keeps the x axis fixed and sweeps C from 3.232 to 3.26. **Breathing Trinity** uses the same approach on three wells, from 3.365 to 3.68. Compare it with **Three Gravity Wells** at constant C. These sweeps change the accessible region while keeping each individual trajectory conservative.

For three primaries, try the return times between speed minima in **Glass Orrery** and the vertical peaks in **Time Capsule**. The square studies 37–40 show ensembles across all four wells. Studies 45–48 follow individual orbits in the same geometry.

| Recipe | Model | Event and motion |
| --- | --- | --- |
| [Solar Lace](01-solar-lace.section.json) | binary 2D | Positions at speed maxima. A tilt reveals log speed above the orbital plane. |
| [Tidal Rim](02-tidal-rim.section.json) | binary 2D | Positions at speed minima. Each slow arc rises to a height set by its speed. |
| [Swallowtail](03-swallowtail.section.json) | binary 2D | Velocity at a moving x plane, in both directions. Each component is divided by the speed allowed at (x, 0). Color gives y. |
| [Shifting Crests](04-shifting-crests.section.json) | binary 2D | Three consecutive position maxima along an axis that turns from 0 to 22 degrees and back. Color gives time to the next maximum. |
| [Return Clock](05-return-clock.section.json) | binary 2D | Intervals between three upward crossings of y = 0. The central crossing supplies both x and the color. |
| [Standstill](06-standstill.section.json) | binary 2D | Positions near rest. The speed cutoff at local minima widens from 0.01 to 0.095 and returns. |
| [Vertical Eye](07-vertical-eye.section.json) | binary 3D | Height and vertical velocity on upward y = 0 crossings of a spatial binary. Color distinguishes horizontal positions. |
| [Amber Crescent](08-amber-crescent.section.json) | triangle 3D | Horizontal distance from the left mass and height at peak speed, with vertical velocity in depth. |
| [Long Passage](09-long-passage.section.json) | triangle 3D | One orbit visits three wells. Positions at speed minima are colored by elapsed time, from blue to rose. |
| [Spin Compass](10-spin-compass.section.json) | triangle 3D | Local rotating-frame angular momentum on upward z = 0 crossings. Color shows its vertical component. |
| [Silk Curtain](11-silk-curtain.section.json) | triangle 3D | Height against compressed horizontal velocity at speed minima. Color and depth reveal the y layers. |
| [Three Gravity Wells](12-three-gravity-wells.section.json) | triangle 3D | Three equal primaries. Rotate the 3D cloud of speed minima at a single Jacobi constant. Color encodes height. |
| [Closing Gate](13-closing-gate.section.json) | binary 2D | Equal binary. As the Jacobi constant rises from 3.47 to 4.26 the inner passage closes at 4. Each point marks a speed minimum. |
| [Rising Tide](14-rising-tide.section.json) | triangle 3D | Upward crossings around the lower left mass. The horizontal plane sweeps from z = -0.18 to +0.18. Brighter rings mark concentrated crossings. |
| [Breathing Trinity](15-breathing-trinity.section.json) | triangle 3D | Rotate three spatial wells while C increases from 3.365 to 3.68. Every frame launches a new ensemble. Color shows height at speed minima. |
| [Meridian](16-meridian.section.json) | binary 2D | Horizontal position and velocity at upward y = 0 crossings. Color shows the transverse speed on a log scale. |
| [Night Moth](17-night-moth.section.json) | binary 2D | Velocity at x = 0. The cloud lifts out of the picture according to the y coordinate of each crossing. |
| [Double Mirror](18-double-mirror.section.json) | binary 2D | Velocity at y = 0. The view crops the fastest positive vertical tail. The next view restores it. |
| [Comet Tail](19-comet-tail.section.json) | binary 2D | Both directions at y = 0. A compressed vertical velocity axis includes fast flybys of the smaller primary. |
| [Folded Time](20-folded-time.section.json) | binary 2D | A return map of consecutive x maxima. The third peak gives depth and the gap between the first two gives color. |
| [Clockwork](21-clockwork.section.json) | binary 2D | Two successive time gaps between x maxima. Color identifies the shared peak. |
| [Sundial](22-sundial.section.json) | binary 2D | Each x maximum against the wait to its successor. Color shows y at the first event. |
| [Slow Echo](23-slow-echo.section.json) | binary 2D | Position at a local speed minimum against time to the next one. Color reveals the starting y coordinate. |
| [Orbital Knot](24-orbital-knot.section.json) | binary 2D | Consecutive x coordinates at speed minima. Elapsed time sets the height and color of the folds. |
| [Little Brother](25-little-brother.section.json) | binary 2D | Speed minima for a binary with mass fractions 0.83 and 0.17. Speed sets depth and color. |
| [Twin Halos](26-twin-halos.section.json) | binary 2D | An equal-mass ensemble at C = 3.54. Speed minima create a stack of nested rings. |
| [Polar Transit](27-polar-transit.section.json) | binary 3D | Upward z = 0 crossings in the spatial binary. Color and depth give vertical velocity. |
| [Copper Halo](28-copper-halo.section.json) | triangle 3D | A chaotic orbit near the left mass of the triangle. Color shows vertical velocity on upward z = 0 crossings. |
| [Pinch Point](29-pinch-point.section.json) | triangle 3D | Vertical position versus compressed horizontal velocity at peak speed. The color follows y. |
| [Spiral Shell](30-spiral-shell.section.json) | triangle 3D | A near-regular comparison. Plane crossings rise by the logarithm of vertical speed. |
| [Swan](31-swan.section.json) | triangle 3D | Horizontal distance from the left mass against height at speed minima. The two inner loops separate in vertical velocity. |
| [Twin Fans](32-twin-fans.section.json) | triangle 3D | Upward y = 0 crossings across the three wells. Color reveals height above or below the primaries. |
| [Ribbons](33-ribbons.section.json) | triangle 3D | Horizontal position and vertical velocity at speed minima. Each band has a different y coordinate. |
| [Dragonfly](34-dragonfly.section.json) | triangle 3D | Vertical displacement and compressed horizontal velocity at closest approach to the left primary. |
| [Pearl Diver](35-pearl-diver.section.json) | triangle 3D | Height over successive vertical peaks. The third peak gives depth, and the time gap gives color. |
| [Northern Lights](36-northern-lights.section.json) | triangle 3D | Velocity bearing and elevation at slow points, colored by height. The horizontal axis wraps at ±π. |
| [Fourfold](37-fourfold.section.json) | square 3D | Four equal masses rotate in a square. The full spatial cloud marks speed minima. Color gives height. |
| [Quadrant](38-quadrant.section.json) | square 3D | Four masses. A sliding z section samples upward crossings on both sides of the orbital plane. |
| [Petal Engine](39-petal-engine.section.json) | square 3D | Four masses. Positions at maximum height, colored by the velocity bearing. Rotation reveals the arches above each mass. |
| [Rose Window](40-rose-window.section.json) | square 3D | Four masses. The closest passages to the barycenter are colored by the vertical velocity. |
| [Resonance Drift](41-resonance-drift.section.json) | binary 2D | Three successive x maxima as C rises from 3.232 to 3.26. The energy sweep brings stable and chaotic trajectories into the same view. |
| [Glass Orrery](42-glass-orrery.section.json) | triangle 3D | Three successive time gaps between speed minima in the triangle. Color gives the height at the shared event. |
| [Time Capsule](43-time-capsule.section.json) | triangle 3D | Three return intervals between successive vertical peaks. Color marks the height of the second peak. |
| [Iris](44-iris.section.json) | triangle 3D | Horizontal velocity at the top of each vertical excursion. Both axes compress fast flybys. Color gives height. |
| [Corner Orbit](45-corner-orbit.section.json) | square 3D | A single spatial trajectory near the lower left mass of the square. Upward crossings of the orbital plane are colored by vertical speed. |
| [Loom](46-loom.section.json) | square 3D | Local azimuth versus vertical angular momentum at speed minima around one corner of the square. Height separates the ripples. |
| [Iridescence](47-iridescence.section.json) | square 3D | A single square orbit viewed at speed minima. Each horizontal radius from the first primary is paired with the height of the particle. |
| [Moon Gates](48-moon-gates.section.json) | square 3D | Horizontal position and vertical velocity on a single orbit of the square. Color reveals the transverse position at speed minima. |

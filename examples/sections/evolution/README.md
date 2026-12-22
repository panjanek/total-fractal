# Evolving sections

These 48 recipes use the events and plotting variables in the [original catalogue](../README.md). Every film includes a linear change in the physical model or launch velocity. The section, camera distance and axis limits stay fixed. For three plotting coordinates the camera also turns slowly with linear changes in yaw or pitch. The four plots with two coordinates (03, 13, 14 and 38) keep a fixed view. Fourfold also reduces exposure as the clouds concentrate.

## Rendering and comparison

The original and evolution catalogues share filenames. Use a separate output directory for this set. From the repository root, after a Release build, run the following commands.

```powershell
$cli = ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe"
& $cli section examples/sections/evolution/42-glass-orrery.section.json --cache runs/evolution/cache --video runs/glass.mp4 --poster runs/glass.png
& $cli section examples/sections/evolution/42-glass-orrery.section.json --cache runs/evolution/cache --yaw 0 --pitch 0 --to-yaw 0 --to-pitch 0 --video runs/glass-fixed.mp4
python examples/sections/render.py --evolution --out runs/films --jobs 2 --workers 7
python examples/sections/render.py --evolution --out runs/films --locked --jobs 2
```

Open `runs/films/index.html`. Use **Fixed view** while a clip plays to inspect the same parameter change with the camera straight on. The **Moving view** link switches back. Both render passes use the same event cache. Add `--ids 42,34,11,48` to both Python commands for the four 14-second films. The others last six seconds. The helper also supports `--stills`, `--skip` and `--index`. After changing a recipe, regenerate both versions without `--skip`.

## Selecting the physical parameter

For a fixed-camera comparison of changing mass, energy, launch position and velocity direction, see
the [twelve launch studies](../../../studies/SectionFilm/README.md#fixed-camera-experiments).
The two Glass Orrery recipes move the same launch point along x. One varies the speed to keep C fixed,
while the other keeps the velocity fixed and derives C for each starting point.

- For changing the relative widths of wells and the connections between them, vary `mu` (right mass in a binary) or `third` (top mass in a triangle). The total mass stays one. With `mu` omitted in a triangle the lower masses split the remainder equally. The frame follows the barycenter. The launch position and velocity direction are specified in that frame. Holding C fixed while moving mass generally changes the allowed initial speed.
- For changing the accessible region while keeping the masses fixed, vary `jacobi`. At a given allowed position the squared launch speed equals the effective potential term minus C. Raising C slows that launch. In a generated ensemble a newly forbidden position can be replaced by another deterministic candidate. For the square, keep the four masses equal to preserve the rotating configuration.
- For changing orbital inclination or approach direction at the same speed, use `launchPitch` and `launchYaw`. These are **offsets in degrees** from the original velocity elevation and azimuth. Positive yaw turns from +x toward +y. Pitch adds to elevation in the vertical plane and requires 3D. The CLI flags are `--launch-pitch`, `--launch-yaw`, `--to-launch-pitch` and `--to-launch-yaw`. The unprefixed yaw and pitch still control the camera.
- To move a launch point, provide an explicit `initial` array of [x, y, z, dx, dy, dz]. Set any of `initialX`, `initialY` and `initialZ` inside `to` or pass `--to-initial-x`, `--to-initial-y` and `--to-initial-z`. The last three array elements give a direction. The solver adjusts speed for the chosen Jacobi constant at each position. Keep the whole segment inside the allowed region.
- To keep the velocity fixed as the position moves, also set `initialSpeed` (CLI `--initial-speed`) to a positive value. It overrides the static Jacobi constant. Each launch has its own C = 2Ω(x, y, z) − speed², which must stay above the escape barrier. A simultaneous Jacobi sweep is invalid. With a fan, each direction keeps its own velocity across the sweep unless launch angles, interlacing or retries change it.
- Varying the gravitational constant alone is a poor control in these units. With the geometry and mass ratios fixed, setting total GM and the rotation rate to one removes the physical time scale. Changing a dimensionless mass fraction, velocity direction or C gives a useful family of distinct sections.

### Sampling and smoothness

A physical sweep is a sequence of nearby experiments. Each orbit keeps its field and Jacobi constant throughout its integration. The same dot need not represent the same trajectory in successive frames. A flight that violates a safety check contributes no events.

`fan` (CLI `--fan`) spreads `orbits` launch directions evenly across an azimuth interval in degrees, centered on the initial direction with the yaw offset applied. The directions are bin centers. A 360° fan covers the full circle once. They share the starting point of the seed or the explicit `initial` state. Without a fan the default remains separate seeded starts.

`launch: "corners"` places matching fans at quarter turns about the barycenter of a square. Set `initial`, a positive `fan` and a total orbit count divisible by four, at least eight. The solver rotates both the initial position and velocity for each group and integrates every flight. This gives balanced coverage of all four wells even for short trajectories.

Three settings determine which orbits contribute to a frame.

- **`frames`** sets the output frame count F. On a linear sweep the central value at frame i is the start plus i / (F − 1) times the change.
- **`samples`** sets the number of physical samples N, including both endpoints. These 48 recipes use the default of one per frame. An explicit grid needs a positive window and linear or eased motion. Frame i is centered on sample coordinate u = i(N − 1)/(F − 1). For example, the [extended Silk Curtain](../extended/11-silk-curtain.section.json) uses 451 samples over 900 frames.
- **`window`** sets a radius R in physical samples. Sample j contributes weight proportional to 1 + cos(π(j − u)/(R + 1)) for |j − u| < R + 1. The renderer normalizes the available weights, including at the endpoints. All samples use the current camera. The renderer forms event tuples within each orbit, then accumulates light before tone mapping.

A larger window suppresses sparkle but broadens sharp transitions. Changing the video length with a fixed N leaves the smoothing width in parameter space unchanged. For an unsmoothed still from a windowed recipe use `--samples 0 --window 0 --interlace false`. A single frame or a resumed sequence uses the same neighbors as a full render with those settings.

`--cache DIR` stores events per physical sample. Changing the camera, gain or window radius reuses the data if the sample grid and launches stay the same. See [sampling and camera controls](../extended/README.md#sampling-and-camera-controls) for interlacing and retries.

## Recommended ranges

Mass values are fractions of the total. The angles below are launch offsets. All ranges run in playback order.

| Recipe | Linear change | What to watch |
| --- | --- | --- |
| [01 · Solar Lace](01-solar-lace.section.json) | C 3.2296 → 3.321 | Raise C to slow each launch. At peak speed the outlying cluster fades and a smaller, many-lobed rosette emerges around the primary. |
| [02 · Tidal Rim](02-tidal-rim.section.json) | Right mass 0.023 → 0.095 | Increase the secondary mass fraction. At speed minima the outer rim grows a second lobe as the passage opens. |
| [03 · Swallowtail](03-swallowtail.section.json) | C 3.2295 → 3.396 | Increase C at a fixed x cut. The normalized velocity wings develop new contours as the available kinetic energy falls. Color gives crossing height y. |
| [04 · Shifting Crests](04-shifting-crests.section.json) | C 3.2296 → 3.321 | Keep the x axis fixed and reduce launch speed by increasing C. Three consecutive x maxima trace vanishing branches and folded sheets. |
| [05 · Return Clock](05-return-clock.section.json) | C 3.2296 → 3.321 | Raise C and compare consecutive return times on upward y = 0 crossings. The long excursions recede and the branches curl inward. |
| [06 · Standstill](06-standstill.section.json) | Right mass 0.0105 → 0.021 | Increase the secondary mass. Follow the moving boundary at slow points below a fixed speed of 0.078. The small lobe forms near the end. |
| [07 · Vertical Eye](07-vertical-eye.section.json) | Elevation -5° → 13° | Tilt launch velocity toward the orbital plane without changing its magnitude. The opening in height and vertical velocity contracts on upward y = 0 crossings. |
| [08 · Amber Crescent](08-amber-crescent.section.json) | C 3.365 → 3.57 | Raise C in the triangle. At peak speed the vertical crescent separates into curved strands as the orbit shrinks around the left mass. |
| [09 · Long Passage](09-long-passage.section.json) | Top mass 0.202 → 0.535 | Launch a full fan just above the barycenter. Transfer mass to the upper primary and follow the changing routes between the three rims. Color marks elapsed flight time. |
| [10 · Spin Compass](10-spin-compass.section.json) | Top mass 0.3256 → 0.33372 | Transfer mass to the upper primary. The three angular momentum components measured at upward z = 0 crossings fan apart and rejoin. |
| [11 · Silk Curtain](11-silk-curtain.section.json) | Top mass 0.3256 → 0.33372 | Redistribute mass toward the top of the triangle. At speed minima, the folds in height and horizontal velocity draw together into crossing strands and open again. |
| [12 · Three Gravity Wells](12-three-gravity-wells.section.json) | Top mass 0.127 → 0.628 | Transfer mass from the lower pair to the upper primary. At speed minima the top well grows relative to the others and the barycenter shifts. |
| [13 · Closing Gate](13-closing-gate.section.json) | C 3.47 → 4.32 | Increase C in the equal binary. The passage between the two wells closes at 4 and the slow arcs become separate rings. |
| [14 · Rising Tide](14-rising-tide.section.json) | Top mass 0.33372 → 0.3256 | Reduce the upper mass while leaving the horizontal section at z = 0.059. Upward crossings trace rings that break into islands. |
| [15 · Breathing Trinity](15-breathing-trinity.section.json) | C 3.365 → 3.87 | Increase C at equal masses. The spatial clouds of speed minima pull apart, leaving three distinct wells. |
| [16 · Meridian](16-meridian.section.json) | Heading 28° → -14° | Turn the initial velocity within the plane at constant speed. The horizontal velocity section at upward y = 0 crossings develops a fork as the launch direction turns. |
| [17 · Night Moth](17-night-moth.section.json) | Right mass 0.0105 → 0.021 | Increase the right mass while sampling velocities at x = 0. The central curves spread into wings. Depth and color give the crossing position y. |
| [18 · Double Mirror](18-double-mirror.section.json) | C 3.2295 → 3.396 | Slow the launch by raising C. The two velocity fans at y = 0 contract into layered loops. The view omits the fastest flybys. |
| [19 · Comet Tail](19-comet-tail.section.json) | C 3.2295 → 3.396 | Raise C through the same velocity family as Double Mirror. Compress the vertical velocity to reveal high-speed tails and the splitting inner loops. |
| [20 · Folded Time](20-folded-time.section.json) | Right mass 0.0105 → 0.021 | Increase the mass of the companion and keep C fixed. New branches grow from the return map of three successive x maxima. |
| [21 · Clockwork](21-clockwork.section.json) | C 3.2296 → 3.321 | Slow the launch by raising C. Two successive waiting times between x peaks move into tighter bands. Color gives the shared peak. |
| [22 · Sundial](22-sundial.section.json) | C 3.2296 → 3.321 | Raise C to change the relation between the size of an x peak and the time until the next. Color gives the initial y coordinate. |
| [23 · Slow Echo](23-slow-echo.section.json) | Right mass 0.0105 → 0.021 | Increase the secondary mass to stretch a narrow strip into multiple arches. Each point gives x at a speed minimum and the delay to its successor. |
| [24 · Orbital Knot](24-orbital-knot.section.json) | Right mass 0.0105 → 0.021 | Increase the right mass. Successive x positions at speed minima peel away from a closed arc. The interval lifts the folds into depth. |
| [25 · Little Brother](25-little-brother.section.json) | Right mass 0.129 → 0.218 | Transfer mass to the smaller primary. A narrow connection between the slow turning arcs grows into a waist. |
| [26 · Twin Halos](26-twin-halos.section.json) | Right mass 0.5 → 0.205 | Redistribute an equal binary toward the left primary. The two families of rings at speed minima change their relative radii. |
| [27 · Polar Transit](27-polar-transit.section.json) | Elevation -5° → 13° | Raise the launch angle at constant speed. The inner rim of the upward equatorial crossings contracts as the probe approaches the orbital plane. |
| [28 · Copper Halo](28-copper-halo.section.json) | Elevation -5° → 9.55° | Steepen the launch in the triangle. The upward z = 0 crossing ring progressively fills in. Warmer points have greater vertical velocity. |
| [29 · Pinch Point](29-pinch-point.section.json) | Elevation -9° → 7.7° | Tilt the initial velocity upward. At maximum speed the waist of the height and velocity plot changes width and splits into bands. |
| [30 · Spiral Shell](30-spiral-shell.section.json) | Top mass 0.3256 → 0.33372 | Increase the top mass to deform the equatorial crossing rings. Their thickness and the narrow central spiral vary with the speed of passage. |
| [31 · Swan](31-swan.section.json) | Top mass 0.3256 → 0.33372 | Increase the upper mass. At minimum speed the horizontal radius and height trace loops that pinch into a narrow spine. |
| [32 · Twin Fans](32-twin-fans.section.json) | Top mass 0.15 → 0.52 | Transfer mass upward so the lower pair move relative to y = 0. Their two fans of crossing velocities change width and density. Color marks height. |
| [33 · Ribbons](33-ribbons.section.json) | Top mass 0.3256 → 0.33372 | Strengthen the top primary. Horizontal position and vertical velocity at speed minima form ribbons that merge, fold and separate. |
| [34 · Dragonfly](34-dragonfly.section.json) | Top mass 0.3256 → 0.33372 | At closest approach to the left primary, plot height and horizontal velocity. A small transfer of mass to the top primary splits the wings into loops. |
| [35 · Pearl Diver](35-pearl-diver.section.json) | Top mass 0.3256 → 0.33372 | Change the mass of the upper primary. Three consecutive vertical peaks form a string of beads. Color gives the interval between peaks. |
| [36 · Northern Lights](36-northern-lights.section.json) | Top mass 0.3256 → 0.33372 | Increase the top mass and sample velocity bearing and elevation at slow points. Ribbons cross as the launch explores different inclinations. |
| [37 · Fourfold](37-fourfold.section.json) | C 3.345 → 3.98 | Raise C in a rotating square of four equal masses. The shared cloud at speed minima pulls back into four separate shells. |
| [38 · Quadrant](38-quadrant.section.json) | Elevation 10° → 58° | Tilt four fans upward at constant launch speed. The crossings of z = 0.042 wind into four rosettes as routes between the wells disappear. |
| [39 · Petal Engine](39-petal-engine.section.json) | Elevation 4° → 62° | Launch from four passages and tilt the velocity upward. At maximum height the central loops separate and the outer petals curl around the corners. |
| [40 · Rose Window](40-rose-window.section.json) | Elevation 55° → 2° | Flatten the launch direction of four fans. Closest approaches to the barycenter open into a chain of petals. Color gives the vertical velocity. |
| [41 · Resonance Drift](41-resonance-drift.section.json) | Right mass 0.02 → 0.06<br>C 3.235 → 3.425 | Grow the secondary while raising C from 3.235 to 3.425 to retain confinement. The three-peak map shows how the relative size of the two lobes changes. |
| [42 · Glass Orrery](42-glass-orrery.section.json) | Top mass 0.3256 → 0.33372 | Increase the top mass. Three consecutive waiting times between speed minima trace loops that narrow into filaments and spread out again. Color follows the height of the second event. |
| [43 · Time Capsule](43-time-capsule.section.json) | Top mass 0.3256 → 0.33372 | Strengthen the upper mass. Three consecutive waiting times between vertical peaks produce a twisting tail and nested contours. |
| [44 · Iris](44-iris.section.json) | Top mass 0.3256 → 0.33372 | Increase the upper mass. At vertical peaks the horizontal velocity bands close into concentric rings. Both axes compress high speeds. |
| [45 · Corner Orbit](45-corner-orbit.section.json) | C 3.345 → 3.71 | Raise C for a narrow fan near the lower left mass. The diffuse cloud of upward z = 0 crossings breaks into narrow concentric arcs. |
| [46 · Loom](46-loom.section.json) | C 3.345 → 3.47 | Increase C to lift and reshape the rippling bands of local vertical angular momentum at speed minima. The horizontal axis is azimuth. |
| [47 · Iridescence](47-iridescence.section.json) | C 3.345 → 3.501 | Slow the initial launch. At speed minima the cloud of radius and height narrows toward a small set of folded curves. |
| [48 · Moon Gates](48-moon-gates.section.json) | C 3.345 → 3.765 | Raise C to slow the launch in one corner of the square. At speed minima the two openings in the vertical velocity distribution narrow and fill in. |

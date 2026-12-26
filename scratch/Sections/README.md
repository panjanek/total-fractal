# Gravity sections prototype

This experiment predates the [CLI section renderer](../../examples/sections/README.md).
Use it to inspect individual orbit diagnostics, the raw crossing records and the
finite-time growth estimates behind the original plots. For the animated recipe
catalogue and the four-primary model, use `tfractal section`.

C# integrates independent trajectories on the CPU in double precision. Python with NumPy and Pillow projects the event records. FFmpeg encodes the movies.

## Reproduce the results

Run from the repository root with .NET 8, Python 3, NumPy, Pillow and FFmpeg on PATH. The full run writes about 1.2 GB under `runs/sections`. Open the generated `runs/sections/index.html` locally. Its still images have coordinate readouts and arrow-key navigation. The [source HTML](index.html) is a template populated by `gallery.py`.

```powershell
dotnet build scratch/Sections -c Release
python scratch/Sections/experiment.py
python scratch/Sections/verify.py
python scratch/Sections/stills.py
python scratch/Sections/movies.py
python scratch/Sections/gallery.py
```

For a quick look at one long orbit, the following commands generate only the planar event stream, its diagnostics and a small set of preview plots in `binary-sample.png`. Blank cells in that diagnostic grid are projections without data in two dimensions.

```powershell
python scratch/Sections/experiment.py binary
python scratch/Sections/cloud.py binary
```

The recipes in [experiment.py](experiment.py) can be selected by name. For example, `python scratch/Sections/experiment.py slice ring` followed by `python scratch/Sections/movies.py crossing height` renders only the two moving sections. The energy sweep is the most expensive recipe, with 181 independent ensembles.

## Model

The probe is massless. Two circular primaries or three primaries in a prescribed equilateral Lagrange solution rotate with angular speed 1. Each pair is one unit apart, total GM is 1 and the origin is the barycenter. This makes the three-primary experiment a restricted four-body problem. The primaries follow their exact prescribed paths even if their configuration would be unstable to perturbations.

For position **q** and velocity **v** in rotating coordinates, define

```text
2Ω = x² + y² + 2 Σ mᵢ / |q − qᵢ|
a  = (x + 2 dy, y − 2 dx, 0) − Σ mᵢ (q − qᵢ) / |q − qᵢ|³
C  = 2Ω − |v|²
```

The Jacobi constant C is minus twice the rotating-frame energy. The probe's inertial energy can change because the sources move. All speeds and extrema in the gallery use the rotating frame.

* **Escape.** Launch inside a cylinder with radius and half-height 1.2. The code bounds 2Ω on each of 32,768 angular patches of its wall by using each midpoint distance at z = 0 minus half the arc length. Distance increases with |z|. On the lids every primary is at least 1.2 away. Require C minus the error tolerance to exceed this entire bound. The boundary would require negative squared speed. No wall force is applied.
* **Encounters.** Gravity is unsoftened. The step size scales with the shortest of one time unit, the crossing time of the nearest separation and each local gravitational time scale. For a Taylor position polynomial Σ aₖ tᵏ, Σ |aₖ| hᵏ over positive k bounds the distance traveled from the start at any instant within the numerical step. Subtract this from the initial separation to get a conservative clearance. Discard the whole flight before committing a step whose clearance reaches the guard. Reject a flight exceeding the Jacobi tolerance or bound checks. These are numerical safeguards, not a proof about the exact orbit.
* **Why avoid corrections?** A bounce changes the return map even if speed is preserved. Resetting speed or displacing the probe can move it to a different energy surface. In the equal binary the inner passage closes at C = 4, so a change of C can alter which parts of the section are reachable. Discarding close passes instead biases the sample toward survivors. Point density here is descriptive, not an estimate of capture probabilities.
* **Events.** An order-18 Taylor step supplies the positions and velocities for root finding. Each half-step brackets sign changes. Plane crossings also split at detected coordinate extrema to retain short excursions. A finite step can still miss a tangency or tightly spaced extrema. Speed extrema use v · a = 0 with a sign change. Exact rest requires every velocity component to vanish together. The near-rest view keeps local minima below 0.01.
* **Chaos.** The tangent solver differentiates the force recurrence and evolves an initial perturbation perpendicular to the velocity at fixed C. Only this perturbation is normalized. Log growth divided by elapsed time estimates a finite-time Lyapunov exponent. Positive growth over a finite interval is evidence for sensitivity, not a proof of asymptotic chaos.

## Findings on this machine

| Run | Time | Growth per unit time | Peak absolute Jacobi error | Conservative clearance |
| --- | ---: | ---: | ---: | ---: |
| Planar binary, mass fraction 0.02, C = 3.235 | 400,000 | 0.07601 | 3.32e-8 | 9.77e-6 |
| Regular planar comparison, same C | 120,000 | 0.000092 | 3.55e-13 | 0.332 |
| Spatial binary, same C | 45,000 | 0.01668 | 1.25e-11 | 0.0895 |
| Spatial triangle, C = 3.365 | 42,000 | 0.03243 | 3.57e-13 | 0.105 |
| Triangle with transfers, C = 3.405 | 78,000 | 0.03901 | 3.81e-7 | 2.31e-5 |

The planar orbit gave 241,697 velocity samples at x = 0 and 158,180 pairs of consecutive x maxima. Its smallest observed speed was 3.31e-7. The spatial transfer orbit had 62,325 of its 67,881 speed minima closest to the lower right mass, with only 1,455 near the lower left and 4,101 near the top. That uneven sampling is visible in the plot.

Halving the step factor from 0.13 to 0.065 changes individual chaotic trajectories. Over 120,000 units the planar growth rates were 0.0683 and 0.0718. The velocity clouds at x = 0 shared 86.7% of the mass in normalized 64 × 64 histograms. In the spatial triangle the position clouds at z = 0 shared 90.6% over 42,000 units. The metric sums the smaller fraction per bin and depends on resolution. These comparisons test the broad structure. Long trajectories, encounter rejections and fine features can differ with hardware and floating-point rounding.

## New experiments

```powershell
dotnet run -c Release --no-build --project scratch/Sections -- --out runs/sections/custom --mu .02 --c 3.235 --ids 100 --t 12000 --guard .000005 --tangent 1
python scratch/Sections/cloud.py custom
```

* `--mu` sets the right primary's mass. `--third` adds a top primary. The left mass is the remainder. `--dim 3` allows vertical motion. Use `--c` to choose C.
* `--ids` selects repeatable launch indices, or use `--n` with optional `--skip`. Launch positions lie on y = 0. The chosen C determines the speed. The generator skips forbidden starting points, so an ID can move when C or masses change.
* `--t` sets duration, `--step` sets the dimensionless step factor, `--guard` sets minimum allowed clearance and `--tol` sets maximum measured Jacobi error. Use `--tangent 1` for growth rates, `--save 0` for screening, and `--workers` for concurrency.
* For one orbit, `--planes 181 --axis x --low 0 --high .56` samples both directions across a family of planes. The movie divides both velocity coordinates by the allowed speed at (x, 0). The vertical sweep instead selects upward z crossings. The two rotations reuse recorded samples. The C sweep launches a fresh ensemble at each frame and holds C fixed throughout each flight.

### Files

Each run has a JSON report. The initial states, guards, rejected IDs and diagnostics use double precision. The little-endian event file consists of 40-byte records. Each stores a float64 time, six float32 values x, y, z, dx, dy, dz, then an int32 event code and an int32 trajectory ID. The reduced precision is used only for plotting. Each complete trajectory forms a contiguous time-ordered block. Parallel execution can reorder the blocks. Always form consecutive pairs within a single ID.

Absolute event codes 1–3 are zeros of x, y, z. Codes 4–6 are zeros of dx, dy, dz. Code 7 marks speed extrema, 8 marks radial extrema about the origin, and 9–11 mark radial extrema about the individual primaries. Positive codes indicate upward sign changes or minima. Negative codes indicate downward changes or maxima. The optional `.cuts` file starts with one int32 count per plane followed by six float32 values per crossing grouped by plane. See [cloud.py](cloud.py) for readers.

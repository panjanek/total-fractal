# Continuous dynamics in Total Fractal

This is a stand-alone rendering experiment for the CLI. The [original local gallery](../../runs/flows/gallery/index.html) contains 16 stills and six silent 480p30 clips. Open the generated index in a browser, choose a thumbnail or use the arrow keys. The first six studies have a Play button. Each study includes the commands used to make it.

The [second series](STUDIES.md) explores Rössler return maps, ABC sections, driven pendulum rotation numbers, energy exchange and binary scattering. For the production CLI versions of the double gyre, circular restricted three-body contact maps and Duffing oscillator, see the [flow guide](../../examples/flows/README.md).

## What worked

The [39-second preview](../../runs/flows/continuous-dynamics.mp4) plays the six clips in table order. To generate it with the gallery, run `python scratch/Flows/gallery.py --render --reel` with an ffmpeg build that includes drawtext and the Windows Segoe UI fonts.

| Start here | What to watch for | Animation control |
|---|---|---|
| [Double pendulum](../../runs/flows/gallery/pendulum.png) · [7 s](../../runs/flows/gallery/unfold.mp4) | A simple twist becomes a field of tight folds around the unstable upright start. The periodic angle colouring avoids artificial stripes at ±π. | Integration horizon 5 → 10.6 |
| [Double gyre](../../runs/flows/gallery/double-gyre.png) · [7 s](../../runs/flows/gallery/tides.mp4) | Forward and backward stretching pick out different ridges. Best combination of detail and smooth motion. | Start phase through one period |
| [Duffing](../../runs/flows/gallery/duffing.png) · [6 s](../../runs/flows/gallery/strobe.mp4) | A stroboscopic section folds into luminous strands. Especially cheap to animate once the samples are cached. | Sampling phase through one period |
| [Rotating binary](../../runs/flows/gallery/binary.png) · [6 s](../../runs/flows/gallery/binary-drift.mp4) | Zoom into an [outer spiral](../../runs/flows/gallery/spiral.png) or hold position fixed and [scan velocity](../../runs/flows/gallery/launch.png). | Mass fraction and launch velocity |
| [Hénon–Heiles](../../runs/flows/gallery/henon-heiles.png) · [6 s](../../runs/flows/gallery/islands.mp4) | The section shows closed curves, island chains and scattered returns side by side. Energy changes move the boundaries. The finite set of launches causes some flicker. | Energy 0.082 → 0.139 |
| [Lorenz](../../runs/flows/gallery/lorenz.png) · [7 s](../../runs/flows/gallery/wings.mp4) | The short terminal-state view has distinct bands. At time 12 [the endpoint](../../runs/flows/gallery/long.png) loses detail. [The mean](../../runs/flows/gallery/memory.png) preserves broad bands on exactly the same slice. | Offset of the initial y coordinate |

Also see the [damped capture basins](../../runs/flows/gallery/magnets.png) and their [detail](../../runs/flows/gallery/capture.png), [first inversion](../../runs/flows/gallery/first-flip.png), [three exit channels](../../runs/flows/gallery/exits.png), [bifurcation diagram](../../runs/flows/gallery/bifurcation.png) and [frequency–amplitude plane](../../runs/flows/gallery/stability.png). The last two are more useful for finding parameters than as video subjects. Thin bands alone are insufficient evidence of a mathematical fractal.

## Run it

From the repository root on Windows with .NET 8 and OpenGL 4.5, plus ffmpeg on PATH for video.

```powershell
dotnet build scratch/Flows -c Release -m:1 -p:UseSharedCompilation=false
$flow = '.\scratch\Flows\bin\Release\net8.0-windows\Flows.exe'
& $flow help
& $flow pendulum --ss 3
& $flow binary --plane 0,0,0,0,0,0,1,0,0,0,0,1 --view 0,0,1.42 --ss 3
& $flow section --params .114,0,0,0 --width 560 --orbits 144 --hits 20000 --palette ember
& $flow duffing --params .39,1.2,.15,0 --to-params .39,1.2,.15,1 --cycle --frames 180 --view 0,0,1.4 --out runs/flows/phase.mp4
```

[gallery.json](gallery.json) records every take. `python scratch/Flows/gallery.py --render` builds the program, renders missing media to `runs/flows/gallery` and assembles the local HTML using only Python's standard library. Use `--stills` to skip video, `--force` to regenerate everything after a shader change, or no options to rebuild just the index from existing media. The whole gallery directory is portable. The repository ignores `runs/`.

- `--view cx,cy,halfHeight` uses equal world units on both axes except for the bifurcation diagram. Image y increases upwards. Default size is 854×480.
- Fields accept `--time` in simulation units, `--dt` for the step or step cap and `--ss N` for N² subpixel trajectories. The last step lands on the requested time. A movie recomputes each initial-condition field independently.
- For binary, pendulum, magnets and Lorenz, `--plane` takes three four-vectors concatenated as 12 numbers. Each pixel (u,v) starts at **origin + u U + v V**. This overrides the default initial state, including initial-velocity parameters. State order is (x,y,vx,vy), (θ₁,θ₂,ω₁,ω₂) or (x,y,z,unused). The binary example above scans (vx,vy).
- Sections take `--orbits`, `--hits` per orbit, `--palette` and `--exposure`. Duffing also accepts `--warmup` in periods. Keep seeds and exposure fixed over a take.
- `--frames` above one selects H.264. `--fps` defaults to 30. Interpolate `--params` to `--to-params`, or `--time` to `--to-time`. `--cycle` omits the duplicate endpoint for a periodic variable, while `--loop` makes a cosine out-and-back. `--repeat` times identical renders in one process.

## Systems and observables

All values are dimensionless. The four slots below give the order of `--params`. Run `help` for defaults.

| Preset | Parameters in order | Calculation |
|---|---|---|
| `pendulum`, `flip` | m₂/(m₁+m₂), L₂, initial ω₂, display | Point masses and rigid massless rods, g = L₁ = 1. Both angles are absolute from downward. RK4 solves the coupled accelerations at each stage. Display 0 or 2 colours the final angles. Display 1 interpolates the first ±π crossing of the second arm and distinguishes direction. |
| `binary` | μ, vx₀, vy₀, absorbing radius | Circular restricted three-body problem in a co-rotating frame. Masses 1−μ and μ are fixed at (−μ,0) and (1−μ,0). Unit separation and angular rate. RK4 shrinks the step as r³ᐟ² near each body. A chord–disc intersection estimates first impact. Radius 4 is an exit criterion, with no claim of permanent escape. |
| `magnets` | linear drag, softening height, spring, vx₀ | Three equal softened wells on a unit equilateral layout. Potential k‖r‖²/2 − Σᵢ(‖r−mᵢ‖²+h²)⁻¹ᐟ². On a boundary of nearest wells every distance is at least √3/2. Once energy falls below −3/√(3/4+h²), dissipation prevents switching. This gives a conservative capture test. It is an idealised attraction model. |
| `lorenz` | ρ, y offset, y slope, display | σ = 10, β = 8/3. Scan x₀,z₀ with y₀ = offset + slope × x₀. Display 0 uses terminal x, display 1 uses the RK4 integral of x divided by elapsed time, with twice the colour gain. Sign selects the ramp. |
| `gyre` | excursion ε, stream amplitude A, period, start phase in turns | Stream function A sin(πf) sin(πy), f = x + ε sin(phase) x(x−2). Advance position and the 2×2 flow derivative Y with RK4 from identity. Colour the forward and backward values of log σₘₐₓ(Y) / T. |
| `section`, `exits` | energy, 0, 0, 0 | Hénon–Heiles H = (pₓ²+pᵧ²+x²+y²)/2 + x²y − y³/3. Start at x = 0 and solve the energy constraint for positive pₓ. Below 1/6, use double precision, a symmetric fourth-order splitting and cubic Hermite interpolation for each positive crossing. Above the saddle, `exits` uses GPU velocity Verlet to classify the channel and time at radius 3. |
| `duffing`, `fork` | drive amplitude or half-range, angular frequency, drag, phase in turns | x″ = x − x³ − δx′ + A cos(ωt). Round up to an integer number of RK4 steps per period. Store phase-zero samples, then advance only the offset requested. `fork` varies A across columns about view.cx and plots x vertically. |
| `stability` | drag, x₀, v₀, warmup fraction | Scan ω and A. Advance a tangent to Duffing's state, renormalise every eight steps and average log growth per unit time after warmup. This estimates finite-time growth along one tangent. |

A Poincaré section can depend strongly on the launches. A single orbit samples only its accessible component. The bounded Hénon–Heiles section launches on **both** pᵧ = 0 and y = 0, including both signs of pᵧ. Restricting the second line to positive momenta left conspicuous empty islands. Brightness counts visits under this sampling rule. It has no universal probability interpretation.

## Measurements and checks

On this Intel Arc 140T, a 320×180 Lorenz grid with 400 RK4 steps took **4.2 ms** in a warm GPU render including readback. A vectorised NumPy float64 reference took **893 ms** to integrate. These are different precisions and implementations. The GPU measurements exclude process startup, context creation and encoding. The sign of x agreed for all 56,954 pixels whose red and blue bytes differed by more than six. NumPy is useful for independent checks. C# and compute shaders are the practical choice for animation.

The table compares 320×180 single-sample images at h and h/2. A changed pixel has any channel differing by more than 24 out of 255. This measures **image sensitivity**, including quantisation and palette effects. It cannot certify individual trajectories.

| Field | h | Changed |
|---|---:|---:|
| Double gyre, T = 17 | 0.08 | 0.000% |
| Double pendulum, T = 10 | 0.016 | 0.000% |
| Binary, T = 10 | 0.012 | 0.010% |
| Three wells, T = 55 | 0.012 | 0.045% |
| First inversion, T = 28 | 0.016 | 0.162% |
| Lorenz endpoint, T = 3.32 | 0.006 | 0.014% |
| Lorenz endpoint, T = 12 | 0.006 | 24.16% |
| Lorenz mean, T = 12 | 0.006 | 4.37% |
| Hénon–Heiles exits, T = 65 | 0.02 | 3.92% |
| Duffing stability, T = 360 | 0.06 | 22.91% |

Over 288,000 section crossings at energy 0.114, halving h from 0.06 to 0.03 reduced maximum absolute energy error from 4.43×10⁻⁷ to 2.76×10⁻⁸. That factor of 16 is consistent with the fourth-order splitting. Check the distributions and conserved quantities of long chaotic sections because exact point sequences can diverge.

The six 480p clips took about 4 s (Duffing), 28 s (Lorenz), 34 s (binary), 39 s (gyre), 54 s (pendulum) and 81 s (Hénon–Heiles) including encoding. Different widths and sampling budgets limit comparisons across the examples. The high-quality stability still alone took about 19 s. A 4K take needs a fresh budget.

Run `python scratch/Flows/check.py` with NumPy and Pillow to repeat the comparison, and `python scratch/Flows/check.py --movies` with ffmpeg and ffprobe for full frame decodes and adjacent-frame changes. Long sensitive runs can vary with hardware. Large steps, close passes, almost tangential crossings and extreme parameter choices deserve explicit convergence tests.

## Recommended CLI design

1. **Start with a separate `tfractal flow` command** and a typed flow recipe. Keep the existing map formats intact. [MapFamily](../../src/TotalFractal.Core/Model/MapFamily.cs), [CoefficientPlane](../../src/TotalFractal.Core/Model/CoefficientPlane.cs), [TakeResolver](../../src/TotalFractal.Cli/Recipes/TakeResolver.cs) and [PathFile](../../src/TotalFractal.Cli/Paths/PathFile.cs) assume polynomial coefficients in several places. Even registering another [ViewMode](../../src/TotalFractal.Cli/Modes/ViewMode.cs) leaves those checks in place. A flow needs state, physical parameters, units of time, and an observation rule. Give those names and validate them by system.
2. **Implement fields first.** Give each system a right-hand side and state layout. Compile one shader per system, integrator and observable. Keep the camera, initial-state basis, parameter values and horizon in uniforms. Generalise the affine geometry of coefficient planes to state and parameter slices, with explicit scale factors for unlike units. Use [PlaneRenderer](../../src/TotalFractal.Core/Rendering/PlaneRenderer.cs) as the tiled gather model. Budget by right-hand-side evaluations and measured tile time. Keep `dt` independent of horizon and video fps.
3. **Implement sections as a second renderer.** Share an event interface for a signed plane with direction, a derivative zero for extrema, and a drive clock. Interpolate crossings and reject grazing duplicates. Store launch rule, transient, hit count and maximum elapsed time. There is no fixed number of hits per integration step. Reuse the fixed-point histogram design of [OrbitDensityRenderer](../../src/TotalFractal.Core/Rendering/OrbitDensityRenderer.cs). This prototype already uses [orbits_resolve.comp](../../src/TotalFractal.Core/Shaders/orbits_resolve.comp) directly. Cache samples for phase sweeps. Use CPU double precision for long conservative runs until a GPU integrator matches an energy and section-density test.
4. **Share the output path.** The scratchpad already uses OffscreenContext, ComputeProgram, ShaderStorageBuffer, embedded palettes, CliArgs, ScreenshotWriter, BufferPool and FfmpegSink unchanged. Extract the frame loop of [FramesCommand](../../src/TotalFractal.Cli/Commands/FramesCommand.cs) behind a frame-index callback to share resumable PNGs and video. Then reuse camera paths, profiles, retiming and reels. Add explicit flow frame data to bakes if integration with `take` becomes worthwhile. Separate physical time from playback time and include solver settings in the bake hash.
5. **Score for coherent detail.** Compare thumbnails at two resolutions, two step sizes and nearby parameter values. Penalise features that disappear after downsampling, high disagreement under step refinement and excessive frame changes. For sections, track occupied area and density quantiles across the take. The existing polynomial escape score and cycle census answer different questions.

## Further experiments

| System | Plot to try | What to animate |
|---|---|---|
| Rössler flow | Consecutive maxima (zₙ,zₙ₊₁), with colour for elapsed return time | Sweep the z feedback parameter |
| ABC flow in a periodic cube | Positive crossings of a fixed z plane modulo 2π | Move the plane through the cube or vary one amplitude |
| Driven single pendulum | Mean turns per drive cycle over amplitude and frequency, with separate colours for rotation direction | Damping or a steady torque |
| Two coupled nonlinear oscillators | The fraction of time one oscillator holds most of the energy | Coupling and total energy |
| Binary gravity revisited | Launch angle versus speed, with outgoing direction and time delay on a finite exit circle | Mass fraction or launch radius |

For a common extra observable, try integrating speed or fractional powers of velocity components in both time directions. Compare the ridges of that path integral with the stretching field on the double gyre. Another option is a first-return-time field over Hénon–Heiles launches, which preserves the arrangement of initial conditions while measuring how long a return takes.

# Returns and resonances

[Watch all five systems](../../runs/flows2/returns-and-resonances.mp4) · [Browse 20 stills and six films](../../runs/flows2/gallery/index.html) · [Comparison sheet](../../runs/flows2/studies.png)

These experiments extend the standalone `scratch/Flows` program. The [production flow command](../../examples/flows/README.md) keeps its existing systems. The media links work locally after rendering.

## What stood out

| System | Best view | What to watch |
|---|---|---|
| Rössler | [Consecutive maxima](../../runs/flows2/gallery/return.mp4) and [three returns apart](../../runs/flows2/gallery/rossler.mp4) | The single-parameter arch becomes a folded surface when feedback is a third coordinate. The longer lag creates more overlapping folds. |
| ABC flow | [Moving section](../../runs/flows2/gallery/abc.mp4) | Rings in regular islands stay distinct as the section moves. The surrounding scattered points are more sensitive to sampling. |
| Coupled oscillators | [Time sweep](../../runs/flows2/gallery/oscillators.mp4) | At first only a few bands appear. Further out, the bands split faster. The central diagonals stay fixed. |
| Driven pendulum | [Changing damping](../../runs/flows2/gallery/pendulum.mp4) | A steady bias and a wide force range reveal interlocking regions of nearly integer rotation. Compare [weak bias](../../runs/flows2/gallery/plumes.png) and [strong damping](../../runs/flows2/gallery/stairs.png). |
| Gravitational scattering | [Changing mass and launch speed](../../runs/flows2/gallery/scattering.mp4) | Long encounters form nested curves while the broad regions change smoothly. [Deflection alone](../../runs/flows2/gallery/deflection.png) and [delay alone](../../runs/flows2/gallery/delay.png) help interpret the combined colours. |

**My picks for the CLI** are the coupled oscillators for smooth, inexpensive animation and scattering for fine detail. Both fit the per-pixel renderer. For a second point renderer, Rössler could share the density pass used by Duffing. Keep the extra coordinate so the camera can rotate a fixed sample set. ABC needs either a trajectory cache or a separate integration for each slice. The pendulum would benefit from a legend and a diagnostic showing how much the rotation estimate changes when the averaging window doubles.

## Reproduce the gallery

Run from the repository root on Windows with .NET 8, OpenGL 4.5, Python 3 and ffmpeg on PATH. The labelled reel and sheet use ffmpeg with drawtext, Segoe UI and Consolas. The checks use NumPy, Pillow and ffprobe.

```powershell
python scratch/Flows/gallery.py --series 2 --render --stills
python scratch/Flows/gallery.py --series 2 --render --reel
python scratch/Flows/check.py --studies
python scratch/Flows/check.py --studies --movies
```

The [manifest](studies.json) records every command. `--render` reuses existing files. Use `--force` to replace them after editing a shader. The five-system reel is 38 seconds. The extra eight-second film shows the immediate Rössler return. All films are silent, 854×480 at 30 fps. Left and right arrows browse the gallery. Use the Play button to switch between stills and films.

For individual experiments, build the scratchpad once. The general options are in the [original notes](README.md#run-it).

```powershell
dotnet build scratch/Flows -c Release -m:1 -p:UseSharedCompilation=false
$f = '.\scratch\Flows\bin\Release\net8.0-windows\Flows.exe'
& $f rossler --params .2,.2,6.1,2.1 --variant 5 --view 8.3,8.3,8.35 --spin .14 --out runs/returns.png
& $f abc --variant 1 --params 1,1,1,.125 --out runs/islands.png
& $f exchange --params 1,.17,1,0 --time 20 --view 0,0,1.9 --out runs/energy.png
& $f rotation --time 42 --params .36,.78,.5,0 --variant 5 --view .88,4.2,4.2 --xscale .085 --out runs/locks.png
& $f scattering --params .31,.84,.05,0 --variant 1 --view -.36,-.24,1.38 --out runs/flyby.png
```

## How to read the plots

The two point plots use [Clouds.cs](Clouds.cs) and [clouds.glsl](clouds.glsl). A compute pass stores samples, another deposits bilinear weights and colour sums, and a final pass maps density to brightness. The cache holds at most 8 million four-float records. Changing just the camera or the section height reuses the same trajectories. The other three plots integrate independently at every subpixel. For these use `--ss N` to average N×N samples.

### Rössler attractor

[Rössler shader](rossler.glsl) · `--params a,b,c,halfRange`

The equations are x′ = −y−z, y′ = x+ay and z′ = b+z(x−c). Each launch uses a fixed c. A nonzero half-range distributes c uniformly about the centre. We detect a local maximum at a positive-to-negative derivative crossing and interpolate the peak with a cubic Hermite segment. Each orbit skips `--warmup` peaks (36 by default) and contributes up to `--hits` pairs. Integration stops on divergence or exhaustion of the time budget.

* `--variant 0` plots consecutive z maxima. Variants 1 and 2 use x and y. Colour records time per return. Variant 3 plots the time interval vertically against the previous z peak.
* Variants 4 and 5 use z and x respectively with colour set by c. `--lag` selects 1 through 4 returns between peaks.
* `--spin` and `--to-spin` rotate the projection about the vertical axis in turns. Depth scales linearly with c. The film moves the camera over a parameter family. The individual solutions have constant feedback throughout.

### ABC flow

[ABC shader](abc.glsl) · `--params A,B,C,sectionTurns`

The velocity components are A sin z + C cos y, B sin x + A cos z and C sin y + B cos x. All coordinates wrap at 2π. We seed deterministic points across the cube. Here `--hits` sets the number of stored positions per trajectory, spaced four RK4 steps apart. Each segment that straddles the chosen plane gets a cubic Hermite crossing estimate. A segment that touches the plane and returns to the same side can miss a grazing pair.

Variant 0 selects positive crossings and colours by mean vertical drift. Variant 2 selects negative crossings. Variants 1, 3, 4 and 5 keep both directions and colour by direction, seed index, absolute normal speed or cyclic seed colour. The horizontal repeat in a widescreen view comes from tiling the periodic cell.

The stills use a single plane. The film integrates five nearby section samples over `--thickness .0038` turns per frame. The mean absolute change in decoded 8-bit luma between adjacent frames fell from 28.74 to 23.31 on this render. This also softens fast-moving fine detail.

### Two coupled oscillators

[Energy shader](exchange.glsl) · `--params coupling,beta,omega2,display`

The conserved Hamiltonian for the chosen model is

```text
H = (v1² + v2² + x1² + omega2² x2²)/2 + beta (x1⁴ + x2⁴)/4 + coupling x1² x2²/2.
```

A fourth-order symmetric composition of velocity Verlet steps advances the state. Each oscillator receives half of the interaction energy for the purpose of the plot. The default plane starts at rest with the two displacements as axes. `--plane` takes an origin and two directions in (x₁,x₂,v₁,v₂) order.

Display 0 shows the second oscillator’s energy divided by initial total energy at the horizon. Display 1 measures the fraction of time it leads, with a smooth comparison near equality. Display 2 averages the energy fraction. Display 3 shows the largest absolute change in that fraction from its initial value. At exact zero energy the fraction is undefined. The shader floors the denominator to keep the centre finite.

### Driven single pendulum

[Rotation shader](rotation.glsl) · `--params damping,torque,discardFraction,initialPhaseTurns`

Each pixel starts at rest at θ = 0 and integrates θ″ + damping θ′ + sin θ = torque + A cos(ωt + phase). The horizontal coordinate is angular frequency ω, the vertical coordinate amplitude A. `--xscale` multiplies the horizontal displacement from the view centre. The gallery spans approximately ω = 0.235 to 1.525 and A = 0 to 8.4. The shader masks frequencies below 0.15 and negative amplitudes.

Here `--time` counts whole drive periods. The solver rounds the substeps up to fit each period and keeps the net angle change before wrapping. We discard the first 21 of 42 periods, then divide net turns by the remaining period count. Variant 5 repeats teal, orange, cream and violet for positive integers. Red marks negative motion. Near zero, colour depends on total angular travel. Brightness also reflects proximity to an integer and cycle-to-cycle variation. Variants 0–4 are alternative colour tests.

The rotation number is a finite-window estimate from one start. Multiple stable rotations may coexist. Thin boundaries may move with the initial drive phase or integration step.

### Binary scattering

[Scattering shader](scattering.glsl) · `--params massFraction,speedOrOffset,softening,display`

The primaries move on circular orbits at unit separation and unit angular velocity. Total GM is one. Particles start on a circle of radius 4 with inertial velocity along heading α and signed impact parameter b. In rotating coordinates RK4 includes the Coriolis and centrifugal terms. Each primary uses softened attraction proportional to −r/(|r|² + softening²)³ᐟ² and the step shrinks on close approach.

At the first outward crossing, we interpolate the exit, transform the velocity to the inertial frame and subtract the incoming heading. Delay is the elapsed time minus the free chord time 2√(16−b²)/speed. These measurements refer to a finite circle. A particle that remains inside at the cutoff could still escape later.

Displays 0, 1 and 2 plot combined deflection and delay, deflection alone or delay alone. Add 3 to put entry speed on the vertical axis and hold b fixed at the second parameter. `--variant 1` uses the cyclic blue, cream and coral ramp.

## Numerical checks

For each case, `check.py --studies` compares a 320×180 render with one at half the stated step. Field tests use one sample per pixel. The ABC comparison doubles the segment count to preserve elapsed time. The last column compares the RGB averages in complete 8×8 blocks. These are image consistency checks. They do not establish trajectory accuracy, infinite-time stability or fractal dimension.

| Study | Step | Pixels with any channel changing by more than 24/255 | Block correlation |
|---|---:|---:|---:|
| Rössler, third return | .024 | 0.58% | 1.0000 |
| ABC section | .071 | 9.72% | .9987 |
| Oscillators at time 20 | .025 | 0.00% | 1.0000 |
| Pendulum, damping .36 | .060 | 11.34% | .9991 |
| Scattering | .016 | 0.19% | .9999 |
| Binary time delay | .016 | 0.66% | .9996 |
| Pendulum, weak bias | .060 | 6.26% | .9971 |
| Detuned oscillators | .025 | 0.14% | 1.0000 |

On the Intel Arc 140T the eight-second Rössler third-return and ABC films took about 9 seconds each, including encoding. The oscillator film took 21 seconds. The seven-second scattering and pendulum films took 58 and 93 seconds. Resolution, sampling and integration budgets differ between plots.

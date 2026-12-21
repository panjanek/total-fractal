# Extended sections

Each film is 30 seconds at 1920 × 1080 and 30 fps. The 23 spatial plots turn at constant speed about the vertical axis as the camera approaches or retreats. Swallowtail, Rising Tide and Quadrant have two plot coordinates and a fixed view. Each physical sweep extends the range used in the [evolution catalogue](../evolution/README.md).

## Render

Run from the repository root with .NET 8, Python and FFmpeg on PATH. The batch helper uses only the Python standard library. Choose a separate folder for each catalogue because they share filenames.

```powershell
dotnet build src/TotalFractal.Cli -c Release
python examples/sections/render.py --extended --out runs/extended-films --workers 14
python examples/sections/render.py --extended --out runs/extended-films --index
```

Add `--ids 11,34,42` to select films or `--stills` to render posters. The HTML gallery includes the physical sweep, camera settings and complete recipe for each film. If you have a complete set, use `--index` to rebuild only the gallery. Cached events live under `runs/long/cache`. The cache for the whole catalogue takes several GB.

This command renders one film and saves the selected poster frame as a PNG.

```powershell
$cli = ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe"
& $cli section examples/sections/extended/11-silk-curtain.section.json --cache runs/long/cache --workers 14 --crf 14 --profile --video runs/silk.mp4 --poster runs/silk.png
```

## Choosing a shot

The masses below are fractions of the total. C is the Jacobi constant. Launch elevation is an offset in degrees. The camera angles are independent of the launch angles.

| Film | Physical sweep | Camera yaw | Zoom | Blend and palette |
| --- | --- | --- | --- | --- |
| [01 · Solar Lace](01-solar-lace.section.json) | C 3.2296 → 3.383 | 32° → -20° | 0.9× → 1.65× | heat / ember |
| [03 · Swallowtail](03-swallowtail.section.json) | C 3.2295 → 3.47 | Fixed | Fixed | density / prism |
| [04 · Shifting Crests](04-shifting-crests.section.json) | C 3.2296 → 3.383 | -46° → 45° | 0.88× → 1.29× | density / prism |
| [05 · Return Clock](05-return-clock.section.json) | C 3.2296 → 3.383 | 32° → -43° | 0.91× → 1.225× | density / prism |
| [09 · Long Passage](09-long-passage.section.json) | Top mass 0.168 → 0.576 | -40° → 46° | 0.95× → 0.79× | heat / ember |
| [10 · Spin Compass](10-spin-compass.section.json) | Top mass 0.325 → 0.33428 | -51° → 48° | 0.81× → 1.047× | density / aqua |
| [11 · Silk Curtain](11-silk-curtain.section.json) | Top mass 0.325 → 0.33428 | -32° → 31° | 0.77× → 0.93× | density / prism |
| [14 · Rising Tide](14-rising-tide.section.json) | Top mass 0.33428 → 0.325 | Fixed | Fixed | density / lagoon |
| [15 · Breathing Trinity](15-breathing-trinity.section.json) | C 3.365 → 4.14 | 40° → -42° | 1× → 1.292× | density / prism |
| [17 · Night Moth](17-night-moth.section.json) | Right mass 0.0065 → 0.0211 | -27° → 23° | 1.41× → 0.8× | density / prism |
| [20 · Folded Time](20-folded-time.section.json) | Right mass 0.0065 → 0.0211 | 47° → -51° | 1.21× → 0.88× | density / prism |
| [23 · Slow Echo](23-slow-echo.section.json) | Right mass 0.0065 → 0.0211 | -25° → 35° | 1.18× → 0.82× | density / prism |
| [24 · Orbital Knot](24-orbital-knot.section.json) | Right mass 0.0065 → 0.0211 | -54° → 39° | 1.22× → 0.93× | density / lagoon |
| [25 · Little Brother](25-little-brother.section.json) | Right mass 0.095 → 0.233 | 25° → -30° | 0.91× → 1.06× | heat / ember |
| [27 · Polar Transit](27-polar-transit.section.json) | Launch elevation -10° → 16° | -36° → 27° | 1.142× → 0.91× | density / lagoon |
| [30 · Spiral Shell](30-spiral-shell.section.json) | Top mass 0.325 → 0.33428 | -34° → 32° | 1.04× → 0.84× | density / ice |
| [31 · Swan](31-swan.section.json) | Top mass 0.325 → 0.33428 | 39° → -50° | 0.93× → 0.8× | density / prism |
| [33 · Ribbons](33-ribbons.section.json) | Top mass 0.325 → 0.33428 | -53° → 60° | 0.99× → 0.79× | density / prism |
| [34 · Dragonfly](34-dragonfly.section.json) | Top mass 0.325 → 0.33428 | -31° → 27° | 0.97× → 0.765× | density / orchid |
| [38 · Quadrant](38-quadrant.section.json) | Launch elevation 6° → 70° | Fixed | Fixed | heat / ember |
| [39 · Petal Engine](39-petal-engine.section.json) | Launch elevation 1° → 73° | 42° → -38° | 0.9× → 1.13× | density / orchid |
| [40 · Rose Window](40-rose-window.section.json) | Launch elevation 68° → -6° | -36° → 32° | 1.318× → 0.98× | density / prism |
| [41 · Resonance Drift](41-resonance-drift.section.json) | Right mass 0.017 → 0.076, C 3.235 → 3.51 | -38° → 56° | 1.11× → 1.278× | density / lagoon |
| [42 · Glass Orrery](42-glass-orrery.section.json) | Top mass 0.325 → 0.33428 | -53° → 68° | 0.97× → 1.196× | density / prism |
| [43 · Time Capsule](43-time-capsule.section.json) | Top mass 0.325 → 0.33428 | 51° → -47° | 1.225× → 0.973× | density / ice |
| [44 · Iris](44-iris.section.json) | Top mass 0.325 → 0.33428 | -42° → 37° | 1.04× → 0.835× | density / prism |

## Sampling and camera controls

- **Trajectories.** Each parameter value uses six launch directions or six generated starts. The three square studies use the original 380 angular intervals per corner and six launches within each interval, giving 9,120 short flights across four corners. This retains the full circle of directions that traces the fine petals. The other films use six much longer flights. Each flight has a fixed field and energy.
- **Physical samples.** `samples` sets the number of integrations along a windowed sweep independently of video length. For example, Silk Curtain samples 451 parameter values including both endpoints. Frame `i` of 900 uses a window centered at `450 i / 899`. The normalized Hann weights vary continuously with that fractional position. The renderer projects each event through the current camera and accumulates the result before tone mapping. There is no matching of individual particles across simulations. A count of zero uses the original one sample per frame. An explicit count requires linear or eased motion with at least two frames.
- **Window.** The radius is measured in physical samples. At an integer center a radius of 10 includes up to 21 samples. Between centers it includes up to 22. The window is truncated and normalized at the ends. Higher radii reduce grain at the cost of averaging over a wider parameter interval. For an exact single-parameter still, override both `--samples 0 --window 0` and disable interlacing in a copy of the recipe if enabled.
- **Launch coverage.** `interlace` staggers a fan by a fraction of its angular spacing at successive parameter values. For a seeded volume it advances the launch IDs by one group instead. This increases coverage in the moving window. The same absolute parameters and launches are used when rendering a fragment.
- **Close approaches.** `retries` bounds the number of replacements per rejected flight. A fan tries a nearby heading from the original position. A generated volume uses the next reserved launch ID in a disjoint range. Every attempt uses the same energy. An unsafe trajectory contributes no partial events. The guard and Jacobi tolerance still apply. The resulting density depends on sampling and survival.
- **Projection.** `fitAxes` fits the horizontal range relative to the vertical range before applying yaw and pitch. The final orthographic projection uses one pixel scale for both axes. This matters when one axis spans hundredths and another spans units, as in Dragonfly. Zoom changes linearly while the camera pitch stays fixed.
- **Blending.** The [density guide](../density/README.md) explains the normalized splats, exposure and performance. In `density` mode event color identifies layers while brightness shows projected density. In `heat` mode both follow density.

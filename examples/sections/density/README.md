# Drawing dense Poincaré sections

These three 1920 × 1080 recipes keep the parameter sweeps, camera paths, integration times and 21-sample smoothing windows of the [evolution films](../evolution/README.md). At each parameter value, six trajectories start at the same position with the same Jacobi constant and slightly different velocity directions. A very narrow fan keeps fine folds visible. It can produce correlated samples, particularly on regular orbits.

| Recipe | Frame | Launch fan | Blend | Gain | Size |
| --- | ---: | ---: | --- | ---: | ---: |
| [Silk Curtain](11-silk-curtain.section.json) | 341 | 0.024° | density, prism | 18 | 1.15 |
| [Dragonfly](34-dragonfly.section.json) | 276 | 0.024° | density, orchid | 12 | 1.15 |
| [Moon Gates](48-moon-gates.section.json) | 139 | 0.045° | heat, ember | 9 | 1.26 |

From the repository root, render a still, reuse the same events for a different color treatment, then make the film and a lossless poster.

```powershell
dotnet build src/TotalFractal.Cli -c Release
$cli = ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe"
$file = "examples/sections/density/11-silk-curtain.section.json"
& $cli section $file --cache runs/density/cache --frame 341 --out runs/silk.png --profile
& $cli section $file --cache runs/density/cache --frame 341 --blend heat --palette ember --out runs/silk-heat.png
& $cli section $file --cache runs/density/cache --video runs/silk.mp4 --poster runs/silk-poster.png --crf 14 --workers 14 --profile
```

## Choosing a blend

- **additive** is the original default. Every event adds colored light with a fine Gaussian core and a faint halo. The renderer compresses each channel separately using `1 − exp(−channel)`. All three channels approach white in crowded regions.
- **density** keeps the palette tied to the event coordinate. For Silk Curtain and Dragonfly, that coordinate is *y*. The renderer sums weighted colors and a separate weight per pixel. It normalizes the mixed hue by its brightest channel, sets brightness from weight and gently whitens the brightest ridges. Use this to distinguish overlapping layers.
- **heat** uses the weight alone for both palette position and brightness. It ignores `color` and `range` when plotting. Try `ember` for purple, pink, amber and ivory in order of increasing density, or `white` for brightness alone. This is the density of visible events projected onto the screen. A tilted sheet can look brighter edge-on. The values depend on selection, sampling and projection.

Both new modes spread each event over a small Gaussian centered at its fractional pixel position. The kernel sums to one before clipping at image edges. Its standard deviation in pixels is `max(0.48, 0.45 × size × height / 720)`, about 0.78 px for Silk Curtain at 1080p. A larger `size` smooths sparse areas and softens fine lines. It keeps the total deposited weight per point constant.

The accumulator includes the normalized temporal weights. For accumulated weight *D*, the renderer computes `x = gain × (height / 720)² × D` and light level `x^0.75 / (1 + x^0.75)`. The area factor compensates for changing resolution at fixed framing. Hold gain constant across frames to avoid flicker from automatic exposure. When doubling the number of comparable trajectories, start by halving gain. Changing the smoothing window alone does not require that adjustment.

## Performance

`--profile` reports mean visible point contributions per rendered frame before temporal weighting. A frame in the middle of these films draws from 21 parameter values, with fewer at the ends. Adjacent frames reuse most of the same events. The sampling timer includes integration or cache reads. Drawing includes projection, splatting and converting the image to bytes. Both timers exclude writing the PNG and sending frames to FFmpeg.

At these settings, each event visits at most 6 × 6 pixels. Doubling the number of points roughly doubles the splat work. The final pass scales with image area. Both new modes use four floats per pixel, about 7.9 MiB more than the original RGB buffer at 1080p. Keep the event cache for color, exposure and camera experiments.

### Measuring the cost

On an Intel Core Ultra 7 265H, three runs of Silk Curtain frames 300–359 gave the following drawing times. All runs used the Release build, cached events, 1080p, size 1.15 and 14 workers with H.264 encoding active. The machine slowed down during the benchmark. Compare modes within a run.

| Blend | Points/frame | Run 1 | Run 2 | Run 3 |
| --- | ---: | ---: | ---: | ---: |
| Additive, one trajectory | 107,445 | 25 ms | 48 ms | 48 ms |
| Additive, six | 644,674 | 130 ms | 161 ms | 267 ms |
| Density, six | 644,674 | 81 ms | 77 ms | 159 ms |
| Heat, six | 644,674 | 76 ms | 83 ms | 167 ms |

The new Gaussian uses precomputed horizontal and vertical weights and a smaller footprint. In these runs density saved 38–52% of drawing time at the same point count. Extra trajectories still increase integration time. To repeat the comparison, use the commands below after filling the cache with the full film.

```powershell
$common = @("section", $file, "--cache", "runs/density/cache", "--start", "300", "--end", "360", "--profile", "--workers", "14", "--crf", "14")
& $cli @common --blend additive --gain 12.24 --video runs/silk-additive.mp4
& $cli @common --blend density --video runs/silk-density.mp4
& $cli @common --blend heat --palette ember --video runs/silk-heat.mp4
```

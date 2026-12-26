# Rounded tables and moving disks

These are the original experiments behind [Billiards in Motion](../../studies/BilliardFilm/README.md).
They include several studies outside the film and a comparison of three disk sizes.
The prototype links [the film's rounded-wall solver](../../studies/BilliardFilm/Geometry.cs)
and [the CLI billiard renderer](../../src/TotalFractal.Cli/Billiards). Use the standalone
executable below for these recipes. For `.billiard.json` files, use the
[CLI guide](../../examples/billiards/README.md).

## Render stills

Use the .NET 8 SDK on Windows. Run from the repository root in PowerShell.
Each `proof` command takes a recipe list, an output directory, a width divisible
by 32, and one or more times from 0 to 1. The suffix on each PNG is the zero-based
index of the requested time.

```powershell
dotnet build scratch/Billiards -c Release
$lab = 'scratch/Billiards/bin/Release/net8.0-windows/Billiards.exe'
$out = 'runs/billiards-lab'
& $lab check
foreach ($set in 'surfaces','maps','section') {
    & $lab proof "scratch/Billiards/$set.json" "$out/stills" 640 0 .5 1
}
```

| Recipe list | Measurements |
|---|---|
| [Surfaces](surfaces.json) | Box Bloom and Velvet Knot use the centroid and mean tangential speed of three impacts. Glass Marble uses one displacement and a later speed. Turning Star uses two flights and the middle speed. Soft Lantern records a midpoint. Glass Stairs records three boundary coordinates. |
| [Maps](maps.json) | Undertow shows tangential speed after six impacts. Pearl measures sensitivity to launch angle in both directions. Ripple and Loom count flat hits before reaching a curve. |
| [Section](section.json) | Citadel plots horizontal position against horizontal velocity at y = 0. Low finite-time growth gives brighter points. Stills use a single exposure. The original film loop blends five frames and the later film edit blends nine. |

Use `films` for silent 30 fps MP4s with FFmpeg on PATH. The point count in each
surface recipe is independent of resolution. To speed up a test, reduce `points`
in a copy of the JSON. For maps, reduce the width or `ss` (samples per axis).

```powershell
& $lab films scratch/Billiards/surfaces.json "$out/clips" 1920
```

## Geometry and orbit checks

The short half-side is 1. The rounding fraction runs from `a` to `b`, easing at
both ends while camera yaw advances uniformly. Zero gives sharp corners.
At 1, `square` becomes a circle, `wide` becomes a stadium, and `oval` becomes an
ellipse. The curved part of the launch coordinate uses the angle of the
unstretched circle. For `inside` and `tilt`, only the inner square rounds off.
Its half-width is 0.56. Turning Star rotates it by 27°. Velvet Knot uses
`both` and an insert of half-width 0.50. Select the outer wall with
`boundary: 0` or the insert with `boundary: 1`.

`check` tests unit speed, wall coordinates and reversal over 2.4 million
collisions. `orbits` compares angular derivatives against finite differences,
then follows 4,096 deterministic outer-wall launches for up to 8,192 impacts.
`measure` sweeps 23 rounding fractions. It reports the fraction of launches
that avoid curved walls and statistics of log growth per impact.
The threshold of 0.02 identifies low growth over the measured interval.
These counts alone cannot establish that an orbit stays regular forever.

```powershell
New-Item -ItemType Directory -Force $out | Out-Null
& $lab orbits > "$out/evolution.csv"
& $lab measure square wide oval inside tilt both > "$out/rates.csv"
```

## Moving disk

The camera makes one turn at constant distance over 30 seconds. The disk stays
centred for five seconds, then bounces five times. Each frame samples a fixed
table with a minimum clearance of 10⁻⁷. The numbers after `test` or `full`
are disk diameters as percentages of the square's side. The CSV beside each
movie records the frame, centre, yaw and vertical image margin.

```powershell
& $lab disk square-orchid "$out/test" test 30 56 78
& $lab disk square-nautilus "$out/test" test 56
python scratch/Billiards/compare.py --sample
```

The test clips are 480 × 270 at 6 fps. The [comparison](compare.py) and
[checks](verify.py) use Python 3, NumPy, Pillow, Segoe UI, FFmpeg and FFprobe.
To build the 1080p30 versions and check all three Orchid tracks, run

```powershell
& $lab disk square-orchid "$out/renders" full 30 56 78
& $lab disk square-nautilus "$out/renders" full 56
python scratch/Billiards/compare.py
python scratch/Billiards/verify.py
```

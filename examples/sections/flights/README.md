# Inside the sections

These 18 studies last 40 seconds each at 1920 × 1080 and 30 fps. A perspective camera moves from outside the cloud to an interior position. It eases to a stop between 21.6 and 26 seconds. The cloud keeps turning at a constant rate and the same physical sweep as in the [extended collection](../extended/README.md) continues to the last frame.

These are the original straight approaches. The [section film](../../../studies/SectionFilm/README.md)
uses its own camera paths and timing. For example, compare the [40-second Silk Curtain](11-silk-curtain.section.json)
with its [shorter curved flight](../../../studies/SectionFilm/recipes/11-silk-curtain.section.json).
Choose the film recipe to reproduce a shot from the edit.

## Render and watch

Build the Release CLI from the repository root. FFmpeg encodes the films. The Python helper uses only the standard library.

```powershell
dotnet build src/TotalFractal.Cli -c Release
$cli = ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe"
$r = "examples/sections/flights/42-glass-orrery.section.json"
& $cli section $r --cache runs/long/cache --frame 999 --out runs/orrery-inside.png
& $cli section $r --cache runs/long/cache --video runs/orrery.mp4 --poster runs/orrery.png --crf 14

python examples/sections/render.py --flights --out runs/flights --ids 30,34,42 --stills
python examples/sections/render.py --flights --out runs/flights --jobs 2 --skip
python examples/sections/render.py --flights --out runs/flights --index
```

Open `index.html` in the output directory. Each poster shows the view after arrival. **Fly in** plays from the beginning and **Jump inside** starts at the first stopped frame. Expand a film's details to inspect its complete recipe. The helper shares the event cache with the extended collection. After changing a recipe, omit `--skip` and select the affected film with `--ids`.

## Camera controls

For a curved path, supply `flight.path` with at least two keys. Each key sets the eye in the rotated coordinate frame and the three angles in degrees. Time runs from 0 to 1 inclusive and must increase at every key. Use continuous angles across a turn, for example 350° to 370° for a positive 20° turn. The camera interpolates each component with a shape-preserving cubic. A path overrides `from`, `to`, `arrive` and the recipe's rotation controls. The physical parameter still runs on its own clock. In the film, [flights.py](../../../studies/SectionFilm/flights.py) samples a single Bézier curve at 33 times for Spin Compass, Silk Curtain and Spiral Shell. The CLI interpolates the resulting keys. This keeps the camera turning smoothly through a pass.

```json
{
  "flight": {
    "fov": 80,
    "fade": 0.7,
    "path": [
      { "at": 0, "eye": [0, 0, 0.8], "yaw": 0, "pitch": 10, "roll": 0 },
      { "at": 0.4, "eye": [-0.08, 0.04, 0.27], "yaw": 35, "pitch": 22, "roll": 12 },
      { "at": 1, "eye": [0.05, 0.09, 0.13], "yaw": 90, "pitch": 12, "roll": -5 }
    ]
  }
}
```

### Straight approach

The optional `flight` object enables perspective for any three plot coordinates, including return intervals and velocities. Omitting it keeps the original orthographic projection. This is the Glass Orrery camera.

```json
{
  "flight": {
    "from": [0,0,0.719],
    "to": [0.01,-0.034,0.066],
    "arrive": 0.57,
    "fov": 94,
    "fade": 0.64
  }
}
```

| JSON field | CLI option | Meaning |
| --- | --- | --- |
| `from` | `--eye` | Initial camera position, default `0,0,1.3` |
| `to` | `--stop-at` | Final camera position, default `0,0,0` |
| `arrive` | `--arrive` | Fraction of the film spent moving, in (0, 1], default 0.6 |
| `fov` | `--fov` | Vertical field of view in degrees at unit zoom, default 60 |
| `fade` | `--fade` | Distance at which a point contributes half its weight, default 0 disables distance fading |

Use `--flight` for the defaults. Supplying any camera field also enables perspective. Use `--flight false` on its own to inspect the orthographic view. Quote comma-separated values in PowerShell.

- The renderer centers the first two axes on `view`, scales the third as `(value - depthCenter) * depthScale`, applies `fitAxes` when requested and rotates the cloud by yaw, pitch and roll. The camera moves in this fixed coordinate system. Positive X points right, Y up and Z toward the viewer. The lens looks along −Z. One unit is the height of the unzoomed `view`.
- At eye distance `d` along the optical axis, the frame spans `2 d tan(fov/2) / zoom` vertically. Moving the eye changes the apparent spacing of near and far layers. All films here use constant focal length. Adjust yaw and pitch to choose which folds the camera enters, then offset the endpoint to frame them.
- At frame `i`, use `t = min(1, i / ((frames - 1) * arrive))` and interpolate the two positions by `t² (3 - 2t)`. A single-frame recipe uses the starting position. The camera path uses the output frame number independently of the physical sampling window and mesh motion. Top-level `to` still holds the targets for the mesh and the physical sweep.
- A point at Euclidean distance `r` contributes `1 / (1 + (r / fade)²)` of its usual weight before blending. This works for additive, density and heat rendering. Points behind the eye or within 0.005 units along the viewing direction are clipped. Near points fade in smoothly to full weight at 0.035 units. This keeps individual points from flashing as they pass the eye.

## Flight paths

Three previously flat plots use an additional measured coordinate. **Swallowtail** keeps the normalized velocity plane and adds the crossing position y. **Rising Tide** and **Quadrant** keep the crossing positions x and y, with signed velocities dy and dz compressed by asinh for depth. These choices preserve the underlying orbits and event definitions.

The positions below are in view heights. The clouds have gaps and disconnected sheets. The stopping points are chosen inside the convex hull of each cloud, often off center so the rotating layers stay visible.

| Study | Axes | Yaw | Pitch | Vertical FOV | Arrival | Stop (X, Y, Z) |
| --- | --- | --- | --- | --- | --- | --- |
| [Solar Lace](01-solar-lace.section.json) | x,y,log1p.speed | -21° → -221° | -20° | 92° | 22.0 s | 0, -0.028, 0.018 |
| [Swallowtail](03-swallowtail.section.json) | dx,dy,y | -1° → 171° | 46° | 105° | 25.2 s | 0.062, 0.13, 0.114 |
| [Spin Compass](10-spin-compass.section.json) | lx,ly,lz | -53° → -239° | 14° | 78° | 23.6 s | -0.031, -0.018, 0.17 |
| [Silk Curtain](11-silk-curtain.section.json) | z,asinh.dx,y | -3° → -123° | 17° | 87° | 21.6 s | 0.059, -0.1, 0.166 |
| [Rising Tide](14-rising-tide.section.json) | x,y,asinh.dy | -12° → -150° | -29° | 89° | 23.6 s | 0.062, 0.005, 0.158 |
| [Night Moth](17-night-moth.section.json) | dx,dy,y | -31° → 89° | 18° | 66° | 26.0 s | -0.111, -0.109, 0.127 |
| [Slow Echo](23-slow-echo.section.json) | x,dt,y | -28° → -235° | 21° | 80° | 24.4 s | 0.043, -0.014, 0.145 |
| [Orbital Knot](24-orbital-knot.section.json) | x,next.x,dt | 50° → -109° | -22° | 93° | 25.6 s | -0.029, 0.073, 0.056 |
| [Spiral Shell](30-spiral-shell.section.json) | x,y,log1p.dz | -53° → 56° | -16° | 68° | 22.8 s | 0.017, 0.002, 0.151 |
| [Swan](31-swan.section.json) | rho,z,dz | -49° → 59° | -7° | 94° | 22.0 s | -0.135, 0.089, 0.125 |
| [Ribbons](33-ribbons.section.json) | x,dz,y | -52° → 119° | -11° | 87° | 25.6 s | -0.044, 0.076, 0.1 |
| [Dragonfly](34-dragonfly.section.json) | z,asinh.dx,y | -23° → -230° | 22° | 81° | 24.0 s | -0.06, -0.002, 0.154 |
| [Quadrant](38-quadrant.section.json) | x,y,asinh.dz | 16° → -97° | -19° | 92° | 23.2 s | -0.052, 0.04, 0.112 |
| [Petal Engine](39-petal-engine.section.json) | x,y,z | 47° → -142° | -29° | 71° | 24.0 s | 0.061, -0.053, 0.052 |
| [Rose Window](40-rose-window.section.json) | x,y,z | 35° → 222° | -13° | 93° | 22.4 s | -0.05, -0.029, 0.064 |
| [Glass Orrery](42-glass-orrery.section.json) | dt,next.dt,next2.dt | 49° → -95° | -19° | 94° | 22.8 s | 0.01, -0.034, 0.066 |
| [Time Capsule](43-time-capsule.section.json) | dt,next.dt,next2.dt | 40° → 156° | 28° | 67° | 23.6 s | 0.08, 0.04, 0.031 |
| [Iris](44-iris.section.json) | asinh.dx,asinh.dy,z | 51° → 191° | 10° | 65° | 26.0 s | 0.057, 0.007, 0.151 |

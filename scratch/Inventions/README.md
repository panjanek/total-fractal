# Inventions: a lab for systems nobody asked for

Prototype for finding new patterns: number sequences, games, atoms, zeta zeros, learning machines. Not part of the CLI,
but the [black-hole short](../../examples/short/black-holes/README.md) renders with this lab.
Output goes to `D:\tmp\total-fractal-files\inventions` (`tests`, `shots`, `clips`).

```
dotnet build -c Release scratch/Inventions/Inventions.csproj
cd scratch/Inventions
./shots.sh      # quick final stills, 1080p
./heavy.sh      # slow stills (atoms, chords, dice)
./clips.sh      # three 5 s motion tests
```

`lab gpu fields/NAME.glsl` runs a picture-plane shader; `_prelude.glsl` holds the shared main, palettes and helpers.
A field file only defines `vec3 field(vec2 q)`; edit and rerun, there is nothing to rebuild.
Options: `--size --ss --tile --view cx,cy,halfheight --p p0,p1,... --out`. For a clip add `--frames 150`
and an end state in `--to` (parameters) or `--toview`; `--motion ease|loop|cycle`.
`lab NAME` runs a CPU experiment (`Zeta.cs`, `Points.cs`, `Points2.cs`).
`try.sh`, `cpu.sh`, `batch.sh` make small previews; `sheet.py` puts them on one contact sheet.

## Worth developing

| Field | What a pixel means | Motion it offers |
|---|---|---|
| `snap` | A chain of 10 Lennard-Jones atoms is pulled apart. x: pulling speed, y: initial shake. Colour: which bond breaks | shake shape, zoom. **Now in the CLI:** `tfractal flow chain` |
| `holes` | A line of sight past 3-8 charged black holes at rest (Majumdar-Papapetrou). Colour: hole hit, or the sky seen | orbiting camera. **Now in the CLI:** `tfractal flow black-holes` |
| `twodisk` | Point of a circle puzzle: overlapping discs turn by 1/n in turn. Colour: rounds until it is home | disc radius |
| `vortexpairs` | Two vortex pairs collide. x: offset, y: width of one pair. Colour: exit direction | strength ratio |
| `chords` | A three-note chord. Colour: the consonant chord it slides to when each note moves to cut roughness | timbre |
| `learn` | Two players learn rock-paper-scissors. Plane: first leanings. Colour: who ends up where | learning rate |
| `quench` | Seven atoms freeze with friction; the pixel is where one of them started. Colour: final crystallite | friction |
| `crystal` | Electron on a line of atoms ordered by a 0/1 rotation sequence. x: rotation, y: energy. Colour: gap label | potential strength |
| `ring3` | Poincare section of three Lennard-Jones atoms on a ring | energy, ring length |
| `xornet` | A 2-2-1 network learns XOR. Plane: two starting weights. Colour: which solution it finds | learning rate, momentum |
| `ljsurface`, `dice` | Atom shot at a crystal face; a die dropped with spin | energy; bounce |
| `outer` | Outer billiards round a polygon or kite | kite shape |

## Zeta zeros

`zeta*` commands use 1,747,042 zeros below height 1e6, found by sign changes of a Riemann-Siegel sum. The counting
formula gives 1,747,145.5, so about 0.006 % (close pairs) are missed. Good for pictures, not for proofs.

- `zetaprimes --grow 1`: the sum of e^(i gamma u) over the first N zeros, N growing upwards. Lines stand at u = log of
  2, 3, 4, 5, 7, 8, 9, 11...: primes and prime powers only. (Landau's theorem, as a picture.)
- `zetaphases`: gaps placed by the phases gamma log 2, log 3, log 5. Wide gaps gather where the phases are near 0, close pairs keep away.
  Correlation of the gap (scaled to mean 1) with cos(t log n):

| n | 2 | 3 | 5 | 7 | 11 | 13 | 4 | 6 | 10 | 12 |
|---|---|---|---|---|---|---|---|---|---|---|
| zeros | .157 | .202 | .226 | .228 | .220 | .214 | .109 | .001 | .002 | .002 |
| gaps shuffled | .000 | .000 | .001 | .000 | -.001 | .000 | .001 | -.001 | -.001 | .000 |

- Three successive gaps as a 3-D cloud (the trick that worked for billiards) give only a soft blob.

## Is it real or rounding?

Same picture at half the integration step, 256x144, share of pixels with the same colour: vortexpairs 94 %, holes 98 %,
reaction 91 %, quench 96 %, snap 64 %. The snap differences all lie in the grainy region (slow pull, strong shake);
the coloured cells agree 95-100 % where the pull is fast. At 192x108: ljsurface 90 %, dice 99 %. `ring3`: worst energy error
3.7e-4 (energy -0.3) over t = 300, 400 orbits. In `chords` the thin stripes are
slides that have not finished: at 300 steps they are everywhere, at 3000 almost all are gone, so use 3000 (p5) for a true map.
The two-disc puzzle and outer billiards are exact maps in double precision.

## Tried and dropped

3x+1 parity records (thin dust), 3x+1 on Gaussian and Eisenstein integers (noise; multiplier 2-i gives rings), Weyl sums, Josephus,
sorting effort, rounded rotations, tic-tac-toe game tree (a woven square, no depth), random heap games (stripes; Wythoff Grundy
values give rays), Plinko, Hopfield memory (few smooth regions), crystals ordered by primes or 3x+1 parity (blurred bands),
glass marbles, `reaction` (stripes), the pentagon heat map, `foldcircle` (a gasket at turn 1/2, plain elsewhere).

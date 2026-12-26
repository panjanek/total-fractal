# From bounce to point

The [scored edit](film.py) starts both rays on the same flat wall at the same instant, with identical velocities. The initial gap is 0.01% of the stadium width. They reach different points on the curved end and reflect in different directions. The camera follows the cyan ball into the measurements. After 2.4 million observations, the animation hands off at 36 seconds to a [four-second stadium stretch](../BilliardFilm/recipes/stretch.billiard.json). See [the film instructions](../BilliardFilm/README.md) to render this 40-second opening and the native 4K trial.

The [portrait Short](../BilliardShort/README.md) reuses the orbit and drawing code with a separate camera, captions and clock. Both formats build the ball trajectory locally.

Run `python studies/BilliardIntro/starting_gaps.py` for the four synchronized trials. Add `--check` to test the launches and print separation times without encoding. The gap is measured between centres, and the two trajectories are independent.

## Original alternatives

Three standalone 1920 × 1080, 30 fps silent introductions for [Billiards in Motion](../BilliardFilm/README.md). Run from the repository root on Windows with Python 3.10+, Pillow, NumPy, Matplotlib, Segoe UI, Consolas, FFmpeg and FFprobe.

```powershell
python studies/BilliardIntro/render.py
python studies/BilliardIntro/review.py
```

Open `runs/billiard-film-02/gallery/introductions/index.html`. The review step checks the movies, the single trajectory and the coordinate mapping before extracting the stills. To preview selected moments, use `python studies/BilliardIntro/render.py --only three-flights --frames 7.3 14.95 26`. The still previews and orbit cache go to `runs/billiard-intro`. Regenerate the cached tracks if the collision solver changes.

## How a point is built

[The recipes](shots.json) specify a fixed Bunimovich stadium with unit-radius semicircles. The initial position is a fraction of the circumference, measured counterclockwise from the rightmost tip. The initial tangential velocity is signed, with unit total speed. [The orbit solver](orbit.py) intersects straight flights with the straight walls or circular caps, reflects the velocity at each collision and stores impact coordinates, perimeter fractions, flight lengths and signed tangential velocities.

The opening shows four flights before the first measurement. During the demonstration, the animation pauses at each selected bounce to move the measurement to its axis. It then accelerates through the same orbit. Each bounce updates a sliding window, so the sequence (A, B, C) continues with (B, C, D). The particle drawing fades out before the simulation becomes too fast to follow.

| Opening | Length | Measurement |
| --- | --- | --- |
| Two Flights | 24 s | Consecutive flight lengths divided by the full width |
| Three Flights | 28 s | The same trajectory with a third consecutive length for depth |
| Along the Wall | 28 s | Three consecutive fractions of the perimeter, as in Staircase |

Each plot accumulates 1,600,000 samples. The last two clips rotate the three-dimensional coordinates before projecting them into a screen density. Colours show projected density. These are delay plots of a conservative billiard. Calling them attractors would imply convergence that this experiment does not demonstrate.

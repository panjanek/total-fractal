# Billiards in Motion · draft 09 and 4K60 master

The cut runs for 164 seconds. The 40-second Three Flights opening leads into 12 studies. Doublet, Orchid and Crossing Interior each run for 16 seconds and the other studies run for eight seconds. Glass Marble fades over four more seconds. [The cut list](recipes/cut.json) fixes the order, camera paths, shape changes, captions and sample counts. Draft 09 starts both balls together and includes a four-way launch comparison in the 1080p gallery. Draft 05 is preserved in commit `fb12307`.

The final 4K60 render uses [high sampling](#higher-sampling-for-draft-09). The
[portrait Short](../BilliardShort/README.md) reuses the clean clips from this render.
For a quick look without music or video encoding, [draw a gallery frame](#gallery-frames).
The [original experiments](../../scratch/Billiards/README.md) include the 30-second
disk tracks, more rounded tables and numerical checks of the shared collision solver.

## Render from the repository root

Use Windows, the .NET 8 desktop runtime and SDK, Python 3.10+ with NumPy, Pillow and Matplotlib, Segoe UI and Consolas, and FFmpeg with libx264 and FFprobe on PATH. Set `$music` to your local recording of *Interstellar Mood* by Nico Staf. Videos, music and intermediate frames stay outside Git.

```powershell
$music = 'D:/music/8-Interstellar Mood - Nico Staf.mp3'
dotnet build studies/BilliardFilm -c Release
python tests/test_billiards.py
python studies/BilliardFilm/make.py --music $music
```

Open `runs/billiard-film-09/gallery/index.html`. This offline gallery contains the 1920 × 1080 film at 30 fps (4,920 frames), silent loops, full-size stills and a cue sheet. A thumbnail loops its clip and its time button starts the film with music.

- Add `--previous runs/billiard-film-05/gallery/doublet.mp4` for a six-second native-pixel comparison around 0:51.
- Resume unchanged outputs with `--keep --reuse-raw`. Both switches check file existence only. After an overlay change, use just `--reuse-raw`. After changing camera or sampling settings, omit both.
- For a specific draft shot, run `python studies/BilliardFilm/render.py --only orchid`, then run the build with `--keep`. Use the same command with `opening` to regenerate the handoff.
- Run the [Doublet sampling comparison](sampling.py) independently with `python studies/BilliardFilm/sampling.py`. The [colour experiments](lab.py) are optional and have separate outputs. For the complete lab page, run `python studies/BilliardIntro/film.py --native-trial` and then `python studies/BilliardFilm/lab.py` from the default draft profile.

## Native UHD

For a short check, run this command.

```powershell
python studies/BilliardFilm/make.py --test-uhd
```

This writes only small 3840 × 2160, 60 fps excerpts to `runs/billiard-film-09-smoke`. It checks the handoff, the caption, the moving guide, the entry into Square Nautilus and both camera regimes of Glass Marble. Each frame uses the absolute simulation time of its full-length take.

For a **complete UHD render** use this separate command.

```powershell
python studies/BilliardFilm/make.py --uhd --music $music
```

The master goes to `runs/billiard-film-09-uhd/gallery/billiards-09-4k60.mp4` and has 9,840 frames. The native canvas draws the opening text and geometry at double resolution. The diagram is 676 × 428. The animation clock advances at 60 Hz. The guide keeps the same apparent speed, simulation substeps per second and 1.2-second trail. The recipe fields `start`, `poster`, `holdStart` and `holdEnd` are always on the reference 30 fps timeline. The CLI handoff uses 240 frames and 60 million samples per frame. The master uses the same soundtrack and edit boundaries as the draft.

### Higher sampling for draft 09

Add `--high` to either UHD command to use the [higher sampling recipe](recipes/high.json). The short check goes to `runs/billiard-film-09-smoke-high`. The complete master goes to `runs/billiard-film-09-uhd-high/gallery/billiards-09-4k60.mp4`. Standard, high and 1080p outputs are independent. Resume only with the same profile and unchanged recipes.

The high preset keeps one stratified launch per equal-area cell for the entire shot. Increasing the count with a partial extra pass left faint ripples on the blue sheets in Nautilus. A fixed count also keeps the same initial conditions through each camera move. Widths below are Gaussian standard deviations in 4K pixels.

| Study | Standard 4K, millions per frame | High 4K, millions per frame | High width (px) |
| --- | ---: | ---: | ---: |
| Three Flights, final four seconds | 60 | 120 | 1.35 |
| Doublet | 64 | 128 | 1.22 |
| Orchid | 32.8 → 123.2 | 192 | 1.55 |
| Crossing Interior | 31.6 → 120 | 192 | 1.45 |
| Nautilus | 31.6 → 122 | 176 | 1.50 |
| Square Orchid | 32 | 64 | 1.24 |
| Square Nautilus | 31.6 → 128 | 176 | 1.48 |
| Turning Star | 54.3 | 90.5 | 1.22 |
| Glass Marble | 120 → 45.6 | 144 | 1.38 |

For the maps, high sampling uses 4 samples per pixel on Pearl, 9 on Undertow and 16 on Pinwheel. Citadel keeps 360 orbits of 120,000 impacts and its nine-frame exposure. The high preset uses H.264 CRF 12 through the opening, composites and coda. The launch conditions, shot timing, cameras, overlays and music stay the same.

To compare the two presets without starting a full render, run `python studies/BilliardFilm/compare_uhd.py`. This renders five frames per setting for eight studies, then saves native crops in `runs/billiard-film-09-comparison`. The script measures residual luma variation in fixed smooth regions of Doublet, Orchid and Crossing Interior. Use `--reuse` to rebuild the sheets from the same clips.

On the Core Ultra 7 265H, the draft 09 probes gave the following results. Each value averages the residual standard deviation after removing a quadratic gradient from each 64 × 48 patch in five encoded frames. The figures describe those patches only. The wider splats soften the thinnest lines slightly.

| Study | Standard 4K | High sampling |
| --- | ---: | ---: |
| Doublet | 0.63 | 0.40 |
| Orchid | 5.14 | 2.21 |
| Crossing Interior | 3.84 | 1.45 |

The complete high-sampling run at revision `50a9a1c` took 4 hours and 4 minutes, including the opening, edit and verification of all 9,840 frames. Sustained CPU speed and other jobs can change this time.

```powershell
python studies/BilliardFilm/make.py --uhd --high --music $music
```

## Sampling and camera

The C# study links the CLI's CPU billiard, camera, density and video code. It reads the [stadium and square recipes](../../examples/billiards) and adds a rounded-rectangle solver. Each output frame samples a fixed table. Movement between frames changes the domain for the next ensemble. Impacts are specular and the walls impart no velocity.

The [opening](../BilliardIntro/film.py) compares two rays with identical velocity. Both start on the lower straight wall at time zero. Their starting points differ by 0.01% of the stadium width. The [four-way comparison](../BilliardIntro/starting_gaps.py) uses the same cyan launch and changes only the initial horizontal gap. Their separation stays constant until the first curved impact. The different wall normals give them different reflected directions. The gap can narrow before it grows. Reversing the original launch through eleven impacts gives the cyan path a continuous lead-in to the measurements. After 16 seconds, three consecutive flight lengths become a point. Shift the last two to the first two axes and add a new length to obtain the next point. After 2.4 million observations the view meets [the CLI recipe](recipes/stretch.billiard.json) at 36 seconds. The next four seconds stretch the stadium.

The cloud renderer accumulates bilinear deposits, applies a unit-sum Gaussian to the density and then maps brightness to colour. A separable filter gives the same footprint to every sample without drawing a large kernel per launch. In the last four seconds of the opening, the draft uses 30 million points per frame and standard 4K uses 60 million, both with a 1.2-pixel Gaussian. High sampling uses 120 million stratified launches and a 1.35-pixel Gaussian.

### Surface launch sampling

The eight surface studies use `pattern: "stratified"`. Each stratum spans the same area in normalized wall position and signed tangential speed. Its launch has independent offsets on both axes. Sample indices determine the offsets, keeping them stable across frames. During a count ramp, the smaller endpoint count defines the number of cells. Additional passes visit the cells with a coprime stride so that a partial pass spreads over the domain. The `seed` field in the film cut controls only the corner illustration. The launch seed belongs to the underlying CLI recipe.

At 0:51 the comparison measures standard deviation in three 64 × 48 blue patches after subtracting a quadratic brightness trend in each one. The mean residual was 1.84 luma levels with the default sequence, 4.12 with independent random samples and 1.19 with stratified samples at the same 9.5 million points and 0.94-pixel footprint. The new Doublet uses 32 million stratified samples with a 1.08-pixel footprint and scored 0.47. These are local measurements of the uncompressed frames. The motion comparison uses the encoded 1080p takes.

| Setting | Meaning |
| --- | --- |
| `points`, `deepPoints` | Start and end sample counts. Counts can decrease during a retreat. |
| `rampFrom`, `rampTo` | Fractional shot times for a smooth change of sample count. Exposure accounts for the instantaneous count. |
| `uhdScale`, `uhdDeepScale` | Multipliers for the start and end counts at 3840 pixels wide. The latter defaults to the former. |
| `splatSigma` | Standard deviation of the density footprint in output pixels. |
| `grade`, `palette` | Density palette for a linked CLI surface or a standalone rounded study. |
| `flight`, `endGain` | Perspective camera keys and final exposure for Orchid, timed by the eased geometry. |
| `dolly` | Smooth inward or outward movement between `from` and `to` on an independent clock. `focal` controls the inside view and `insideGain` its exposure. |
| `guideNear` | Fraction of the guide brightness at the closest camera position. |
| `captionUntil`, `guideFade` | Subtitle fade start and guide fade interval in seconds. |
| `caption`, `seed` | Single-line subtitle and launch choice for the independent inset ball. |
| `source` | Name under `examples/billiards` without the file suffix. |
| `start` | First frame in the 30-second moving-circle track. The obstacle spans 56% of the square. |
| `a`, `b` | Initial and final rounding fractions. Turning Star applies them to the tilted obstacle. |
| `yaw`, `turn`, `pitch`, `zoom` | Rounded-table camera. Angles are degrees and turn is the change in yaw. |
| `ss`, `gain` | Samples per axis on a map and intensity scale where used. |

Orchid begins at 0:56 and flies into the Prism-coloured petals from 1:04. Square Nautilus starts at 2:00. Its camera reaches the centre 69.5% into the shot and keeps rotating for another 2.44 seconds. Glass Marble starts inside at 2:32. The projection returns smoothly to the original orthographic camera at 2:36. The table then becomes circular, and the final sphere fades to black.

## Gallery frames

These are the six [README stills](../../README.md#gallery). Build the film project from the
repository root. Each frame number starts at zero within its shot on the 30 fps clock.
The still renderer uses the base [cut list](recipes/cut.json) without the guide or captions.

| Study | Shot ID | Frame | What to look for |
|---|---|---:|---|
| Orchid | `orchid` | 393 | The camera moves through the centroids of three consecutive impacts. Mean tangential speed supplies depth. |
| Square Nautilus | `square-nautilus` | 102 | The displacement of one flight and the tangential speed one bounce later form a spiral that changes as the disk moves. |
| Turning Star | `turning-star` | 106 | A tilted insert changes from a circle to a square. Two flights give a displacement and the middle bounce supplies tangential speed. |
| Undertow | `undertow` | 145 | Each pixel starts at a boundary position and tangential speed. Colour records that speed six bounces later. |
| Citadel | `citadel-return` | 80 | Long orbits record horizontal position and velocity at crossings of y = 0. The image includes both symmetry reflections. |
| Glass Marble | `glass-marble-end` | 147 | The Nautilus measurement approaches a spherical shape as the square's corners round off. |

```powershell
dotnet build studies/BilliardFilm -c Release
$film = 'studies/BilliardFilm/bin/Release/net8.0-windows/BilliardFilm.exe'
$cut = 'studies/BilliardFilm/recipes/cut.json'
New-Item -ItemType Directory -Force runs/stills | Out-Null
& $film $cut orchid runs/stills/orchid.png 393 1280
```

Replace the shot ID, filename and frame number to try another row. Width must be a multiple
of 32. For a clean excerpt, `--range` takes width, frame rate, zero-based start and frame
count, followed optionally by a sampling multiplier and a palette. Both frame arguments
use the requested output rate. This example starts ten seconds into Orchid.

```powershell
& $film $cut orchid runs/stills/orchid.mp4 --range 1920 30 300 60 1 prism
```

For four 1920 × 1080 cover layouts, run `python studies/BilliardFilm/thumbnail.py`.
The [script](thumbnail.py) draws the orbit, point cloud and text directly into
`runs/billiard-film-09-thumbnails/` using the opening's Python dependencies, Impact and FFmpeg.

## Edit and checks

[The guide](inset.py) uses the same outline clock as the simulation. The white ball follows its own [substepped trajectory](tracer.py) at 1,775 design pixels per second. Old trail segments are clipped to the current table. In 16-second studies, subtitles fade between 5.00 and 5.65 seconds. During five close camera flights the guide dims to 62% brightness. Glass Marble starts with a dim guide, then restores it during the retreat. Its caption fades from 4.00 to 4.65 seconds and the guide fades from 6.10 to 6.90 seconds, just before the table becomes a circle.

At 1080p and standard 4K, Pinwheel uses nine samples per pixel, Undertow four and Pearl one. At high sampling these counts rise to sixteen, nine and four respectively. Citadel follows 360 orbits for 30,000 impacts each at 1080p and 120,000 each at 4K. Its centred nine-frame exposure spans nine output frames at either rate.

[The rhythm analysis](rhythm.py) measures changes in four frequency bands of the supplied recording. The near-one-second pulse has strong four- and eight-second repetitions. The recording plays once at original speed, reduced by 3 dB for AAC headroom. The draft uses stereo AAC at 48 kHz. Only the coda receives a second video encode during assembly.

[Verification](verify.py) decodes the film and compares the first second of every cut with its individual clip. It checks timing, stills, diagrams, title fades and the last frame, and compares the audio with the local source in four-second blocks.

# Billiards in Motion · draft 05

The cut runs for 164 seconds. The 40-second Three Flights opening leads into 12 studies. Doublet, Orchid and Crossing Interior each run for 16 seconds and the other studies run for eight seconds. Glass Marble fades over four more seconds. [The cut list](recipes/cut.json) fixes the order, camera paths, shape changes, captions and sample counts. The previous cut and original Orchid trials are preserved in commit `4a0e134`.

## Render from the repository root

Use Windows, the .NET 8 desktop runtime and SDK, Python 3.10+ with NumPy, Pillow and Matplotlib, Segoe UI and Consolas, and FFmpeg with libx264 and FFprobe on PATH. The soundtrack is supplied locally. No media goes into Git.

```powershell
$music = 'D:\tmp\free-music\youtube-audio-library\8-Interstellar Mood - Nico Staf.mp3'
dotnet build studies/BilliardFilm -c Release
python tests/test_billiards.py
python studies/BilliardFilm/make.py --music $music
```

Open `runs/billiard-film-05/gallery/index.html`. This offline gallery contains the 1920 × 1080 film at 30 fps (4,920 frames), silent loops, full-size stills and a cue sheet. A thumbnail loops its clip and its time button starts the film with music.

- Add `--previous runs/billiard-film-04/gallery/opening.mp4` for a native-pixel split-screen comparison of the last three seconds of the opening.
- Resume unchanged outputs with `--keep --reuse-raw`. Omit these flags when the source settings have changed.
- For a specific draft shot, run `python studies/BilliardFilm/render.py --only orchid`, then run the build with `--keep`. Use the same command with `opening` to regenerate the handoff.
- Run the [sampling comparison](grain.py) independently with `python studies/BilliardFilm/grain.py`. The [colour experiments](lab.py) are optional and have separate outputs. For the complete lab page, run `python studies/BilliardIntro/film.py --native-trial` and then `python studies/BilliardFilm/lab.py` from the default draft profile.

## Native UHD

For a short check, run this command.

```powershell
python studies/BilliardFilm/make.py --test-uhd
```

This writes only small 3840 × 2160, 60 fps excerpts to `runs/billiard-film-05-smoke`. It checks the handoff, the caption, the moving guide, the entry into Square Nautilus and both camera regimes of Glass Marble. Each frame uses the absolute simulation time of its full-length take.

For a **complete UHD render** use this separate command.

```powershell
python studies/BilliardFilm/make.py --uhd --music $music
```

The master goes to `runs/billiard-film-05-uhd/gallery/billiards-05-4k60.mp4` and has 9,840 frames. The native canvas draws the opening text and geometry at double resolution. The diagram is 676 × 428. The animation clock advances at 60 Hz. The guide keeps the same apparent speed, simulation substeps per second and 1.2-second trail. The recipe fields `start`, `poster`, `holdStart` and `holdEnd` are always on the reference 30 fps timeline. The CLI handoff uses 240 frames and 60 million samples per frame. The master uses the same soundtrack and edit boundaries as the draft.

## Sampling and camera

The C# study links the CLI's CPU billiard, camera, density and video code. It reads the [stadium and square recipes](../../examples/billiards) and adds a rounded-rectangle solver. Each output frame samples a fixed table. Movement between frames changes the domain for the next ensemble. Impacts are specular and the walls impart no velocity.

The [opening](../BilliardIntro/film.py) uses two launches differing by 0.01°. Reversing the original launch through eleven impacts gives the cyan path a continuous lead-in to the measurements. After 16 seconds, three consecutive flight lengths become a point. Shift the last two to the first two axes and add a new length to obtain the next point. After 2.4 million observations the view meets [the CLI recipe](recipes/stretch.billiard.json) at 36 seconds. The next four seconds stretch the stadium.

The cloud renderer accumulates bilinear deposits, applies a unit-sum Gaussian to the density and then maps brightness to colour. A separable filter gives the same footprint to every sample without drawing a large kernel per launch. In a flat 60 × 55 patch at 0:39, the standard deviation of second horizontal luma differences went from 7.08 in draft 04 to 1.06 with 30 million points and a 1.2-pixel Gaussian. This is a local spatial roughness measurement. The comparison sheet includes the 40-million-point control with the earlier blur.

| Setting | Meaning |
| --- | --- |
| `points`, `deepPoints` | Start and end sample counts. Counts can decrease during a retreat. |
| `rampFrom`, `rampTo` | Fractional shot times for a smooth change of sample count. Exposure accounts for the instantaneous count. |
| `uhdScale`, `uhdDeepScale` | Multipliers for the start and end counts at 3840 pixels wide. The latter defaults to the former. |
| `splatSigma` | Standard deviation of the density footprint in output pixels. |
| `grade`, `palette` | Density palette for a linked CLI surface or a standalone rounded study. |
| `flight`, `endGain` | Perspective camera keys and final exposure for Orchid, timed by the eased geometry. |
| `dolly` | Smooth inward or outward movement between `from` and `to` on an independent clock. `focal` controls the inside view and `insideGain` its exposure. |
| `caption`, `seed` | Single-line subtitle and launch choice for the independent inset ball. |
| `source` | Name under `examples/billiards` without the file suffix. |
| `start` | First frame in the 30-second moving-circle track. The obstacle spans 56% of the square. |
| `a`, `b` | Initial and final rounding fractions. Turning Star applies them to the tilted obstacle. |
| `yaw`, `turn`, `pitch`, `zoom` | Rounded-table camera. Angles are degrees and turn is the change in yaw. |
| `ss`, `gain` | Samples per axis on a map and intensity scale where used. |

Orchid begins at 0:56 and flies into the Prism-coloured petals from 1:04. Square Nautilus starts at 2:00. Its camera reaches the centre 82% into the shot and keeps rotating. Glass Marble starts inside at 2:32. The projection returns smoothly to the original orthographic camera at 2:36. The table then becomes circular, and the final sphere fades to black.

For one still or a clean excerpt, give the recipe, shot ID, output and frame arguments. The range takes width, frame rate, zero-based start and frame count, followed optionally by a sampling multiplier and a palette.

```powershell
$film = 'studies/BilliardFilm/bin/Release/net8.0-windows/BilliardFilm.exe'
$cut = 'studies/BilliardFilm/recipes/cut.json'
& $film $cut pinwheel pinwheel.png 128 960 deep
& $film $cut orchid test.mp4 --range 1920 30 300 60 1 prism
```

## Edit and checks

[The guide](inset.py) uses the same outline clock as the simulation. The white ball follows its own [substepped trajectory](tracer.py) at 1,775 design pixels per second. Old trail segments are clipped to the current table. In 16-second studies, subtitles fade between 5.00 and 5.65 seconds while the guide remains visible.

Pinwheel uses nine samples per pixel and Undertow uses four. Citadel follows 360 starts for 30,000 impacts each at 1080p and quadruples that count at 4K. A centred nine-frame exposure calms its fine islands.

[The rhythm analysis](rhythm.py) measures changes in four frequency bands of the supplied recording. The near-one-second pulse has strong four- and eight-second repetitions. The recording plays once at original speed, reduced by 3 dB for AAC headroom. The draft uses stereo AAC at 48 kHz. Only the coda receives a second video encode during assembly.

[Verification](verify.py) decodes the film and compares the first second of every cut with its individual clip. It checks timing, stills, diagrams, title fades and the last frame, and compares the audio with the local source in four-second blocks.

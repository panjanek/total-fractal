# Billiards in Motion · draft 04

This edit runs for 4,920 frames at 1920 × 1080 and 30 fps. The 40-second Three Flights opening leads into 12 studies. Doublet, Orchid and Crossing Interior each run for 16 seconds and the other studies run for eight seconds. The final sphere fades over the four seconds of music after the last study. [The cut list](recipes/cut.json) gives the order, source recipes, frame offsets, representative stills, parameter ranges and camera moves. Draft 03 is preserved in commit `2cb5bbf`.

## Build the local gallery

Run these commands in PowerShell from the repository root on Windows. Use .NET 8 or later with the .NET 8 desktop runtime, Python 3.10+ with NumPy, Pillow and Matplotlib, and FFmpeg with libx264 and FFprobe on PATH. The contact sheets use Segoe UI and Consolas.

```powershell
$music = 'D:\tmp\free-music\youtube-audio-library\8-Interstellar Mood - Nico Staf.mp3'
dotnet build studies/BilliardFilm -c Release
python studies/BilliardFilm/render.py
python studies/BilliardFilm/edit.py $music
python studies/BilliardIntro/film.py --native-trial
python studies/BilliardFilm/lab.py
python studies/BilliardFilm/gallery.py
python studies/BilliardFilm/verify.py $music
```

Open `runs/billiard-film-04/gallery/index.html`. A thumbnail loops its silent clip. Its time button jumps to the same shot with music. The film, stills, clips, cue sheet and HTML travel together in that folder. Keep the recording and generated media outside Git.

- To reuse matching clean masters in `raw/`, use `--reuse-raw`. For the two moving circles, `--originals` takes the original billiards-cli-1080p directory. Every diagram and caption is composited again. A clean render needs neither option.
- [The colour and sampling tests](lab.py) use the same camera movement as the film. The default runs all tests and builds the offline comparison page. For targeted runs use `lab.py colours`, `lab.py native`, `lab.py probes`, `lab.py overlay` or `lab.py page`. Existing MP4 samples are reused. Use fresh output paths if the recipe or rendering code has changed.
- To regenerate selected clips, use `render.py --only opening orchid crossing`. Use `--keep` only to resume an interrupted batch with unchanged inputs. Rerun the edit, gallery and checks after replacing clips.
- For a quick frame without its inset, run the following command after building. The frame number is zero-based. The optional width must be a positive multiple of 32. The final optional argument selects a palette.

```powershell
studies/BilliardFilm/bin/Release/net8.0-windows/BilliardFilm.exe studies/BilliardFilm/recipes/cut.json pinwheel pinwheel.png 128 960 deep
```

## Picture

The separate C# study links the CLI's CPU billiard, camera, density and video code. It reads the [existing stadium and square recipes](../../examples/billiards) and adds a rounded rectangle solver for this film. Each output frame samples a fixed table. Movement between frames changes the domain for the next ensemble. Impacts are specular and the walls impart no velocity.

The renderer exports the table dimensions for each frame to `runs/billiard-film-04/tables.json`. [The inset script](inset.py) draws at three times the display size and composites a 338 × 214 guide at lower right. Pale lines mark straight walls, mint marks curves, amber marks obstacles and the dashed line is Citadel’s section. The white ball follows an independent illustrative path with [substepped reflections](tracer.py) and a 1.2-second trail clipped to the current boundary. Its display speed is 1,775 pixels per second, even as the scale of the drawing changes. In 16-second studies, subtitles fade from 5.00 to 5.65 seconds. The guide remains visible. This keeps film graphics out of the CLI.

| Recipe setting | Meaning |
| --- | --- |
| `points`, `grade` | Override the surface sample count and stadium density palette. |
| `deepPoints`, `rampFrom`, `rampTo` | Smoothly interpolate from `points` to `deepPoints` between two fractions of the shot duration. |
| `flight`, `endGain` | Perspective camera keys and final exposure for Orchid. Times are fractions of the eased table transition. |
| `holdStart`, `holdEnd` | Frames at a fixed shape before or after a transition. The surface camera and inset ball keep moving. |
| `caption`, `seed` | Single-line subtitle and launch choice for the independent inset ball. |
| `source` | Name under `examples/billiards`, without the file suffix. The film overrides frame count and poster. |
| `start` | First frame in the 900-frame moving-circle track. Both moving obstacles span 56% of the square and the camera makes a full turn at fixed distance in 30 seconds. |
| `a`, `b` | Initial and final rounding fractions. Zero gives corners and one gives fully curved sides. For Turning Star this applies to the obstacle. |
| `yaw`, `turn`, `pitch`, `zoom` | Rounded-table surface camera. Angles are degrees and turn is the change in yaw. |
| `ss`, `gain`, `palette` | Samples per axis on a map, intensity scale where used and colour lookup. |

**Pinwheel** uses nine samples per pixel and indigo through turquoise for angular momentum after seven hits. **Undertow** uses four samples and violet through gold to coral for signed tangential speed after six hits. Subpixel variance and the concentration of nearby edges dim the densest bands.

**Citadel** follows 360 starts for 30,000 impacts each. The shot covers rounding fractions 0.891–1.000. Each centre-line crossing contributes horizontal position and velocity, reflected in both axes. The density favours low initial stretching. A centred nine-frame weighted average calms the fine islands before the diagram is added. The navy, teal and pale gold scale leaves the background dark.

## Opening and camera

[The opening](../BilliardIntro/film.py) runs two unit-speed rays from the same boundary point at an angular separation of 0.01°. The amber ray fades in while both are still nearly coincident. To join the cyan path continuously to the existing measurements, reverse the original launch through eleven impacts. The first 16 seconds show their divergence. Three consecutive flight lengths then become a point. The second and third lengths shift onto the first and second axes, then a new distance supplies depth. The simulation reaches 2.4 million samples on a fixed stadium. At 36 seconds the projection aligns with [the CLI recipe](recipes/stretch.billiard.json) for the next four seconds. The ensemble now uses 10 million launches per frame as the stadium stretches.

Doublet starts at 0:40. Orchid follows at 0:56, with a perspective flight into the petals from 1:04. Crossing Interior starts at 1:12, Nautilus at 1:28 and Pearl at 1:36. Pearl ends on the same ellipse that opens Undertow. The ending turns a square into a circle, then fades the subtitle and diagram to leave only the sphere.

## Density and native frame ranges

Orchid, Crossing Interior and Nautilus rise from twice the original CLI sample count to four times that count during the flight. The renderer normalises exposure by sample count. Glass Marble stays at 10.2 million points at 1080p. The film uses the original Opal grade for Orchid. The colour test compares Opal with Prism, Sunrise and Laguna in seconds 10–14 of the same shot.

To render an excerpt of a clean master, specify width, frame rate, zero-based frame number and frame count, followed optionally by a sampling multiplier and a palette. The example uses twice the draft sampling at 4K. Time and camera movement refer to the full 16-second take.

```powershell
studies/BilliardFilm/bin/Release/net8.0-windows/BilliardFilm.exe studies/BilliardFilm/recipes/cut.json orchid test.mp4 --range 3840 60 744 60 2 opal
```

The multiplier applies to stadium and moving-circle surfaces. Rounded surfaces and Citadel already scale by pixel area. Per-pixel maps use the recipe's subpixel grid. The native tests compare one second of Orchid at 24.192, 48.384 and 96.768 million samples per frame. The opening test draws two seconds of the launches at native resolution. Timings for the C# scene probes, including encoder startup and shutdown, go to `runs/billiard-film-04/bench.jsonl`. The guide test composites a 676 × 428 live diagram at 60 fps. The full edit and title compositor still target 1080p30.

## Sound and checks

[The rhythm analysis](rhythm.py) measures changes in four frequency bands of the supplied 164-second recording. Its near-one-second pulse has strong four- and eight-second repetitions. The cut follows these groups with straight cuts and a final fade. The recording plays once at original speed, reduced by 3 dB to give the AAC encode headroom. The draft uses the entire track and stereo AAC at 48 kHz. Only the final shot receives a second video encode for the fade.

[The verification script](verify.py) decodes the film, checks the first second of every cut against the standalone video, checks timing, stills, diagrams and the last frame, and compares the audio with the local source in four-second blocks.

For an optional Citadel comparison, add `--previous-citadel 'D:\tmp\total-fractal-files\billiards-cli-1080p\rounded-corners\citadel.mp4'` to the verification command. The test compares the same rounding intervals, downscales to 480 × 270 and excludes the rightmost 80 pixels containing the inset. It measures the mean absolute second difference of luma in time divided by the overall luma standard deviation. This counts genuine motion as well as flicker.

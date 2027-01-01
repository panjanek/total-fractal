# Order From Chaos · Eighth cut

A 1920 × 1080, 30 fps edit of [The Gate](../SectionIntro/README.md) and 22 perspective flights. The film lasts 10,039 frames (5:34.63). The shot numbers in the table are chronological. The filenames in [recipes](recipes) keep the original study numbers.

**Draft 8 is the reference edit for the native 4K60 master.** The preview commit is
`26124a6f99a824dac97d73dff19e4a7c04f79eb0`. It includes the 22 [film recipes](recipes),
the [launch studies](launch-studies), the [camera paths](flights.py) and the [edit schedule](plan.py).
Keep the opening, chapter order, parameter ranges, camera paths and music cues from that revision.
The [4K60 instructions](#density-and-native-4k60) generate a separate set of render inputs.
Use the current scripts for the frame alignment fix. Run `python tests/check_section_film.py`
to check the camera paths, chapter boundaries and live readings for both profiles without
rendering video or changing the committed recipes.

## Timing

[rhythm.py](rhythm.py) decodes the original stereo file to mono for analysis only. It measures positive changes in the log spectrum over four frequency bands, using a Hann window of 2,048 samples at 16 kHz and a 5 ms hop. A Fourier peak in the onset envelope over the rhythmic section is near 100 BPM. The strongest short group of pulses in the full recording repeats every four beats. That gives 18 frames per beat and 72 frames per bar.

The first dissolve centers on the accent at 43.2 seconds. The Gate renders for 43.8 seconds, including the second half of that dissolve. Most studies span four bars (9.6 seconds between cuts) with a two-beat dissolve at each cut. Spin Compass, Rose Window, Rising Tide, Ribbons and Glass Orrery each get eight bars. Rose Window and Glass Orrery also cover the two beats before the accent at 82.8 seconds in the score and its repeat.

Rose Window occupies 1:02.4–1:22.8 and Spiral Shell occupies 3:28.2–3:37.8. Both traverse their full camera paths and parameter ranges. The cue times match the seventh cut. Night Moth, Slow Echo, Orbital Knot and Swan each run three bars so Ribbons can run from 2:39.6 to 2:58.8.

Silk Curtain (1:42.0–1:51.6) and Northern Lights (4:36.6–4:55.8) raise the initial particle height z₀ from 0.009 to 0.037. Both hold the third mass fraction at 0.3315 and the Jacobi constant at 3.405. The solver adjusts launch speed for each height. Both views use the same 361 sets of speed minima in the 1080p cut. Silk Curtain plots position and horizontal velocity, while Northern Lights plots velocity direction and height. The other 20 studies retain the seventh cut’s sweeps.

Spin Compass, Silk Curtain and Spiral Shell each follow a single Bézier curve in the six camera coordinates. Spin Compass approaches along the band from the outset. Silk Curtain keeps the same midpoint pose. Spiral Shell pitches through 90° to look up at the copper arch without reversing yaw and roll. The recipe generator samples each curve at 33 evenly spaced times for the CLI camera interpolator. All camera paths retain the seventh cut’s timing and orientation.

The recording of *Greenland* by Alex-Productions decays to silence at 188.813 seconds. Dragonfly runs for four bars and one extra beat. The center of its dissolve into Quadrant coincides with the return of the 43.2-second downbeat at 189.0 seconds. A 133 ms pickup retains the attack, with a 67 ms fade-in. The reprise runs at normal speed through its natural ending. The last picture fades to black over two bars. Silence fills the last fractional frame.

| Start | Closing study | Camera and coordinates |
|---|---|---|
| 4:17.4 | Folded Time | Pass under the red sheet formed by three successive x maxima. |
| 4:36.6 | Northern Lights | Bank through the spreading bands of velocity bearing, inclination and height at speed minima. |
| 4:55.8 | Twin Halos | Bank into one of the rings of position and speed at speed minima. |
| 5:15.0 | Double Mirror | Pull back through the blue fan to reveal two sets of velocities at y = 0. The Jacobi constant falls from 3.3390 to 3.2295. |

## Rendering

Use Windows with the .NET 8 SDK, Python with NumPy, Pillow and Matplotlib, and both FFmpeg and FFprobe on PATH. The FFmpeg build needs libx264 and libass. The [intro](../SectionIntro/README.md) needs OpenGL 4.5. The 22 section clips render on the CPU. Title rendering uses the Segoe UI fonts. The recording is external. Set `$music` to the original *Greenland* MP3. The edit and verification scripts expect exactly 8,326,656 samples when decoded at 44.1 kHz.

### Build once for either profile

Run these commands from the repository root, then choose one profile in the same PowerShell session.

```powershell
$film = "studies/SectionFilm"
$music = "D:\tmp\free-music\youtube-audio-library\greenland-by-alex-productions.mp3"
dotnet build src/TotalFractal.Cli -c Release
dotnet build studies/SectionIntro -c Release
```

### 1080p30 preview

The committed recipes are ready to render. To reproduce the preview, use the commands below.

```powershell
$env:SECTION_FILM_PROFILE = "1080p30"
python "$film/rhythm.py" $music
& ".\studies\SectionIntro\bin\Release\net8.0-windows\SectionIntro.exe" opening runs/movie8/intro --fps 30 --duration 43.8
python "$film/render.py" --jobs 2 --workers 10
python "$film/captions.py"
python "$film/edit.py" --music $music
python "$film/review.py"
python "$film/transitions.py"
python "$film/verify.py" --music $music --review --titles
```

The preview is `runs/movie8/review/order-from-chaos-draft-08.mp4`. Open `runs/movie8/review/index.html` beside the MP4, stills, shot list and CSV. Select a shot name to play it, or select a thumbnail to pause on its chosen frame. Use **Add time and shot** while reviewing, then save the notes as text. The player runs locally.

## Fixed camera experiments

The [launch studies](launch-studies) contain twelve fixed views. The two launch-height experiments for Silk Curtain and Northern Lights supply the starting conditions and sweep bounds for the eighth cut. Each pair uses the same fixed view for seven seconds at 720p30. These clips isolate the effects of changing the initial conditions or masses. Render any one from the repository root after building the CLI.

```powershell
& ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe" section studies/SectionFilm/launch-studies/dragonfly-x-at-constant-speed.section.json --cache runs/launch-cache --video runs/dragonfly.mp4 --crf 13
```

| Study | First sweep | Second sweep | What to watch |
|---|---|---|---|
| Spin Compass | m₃ from 0.328 to 0.33395 | x₀ at fixed C | Width of the green loops |
| Silk Curtain | x₀ at fixed velocity | z₀ at fixed C | The folds sharpen or spread |
| Glass Orrery | x₀ at fixed C | x₀ at fixed velocity | Size of the inner triangle |
| Ribbons | C from 3.386 to 3.4364 | Launch pitch offset from −2.5° to 4.7° | Spacing between the coils |
| Northern Lights | Launch yaw offset from −8° to 3° | z₀ at fixed C | Thin strands crossing the broader bands |
| Dragonfly | z₀ at fixed C | x₀ at fixed velocity | Fine arcs around the central spine |

Horizontal starts move from −0.551 to −0.513. Vertical starts move from 0.009 to 0.037, ending at 0.030 for Dragonfly. At fixed C = 3.405 the launch speed adjusts to the local potential. With `initialSpeed` set to about 0.8022 the five directions in the 0.024° fan each keep their own velocity. The horizontal sweep then takes C from 3.38985 to 3.43154 across separate integrations. Each frame blends nearby samples to smooth out changes in the point cloud. See the [section controls](../../examples/sections/evolution/README.md) for the corresponding CLI options.

## Density and native 4K60

After the [common build](#build-once-for-either-profile), select the 3840 × 2160 profile and run `plan.py` before rendering. The generator reads the tracked section catalogues, launch studies and camera paths. It writes the 22 native recipes to `runs/movie8-4k60/recipes/` and leaves the committed preview recipes untouched. The two profiles can reuse matching event data from `runs/movie1/cache/`.

The first block generates and checks the plan without rendering a movie.

```powershell
$env:SECTION_FILM_PROFILE = "4k60"
python "$film/plan.py"
$cli = ".\src\TotalFractal.Cli\bin\Release\net8.0-windows\tfractal.exe"
$recipes = Get-ChildItem runs/movie8-4k60/recipes -Filter *.section.json
if ($recipes.Count -ne 22) { throw "Expected 22 film recipes" }
foreach ($recipe in $recipes) {
    & $cli section $recipe.FullName --check
    if ($LASTEXITCODE) { throw "Invalid recipe $($recipe.Name)" }
}
```

Continue in the same session to render the opening, integrate the sections and assemble the film.

```powershell
python "$film/rhythm.py" $music
& ".\studies\SectionIntro\bin\Release\net8.0-windows\SectionIntro.exe" opening runs/movie8-4k60/intro --height 2160 --fps 60 --ss 2 --duration 43.8
python "$film/render.py" --jobs 2 --workers 8
python "$film/captions.py"
python "$film/edit.py" --music $music
python "$film/review.py"
python "$film/transitions.py"
python "$film/verify.py" --music $music --review --titles
```

The master goes to `runs/movie8-4k60/review/order-from-chaos-4k60.mp4`, with a local `index.html` in the same folder.
For the same AAC packets as the approved preview, replace the `edit.py --music` step above with
`python "$film/edit.py" --preview-audio runs/movie8/review/order-from-chaos-draft-08.mp4`.
Keep the original MP3 for the rhythm and verification steps.

The published film starts with 4.8 seconds of four shots. [opening.py](../SectionShort/opening.py) puts them before
this master. The [Order in Chaos short](../SectionShort/README.md) is cut from the same takes.

The master has **20,078 frames**. Each preview shot has N samples including both endpoints.
The 60 fps recipe splits each of the N − 1 intervals in two, yielding 2N − 1 samples.
Preview frame i and master frame 2i therefore use the same camera pose and parameter value.
The editor holds the last sample for one extra frame under the outgoing dissolve or final
black. The opening runs on its own 60 fps clock. Dissolves last 72 frames, and the final
silence fills the same fractional preview frame at both rates.

The CLI scales splat radius with image height. At 4K the five closest flights (Spiral Shell, Ribbons, Northern Lights, Glass Orrery and Twin Halos) double the number of physical intervals in the 1080p preview and use a point size of 1.02. For a preview with N samples and window radius R the master uses 2(N − 1) + 1 samples and radius 2(R + 1) − 1. This keeps the same smoothing width in parameter space. Other shots retain the preview grid and use a point size of 1.15. The two profiles share physical samples wherever the integration inputs match. Set `$env:SECTION_FILM_PROFILE = "1080p30"` to resume work on the preview.

## Editing individual shots

- [plan.py](plan.py) builds both profiles from the [section catalogues](../../examples/sections), the launch studies and [flights.py](flights.py). With the default `1080p30` profile it replaces manual edits in `recipes/`. Put changes that should reach both profiles in the generator or its sources.
- [flights.py](flights.py) specifies 20 curved paths in the [CLI camera format](../../examples/sections/flights/README.md#camera-controls). Spiral Shell and Ribbons follow orbital bands. Dragonfly and Glass Orrery pass through the folds. Solar Lace and Rose Window keep their straight approaches. Rising Tide ends its third mass sweep at 0.32825728 to stay on the connected rings around 2:05.
- Each physical sample uses 12 trajectories in most binary and triangular systems, 480 in Double Mirror, 1,080 in Twin Halos and 18,240 in the square system. The counts of surviving events and points inside the camera frustum can vary. The renderer drops trajectories that fail its clearance or energy checks.
- Pass original flight IDs to the renderer. For example, `python studies/SectionFilm/render.py 34` rerenders Dragonfly when its recipe changes. The worker caches integrations in `runs/movie1/cache`. Different projections of the same event sequence can share this cache.
- [captions.py](captions.py) draws one transparent strip per frame. The gold value is the center of the physical sweep, interpolated from the first to last source frame including the overlapping dissolves. The CLI blends nearby samples with a Hann window. The first occurrence of each parameter names it. C denotes the Jacobi constant, μ and m₃ are mass fractions, θ₀ is launch elevation and z₀ is launch height. The review page shows the reading for each selected still. Rebuild the relevant title with e.g. `python studies/SectionFilm/captions.py 34` when changing the timing, sweep or wording.
- [edit.py](edit.py) encodes each incoming dissolve with the body of that shot. Run it again after changing a shot to rebuild both affected joins. Pass `--redo` to force a fresh edit. Completed parts are joined without further video compression, with chapters at the cue points. The music is encoded once to AAC.
- [review.py](review.py) extracts the selected frames from the finished MP4. [transitions.py](transitions.py) compares every dissolve with the corresponding two source sequences. [verify.py](verify.py) checks recipe consistency, chapter times, frame continuity, audio and review links. The optional title check compares the digits in the delivered film with three scheduled readings per study.

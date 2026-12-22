# Order From Chaos · Third cut

A 1920 × 1080, 30 fps edit of [The Gate](../SectionIntro/README.md) and 22 perspective flights. The film lasts 10,039 frames (5:34.63). The shot numbers in the table are chronological. The filenames in [recipes](recipes) keep the original study numbers.

## Timing

[rhythm.py](rhythm.py) decodes the original stereo file to mono for analysis only. It measures positive changes in the log spectrum over four frequency bands, using a Hann window of 2,048 samples at 16 kHz and a 5 ms hop. A Fourier peak in the onset envelope over the rhythmic section is near 100 BPM. The strongest short group of pulses in the full recording repeats every four beats. That gives 18 frames per beat and 72 frames per bar.

The first dissolve centers on the accent at 43.2 seconds. The Gate renders for 43.8 seconds, including the second half of that dissolve. Most studies span four bars (9.6 seconds between cuts) with a 36-frame dissolve at each cut. Spin Compass, Spiral Shell, Rising Tide and Glass Orrery each get eight bars. Spiral Shell and Glass Orrery also cover the two beats before the accent at 82.8 seconds in the score and its repeat.

The recording of *Greenland* by Alex-Productions decays to silence at 188.813 seconds. Dragonfly runs for four bars and one extra beat. The center of its dissolve into Quadrant coincides with the return of the 43.2-second downbeat at 189.0 seconds. A four-frame pickup retains the attack, with a two-frame fade-in. The reprise runs at normal speed through its natural ending. The last picture fades to black over two bars. The final 20 ms of padding complete the last video frame.

| Start | Closing study | Camera and coordinates |
|---|---|---|
| 4:17.4 | Folded Time | Follow the folds formed by three successive x maxima. |
| 4:36.6 | Northern Lights | Follow a band into the tunnel formed by velocity bearing, inclination and height at speed minima. |
| 4:55.8 | Twin Halos | Bank into one of the rings of position and speed at speed minima. |
| 5:15.0 | Breathing Trinity | Pull back from the positions at speed minima to reveal all three gravity wells. |

## Rendering

Use Windows, .NET 8, the dependencies for the [intro](../SectionIntro/README.md), FFmpeg with libx264 and libass, FFprobe, and Python with NumPy, Pillow and Matplotlib. The music recording is external. Run these commands from the repository root.

```powershell
$film = "studies/SectionFilm"
$music = "D:\tmp\free-music\youtube-audio-library\greenland-by-alex-productions.mp3"
dotnet build src/TotalFractal.Cli -c Release
dotnet build studies/SectionIntro -c Release
python "$film/rhythm.py" $music
& ".\studies\SectionIntro\bin\Release\net8.0-windows\SectionIntro.exe" opening runs/movie3/intro --fps 30 --duration 43.8
python "$film/render.py" --jobs 2 --workers 10
python "$film/captions.py"
python "$film/edit.py" --music $music
python "$film/review.py"
python "$film/transitions.py"
python "$film/verify.py" --music $music --review --titles
```

Open `runs/movie3/review/index.html` beside the MP4, stills, shot list and CSV. Select a shot name to play it, or select a thumbnail to pause on its chosen frame. Use **Add time and shot** while reviewing, then save the notes as text. The player runs locally.

## Editing individual shots

- [plan.py](plan.py) generated the supplied recipes from the [section catalogues](../../examples/sections). Run it only to regenerate the complete recipe set. It replaces manual edits to these draft recipes.
- [flights.py](flights.py) specifies 20 curved paths in the [CLI camera format](../../examples/sections/flights/README.md#camera-controls). Spiral Shell and Ribbons follow orbital bands. Dragonfly and Glass Orrery pass through the folds. Solar Lace and Rose Window keep their straight approaches. Rising Tide ends its third mass sweep at 0.32825728 to stay on the connected rings around 2:05.
- Each physical sample uses 12 trajectories in most binary and triangular systems, 60 in Breathing Trinity, 1,080 in Twin Halos and 18,240 in the square system. The counts of surviving events and points inside the camera frustum can vary. The renderer drops trajectories that fail its clearance or energy checks.
- Pass original flight IDs to the renderer. For example, `python studies/SectionFilm/render.py 34` rerenders Dragonfly when its recipe changes. The worker caches integrations in `runs/movie1/cache`. Different projections of the same event sequence can share this cache.
- [captions.py](captions.py) draws one transparent strip per frame. The gold value is the center of the physical sweep, interpolated from the first to last source frame including the overlapping dissolves. The CLI blends nearby samples with a Hann window. The first occurrence of each parameter names it. C denotes the Jacobi constant, μ and m₃ are mass fractions and θ₀ is launch elevation. The review page shows the reading for each selected still. Rebuild the relevant title with e.g. `python studies/SectionFilm/captions.py 34` when changing the timing, sweep or wording.
- [edit.py](edit.py) encodes each incoming dissolve with the body of that shot. Run it again after changing a shot to rebuild both affected joins. Pass `--redo` to force a fresh edit. Completed parts are joined without further video compression, with chapters at the cue points. The music is encoded once to AAC.
- [review.py](review.py) extracts the selected frames from the finished MP4. [transitions.py](transitions.py) compares every dissolve with the corresponding two source sequences. [verify.py](verify.py) checks recipe consistency, chapter times, frame continuity, audio and review links. The optional title check compares the digits in the delivered film with three scheduled readings per study.

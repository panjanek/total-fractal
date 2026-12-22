# Crossing the plane

The Gate is a 43-second opening with six timed captions, optional music and a matching clean export. The [full film](../SectionFilm/README.md) uses a 43.8-second version that includes half of the first dissolve. The four original 36-second studies are still available. This separate Windows executable uses TotalFractal.Core and links the existing gravity solver and its supporting types at build time. There is no new CLI command.

## Render from the repository root

Use a .NET SDK that can build .NET 8, the .NET 8 Windows runtime, an OpenGL 4.5 driver and FFmpeg with libx264 on PATH. The opening uses the FFmpeg `ass` filter (libass) and Segoe UI Semibold. The optional gallery uses Python 3 (standard library), FFmpeg with drawtext and the same font.

### The Gate with titles

```powershell
dotnet build studies/SectionIntro -c Release
$intro = ".\studies\SectionIntro\bin\Release\net8.0-windows\SectionIntro.exe"
& $intro opening runs/intro/hd --music "D:\tmp\free-music\youtube-audio-library\greenland-by-alex-productions.mp3"
```

This writes `the-gate-opening.mp4` and `the-gate-opening-clean.mp4` at 1920×1080, 60 fps, with 2× supersampling on each axis. Both are encoded directly from the same frames at CRF 12. The clean file has no titles or audio.

The titled preview uses the first 43 seconds of *Greenland* by Alex-Productions, encoded as AAC with a 25 ms fade at the cut. For a continuous score in a longer edit, use the original track starting at frame zero. The music file is external. Omit `--music` to make both videos silent.

Edit [Opening.ass](Opening.ass) for wording, placement, timing and color. Rebuild to copy the changes beside the executable. For a native 4K render, use `--height 2160`. The captions scale with the output. The `--stills` option samples clean frames before the encoder adds titles.

Use `--duration` to stretch or compress the animation and captions to the requested number of seconds, rounded to the closest frame. Music always runs at its original speed. For the [film edit](../SectionFilm/README.md#rendering), omit `--music`. Use `--fps 30 --duration 43.8` for the preview or `--height 2160 --fps 60 --ss 2 --duration 43.8` for the master. The film scripts add the score after assembling the shots. The caption “This is a Poincaré section.” appears as the crossing marks accumulate on the grid.

The planets start near the center. The opening draws them at 30% of their diameter in the original Gate study, with the same gravity and clearance checks. The camera pulls back to make room for the rising plane as the first phrase fades. The first crossing at 7.60 s plays slowly and the guide lines linger. The second crossing at 10.15 s shows the opposite direction. The camera turns to face the plane, leaving space below the section for the final three phrases. The last phrase stays at full opacity after its fade-in, through the final frame. The camera keeps approaching the section at a decreasing speed as crossings accumulate.

The simulation uses normalized units. For the captions, one revolution of the three primaries (2π time units) represents one year. The interval from 15.55 to 103000 spans about 16,390 years and contains 41,724 crossings. The last line is the theme of the film. The appearance of the section alone does not establish that the orbit is chaotic.

### Original studies and gallery

```powershell
dotnet build studies/SectionIntro -c Release
$intro = ".\studies\SectionIntro\bin\Release\net8.0-windows\SectionIntro.exe"
& $intro all runs/intro --height 720 --fps 60 --ss 2
python studies/SectionIntro/gallery.py runs/intro
```

Open `runs/intro/index.html` locally. Keep the directory together. Each film comes with three PNGs showing an early crossing, the build-up at 18 s and the final section. The gallery script adds a synchronized comparison of studies 2 and 4, a contact sheet and an offline player. Use `--index` on the Python command to refresh just the page.

For a faster check of one study, render stills at times in seconds.

```powershell
& $intro 2 runs/intro/test --stills '4.1,4.2,5.96,15,28,35.98'
```

The first argument selects `opening`, 1 through 4 or `all` (the four original studies). The output is 16:9. Use a height of at least 180 divisible by 18, a positive integer frame rate, and either `--ss 1` for native resolution or `--ss 2` for double resolution on both axes. The default gallery captions and timing assume the supplied studies at 720p60. Rendering again replaces the corresponding output files.

## Choosing an opening

| ID | Study | Plane | First contact | Dots at end | Visual idea |
| --- | --- | --- | --- | --- | --- |
| 1 | Halo | 18° incline | 3.999 s | 29,066 | A wide orbit around the trio draws a ring. |
| 2 | The Gate | Vertical | 4.104 s | 41,724 | Brief guide lines locate each early hit in two coordinates. |
| 3 | Double Thread | Horizontal | 4.734 s | 28,572 | A close pass around the blue planet slows at contact. Two loops leave room in the center for a title. |
| 4 | Crescent | 20° incline | 4.856 s | 31,880 | The Gate's orbit draws a new pattern on a different plane. |

The Gate and Crescent share the same initial conditions, playback clock and opening camera. At 13 s the cameras begin to turn toward their respective planes. Both reach the front view at 26.8 s. By 28 s only the section remains. It fills until 35.6 s and then holds for the cut.

## What the dots mean

Three equal masses form an equilateral triangle. The reference frame rotates with the triangle so the planets stay in place. The fourth body is a massless tracer. The animation accelerates playback of a single integration. The force law and integration accuracy stay fixed as the film speeds up.

Each dot shows the two coordinates of a crossing on the plane. This is a spatial projection of a Poincaré section. It keeps both directions, with blue and cyan for motion along the normal toward the final camera and coral and gold for the opposite direction. The shade varies with the speed perpendicular to the plane. No dots are painted ahead of time.

The adaptive order-18 Taylor solver gives a continuous polynomial within each step. The recorder checks both half-steps, splits at detected turns in the normal direction and bisects sign changes in signed distance. This allows many crossings to fall between consecutive movie frames. The renderer rejects unsafe approaches, escapes, excessive Jacobi drift and crossings outside the square. It never reflects the particle or resets its energy.

## Editing the studies

- `Orbit.cs` defines the launches, planes, size of the square and playback clocks in `Study.Choose`. `Orbit` records crossings and samples the visible part of the trail.
- `Camera.cs` controls the opening angle, orbit, framing and final view along the plane normal.
- `Film.cs` controls trail exposure, flashes and color. Early marks are large and bright. They shrink as the density grows.
- `Raster.cs` and `stage.glsl`, `light.glsl`, `post.glsl` draw the scene, composite the light from the points and resolve the image.
- `Program.cs` writes stills or streams frames to FFmpeg for H.264 encoding at CRF 12 for the opening and CRF 14 for the earlier studies.
- `gallery.py` and `gallery.html` build the comparison and player. Update the shot descriptions, crossing counts and jump times if the orbits change. The renderer prints the counts and first six times for each study.

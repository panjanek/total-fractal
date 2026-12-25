# Billiards in Motion · draft 02

This edit runs for 4,920 frames at 1920 × 1080 and 30 fps. It pairs 17 eight-second studies with three later eight-second takes and a four-second ending. [The cut list](recipes/cut.json) gives the order, source recipes, frame offsets, representative stills, parameter ranges and camera moves. The first 17 entries are the main gallery. Alternate takes follow in playback order.

## Build the local gallery

Run these commands in PowerShell from the repository root on Windows. Use .NET 8 or later with the .NET 8 desktop runtime, Python 3.10+ with NumPy, Pillow and Matplotlib, and FFmpeg with libx264 and FFprobe on PATH. The contact sheets use Segoe UI and Consolas.

```powershell
$music = 'D:\tmp\free-music\youtube-audio-library\8-Interstellar Mood - Nico Staf.mp3'
dotnet build studies/BilliardFilm -c Release
python studies/BilliardFilm/render.py
python studies/BilliardFilm/edit.py $music
python studies/BilliardFilm/gallery.py
python studies/BilliardFilm/verify.py $music
python studies/BilliardIntro/render.py
python studies/BilliardIntro/review.py
```

Open `runs/billiard-film-02/gallery/index.html`. A thumbnail loops its silent clip. Its time button jumps to the same shot with music. The film, stills, clips, cue sheet and HTML travel together in that folder. Keep the recording and generated media outside Git.

- To use the original 1080p masters for the unchanged stadium and moving-circle shots, pass `--originals 'D:\tmp\total-fractal-files\billiards-cli-1080p'` to `render.py`. This was the shortcut used for draft 02. Omit it when changing those recipes.
- To regenerate selected clips, use `render.py --only pinwheel undertow citadel citadel-return`. Use `--keep` only to resume an interrupted batch with unchanged inputs. Rerun the edit, gallery and checks after replacing clips.
- For a quick frame without its inset, run the following command after building. The frame number is zero-based. The optional width must be a positive multiple of 32. The final optional argument selects a palette.

```powershell
studies/BilliardFilm/bin/Release/net8.0-windows/BilliardFilm.exe studies/BilliardFilm/recipes/cut.json pinwheel pinwheel.png 128 960 deep
```

## Picture

The separate C# study links the CLI's CPU billiard, camera, density and video code. It reads the [existing stadium and square recipes](../../examples/billiards) and adds a rounded rectangle solver for this film. Each output frame samples a fixed table. Movement between frames changes the domain for the next ensemble. Impacts are specular and the walls impart no velocity.

The renderer exports the table dimensions for each frame to `runs/billiard-film-02/tables.json`. [The inset script](inset.py) draws at three times the display size and composites a 338 × 214 guide at lower right. Pale lines mark straight walls, mint marks curves, amber marks obstacles and the dashed line is Citadel’s section. The white ball follows an independent illustrative path with [substepped reflections](tracer.py) and a 0.7-second trail. Its display speed is fixed with respect to the inset, even as the scale of the drawing changes. The guide and subtitle are part of each MP4 and survive fullscreen playback. This keeps film graphics out of the CLI.

| Recipe setting | Meaning |
| --- | --- |
| `holdStart`, `holdEnd` | Frames at a fixed shape before or after a transition. The surface camera and inset ball keep moving. |
| `caption`, `seed` | Single-line subtitle and launch choice for the independent inset ball. |
| `source` | Name under `examples/billiards`, without the file suffix. The film overrides frame count and poster. |
| `start` | First frame in the 900-frame moving-circle track. Both moving obstacles span 56% of the square and the camera makes a full turn at fixed distance in 30 seconds. |
| `a`, `b` | Initial and final rounding fractions. Zero gives corners and one gives fully curved sides. For Box Bloom and Turning Star this applies to the obstacle. |
| `yaw`, `turn`, `pitch`, `zoom` | Rounded-table surface camera. Angles are degrees and turn is the change in yaw. |
| `ss`, `gain`, `palette` | Samples per axis on a map, intensity scale where used and colour lookup. |

**Pinwheel** uses nine samples per pixel and indigo through turquoise for angular momentum after seven hits. **Undertow** uses four samples and violet through gold to coral for signed tangential speed after six hits. Subpixel variance and the concentration of nearby edges dim the densest bands.

**Citadel** follows 360 starts for 30,000 impacts each. The two shots cover rounding fractions 0.803–0.891 and 0.891–1.000. Each centre-line crossing contributes horizontal position and velocity, reflected in both axes. The density favours low initial stretching. A centred nine-frame weighted average calms the fine islands before the diagram is added. The navy, teal and pale gold scale leaves the background dark.

## Holds and introductions

In the first Glass Marble and in Pearl the final shape lasts just over one second. Glass Marble reaches a circle. Pearl and the second Citadel reach ellipses. Turning Star ends with straight edges. Undertow and Box Bloom begin with a pause on the original shape. The last Glass Marble reaches a sphere before the final fade. These changes use the same music cues as draft 01, preserved in commit `3f53531`.

The [silent introduction experiments](../BilliardIntro/README.md) live separately from the scored cut. Generate them to complete the gallery links. The main render and the music edit can run independently of them.

## Sound and checks

[The rhythm analysis](rhythm.py) measures changes in four frequency bands of the supplied 164-second recording. Its near-one-second pulse has strong four- and eight-second repetitions. The cut follows these groups with straight cuts and a final fade. The recording plays once at original speed, reduced by 3 dB to give the AAC encode headroom. The draft uses the entire track and stereo AAC at 48 kHz. Only the final shot receives a second video encode for the fade.

[The verification script](verify.py) decodes the film, checks the first second of every cut against the standalone video, checks timing, stills, diagrams and the last frame, and compares the audio with the local source in four-second blocks.

For an optional Citadel comparison, add `--previous-citadel 'D:\tmp\total-fractal-files\billiards-cli-1080p\rounded-corners\citadel.mp4'` to the verification command. The test compares the same rounding intervals, downscales to 480 × 270 and excludes the rightmost 80 pixels containing the inset. It measures the mean absolute second difference of luma in time divided by the overall luma standard deviation. This counts genuine motion as well as flicker.

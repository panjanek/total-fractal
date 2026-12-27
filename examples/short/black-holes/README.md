# Black-hole short

A 45 s vertical film (1080x1920) to the start of "Just Dance" by Next Route. Three black holes circle each
other among the stars, then the same scene turns into the picture that `tfractal flow black-holes` makes.

![Five upright frames, from three glowing black holes among stars to flat coloured shadows with finely repeated edges](../../images/black-hole-short.jpg)

Frames at 0:10, 0:22, 0:28, 0:34 and 0:38.

```powershell
dotnet build -c Release scratch/Inventions/Inventions.csproj
python -B examples/short/black-holes/make.py --stills b0,b4,b9,b15.5,b16.5,b21   # frames at these bars, on one sheet
python -B examples/short/black-holes/make.py                                     # the film with its titles and music
python -B examples/short/black-holes/make.py --clean --name black-holes-clean    # without the titles
```

It needs Python with NumPy and Pillow, FFmpeg, and the lab in `scratch/Inventions`, which runs the shader.
Output goes to `D:\tmp\total-fractal-files\black-holes-short` (`--out`), the song comes from `--music`. The film
is rendered in 2 s parts. A stopped run continues where it was, and after a change only the parts it affects
are rendered again. `--ss` sets the samples per pixel side (2 for drafts), `--fps` the frame rate.
The draft (30 fps, `--ss 2`) took 15 minutes on an Intel Arc integrated GPU. Do not start a second run with the
same `--out` while one is rendering, because they share the `work` folder.

The final version is rendered in 4K, and a 1080x1920 version is scaled down from it:

```powershell
python -B examples/short/black-holes/make.py --size 2160x3840 --fps 60 --ss 3 --blur .5 --copy 1080x1920 --name black-holes-short-4k60
```

This took 4 h 18 min on the same GPU and gave 448 MB in 4K and 104 MB in 1080x1920.

- **`--ss 3` in 4K** gives the smaller version 36 samples per pixel. Measured against a near-perfect render, its error is
  2.1 levels of 255, against 7.4 for 1080p with `--ss 2`. 4K with `--ss 4` would take nearly twice as long.
- **`--blur .5`** keeps the shutter open for half of each frame. The samples of a pixel are taken at different moments,
  so it costs no time. The shutter closes early at a cut.
- **The ray step** stays as it is. Half the step takes 1.9 times as long and visibly changes at most 0.2 % of the pixels.

Titles, colour conversion and music are a last pass over the finished parts. A change to them needs no new
rendering and took about 1.5 minutes. The pass also turns the lab's BT.601 colours, which its files do not
declare, into labelled BT.709. Phones assume BT.709 at this size and would show the pink and cyan shifted.

## The cut

The song runs at 128 BPM, so a bar is 1.875 s, and its first beat is at 0.047 s. Times in `make.py` are in bars.

| Bars | Seconds | Song | Picture |
|---|---|---|---|
| 0-8 | 0-15 | quiet, hi-hats from bar 4 | Orbits. The camera rises from the orbital plane until the whole path is in view. One hole crosses the centre on every bar. |
| 8-12 | 15-22.5 | bass comes in | Colour starts at the rims of the holes and spreads until it has replaced the stars. Discs and trails fade. |
| 12-15 | 22.5-28 | groove | One hole takes its colour on each beat. The orbit shrinks. |
| 15-16 | 28-30 | hush | The shadows fold into each other and the light goes down. |
| 16-20 | 30-37.5 | drop | One bar each: cube of eight, ring of five, tetrahedron, dive into a ring of six. |
| 20-22 | 37.5-41.3 | | Zoom, 74 times, into the seam between the three merged shadows. |
| 22-24 | 41.3-45 | gap from bar 23.5 | The orbit opens again, the colour drains away, and the last frame leads into the first. |

## Titles

| Bars | Seconds | Text |
|---|---|---|
| 0-2.6 | 0-4.9 | ORBITING / BLACK HOLES |
| 8-10.5 | 15-19.7 | TRACING / RAYS OF LIGHT |

They use the bold style of the [other shorts](../README.md#title), a little above the centre. The first is on
screen from frame 0, so it is on the cover as well. The second fades in over a second as
the bass enters. They fade out over 0.8 and 1 s.
Words, times and style are `TITLES` and `TITLE_STYLE` in `make.py`. The font is the Windows Bahnschrift.

## Cover

```powershell
python -B examples/short/black-holes/cover.py
```

renders one moment of the film again (1.35 s, `--t`) in about 20 seconds, with the title above the holes instead of across
them. The holes and the camera are the film's. Only the picture is widened (`--widen 1.27`) and moved (`--shift .03,.365`),
which leaves dark sky at the top. The title starts 14.6% from the top, inside the middle 3:4 that a profile grid shows.
It writes to `D:/tmp/total-fractal-files/black-holes-short/thumbnail`: `black-holes-short-cover.png`
(2160x3840, the size YouTube recommends for Shorts), `black-holes-short-cover_1080.jpg` (1080x1920) and the frame
without the title.

## Music credit

[Audio Library](https://www.audiolibrary.com.co/next-route/just-dance) lets YouTube videos use the song, also monetised
ones, with this unchanged text in the description. Use outside YouTube needs the artist's permission.

```text
Music: Just Dance by Next Route https://nextroutemusic.gumroad.com/
Free Download / Stream: https://links.al/LDr
Promoted by Audio Library: https://links.al/youtube
```

## What is computed and what is staged

- **Light** is traced exactly as in the CLI mode, for charged black holes at rest, in every frame of the film.
  The stars, the discs and the trails are bent the same way. The second and third copies of a disc
  or trail are images of it, not extra objects.
- **The path** is the figure eight of three equal masses under Newton's gravity (Chenciner and Montgomery, 2000),
  integrated in `figure_eight()`. It is not the motion of these holes. At rest they exert no force on each other,
  which is what makes the light paths exact. Each frame treats them as standing still. The shrinking of the orbit
  is staged as well.
- **The spreading colour** is a front on the distant sky that starts behind the camera. Light from there reaches the
  camera only by turning round a hole, so it shows first as thin rings at the rims.
- **The discs** are drawn, not simulated. The side that turns towards the camera is brighter, as it would be.
- **The faint chequer inside the holes** marks where on the hole each ray falls in. The CLI mode has plain colours.
- **The colours** are purer than in the CLI mode. `VIVID` in `make.py` is the share of white taken out of the sky
  palettes, and the holes have their own saturated colours.

The zoom target came from a search for windows with an even mix of all three colours at every depth. Below about
1/70 of the first width the outlines flatten into stripes, so the zoom stops there.

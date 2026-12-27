# Vertical shorts from the vortex reel

These five 9:16 cuts (1080x1920, 28.7 s) reuse the [Vortex reel](../reels/vortex.reel.json).
Set `work` and `music.file` in the reel recipe to your local paths, then [render the reel](../../README.md#reels-takes-cut-to-music)
and keep the intermediate clips. Run the scripts from the repository root with Python, NumPy, Pillow,
FFmpeg and FFprobe installed. The title in v4 uses the Windows Bahnschrift font.

The [black-hole short](black-holes/README.md) is a separate film with its own shader, song and cover script.

For the default `fhd30` clips, [render the two portrait shots](#how-a-shot-becomes-vertical) before
running v1 at full size. With [4K60 clips](#from-the-4k60-reel) the script can crop both from the originals.

```powershell
python examples/short/make_short.py examples/short/v1-drop-dive.short.json
python examples/short/make_short.py examples/short/v1-drop-dive.short.json --scale 0.5    # quick 540x960 look
python examples/short/make_short.py examples/short/v1-drop-dive.short.json --board-only   # storyboard only
```

The video and a storyboard (`<name>_board.jpg`, the middle frame of every shot) go to `short` in the reel's
work folder, here `D:\tmp\total-fractal-files\reels\vortex\short` (or `--out`).

## How a shot becomes vertical

- **Turned** (`"src": "fhd"`, the default): the whole 1920x1080 reel frame turned a quarter (`"rotate": "cw"` or
  `"ccw"`) is exactly 1080x1920, with no scaling and nothing cropped. The pictures have no natural "up", so this
  suits almost every take.
- **Portrait** (`"src": "portrait"`): for takes whose subject already stands upright in the middle of the frame
  (the cubic split at 0:58, the split twins at 1:20), a fresh 1080x1920 render from the reel's own bake. The CLI
  keeps the half-height when the aspect changes, so this is the middle vertical band of the reel frame at full
  resolution, for the cost of a 1080p frame (`s03` 10 min, `d04` 8 min):

  ```powershell
  $cli = "./src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe"
  $work = (Get-Content examples/reels/vortex.reel.json -Raw | ConvertFrom-Json).work
  New-Item -ItemType Directory -Force "$work/short/src" | Out-Null
  foreach ($clip in "09-s03-cubic-split-ink", "12-d04-split-inferno-twins") {
      & $cli take "$work/$clip.take.json" --frozen --bake "$work/$clip.bake.json" `
          --profile fhd30 --profiles examples/reels/profiles.json --width 1080 --height 1920 `
          --video "$work/short/src/${clip}_portrait.mp4"
  }
  ```

- **Band** (`"src": "band"`): the middle 608x1080 of the reel frame scaled up 1.78x, as a stand-in until a
  portrait render exists.

## The music and the cut

The music runs from bar 7 of the song (40.24 s) for 40 beats (5 bars of 8, 28.7 s): one bar of build (quieter
from 43 s), the drop on beat 8 (45.99 s in the song, 5.73 s into the short), then four loud bars to the end of
the phrase at 68.98 s. Every cut lands on a beat.

All five share a shape that suits shorts: a short hook of the most dynamic picture first (one beat, 1.5 in v4),
then calmer shots until the drop, with room for a title (dark orbit or ghost shots; v4 dives through a split
slice instead), a hard cut with a white flash on the drop, a montage of every mode (Lyapunov, orbits and ghosts,
escape, basins, slices), and a last shot that leads straight into the hook, so the platform's loop has no seam.

| Version | Hook | Pace after the drop | Character |
|---|---|---|---|
| `v1-drop-dive` | neon dust dive | 2-4 beats | the all-round cut |
| `v2-lyapunov-led` | Lyapunov flame zoom | 4 beats | calmer, every world readable |
| `v3-attractors` | rainbow orbit walk at 3x | 2 beats, mostly orbits/ghosts | suits a "Strange Attractors" title |
| `v4-beat-cuts` | neon dust dive, 1.5 beats, then the split neon dive down to the drop | 1 beat (6 worlds), then 2 | 18 worlds, highest energy; the only one with a title |
| `v5-zoom-journey` | flame dive | 4 beats, 6-frame dissolves | one continuous fall inward |

## Shot fields

`clip` (the work-folder stem, `NN-name`), `t` (seconds into the clip, its cross-fade handles included: 8 frames
at 30 fps, 15 at 60) or `end` (where the shot stops instead: the last shot of every version has `end` equal to
the hook's `t`, which makes the loop exact), `beats`, `src`, `rotate`, `speed` (whole numbers avoid judder),
`reverse` (plays the window backwards: the dragons pull-out becomes a dive), `in` (`cut`, `flash` or `dissolve`
with `frames`). The script prints, for every shot, where that moment is in the reel, and refuses a shot that
runs off its clip.

## Title

A spec's `"title"` puts text over the opening, drawn like the thumbnails' (`examples/common/titles.py`).
`v4-beat-cuts` has "STRANGE / ATTRACTORS" from the first frame to the drop (`"beats": [0, 8]`), where the
flash takes it away. `"fadeIn"` and `"fadeOut"` (seconds, default 0) soften either end; the style fields
(`colors`, `align`, `x`, `y`, `width`, `outline`, `halo`, ...) are `titles.py`'s, as in the thumbnails.

- **From the first frame.** Viewers decide in about a second whether to stay. The first frame is also
  what the platforms offer as the cover. So the title doesn't wait for the hook to end.
- **Gone at the drop.** It is on screen for 5.75 s, long enough to read two words several times, and
  leaves the second half of the loop clean. When the short loops, it comes back with the hook.
- **Upper third, centred.** The block is 80% of the width and starts 13.5% from the top. That keeps
  it clear of the status and search bar at the top, the action buttons on the right (from about half
  the height down), and the caption and channel block in the bottom quarter, on YouTube Shorts,
  TikTok and Reels alike.
- **Bahnschrift Bold Condensed.** It is emboldened, with a hard dark outline (`"outline": 0.007`) over a
  soft halo. The footage behind it changes from bright cyan to purple to green. The second line is
  gold (`#ffd23f`), which stands out on all three, where the thumbnails' ice blue gets lost on the cyan hook.

## From the 4K60 reel

Times are in seconds, so the same compositions cut the same moments from the clips of another profile and
rate, turned and scaled down to 1080x1920 (sharper than the 1080p clips, and 60 fps):

```powershell
python examples/short/make_short.py examples/short/v1-drop-dive.short.json --profile 4k60 --fps 60
```

The portrait shots need no renders of their own here: a 4K frame's middle band is 1215x2160, wider than the
short, so `"src": "portrait"` takes it from the reel clip (marked `band*` in the printed table) and scales it
down. Flashes and dissolves keep their length in seconds (a flash is 8 frames at 60 fps). Outputs carry the
profile, e.g. `v4-beat-cuts_4k60.mp4` and `v4-beat-cuts_4k60_board.jpg`, next to the 1080p cuts.

`v4-beat-cuts_4k60.mp4` (the reworked v4 with its title, about 115 MB) took 2 min 22 s to cut from the 4K
clips, measured before the title was added.

# Three Flights · Hidden Geometry of Chaos

A 1080 × 1920, 60 fps Short cut from [Billiards in Motion](../BilliardFilm/README.md).
The final edit lasts 1,986 frames (33.1 s). The first 372 frames use the
[stadium solver](../BilliardIntro/orbit.py). Three consecutive free-flight lengths,
divided by the stadium width, give one point. At each new bounce the oldest
length drops out. The ball illustrates the motion while the cloud runs on a
much faster clock and approaches 2.4 million observations.

## Build the final cut

Run from the repository root on Windows with Python 3.10+, NumPy, Pillow,
Matplotlib, Segoe UI, FFmpeg with libx264 and FFprobe. Use the clean 3840 × 2160,
60 fps studies in `runs/billiard-film-09-uhd-high/raw/`. The landscape movie
already includes its own captions and table diagrams, so the Short needs
the individual clean files. Pass `--media DIR` to use a copy of that folder.

If the clean clips are missing, build the CLI and the film project with the
.NET 8 SDK. Render only the required studies with the high sampling recipe.
This step can take hours. It needs no music.

```powershell
dotnet build src/TotalFractal.Cli -c Release
dotnet build studies/BilliardFilm -c Release
$env:BILLIARD_PROFILE = 'uhd-high'
python studies/BilliardFilm/render.py --only opening doublet orchid crossing nautilus pearl undertow pinwheel square-nautilus turning-star glass-marble-end
Remove-Item Env:BILLIARD_PROFILE
```

The `opening` selection supplies `raw/stretch.mp4`. For cut C also include
`square-orchid` and `citadel-return`. An existing complete high sampling render
already includes all of these files.

```powershell
$short = 'studies/BilliardShort'
$music = 'D:/music/run-by-kv.mp3'
python "$short/make.py" --check
python "$short/make.py" --music $music
python "$short/verify.py"
```

Set `$music` to the local recording of *Run* by KV. Output goes to
`runs/billiard-short/Three-Flights-1080x1920-60fps.mp4`. Each cut has its own
directory of lossless intermediates. Rebuilding replaces that cut's outputs.
The final opening renders at 2160 × 3840 and scales down to portrait HD.
The last camera pose matches the first clean surface before the dissolve.
Delivery uses H.264 High, CRF 10, BT.709 and stereo AAC at 48 kHz.
[Verification](verify.py) checks stream properties, every video timestamp and
the keyframe at each cut, then decodes both streams.

## Edit decisions

[The recipe](cuts.json) stores the song offset, BPM, captions, tracer speed
and the three edit lists. A source range runs from `inFrame` inclusive to
`endFrame` exclusive on the 60 fps source clock. Each bar is four beats at
116 BPM. [The planner](settings.py) rounds absolute cut times so fractional
frames do not accumulate. The music starts at 33.058 seconds, just ahead of
the attack. Run `python studies/BilliardShort/rhythm.py $music` to inspect
the spectral flux and the first 16 downbeats.

| `--cut` | Frames | Opening and montage |
|---|---:|---|
| `final` (default) | 1,986 | Draft 02 with supersampled graphics and an aligned transition |
| `02` | 1,986 | A with a 3.5× faster tracer and two captions between the table and cube |
| `A` | 1,986 | Text-free opening followed by eleven studies |
| `B` | 2,234 | Three illustrated measurements, a live count and a longer ending |
| `C` | 1,986 | Tighter crops, three vertical strips and a sphere-to-ball loop |

The early cuts preserve the edit decisions and use the shared export pipeline.
The table in [the film study](../BilliardFilm/README.md#higher-sampling-for-draft-09)
lists the source sample counts. The `cw` and `ccw` views rotate the clean frame
by a quarter turn. The `close` and `tight` views use a central portrait crop.
`gate` and `whole` extend the dark background to keep the surface visible.
Cut C's [loop](loop.py) is specific to the last Glass Marble frames and
the first ball position.

```powershell
foreach ($cut in 'A','B','C') {
    python "$short/make.py" --cut $cut --music $music
}
python "$short/gallery.py"
```

Open `runs/billiard-short/index.html` to compare those three cuts locally.

## Covers

`python studies/BilliardShort/covers.py` draws the two simulation-based
covers in `runs/billiard-short/covers/`. Both use the position of the ball at
frame 261. Electric and Three Flights have separate palettes, camera angles
and sample counts. The [landscape cover](../BilliardFilm/thumbnail.py) uses
the same orbit. These scripts can generate their own orbit cache without
any of the rendered movies or audio files.

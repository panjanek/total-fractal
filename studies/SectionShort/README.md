# Order in Chaos · Shorts and the final opening

Two things made from the finished 4K takes of [Order From Chaos](../SectionFilm/README.md):

- **Order in Chaos**, a 1080 × 1920, 60 fps short of 11 studies in 12 shots. One version is cut to *Greenland* (28.8 s),
  one has no music, and one is cut to *Sacred Heart* (28.2 s).
- **The opening of the published film**, 4.8 seconds of four shots placed before the 4K master.

## Build

Run from the repository root on Windows with Python 3.10+, NumPy, FFmpeg with libx264, FFprobe and Segoe UI Black.
First build the `4k60` profile of the film, as [described there](../SectionFilm/README.md#density-and-native-4k60), up to
and including `review.py`. The scripts read `raw/`, `recipes/` and `review/` in `runs/movie8-4k60`. That render takes hours.
The cuts themselves take minutes.

```powershell
$cut = 'studies/SectionShort'
$greenland = 'D:/music/greenland-by-alex-productions.mp3'
$sacred = 'D:/music/sacred-heart-by-mehul-choudhary.mp3'
python -B "$cut/opening.py" --music $greenland        # order-from-chaos-final-4k60.mp4
python -B "$cut/short.py" --music $greenland          # the short, with and without music
python -B "$cut/sacred_heart.py" --music $sacred      # the same studies at 85 BPM
python -B "$cut/verify.py" short sacred --greenland $greenland --sacred-heart $sacred
python -B "$cut/drafts.py" --music $greenland A B C   # the three 30 fps cuts the short was chosen from
```

Output goes to `runs/section-short`. The songs are not in the repository.

| File | Contents |
|---|---|
| [cuts.py](cuts.py) | The edit lists of A (The Dive), B (One Orbit) and C (Three Sparks): study, time in the film, length, speed, view |
| [picture.py](picture.py) | How a wide 4K take becomes an upright picture, and the ORDER IN / CHAOS title |
| [short.py](short.py) | The final short, which is cut A at 60 fps with its first and fifth studies swapped |
| [sacred_heart.py](sacred_heart.py) | The second song. `BEATS` has the cuts in beats, `STARTS` and `STEPS` the source frames |
| [opening.py](opening.py) | The four shots before the film, the moved chapters and the joined soundtrack |
| [media.py](media.py) | Paths, source takes and FFmpeg helpers |

## Notes

- **Views.** `P` is an upright crop of the take. `R` and `L` turn the whole wide picture a quarter.
- **Times** in `cuts.py` are on the film's clock without the 4.8 s opening.
- **Shot 3** plays at 1.5 times the speed of its take, so half of its moments lie between two 60 fps frames. `short.py`
  renders those moments with the CLI (`quadrant60.mp4`, 3 to 6 minutes) and reuses the file when it exists. Delete it
  after a change to the Quadrant recipe.
- **The loop.** The last shot is the same flight that leads into the opening shot, with a 0.3 s dissolve. The music
  blends back to the moment before the excerpt starts.
- **Opening.** The film's picture is copied without another encode. The sound is built again from the song, so the
  result has one continuous AAC stream.

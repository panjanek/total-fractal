"""Build the offline A/B/C comparison after rendering all three preview cuts."""

from settings import CUTS, FPS, NAMES, call, layout
from settings import WORK as DEST

TITLES = {"A": "Three Flights", "B": "One Point", "C": "Through the Folds"}
COPY = {
    "A": "The ball keeps moving as the cube fills. The first fold takes over the frame, followed by a run of one-bar cuts. No titles.",
    "B": "Three colored paths explain the coordinates. Longer flights carry the camera inside the surfaces. The final sphere fades as the drums fall away.",
    "C": "The pattern appears earlier. Tight crops and three vertical strips alternate with full views. The last sphere becomes the ball on replay. No titles.",
}
POSTERS = {"A": 4.56, "B": 1.72, "C": 10.85}
CUES = {"A": (0, 6.21, 10.345, 28.96), "B": (0, 8.28, 12.41, 33.10), "C": (0, 4.14, 8.28, 31.03)}


def build(k):
    clip = NAMES[k] + ".mp4"
    duration = sum(j[-1] for j in layout(k)) / FPS
    call(
        [
            "-ss",
            str(POSTERS[k]),
            "-i",
            DEST / clip,
            "-an",
            "-vf",
            "scale=720:1280:flags=lanczos:in_color_matrix=bt709:out_color_matrix=bt601",
            "-frames:v",
            "1",
            "-q:v",
            "1",
            DEST / (k + ".jpg"),
        ]
    )
    cue = "".join(
        f'<button data-cue="{t}">{label}</button>'
        for t, label in zip(CUES[k], ["Start", "Surface", "Orchid", "Finale"])
    )
    return f"""<section>
    <div class="top"><b><em>{k}</em>{TITLES[k]}</b><span>{duration:.1f} s</span></div>
    <video aria-label="{TITLES[k]}" preload="none" poster="{k}.jpg" controls playsinline loop src="{clip}"></video>
    <nav>{cue}</nav>
    <p>{COPY[k]}</p><a href="{clip}" download>Save MP4 &nbsp; ↓</a></section>"""


body = "".join(build(k) for k in CUTS)
template = """<!doctype html>
<html lang="en"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Billiards in motion · Three vertical cuts</title>
<style>
*{box-sizing:border-box}html{background:#070b15;color:#f1f5ff;font:16px/1.45 'Segoe UI',system-ui,sans-serif}
body{max-width:min(1200px,125vh);min-width:min(960px,100%);margin:0 auto;padding:24px 24px 40px}
h1{font-size:clamp(24px,3vw,34px);line-height:1.08;letter-spacing:-.04em;margin:0 0 6px}
header,.top,nav,footer{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap}
header{margin-bottom:20px;padding-bottom:18px;border-bottom:1px solid #253044}
header div{font-size:14px;color:#a6bad1}
label{font-size:14px}input{accent-color:#74efda;vertical-align:-2px}
main{display:grid;grid-template-columns:repeat(3,1fr);gap:clamp(18px,2.7vw,34px)}
.top{margin-bottom:10px}.top b{font-size:19px;font-weight:600;letter-spacing:-.025em}
em{display:inline-block;font:600 16px Consolas;color:#6ef5db;margin-right:10px}
span,footer{font:14px Consolas;color:#9eb0ca}
video{display:block;width:100%;aspect-ratio:9/16;background:#00040f;border-radius:10px;outline:1px solid #28364d}
section.active video{outline-color:#80eed8}
nav{flex-wrap:nowrap;gap:4px;margin:12px 0}
button{color:#dfeaf9;background:#152034;border:1px solid #293953;border-radius:6px;cursor:pointer;padding:7px 3px;flex-grow:1;font:500 13px 'Segoe UI',system-ui,sans-serif}
button:hover,button:focus{border-color:#6ef5db;color:#75efdc}
p{font-size:14px;color:#bac9dc;line-height:1.5;margin:6px 0 12px}
a{font-size:14px;font-weight:600;color:#72e7d5;text-decoration:none}
footer{padding-top:18px;border-top:1px solid #253044;margin-top:24px}
@media(max-width:850px){body{max-width:460px;min-width:0;padding:20px 16px}main{grid-template-columns:1fr;gap:34px}}
</style>
<header><div><h1 style="color:#f3f6fe">Billiards in motion</h1>Three edits for a vertical screen</div>
<label><input type="checkbox" checked id="loop"> Loop playback</label></header>
<main>@@</main>
<footer><span>KV · Run &nbsp; / &nbsp; 116 BPM</span><span>1080 × 1920 &nbsp; / &nbsp; 60 fps</span></footer>
<script>
const videos=[...document.querySelectorAll('video')]
for(const v of videos){
  v.addEventListener('play',()=>{
    for(const w of videos){if(w!==v)w.pause()}
    v.closest('section').classList.add('active')
  })
  v.addEventListener('pause',()=>v.closest('section').classList.remove('active'))
  for(const btn of v.parentElement.querySelectorAll('button')){
    btn.onclick=()=>{v.currentTime=Number(btn.dataset.cue);v.play()}
  }
}
document.querySelector('#loop').onchange=e=>videos.forEach(v=>v.loop=e.target.checked)
</script></html>"""
(DEST / "index.html").write_text(template.replace("@@", body), encoding="utf-8")
call(
    [i for k in CUTS for i in ["-i", DEST / (k + ".jpg")]]
    + [
        "-filter_complex",
        "[0:v]scale=360:640[a];[1:v]scale=360:640[b];[2:v]scale=360:640[c];[a][b][c]xstack=inputs=3:layout=0_0|368_0|736_0:fill=0x20324a",
        "-frames:v",
        "1",
        "-q:v",
        "1",
        DEST / "comparison.jpg",
    ]
)
print("Gallery", [(p.name, p.stat().st_size) for p in DEST.iterdir()])

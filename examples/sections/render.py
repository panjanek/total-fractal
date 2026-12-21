"""Batch the native section command and assemble an offline catalogue."""
import argparse
from concurrent.futures import ThreadPoolExecutor
from html import escape
import json
from pathlib import Path
import subprocess
import time

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[1]
CLI = ROOT / 'src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe'
CACHE = ROOT / 'runs/section-cache'
FILES = sorted(HERE.glob('*.section.json'))


def render(path, options):
    slug = path.name.split('.')[0]
    still, movie = (options.out / (slug + ext) for ext in ('.png', '.mp4'))
    if options.skip and still.exists() and (options.stills or movie.exists()):
        return True
    args = [CLI, 'section', path, '--cache', CACHE]
    if options.workers:
        args += ['--workers', str(options.workers)]
    if options.stills:
        poster = json.loads(path.read_text(encoding='utf-8')).get('poster', 0)
        args += ['--out', still, '--frame', str(poster)]
    else:
        args += ['--poster', still, '--video', movie, '--crf', '15']
    log = CACHE / (slug + ('.still.log' if options.stills else '.movie.log'))
    print('Starting', slug, flush=True)
    start = time.monotonic()
    with log.open('wb') as stream:
        result = subprocess.run(args, stdout=stream, stderr=subprocess.STDOUT)
    success = result.returncode == 0
    print('Ready' if success else 'Failed', slug, round(time.monotonic()-start,1), 's', flush=True)
    if not success:
        print(log.read_text(encoding='utf-8',errors='replace')[-600:], flush=True)
    return success


def gallery(out):
    cards = []
    for path in FILES:
        r = json.loads(path.read_text(encoding='utf-8'))
        slug = path.name.split('.')[0]
        if not (out/(slug+'.png')).exists():
            continue
        name = escape(r['name'])
        links = f'<a href="{slug}.png">Still ↗</a>'
        preview = f'<a href="{slug}.png"><img src="{slug}.png" alt="{name}"></a>'
        if (out/(slug+'.mp4')).exists():
            preview = f'<video aria-label="{name}" controls loop playsinline preload="none" poster="{slug}.png" src="{slug}.mp4"></video>'
            links += f'<a href="{slug}.mp4">Video ↗</a>'
        target = r.get('to',{}).get('jacobi')
        energy = str(r['jacobi']) + (f' → {target}' if target else '')
        tags = r['system']+' '+str(r['dimensions'])+'D'
        cards.append(f"""<article data-system="{r['system']}" id="{slug}">
        {preview}
        <header><span>{slug[:2]} &nbsp; {tags}</span><div>{links}</div></header>
        <h2>{name}</h2><p>{escape(r['description'])}</p>
        <details><summary>{escape(r['event'])} &nbsp; · &nbsp; C = {energy}</summary>
        <p>Axes &nbsp; {escape(r['axes'])}<br>Color &nbsp; {escape(r['color'])} &nbsp; {r['range']}<br>
        Time &nbsp; {r['time']:,} &nbsp; · &nbsp; {r.get('orbits',1):,} launches</p>
        <code>examples/sections/{path.name}</code><pre>{escape(json.dumps(r,indent=2))}</pre></details>
        </article>""")
    shortcuts = [f'<a href="{file}">{label} ↗</a>'
                 for file, label in [('overview.mp4', 'Watch the overview'), ('highlights.png', 'View highlights')]
                 if (out/file).exists()]
    template = (HERE/'gallery.html').read_text(encoding='utf-8')
    (out/'index.html').write_text(template.replace('@@COUNT@@',str(len(cards)))
        .replace('@@SHORTCUTS@@',' &nbsp; '.join(shortcuts))
        .replace('@@CARDS@@',''.join(cards)),encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--out',type=Path,required=True)
    parser.add_argument('--ids',help='Comma-separated recipe numbers')
    parser.add_argument('--stills',action='store_true',help='Only render poster frames')
    parser.add_argument('--index',action='store_true',help='Only regenerate index.html')
    parser.add_argument('--skip',action='store_true',help='Skip outputs already present')
    parser.add_argument('--jobs',type=int,default=1,help='Concurrent CLI processes')
    parser.add_argument('--workers',type=int,help='Integration workers per CLI process')
    options = parser.parse_args()
    options.out.mkdir(parents=True,exist_ok=True)
    ok = True
    if not options.index:
        CACHE.mkdir(parents=True,exist_ok=True)
        selected = FILES
        if options.ids:
            by_id = {int(p.name[:2]):p for p in FILES}
            selected = [by_id[int(i)] for i in options.ids.split(',')]
        with ThreadPoolExecutor(max_workers=options.jobs) as pool:
            ok = all(list(pool.map(lambda p:render(p,options),selected)))
    gallery(options.out)
    raise SystemExit(0 if ok else 1)

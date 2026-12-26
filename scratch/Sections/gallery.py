"""Assemble the offline index. The PNG files stay free of labels."""
from cloud import out,meta
from experiment import runs
from movies import films
from html import escape
from pathlib import Path
import json

plates=json.loads((out/'plates.json').read_text(encoding='utf-8'))
stats=json.loads((out/'energy/summary.json').read_text())
groups=[
    ('planar','A single planar orbit','Two primaries of mass 0.98 and 0.02. All thirteen views sample one trajectory over 400,000 time units, with C = 3.235. Start with the two velocity maps. The same trajectory draws very different shapes at right angles.', ['binary']),
    ('mass','Different mass ratios','The unequal binary follows one chaotic trajectory. The equal binary combines the 401 of 1,024 flights that stayed outside the encounter guard for 210 time units.', ['alternate','ri']),
    ('space','A spatial binary','Adding z and dz at the original mass ratio makes the section four-dimensional at fixed C. Each picture shows two coordinates with a third in color.', ['spatial']),
    ('triangle','Three massive bodies and a probe','A massless particle moves in 3D among three equal primaries prescribed to rotate in an equilateral triangle. The first three plots follow one chaotic orbit near the lower left mass. The fourth follows a different orbit through the whole triangle.',['triad','exchange']),
    ('comparison','A near-regular orbit','The narrow rings provide a useful contrast with the chaotic sections. Four projections of a single orbit at C = 3.405.', ['ring']),
    ('ensemble','The same energy across many launches','361 of 384 spatial orbits completed 700 time units at C = 3.365. Only complete orbits contribute. Close encounters are underrepresented in such a sample.', ['multiple'])
]
rows=[]
for name,cmd in runs.items():
    m=meta(name)
    ok=[r for r in m['reports'] if r['Stop']=='ok']
    rate=ok[0]['Exponent']
    rates=' · '.join(f"{r['Exponent']:.5g}" for r in ok) if rate is not None else '—'
    initials=''
    if len(ok)<=2:
        for r in ok:
            coords=[r['Start'][k][axis] for k in ('Q','V') for axis in 'XYZ']
            initials+=f"<br>Orbit {r['Id']} &nbsp; "+', '.join(f'{c:.14g}' for c in coords)
    rows.append(f"""<tr><td><a href="{name}.json">{name}</a></td><td>{m['C']:g}</td>
        <td>{m['end']:,.0f}</td><td>{len(ok)} / {len(m['reports'])}</td><td>{min(r['MinDistance'] for r in ok):.3g}</td>
        <td>{max(r['MaxError'] for r in ok):.3g}</td><td>{rates}</td></tr>
        <tr><td colspan="7"><details><summary>Inputs</summary><code>{escape(cmd)}{initials}</code></details></td></tr>""")

def card(p):
    key=p['key']
    count=f"{p['shown']:,}"+(f" of {p['total']:,}" if p['shown']!=p['total'] else '')
    x,y=p['axes']
    return f"""<article><a class="enlarge" data-key="{key}" href="{key}.png">
      <img alt="{p['title']}" loading="lazy" src="{key}.png"></a>
      <div class="data">{x} &nbsp; × &nbsp; {y} &nbsp; / &nbsp; {count} points</div>
      <h3>{p['title']}</h3><p>{p['caption']}</p><small>{p['run']} &nbsp; · &nbsp; C = {meta(p['run'])['C']:g}</small></article>"""

sections=[]
for anchor,title,desc,names in groups:
    cards=''.join(card(p) for p in plates if p['run'] in names)
    sections.append(f'<section id="{anchor}"><h2>{title}</h2><p>{desc}</p><div class="grid">{cards}</div></section>')
clips=[]
for name,(title,desc) in films.items():
    clips.append(f"""<article><video controls loop preload="none" poster="{name}-poster.png" src="{name}.mp4"></video>
        <h3><a href="{name}.mp4">{title}</a></h3><p>{desc}</p></article>""")
template=Path(__file__).with_name('index.html').read_text(encoding='utf-8')
for key,value in dict(PLATES=json.dumps(plates),SHOTS=''.join(sections),CLIPS=''.join(clips),
                      ROWS=''.join(rows),SURVIVED=f"{sum(s['accepted'] for s in stats):,}").items():
    template=template.replace('@@'+key+'@@',value)
(out/'index.html').write_text(template,encoding='utf-8')

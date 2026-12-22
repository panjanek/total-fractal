"""Assemble the paired comparison, a contact sheet and an offline gallery after rendering all four cuts."""
import argparse
from html import escape
from pathlib import Path
import subprocess

SHOTS = [
    ('01-halo', 'Halo', '18° incline', 3.999, '29,066',
     'Watch the first dot stay behind as the particle climbs through the sheet. Two arcs gradually close into a ring.'),
    ('02-the-gate', 'The Gate', 'Vertical plane', 4.104, '41,724',
     'Two guide lines flash at each early contact. Their intersection gives the two coordinates that the plane remembers.'),
    ('03-double-thread', 'Double Thread', 'Horizontal plane', 4.734, '28,572',
     'Follow a tighter orbit around the blue planet. A brief slowdown at the first contact leads to two interwoven loops.'),
    ('04-crescent', 'Crescent', '20° incline', 4.856, '31,880',
     'The orbit from The Gate meets a tilted plane at different times and positions. The two sides of the crescent trace opposite crossing directions.')
]


def ffmpeg(folder, *args):
    subprocess.run(['ffmpeg', '-v', 'error', '-y', *args], cwd=folder, check=True)


def comparison(folder):
    # Both frames have the same timestamp and refer to the same point on the orbit.
    left, right = SHOTS[1][0], SHOTS[3][0]
    ffmpeg(folder, '-i', left+'.mp4', '-i', right+'.mp4', '-filter_complex', 'hstack=inputs=2',
           '-an', '-c:v', 'libx264', '-crf', '14', '-preset', 'fast', '-pix_fmt', 'yuv420p',
           '-colorspace', 'bt709', '-color_primaries', 'bt709', '-color_trc', 'bt709',
           '-movflags', '+faststart', 'one-orbit-two-planes.mp4')
    ffmpeg(folder, '-ss', '6.1', '-i', 'one-orbit-two-planes.mp4', '-frames:v', '1',
           'one-orbit-two-planes.png')


def overview(folder):
    args, filters = [], []
    for row, (slug, title, *_) in enumerate(SHOTS):
        for suffix in ('', '-build', '-section'):
            args += ['-i', slug+suffix+'.png']
        index = 3*row
        label = f'{row+1:02}    {title}'
        filters.append(f'[{index}:v][{index+1}:v][{index+2}:v]hstack=inputs=3,'
                       'scale=1536:288:flags=lanczos,pad=iw:ih+50:0:50:color=0x0B1017,'
                       "drawtext=fontfile='C\\:/Windows/Fonts/seguisb.ttf':"
                       f"text='{label}':fontcolor=0xD6EAF3:fontsize=23:x=18:y=13[row{row}]")
    filters.append('[row0][row1][row2][row3]vstack=inputs=4')
    ffmpeg(folder, *args, '-filter_complex', ';'.join(filters), '-frames:v', '1',
           '-pix_fmt', 'yuvj444p', '-q:v', '1', 'overview.jpg')


def gallery(folder):
    template = Path(__file__).with_name('gallery.html').read_text(encoding='utf-8')
    sections = []
    for slug, title, cut, impact, count, text in SHOTS:
        sections.append(f"""
        <article>
          <div class="topline"><h2><span>{slug[:2]}</span> {title}</h2><a href="{slug}.mp4">MP4 ↗</a></div>
          <video controls playsinline preload="none" poster="{slug}.png" src="{slug}.mp4" aria-label="{title}"></video>
          <div class="jump"><button data-seek="0">Replay</button>
            <button data-seek="{impact-1.1:.3f}">First crossing</button>
            <button data-seek="16">Build-up</button><button data-seek="27">Section</button></div>
          <div class="note"><a href="{slug}-section.png"><img alt="{title} final section" src="{slug}-section.png"></a>
            <div><small>{cut} &nbsp; / &nbsp; {count} points</small><p>{escape(text)}</p></div></div>
        </article>""")
    (folder/'index.html').write_text(template.replace('@@STUDIES@@', ''.join(sections)), encoding='utf-8')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('folder', type=Path)
    parser.add_argument('--index', action='store_true', help='Refresh just the HTML')
    options = parser.parse_args()
    if not options.index:
        comparison(options.folder)
        overview(options.folder)
    gallery(options.folder)

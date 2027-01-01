"""One shot of a 4K take as an upright 1080 x 1920 picture."""
from pathlib import Path

from cuts import plans
from media import SHOTS, local

ASS = '''[Script Info]
ScriptType: v4.00+
PlayResX: 1080
PlayResY: 1920
ScaledBorderAndShadow: yes
YCbCr Matrix: TV.709
WrapStyle: 2

[V4+ Styles]
Format: Name, Fontname, Fontsize, PrimaryColour, SecondaryColour, OutlineColour, BackColour, Bold, Italic, Underline, StrikeOut, ScaleX, ScaleY, Spacing, Angle, BorderStyle, Outline, Shadow, Alignment, MarginL, MarginR, MarginV, Encoding
Style: Heavy,Segoe UI Black,194,&H00F7FDFF,&H00FFFFFF,&H48030000,&H72000000,-1,0,0,0,100,100,0,0,1,2.7,0,5,0,0,0,1

[Events]
Format: Layer, Start, End, Style, Name, MarginL, MarginR, MarginV, Effect, Text
'''


def title(letter):
    """ORDER IN / CHAOS over the second shot. Height and scale leave the picture's centre free."""
    height, scale = {'A': (374, 1), 'B': (351, .97), 'C': (867, .92)}[letter]
    text = ASS
    for j, (words, colour, size) in enumerate([('ORDER IN', 'F7FDFF', 192), ('CHAOS', '55CFFF', 263)]):
        y = height + j * round(139 * scale)
        start, end = .07 * j, 2.22 if letter != 'C' else 2.48
        tags = fr'\an5\move(500,{y+22},500,{y},0,230)\fs{round(size*scale)}\1c&H{colour}&\fad(66,270)'
        for layer, look in ((0, r'\bord11\blur17\shad0\1c&H000000&\1a&H66&\3a&H55&'), (1, r'\blur0.28\shad0')):
            text += f'Dialogue: {layer},0:00:{start:05.2f},0:00:{end:05.2f},Heavy,,0,0,0,,{{{tags}{look}}}{words}\n'
    Path(f'{letter}.ass').write_text(text, encoding='utf8')


def read(letter):
    """The shots of a cut. `count` is in 30 fps frames, `step` and `start` are in 60 fps frames of the take."""
    title(letter)
    shots, first = [], 0
    for key, seconds, duration, speed, view, size, left, right, note in plans[letter]['clips']:
        shot = dict(key=key, study=SHOTS[key]['name'], first=first, count=round(duration * 30), step=round(speed * 2),
                    start=local(key, seconds), view=view, size=size, track=(left, right), note=note,
                    title=letter if first == 27 else None)
        assert shot['start'] + (shot['count'] - 1) * shot['step'] < int(SHOTS[key]['frames']), shot
        shots.append(shot)
        first += shot['count']
    # The last shot runs up to the first frame of the cut, so the loop continues the same flight.
    assert shots[-1]['start'] + shots[-1]['count'] * shots[-1]['step'] == shots[0]['start']
    return shots


def graph(shot, frames, step, fps, position, label=True):
    """P crops an upright window. R and L turn the wide picture a quarter. `position` is the crop's way from 0 to 1."""
    if shot['view'] == 'P':
        w, h = round(1215 * shot['size'] / 2) * 2, round(2160 * shot['size'] / 2) * 2
    else:
        w, h = round(3840 * shot['size'] / 2) * 2, round(2160 * shot['size'] / 2) * 2
    a, b = [min(3840 - w, max(0, round(p * 3840 - w / 2))) for p in shot['track']]
    x = f'{a}+({b-a})*{position}' if a != b else a
    y = 2160 - h if shot['key'] == 44 else (2160 - h) // 2
    turn = {'P': '', 'L': 'transpose=cclock,', 'R': 'transpose=clock,'}[shot['view']]
    return (f"select='not(mod(n,{step}))',trim=end_frame={frames},settb=1/{fps},setpts=N,"
            f'crop={w}:{h}:x={x}:y={y}:exact=1,{turn}'
            'scale=1080:1920:flags=lanczos+accurate_rnd+full_chroma_int:in_color_matrix=bt601:out_color_matrix=bt709,'
            'setsar=1,format=yuv444p,eq=saturation=1.055:gamma=1.035'
            + (f",ass={shot['title']}.ass" if shot['title'] else '')
            + (',setparams=color_primaries=bt709:color_trc=bt709:colorspace=bt709' if label else '')
            + ',format=yuv420p')

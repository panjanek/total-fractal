"""Lay out a single event and coordinate line at delivery resolution."""
import io
import subprocess as sp
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
import numpy as np
from matplotlib import rc_context
from matplotlib.mathtext import math_to_image
from matplotlib.font_manager import FontProperties
from plan import WORK, PLANS, FPS, SCALE, sweep_start
from edit import recipe, span, frames

# Left half gives the sampling rule. Right half gives plot coordinates before
# the arbitrary camera, depth and viewport scaling used for projection.
# Plain-text alternatives also go into the offline shot list.
TITLES={
  1: ('Speed maxima', r'(x,\ y,\ \ln(1+v))', '(x, y, ln(1 + v))'),
  3: ('Crossings of x = 0.145', r'(v_x/v_0,\ v_y/v_0,\ y)', '(vₓ/v₀, vᵧ/v₀, y)'),
 10: ('Upward crossings of z = 0', r'\mathbf{L}_1=(\mathbf{r}-\mathbf{r}_1)\times\mathbf{v}', 'L₁ = (r − r₁) × v'),
 11: ('Speed minima', r'(z,\ \mathrm{asinh}(v_x),\ y)', '(z, asinh(vₓ), y)'),
 14: ('Upward crossings of z = 0.059', r'(x,\ y,\ \mathrm{asinh}(v_y))','(x, y, asinh(vᵧ))'),
 17: ('Crossings of x = 0', r'(v_x,\ v_y,\ y)', '(vₓ, vᵧ, y)'),
 18: ('Crossings of y = 0', r'(v_x,\ v_y,\ x)', '(vₓ, vᵧ, x)'),
 20: ('Successive x maxima', r'(x_n,\ x_{n+1},\ x_{n+2})', '(xₙ, xₙ₊₁, xₙ₊₂)'),
 23: ('Speed minima', r'(x_n,\ t_{n+1}-t_n,\ y_n)', '(xₙ, tₙ₊₁ − tₙ, yₙ)'),
 24: ('Successive speed minima', r'(x_n,\ x_{n+1},\ t_{n+1}-t_n)', '(xₙ, xₙ₊₁, tₙ₊₁ − tₙ)'),
 26: ('Speed minima', r'(x,\ y,\ v)', '(x, y, v)'),
 30: ('Upward crossings of z = 0', r'(x,\ y,\ \ln(1+v_z))', '(x, y, ln(1 + v_z))'),
 31: ('Speed minima', r'(\rho_1,\ z,\ v_z)', '(ρ₁, z, v_z)'),
 33: ('Speed minima', r'(x,\ v_z,\ y)', '(x, v_z, y)'),
 34: ('Closest passes to mass 1', r'(z,\ \mathrm{asinh}(v_x),\ y)', '(z, asinh(vₓ), y)'),
 36: ('Speed minima', r'(\mathrm{bearing},\ \mathrm{inclination},\ z)', '(bearing, inclination, z)'),
 38: ('Crossings of z = 0.042', r'(x,\ y,\ \mathrm{asinh}(v_z))', '(x, y, asinh(v_z))'),
 39: ('Maximum height', r'(x,\ y,\ z)\ \mathrm{at}\ v_z=0,\ a_z<0', '(x, y, z) at v_z = 0, a_z < 0'),
 40: ('Closest passes to the barycenter', r'(x,\ y,\ z)\ \mathrm{at\ local\ minima\ of}\ |\mathbf{r}|', '(x, y, z) at local minima of |r|'),
 42: ('Time between speed minima', r'(\Delta t_n,\ \Delta t_{n+1},\ \Delta t_{n+2})', '(Δtₙ, Δtₙ₊₁, Δtₙ₊₂)'),
 43: ('Time between height maxima', r'(\Delta t_n,\ \Delta t_{n+1},\ \Delta t_{n+2})', '(Δtₙ, Δtₙ₊₁, Δtₙ₊₂)'),
 44: ('Height maxima', r'(\mathrm{asinh}(v_x),\ \mathrm{asinh}(v_y),\ z)', '(asinh(vₓ), asinh(vᵧ), z)'),
}
STRIPS = WORK/'captions'
# Lay out in 1080p units, render the glyphs above delivery resolution.
S = 3 if SCALE==1 else 4
W,H = 1920,224
OUTPUT = (W*SCALE,H*SCALE)

def formula(text):
    stream=io.BytesIO()
    with rc_context({'mathtext.fontset':'stixsans','savefig.transparent':True}):
        math_to_image('$'+text+'$',stream,prop=FontProperties(size=48),dpi=S*72,format='png',color='white')
    alpha=Image.open(stream).getchannel('A')
    return alpha.crop(alpha.getbbox())

# Names in the CLI recipe, their symbols and decimal precision. Use the
# central value of the physical sweep, independent of the camera path.
SYMBOLS={'third':('m_3','m₃',5), 'mu':(r'\mu','μ',5), 'initialZ':('z_0','z₀',5),
         'jacobi':('C','C',4), 'launchPitch':(r'\theta_0','θ₀',2)}
AMBER='#ffda9d'
MEANING={'third':'Third mass fraction', 'mu':'Secondary mass fraction', 'initialZ':'Launch height',
         'jacobi':'Jacobi constant', 'launchPitch':'Launch angle'}

def parameter(r):
    key,=SYMBOLS.keys() & r['to'].keys()
    if r['motion']!='linear': raise ValueError('Update parameter timing for this motion')
    return key

def reading(r,frame):
    k=parameter(r)
    start=sweep_start(r,k)
    # The last 60 fps frame may hold the endpoint under the final fade.
    value=start+(r['to'][k]-start)*(min(frame,r['frames']-1)/(r['frames']-1))
    digits=SYMBOLS[k][2]
    suffix='°' if k=='launchPitch' else ''
    return f'{value:.{digits}f}'.replace('-','−')+suffix

def lettering(key):
    r=recipe(key)
    param=parameter(r)
    text,eq,_=TITLES[key]
    font=ImageFont.truetype('seguisb.ttf',42*S)
    label=Image.new('L',(W*S,H*S))
    draw=ImageDraw.Draw(label)
    draw.text((0,0),text,fill=255,font=font,anchor='lt')
    label=label.crop(label.getbbox())
    symbol=formula(eq)
    letter=formula(SYMBOLS[param][0])
    equal=formula('=')
    numeric=ImageFont.truetype('seguisb.ttf',40*S)
    # Spell out each live parameter on its first appearance only.
    first_use=next(k for k in PLANS if parameter(recipe(k))==param)
    hint=MEANING[param] if key==first_use else ''
    small=ImageFont.truetype('seguisb.ttf',36*S)
    gap=round(small.getlength(hint))+14*S if hint else 0
    # Right align the tabular figures to hold the decimal point steady.
    digit=round(numeric.getlength('0')/S)
    widths={ch:digit if ch.isdigit() else round(numeric.getlength(ch)/S) for ch in '0123456789−.°'}
    def extent(s):return sum(widths[ch] for ch in s)
    longest=max(extent(reading(r,i)) for i in range(r['frames']))
    # The first use of a parameter adds its name. Tighten the gaps before
    # the longer labels reach the title-safe margin.
    ink=label.width+symbol.width+gap+letter.width+equal.width+(longest+26)*S
    pad=min(27*S,(1720*S-ink)//4)
    assert pad>=14*S,(key,ink/S)
    width=ink+4*pad
    w,h=W*S,H*S
    x=(w-width)//2
    cy=(H-92)*S
    first=x+label.width+pad
    second=first+symbol.width+2*pad
    layer=Image.new('RGBA',(w,h))
    layer.paste('#f2f5fc',(x,cy-label.height//2),label)
    layer.paste('#bfeaf9',(first+pad,cy-symbol.height//2),symbol)
    if hint:
        ImageDraw.Draw(layer).text((second+pad,cy),hint,font=small,fill=AMBER,anchor='lm')
    layer.paste(AMBER,(second+pad+gap,cy-letter.height//2),letter)
    layer.paste(AMBER,(second+pad+gap+letter.width+14*S,cy-equal.height//2),equal)
    for rule in first,second:
        ImageDraw.Draw(layer).rectangle((rule-S,cy-19*S,rule+S,cy+19*S),fill=(191,223,248,172))
    img=layer.resize(OUTPUT,Image.Resampling.LANCZOS)
    # A feathered neutral shadow protects labels against the brightest stars.
    y,u=np.ogrid[:H:1/SCALE,:W:1/SCALE]
    sides=np.maximum(0,(np.abs(u-W/2)-width/(2*S))/195)
    veil=.8*np.exp(-sides**2-((y-cy/S)/75)**2)
    shadow=img.getchannel('A').filter(ImageFilter.GaussianBlur(radius=4*SCALE))
    alpha=1-(1-veil)*(1-np.asarray(shadow)/255)
    bg=Image.new('RGBA',OUTPUT)
    bg.putalpha(Image.fromarray(np.uint8(alpha*255)))
    plate=Image.alpha_composite(bg,img)
    glyphs={}
    for ch,advance in widths.items():
        glyph=Image.new('RGBA',((advance+6)*S,56*S))
        ImageDraw.Draw(glyph).text(((3+advance/2)*S,43*S),ch,font=numeric,fill=AMBER,anchor='ms')
        glyphs[ch]=glyph.resize(((advance+6)*SCALE,56*SCALE),Image.Resampling.LANCZOS)
    def draw_frame(i):
        frame=plate.copy()
        right=round((x+width)/S)
        for ch in reversed(reading(r,i)):
            right-=widths[ch]
            frame.alpha_composite(glyphs[ch],((right-3)*SCALE,(cy//S-28)*SCALE))
        return frame
    return draw_frame

def write(key):
    fn=STRIPS/f'{key:02}.mov'
    tmp=fn.with_suffix('.tmp.mov')
    draw=lettering(key)
    count=span(key)
    cmd=['ffmpeg','-v','error','-y','-f','rawvideo','-s',f'{OUTPUT[0]}x{OUTPUT[1]}','-r',str(FPS),
         '-pix_fmt','rgba','-i','-','-c:v','qtrle','-threads','2','-pix_fmt','argb',str(tmp)]
    with sp.Popen(cmd,stdin=sp.PIPE) as encoder:
        with encoder.stdin as stream:
            for i in range(count):
                stream.write(draw(i).tobytes())
        if encoder.wait():raise RuntimeError(fn)
    if frames(tmp)!=count:raise ValueError(fn)
    tmp.replace(fn)
    print(key,count,'title frames',flush=True)

if __name__=='__main__':
    STRIPS.mkdir(exist_ok=True,parents=True)
    for k in (list(map(int,sys.argv[1:])) or PLANS):
        write(k)

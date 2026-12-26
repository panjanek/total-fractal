"""Stills with a machine-readable description of each section."""
from cloud import *

plates=[]
rose=[[.06,.22,.85],[.03,.86,1],[1,.71,.18],[1,.17,.48]]
aqua=[[.16,.08,.72],[.05,.48,1],[.06,1,.84],[1,.85,.39]]
wide=(1200,768)
square=(960,960)

def plot(run,key,title,axes,caption,x,y,hue,box,size=wide,gain=2,pal=prism):
    im=cloud(x,y,hue,box,size,gain,pal)
    Image.fromarray(im).save(out/(key+'.png'))
    l,r,b,t=box
    shown=int(((x>=l)&(x<r)&(y>b)&(y<=t)).sum())
    plates.append(dict(run=run,key=key,title=title,axes=axes.split('|'),caption=caption,
                       total=len(x),shown=shown,box=box))

def planar():
    a=read('binary')
    x=pick(a,1,True)
    y=pick(a,2,True)
    up=pick(a,2)
    peaks=pick(a,-4)
    hi,lo=pick(a,-7),pick(a,7)
    plot('binary','wings','Velocity at x = 0','dx|dy',
         'Both directions. Blue marks positive y, red negative y. The two sides emerged without mirroring.',
         x.u,x.v,.5-x.y*.8,(-6.9,6.9,-3.3,5.5),gain=1.35)
    plot('binary','section','Upward crossings of y = 0','x|dx',
         'The standard planar section. Color shows log(1 + dy). The narrow spray on the right surrounds the smaller mass.',
         up.x,up.u,np.log1p(up.v)/1.9,(-.84,1.22,-3.53,3.53),gain=1.8,pal=lagoon)
    plot('binary','velocity','Velocity at y = 0','dx|dy',
         'Both directions. Color shows x. The view crops a few high positive dy values near the small primary.',
         y.u,y.v,.5+y.x,(-3.65,3.65,-7.75,7.75),(1100,900),1.25)
    plot('binary','tails','All y = 0 velocities','dx|asinh(dy)',
         'This view retains the high-speed tail. The vertical scale compresses large velocities. Color shows x.',
         y.u,np.arcsinh(y.v),.5+y.x,(-3.6,3.6,-3.1,5.14),square,1.28)
    plot('binary','fast','Positions at speed maxima','x|y',
         'The velocity is perpendicular to the acceleration here. Warmer points have higher log speed.',
         hi.x,hi.y,np.log1p(speed(hi))/2.2,(-.56,1.2,-.563,.563),gain=1.36,pal=lagoon)
    plot('binary','slow','Positions at speed minima','x|y',
         'Color gives speed from zero to 0.5. The slowest samples sketch the allowed region’s boundary.',
         lo.x,lo.y,speed(lo)*2,(-.84,1.22,-.79,.79),(1200,920),1.42,aqua)
    stopped=lo[speed(lo)<.01]
    plot('binary','still','Almost at rest','x|y',
         'Only minima below 0.01. Color gives speed. The smallest measured value was 3.31 × 10⁻⁷. No exact stop was observed.',
         stopped.x,stopped.y,speed(stopped)*100,(-.84,1.22,-.79,.79),(1000,768),4.8,lagoon)
    p,q=pairs(peaks)
    dt=q.t-p.t
    plot('binary','maxima','Consecutive x maxima','xₙ|xₙ₊₁',
         'Each peak is paired with the next. Longer times between peaks move from blue through amber to pink.',
         p.x,q.x,dt/4.3,(-.47,1.22,-.47,1.22),square,1.68)
    plot('binary','clock','Time between x maxima','Δtₙ|Δtₙ₊₁',
         'Two successive waiting times. Color gives the x value of their shared peak. The view centers on the main bands.',
         dt[:-1],dt[1:],peaks.x[1:-1]+.3,(.35,5.85,.35,5.85),square,1.78)
    plot('binary','peakgap','From a peak to the next','xₙ|Δtₙ',
         'Peak x versus time until the next x maximum. Color gives y at the first event.',
         p.x,dt,.5+.74*p.y,(-.49,1.22,.25,7.16),gain=1.7)
    p,q=pairs(lo)
    plot('binary','lowgap','Timing the slow points','xₙ|Δtₙ',
         'Position at a local speed minimum versus time to the next one. Color gives y at the first event.',
         p.x,q.t-p.t,.5+.7*p.y,(-.85,1.23,.1,4.0),gain=1.47)
    plot('binary','lowpair','Successive slow points','xₙ|xₙ₊₁',
         'Consecutive x positions at speed minima. Color gives elapsed time.',
         p.x,q.x,(q.t-p.t)/3.7,(-.86,1.24,-.86,1.24),square,1.63,lagoon)
    dt=np.diff(up.t)
    plot('binary','returns','Intervals between upward crossings','Δtₙ|Δtₙ₊₁',
         'Return time to y = 0 against the following return time. Color gives x at the shared crossing.',
         dt[:-1],dt[1:],.5+.7*up.x[1:-1],(-.17,5.26,-.17,5.26),square,1.72)
    s=pick(read('alternate'),7)
    plot('alternate','unequal','Changing the mass ratio','x|y',
         'A different chaotic orbit with a larger secondary. Positions at speed minima, colored by speed.',
         s.x,s.y,speed(s)/.64,(-.86,1.25,-.675,.675),(1000,640),3.7,lagoon)
    s=pick(read('ri'),7)
    plot('ri','rings','Equal masses','x|y',
         'Local speed minima of 401 completed orbits at one C. Cool points are slower. Regular curves share the field with chaotic dots.',
         s.x,s.y,speed(s)/1.1,(-1.125,1.125,-.563,.563),(1200,600),1.75,None)

def spatial():
    a=read('spatial')
    z=pick(a,3)
    y=pick(a,2)
    plot('spatial','binaryz','Above the binary','x|y',
         'Upward crossings of z = 0. Color gives dz. This is a separate spatial orbit with the planar binary’s mass ratio and C.',
         z.x,z.y,z.w/1.6,(-.78,.78,-.78,.78),(820,820),3,lagoon)
    plot('spatial','vertical','Vertical motion','z|dz',
         'At upward crossings of y = 0. Color gives x.',
         y.z,y.w,.5+.7*y.x,(-.23,.23,-1.65,1.65),(1024,690),3.4)
    a=read('triad')
    z=pick(a,3)
    hi=pick(a,-7)
    plot('triad','halo','Chaotic crossings near one primary','x|y',
         'Upward crossings of z = 0 around the lower left mass. Color gives dz.',
         z.x,z.y,(z.w-.63)/.42,(-.84,-.16,-.63,.05),(820,820),2.6,lagoon)
    plot('triad','radial','Height at peak speed','ρ₁|z',
         'Horizontal distance from the lower left primary versus height at speed maxima. Color gives dz.',
         np.hypot(hi.x+.5,hi.y+np.sqrt(3)/6),hi.z,.5+.5*hi.w,(.06,.335,-.2,.2),(980,700),2.65)
    plot('triad','phase','Mixing position and velocity','z|asinh(dx)',
         'Height versus compressed horizontal velocity at speed maxima. Color gives y.',
         hi.z,np.arcsinh(hi.u),.5+1.5*(hi.y+.289),(-.2,.2,-1.34,1.34),(980,700),2.9)
    a=read('exchange')
    e=pick(a,7)
    plot('exchange','visits','One orbit visiting all three masses','x|y',
         'Speed minima projected from 3D. Color gives time from the start in blue to the end in pink. Densities reflect this one orbit’s unequal residence times.',
         e.x,e.y,e.t/78000,(-1.05,1.05,-.85,1.25),square,3.8,rose)
    a=read('ring')
    e=pick(a,3)
    plot('ring','node','A near-regular comparison','x|y',
         'Upward crossings of z = 0, colored by dz. A very small finite-time growth rate accompanies these sharp rings.',
         e.x,e.y,e.w/1.5,(-.851,-.149,-.64,.062),(850,850),2.8,None)
    dx,dy=e.x+.5,e.y+np.sqrt(3)/6
    plot('ring','spin','Local angular momentum','Lₓ|Lᵧ',
         'At upward z = 0 crossings, L = (r − r₁) × v in rotating coordinates. Color gives Lz. This local quantity varies.',
         dy*e.w,-dx*e.w,.5+3*(dx*e.v-dy*e.u),(-.235,.235,-.235,.235),(820,820),2.9)
    lo=pick(a,7)
    plot('ring','fold','Horizontal velocity at slow points','z|asinh(dx)',
         'At speed minima. The different layers are colored by y.',
         lo.z,np.arcsinh(lo.u),.5+1.5*(lo.y+.289),(-.22,.22,-.48,.53),(980,700),2.7)
    plot('ring','loop','Vertical loops at slow points','ρ₁|z',
         'Horizontal distance from the lower left primary versus height at minima of speed. Color gives dz.',
         np.hypot(lo.x+.5,lo.y+np.sqrt(3)/6),lo.z,.5+.65*lo.w,(.27,.35,-.218,.218),(910,770),2.5)
    a=read('multiple')
    lo=pick(a,7)
    plot('multiple','three','Three wells at one energy','x|y',
         'All 361 completed orbits at this C. Speed minima projected from 3D, colored by height.',
         lo.x,lo.y,.5+2*lo.z,(-1.12,1.12,-.87,1.24),(1100,1036),1.1)
    y=pick(a,2)
    plot('multiple','fans','A slice through the three wells','x|dx',
         'Upward crossings of y = 0. Color gives height z, which is hidden in this projection.',
         y.x,y.u,.5+2*y.z,(-.93,.93,-.95,.95),wide,2.9,lagoon)

def sheet(keys,filename):
    w,h=510,366
    canvas=Image.new('RGB',(3*w,2*h),'black')
    draw=ImageDraw.Draw(canvas)
    for i,key in enumerate(keys):
        d=next(p for p in plates if p['key']==key)
        img=Image.open(out/(key+'.png'))
        img.thumbnail((w-18,h-58),Image.Resampling.LANCZOS)
        img=img.point(lambda u: 255*(u/255)**.68)
        x=i%3*w
        y=i//3*h
        canvas.paste(img,(x+(w-img.width)//2,y+(h-58-img.height)//2))
        draw.text((x+w//2,y+h-48),d['title'],font=font(18,True),anchor='mt',fill='#e8f4fc')
        draw.text((x+w//2,y+h-23),'  ×  '.join(d['axes'])+f"     /     {d['shown']:,} points",
                  font=font(14),anchor='mt',fill='#8abccd')
    canvas.save(out/(filename+'.png'))

if __name__=='__main__':
    planar()
    spatial()
    sheet(['section','wings','velocity','fast','slow','maxima'],'planar')
    sheet(['vertical','radial','visits','spin','fold','three'],'spatial-plots')
    (out/'plates.json').write_text(json.dumps(plates,indent=2),encoding='utf-8')

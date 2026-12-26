"""Rendering and event helpers. Use from the repository root."""
from pathlib import Path
import json
import numpy as np
from PIL import Image, ImageDraw, ImageFont

out = Path('runs/sections')
dtype = np.dtype([('t','<f8'), *[(s,'<f4') for s in 'xyzuvw'], ('code','<i4'),('id','<i4')])

def read(name, ids=None):
    a = np.memmap(out/(name+'.bin'), mode='r', dtype=dtype).view(np.recarray)
    return a if ids is None else a[np.isin(a.id, ids)]

def meta(name):
    return json.loads((out/(name+'.json')).read_text())

def cuts(name):
    log = meta(name)
    n = log['planes']
    path = out/(name+'.cuts')
    count = np.fromfile(path,dtype='<i4',count=n)
    data = np.memmap(path,mode='r',offset=4*n,dtype=[(s,'<f4') for s in 'xyzuvw']).view(np.recarray)
    assert len(data)==sum(count)
    return np.linspace(log['low'],log['high'],n),np.split(data,np.cumsum(count)[:-1])

prism = [[.07,.16,.95],[.10,.81,1],[.48,1,.75],[1,.36,.065],[1,.06,.24]]
lagoon = [[.12,.16,1],[.03,.86,1],[1,.76,.24],[1,.16,.06]]

def pick(a, code, both=False):
    return a[(abs(a.code) if both else a.code)==code]

def speed(a):
    return np.sqrt(a.u**2+a.v**2+a.w**2)

def pairs(e):
    m = e.id[:-1]==e.id[1:]
    return e[:-1][m],e[1:][m]

def font(n,bold=False):
    style = 'segoeuib' if bold else 'segoeui'
    try: return ImageFont.truetype('C:/Windows/Fonts/'+style+'.ttf',n)
    except OSError: return ImageFont.truetype('DejaVuSans'+('-Bold' if bold else '')+'.ttf',n)

def cloud(x,y,c,box,size=(854,480),gain=1,colors=None,glow=.06):
    # Bilinear footprint, additive exposure, restrained halo for sparse points.
    if colors is None: colors = [[.1,.38,1],[.12,.96,.91],[1,.44,.17]]
    w,h=size
    l,r,b,t=box
    X=(x-l)*((w-2)/(r-l))
    Y=(t-y)*((h-2)/(t-b))
    mask=(X>=0)&(X<w-2)&(Y>=0)&(Y<h-2)
    X,Y=X[mask],Y[mask]
    C=np.broadcast_to(c,mask.shape)[mask].clip(0,1)
    i,j=X.astype(np.int32), Y.astype(np.int32)
    dx,dy=X-i,Y-j
    ind=i+w*j
    grid=np.concatenate([ind,ind+1,ind+w,ind+w+1])
    weight=np.concatenate([(1-dx)*(1-dy),dx*(1-dy),(1-dx)*dy,dx*dy])
    knots=np.linspace(0,1,len(colors))
    def channel(ch):
        u=np.interp(C,knots,ch)
        v=np.bincount(grid,weights=weight*np.tile(u,4),minlength=w*h).astype(np.float32).reshape(h,w)
        if glow:
            g=v+np.roll(v,1,1)+np.roll(v,-1,1)
            v+=glow*(g+np.roll(g,1,0)+np.roll(g,-1,0))
        return 255*(1-np.exp(-gain*v))
    return np.stack([channel(ch) for ch in zip(*colors)],axis=2).astype('uint8')

def sample(a,name):
    x=pick(a,1,True)
    y=pick(a,2,True)
    u=pick(a,-4)
    p,q=pairs(u)
    hi=pick(a,-7)
    lo=pick(a,7)
    m=pick(a,8)
    z=pick(a,3)
    v=pick(a,2)
    panels=[
      ('y0  x dx',v.x,v.u,v.v/2),
      ('x0  dx dy',x.u,x.v,.5+x.y),
      ('y0  dx dy',y.u,y.v,.5+.55*y.x),
      ('x max next',p.x,q.x,np.minimum(q.t-p.t,4)/4),
      ('speed peak',hi.x,hi.y,speed(hi)/5),
      ('speed min',lo.x,lo.y,speed(lo)),
      ('pericentre',np.arctan2(m.y,m.x),m.x*m.v-m.y*m.u,speed(m)/3),
      ('x max vs y',u.x,u.y,.5+.5*u.v),
      ('z0  x y',z.x,z.y,z.w/2),
      ('y0  z dz',v.z,v.w,v.x+.5),
      ('speed min  x z',lo.x,lo.z,lo.y+.5),
      ('y0 x vs next',*[e.x for e in pairs(v)],.6)]
    sheet=Image.new('RGB',(1400,810))
    draw=ImageDraw.Draw(sheet)
    for k,(label,x,y,c) in enumerate(panels):
        if len(x)<2 or np.std(y)==0: continue
        def ext(w):
            l,r=np.quantile(w,[.005,.995])
            return float(l-.06*(r-l)),float(r+.06*(r-l))
        box=(*ext(x),*ext(y))
        png=cloud(x,y,c,box,(350,240),gain=2.3 if len(x)<25000 else .9)
        X=k%4*350
        Y=k//4*270
        sheet.paste(Image.fromarray(png),(X,Y+27))
        draw.text((X+6,Y+4),label+'   '+str(len(x))+'   '+','.join('%.2g'%b for b in box),fill='#b9cdf2',font=font(13))
    sheet.save(out/(name+'.png'))

if __name__=='__main__':
    import sys
    for name in sys.argv[1:]:
        run,*ids=name.split('-')
        sample(read(run,list(map(int,ids)) or None),name+'-sample')

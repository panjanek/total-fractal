"""Check numerical outputs, the event stream and the independent plane solves."""
from cloud import *
from experiment import runs

def compare(first,second,code,limits):
    tables=[]
    for name in (first,second):
        run=meta(name)
        e=pick(read(name,[run['reports'][0]['Id']]),code,True)
        x,y=(e.u,e.v) if code==1 else (e.x,e.y)
        count=np.histogram2d(x,y,bins=64,range=limits)[0]
        assert count.sum()==len(x)
        tables.append(count/count.sum())
    overlap=np.minimum(*tables).sum()
    print(first,second,'64 x 64 histogram overlap',round(overlap,4))
    return overlap

for name in runs:
    run=meta(name)
    ok=[r for r in run['reports'] if r['Stop']=='ok']
    assert run['C']-run['tol']>run['barrier']
    assert ok and all(r['Elapsed']==run['end'] and r['MaxError']<=run['tol'] and
                      r['MinDistance']>run['guard'] for r in ok)
    if not run['save']: continue
    a=read(name)
    assert len(a)==sum(r['Events'] for r in ok)
    assert (a.code==2).sum()==sum(r['Crossings'] for r in ok)
    assert (np.diff(a.t)[np.diff(a.id)==0]>=0).all()
    assert set(a.id)=={r['Id'] for r in ok if r['Events']}
    for i,axis in enumerate('xyz'[:run['dim']],1):
        e=pick(a,i,True)
        assert np.all(abs(e[axis])<1e-8)
        assert (e['uvw'[i-1]]*e.code>0).all()
    if run['planes']:
        levels,hits=cuts(name)
        k=run['axis']
        coord='xyz'[k-1]
        for x,e in zip(levels,hits):
            assert np.all(abs(e[coord]-x)<1e-7)
        midpoint=hits[np.argmin(abs(levels))]
        zero=pick(a,k,True)
        assert len(midpoint)==len(zero)
        for key in 'xyzuvw':
            assert np.allclose(midpoint[key],zero[key],atol=1e-6,rtol=1e-6)
    print(name,len(a),'events checked')

for name,second,code,limits in [('slice','shortcheck',1,[[-6.9,6.9],[-3.3,5.5]]),
                               ('triad','highcheck',3,[[-.84,-.16],[-.63,.05]])]:
    assert compare(name,second,code,limits)>.75
s=read('slice')
b=read('binary')
assert np.array_equal(s,b[:len(s)])
energy=out/'energy/summary.json'
if energy.exists():
    frames=json.loads(energy.read_text())
    assert len(frames)==181
    for i,f in enumerate(frames):
        assert f['peak']<=1e-6 and f['accepted']+f['approaches']+f['errors']==1280
        x,y,v=np.load(energy.parent/f'{i:03}.npy')
        assert len(x)==f['minima'] and np.isfinite(v).all()
    print('energy sweep checked')

"""Measure the beat and bar grid independently from the supplied recording."""
import argparse
import json
import subprocess
import numpy as np
from plan import WORK, FPS, cuts, BAR, RESTART, FIRST

def spectrum(path):
    raw=subprocess.check_output(['ffmpeg','-loglevel','error','-i',str(path),'-vn',
                                 '-ar','16000','-ac','1','-f','f32le','-'])
    signal=np.frombuffer(raw,'<f4')
    n=2048
    hop=80
    freq=np.fft.rfftfreq(n,1/16000)
    windows=np.lib.stride_tricks.sliding_window_view(np.pad(signal,n//2),n)[::hop]
    bands=[(25,145),(145,480),(480,2100),(2100,7500)]
    def flux(x):
        a=np.log1p(5*np.abs(np.fft.rfft(x*np.hanning(n),axis=1)))
        inc=np.maximum(0,a[3:]-a[:-3])
        return np.stack([inc[:,(freq>=l)&(freq<h)].mean(1) for l,h in bands],1)
    d=np.vstack([flux(windows[j:j+515]) for j in range(0,len(windows)-3,512)])
    d=d/np.quantile(d,.96,axis=0)
    return np.arange(len(d))*.005+.0075,d.mean(1),len(signal)/16000

def analyse(track):
    t,energy,duration=spectrum(track)
    # Estimate pulse using the main percussive section, then use the full
    # recording to identify repeated accent groups without a fixed phase.
    active=energy[(t>43)&(t<181)]
    mag=np.abs(np.fft.rfft(active-active.mean(),n=2**20))
    bpm=np.fft.rfftfreq(2**20,.005)*60
    candidates=(bpm>=72)&(bpm<=140)
    peak=bpm[candidates][np.argmax(mag[candidates])]
    pulse=60/peak
    corr=np.fft.irfft(np.abs(np.fft.rfft(energy-energy.mean(),n=131072))**2)
    corr/=corr[0]
    scores={i:float(corr[round(pulse*i/.005)]) for i in range(1,17)}
    group=max(range(2,9),key=scores.get)
    bar=round(group*pulse/.005)*.005
    def locate(when):
        ix=np.flatnonzero(abs(t-when)<.072)
        j=ix[np.argmax(energy[ix])]
        return [when,round(float(t[j]),4),round(float(energy[j]),3)]
    def cue(n):
        source=n if n<RESTART else n-RESTART+FIRST
        _,at,strength=locate(source/FPS)
        return dict(film=n/FPS,source=source/FPS,onset=at,strength=strength)
    result=dict(duration=duration,bpm=round(float(peak),4),beats_per_bar=group,seconds_per_bar=bar,
                autocorrelation={k:round(v,4) for k,v in scores.items()},
                beat_shift=[locate(x) for x in [79.2,81.6,82.8,84,85.2,86.4,87.6]],
                restart=cue(RESTART),cuts=[cue(n) for n in cuts()[:-1]])
    WORK.mkdir(exist_ok=True,parents=True)
    (WORK/'rhythm.json').write_text(json.dumps(result,indent=2))
    print(result)
    if round(bar*FPS)!=BAR:raise ValueError('Recheck the edit grid for this score')
    return result

if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('music')
    analyse(parser.parse_args().music)

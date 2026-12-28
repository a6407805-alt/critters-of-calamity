import numpy as np, scipy.signal as ss
from scipy.io import wavfile
import os, sys
SR=44100
rng=np.random.default_rng(20261227)
OUT=sys.argv[1]
os.makedirs(OUT,exist_ok=True)

def t_(d): return np.arange(int(d*SR))/SR
def bp(x,lo,hi,o=2): 
    b,a=ss.butter(o,[lo/(SR/2),min(hi/(SR/2),0.99)],'band'); return ss.lfilter(b,a,x)
def lp(x,f,o=2):
    b,a=ss.butter(o,f/(SR/2),'low'); return ss.lfilter(b,a,x)
def hp(x,f,o=2):
    b,a=ss.butter(o,f/(SR/2),'high'); return ss.lfilter(b,a,x)
def noise(d): return rng.standard_normal(int(d*SR))
def env(d,a,dec):  # attack seconds, exp decay time constant
    t=t_(d); e=np.minimum(1,t/max(a,1e-4))*np.exp(-np.maximum(0,t-a)/dec); return e
def place(buf,x,at):
    x=np.asarray(x,float).copy(); k=min(len(x)//4,int(0.012*SR))
    if k>1: x[-k:]*=np.linspace(1,0,k)**2
    i=int(at*SR); n=min(len(x),len(buf)-i)
    if n>0: buf[i:i+n]+=x[:n]
def bell(f,d,dec,partials=((1,1),(2.76,0.4),(5.4,0.15))):
    t=t_(d); y=np.zeros_like(t)
    for m,a in partials: y+=a*np.sin(2*np.pi*f*m*t)*np.exp(-t/(dec/m**0.5))
    return y*np.minimum(1,t/0.003)
def reverb(x,length=0.5,mix=0.2,damp=4000):
    ir=lp(noise(length),damp)*np.exp(-t_(length)/(length/5)); ir/=np.sqrt(np.sum(ir**2))
    w=ss.fftconvolve(x,ir)[:len(x)+int(length*SR)]
    y=np.zeros(len(w)); y[:len(x)]=x
    return y*(1-mix)+w*mix
def fade(x,fo=0.02):
    n=int(fo*SR); x=x.copy(); x[-n:]*=np.linspace(1,0,n); return x
def save(name,x,peak=0.7):
    x=hp(x,40); x=fade(x,0.04); x=x/ (np.max(np.abs(x))+1e-9)*peak
    wavfile.write(os.path.join(OUT,name+'.wav'),SR,(x*32767).astype(np.int16))

# footsteps on leaves
def step():
    d=0.12; n=bp(noise(d),350,3200)*env(d,0.004,0.025)
    th=np.sin(2*np.pi*95*t_(d))*env(d,0.002,0.02)*0.6
    crisp=hp(noise(d),3000)*env(d,0.001,0.012)*0.25
    return n+th+crisp
b=np.zeros(int(0.6*SR))
for i,at in enumerate([0,0.12,0.25,0.36]): place(b,step()*(1-0.12*i)*rng.uniform(0.8,1.0),at+rng.uniform(0,0.015))
save('move',reverb(b,0.3,0.12),0.45)

# wood chop + found sparkle
def chop():
    d=0.25; y=bp(noise(d),500,900,2)*env(d,0.001,0.05)*1.4+bp(noise(d),1200,1600,2)*env(d,0.001,0.03)
    y+=np.sin(2*np.pi*180*t_(d))*env(d,0.001,0.04)*0.8
    return y
b=np.zeros(int(1.1*SR)); place(b,chop(),0); place(b,chop()*0.9,0.22)
for f,at in [(1760,0.55),(2349,0.63),(2637,0.71)]: place(b,bell(f,0.45,0.18)*0.35,at)
save('loot_chop',reverb(b,0.35,0.15),0.6)
# dig + clink
def scrape():
    d=0.2; return bp(noise(d),900,4000)*np.sin(np.pi*t_(d)/d)**2*0.8
b=np.zeros(int(1.0*SR)); place(b,scrape(),0); place(b,scrape()*0.8,0.22)
cl=bell(2100,0.5,0.12,((1,1),(1.58,0.6),(2.47,0.4),(3.9,0.2)))*0.6
place(b,cl,0.5)
for f,at in [(1976,0.62),(2637,0.7)]: place(b,bell(f,0.35,0.15)*0.25,at)
save('loot_dig',reverb(b,0.35,0.15),0.6)
# splash
b=np.zeros(int(0.9*SR))
for at in [0,0.07,0.16,0.3]:
    d=0.09; t=t_(d); f=np.linspace(rng.uniform(300,500),rng.uniform(900,1400),len(t))
    place(b,np.sin(2*np.pi*np.cumsum(f)/SR)*env(d,0.004,0.03)*0.5,at)
place(b,lp(noise(0.4),2500)*env(0.4,0.01,0.1)*0.4,0.0)
for f,at in [(1568,0.45),(2093,0.53)]: place(b,bell(f,0.35,0.15)*0.25,at)
save('loot_splash',reverb(b,0.4,0.2),0.55)

# magic shimmer
b=np.zeros(int(1.3*SR))
notes=[880,1047,1319,1568,1760,2093]
for i,f in enumerate(notes):
    y=bell(f,0.7,0.25)+bell(f*1.004,0.7,0.25)*0.6
    place(b,y*0.3,0.06*i)
d=0.8; t=t_(d); wh=noise(d)
# moving bandpass whoosh: a state-variable filter whose centre rises smoothly
sweep=np.zeros(len(t)); lo=bd=0.0
for k in range(len(t)):
    fc=600+3000*(k/len(t)); f=2*np.sin(np.pi*fc/SR); q=0.7
    hi_=wh[k]-lo-q*bd; bd+=f*hi_; lo+=f*bd; sweep[k]=bd
sweep/=np.max(np.abs(sweep))
place(b,sweep*np.sin(np.pi*t/d)**2*0.25,0)
save('ability',reverb(b,0.6,0.3),0.55)

# war drums
def drum(f0=75):
    d=0.6; t=t_(d); f=f0*(1+0.8*np.exp(-t/0.03)); y=np.sin(2*np.pi*np.cumsum(f)/SR)*env(d,0.002,0.18)
    y+=bp(noise(d),150,900)*env(d,0.001,0.03)*0.5
    return y
b=np.zeros(int(1.2*SR)); place(b,drum(),0); place(b,drum(70)*1.1,0.28)
save('battle_start',reverb(b,0.5,0.18,2500),0.8)

# hit
d=0.35; t=t_(d); f=130*(1+1.2*np.exp(-t/0.02))
y=np.sin(2*np.pi*np.cumsum(f)/SR)*env(d,0.001,0.07)+bp(noise(d),1200,4000)*env(d,0.001,0.015)*0.7+bp(noise(d),300,1200)*env(d,0.001,0.04)*0.5
save('hit',reverb(y,0.25,0.12),0.85)

# dice clatter
b=np.zeros(int(0.9*SR)); at=0.0; gap=0.03
for i in range(10):
    d=0.05; f=rng.uniform(1800,3800)
    c=bp(noise(d),f*0.85,f*1.15,2)*env(d,0.0005,0.006)*(1-i*0.07)
    c+=np.sin(2*np.pi*f*0.5*t_(d))*env(d,0.0005,0.008)*0.3
    place(b,c,at); at+=gap*rng.uniform(0.7,1.6); gap*=1.18
save('dice',reverb(b,0.25,0.1),0.5)

# recruit pop
d=0.25; t=t_(d); f=np.linspace(280,950,len(t))
y=np.sin(2*np.pi*np.cumsum(f)/SR)*env(d,0.003,0.04)
b=np.zeros(int(0.5*SR)); place(b,y,0); place(b,bell(1319,0.3,0.12)*0.3,0.05)
save('recruit',reverb(b,0.3,0.15),0.5)

# build hammer
def knock():
    d=0.2; return (bp(noise(d),450,650)*1.2+bp(noise(d),1000,1300)*0.6)*env(d,0.0008,0.035)+np.sin(2*np.pi*220*t_(d))*env(d,0.001,0.03)*0.5
b=np.zeros(int(0.7*SR))
for i,at in enumerate([0,0.14,0.28]): place(b,knock()*(1-0.1*i),at)
save('build',reverb(b,0.35,0.15),0.6)

# card flick
d=0.12; t=t_(d); y=bp(noise(d),2000,8000)*(t/d)**1.5*np.exp(-np.maximum(0,t-0.08)/0.01)
y2=bp(noise(0.06),1500,6000)*env(0.06,0.001,0.015)*0.6
b=np.zeros(int(0.25*SR)); place(b,y,0); place(b,y2,0.1)
save('card',reverb(b,0.2,0.08),0.4)

# authority chime
b=np.zeros(int(1.0*SR)); place(b,bell(1319,0.8,0.35),0); place(b,bell(1976,0.8,0.35)*0.8,0.1)
save('authority',reverb(b,0.5,0.25),0.4)

# poof
d=0.35; t=t_(d); x=noise(d); y=np.zeros(len(t)); s1=0.0
for k in range(len(t)):
    fc=3000*np.exp(-k/len(t)*3)+200; a=1-np.exp(-2*np.pi*fc/SR); s1+=a*(x[k]-s1); y[k]=s1
y*=env(d,0.005,0.09)
save('poof',reverb(y,0.3,0.15),0.45)

# your go: marimba
def marimba(f,d=0.5): 
    return bell(f,d,0.12,((1,1),(4,0.25),(10,0.05)))
b=np.zeros(int(0.6*SR)); place(b,marimba(784),0); place(b,marimba(1047)*0.9,0.09)
save('your_go',reverb(b,0.4,0.2),0.4)

# crumble
d=0.9; y=lp(noise(d),500)*env(d,0.01,0.25)
b=np.zeros(int(1.0*SR)); place(b,y*0.8,0)
for i in range(14):
    dd=0.04; f=rng.uniform(700,2500); place(b,bp(noise(dd),f*0.8,f*1.2)*env(dd,0.0005,0.008)*rng.uniform(0.2,0.6),rng.uniform(0.05,0.7))
save('crumble',reverb(b,0.4,0.15),0.6)
print('sfx done')

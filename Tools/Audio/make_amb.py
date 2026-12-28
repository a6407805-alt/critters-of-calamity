import numpy as np, scipy.signal as ss
from scipy.io import wavfile
import sys
SR=44100; rng=np.random.default_rng(7)
L=44.0; X=4.0  # generate 44 s, crossfade 4 s -> 40 s loop
N=int(L*SR)
def lp(x,f,o=2): b,a=ss.butter(o,f/(SR/2),'low'); return ss.lfilter(b,a,x)
def bp(x,lo,hi,o=2): b,a=ss.butter(o,[lo/(SR/2),hi/(SR/2)],'band'); return ss.lfilter(b,a,x)
def smooth_rand(n, rate, lo, hi):   # slow random curve
    k=max(2,int(n/SR*rate)+2); pts=rng.uniform(lo,hi,k)
    return np.interp(np.linspace(0,k-1,n),np.arange(k),pts)
t=np.arange(N)/SR
L_=np.zeros(N); R_=np.zeros(N)
def add(x,pan,at=0):
    i=int(at*SR); n=min(len(x),N-i)
    if n<=0: return
    gl=np.cos(pan*np.pi/2); gr=np.sin(pan*np.pi/2)
    L_[i:i+n]+=x[:n]*gl; R_[i:i+n]+=x[:n]*gr

# 1. warm air / distant canopy (brownish noise)
for pan in (0.25,0.75):
    w=np.cumsum(rng.standard_normal(N)); w=w-lp(w,8); w=lp(w,700); w/=np.std(w)
    add(w*smooth_rand(N,0.15,0.5,1.0)*0.18,pan)
# 2. leaves rustling in gusts
for pan in (0.2,0.8):
    r=bp(rng.standard_normal(N),1800,6500); r/=np.std(r)
    g=smooth_rand(N,0.3,0,1)**3
    add(r*g*0.025,pan)
# 3. far stream
s=bp(rng.standard_normal(N),300,1800); s/=np.std(s); add(s*0.05,0.6)
# 4. cicada swells
for pan,fc in ((0.15,4300),(0.85,5100)):
    c=bp(rng.standard_normal(N),fc*0.92,fc*1.08,3); c/=np.std(c)
    pulse=0.5+0.5*np.sin(2*np.pi*rng.uniform(38,52)*t)
    swell=np.clip(np.sin(2*np.pi*t/rng.uniform(9,13)+rng.uniform(0,6.28)),0,1)**2
    add(c*pulse*swell*0.03,pan)
# 5. crickets
for pan,f in ((0.3,4600),(0.7,4900)):
    period=rng.uniform(0.55,0.8); x=np.zeros(N)
    at=rng.uniform(0,1)
    while at<L-0.2:
        for p in range(3):
            d=0.018; tt=np.arange(int(d*SR))/SR
            ch=np.sin(2*np.pi*f*tt)*np.sin(np.pi*tt/d)**2
            i=int((at+p*0.033)*SR); x[i:i+len(ch)]+=ch
        at+=period*rng.uniform(0.95,1.05)
    gate=np.clip(smooth_rand(N,0.12,-0.6,1.0),0,1)
    add(x*gate*0.02,pan)
# 6. birds
def chirp(kind):
    if kind==0:   # quick up sweep
        d=rng.uniform(0.05,0.12); tt=np.arange(int(d*SR))/SR
        f=np.linspace(rng.uniform(2200,3000),rng.uniform(3500,5000),len(tt))
    elif kind==1: # falling whistle
        d=rng.uniform(0.15,0.35); tt=np.arange(int(d*SR))/SR
        f=np.linspace(rng.uniform(2800,3600),rng.uniform(1600,2200),len(tt))
    else:         # warble
        d=rng.uniform(0.12,0.25); tt=np.arange(int(d*SR))/SR
        f=rng.uniform(2500,3500)+400*np.sin(2*np.pi*rng.uniform(25,40)*tt)
    ph=2*np.pi*np.cumsum(f)/SR
    return (np.sin(ph)+0.15*np.sin(2*ph))*np.sin(np.pi*tt/d)**1.5
at=1.0
while at<L-2:
    kind=rng.integers(0,3); pan=rng.uniform(0.05,0.95); vol=rng.uniform(0.04,0.09)
    n=rng.integers(1,5); a=at
    for k in range(n):
        c=chirp(kind); add(c*vol*1.6,pan,a); a+=len(c)/SR+rng.uniform(0.04,0.15)
    at+=rng.uniform(1.8,5.5)
# 7. frogs
at=3.0
while at<L-1:
    pan=rng.uniform(0.1,0.9); f0=rng.uniform(130,210)
    for k in range(rng.integers(2,4)):
        d=0.11; tt=np.arange(int(d*SR))/SR
        y=sum(np.sin(2*np.pi*f0*h*tt)/h for h in range(1,7))*np.sin(np.pi*tt/d)**2
        y*=0.5+0.5*np.sin(2*np.pi*f0/4*tt)
        add(lp(y,1200)*0.05,pan,at+k*0.16)
    at+=rng.uniform(6,12)
# room/forest reverb
def rev(x):
    d=1.2; ir=lp(rng.standard_normal(int(d*SR)),3500)*np.exp(-np.arange(int(d*SR))/SR/0.3); ir/=np.sqrt(np.sum(ir**2))
    return x*0.75+ss.fftconvolve(x,ir)[:len(x)]*0.35
L2,R2=lp(rev(L_),8000),lp(rev(R_),8000)
# seamless loop
M=int((L-X)*SR); xf=int(X*SR)
def loop(x):
    y=x[:M].copy(); fadein=np.linspace(0,1,xf)
    y[:xf]=x[:xf]*fadein+x[M:M+xf]*(1-fadein)
    return y
L3,R3=loop(L2),loop(R2)
st=np.stack([L3,R3],1); st/=np.max(np.abs(st)); st*=0.5
wavfile.write(sys.argv[1],SR,(st*32767).astype(np.int16))
print('ambience', st.shape[0]/SR,'s')

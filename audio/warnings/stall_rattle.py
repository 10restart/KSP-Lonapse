#!/usr/bin/env python3
import sys,wave,numpy as np
# Stall rattle (stick shaker) from scratch, as a seamless loop. Usage: python3 -I stall_rattle.py out.wav (needs numpy).
# Knock rate, resonances and band levels are measurements of a reference, no audio of it is used.
R=44100; out=sys.argv[1]; rng=np.random.default_rng(11); SEC=3.0; RATE=72.3
RES=[(322,-6),(436,-11),(613,-8),(700,-9),(829,-3),(866,-4),(904,-5),(1157,-8),(1437,-4),(1480,0),(1600,-7),(1916,-7),(1981,-7)]
ED=[40,80,125,180,250,350,500,700,1000,1400,2000,2800,4000,5600,8000]; DB=[-25,-27,-26,-24,-13,-14,-10,-5,-8,0,-8,-7,-7,-9]
n=int(SEC*R); m=int(.045*R); t=np.arange(m)/R
def burst(seed):
    g=np.random.default_rng(seed); y=np.zeros(m)
    for f,d in RES: y+=10**(d/20)*np.sin(2*np.pi*f*t+g.uniform(0,6.28))*np.exp(-t/.0075)
    return y+2.2*g.standard_normal(m)*np.exp(-t/.0045)+.5*g.standard_normal(m)*np.exp(-t/.012)
kinds=[burst(1),burst(2)]; x=np.zeros(n+m); k=0; at=0.0
while at<SEC:
    i=int(at*R); amp=(1.0 if k%2==0 else .72)*(1+.10*rng.standard_normal())*min(1,.5+at/.05)
    b=kinds[k%2]*.8+burst(100+k)*.35; x[i:i+m]+=amp*b[:len(x)-i][:m]; at+=1/RATE*(1+.012*rng.standard_normal()); k+=1
x=x[:n]; f=np.fft.rfftfreq(n,1/R); F=np.fft.rfft(x); c=np.sqrt(np.array(ED[:-1])*np.array(ED[1:]))
for _ in range(8):
    B=np.array([10*np.log10((abs(F[(f>=l)&(f<u)])**2).sum()+1e-12) for l,u in zip(ED,ED[1:])]); B-=B.max()
    F=F*10**(np.interp(np.log(np.maximum(f,20)),np.log(c),np.array(DB)-B)/20)
F[f>7600]*=np.exp(-(f[f>7600]-7600)/350); x=np.fft.irfft(F,n)
x=np.tanh(x/np.sqrt((x*x).mean())*.30)
# Cut a whole number of knock pairs out of the middle, and fade the piece before it into its end: no seam in the loop.
L=int(round(94*2/72.3*R)); a=int(.25*R); c=int(.03*R); y=x[a:a+L].copy(); u=np.linspace(0,1,c)
y[-c:]=y[-c:]*np.sqrt(1-u)+x[a-c:a]*np.sqrt(u); x=y*10**(-18/20)/np.sqrt((y*y).mean())
w=wave.open(out,'wb'); w.setnchannels(1); w.setsampwidth(2); w.setframerate(R); w.writeframes((np.clip(x,-1,1)*32767).astype('<i2').tobytes()); w.close()

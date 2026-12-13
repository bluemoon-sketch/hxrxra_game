"""Score the two false steps in MatronEncounter. Mono at 48 kHz."""
from array import array
from pathlib import Path
from math import pi, sin, exp, tanh
from random import Random
import wave

root = Path(__file__).resolve().parents[1] / 'Assets/Game/Resources'
rate = 48000
rand = Random(800)

def read(path):
    with wave.open(str(root / (path + '.wav'))) as f:
        assert (f.getframerate(), f.getsampwidth(), f.getnchannels()) == (rate, 2, 2)
        a = array('h', f.readframes(f.getnframes()))
    return [(x+y)/65536 for x,y in zip(a[::2],a[1::2])]

def write(name, samples):
    for lag, strength in [(1130,.15),(2340,-.11),(3711,.08)]:
        for i in range(lag, len(samples)):
            samples[i] += strength*samples[i-lag]
    peak = max(map(abs,samples))
    out = array('h',(round(28400*tanh(1.36*x/peak)) for x in samples))
    with wave.open(str(root / 'Foley' / (name+'.wav')), 'wb') as f:
        f.setparams((1,2,rate,0,'NONE','not compressed'))
        f.writeframes(out.tobytes())

def sample(a,t):
    i=int(t*rate)
    return a[i] if 0<=i<len(a) else 0

# Toe, four diminishing bounces, ceramic tile seams, then the baseboard.
glass = [0.] * (rate*2)
for when,gain in [(0,.56),(.236,1),(.402,.74),(.514,.52),(.586,.39),(.752,.18),(.96,.13),(1.25,.08),(1.61,.33)]:
    pitch = rand.uniform(.977,1.02)
    for i in range(int(.34*rate)):
        t=i/rate
        ring=sum(amp*sin(2*pi*freq*pitch*t)*exp(-decay*t) for freq,amp,decay in
                 [(648,.47,37),(1640,.71,18),(2890,.33,25),(4521,.24,41),(5300,.13,69)])
        noise=rand.uniform(-1,1)*exp(-246*t)
        glass[int(when*rate)+i]+=gain*(ring+noise+sin(822*t)*exp(-56*t)) * min(1,t/.0007)
low=0
for i in range(int(.52*rate),int(1.61*rate)):
    t=i/rate
    low+=.17*(rand.uniform(-1,1)-low)
    glass[i]+=low*(1+.62*sin(2*pi*(8*t-2.47*t*t)))*.63*(1.61-t)
write('BottleRoll',glass)

# The squeezed reed bends up sharply. Air rushing back makes a smaller answering chirp.
toy=[0.]*int(rate*.89)
for start,length,hz,gain in [(0,.452,925,1),(.49,.247,1270,.55)]:
    phase=0
    for i in range(int(rate*length)):
        t=i/rate
        x=t/length
        phase+=2*pi*hz*(.8+.48*sin(pi*x**.61)+.04*sin(49*t)+.008*rand.uniform(-1,1))/rate
        env=min(1,t/.019,(length-t)/.072)
        reed=sin(phase+.46*sin(2*phase))+.37*sin(2*phase)+.11*sin(5*phase)
        toy[int(start*rate)+i]=gain*env*(reed+.22*rand.uniform(-1,1))
write('TeddySqueak',toy)

# Use the existing vocal takes and gate the gasp as the hand closes over the lips.
gasp=read('PatientEscape/Gasp')
cry=read('PatientEscape/Scream')
out=[]
for i in range(round(.65*rate)):
    t=i/rate
    out.append(sample(gasp,.06+t*1.38)*min(1,t/.018,max(0,(.48-t)/.085)))
write('LoungeGasp',out)
out=[]
for i in range(round(1.03*rate)):
    t=i/rate
    onset=min(1,t/.013,max(0,(.93-t)/.2))
    tremor=sum(exp(-((t-j)/.031)**2) for j in (.21,.357,.502))
    out.append(onset*(1-.72*tremor)*sample(cry,t*1.19+.0025*sin(42*t)))
write('LoungeYelp',out)

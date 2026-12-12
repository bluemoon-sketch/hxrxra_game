"""Dry joint snaps synchronized to BedPatient. No external samples."""
from math import exp, sin, pi, tanh
from random import Random
from array import array
from pathlib import Path
import wave

rng = Random(7131)
rate = 48000
mix = [0.] * int(2.67 * rate)

def tap(start, volume, pitch, decay):
    # Short fibre impulse with a deeper, pitch-dropping body resonance.
    low = prev = 0.
    start = int(start*rate)
    for i in range(min(int(.12*rate), len(mix)-start)):
        t = i/rate
        prev = low
        low += .33*(rng.uniform(-1, 1)-low)
        grain = (low-prev*.65)*exp(-t/(.0025*decay))
        pop = sin(2*pi*pitch*(t+.004*(1-exp(-t*280))))*exp(-t/(.013*decay))
        tick = sin(2*pi*(pitch*4.1+240)*t)*exp(-t/(.003*decay))
        mix[start+i] += volume*(1.8*grain + .56*pop + .18*tick)*min(1,i/8)

def crack(at,gain,pitch):
    t = at-6.01
    for j in range(12):
        tap(t-rng.uniform(.004,.045),gain*rng.uniform(.025,.098),pitch*rng.uniform(2,6),.34)
    tap(t,gain,pitch,1)
    tap(t+.0058,gain*.78,pitch*1.68,.62)
    tap(t+.016,gain*.53,pitch*.61,1.65)
    for j in range(19):
        delay=rng.expovariate(35)
        tap(t+delay,gain*rng.uniform(.07,.31)*exp(-delay*16),pitch*rng.uniform(1,5),.67)

for event in [(6.10,.83,307),(6.29,.47,176),(6.47,.67,446),(7.00,.98,128),
              (7.22,.54,281),(7.70,.94,210),(7.747,.5,379),(8.09,.39,421),(8.277,.74,162)]:
    crack(*event)
# Quiet, short tiled-room reflections.
for delay, gain in [(.019,.14),(.029,-.105),(.048,.097),(.073,.073),(.112,-.048)]:
    n=int(rate*delay)
    for i in range(n,len(mix)):
        mix[i]+=mix[i-n]*gain
pcm=array('h',(int(25600*tanh(x*1.1)) for x in mix))
path=Path('Assets/Game/Resources/PatientEscape/JointCracks.wav')
with wave.open(str(path),'wb') as f:
    f.setparams((1,2,rate,0,'NONE',''))
    f.writeframes(pcm.tobytes())
print('peak',max(abs(x) for x in pcm), 'duration',len(pcm)/rate)

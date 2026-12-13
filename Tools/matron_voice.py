"""Render the matron's rattle, charge, bite and roars from the ward's mono recordings."""
from array import array
from math import sin, exp, pi, tanh
from pathlib import Path
from random import Random
import wave

folder = Path(__file__).resolve().parents[1] / 'Assets/Game/Resources/WardAudio'
rate = 48000
rng = Random(372)

def load(name):
    with wave.open(str(folder / ('Matron' + name + '.wav'))) as f:
        assert (f.getnchannels(), f.getsampwidth(), f.getframerate()) == (1, 2, rate)
        a = array('h', f.readframes(f.getnframes()))
    return [x / 32768 for x in a]

def write(name, signal):
    # Short, uneven reflections for the tiled room. Keep headroom for other cues.
    for lag, gain in [(1380, .19), (2160, -.12), (4165, .12)]:
        for i in range(lag, len(signal)):
            signal[i] += signal[i-lag]*gain
    peak = max(map(abs, signal))
    data = array('h', (round(24600*tanh(1.6*x/peak)) for x in signal))
    with wave.open(str(folder / ('Matron' + name + '.wav')), 'wb') as f:
        f.setparams((1, 2, rate, 0, 'NONE', 'not compressed'))
        f.writeframes(data.tobytes())

def sample(a, t):
    i = int(t*rate)
    return a[i] if 0 <= i < len(a) else 0

def voice(rush):
    air, cry = load('IdleB'), load('AttackB')
    out = []
    duration = 1.62 if rush else 2.7
    phase = low = hiss = 0
    for i in range(int(rate*duration)):
        t = i/rate
        pulse = max(0, sin(2*pi*(6*t+3*t*t)))**7
        rasp = rng.uniform(-1, 1)
        low += .12*(rasp-low)
        hiss += .45*(rasp-hiss)
        phase += (83+7*sin(39*t)+14*pulse+55*min(1,t/.68) * rush)*2*pi/rate
        throat = sin(phase+.48*sin(phase*2))+.35*sin(3.07*phase)
        # A reversed inhale contracts into a double voice as the shoulders coil.
        if rush:
            swell = min(1, t/.68)*exp(-3*max(0,t-.83))
            sound = .64*sample(air, 2.4-1.3*t)+sample(cry,t+.12)+.54*sample(cry,.78*t+.23)
            sound += swell*(.18*throat+.26*(hiss-low)+.06*sin(phase*6.11))
        else:
            sound = .84*sample(air,.31+.81*t)+.43*sample(air,3.65-1.13*t)
            sound += (.03+.14*pulse)*(throat+1.7*low)*exp(-.66*t)
        out.append(sound*min(1,t/.035,(duration-t)/.32))
    write('Rush' if rush else 'Rattle',out)

voice(False)
voice(True)
impact = load('Impact')
out = []
wet = 0
for i in range(rate):
    t = i/rate
    wet += .27*(rng.uniform(-1,1)-wet)
    crack = sum(exp(-42*(t-x)) for x in (0,.034,.095,.137,.28,.329) if t>=x)
    body = .4*sin(2*pi*(109*t-115*t*t))*exp(-16*t)
    out.append((.76*sample(impact,t)+body+wet*crack*.55)*min(1,t/.002,(1-t)/.1))
write('Bite',out)

# Reinforce the charge cry with a lower, slightly delayed attack. Keep a
# sharp leading edge on the first call and a shorter answer during pursuit.
def roar(first):
    rush = load('Rush')
    attack = load('AttackA' if first else 'AttackB')
    duration = 2.06 if first else 1.63
    low = presence = bass = 0
    out = []
    for i in range(round(rate*duration)):
        t = i/rate
        pos = (.158+.81*t if first else .21+.97*t) + .0013*sin(23*t)
        lead = sample(rush, pos)
        growl = sample(attack, .18+(.691 if first else .842)*t)
        double = sample(rush, .084+.65*t+.002*sin(15*t))
        low += .035*(growl-low)
        presence += .21*(lead-presence)
        bass += .012*(double-bass)
        core = lead+.64*growl+.39*double+.69*low+.57*bass
        rasp = .72*(lead-presence)
        drive = tanh(1.73*core)*.63+.43*core+rasp
        out.append(drive*min(1,t/.023,(duration-t)/.39))
    write('RoarA' if first else 'RoarB', out)

roar(True)
roar(False)

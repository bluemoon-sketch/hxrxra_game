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

# Real rubber squeaker takes: "Squeak toy sounds" by bart (CC0).
# https://opengameart.org/content/squeak-toy-sounds
# Rebuild separately: python Tools/lounge_foley.py --toys path/to/squeak_toy.zip
# https://opengameart.org/sites/default/files/squeak_toy.zip
def squeakers(archive):
    from hashlib import sha256
    from zipfile import ZipFile
    if sha256(archive.read_bytes()).hexdigest() != '3ba6419b05ebf8e0b7dd4395b3c10f26811c037e357143f10a159acdb2dabfb8':
        raise ValueError('Expected the original CC0 squeak_toy.zip from OpenGameArt')

    # The source files contain 44.1 kHz IEEE float stereo. Remove handling rumble
    # before the varispeed pass, keeping the real attack and escaping air.
    takes = {}
    with ZipFile(archive) as z:
        for n in (1, 2, 3, 5):
            wav = z.read(f'squeak toy/squeak toy - squeak{n}.wav')
            offset = wav.index(b'data') + 8
            size = int.from_bytes(wav[offset-4:offset], 'little')
            pcm = array('f', wav[offset:offset+size])
            dc = 0.
            samples = []
            for a, b in zip(pcm[::2], pcm[1::2]):
                x = (a+b)*.5
                dc += .02*(x-dc)
                samples.append(x-dc)
            takes[n] = samples

    # Separate the outstroke and return on the original pressure minimum.
    cuts = {1:(.066,.282,.507), 2:(.032,.212,.418), 3:(.046,.202,.339),
            4:(.387,.527,.704), 5:(.128,.287,.486)}
    # Each toy has its own squeeze, refill, two tape speeds and pressure gap.
    # Keep the release light under the yelp 500 ms after the close-up step.
    for name, push, pull, speed, refill, gap in [
        ('Duck',   1, 2, .713,.80,.035),
        ('Pig',    2, 4, .605,.85,.015),
        ('Whale',  5, 1, .546,.79,.031),
        ('Frog',   3, 5, .772,.87,.023),
        ('Bunny',  2, 3, .817,.95,.051),
        ('Turtle', 4, 2, .638,.685,.061)
    ]:
        def stroke(n, back, ratio):
            data = takes[3 if n==4 else n]
            first, last = cuts[n][back:back+2]
            count = round(rate*(last-first)/ratio)
            out = []
            lp = soft = 0.
            for i in range(count):
                pos = (first + i*ratio/rate)*44100
                k = int(pos)
                sample = data[k]+(pos-k)*(data[k+1]-data[k])
                lp += .54*(sample-lp)
                soft += .5*(lp-soft)
                out.append(soft*min(1,i/240,(count-1-i)/580))
            peak = max(map(abs,out))
            return [x/peak for x in out]

        squeeze = stroke(push,0,speed)
        release = stroke(pull,1,refill)
        samples = squeeze + [0.]*round(rate*gap) + [.33*x for x in release]
        # A dull shoe contact on the hollow shell, then a lighter flex.
        for start, gain in [(0,.10), (len(squeeze),.045)]:
            for i in range(4800):
                t = i/rate
                samples[start+i] += gain*exp(-61*t)*sin(2*pi*(103*t+1.3*(1-exp(-68*t))))
        # Vent noise softens the boundary between compression and refill.
        noise = Random(name)
        low = high = 0.
        for i in range(len(samples)):
            low += .07*(noise.uniform(-1,1)-low)
            high += .63*(low-high)
            samples[i] += .58*(low-high)*min(1,i/900,(len(samples)-i)/7500)
        samples.extend([0.]*4800)
        # Leave headroom for the Effects bus and play overlapping the nurse.
        for delay, gain in [(917,.09),(1621,-.054),(2999,.034)]:
            for i in range(delay,len(samples)):
                samples[i] += gain*samples[i-delay]
        peak = max(map(abs,samples))
        pcm = array('h',(round(20700*tanh(1.13*x/peak)) for x in samples))
        with wave.open(str(root/'Foley'/('Squeaky'+name+'.wav')), 'wb') as f:
            f.setparams((1,2,rate,0,'NONE','not compressed'))
            f.writeframes(pcm.tobytes())

def other_foley():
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

if __name__ == '__main__':
    import argparse
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--toys', type=Path, metavar='squeak_toy.zip',
                        help='build only the six lounge toys from the CC0 recording')
    args = parser.parse_args()
    if args.toys:
        squeakers(args.toys)
    else:
        other_foley()

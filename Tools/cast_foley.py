"""Render plaster scraping tile and the tile giving way. Run with Python + numpy."""
from pathlib import Path
import wave
import numpy as np

folder = Path(__file__).resolve().parents[1] / "Assets/Game/Resources/Foley"
rate = 48000
rng = np.random.default_rng(7203)
rand = rng.uniform


def noise(t, low, high):
    f = np.fft.rfftfreq(len(t), 1/rate)
    band = (1-np.exp(-(f/low)**2))*np.exp(-(f/high)**2)
    x = np.fft.irfft(np.fft.rfft(rng.normal(size=len(t)))*band, n=len(t))
    return x / x.std()


def strike(buf, start, gain, pitch, decay):
    # Inharmonic ceramic modes excited by a short, gritty contact.
    i = round(start*rate)
    out = buf[i:i+round(rate*decay*6)]
    t = np.arange(len(out))/rate
    x = .32*noise(t, 600, 7800)*np.exp(-t*5/decay)
    for ratio, level in [(1, .86), (1.57, .53), (2.68, .32), (3.93, .11)]:
        x += level*np.sin(2*np.pi*pitch*ratio*t)*np.exp(-t*ratio/decay)
    out += gain*x*np.minimum(1, t*5500)


def save(name, x):
    for delay, gain in [(.017,.16),(.033,-.12),(.056,.095),(.091,.064)]:
        n = round(rate*delay)
        x[n:] += gain*x[:-n]
    x = np.tanh(x*1.68 / np.max(np.abs(x)))
    x[-2400:] *= np.linspace(1, 0, 2400)
    with wave.open(str(folder/(name+".wav")), "wb") as f:
        f.setparams((1, 2, rate, 0, "NONE", ""))
        f.writeframes(np.rint(x*28700).astype("<i2").tobytes())


def scrape():
    t = np.arange(round(rate*.84))/rate
    # Pressure varies with the running stride. The rigid rim rattles over grout lines.
    load = .72+.16*np.cos(2*np.pi*t/.15)+.105*noise(t, 4, 26)
    grit = noise(t, 1700, 5800)*np.clip(.15+.11*noise(t, 20, 175), 0, .42)
    x = .38*noise(t, 63, 235)+.39*noise(t, 270, 1200)+grit
    phase = np.cumsum(2*np.pi*(210+74*load+14*noise(t, 10, 48))/rate)
    x += .32*np.sin(phase)+.15*np.sin(phase*2.47)
    for _ in range(420):
        strike(x, rand(0,.79), rand(.03,.33), rand(460,3200), rand(.001,.006))
    for offset in np.arange(.009,.8,.10):
        strike(x, offset, .71, rand(145,216), .019)
        strike(x, offset+.006, .43, rand(420,580), .012)
    save("CastScrape", x*load*np.minimum(1, t/.008))


def fracture():
    t = np.arange(round(rate*1.42))/rate
    # A heavy slab breaks first. Smaller fragments land in staggered groups.
    x = 1.45*np.sin(2*np.pi*(59*t+2.6*(1-np.exp(-44*t))))*np.exp(-13*t)
    x += .84*noise(t, 70, 360)*np.exp(-12*t)
    x += .81*noise(t, 435, 5400)*np.exp(-28*t)
    for start in [0,.008,.026,.042,.077,.105]:
        strike(x, start, rand(1.0,2.0), rand(246,810), rand(.015,.041))
    for _ in range(87):
        start = rand(0,1)**2*.39
        strike(x, start, rand(.16,.94)*np.exp(-4*start), rand(840,3240), rand(.004,.025))
    for _ in range(44):
        start = rand(.25,1.02)
        pitch = rand(784,3150)
        gain = rand(.09,.42)*(1.17-.58*start)
        strike(x, start, gain, pitch, rand(.012,.034))
        strike(x, start+rand(.05,.21), .39*gain, pitch*1.03, .014)
    save("CastTileBreak", x*np.minimum(1, t/.0008))


if __name__ == "__main__":
    scrape()
    fracture()

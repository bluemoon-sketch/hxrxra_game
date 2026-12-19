"""Bake the orthopedics spider family. Run with Python, NumPy and SciPy from the repo.
Mono PCM for spatial playback. Only existing project sounds and seeded synthesis are used.
"""
import wave
from pathlib import Path
from uuid import uuid4
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

root = Path(__file__).resolve().parents[1]
folder = root / "Assets/Game/Resources/WardAudio"
rate = 48000
rng = np.random.default_rng(52313)
rand = rng.uniform
sin, exp, pi = np.sin, np.exp, np.pi
clips = {}


def axis(duration):
    return np.arange(round(duration * rate)) / rate


def band(x, low, high):
    return sosfilt(butter(2, (low, high), "bandpass", fs=rate, output="sos"), x)


def noise(t, lo, hi):
    a = band(rng.standard_normal(len(t)), lo, hi)
    return a / max(.001, np.std(a))


def phase(f):
    return (2 * pi / rate) * np.cumsum(f)


def env(t, attack, release):
    return np.minimum(1, np.maximum(0, np.minimum(t / attack, (t[-1] - t) / release)))


def layer(dst, start, audio):
    i = round(start * rate)
    n = min(len(dst) - i, len(audio))
    if n > 0:
        dst[i:i + n] += audio[:n]


def sample(name, t):
    if name not in clips:
        with wave.open(str(folder / (name + ".wav"))) as src:
            assert (src.getnchannels(), src.getsampwidth(), src.getframerate()) == (1, 2, rate)
            clips[name] = np.frombuffer(src.readframes(src.getnframes()), "<i2") / 32768
    a = clips[name]
    return np.interp(t * rate, np.arange(len(a)), a, left=0, right=0)


def bake(name, x, peak=.72, room=.18, drive=1.9):
    # Diffuse tail and early tile reflections without long repeats.
    t = axis(len(x) / rate)
    wet = axis(.43)
    ir = noise(wet, 170, 6300) * exp(-wet * 13) * (wet > .019)
    ir *= room / np.linalg.norm(ir)
    for delay, gain in [(.014, .77), (.029, -.46), (.053, .39), (.093, -.25)]:
        ir[round(delay * rate)] += room * gain
    x = band(x, 38, 12800)
    x = np.tanh(x * drive / np.max(np.abs(x)))
    x += fftconvolve(x, ir)[:len(x)]
    x = peak * x / np.max(np.abs(x)) * env(t, .0006, min(.074, t[-1] * .20))
    # Soft knees on the individual stems. At the default FX gain (+6 dB),
    # the airborne cry and a centred contact share the same output channel.
    limit = {"SpiderHatch": .58, "SpiderLand": .56, "SpiderImpact": .425,
             "SpiderBite": .52, "SpiderClamp": .49, "SpiderDrop": .47,
             "SpiderAttackA": .49, "SpiderAttackB": .49, "SpiderRake": .49,
             "SpiderLift": .64, "SpiderDeath": .62, "SpiderSpit": .58}.get(name, peak)
    if name.startswith("SpiderChirp"):
        limit = .51
    if limit < peak:
        knee = .49 * limit
        excess = np.maximum(0, np.abs(x) - knee)
        x = np.sign(x) * (np.minimum(np.abs(x), knee) + (limit-knee)*np.tanh(excess/(limit-knee)))
    # Leave space for the separate hit/landing cue across the animation's hit window.
    window = {"SpiderAttackA": (.53, .69), "SpiderAttackB": (.89, 1.07),
              "SpiderRake": (.90, 1.10), "SpiderDrop": (1.16, 1.30)}.get(name)
    if window:
        a, b = window
        x *= np.interp(t, [a-.045, a, b+.08, b+.21], [1, .62, .62, 1])
    clips[name] = x
    path = folder / (name + ".wav")
    # Preserve the hand-edited adult steps after consuming the seeded draws
    # so regenerating the voices leaves both the steps and brood timing intact.
    if name.startswith("Steps/SpiderStep") and path.is_file():
        return
    with wave.open(str(path), "wb") as out:
        out.setparams((1, 2, rate, 0, "NONE", "PCM"))
        out.writeframes(np.rint(x * 32767).astype("<i2").tobytes())
    meta = Path(str(path) + ".meta")
    if not meta.exists():
        template = (folder / "Silk.wav.meta").read_text().splitlines()
        template[1] = "guid: " + uuid4().hex
        meta.write_text("\n".join(line.rstrip() for line in template) + "\n")
    print(f"{name:24s} {len(x)/rate:4.2f}s   {20*np.log10(np.std(x)):5.1f} dB RMS")


def tick(f, decay, wet=0):
    t = axis(decay * 6)
    p = phase(f * (.82 + .56 * exp(-t * 440)))
    x = sin(p) + .52 * sin(1.77 * p) + .25 * sin(2.81 * p)
    x += .74 * noise(t, f * .65, min(13900, 4 * f))
    x += wet * noise(t, 310, 1880)
    return x * (1 - exp(-t * 4100)) * exp(-t / decay)


def scatter(dst, start, length, count, gain, f=1500, wet=0):
    for _ in range(count):
        at = rand()
        layer(dst, start + length * at, gain * rand(.34, 1) * (1 - .62 * at)
              * tick(f * rand(.54, 1.91), rand(.003, .015), wet))


def mass(duration, freq=64):
    t = axis(duration)
    p = phase(freq * (.86 + 2.4 * exp(-t * 38)))
    return (sin(p) + .36 * sin(1.91*p) + .47 * noise(t, 65, 220)) * exp(-5*t/duration)


def shriek(duration, f, bend):
    # Split and bend two stridulating voices. The broken rasp rides the pitch contour.
    t = axis(duration)
    u = t / duration
    p = phase(f * (1 + .26 * sin(pi * u) + bend * u + .049 * sin(129*t) + .025 * noise(t, 11, 49)))
    grain = (.55 + .45 * sin(phase(48 + 63*u + 16*sin(t*42)))) ** 2
    s = sin(p + .62 * sin(2.04*p)) + .47 * sin(1.31*p) + .54 * noise(t, 1450, 5750)
    return s * (.23 + grain) * env(t, duration * .13, duration * .48)


def roar(duration, peak, which, base):
    t = axis(duration)
    # Irregular vocal folds, a separate subharmonic and a brushed upper shell.
    s = np.interp(t, [0, .45*peak, peak, peak+.11, duration], [.58, .82, 1.45, 1.18, .47])
    f = base * s * (1 + .064 * sin(44*t) + .077 * noise(t, 5, 44))
    p = phase(f)
    fold = np.tanh(3.1 * (sin(p + .71*sin(p*1.97)) + .32*sin(.49*p)))
    rasp = fold * (.76 + noise(t, 125, 930) * .39)
    x = .61*band(rasp, 71, 450) + .82*band(rasp, 510, 1270) + .58*band(rasp, 1710, 3450)
    x += .84*sample("WardenAttack" + which, .32 + t*.69) + 1.09*sample("CrawlerAttack" + which, .11 + t*.91)
    x += .14*noise(t, 1540, 6900) * (.4 + .6*fold)
    x *= np.interp(t, [0, peak*.19, peak*.69, peak, peak+.13, duration], [0, .41, .31, 1, .85, 0])
    layer(x, peak*.78, shriek(min(duration-peak, .75), base*6, -.44)*.32)
    scatter(x, .008, peak*.74, 10, .21, 937, .54)
    return x


for i, key in enumerate("ABC"):
    t = axis(2.65)
    breath = sample("CrawlerIdle" + key, .08 + t*.76) + sample("WardenIdle"+key, t*.82)
    breath += noise(t, 1400, 4610) * (.05 + .044*sin(11*t + i))
    breath *= env(t, .42, .86)
    for at in [.17, .34, 1.09, 1.81]:
        scatter(breath, at + rand(.0, .21), .15, 6, .16, 1150, .55)
    layer(breath, .68+i*.27, shriek(.42, 405+i*52, -.55)*.22)
    bake("SpiderIdle"+key, breath, .51)

for name, duration, peak, base, which in [
        ("AttackA", 1.21, .535, 92, "A"), ("AttackB", 1.56, .89, 75, "B"),
        ("Rake", 1.69, .90, 104, "B"), ("Lift", 1.78, .43, 91, "A"),
        ("Death", 1.38, .14, 73, "B")]:
    x = roar(duration, peak, which, base)
    layer(x, peak-.062, mass(.51)*.64)
    scatter(x, peak, .33, 14, .22, 824, 1)
    if name == "Rake":
        layer(x, peak+.17, shriek(.29, 724, -.51)*.47)
    if name == "Lift":
        layer(x, .71, shriek(.86, 437, .67)*.49)
    bake("Spider"+name, x, .70, .24, 2.24)

t = axis(1.36)
x = noise(t, 190, 1290)*np.sin(pi*t/t[-1])**3*.18
x += noise(t, 1650, 4600)*np.sin(pi*t/t[-1])**4*.13
for at in [.04,.19,.28,.38,.42,.48,.54,.58]:
    layer(x, at, tick(rand(435, 1550), .02, .76)*.36)
layer(x, .29, shriek(.65, 490, .34)*.56)
bake("SpiderPrime", x)
t = axis(.59)
x = noise(t, 350, 5950)*(.12 + .22*exp(-t*14))*env(t, .004, .43)
layer(x, 0, mass(.28, 123)*.71)
layer(x, .01, shriek(.21, 1327, -.68)*.58)
scatter(x, .004, .21, 19, .33, 1297, 1)
bake("SpiderSpit", x)
t = axis(1.51)
x = sample("WardenIdleC", 2.4-t*.99)*env(t,.6,.19)
x += noise(t, 180, 2350)*env(t,1.1,.32)**3*.32
scatter(x, .08, 1.05, 41, .22, 810)
bake("SpiderDrop", x, .56)
t = axis(1.19)
x = mass(1.19, 58)*.77 + sample("WardenImpact",t*.72)*.76
for at in [0,.016,.043,.077,.15]:
    layer(x,at,tick(rand(335,780),.026,1.3)*.46)
scatter(x,.025,.51,53,.29,1380)
bake("SpiderLand",x,.78,.26)

t = axis(.72)
x = sample("CrawlerImpact",t*1.24)*.89
layer(x,0,mass(.4,94)*.87)
scatter(x,.001,.21,22,.31,1280,1.38)
bake("SpiderImpact",x,.68)
t = axis(.62)
x = noise(t, 195, 1490)*exp(-t*6.8)*.47
layer(x,0,mass(.34,85))
for at in [.002,.024,.065,.13,.17,.29]:
    layer(x,at,tick(rand(470,1470),.023,1.3)*.49)
scatter(x,.07,.31,23,.27,1024,1.6)
bake("SpiderBite",x,.74)
bake("SpiderClamp",roar(2.08,.31,"B",75),.61)
x = roar(1.09, .19, "A", 85)
layer(x, .045, mass(.46, 66)*.57)
layer(x, .32, shriek(.54, 512, -.56)*.45)
bake("SpiderAlert", x, .59, .24, 2.32)
for i in range(6):
    x = mass(.38,rand(84,131))*.41
    for at in [.001,.04,.097,.16]:
        layer(x,at+rand(0,.017),tick(rand(510,1330),rand(.009,.022),.7)*rand(.32,.72))
    scatter(x,.02,.24,11,.22,1740)
    bake("Steps/SpiderStep"+str(i),x,.66,.12)

# The sac strains for three seconds. Its low rip is shared, but each little voice travels.
t = axis(3)
x = noise(t, 165, 870)*(.16+.14*sin(12*t))*env(t,2.5,.11)
for at in [.07,.51,.92,1.31,1.59,1.86,2.09,2.28,2.46,2.62,2.77,2.86]:
    scatter(x,at,.11,9,.13+.092*at,938,1.14)
    layer(x,at, mass(.23,rand(83,148))*(.12+.13*at))
bake("SpiderCrack",x,.65,.16)
t = axis(1.14)
x = noise(t, 180, 2590)*exp(-t*5)*.57
layer(x,0,mass(.68,85)*1.14)
layer(x,.055,mass(.59,97)*.71)
scatter(x,.002,.17,52,.53,1439,1.2)
scatter(x,.086,.63,51,.34,1944,1.42)
bake("SpiderHatch",x,.81,.26,2.88)
for i in range(3):
    t = axis(.93)
    x = np.zeros_like(t)
    scatter(x,.004,.16,14,.32,1920,1)
    layer(x,.036+.022*i,shriek(.28+.06*i,1090+i*220,-.49)*.92)
    layer(x,.34+.067*i,shriek(.18,952+i*290,.28)*.48)
    scatter(x,.24,.5,23,.25,2240)
    bake("SpiderChirp"+str(i),x,.66,.17)
    x = np.zeros_like(axis(.46))
    for at in [.001,.024,.067,.12,.19,.21,.31]:
        layer(x,at+rand(0,.011),tick(rand(1110,3050),rand(.003,.008),.52)*rand(.23,.58))
    scatter(x,.045,.28,12,.13,2415)
    bake("SpiderScuttle"+str(i),x,.56,.10)
    x = np.zeros_like(axis(.26))
    layer(x,.002,tick(1010+i*240,.016,.68))
    layer(x,.021,tick(680+i*90,.013,1.4)*.9)
    layer(x,.006,shriek(.115,1405+i*187,-.53)*.66)
    bake("SpiderNip"+str(i),x,.64,.12)

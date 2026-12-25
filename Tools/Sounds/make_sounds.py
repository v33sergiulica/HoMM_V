"""Makes combat sounds out of noise and sine waves, into Assets/Resources/Audio/Combat.

    python Tools/Sounds/make_sounds.py

Needs numpy and scipy. The game picks at random among files with the same name, such as BowShot_1 and BowShot_2.
A recording can take the place of any of them: delete the made ones and add yours under the same name.
"""
import wave
from pathlib import Path

import numpy as np
from scipy.signal import butter, sosfilt

RATE = 44100
FOLDER = Path(__file__).resolve().parents[2] / "Assets/Resources/Audio/Combat"


def times(seconds):
    return np.arange(int(RATE * seconds)) / RATE


def band(sound, low, high):
    return sosfilt(butter(2, [low, high], "band", fs=RATE, output="sos"), sound)


def curve(t, *points):
    """A line through (time, value) points."""
    return np.interp(t, *zip(*points))


def wobble(random, length, rate, depth):
    """Slow random changes in volume, around 1."""
    steps = random.uniform(1 - depth, 1 + depth, int(length / RATE * rate) + 3)
    return np.interp(np.arange(length) / RATE * rate, np.arange(len(steps)), steps)


def add(sound, piece, at):
    start = int(at * RATE)
    end = min(len(sound), start + len(piece))
    if start < end:
        sound[start:end] += piece[: end - start]


IMPACT = 0.12  # When a heavy weapon lands, after its sound has begun with the swing


def swing(random, t, low, high, peak=IMPACT, width=0.06):
    """Air that a weapon cuts through, loudest at `peak`."""
    noise = random.normal(size=len(t))
    rise = np.exp(-(((t - peak) / width) ** 2))
    return band(noise, low, high) * rise + 0.5 * band(noise, high, high * 2.2) * rise ** 2


def after(t, start):
    """Time since `start`, and whether it has passed."""
    return np.maximum(0, t - start), t >= start


def ring(t, random, pitches, decay):
    """Metal that rings: tones that don't fit together."""
    return sum(np.sin(2 * np.pi * p * random.uniform(0.98, 1.02) * t) * np.exp(-t * decay * (1 + 0.3 * i)) / (1 + 0.5 * i) for i, p in enumerate(pitches))


def axe(random):
    """A whoosh that ends in a hard chop with a little metal in it."""
    t = times(0.5)
    s, hit = after(t, IMPACT)
    thud = np.sin(2 * np.pi * random.uniform(88, 104) * s * (1 + 0.5 * np.exp(-s * 50))) * np.exp(-s * 24)
    crack = band(random.normal(size=len(t)), 400, 3200) * np.exp(-s * 60)
    metal = ring(s, random, (1130, 1720, 2590, 3410), 26)
    return 1.1 * swing(random, t, 350, 1300) + (1.3 * thud + 2.2 * crack + 0.16 * metal) * hit, 0.85


def hammer(random):
    """A slow, low whoosh and a heavy slam that shakes the ground."""
    t = times(0.8)
    s, hit = after(t, IMPACT)
    boom = np.sin(2 * np.pi * random.uniform(50, 58) * s * (1 + 0.9 * np.exp(-s * 38))) * np.exp(-s * 9)
    slam = band(random.normal(size=len(t)), 120, 1100) * np.exp(-s * 34)
    metal = ring(s, random, (310, 545, 870, 1390), 15)
    sound = 0.9 * swing(random, t, 160, 700, width=0.08) + (1.7 * boom + 2.4 * slam + 0.13 * metal) * hit
    for at in random.uniform(0.2, 0.6, 14):  # Small stones that fall back
        c = times(0.02)
        add(sound, random.uniform(0.03, 0.12) * band(random.normal(size=len(c)), 700, 3000) * np.exp(-c * 260), at)
    return sound, 0.95


def scythe(random):
    """A long, thin blade: a wide sweep of air with a ringing edge."""
    t = times(0.6)
    s, hit = after(t, 0.06)
    sing = ring(s, random, (2100, 3170, 4720), 9) * hit
    s, hit = after(t, IMPACT)
    cut = band(random.normal(size=len(t)), 900, 5200) * np.exp(-s * 38) * hit
    return 1.6 * swing(random, t, 600, 2600, 0.14, 0.10) + 0.10 * sing + 1.1 * cut, 0.75


def spear(random):
    """A short hiss of air and a dull stab."""
    t = times(0.36)
    s, hit = after(t, IMPACT)
    thud = np.sin(2 * np.pi * random.uniform(120, 145) * s * (1 + 0.5 * np.exp(-s * 70))) * np.exp(-s * 34)
    stab = band(random.normal(size=len(t)), 500, 3600) * np.exp(-s * 85)
    return 1.0 * swing(random, t, 900, 3000, 0.09, 0.035) + (1.1 * thud + 1.8 * stab) * hit, 0.75


def spear_throw(random):
    """An arm that whips forward and a shaft that hums away."""
    t = times(0.5)
    hum = np.sin(2 * np.pi * random.uniform(85, 100) * t + 1.5 * np.sin(2 * np.pi * 17 * t)) * curve(t, (0, 0), (0.05, 1), (0.4, 0), (0.5, 0))
    return 1.7 * swing(random, t, 450, 1900, 0.05, 0.05) + 0.7 * swing(random, t, 900, 3200, 0.16, 0.12) + 0.28 * hum, 0.75


def punch(random):
    """Cloth that snaps and a short, dry blow."""
    t = times(0.34)
    s, hit = after(t, IMPACT)
    thud = np.sin(2 * np.pi * random.uniform(98, 118) * s * (1 + 0.8 * np.exp(-s * 80))) * np.exp(-s * 30)
    smack = band(random.normal(size=len(t)), 300, 2200) * np.exp(-s * 70)
    return 0.6 * swing(random, t, 400, 1500, 0.08, 0.04) + (1.6 * thud + 1.9 * smack) * hit, 0.85


def slam(random):
    """Two heavy fists or branches that hit the ground: a boom without metal, then falling earth."""
    t = times(0.9)
    s, hit = after(t, IMPACT)
    boom = np.sin(2 * np.pi * random.uniform(42, 50) * s * (1 + 1.1 * np.exp(-s * 36))) * np.exp(-s * 8)
    crunch = band(random.normal(size=len(t)), 90, 900) * np.exp(-s * 22)
    sound = 0.6 * swing(random, t, 120, 500, width=0.08) + (1.8 * boom + 2.6 * crunch) * hit
    for at in random.uniform(0.16, 0.7, 30):
        c = times(0.025)
        add(sound, random.uniform(0.04, 0.2) * (1 - at) * band(random.normal(size=len(c)), 400, 2200) * np.exp(-c * 220), at)
    return sound, 0.95


def claw(random):
    """Two quick rakes, each a hiss that tears."""
    t = times(0.5)
    sound = np.zeros(len(t))
    for at, strength in ((IMPACT, 1.0), (IMPACT + 0.18, 0.8)):
        s, hit = after(t, at)
        tear = band(random.normal(size=len(t)), 900, 6000) * np.exp(-s * 32) * (0.6 + 0.4 * np.sign(np.sin(2 * np.pi * random.uniform(85, 110) * s)))
        thud = np.sin(2 * np.pi * random.uniform(135, 160) * s) * np.exp(-s * 45)
        sound += strength * (0.7 * swing(random, t, 900, 3200, at - 0.02, 0.035) + (1.3 * tear + 0.5 * thud) * hit)
    return sound, 0.75


def bite(random):
    """A short snarl and jaws that snap shut."""
    t = times(0.42)
    s, hit = after(t, IMPACT)
    pitch = curve(t, (0, random.uniform(68, 80)), (IMPACT, 105), (0.42, 60))
    throat = np.sign(np.sin(2 * np.pi * np.cumsum(pitch) / RATE)) + 0.8 * random.normal(size=len(t))
    snarl = (band(throat, 220, 620) + 0.6 * band(throat, 900, 1700)) * curve(t, (0, 0), (0.04, 1), (IMPACT, 0.9), (0.2, 0.25), (0.42, 0))
    clack = (np.sin(2 * np.pi * random.uniform(820, 980) * s) + 0.6 * np.sin(2 * np.pi * random.uniform(1900, 2300) * s)) * np.exp(-s * 110)
    snap = band(random.normal(size=len(t)), 500, 4500) * np.exp(-s * 90)
    thud = np.sin(2 * np.pi * 120 * s) * np.exp(-s * 40)
    return 0.8 * snarl + (0.8 * clack + 2.0 * snap + 0.7 * thud) * hit, 0.8


def daggers(random):
    """Two quick stabs with thin blades."""
    t = times(0.5)
    sound = np.zeros(len(t))
    for at, strength in ((IMPACT, 1.0), (IMPACT + 0.16, 0.85)):
        s, hit = after(t, at)
        cut = band(random.normal(size=len(t)), 1800, 7500) * np.exp(-s * 75)
        thud = np.sin(2 * np.pi * random.uniform(150, 180) * s) * np.exp(-s * 55)
        steel = ring(s, random, (3150, 4720, 6900), 26)
        sound += strength * (0.7 * swing(random, t, 1500, 5000, at - 0.02, 0.028) + (1.5 * cut + 0.8 * thud + 0.10 * steel) * hit)
    return sound, 0.75


def whirl(random):
    """Two long blades that sweep past in one spin."""
    t = times(0.75)
    sound = np.zeros(len(t))
    for at, strength in ((IMPACT, 1.0), (IMPACT + 0.13, 0.8)):
        s, hit = after(t, at)
        cut = band(random.normal(size=len(t)), 1200, 6000) * np.exp(-s * 50)
        thud = np.sin(2 * np.pi * random.uniform(125, 145) * s) * np.exp(-s * 40)
        steel = ring(s, random, (2100, 3380, 5150), 13)
        sound += strength * (1.0 * swing(random, t, 700, 2600, at - 0.02, 0.05) + (1.4 * cut + 0.9 * thud + 0.16 * steel) * hit)
    return sound, 0.8


def gore(random):
    """A heavy body that rams its horns in, then hooves that land."""
    t = times(0.75)
    s, hit = after(t, IMPACT)
    snort = band(random.normal(size=len(t)), 350, 1500) * curve(t, (0, 0), (0.03, 0.8), (0.1, 0.3), (0.16, 0), (0.75, 0))
    thud = np.sin(2 * np.pi * random.uniform(72, 84) * s * (1 + 0.9 * np.exp(-s * 55))) * np.exp(-s * 17)
    crack = band(random.normal(size=len(t)), 500, 3200) * np.exp(-s * 65)
    sound = 0.6 * snort + (1.8 * thud + 1.8 * crack) * hit
    for at in (0.36, 0.43):
        s, hit = after(t, at + random.uniform(-0.01, 0.01))
        hoof = np.sin(2 * np.pi * random.uniform(170, 210) * s) * np.exp(-s * 60) + 0.8 * band(random.normal(size=len(t)), 300, 1400) * np.exp(-s * 80)
        sound += 0.5 * hoof * hit
    return sound, 0.85


def grains(random, sound, start, end, count, low, high, decay, strength):
    """Scatters short knocks of one pitch each between two times, thinning out towards the end."""
    for at in start + (end - start) * random.uniform(0, 1, count) ** 1.6:
        c = times(min(0.12, 6 / decay))
        fade = 1 - 0.7 * (at - start) / (end - start)
        add(sound, strength * fade * random.uniform(0.3, 1.0) * np.sin(2 * np.pi * random.uniform(low, high) * c) * np.exp(-c * decay), at)


def hit_flesh(random):
    """A dull slap on a body."""
    t = times(0.28)
    thud = np.sin(2 * np.pi * random.uniform(105, 125) * t * (1 + 0.7 * np.exp(-t * 60))) * np.exp(-t * 30)
    slap = band(random.normal(size=len(t)), 250, 1600) * np.exp(-t * 55)
    return 1.4 * thud + 1.4 * slap, 0.5


def hit_armor(random):
    """A plate that takes a blow: a short clank over a thud."""
    t = times(0.45)
    clank = ring(t, random, (780, 1290, 2140, 3370), 19)
    thud = np.sin(2 * np.pi * random.uniform(120, 140) * t) * np.exp(-t * 32)
    tick = band(random.normal(size=len(t)), 1200, 6000) * np.exp(-t * 110)
    return 0.45 * clank + 1.1 * thud + 1.2 * tick, 0.5


def hit_bone(random):
    """Dry bones that knock and rattle once."""
    t = times(0.35)
    sound = 1.2 * band(random.normal(size=len(t)), 900, 4000) * np.exp(-t * 90)
    grains(random, sound, 0.0, 0.2, 7, 700, 1500, 70, 0.9)
    return sound, 0.5


def hit_stone(random):
    """A crack in stone and a few crumbs."""
    t = times(0.45)
    sound = 1.6 * band(random.normal(size=len(t)), 200, 2600) * np.exp(-t * 48) + 1.2 * np.sin(2 * np.pi * random.uniform(80, 95) * t) * np.exp(-t * 28)
    grains(random, sound, 0.04, 0.4, 12, 500, 1900, 120, 0.3)
    return sound, 0.55


def hit_wood(random):
    """A trunk that is struck, hollow and short."""
    t = times(0.35)
    knock = sum(np.sin(2 * np.pi * p * random.uniform(0.96, 1.04) * t) * np.exp(-t * d) for p, d in ((165, 24), (370, 40), (690, 65)))
    split = band(random.normal(size=len(t)), 500, 3000) * np.exp(-t * 70)
    return 1.0 * knock + 1.3 * split, 0.55


def hit_spirit(random):
    """A breath of cold air that wavers."""
    t = times(0.5)
    breath = band(random.normal(size=len(t)), 500, 2200) * curve(t, (0, 0), (0.03, 1), (0.2, 0.3), (0.5, 0))
    tone = sum(np.sin(2 * np.pi * p * (1 - 0.25 * t) * t + 2.5 * np.sin(2 * np.pi * 7 * t)) for p in (430, 512, 655))
    return 1.2 * breath + 0.35 * tone * curve(t, (0, 0), (0.04, 1), (0.5, 0)) ** 1.5, 0.4


def body_lands(random, t):
    """The ground under a heavy body, IMPACT after the start, and once more softly."""
    sound = np.zeros(len(t))
    for at, strength in ((IMPACT, 1.0), (IMPACT + 0.17, 0.3)):
        s, hit = after(t, at)
        boom = np.sin(2 * np.pi * random.uniform(58, 70) * s * (1 + 0.8 * np.exp(-s * 45))) * np.exp(-s * 17)
        dust = band(random.normal(size=len(t)), 120, 1100) * np.exp(-s * 26)
        sound += strength * (1.6 * boom + 1.6 * dust) * hit
    return sound


def fall_flesh(random):
    """A body that drops to the ground."""
    t = times(0.7)
    return body_lands(random, t) + 0.25 * swing(random, t, 200, 900, 0.07, 0.05), 0.75


def fall_armor(random):
    """A body in plate that crashes down, and pieces that settle."""
    t = times(1.0)
    sound = body_lands(random, t)
    for at in (IMPACT, IMPACT + 0.07, IMPACT + 0.17, IMPACT + 0.31):
        s, hit = after(t, at + random.uniform(-0.01, 0.01))
        pitch = random.uniform(0.8, 1.25)
        sound += 0.55 * np.exp(-(at - IMPACT) * 4) * ring(s, random, (690 * pitch, 1180 * pitch, 1930 * pitch, 3010 * pitch), 15) * hit
    return sound, 0.8


def fall_bone(random):
    """A skeleton that comes apart into a rattling heap."""
    t = times(1.0)
    sound = 0.4 * body_lands(random, t)
    grains(random, sound, 0.02, 0.85, 42, 550, 1700, 60, 0.8)
    return sound, 0.65


def fall_stone(random):
    """Boulders that tumble, with rubble after them."""
    t = times(1.25)
    sound = 0.15 * band(random.normal(size=len(t)), 100, 900) * curve(t, (0, 0), (0.1, 1), (1.0, 0.2), (1.25, 0))
    for at in (0.05, 0.2, 0.31, 0.46, 0.62):
        s, hit = after(t, at + random.uniform(-0.02, 0.02))
        block = np.sin(2 * np.pi * random.uniform(55, 95) * s * (1 + 0.6 * np.exp(-s * 50))) * np.exp(-s * 20) + 1.1 * band(random.normal(size=len(t)), 150, 1800) * np.exp(-s * 36)
        sound += random.uniform(0.7, 1.1) * block * hit
    grains(random, sound, 0.1, 1.15, 45, 400, 2000, 110, 0.3)
    return sound, 0.85


def fall_wood(random):
    """A tree that cracks and comes down."""
    t = times(1.1)
    sound = body_lands(random, t)
    grains(random, sound, 0.0, 0.14, 9, 350, 800, 90, 0.8)
    rustle = band(random.normal(size=len(t)), 2000, 7000) * (0.6 + 0.4 * np.sin(2 * np.pi * 23 * t))
    sound += 0.7 * rustle * curve(t, (0, 0.1), (IMPACT, 1), (0.5, 0.3), (1.1, 0))
    grains(random, sound, IMPACT, 0.7, 14, 500, 1300, 80, 0.4)
    return sound, 0.8


def fall_spirit(random):
    """A long sigh that rises and is gone."""
    t = times(1.1)
    fade = curve(t, (0, 0), (0.12, 1), (0.5, 0.6), (1.1, 0)) ** 1.4
    breath = band(random.normal(size=len(t)), 400, 1700) + 0.7 * band(random.normal(size=len(t)), 1700, 4500) * curve(t, (0, 0), (1.1, 1))
    pitch = curve(t, (0, 1.0), (1.1, 1.7))
    tone = sum(np.sin(2 * np.pi * np.cumsum(p * pitch * (1 + 0.012 * np.sin(2 * np.pi * 6 * t))) / RATE) for p in (310, 372, 466))
    return (1.0 * breath + 0.3 * tone) * fade, 0.55


def step(random, t, pitch, decay, low, high, crunch):
    """A foot on the ground: a short thump and the grit under it."""
    thump = np.sin(2 * np.pi * pitch * random.uniform(0.92, 1.08) * t * (1 + 0.6 * np.exp(-t * 70))) * np.exp(-t * decay)
    grit = band(random.normal(size=len(t)), low, high) * curve(t, (0, 0), (0.004, 1), (t[-1], 0)) * np.exp(-t * decay * 1.3)
    return 1.2 * thump + crunch * grit


def step_soft(random):
    """A boot of leather on earth."""
    return step(random, times(0.16), 115, 42, 300, 1900, 1.3), 0.26


def step_armor(random):
    """A boot of iron, with plates that clink."""
    t = times(0.22)
    clink = ring(t, random, (1870, 2760, 4130), 45)
    return step(random, t, 125, 40, 500, 3200, 1.3) + 0.22 * clink, 0.28


def step_bone(random):
    """A dry tap of bare bones."""
    t = times(0.18)
    sound = 0.8 * band(random.normal(size=len(t)), 1200, 4500) * np.exp(-t * 110)
    grains(random, sound, 0.0, 0.07, 3, 800, 1600, 100, 0.9)
    return sound, 0.24


def step_heavy(random):
    """Something huge that makes the ground shake."""
    return step(random, times(0.42), 56, 15, 90, 900, 1.8), 0.42


def step_wood(random):
    """Roots that tear loose and are set down again."""
    t = times(0.42)
    sound = step(random, t, 72, 20, 150, 1200, 1.5)
    grains(random, sound, 0.0, 0.3, 9, 260, 620, 75, 0.6)
    return sound, 0.36


def step_robe(random):
    """A soft foot under cloth that brushes over the ground."""
    t = times(0.26)
    cloth = band(random.normal(size=len(t)), 1800, 6000) * curve(t, (0, 0), (0.08, 1), (0.26, 0)) ** 1.5
    return 0.6 * step(random, t, 105, 50, 300, 1400, 0.8) + 0.8 * cloth, 0.2


def hooves(random):
    """The three beats of a gallop."""
    t = times(0.42)
    sound = np.zeros(len(t))
    for at, strength in ((0.0, 0.8), (0.09, 0.75), (0.2, 1.0)):
        s, hit = after(t, at + random.uniform(0, 0.012))
        clop = np.sin(2 * np.pi * random.uniform(175, 215) * s * (1 + 0.5 * np.exp(-s * 90))) * np.exp(-s * 48)
        knock = band(random.normal(size=len(t)), 700, 2600) * np.exp(-s * 95)
        sound += strength * (1.2 * clop + 1.3 * knock) * hit
    return sound, 0.34


def paws(random):
    """The soft beats of a beast that runs."""
    t = times(0.4)
    sound = np.zeros(len(t))
    for at, strength in ((0.0, 0.8), (0.07, 0.7), (0.2, 1.0), (0.26, 0.8)):
        s, hit = after(t, at + random.uniform(0, 0.012))
        pad = np.sin(2 * np.pi * random.uniform(95, 125) * s) * np.exp(-s * 45) + 1.1 * band(random.normal(size=len(t)), 250, 1500) * np.exp(-s * 60)
        sound += strength * pad * hit
    return sound, 0.28


def wing_flap(random):
    """One beat of large wings."""
    t = times(0.34)
    push = band(random.normal(size=len(t)), 130, 750) * np.exp(-(((t - 0.09) / 0.05) ** 2))
    feathers = band(random.normal(size=len(t)), 1200, 3800) * np.exp(-(((t - 0.12) / 0.06) ** 2)) * wobble(random, len(t), 60, 0.6)
    return 1.6 * push + 0.5 * feathers, 0.32


def glide(random):
    """Cold air around something that floats by."""
    t = times(1.0)
    swell = curve(t, (0, 0), (0.25, 1), (0.6, 0.7), (1.0, 0)) ** 1.3
    air = band(random.normal(size=len(t)), 260, 1100) * wobble(random, len(t), 9, 0.35)
    tone = sum(np.sin(2 * np.pi * p * t + 1.8 * np.sin(2 * np.pi * 3.5 * t)) for p in (212, 318))
    return (1.0 * air + 0.12 * tone) * swell, 0.22


def bow_draw(random):
    """Wood that creaks under tension: ever quicker little cracks."""
    t = times(0.42)
    sound = 0.05 * band(random.normal(size=len(t)), 300, 1800) * curve(t, (0, 0), (0.1, 1), (0.42, 0))
    at = 0.03
    while at < 0.36:
        c = times(0.03)
        pitch = random.uniform(380, 520) * (1 + at)
        add(sound, random.uniform(0.3, 0.8) * np.sin(2 * np.pi * pitch * c) * np.exp(-c * 190), at)
        at += random.uniform(0.012, 0.03)
    return sound, 0.22


def bow_shot(random):
    """The string snaps back and hums, and the arrow leaves with a hiss."""
    t = times(0.5)
    pitch = random.uniform(125, 150)
    hum = sum(np.sin(2 * np.pi * pitch * k * t * (1 - 0.05 * t)) * np.exp(-t * (11 + 7 * k)) / k for k in range(1, 7))
    snap = band(random.normal(size=len(t)), 700, 5000) * np.exp(-t * 95)
    hiss = band(random.normal(size=len(t)), 1800, 7000) * curve(t, (0, 0), (0.03, 1), (0.3, 0), (0.5, 0)) ** 2
    return 0.8 * hum + 1.6 * snap + 0.9 * hiss, 0.75


def crossbow_shot(random):
    """The latch clicks, the short steel bow slams forward and the bolt leaves with a hiss."""
    t = times(0.4)
    clack = band(random.normal(size=len(t)), 900, 5500) * np.exp(-t * 130)
    slam = np.sin(2 * np.pi * random.uniform(150, 175) * t * (1 + 0.5 * np.exp(-t * 70))) * np.exp(-t * 32)
    steel = ring(t, random, (640, 1530, 2470), 24)
    hiss = band(random.normal(size=len(t)), 2200, 8000) * curve(t, (0, 0), (0.025, 1), (0.22, 0), (0.4, 0)) ** 2
    return 2.0 * clack + 1.2 * slam + 0.3 * steel + 0.8 * hiss, 0.8


def tube_shot(random):
    """Powder that pops in a pipe, with a hollow echo and a fizzle."""
    t = times(0.55)
    pop = np.sin(2 * np.pi * random.uniform(105, 125) * t * (1 + 1.2 * np.exp(-t * 60))) * np.exp(-t * 20)
    blast = band(random.normal(size=len(t)), 200, 3500) * np.exp(-t * 38)
    pipe = np.sin(2 * np.pi * random.uniform(310, 350) * t) * np.exp(-t * 16)
    fizz = band(random.normal(size=len(t)), 3000, 8000) * curve(t, (0, 0), (0.06, 0.5), (0.5, 0), (0.55, 0))
    return 1.6 * pop + 2.0 * blast + 0.4 * pipe + 0.35 * fizz, 0.85


def magic_shot(random):
    """A shimmer that gathers for 0.3 s and then rushes away."""
    t = times(1.0)
    s, gone = after(t, 0.30)
    base = random.uniform(300, 340)
    gather = sum(np.sin(2 * np.pi * np.cumsum(base * k * curve(t, (0, 0.7), (0.3, 1.5), (1.0, 1.5))) / RATE + k) * (0.7 + 0.3 * np.sin(2 * np.pi * (9 + k) * t)) / k for k in (1, 1.5, 2, 3))
    gather *= curve(t, (0, 0), (0.27, 1), (0.36, 0.25), (0.6, 0), (1.0, 0)) ** 1.5
    fall = np.sin(2 * np.pi * np.cumsum(base * 2.4 * np.exp(-s * 3.2)) / RATE) * np.exp(-s * 8) * gone
    rush = band(random.normal(size=len(t)), 500, 4200) * np.exp(-s * 9) * (1 - np.exp(-s * 90)) * gone
    boom = np.sin(2 * np.pi * 85 * s) * np.exp(-s * 18) * gone
    return 0.45 * gather + 0.8 * fall + 1.6 * rush + 0.7 * boom, 0.7


def magic_hit(random):
    """A soft burst with sparks that ring out."""
    t = times(0.7)
    boom = np.sin(2 * np.pi * random.uniform(78, 92) * t * (1 + 0.9 * np.exp(-t * 45))) * np.exp(-t * 14)
    burst = band(random.normal(size=len(t)), 400, 3800) * np.exp(-t * 26)
    sound = 1.3 * boom + 1.7 * burst
    for at in random.uniform(0.02, 0.35, 9):
        c = times(0.2)
        add(sound, random.uniform(0.05, 0.16) * np.sin(2 * np.pi * random.uniform(1400, 3600) * c) * np.exp(-c * 30), at)
    return sound, 0.8


def staff(random):
    """A wooden staff or stock that swings and knocks hard."""
    t = times(0.4)
    s, hit = after(t, IMPACT)
    knock = sum(np.sin(2 * np.pi * p * random.uniform(0.96, 1.04) * s) * np.exp(-s * d) for p, d in ((235, 38), (520, 55), (980, 80)))
    smack = band(random.normal(size=len(t)), 400, 3000) * np.exp(-s * 85)
    thud = np.sin(2 * np.pi * 105 * s) * np.exp(-s * 34)
    return 0.8 * swing(random, t, 350, 1400) + (0.9 * knock + 1.4 * smack + 1.0 * thud) * hit, 0.85


def whip(random):
    """A long hiss that ends in a sharp crack."""
    t = times(0.5)
    s, hit = after(t, IMPACT)
    crack = band(random.normal(size=len(t)), 1500, 10000) * np.exp(-s * 120)
    snap = np.sin(2 * np.pi * 420 * s * np.exp(-s * 8)) * np.exp(-s * 60)
    tail = band(random.normal(size=len(t)), 800, 4000) * np.exp(-s * 18)
    return 0.9 * swing(random, t, 1200, 4500, IMPACT - 0.03, 0.05) + (3.0 * crack + 0.8 * snap + 0.25 * tail) * hit, 0.85


def arrow_hit(random):
    """A dull thud, with a short rattle of the shaft."""
    t = times(0.32)
    pitch = random.uniform(95, 125)
    thud = np.sin(2 * np.pi * pitch * t * (1 + 0.6 * np.exp(-t * 60))) * np.exp(-t * 26)
    knock = band(random.normal(size=len(t)), 250, 2400) * np.exp(-t * 75)
    rattle = np.sin(2 * np.pi * random.uniform(330, 420) * t) * np.exp(-t * 20) * (0.5 + 0.5 * np.sin(2 * np.pi * 38 * t))
    return 1.1 * thud + 1.7 * knock + 0.2 * rattle, 0.8


def fire_breath(random):
    """A deep roar of flames with crackles in it."""
    t = times(1.25)
    n = len(t)
    volume = curve(t, (0, 0), (0.07, 1), (0.55, 0.85), (1.25, 0)) ** 1.4
    rumble = band(random.normal(size=n), 45, 170) * wobble(random, n, 14, 0.35)
    flames = band(random.normal(size=n), 180, 900) * wobble(random, n, 24, 0.45)
    air = band(random.normal(size=n), 900, 4200) * wobble(random, n, 32, 0.5)
    sound = (3.2 * rumble + 1.6 * flames + 0.55 * air * curve(t, (0, 1), (0.6, 0.6), (1.25, 0.1))) * volume
    for at in random.uniform(0.1, 1.05, 34):
        c = times(0.012)
        add(sound, random.uniform(0.2, 0.9) * band(random.normal(size=len(c)), 1200, 6000) * np.exp(-c * 420), at)
    return sound, 0.9


def acid_breath(random):
    """Hissing spray with bubbles."""
    t = times(1.2)
    n = len(t)
    volume = curve(t, (0, 0), (0.05, 1), (0.5, 0.8), (1.2, 0)) ** 1.4
    hiss = band(random.normal(size=n), 2200, 8500) * wobble(random, n, 30, 0.35)
    spray = band(random.normal(size=n), 350, 1500) * wobble(random, n, 22, 0.6)
    sound = (0.7 * hiss + 1.1 * spray) * volume
    for at in random.uniform(0.05, 1.0, 40):
        b = times(random.uniform(0.03, 0.07))
        pitch = random.uniform(260, 800)
        rise = 2 * np.pi * pitch * (b + 6 * b * b)
        add(sound, random.uniform(0.15, 0.5) * np.sin(rise) * np.sin(np.pi * b / b[-1]), at)
    return sound, 0.8


def prismatic_breath(random):
    """Glassy tones that shimmer over a rush of air."""
    t = times(1.4)
    n = len(t)
    volume = curve(t, (0, 0), (0.08, 1), (0.55, 0.75), (1.4, 0)) ** 1.4
    tones = np.zeros(n)
    for note in (523.25, 659.26, 783.99, 987.77, 1318.5, 1975.5):
        shimmer = 0.6 + 0.4 * np.sin(2 * np.pi * random.uniform(5, 11) * t + random.uniform(0, 6))
        tones += np.sin(2 * np.pi * note * t * (1 + 0.03 * t) + random.uniform(0, 6)) * shimmer * (500 / note) ** 0.5
    rush = band(random.normal(size=n), 500, 5000) * wobble(random, n, 20, 0.4)
    rumble = band(random.normal(size=n), 60, 200)
    return (0.22 * tones + 0.8 * rush + 1.2 * rumble) * volume, 0.8


def save(name, sound, peak):
    sound = np.asarray(sound, float).copy()
    fade = int(0.004 * RATE)
    sound[-fade:] *= np.linspace(1, 0, fade)
    sound = np.tanh(1.3 * sound / np.percentile(np.abs(sound), 99.8))
    sound *= peak / np.max(np.abs(sound))
    with wave.open(str(FOLDER / f"{name}.wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes((sound * 32767).astype("<i2").tobytes())


SOUNDS = {
    "Axe": (axe, 3),
    "Hammer": (hammer, 3),
    "Scythe": (scythe, 2),
    "Spear": (spear, 3),
    "SpearThrow": (spear_throw, 2),
    "Punch": (punch, 3),
    "Slam": (slam, 3),
    "Claw": (claw, 3),
    "Bite": (bite, 3),
    "Daggers": (daggers, 3),
    "Whirl": (whirl, 3),
    "Gore": (gore, 3),
    "Staff": (staff, 3),
    "Whip": (whip, 3),
    "CrossbowShot": (crossbow_shot, 3),
    "TubeShot": (tube_shot, 3),
    "MagicShot": (magic_shot, 3),
    "MagicHit": (magic_hit, 3),
    "HitFlesh": (hit_flesh, 3),
    "HitArmor": (hit_armor, 3),
    "HitBone": (hit_bone, 3),
    "HitStone": (hit_stone, 3),
    "HitWood": (hit_wood, 3),
    "HitSpirit": (hit_spirit, 3),
    "FallFlesh": (fall_flesh, 3),
    "FallArmor": (fall_armor, 3),
    "FallBone": (fall_bone, 2),
    "FallStone": (fall_stone, 2),
    "FallWood": (fall_wood, 2),
    "FallSpirit": (fall_spirit, 2),
    "StepSoft": (step_soft, 4),
    "StepArmor": (step_armor, 4),
    "StepBone": (step_bone, 4),
    "StepHeavy": (step_heavy, 3),
    "StepWood": (step_wood, 3),
    "StepRobe": (step_robe, 3),
    "Hooves": (hooves, 3),
    "Paws": (paws, 3),
    "WingFlap": (wing_flap, 3),
    "Glide": (glide, 2),
    "BowDraw": (bow_draw, 2),
    "BowShot": (bow_shot, 3),
    "ArrowHit": (arrow_hit, 3),
    "FireBreath": (fire_breath, 2),
    "AcidBreath": (acid_breath, 2),
    "PrismaticBreath": (prismatic_breath, 2),
}

if __name__ == "__main__":
    FOLDER.mkdir(parents=True, exist_ok=True)
    for name, (make, count) in SOUNDS.items():
        for i in range(1, count + 1):
            random = np.random.default_rng([i, *name.encode()])  # The same files every time
            save(f"{name}_{i}", *make(random))
            print(f"{name}_{i}.wav")

"""Bake the Lunar Arena sound bank at 48 kHz with Python and NumPy."""
import numpy as np
from dsp import SR, TAU, time, env, noise, phase, blank, room, finish, save, add
from score import score, chime, bass, pad, drums
from machines import motor, boom, metal, mine, portal, ricochet, tread_demo


def loop_clip(x, start, duration, fade=.12):
    i, n, k = (round(v*SR) for v in (start, duration, fade))
    y = x[i:i+n].copy()
    blend = np.linspace(0, 1, k)[:, None]
    y[-k:] = (1-blend)*y[-k:] + blend*x[i-k:i]
    return y


def tone(name, pitch, low, high, decay, gain=.35):
    t = time(decay*6)
    y = blank(decay*6)
    add(y, 0, (noise(t, low, high)+np.sin(TAU*pitch*t)*gain)*env(t, .003, decay))
    save(name, finish(room(y, .33, .18), .125))


def vehicles(indices):
    for k in indices:
        x = motor(k)
        save('Idle'+str(k), loop_clip(x, .18, 1.0))
        save('Drive'+str(k), loop_clip(x, 6.32, .76))
        save('Start'+str(k), finish(x[SR:SR*2].copy(), .14, .28))
        # Keep the breech click independent from firing and aligned with cooldown.
        save('Fire'+str(k), finish(boom(k, True)[:int(.94*SR)].copy(), .19, .16))
        if k < 3:
            save('Blast'+str(k), boom(k))


def hardware():
    vehicles(range(3))
    save('Tracks', loop_clip(tread_demo(), 3.03, 1.15))
    save('Bounce', ricochet()[int(.045*SR):])
    save('Mine', mine()[int(.46*SR):])
    save('Portal', portal()[int(1.13*SR):])
    tone('Earth', 72, 45, 490, .11)
    tone('Fiber', 365, 650, 5400, .125, .1)
    tone('Crate', 221, 110, 1500, .095, .85)
    tone('Concrete', 94, 60, 810, .23)
    tone('Land', 74, 40, 390, .138, .8)
    tone('Fly', 939, 840, 2800, .21)
    a = blank(1.7)
    t = time(1.7)
    add(a, 0, noise(t, 70, 410)*(.42+.24*noise(t, 0, 17)))
    save('Mud', loop_clip(finish(a, .12), .25, 1.16))
    for name, f, length in [('Reload', 295, .26), ('Click', 701, .105), ('Hit', 162, .46)]:
        a = blank(length)
        add(a, 0, metal(length, f, length*.137))
        add(a, length*.36, metal(length, f*1.53, length*.11), .66)
        save(name, finish(a, .13, .025))
    a = blank(1)
    t = time(1)
    add(a, 0, np.sin(TAU*172*t+.43*np.sin(TAU*344*t))+.18*np.sin(TAU*350*t))
    save('Charge', a*.142)
    for name, notes in [('Pickup', [523, 784, 988]),('Signal',[523, 659]),('Warning',[1175,1175,1175])]:
        a = blank(.86)
        for i, f in enumerate(notes):
            u = time(.32)
            add(a, i*.145, np.sin(TAU*f*u)*env(u,.004,.061))
        save(name, finish(a,.09))


def soundtrack():
    for k, name in enumerate(('Tycho', 'Orbita', 'Prulom')):
        first = score(k)
        # Second movement adds a syncopated countermelody and a wider stereo field.
        second = first[:, ::-1].copy()*.83
        beat = 60/[80,112,128][k]
        roots = [[38,34,43,36,38],[33,36,29,32,33,38,33],[35,36,31,30,35,38,36,35]][k]
        for j, root in enumerate(roots):
            for i, interval in enumerate((19,24,31,26) if j%2 else (24,31,19,24)):
                at = beat*(8*j+.5+1.75*i)
                if at < 28:
                    chime(second, at, root+interval, .107, (-1)**i*.46, beat)
        save(name, np.concatenate([first,finish(second,.137,.73)]))
    for name, notes in [('Victory',[50,57,62,66,69]), ('Defeat',[50,53,48,45,38]), ('Draw',[48,55,60,55])]:
        a = blank(3.9)
        for i,n in enumerate(notes):
            chime(a, i*.29, n+12, .43, .21*(-1)**i, .45)
            bass(a, i*.29,n-12,.27 if i<len(notes)-1 else 1.47,.38,.32)
        pad(a,.62,notes[-3:],1.6,.18)
        save(name,finish(room(a,1.48,.3),.13,.7))
    a = blank(30)
    kick, _, hat = drums(.46875)
    for i in range(64):
        add(a,i*.46875,kick,.53 if i%4==0 else .32)
        add(a,(i+.5)*.46875,hat,.09,(-1)**i*.48)
    save('Finale',finish(a,.107,.18))


if __name__ == '__main__':
    import sys
    if '--expansion' in sys.argv:
        vehicles((3,4))
    else:
        hardware()
        soundtrack()

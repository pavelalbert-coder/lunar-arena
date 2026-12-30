"""Tracked vehicles, recoil and impact synthesis for Lunar Arena."""
import numpy as np
from dsp import SR, TAU, rng, phase, env, time, blank, noise, add, room, finish


def metal(d, f, decay, bite=.3):
    t = time(d)
    x = noise(t, 1250, 9600) * bite * np.exp(-t / .008)
    for i, ratio in enumerate((1, 1.48, 2.64, 3.17, 4.93, 7.24)):
        x += np.sin(TAU*f*ratio*t) * env(t, .00055, decay/(1 + .21*i)) / (1 + i*.76)
    return x


def tracks(a, speed, weight=1):
    # Independent sprockets chatter with different timing on either side.
    t = time(.18)
    for side in (-1, 1):
        bank = []
        for j in range(7):
            knock = metal(.18, rng.uniform(138, 243)/weight, .022, .8)
            bank.append(knock + noise(t, 430, 5500) * env(t, .002, .023) * .55)
        at = .14
        while at < len(a)/SR:
            v = speed[round(at*SR)]
            if v < .06:
                at += .05
                continue
            add(a, at, bank[rng.integers(7)], rng.uniform(.14, .34)*np.sqrt(v), side*.62)
            at += weight*rng.uniform(.91, 1.09)/(4 + 19*v)


def motor(k):
    t = time(10)
    a = blank(10)
    rpm = np.interp(t, [0, 1.3, 2.6, 3.75, 4.05, 5.85, 6.22, 7.1, 8.6, 10],
                    [.12, .12, .56, .86, .64, 1, .83, .91, .14, .12])
    v = np.interp(t, [0, 1.54, 4, 6.4, 7, 8.8, 10], [0, 0, .51, 1, .93, 0, 0])
    rpm += .007*noise(t, 0, 6)
    p = phase(([50, 37, 26, 66, 22][k] + rpm*[71, 61, 43, 92, 33][k]) * (1 + .004*np.sin(32*t)))
    engine = np.zeros_like(t)
    for i in range(1, 16):
        engine += np.sin(i*p + rng.random()*5) * (1 + .13*np.sin(p/4 + i)) / i**.82
    # Uneven firing pulses, intake turbulence, gearbox and turbine.
    engine *= .79 + .15*np.sin(p/2) + .21*np.cos(p/3)
    engine += .55*noise(t, 40, 195) + .16*noise(t, 220, 920)
    turbine = phase([385, 197, 96, 505, 73][k] + [670, 482, 274, 812, 208][k]*rpm)
    whine = .33*np.sin(turbine + .31*np.sin(p)) + .14*np.sin(turbine*1.014)
    whine += .12*np.sin(2*turbine) + .4*noise(t, 510, 2900)
    add(a, 0, np.tanh(engine*[.45, .8, 1.45, .38, 1.7][k])*(.45 + .62*rpm))
    add(a, 0, whine*[.52, .26, .07, .64, .045][k]*(.38 + rpm), pan=.14)
    for side in (-1, 1):
        add(a, 0, noise(t, 115, 610)*(.04 + .14*rpm), pan=side*.75)
    tracks(a, v, [.72, 1, 1.32, .59, 1.48][k])
    for at in (3.85, 6.03, 8.66):
        add(a, at, metal(.34, 114, .044), .32)
    u = time(.78)
    add(a, 8.41, noise(u, 1300, 6900)*env(u, .018, .15), .29, -.36)
    return finish(room(a, .46, .14), .138, .36)


def tread_demo():
    a = blank(6)
    t = time(6)
    v = np.interp(t, [0, 1, 3, 4.2, 5.5, 6], [0, .31, .76, .9, 0, 0])
    tracks(a, v)
    add(a, 0, noise(t, 50, 260)*v, .18)
    return finish(room(a, .52, .21), .115)


def boom(size, cannon=False):
    d = 3.2 if cannon else 4.6
    a = blank(d)
    t = time(d)
    mass = [.71, 1., 1.34, .52, 1.65][size] * (.72 if cannon else 1.)
    # Blast wave with a falling resonance, followed by turbulent gas and gravel.
    p = TAU*(46*t + 2.9*(1-np.exp(-66*t))) / mass**.49
    direct = np.sin(p)*env(t, .002, .136*mass)
    direct += noise(t, 45, 205)*env(t, .002, .29*mass) * .75
    direct += noise(t, 450, 9600)*env(t, .00018, .023*mass) * (1.5 if cannon else .78)
    direct += noise(t, 115, 1600)*env(t, .001, .115*mass) * .56
    add(a, .038, np.tanh(1.75*direct))
    for side in (-1, 1):
        add(a, 0, noise(t, 55, 460)*env(t, .13, .49*mass), .27, .78*side)
    for at, pan in [(.151, .69), (.284, -.77), (.48, .4)]:
        add(a, at*mass, direct, .21/(1+at*6), pan)
    if cannon:
        add(a, .17, metal(.52, 140/mass, .063), .44)
        u = time(.65)
        add(a, .38, noise(u, 970, 3300)*env(u, .04, .11), .16)
        for at, f, amp in [(1.13, 249, .19), (1.32, 470, .11), (1.68, 126, .37), (1.74, 287, .23)]:
            add(a, at*mass+.34, metal(.5, f, .04), amp, .18)
    else:
        for i in range(16 + size*10):
            at = .18 + rng.random()**1.65 * 2.22
            add(a, at, metal(.28, rng.uniform(215, 1360), .024), rng.uniform(.025,.17)/(1+at), rng.uniform(-.95,.95))
        if size == 2:
            for at, pan, g in [(.65, -.55, .51), (1.04, .68, .35), (1.26, .38, .23)]:
                add(a, at, direct, g, pan)
    return finish(room(a, 1.42, .25), .137 if cannon else .129, .35, .91)


def ricochet():
    a = blank(2.4)
    t = time(1.6)
    add(a, .055, metal(.7, 970, .099, 1.3), .61, -.6)
    p = phase(490+2290*np.exp(-4.8*t)+31*np.sin(t*56))
    add(a, .076, (.48*np.sin(p+1.6*np.sin(p*.51))+.22*noise(t, 970, 5200))*env(t, .013, .243),
        pan=np.tanh(5*t-.97))
    return finish(room(a, .91, .32), .085)


def mine():
    a = blank(3.7)
    t = time(.16)
    for at in [.09, .27, .405]:
        add(a, at, np.sin(TAU*1390*t)*env(t, .002, .025), .25)
    add(a, .49, boom(0), .78)
    add(a, .45, metal(.52, 280, .06, 1.2), .64)
    return finish(a, .132, .27, .9)


def portal():
    a = blank(4)
    t = time(3.55)
    for side in [-1, 1]:
        p = phase((91 + 6*side) * 2**(3.1*np.exp(-((t-1.42)/.51)**2)))
        warp = np.sin(p+2.6*np.sin(p*1.503))+.65*np.sin(.5*p)+.49*noise(t, 123, 1400)
        add(a, 0, warp*np.exp(-((t-1.42)/.7)**2), .41, side*.8*np.cos(6*t))
    add(a, 1.45, np.sin(TAU*52*t)*np.exp(-5*t))
    for i, f in enumerate([440, 659, 987, 1174]):
        add(a, 1.5+.09*i, metal(1.8, f, .34, 0), .35, .77-i*.5)
    return finish(room(a, 1.66, .52), .115)

"""Three original 30-second miniature scores. Notes are MIDI pitch numbers."""
import numpy as np
from dsp import SR, TAU, rng, phase, env, time, blank, noise, add, room, finish
from machines import metal


def hz(note):
    return 440 * 2**((note-69)/12)


def pad(a, at, notes, length, gain):
    t = time(length+1.6)
    swell = np.minimum(1, t/.65) * np.clip((length+1.6-t)/1.78, 0, 1)
    for i, note in enumerate(notes):
        for side in (-1, 1):
            p = TAU*hz(note)*(1+.0026*side)*t + .13*np.sin(3*t+i)
            tone = np.sin(p+.27*np.sin(2*p)) + .29*np.sin(p*2) + .13*np.cos(p*3)
            add(a, at, tone*swell*(.7+.23*np.sin(2.1*t+i)), gain, .73*side)


def chime(a, at, note, gain, pan, beat):
    t = time(1.86)
    p = TAU*hz(note)*t
    x = (np.sin(p+.76*np.exp(-6*t)*np.sin(2.006*p)) + .27*np.sin(2.003*p)
         + .17*np.sin(4.013*p)*np.exp(-7*t))*env(t, .0038, .36)
    for i, v in enumerate([1., .32, .14]):
        add(a, at+i*beat*.75, x, gain*v, pan if i%2 == 0 else -.78*pan)


def bass(a, at, note, length, edge, vol):
    t = time(length)
    p = TAU*hz(note)*t
    gate = np.minimum(1, np.minimum(t/.009, (length-t)/.045))
    x = np.sin(p) + .39*np.sin(p*2) + .17*np.sin(p*3)
    x += edge*np.exp(-10*t)*sum(np.sin(i*p)/i for i in range(4, 17))
    add(a, at, np.tanh(x*1.3)*gate, vol)


def drums(beat):
    t = time(.64)
    kick = np.sin(TAU*(49*t+2.6*(1-np.exp(-58*t))))*env(t, .001, .139)
    kick += noise(t, 900, 6000)*np.exp(-200*t)*.27
    snare = .47*noise(t, 610, 6400)*env(t, .0007, .079)
    snare += np.sin(TAU*(166*t+.59*(1-np.exp(-92*t))))*env(t, .0005, .057)
    hat = noise(t, 6200, 10500)*env(t, .0002, .024)
    return kick, snare, hat


def score(k):
    beat = 60/[80, 112, 128][k]
    bars = [10, 14, 16][k]
    a = blank(30)
    kick, snare, hat = drums(beat)
    rim = metal(.53, [523, 284, 372][k], .083, .46)
    chords = [
        [(38, 53, 57, 64), (34, 50, 57, 60), (43, 53, 58, 62),
         (36, 51, 55, 62), (38, 52, 57, 65)],
        [(33, 48, 52, 59), (36, 52, 55, 59), (29, 48, 52, 57),
         (32, 47, 51, 56), (33, 48, 52, 59), (38, 53, 57, 64), (33, 48, 52, 59)],
        [(35, 50, 54, 59), (36, 52, 55, 59), (31, 47, 54, 59), (30, 49, 52, 58),
         (35, 50, 54, 61), (38, 50, 57, 61), (36, 52, 55, 59), (35, 50, 54, 59)]
    ][k]
    for j, chord in enumerate(chords):
        pad(a, 8*j*beat, chord, beat*8, [.22, .134, .105][k])
    for bar in range(bars):
        start = bar*beat*4
        chord = chords[bar//2]
        root = chord[0]
        if bar == bars-1:
            bass(a, start, root, 3.28*beat, .4, .45)
            chime(a, start, root+36, .34, -.21, beat)
            add(a, start, kick, .7)
            break
        if k == 0:
            bass(a, start, root, 3.89*beat, .13, .29)
            for step, index in ([(0, 3), (3, 1), (6.5, 2)] if bar%2==0 else [(2, 2), (3, 1)]):
                chime(a, start+step*beat/2, chord[index]+12, .23, rng.uniform(-.68,.68), beat)
            if bar >= 2:
                for step in (0, 2.75):
                    add(a, start+step*beat, kick, .44)
                add(a, start+1.5*beat, rim, .15, -.4)
            continue
        hits = ([0, 3, 6, 8, 11, 14] if k==1 else [0, 2, 3, 5, 7, 8, 10, 12, 13, 15])
        for j, step in enumerate(hits):
            note = root + (12 if j in [2, 7] else 7 if j==4 and bar%2 else 0)
            bass(a, start+step*beat/4, note, beat*(.46 if k==1 else .246), k*.8, .52 if j%2==0 else .38)
        for step in ([0, 6, 11] if k==1 else [0, 4, 8, 12]):
            add(a, start+step*beat/4, kick, 1.13)
        for step in ([8] if k==1 else [4, 12]):
            add(a, start+beat*step/4+.008, snare, .56)
            add(a, start+beat*step/4+.029, rim, .19, -.3)
        if bar > 0:
            for j in range(8):
                add(a, start+beat*j/2+rng.uniform(.001,.012), hat, .072 if j%2 else .036, .43*(-1)**j)
        if bar in [3, 7, 11]:
            for j in range(4):
                add(a, start+beat*(3+j/4), rim, .12+.061*j, -.6+.4*j)
        if bar >= 2 and bar not in (7, 8):
            pattern = [(1.5, 1), (2.25, 3), (3.5, 2)] if bar%2 else [(0, 3), (.75, 2), (2.5, 1)]
            for step, index in pattern:
                chime(a, start+step*beat, chord[index]+12, .27, .47*(-1)**index, beat)
        if k==2 and bar >= 5:
            for j in (1, 4, 7, 11, 14):
                bass(a, start+beat*j/4, chord[1+j%3], beat*.22, 1.7, .141)
    for side in (-1, 1):
        t = time(30)
        add(a, 0, noise(t, 240, 1560)*(.51-.46*np.cos(t*TAU/(8*beat))), .019, side*.88)
    return finish(room(a, [2.4,1.35,.8][k], [.37,.22,.145][k]), .139, .83)

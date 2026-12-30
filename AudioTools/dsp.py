"""Small offline stereo synthesizer. Durations in seconds, pitch in Hz."""
from pathlib import Path
import wave
import numpy as np

SR = 48000
TAU = np.pi * 2
import os
out = Path(os.environ.get('ARENA_AUDIO_OUT', Path(__file__).resolve().parents[1] / 'LunarArena/Assets/Resources/Sound'))
out.mkdir(parents=True, exist_ok=True)
rng = np.random.default_rng(12871)


def time(d):
    return np.arange(round(d * SR)) / SR


def blank(d):
    return np.zeros((round(d * SR), 2))


def phase(hz):
    return TAU / SR * np.cumsum(hz)


def env(t, attack, decay):
    return (1 - np.exp(-t / attack)) * np.exp(-t / decay)


def noise(t, low, high):
    """Band-limited noise with soft edges and unit RMS."""
    w = rng.normal(size=len(t))
    f = np.fft.rfftfreq(len(t), 1 / SR)
    spec = np.fft.rfft(w) / np.sqrt(1 + (f / high)**6)
    if low:
        spec *= f*f / np.sqrt(low**4 + f**4)
    w = np.fft.irfft(spec, len(t))
    return w / (w.std() + 1e-8)


def add(track, at, x, gain=1., pan=0.):
    i = round(at * SR)
    n = min(len(x), len(track) - i)
    if n <= 0:
        return
    if x.ndim == 1:
        x = x[:, None]
    p = np.asarray(pan)
    if p.ndim:
        p = p[:n]
    track[i:i+n] += x[:n] * gain * np.sqrt(np.stack([1-p, 1+p], axis=-1))


def room(a, length, wet):
    """Diffuse stereo reflections. The direct signal stays centered."""
    t = time(length)
    n = 1 << (len(a) + len(t) - 1).bit_length()
    for ch in range(2):
        impulse = noise(t, 145, 4300) * env(t, .018, length / 5)
        impulse[t < .019] = 0
        impulse /= np.linalg.norm(impulse)
        for dt, gain in [(.031, .45), (.071, .31), (.108, -.23)]:
            impulse[int((dt + .004*ch) * SR)] += gain
        y = np.fft.irfft(np.fft.rfft(a[:, ch], n) * np.fft.rfft(impulse, n), n)
        a[:, ch] += wet * y[:len(a)]
    return a


def finish(a, rms, tail=.12, ceiling=.84):
    assert np.isfinite(a).all() and np.max(abs(a)) > 1e-6
    a -= a.mean(axis=0)
    for end, seconds in [(False, .005), (True, tail)]:
        n = round(SR*seconds)
        b = a[::-1] if end else a
        b[:n] *= (.5 - .5*np.cos(np.linspace(0, np.pi, n)))[:, None]
    a *= rms / np.sqrt(np.mean(a*a))
    return ceiling * np.tanh(a / ceiling)


def save(name, a):
    with wave.open(str(out / (name + '.wav')), 'wb') as w:
        w.setparams((2, 2, SR, 0, 'NONE', 'PCM'))
        w.writeframes(np.rint(a * 32767).astype('<i2').tobytes())
    print(name, round(len(a)/SR, 2), flush=True)
    return a

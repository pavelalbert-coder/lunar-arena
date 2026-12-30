import numpy as np, os, struct, zlib
np.random.seed(123)
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_export as assets
assets.prepare_output()
base = str(assets.RESOURCES) + os.sep
w, h = 2161, 1081
z, x = np.mgrid[0:h, 0:w].astype(np.float32) / 60


def noise(n):
    a = np.random.normal(0, 1, (n + 2, 2 * n + 2)).astype('f')
    u = x * n / 18
    v = z * n / 18
    i = u.astype('i')
    j = v.astype('i')
    u -= i
    v -= j
    u = u * u * (3 - 2 * u)
    v = v * v * (3 - 2 * v)
    return (a[j, i] * (1 - u) + a[j, i + 1] * u) * (1 - v) + (a[j + 1, i] * (1 - u) + a[j + 1, i + 1] * u) * v


height = noise(4) * .058 + noise(9) * .034 + noise(18) * .013 + noise(36) * .006
tone = noise(6) * 6 + noise(17) * 4 + noise(42) * 3
for r in np.geomspace(.82, .035, 245):
    i, j = np.random.randint(w), np.random.randint(h)
    s = int(97 * r) + 1
    p = np.s_[max(j - s, 0):j + s, max(i - s, 0):i + s]
    d = np.hypot(x[p] - i / 60, z[p] - j / 60) / r
    height[p] += min(r, .66) * .45 * (.067 * np.exp(-((d - 1) / .19)
                                                    ** 2) - .18 * np.maximum(0, 1 - d * d)**2)
    tone[p] -= 15 * np.maximum(0, 1 - d * d)
height[::6, ::6].astype('<f4').tofile(base + 'Elevation.bytes')
rough = height + noise(95) * .003 + noise(220) * .0019 + noise(485) * .001
dz, dx = np.gradient(rough * 60)
v = np.clip(112 + tone + np.random.normal(0, 6, x.shape) +
            np.clip((dx - dz) * 106, -48, 48), 45, 225)
rgb = np.stack([v * .88, v * .94, v * 1.04], axis=-1).astype('uint8')
def chunk(k, d): return struct.pack('>I', len(d)) + k + d + struct.pack('>I', zlib.crc32(k + d))


with open(base + 'Regolith.png', 'wb') as f:
    f.write(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>2I5B', w, h, 8, 2, 0, 0, 0)) + chunk(b'IDAT',
            zlib.compress(b''.join(b'\0' + row.tobytes() for row in rgb[::-1]))) + chunk(b'IEND', b''))

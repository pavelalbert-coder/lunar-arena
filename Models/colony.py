import bpy as b, os, json, math, random
from math import pi
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_export as assets
assets.prepare_output()
root = str(assets.MODEL_ROOT)
b.ops.wm.read_factory_settings(use_empty=True)
random.seed(78)
colors = '202532 535F6C 99A5A9 FFA91D C58015 FFD558 752A12 ED651E CFD0CC FF632C 4A4D52 172433 00D4FF 283B50'.split()
mats = []
for col in colors:
    m = b.data.materials.new(col)
    m.diffuse_color = tuple((int(col[k:k + 2], 16) / 255)**2.2 for k in (0, 2, 4)) + (1,)
    mats.append(m)


def box(x, y, z, w, d, h, c, a=0, bev=.04, n=0):
    if n:
        b.ops.mesh.primitive_cylinder_add(vertices=n, radius=.5, depth=1)
    else:
        b.ops.mesh.primitive_cube_add(size=1)
    o = b.context.object
    o.scale = (w, d, h)
    b.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_euler.z = a
    o.location = (x, y, z)
    o.data.materials.append(mats[c])
    if bev:
        mod = o.modifiers.new('Edges', 'BEVEL')
        mod.width = min(bev, min(w, d, h) * .22)
        mod.segments = 2
    pieces.append((o, c))


def beam(x, y, u, v, z, w, c):
    box((x + u) / 2, (y + v) / 2, z, math.hypot(u - x, v - y) + .025,
        w, .025, c, math.atan2(v - y, u - x), 0)


for k, hp in [(1, 0), (2, 0), (3, 1), (3, 0), (4, 2), (4, 1), (4, 0), (5, 3), (5, 2), (5, 1), (5, 0)]:
    pieces = []
    if k == 1:
        # Edge vertices are rounded only at exposed shores at runtime.
        box(0, 0, .005, 2, 2, .02, 11, bev=0)
        for j in range(11):
            y = (j - 5) * .167
            x = random.uniform(-.6, .15)
            beam(x, y, x + random.uniform(.26, .65), y + .08, .02, .025, 12 if j % 3 == 0 else 13)
    elif k == 2:
        box(0, 0, .43, 1.995, 1.995, 1.05, 0, bev=.1)
        box(0, 0, .968, 1.67, 1.5, .09, 10)
        for a in (-1, 1):
            box(a * .92, 0, 1, .115, 1.73, .14, 1)
            box(a * .92, 0, 1.084, .055, .22, .025, 3)
            box(0, a * .845, 1, 1.74, .22, .15, 1)
            box(0, a * .845, 1.09, 1.42, .155, .05, 0)
            box(0, a * .845, 1.12, 1.29, .073, .03, 12)
            for b1 in (-1, 1):
                box(a * .826, b1 * .837, 1.066, .385, .385, .21, 2, pi / 8, n=8)
                box(a * .826, b1 * .837, 1.18, .16, .16, .035, 0, n=8)
                box(a * .826, b1 * .837, 1.206, .076, .076, .025, 1, n=6)
            for y in (.22, -.31):
                box(a * .333, y, 1.063, .842, .293, .123, 1, a * .54, .044)
                beam(a * .038, y - .02, a * .658, y + .35, 1.13, .031, 2)
    elif not hp:
        for j in range(26):
            x = random.uniform(-.76, .76)
            y = random.uniform(-.76, .76)
            box(x, y, .035, random.uniform(.11, .42), .095 if k != 5 else .21, random.uniform(.055, .125),
                0 if j % 4 == 0 else {3: 5, 4: 7, 5: 8}[k], random.random() * pi, .015)
    elif k == 3:
        box(0, 0, .36, 1.76, 1.76, .86, 4, bev=.185)
        for a in (-1, 1):
            for t in (-1, 1):
                for j in range(32):
                    x = a * (.22 + .48 * random.random())
                    y = t * (.16 + .56 * random.random())
                    box(x, y, .784, .27, .12, .08, 5 if j % 3 == 0 else 4, random.random() * pi, 0)
                    pieces[-1][0].rotation_euler.x = random.uniform(-.69, .69)
                box(.77 * a, .77 * t, .8, .299, .299, .19, 1, pi / 8, n=8)
                box(.77 * a, .77 * t, .903, .102, .102, .034, 0, n=6)
            box(.46 * a, 0, .45, .17, 1.81, .94, 0)
        box(0, 0, .46, 1.8, .18, .96, 0)
        box(0, 0, .97, .45, .32, .11, 2)
        box(0, 0, 1.042, .32, .21, .048, 0)
    elif k == 4:
        box(0, 0, .38, 1.84, 1.84, .85, 0, bev=.16)
        for a in (-1, 1):
            box(a * .81, 0, .8, .14, 1.5, .19, 7)
            box(0, a * .82, .8, 1.5, .15, .19, 6)
            for t in (-1, 1):
                box(a * .78, t * .78, .87, .394, .394, .32, 1, pi / 8, n=8)
                box(a * .78, t * .78, 1.046, .159, .159, .045, 0, n=8)
                box(a * .78, t * .78, 1.076, .066, .066, .035, 2, n=6)
        if hp == 1:
            for j in range(5):
                box(-.49 + j * .23, 0, .82, .078, 1.1, .11, 1)
            for j in range(3):
                beam(-.4, .1 * j, .38, .1 * j - .24, .9, .03, 3 if j == 1 else 6)
        for a in (-1, 1):
            y = a * (.365 if hp == 2 else .558)
            ang = 0 if hp == 2 else .26 * a
            box(0, y, .93, 1.384, .664 if hp == 2 else .38, .24, 7, ang, .08)
            for j in range(3):
                beam(.055 + j * .144, y - .127, .2 + j * .144, y + .054, 1.063, .062, 8)
        box(0, -.823, .925, .48, .21, .11, 0)
        box(0, -.823, .998, .28, .081, .042, 3)
    else:
        box(0, 0, .245, 1.86, 1.86, .68, 10, bev=.17)
        if hp == 1:
            for j in range(3):
                for m in range(3):
                    x = .18 + .239 * j
                    y = .16 + .233 * m + .09 * (j % 2)
                    for n in range(6):
                        u = n * pi / 3
                        v = u + pi / 3
                        beam(x + .14 * math.cos(u), y + .14 * math.sin(u), x + .14 *
                             math.cos(v), y + .14 * math.sin(v), .68, .037, 1)
            for j in range(2):
                beam(.17, .14 + j * .23, .956, .31 + j * .36, .78, .062, 6)
        for a in (-1, 1):
            for t in (-1, 1):
                if hp == 1 and a == 1 and t == 1:
                    continue
                box(a * .466, t * .466, .74, .935, .935, .445, 8, .045 * a if hp == 1 else 0, .048)
                box(a * .714, t * .746, .99, .204, .322, .081, 1)
                box(a * .714, t * .746, 1.04, .102, .102, .036, 0, n=8)
        for offset in (-.26, .158):
            beam(-.4 + offset, -.901, offset, 0, .977, .116, 9)
            if hp != 1:
                beam(offset, 0, .398 + offset, .9, .977, .116, 9)
        box(0, 0, .995, 1.084, .338, .065, 10)
        box(0, 0, 1.042, .87, .165, .047, 1)
        if hp < 3:
            for a in (-1, 1):
                for x, y, u, v in [(-.72, .92, -.31, .53), (-.31, .53, -.42, .34), (-.42, .34, 0, 0), (-.31, .53, .27, .68), (.27, .68, .85, .39)]:
                    if hp == 1 and a * y > 0 and a * u > 0:
                        continue
                    beam(a * x, a * y, a * u, a * v, 1.072, .048, 0)
    b.context.view_layer.update()
    graph = b.context.evaluated_depsgraph_get()
    groups = {}
    for obj, c in pieces:
        data = groups.setdefault(c, dict(group=0, mat=c, v=[], t=[]))
        ob = obj.evaluated_get(graph)
        mesh = ob.data
        mesh.calc_loop_triangles()
        off = len(data['v']) // 3
        for v in mesh.vertices:
            x, y, z = ob.matrix_world @ v.co
            data['v'].extend(round(q, 5) for q in (x, z, y))
        for tri in mesh.loop_triangles:
            data['t'].extend(off + l for l in reversed(tri.vertices))
        obj.location.x += (k - 3) * 2.6
        obj.location.y -= hp * 2.7
    assets.export_json('Module%d_%d.json' % (k, hp), groups)
b.ops.wm.save_as_mainfile(filepath=os.path.join(root, 'Colony.blend'))

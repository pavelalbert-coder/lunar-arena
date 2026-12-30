import bpy as b, os, json
from math import sin, cos, pi
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_export as assets
assets.prepare_output()
root = str(assets.MODEL_ROOT)
b.ops.wm.read_factory_settings(use_empty=True)
mats = []
for col in '14151E 434959 98A0AF A4161A FF1309 FFE1BC B34AFF EED3FF 421685'.split():
    m = b.data.materials.new(col)
    m.diffuse_color = tuple((int(col[k:k + 2], 16) / 255)**2.2 for k in (0, 2, 4)) + (1,)
    mats.append(m)


def finish(o, c, bev):
    o.data.materials.append(mats[c])
    if bev:
        mod = o.modifiers.new('Edge', 'BEVEL')
        mod.width = bev
        mod.segments = 2
    pieces.append((o, c))


def box(x, y, z, w, d, h, c, a=0):
    b.ops.mesh.primitive_cube_add(size=1, location=(x, y, z))
    o = b.context.object
    o.scale = (w, d, h)
    b.ops.object.transform_apply(location=False, rotation=False, scale=True)
    o.rotation_euler.z = a
    finish(o, c, min(w, d, h) * .18)


def disc(x, y, z, r, h, c, n=48):
    b.ops.mesh.primitive_cylinder_add(vertices=n, radius=r, depth=h, location=(x, y, z))
    finish(b.context.object, c, min(r, h) * .12)


def arc(r, R, z, h, a, d, c, n=8):
    v = []
    faces = []
    for i in range(n + 1):
        u = a + d * i / n
        for s, t in [(r, z), (R, z), (R, z + h), (r, z + h)]:
            v.append((s * cos(u), s * sin(u), t))
        if i:
            k = i * 4
            for j in range(4):
                faces.append((k - 4 + j, k - 4 + (j + 1) % 4, k + (j + 1) % 4, k + j))
    faces.extend([(0, 3, 2, 1), (4 * n, 4 * n + 1, 4 * n + 2, 4 * n + 3)])
    # ring cross section runs radially outward first
    mesh = b.data.meshes.new('Segment')
    mesh.from_pydata(v, [], faces)
    mesh.update()
    ob = b.data.objects.new('Segment', mesh)
    b.context.collection.objects.link(ob)
    finish(ob, c, min(R - r, h) * .12)


for name in ['Mine', 'Portal']:
    pieces = []
    if name == 'Mine':
        # Armoured shell with six recessed emitters and six radial clamps.
        disc(0, 0, .075, .46, .15, 0, 60)
        disc(0, 0, .158, .434, .059, 3, 60)
        disc(0, 0, .204, .355, .072, 0, 60)
        disc(0, 0, .249, .223, .053, 2, 12)
        disc(0, 0, .277, .197, .038, 0, 12)
        disc(0, 0, .304, .151, .031, 4)
        disc(0, 0, .324, .084, .019, 5, 12)
        for j in range(6):
            a = pi * j / 3
            arc(.236, .326, .236, .043, a + .092, .864, 4, 10)
            arc(.353, .459, .171, .067, a + .115, .817, 1, 10)
            arc(.414, .452, .239, .018, a + .19, .666, 3, 9)
            box(.418 * cos(a), .418 * sin(a), .134, .233, .119, .237, 0, a)
            box(.449 * cos(a), .449 * sin(a), .255, .16, .095, .041, 2, a)
            disc(.446 * cos(a), .446 * sin(a), .282, .032, .02, 0, 6)
            box(.312 * cos(a), .312 * sin(a), .267, .119, .055, .036, 1, a)
            for k in range(3):
                u = a + .31 + k * .21
                box(.38 * cos(u), .38 * sin(u), .245, .054, .032, .022, 0, u + .21)
    else:
        disc(0, 0, .023, 1.29, .087, 0, 96)
        disc(0, 0, .083, .977, .06, 8, 96)
        arc(.961, 1.005, .121, .037, 0, 2 * pi, 6, 96)
        for j in range(16):
            a = j * pi / 8
            arc(1.015, 1.29, .071, .091, a - .182, .364, 1)
            arc(1.235, 1.274, .164, .015, a - .16, .32, 6 if j % 4 else 2)
            if j % 4:
                disc(1.118 * cos(a), 1.118 * sin(a), .175, .041, .028, 0, 8)
                disc(1.118 * cos(a), 1.118 * sin(a), .194, .017, .021, 2, 6)
            else:
                for s in (-1, 1):
                    for r in [1.068, 1.169]:
                        box(r * cos(a) - s * .074 * sin(a), r * sin(a) + s * .074 *
                            cos(a), .18, .167, .041, .031, 7, a + s * 1.04)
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
        if name == 'Mine':
            obj.location.x -= 2
    assets.export_json(name + '.json', groups)
b.context.preferences.filepaths.save_version = 0
b.ops.wm.save_as_mainfile(filepath=os.path.join(root, 'Anomalies.blend'))

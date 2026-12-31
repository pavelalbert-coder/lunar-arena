import bpy as b, os
from math import sin, cos, pi
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_export as assets
assets.prepare_output()
root = str(assets.MODEL_ROOT)
b.ops.wm.read_factory_settings(use_empty=True)
mats = []
for col in '090F18 495769 889BB3 008444 1CE52B 0069AD 095BFF BB4303 FF4207'.split():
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


def plate(points, z, height, color, bevel=.012):
    # Counterclockwise outline in the top plane.
    count = len(points)
    verts = [(x, y, level) for level in (z, z + height) for x, y in points]
    faces = [tuple(reversed(range(count))), tuple(range(count, 2 * count))]
    for j in range(count):
        k = (j + 1) % count
        faces.append((j, k, k + count, j + count))
    mesh = b.data.meshes.new('Plate')
    mesh.from_pydata(verts, [], faces)
    obj = b.data.objects.new('Plate', mesh)
    b.context.collection.objects.link(obj)
    finish(obj, color, bevel)


def arc(inner, outer, start, end, z, height, color):
    steps = max(4, round((end - start) * 12))
    angles = [start + (end - start) * j / steps for j in range(steps + 1)]
    plate([(outer * cos(a), outer * sin(a)) for a in angles] +
          [(inner * cos(a), inner * sin(a)) for a in reversed(angles)], z, height, color)


for i, name in enumerate(['MedPod', 'JetPod', 'AmmoPod']):
    pieces = []
    body = 3 + i * 2
    light = body + 1
    # Recessed face, four steel guards and four inset status lights.
    disc(0, 0, .14, .94, .28, 0, 64)
    disc(0, 0, .28, .96, .09, body, 64)
    disc(0, 0, .36, 1, .12, 0, 64)
    disc(0, 0, .435, .73, .055, 1, 64)
    disc(0, 0, .48, .675, .06, 0, 64)
    for j in range(4):
        angle = j * pi / 2
        arc(.745, .967, angle + .26, angle + pi/2 - .26, .41, .15, 2)
        arc(.77, .94, angle - .215, angle + .215, .42, .075, body)
        arc(.798, .91, angle - .185, angle + .185, .495, .045, light)

    if i == 0:
        box(0, 0, .55, 1.04, .31, .07, light)
        for side in (-1, 1):
            box(0, side * .33, .55, .31, .38, .07, light)
    elif i == 1:
        for y in (-.20, .16):
            plate([(-.43, y - .23), (0, y + .025), (.43, y - .23),
                   (.43, y + .005), (0, y + .26), (-.43, y + .005)], .51, .075, light)
    else:
        # Clockwise reload arrow around a single cartridge.
        arc(.46, .565, .12, 1.52 * pi, .51, .065, light)
        plate([(.30, .13), (.50, -.15), (.635, .13)], .51, .065, light)
        plate([(-.18, -.17), (.095, -.17), (.095, .12), (.04, .24),
               (-.042, .34), (-.125, .24), (-.18, .12)], .51, .075, light)
        box(-.042, -.28, .55, .33, .09, .07, light)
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
        obj.location.x += (i - 1) * 2.1
    assets.export_json(name + '.json', groups)
b.ops.wm.save_as_mainfile(filepath=os.path.join(root, 'Supplies.blend'))

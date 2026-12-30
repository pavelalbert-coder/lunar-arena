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
for col in '101623 495769 BCCDDD 00A55D 37FF8A 0081CC 2FD5FF DC5606 FFAC19 FFF8DE'.split():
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


def roundpart(x, y, z, r, h, c, tip=None):
    b.ops.mesh.primitive_cone_add(vertices=24, radius1=r, radius2=r if tip is None else tip,
                                  depth=h, location=(x, y, z), rotation=(-pi / 2, 0, 0))
    finish(b.context.object, c, .012)


for i, name in enumerate(['MedPod', 'JetPod', 'AmmoPod']):
    pieces = []
    body = 3 + i * 2
    light = body + 1
    if i == 0:
        for z, r, h, c in [(.15, .77, .3, 0), (.32, .79, .18, 3), (.46, .72, .16, 2), (.56, .59, .08, 0)]:
            disc(0, 0, z, r, h, c, 8)
        for s in (-1, 1):
            box(.73 * s, 0, .33, .16, .59, .56, 1)
            box(.73 * s, 0, .62, .08, .35, .04, 4)
            for t in (-1, 1):
                disc(.45 * s, .45 * t, .545, .055, .05, 1, 6)
        box(0, 0, .63, 1.02, .31, .06, 4)
        box(0, 0, .63, .31, 1.02, .06, 4)
    elif i == 1:
        box(0, 0, .24, 1.17, 1.26, .45, 0)
        for s in (-1, 1):
            x = s * .56
            roundpart(x, .06, .36, .225, 1.2, 5)
            roundpart(x, .57, .36, .23, .27, 2, .095)
            for y in [-.47, .34]:
                roundpart(x, y, .36, .25, .13, 1)
            roundpart(x, -.64, .36, .22, .21, 0, .16)
            roundpart(x, -.74, .36, .225, .08, 6)
            box(x, 0, .59, .089, .59, .045, 6)
            for y in [-.24, .23]:
                box(.213 * s, y, .55, .615, .172, .12, 6, -s * .55)
    else:
        box(0, 0, .21, 1.56, 1.43, .42, 7)
        box(0, 0, .42, 1.38, 1.32, .14, 0)
        for s in (-1, 1):
            box(s * .73, 0, .4, .15, 1.57, .44, 1)
            for y in [-.55, .55]:
                box(s * .73, y, .64, .14, .28, .05, 8)
        for x in [-.417, 0, .417]:
            roundpart(x, -.11, .58, .164, .77, 8)
            roundpart(x, .308, .58, .151, .09, 7)
            roundpart(x, .492, .58, .15, .29, 9, .025)
            roundpart(x, -.57, .58, .185, .12, 2)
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

import bpy as b, math, os, json
from mathutils import Vector
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_export as assets
import expansion
assets.prepare_output()
root = str(assets.MODEL_ROOT)
b.ops.wm.read_factory_settings(use_empty=True)
mats = []
for name, rgb in zip(['Armor', 'Carbon', 'Titanium', 'Ice', 'LED', 'Brass'], [(.02, .21, .9), (.025, .034, .05), (.19, .24, .31), (.88, .9, .95), (.1, .85, 1), (.98, .4, .06)]):
    m = b.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    mats.append(m)
extended = '--expansion' in sys.argv
roster = ['Swift', 'Titan'] if extended else ['Kestrel', 'Orion', 'Bastion']
for i, name in enumerate(roster):
    b.context.scene.frame_set(1)

    def empty(n, parent=None):
        obj = b.data.objects.new(n, None)
        b.context.collection.objects.link(obj)
        obj.parent = parent
        return obj
    hull = empty(name)
    turret = empty('Turret', hull)
    gun = empty('Barrel', turret)
    parts = []
    parents = [hull, turret, gun]

    def part(x, y, z, w, d, h, c=0, n=0, p=hull, a=0):
        if n:
            b.ops.mesh.primitive_cylinder_add(vertices=n, radius=.5, depth=1)
        else:
            b.ops.mesh.primitive_cube_add(size=1)
        o = b.context.object
        o.scale = (w, d, h)
        b.ops.object.transform_apply(location=False, rotation=False, scale=True)
        o.location = (x, y, z)
        o.rotation_euler.z = a
        o.parent = p
        o.data.materials.append(mats[c])
        mod = o.modifiers.new('Chamfer', 'BEVEL')
        mod.width = min(.045, min(w, h, d) * .21)
        mod.segments = 2
        parts.append((o, parents.index(p), c))
    if name == 'Swift':
        parents.extend((empty('Wheel', hull), empty('Fork', hull)))
        expansion.swift(part, turret, gun, *parents[3:])
    elif name == 'Titan':
        expansion.titan(part, turret, gun)
    else:
        width = [1.29, 1.4, 1.46][i]
        part(0, 0, .24, width, .99, .32, 1)
        part(0, -.02, .405, width - .13, 1.24, .29, 0, 8 if i != 2 else 0)
        for s in [-1, 1]:
            x = s * width * .44
            part(x, 0, .22, .33, 1.37, .4, 1)
            for j in range(13):
                part(x, (j - 6) * .105, .427, .32, .068, .04, 2)
            part(x, -.06, .48, .29, [.74, 1.05, 1.17][i], .11)
            part(x, .23, .54, .28, .098, .025, 3)
            part(x, .43, .558, .2, .08, .05, 4)
            part(x, -.365, .54, .2, .055, .04, 5)
            for j in range(4):
                part(x, -.24 + .064 * j, .539, .18, .034, .02, 1)
            part(.31 * s, -.53, .56, .14, .12, .04, 2, 8)
        part(0, 0, .563, .98, .98, .13, 1, 16, turret)
        part(0, 0, .73, [.85, .99, 1.02][i], [1, .98, .88][i], .335,
             0, [6, 24, 8][i], turret, math.pi / 8 if i == 2 else 0)
        for s in [-1, 1]:
            part(s * .245, .01, .9, .065, .63, .02, 3, 0, turret)
            if i == 2:
                part(s * .48, 0, .74, .15, .65, .25, 2, 0, turret)
        part(0, -.105, .92, .41, .41, .07, 1, 12, turret)
        part(0, -.105, .965, .335, .335, .06, 0, 12, turret)
        part(0, .255, .92, .27, .11, .08, 1, 0, turret)
        part(0, .28, .965, .195, .037, .025, 4, 0, turret)
        part(0, .437, .73, .39, .245, .255, 2, 0, turret)
        bore = [.146, .19, .23][i]
        part(0, .65, .74, bore, .5, bore, 2, 0, gun)
        part(0, .835, .74, bore + .063, .18, bore + .055, 1, 0, gun)
        part(0, .78, .74, bore + .073, .045, bore + .066, 3, 0, gun)
        part(0, .922, .74, bore * .66, .02, bore * .66, 1, 0, gun)
    b.context.view_layer.update()
    graph = b.context.evaluated_depsgraph_get()
    groups = {}
    for obj, g, m in parts:
        data = groups.setdefault((g, m), dict(group=g, mat=m, v=[], t=[]))
        ob = obj.evaluated_get(graph)
        mesh = ob.data
        mesh.calc_loop_triangles()
        off = len(data['v']) // 3
        for v in mesh.vertices:
            x, y, z = ob.matrix_world @ v.co
            data['v'].extend(round(q, 5) for q in (x, z, y))
        for tri in mesh.loop_triangles:
            data['t'].extend(off + k for k in reversed(tri.vertices))
    for obj, dist in [(gun, .215), (turret, .065), (hull, .048)]:
        for f, k in [(1, 0), (2, 1), (4, .78), (9, .18), (12, 0)]:
            obj.location.y = -k * dist
            obj.keyframe_insert(data_path='location', frame=f)
    scene = b.context.scene
    scene.frame_end = 12
    keys = []
    for f in range(1, 13):
        scene.frame_set(f)
        keys.extend(round(ob.location.y, 5) for ob in (hull, turret, gun))
    scene.frame_set(1)
    assets.export_json(name + '.json', groups, keys=keys)
    hull.location.x = (i - 1) * 2.5
b.ops.wm.save_as_mainfile(filepath=os.path.join(root, 'Expansion.blend' if extended else 'Lunar.blend'))

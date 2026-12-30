import bpy as b, os, json, random, sys
from math import *
from mathutils import Vector, noise
from pathlib import Path
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
import asset_export as assets
assets.prepare_output()
res = assets.RESOURCES
out = assets.WORK
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
sc = b.context.scene
r = sc.render
r.engine = 'CYCLES'
sc.cycles.samples = 3
sc.cycles.max_bounces = 1
sc.cycles.use_denoising = True
r.resolution_x = 1152
r.resolution_y = 648
r.resolution_percentage = 100
r.fps = 24
sc.view_settings.look = 'AgX - Medium High Contrast'
random.seed(43)
U = random.uniform


def mat(name, c, light=0, metal=0):
    m = b.data.materials.new(name)
    m.use_nodes = True
    m.diffuse_color = (*c, 1)
    p = m.node_tree.nodes.get('Principled BSDF').inputs
    p['Base Color'].default_value = (*c, 1)
    p['Metallic'].default_value = metal
    p['Roughness'].default_value = .48
    if light:
        p['Emission Color'].default_value = (*c, 1)
        p['Emission Strength'].default_value = light
    return m


def mesh(name, v, t, m, parent=None):
    data = b.data.meshes.new(name)
    data.from_pydata(v, [], t)
    data.update()
    o = b.data.objects.new(name, data)
    sc.collection.objects.link(o)
    o.parent = parent
    data.materials.append(m)
    return o


def empty(n, parent=None):
    o = b.data.objects.new(n, None)
    sc.collection.objects.link(o)
    o.parent = parent
    return o


cache = {}


def solid(pos, size, m, parent=None, ball=0):
    if (ball, m) in cache:
        o = b.data.objects.new(m.name, cache[ball, m])
        sc.collection.objects.link(o)
        o.parent = parent
        o.location = pos
        o.scale = size
        return o
    if ball:
        b.ops.mesh.primitive_ico_sphere_add(subdivisions=ball)
    else:
        b.ops.mesh.primitive_cube_add(size=1)
    o = b.context.object
    o.parent = parent
    o.location = pos
    o.scale = size
    o.data.materials.append(m)
    cache[ball, m] = o.data
    return o


def model(name, pal, pos):
    root = empty(name)
    root.location = pos
    groups = [empty('Hull', root)]
    groups.append(empty('Turret', groups[0]))
    groups.append(empty('Gun', groups[1]))
    groups.extend([groups[0], groups[0]])
    for p in json.loads((res / (name + '.json')).read_text())['parts']:
        vs = p['v']
        ts = p['t']
        mesh(name, [(x, y, z) for x, z, y in zip(*[iter(vs)] * 3)], [(k, j, i)
             for i, j, k in zip(*[iter(ts)] * 3)], pal[p['mat']], groups[p['group']])
    return root, groups


black = mat('Graphite', (.018, .023, .032), 0, .46)
steel = mat('Gunmetal', (.16, .21, .27), 0, .65)
ice = mat('Ivory', (.81, .88, .92), 0, .32)
cyan = mat('Arc', (.03, .61, 1), 4)
amber = mat('Marker', (1, .19, .018), 5)
blue = mat('Cobalt', (.012, .13, .69), 0, .35)
red = mat('Vermilion', (.86, .025, .008), 0, .3)


def aim(o, p): o.rotation_euler = (Vector(p) - o.location).to_track_quat('-Z', 'Y').to_euler()


for xyz, e, col in [((-3, 2, 5), 4, (1, .9, .77)), ((2, -4, 4), 2, (.6, .76, 1)), ((3, 4, 2), 3, (.93, .74, .54))]:
    b.ops.object.light_add(type='SUN', location=xyz)
    o = b.context.object
    o.data.color = col
    o.data.energy = e
    o.data.angle = .3
    aim(o, (0, 0, 0))
sc.world = b.data.worlds.new("Sky")
sc.world.color = (.2, .24, .31)
b.ops.object.camera_add()
cam = sc.camera = b.context.object
cam.location = (3.3, 4, 2.38)
aim(cam, (0, 0, .45))
cam.data.type = "ORTHO"
cam.data.ortho_scale = 2.75
r.film_transparent = True
r.resolution_x = 960
r.resolution_y = 664
sc.cycles.samples = 10
r.image_settings.file_format = 'PNG'
r.image_settings.color_mode = 'RGBA'
extended = '--expansion' in sys.argv
for name in (['Swift', 'Titan'] if extended else ['Kestrel', 'Orion', 'Bastion']):
    tank, _ = model(name, [blue, black, steel, ice, cyan, amber], (0, 0, 0))
    for sign in (() if extended else (-1, 1)):
        x = sign * {'Kestrel': .568, 'Orion': .616, 'Bastion': .642}[name]
        for j in range(13):
            solid((x, -.636 + j * .106, .046), (.36, .077, .081), steel, tank)
        for z in (.115, .229, .343):
            solid((x, .691, z), (.32, .048, .045), steel, tank)
        for j in range(5):
            solid((x + sign * .16, (j - 2) * .253, .212), (.037, .116, .116), steel, tank, 2)
            solid((x + sign * .19, (j - 2) * .253, .212), (.024, .068, .068), black, tank, 2)
    r.filepath = str(res / ('Still' + name + '.png'))
    b.ops.render.render(write_still=True)
    tank.location.z = -50

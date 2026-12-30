"""Run blender -b Models/FleetStudy.blend -P Models/export_fleet.py. Menu resources only."""
import bpy
import struct
from math import cos, sin, tau
from pathlib import Path
from mathutils import Vector

output = Path(__file__).resolve().parents[1] / 'LunarArena/Assets/Resources'
deps = bpy.context.evaluated_depsgraph_get()
# FleetPreview reads position, packed normal, RGB and a material selector.
def export(name, parts, badge=(0, 0, 1)):
    vertices = {}
    indices = []
    for faces, color, kind in parts:
        for face in faces:
            for pos, norm in reversed(face):
                x,y,z = pos
                nx,ny,nz = norm
                key = struct.pack('<3f4b4B', x,z,y, *(round(a*127) for a in (nx,nz,ny)),0,*color,kind)
                indices.append(vertices.setdefault(key,len(vertices)))
    with (output / ('Fleet'+name+'.bytes')).open('wb') as stream:
        stream.write(struct.pack('<3fii',*badge,len(vertices),len(indices)))
        stream.writelines(vertices)
        stream.write(struct.pack('<%dI'%len(indices),*indices))
    print(name,len(vertices),len(indices)//3, badge)

def parts(collection,root,badge):
    origin = root.matrix_world.inverted()
    for obj in collection.objects:
        if obj.type != 'MESH':
            continue
        model = obj.evaluated_get(deps)
        data = model.data
        matrix = origin @ model.matrix_world
        mat = data.materials[0]
        if obj.parent.name.startswith('Profile'):
            # Retain the metal surround and replace the Blender inlay with the player's badge.
            if mat.name == 'Recess':
                badge[:] = [matrix.translation.x,matrix.translation.y,obj.dimensions.x]
                kind = 2
            elif mat.name not in ('Brushed titanium','Ion blue'):
                continue
            else:
                kind = 0
        elif mat.name.endswith('Profile paint') and mat.name.startswith(root.name):
            kind = 1
        else:
            kind = 3 if mat.name in ('Stop','Ion blue') else 0
        color = tuple(round(v*255) for v in mat.diffuse_color[:3])
        data.calc_loop_triangles()
        coords = [matrix @ v.co for v in data.vertices]
        rotation = matrix.to_3x3()
        normals = [rotation @ n.vector for n in data.corner_normals]
        yield ([(coords[data.loops[j].vertex_index],normals[j]) for j in tri.loops] for tri in data.loop_triangles), color, kind

for collection in bpy.context.scene.collection.children:
    if collection.name == 'Studio':
        continue
    root = next(o for o in collection.objects if not o.parent)
    badge = []
    export(root.name,parts(collection,root,badge),badge)
    assert len(badge)==3 and .4 < badge[2] < 1

def turntable():
    # Revolved platter, cyan edge and milled steel bevels.
    profile=[(0,0),(2.65,0),(2.68,-.033),(2.79,-.033),(2.81,0),(2.91,0),
             (2.96,-.045),(2.96,-.075),(2.96,-.108),(2.96,-.166),(2.88,-.23)]
    for i,((r,z),(s,w)) in enumerate(zip(profile,profile[1:])):
        faces=[]
        def vertex(d,h,a):
            n=Vector(((z-w)*cos(a),(z-w)*sin(a),s-r)).normalized()
            return ((d*cos(a),d*sin(a),h),n)
        for j in range(128):
            a,b=tau*j/128,tau*(j+1)/128
            A,B,C,D=vertex(r,z,a),vertex(s,w,a),vertex(s,w,b),vertex(r,z,b)
            faces.append((A,B,C))
            if r: faces.append((A,C,D))
        color=(39,77,104) if i in (1,3,5,9) else (11,18,29)
        if i==7: color=(0,160,235)
        yield faces,color,4 if i==0 else 3 if i==7 else 0
export('Base',turntable())

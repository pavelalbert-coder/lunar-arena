# Blender 5.3 | independent studio study. Run from repository root with blender -b -P Models/FleetStudy.py
import bpy as b, sys, os
from pathlib import Path
from math import *
from mathutils import Vector
base=Path(__file__).resolve().parent
out=base.parent/'outputs'
out.mkdir(exist_ok=True)
b.ops.wm.read_factory_settings(use_empty=True)
sc=b.context.scene
sc.render.engine='CYCLES'
sc.cycles.samples=9
sc.cycles.max_bounces=3
sc.cycles.use_denoising=True
sc.view_settings.look='AgX - Medium High Contrast'
sc.world=b.data.worlds.new("Orbital bay")
sc.world.color=(.27,.33,.46)
def mat(name,c,metal=.5,rough=.32,emit=0):
    m=b.data.materials.new(name)
    m.diffuse_color=(*c,1)
    m.use_nodes=True
    v=m.node_tree.nodes.get('Principled BSDF').inputs
    for key,val in [('Base Color',(*c,1)),('Metallic',metal),('Roughness',rough),('Emission Color',(*c,1)),('Emission Strength',emit)]:
        v[key].default_value=val
    return m
rub=mat('Tread rubber',(.014,.019,.027),.15,.62)
void=mat('Recess',(.003,.006,.011),.07,.89)
dark=mat('Graphite',(.048,.068,.094),.68)
iron=mat('Brushed titanium',(.24,.31,.39),.8)
edge=mat('Machined edges',(.53,.61,.68),.85,.22)
white=mat('Ceramic',(.83,.88,.92),.28)
cyan=mat('Ion blue',(.026,.69,1),.18,.21,4)
red=mat('Stop', (1,.038,.009),.2,.25,3)
amber=mat('Safety',(1,.35,.015),.35)
ink=mat('White inlay',(.87,.98,1),.2,.28,.7)
floor=mat('Hangar floor',(.013,.023,.042),.1,.84)
line=mat('Line',(.11,.18,.26),.45)
names=['Swift','Kestrel','Orion','Bastion','Titan']
palette=[(.009,.428,.369),(.95,.218,.004),(.65,.73,.81),(.016,.145,.76),(.69,.028,.042)]
paint=[mat(n+' | Profile paint',c,.5,.345) for n,c in zip(names,palette)]
def group(n):
    c=b.data.collections.new(n); sc.collection.children.link(c); return c
def node(n,d=None):
    o=b.data.objects.new(n,d); col.objects.link(o);o.parent=parent;return o
def mesh(n,v,f,m,p,bev=0,rot=(0,0,0)):
    d=b.data.meshes.new(n);d.from_pydata(v,[],f);d.update()
    o=node(n,d);o.location=p;o.rotation_euler=rot;d.materials.append(m)
    if bev:
        mod=o.modifiers.new('Edge radius','BEVEL');mod.width=bev;mod.segments=2
        mod.harden_normals=True
        o.modifiers.new('Surface normals','WEIGHTED_NORMAL')
    return o
def loft(n,points,p,h,m,bev=.012,rot=(0,0,0),top=1,dy=0):
    k=len(points)
    v=[(x,y,-h/2) for x,y in points]+[(x*top,y*top+dy,h/2) for x,y in points]
    f=[tuple(reversed(range(k))),tuple(range(k,k*2))]+[(i,(i+1)%k,(i+1)%k+k,i+k) for i in range(k)]
    return mesh(n,v,f,m,p,bev,rot)
def plate(x,y,z,w,l,h,m,c=.12,bev=.02,top=1,dy=0,rot=(0,0,0),n='Armor'):
    a=w/2;r=l/2;u=min(c,a*.96,r*.96)
    return loft(n,[(-a+u,-r),(a-u,-r),(a,-r+u),(a,r-u),(a-u,r),(-a+u,r),(-a,r-u),(-a,-r+u)],(x,y,z),h,m,bev,rot,top,dy)
def box(x,y,z,w,l,h,m,bv=.012,rot=(0,0,0),n='Fitting'):
    return loft(n,[(-w/2,-l/2),(w/2,-l/2),(w/2,l/2),(-w/2,l/2)],(x,y,z),h,m,bv,rot)
X=(0,pi/2,0);Y=(pi/2,0,0)
def disc(x,y,z,r,h,m,rot=(0,0,0),k=24,bv=.008,n='Collar'):
    return loft(n,[(r*cos((i+.5)*tau/k),r*sin((i+.5)*tau/k)) for i in range(k)],(x,y,z),h,m,bv,rot)
def hub(x,y,z,r,s):
    for depth,rad,m in [(0,1,rub),(.043,.83,iron),(.065,.65,dark),(.077,.41,edge),(.09,.29,dark)]:
        disc(x+s*depth,y,z,r*rad,.052,m,X,16)
    for j in range(6):
        a=j*pi/3
        disc(x+s*.077,y+cos(a)*r*.55,z+sin(a)*r*.55,.022,.03,edge,X,6,0)
def track(x,y,l,w,r,count,s):
    span=l-2*r-.1
    box(x,y,r+.06,w*.83,span,.56,dark)
    for j in range(count):
        v=y-span/2+j*span/(count-1)
        rad=min(span/(count-1)*.49,r-.095)
        disc(x,v,r+.055,rad,w*.83,rub,X,24)
        hub(x+s*w*.41,v,r+.055,rad,s)
    def shoe(v,z,a):
        box(x,v,z,w,.19,.102,rub,.014,(a,0,0),'Track link')
        box(x,v-.068*sin(a),z+.068*cos(a),w*.86,.087,.05,iron,.008,(a,0,0),'Grouser')
        disc(x+s*w*.492,v,z,.04,.036,iron,X,8,0)
    steps=round(span/.207)
    for t in [-1,1]:
        for j in range(steps):shoe(y+span*((j+.5)/steps-.5),r+.094+t*r,0 if t>0 else pi)
        k=round(pi*r/.207)
        for j in range(k):
            a=t*pi*(j+.5)/k
            shoe(y-t*span/2-r*sin(a),r+.094+r*cos(a),a)
def vent(x,y,z,w,l,count=6):
    plate(x,y,z,w,l,.028,void,.04,.006)
    for j in range(count):box(x,y+l*((j+.5)/count-.5)*.88,z+.023,w*.85,.043,.039,iron,.005,(-.32,0,0))
def wheel():
    global parent
    prev=parent;parent=node('Steering fork')
    for s in [-1,1]:
        box(.39*s,-.94,.722,.105,1.3,.16,iron,.024,(.19,0,0))
        box(.39*s,-1.34,.69,.14,.53,.2,P,.022,(.19,0,0))
    parent=node('Front wheel')
    disc(0,-1.51,.64,.563,.68,rub,X,40,.055)
    for s in [-1,1]:
        hub(.37*s,-1.51,.64,.44,s)
        for j in range(18):
            a=j*pi/9+s*.036
            box(.175*s,-1.51-.589*sin(a),.64+.589*cos(a),.32,.132,.107,dark,.019,(a,0,0),'Tire cleat')
    parent=prev

def chassis(i):
    w=[1.29,1.98,2.1,2.26,2.48][i]
    l=[2.6,3.54,3.65,3.78,3.89][i]
    y=.48 if i==0 else .04
    if not i:wheel()
    plate(0,y,.62,w,l,.69,dark,.32,.045,1.11)
    plate(0,y,.992,w*1.14,l+.06,.4,P,.36,.046,.88,.054)
    plate(0,y,1.215,w*.98,l-.39,.069,dark,.27)
    for s in [-1,1]:
        x=s*[.754,1.141,1.26,1.36,1.53][i]
        belt=[.49,.53,.626,.735,.79][i]
        for ty,tl in ([(.708,2.36)] if not i else [(-1.,1.82),(1.,1.82)] if i==4 else [(0,l)]):
            track(x,ty,tl,belt,.372 if i<2 else .409,3 if i==4 else 4 if not i else 5,s)
            # split fenders, side plates and seam hardware
            plate(x,ty,1.016,belt+.109,tl-.26,.14,dark,.14)
            seg=1 if i==4 else 2 if not i else 3
            length=(tl-.38)/seg
            for j in range(seg):
                yy=ty+length*(j+.5-seg/2)
                plate(x,yy,1.117,belt+.043,length-.043,.184,P,.114,.021,.88)
                box(x+s*(belt*.49),yy,.944,.1,length-.122,.295,iron if j==1 else dark,.032)
                for d in [-1,1]:
                    disc(x+s*(belt*.543),yy+d*(length*.5-.165),.949,.035,.027,edge,X,6,.003)
                if j==seg-1 and (i!=4 or ty>0):vent(x,yy+.09,1.212,belt*.63,length*.58)
                if not j and (i!=4 or ty<0):
                    for m in range(2):
                        box(x,yy-length*.23+.135*m,1.214,belt*.77,.075,.016,white if i!=2 else P2,.004)
            front=ty-tl*.5
            plate(x,front+.21,1.073,belt*.82,.23,.184,dark,.07)
            box(x,front+.087,1.08,belt*.61,.03,.072,cyan,.009)
            box(x,ty+tl*.5-.131,1.083,belt*.55,.039,.08,red)
        vent(s*w*.253,y+l*.5-.485,1.263,w*.294,.47,5)
        if i:
            plate(s*w*.254,-1.34,1.238,w*.381,.46,.115,P,.11,.015,.87)
            box(s*w*.263,-1.45,1.303,.27,.08,.019,iron)
            plate(s*w*.26,y-l*.5-.064,.732,.31,.16,.177,iron,.043)
            disc(s*w*.26,y-l*.5-.151,.735,.061,.041,void,Y)
        if i==4:
            disc(x,0,.733,.219,belt*.89,iron,X)
            hub(x+s*belt*.424,0,.733,.197,s)
            box(x,0,1.119,.46,.64,.12,dark)
            for a in range(3):box(x,.122*(a-1),1.187,.35,.062,.025,amber)
    if i:
        plate(0,y-l*.5+.113,1.019,w*.59,.23,.17,dark,.056)
        box(0,y-l*.5-.084,.637,w*.37,.128,.288,iron,.035)
        box(0,y-l*.5-.155,.637,w*.314,.046,.179,dark,.018)
        for t in [-1,0,1]:
            box(.159*t,y-l*.5-.183,.641,.078,.014,.1,amber,.004,(0,.38,0))
        for t in range(-3,4):box(t*.128,y-l*.5-.005,1.03,.079,.023,.084,iron,.004)
def badge(i,y,z,r):
    global parent
    prev=parent;parent=node('Profile | replaceable insignia')
    disc(0,y,z,r*1.09,.08,iron,k=40)
    disc(0,y,z+.046,r,.033,cyan,k=48)
    disc(0,y,z+.065,r*.941,.029,void,k=48)
    def mark(pts):
        loft('Inlay',[(a*r,d*r) for a,d in pts],(0,y,z+.086),.013,ink,.002)
    if i==0:mark([(-.51,-.08),(-.045,-.08),(-.34,-.783),(.51,.095),(.037,.095),(.354,.76)])
    if i==1:
        for dy in [-.27,.21]:mark([(-.57,dy-.223),(0,dy+.126),(.57,dy-.223),(.57,dy+.048),(0,dy+.408),(-.57,dy+.048)])
    if i==2:
        disc(0,y,z+.083,r*.426,.024,ink)
        box(0,y,z+.089,r*1.6,r*.154,.017,ink,.004,(0,0,.44))
    if i==3:mark([(-.69,-.423),(.69,-.423),(0,.739),(-.49,-.103),(-.224,-.103),(0,.28),(.286,-.227),(-.571,-.227)])
    if i==4:
        disc(0,y,z+.084,r*.182,.017,ink)
        for j in range(3):
            angles=[j*tau/3+pi/2+.18*k for k in range(-3,4)]
            mark([(cos(a)*d,sin(a)*d) for d,aa in [(.72,angles),(.312,angles[::-1])] for a in aa])
    parent=prev
def turret(i):
    global parent
    parent=node('Turret | azimuth')
    y=[.38,.114,.066,.094,.084][i]
    w=[1.1,1.53,1.86,2.06,2.32][i]
    l=[1.46,1.65,1.888,1.92,2.06][i]
    z=[1.554,1.539,1.63,1.712,1.781][i]
    h=(z-1.312)*2
    disc(0,y,1.274,w*.485,.145,iron,k=36)
    disc(0,y,1.341,w*.497,.099,void,k=36)
    if i==2:
        disc(0,y,z,.965,h*.77,dark,k=32,bv=.072)
        disc(0,y,z+.067,.975,h-.06,P,k=32,bv=.115)
        disc(0,y,z+h*.5+.052,.717,.064,iron,k=32)
    else:
        cut=[.31,.565,0,.288,.412][i]
        plate(0,y,z,w,l,h,P,cut,.045,.78 if i<2 else .894,.059)
        plate(0,y+.045,z+h*.5+.01,w*.77,l*.748,.071,P,cut*.72,.024)
    roof=z+h/2+.064
    for s in [-1,1]:
        if i==1:
            plate(s*.719,y,z,.41,1.33,.364,P,.19,.021,.74,.05,(0,0,-s*.262))
        if i>=3:
            x=s*w*.488
            plate(x,y,z,.472,l*.777,h*.832,dark,.168,.041,.86)
            for j in range(2 if i==3 else 3):
                n=2 if i==3 else 3
                yy=y+(j+.5-n/2)*l*.69/n
                plate(x+s*.11,yy,z+.043,.386,l*.69/n-.038,h*.686,iron if i==3 else P,.092,.026,.87)
                box(x+s*.302,yy,z,.036,.254,.118,dark)
                box(x+s*.324,yy,z,.013,.187,.043,amber,.003)
        x=s*w*.307
        if not i:x=s*.361
        box(x,y+.094,roof,.086,l*.466,.034,white if i!=2 else P2,.009)
        plate(x,y-.372,roof+.022,.208,.261,.113,dark,.052)
        box(x,y-.504,roof+.021,.135,.021,.045,cyan,.004)
        vent(s*w*.194,y+l*.31,roof+.005,w*.247,.192,3)
        if s==1:
            disc(x,y+l*.244,roof+.079,.065,.185,dark)
            disc(x,y+l*.244,roof+.266,.014,.338,iron,k=10,bv=0)
            disc(x,y+l*.244,roof+.44,.022,.039,amber,k=10)
    badge(i,y+.016,roof+.036,[.278,.356,.418,.442,.507][i])
    parent=node('Gun | recoil')
    r=[.108,.134,.159,.2,.26][i]
    f=y-l*.429
    end=[-1.65,-2.323,-2.22,-2.18,-2.215][i]
    plate(0,f,z,r*3.16,.54,r*2.35,dark,.122,.034,.89)
    disc(0,(end+f)/2,z,r,f-end,iron,Y,16)
    disc(0,f-.34,z,r*1.31,.38,P,Y,12)
    for j in range(3):disc(0,f-.28-.08*j,z,r*1.333,.032,dark,Y,16)
    if i in (0,1,2):
        disc(0,end+.199,z,r*1.366,.378,dark,Y,8,.021)
        disc(0,end+.31,z,r*1.402,.069,white,Y,8)
    else:
        plate(0,end+.341,z,r*2.818,.683,r*2.316,dark,.087,.042)
        box(0,end+.532,z,r*2.92,.099,r*2.389,white,.021)
        for j in range(3):box(0,end+.157+j*.101,z+r*1.161,r*1.759,.06,.021,iron,.006)
    disc(0,end,z,r*1.036,.041,edge,Y,12)
    disc(0,end-.024,z,r*.822,.016,void,Y,16,.003)
    disc(0,end-.033,z,r*.545,.005,rub,Y,16,0)
    disc(0,end-.036,z,r*.472,.004,void,Y,16,0)

roots=[]
P2=paint[3]
for i,name in enumerate(names):
    col=group('%02d  %s'%(i+1,name));parent=None
    root=node(name);roots.append(root);parent=root
    root.location.x=(i-2)*5.45
    root.rotation_euler.z=-.604
    P=paint[i]
    chassis(i);turret(i)
col=group('Studio');parent=None
box(0,0,-.078,60,40,.138,floor,0)
def lamp(x,y,z,p,size,c):
    d=b.data.lights.new('Softbox','AREA');d.energy=p;d.shape='DISK';d.size=size;d.color=c
    o=node('Softbox',d);o.location=(x,y,z)
    o.rotation_euler=Vector((0,-y,-z)).to_track_quat('-Z','Y').to_euler()
for x in [-11,0,11]:
    lamp(x-2,-5,9,1100,7,(1,.91,.84))
    lamp(x+1,4,5,815,5,(.52,.75,1))
    lamp(x+4,-3,3,354,4,(.84,.93,1))
for j in range(6):
    x=5.45*(j-2.5)
    box(x,0,-.008,.016,7,.009,line,0)
    for k in [-1,1]:
        box(x,k*2.39,.0,.114,.019,.009,edge,0)
font=b.data.fonts.load(str(Path(os.environ['WINDIR'])/'Fonts'/'bahnschrift.ttf'))
labels=[]
for i,name in enumerate(names):
    x=roots[i].location.x
    d=b.data.curves.new('Designation','FONT');d.body=name.upper();d.align_x='CENTER';d.align_y='CENTER';d.space_character=1.22;d.size=.503;d.font=font;d.materials.append(ink)
    labels.append(node(name+' | ID',d))
    labels.append(box(x,-3,.02,1.14,.026,.023,paint[i],0))
def camera(angle):
    d=b.data.cameras.new('Orthographic')
    d.type='ORTHO';d.ortho_scale=27.8
    cam=node('Fleet view',d);cam.rotation_euler.x=angle
    cam.location=(0,-sin(angle)*34,cos(angle)*34+.486)
    sc.camera=cam
    for j,o in enumerate(labels):
        o.location=Vector((roots[j//2].location.x,-3.22 if j%2 else -2.812,0)) if not angle else Vector((roots[j//2].location.x,0,.486))+cam.rotation_euler.to_matrix()@Vector((0,-2.714 if j%2 else -2.346,4))
        o.rotation_euler.x=angle
        o.visible_shadow=False
    return cam
def render(title,h):
    sc.render.resolution_x=3200;sc.render.resolution_y=h
    sc.render.resolution_percentage=100
    sc.render.filepath=str(out/(title+'.png'))
    b.ops.render.render(write_still=True)
cam=camera(radians(54))
sc.render.resolution_x=3200;sc.render.resolution_y=720
sc.render.filepath='//../outputs/Fleet.png'
for area in b.context.screen.areas:
    if area.type=='VIEW_3D':
        a=area.spaces.active;a.overlay.show_overlays=False
        a.shading.type='SOLID';a.shading.color_type='MATERIAL';a.shading.show_cavity=True;a.shading.cavity_type='BOTH'
        a.region_3d.view_distance=16;a.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
        a.region_3d.view_perspective='CAMERA';a.region_3d.view_camera_zoom=8
b.context.preferences.filepaths.save_version=0
b.ops.wm.save_as_mainfile(filepath=str(base/'FleetStudy.blend'),compress=True,relative_remap=False)
render('Fleet',720)
for o in roots:o.rotation_euler.z=0
camera(0)
render('FleetTop',850)

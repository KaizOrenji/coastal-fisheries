"""Original static stylised fisheries props, deterministic CPU Blender export."""
import math, pathlib, json, sys, os
import bpy, bmesh
from mathutils import Vector
ROOT=pathlib.Path(__file__).parent
ASSET=ROOT/'Candidate'/'CoastalFisheries'/'assets'
ASSET.mkdir(exist_ok=True,parents=True)
from pathlib import Path
ext=Path(os.environ['APPDATA'])/'Blender Foundation'/'Blender'/'5.3'/'extensions'/'user_default'
sys.path.insert(0,str(ext))
from kenshi_io_tools import ogre_exporter,ogre_importer
ogre_exporter.__file__=str(ROOT/'ogre_exporter.py')
ogre_importer.__file__=str(ROOT/'ogre_importer.py')
class Report:
    errors=[]
    def report(self,kind,msg):
        if 'ERROR' in kind: self.errors.append(msg)
        print(kind,msg)
report=Report()
palette=[(0.35,0.22,0.12),(0.54,0.37,0.17),(0.15,0.12,0.09),(0.60,0.51,0.32),(0.40,0.45,0.43),(0.26,0.23,0.17),(0.27,0.32,0.29),(0.74,0.62,0.42)]
V=[];F=[];C=[]; geometry={}
def face(indices,col):
    F.append(tuple(indices));C.append(col)
def tube(points,radii,col,sides=8,closed=False):
    points=[Vector(p) for p in points];n=len(points)
    if isinstance(radii,(float,int)):radii=[radii]*n
    base=len(V)
    for i,p in enumerate(points):
        prev=points[(i-1)%n] if closed or i else points[0]
        nxt=points[(i+1)%n] if closed or i<n-1 else points[-1]
        axis=(nxt-prev).normalized()
        ref=Vector((0,0,1)) if abs(axis.z)<.90 else Vector((0,1,0))
        u=axis.cross(ref).normalized();v=axis.cross(u).normalized()
        for j in range(sides):
            ang=j*2*math.pi/sides
            V.append(tuple(p+radii[i]*(u*math.cos(ang)+v*math.sin(ang))))
    for i in range(n if closed else n-1):
        for j in range(sides):
            a=base+i*sides+j;b=base+i*sides+(j+1)%sides
            c=base+((i+1)%n)*sides+(j+1)%sides;d=base+((i+1)%n)*sides+j
            face((a,b,c,d),col)
    if not closed:
        face([base+i for i in reversed(range(sides))],col)
        face([base+(n-1)*sides+i for i in range(sides)],col)
def ring(cx,cy,z,r,col,width=.25,segments=24):
    tube([(cx+r*math.cos(i*2*math.pi/segments),cy+r*math.sin(i*2*math.pi/segments),z) for i in range(segments)],width,col,6,True)
def rod():
    tube([(0,-15,0.8),(.2,-8,0.9),(.4,0,1.1),(1,8,1.5),(2.8,15,2.1)],[.8,.66,.48,.30,.15],0,10)
    tube([(0,-15,.8),(.2,-9,.9)],[1.0,.95],2,10)
    for i in range(8):
        y=-14.6+i*.7
        tube([(.86*math.cos(j*2*math.pi/12),y,.82+.86*math.sin(j*2*math.pi/12))for j in range(12)],.12,3,6,True) # decorative grip wrapping
    tube([(0,-8,.9),(0.5,-8.2,3.8),(1.2,-4.5,4.0),(2,-2.8,2.0)],[.35,.35,.3,.28],4,8)
    # decorative spool and line loops, all fixed
    ring(.5,-5.5,2.2,2.0,1,.43,20)
    ring(.5,-5.5,2.6,1.45,7,.35,22)
    tube([(2.8,15,2.1),(3.1,13,1.5),(2.3,8.4,.8),(1.5,2.0,.5)],.12,3,6)
def net():
    # folded conical woven net with decorative seam and rope rim
    # vertical rim elliptical, body sag, cord grid. Display prop not functional gear.
    segments=28
    outer=[(11*math.cos(i*2*math.pi/segments),7.6*math.sin(i*2*math.pi/segments),8.0) for i in range(segments)]
    tube(outer,.48,3,8,True)
    inner=[(4*math.cos(i*2*math.pi/segments),3*math.sin(i*2*math.pi/segments),1.2) for i in range(segments)]
    for i in range(0,segments,2):tube([outer[i],((outer[i][0]+inner[i][0])*.55,(outer[i][1]+inner[i][1])*.55,4.4),inner[i]],.19,7,6)
    for s in [.25,.5,.75,1.0]:
        loop=[tuple(outer[i][j]*(1-s)+inner[i][j]*s for j in range(3)) for i in range(segments)]
        tube(loop,.19,1,6,True)
    tube([(-11,0,8.0),(-14,0,6),(-16,0,4),(-17,0,3)],[.55,.60,.65,.68],2,8)
def pot():
    # decorative basket, circular woven bands and rounded shoulders.
    levels=[(0.55,5.4),(2.1,6.7),(5.5,7.1),(8.5,6.3),(10.2,4.5),(11,3.1)]
    for j,(z,r) in enumerate(levels):ring(0,0,z,r,1 if j%2 else 3,.32,24)
    for i in range(20):
        a=i*2*math.pi/20
        points=[(r*math.cos(a),r*math.sin(a),z) for z,r in levels]
        tube(points,.16,0 if i%2 else 7,6)
    for j in range(8):
        z=1.1+j*1.12
        # interpolation along the visible rounded shoulders
        for (z0,r0),(z1,r1) in zip(levels,levels[1:]):
            if z0<=z<=z1:
                r=r0+(r1-r0)*(z-z0)/(z1-z0);break
        else:r=4.5
        ring(0,0,z,r,3 if j%3 else 7,.15,24)
    for i in range(3):
        a=i*math.pi/3; x=math.cos(a);y=math.sin(a)
        tube([(x*5.2,y*5.2,.9),(-x*5.2,-y*5.2,.9)],.18,0,6)
    tube([(-2.6,0,10.8),(-2.8,0,12.7),(-1.6,0,13.8),(0,0,14.2),(1.6,0,13.8),(2.8,0,12.7),(2.6,0,10.8)],.38,4,10)
def create(name,design):
    V.clear();F.clear();C.clear();design(); floor=min(v[2] for v in V); V[:]=[(x,y,z-floor)for x,y,z in V]
    geometry[name]={"vertices":list(V),"faces":list(F),"colours":list(C)}; mesh=bpy.data.meshes.new(name);mesh.from_pydata(V,[],F);mesh.update()
    uv=mesh.uv_layers.new(name='UVMap')
    for poly in mesh.polygons:
        c=C[poly.index];x=(c%4)/4;y=(c//4)/2
        # independent nondegenerate UVs inside material atlas cells
        for i,k in enumerate(poly.loop_indices):
            a=i*2*math.pi/len(poly.loop_indices)
            uv.data[k].uv=(x+.125+.085*math.cos(a),y+.25+.15*math.sin(a))
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(mesh);bm.free()
    mat=bpy.data.materials.get('CF_Palette') or bpy.data.materials.new('CF_Palette')
    mat.diffuse_color=(.4,.31,.2,1);mesh.materials.append(mat)
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj)
    return obj
def inspect(obj):
    m=obj.data;bm=bmesh.new();bm.from_mesh(m)
    result={'vertices':len(m.vertices),'triangles':sum(max(0,len(p.vertices)-2) for p in m.polygons),
            'zero_area_faces':sum(p.area<1e-8 for p in m.polygons),
            'nonmanifold_edges':sum(not e.is_manifold for e in bm.edges),
            'duplicate_faces':len(m.polygons)-len({tuple(sorted(p.vertices))for p in m.polygons}),
            'uv_faces':len(m.uv_layers.active.data) if m.uv_layers.active else 0,
            'bounds':[round(min(v.co[i] for v in m.vertices),4)for i in range(3)]+[round(max(v.co[i] for v in m.vertices),4)for i in range(3)]}
    bm.free();return result
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
objects=[create('cf_rod',rod),create('cf_net',net),create('cf_pot',pot)]
qa={}
for obj in objects:
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    before=inspect(obj);f=ASSET/(obj.name+'.mesh')
    out=ogre_exporter.save(report,bpy.context,str(f),tangent_format='TANGENT_4',apply_transform=False,apply_modifiers=False)
    assert f.exists() and not report.errors,(obj.name,report.errors)
    qa[obj.name]={'source':before,'bytes':f.stat().st_size}
    assert before['zero_area_faces']==0 and before['duplicate_faces']==0 and before['nonmanifold_edges']==0
bpy.context.preferences.filepaths.save_version=0; bpy.ops.wm.save_as_mainfile(filepath=str(ROOT/'Fisheries_Props.blend'))
# independent native import
for obj in list(bpy.data.objects):bpy.data.objects.remove(obj,do_unlink=True)
for path in sorted(ASSET.glob('*.mesh')):
    before=set(bpy.data.objects)
    ogre_importer.load(report,bpy.context,str(path),import_animations=False,create_materials=True)
    made=[o for o in bpy.data.objects if o not in before and o.type=='MESH']
    assert len(made)==1,(path,made)
    after=inspect(made[0]);qa[path.stem]['roundtrip']=after
    assert after['triangles']==qa[path.stem]['source']['triangles'] and after['zero_area_faces']==0
    assert max(abs(a-b) for a,b in zip(after['bounds'],qa[path.stem]['source']['bounds']))<.002
    # split vertices at seams expected in runtime import; report non-manifold counts without certifying watertight imported mesh.
(ROOT/'geometry.json').write_text(json.dumps(geometry));(ROOT/'mesh_qa.json').write_text(json.dumps(qa,indent=2))
print('Native OGRE roundtrip complete',json.dumps(qa))





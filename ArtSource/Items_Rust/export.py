"""Build final, reduced and separate convex collision meshes. FBX uses metres, -Z forward, Y up."""
from forge import *
import traceback,time,importlib,sys
out=root/'Assets/Models/Items_Rust'
out.mkdir(parents=True,exist_ok=True)
qa=root/'Build/ItemsQA'
qa.mkdir(parents=True,exist_ok=True)
records=json.loads((src/'catalog.json').read_text(encoding='utf-8-sig'))['items']
def invoke(b):
    modules=['medical','industrial','survival','equipment','provisions','ammunition','armoury','exhibits']
    for name in modules:
        if (src/(name+'.py')).exists():
            fn=importlib.import_module(name).build
            if fn(b,b.name[5:]):return
    raise KeyError('No craftsman for '+b.name)
def collection(name,parent):
    c=bpy.data.collections.new(name)
    parent.children.link(c)
    return c
def scene_setup():
    sc=bpy.data.scenes.get("Sector 17 • Item workshop")
    if sc is None:sc=bpy.data.scenes.new("Sector 17 • Item workshop")
    bpy.context.window.scene=sc
    sc.unit_settings.system='METRIC';sc.unit_settings.scale_length=1
    return sc
def link_mesh(mesh,collection):
    obj=bpy.data.objects.new(mesh.name,mesh);collection.objects.link(obj)
    return obj
def evaluated(obj):
    dg=bpy.context.evaluated_depsgraph_get()
    ev=obj.evaluated_get(dg)
    return bpy.data.meshes.new_from_object(ev,preserve_all_data_layers=True,depsgraph=dg)
def clean(mesh,low=False):
    bm=bmesh.new();bm.from_mesh(mesh)
    bmesh.ops.dissolve_degenerate(bm,dist=.0002,edges=list(bm.edges))
    bmesh.ops.triangulate(bm,faces=list(bm.faces),quad_method='BEAUTY',ngon_method='BEAUTY')
    deg=[f for f in bm.faces if f.calc_area()<1.e-7]
    if deg:
        bmesh.ops.dissolve_degenerate(bm,dist=.001,edges=list(bm.edges))
        deg=[f for f in bm.faces if f.calc_area()<1.e-7]
    loose=[v for v in bm.verts if not v.link_faces]
    if loose:bmesh.ops.delete(bm,geom=loose,context='VERTS')
    bad=sum(not e.is_manifold for e in bm.edges)
    if bad or deg:
        issue=(bad,len(deg),str(deg[0].verts[0].co) if deg else '')
        bm.free()
        raise ValueError(f"{mesh.name} {issue} nonmanifold edges / zero faces")
    bm.to_mesh(mesh);bm.free()
    mesh.update()
    uv=mesh.uv_layers.active
    assert uv and len(uv.data)>0
    # Thickness strips and tiny bevel faces are projected in their own tangent plane.
    vec=np.empty(len(uv.data)*2,dtype='f')
    uv.data.foreach_get('uv',vec)
    assert np.isfinite(vec).all()
    z=vec.reshape(-1,3,2)
    a=z[:,1]-z[:,0];bb=z[:,2]-z[:,0]
    tiny=np.flatnonzero(np.abs(a[:,0]*bb[:,1]-a[:,1]*bb[:,0])<1e-12)
    for k in tiny:
        face=mesh.polygons[int(k)]
        x=tangent(face.normal);y=face.normal.cross(x)
        matkey=mesh.materials[face.material_index].name.split('.')[0][4:]
        step=1./(palette[matkey]['scale']*1000)
        base=uv.data[face.loop_start].uv.copy()
        p0=mesh.vertices[face.vertices[0]].co
        for loop,index in zip(face.loop_indices,face.vertices):
            p=mesh.vertices[index].co-p0
            uv.data[loop].uv=(base.x+p.dot(x)*step,base.y+p.dot(y)*step)
    mesh.transform(M.Scale(.001,4))
    mesh.update()
    return len(mesh.polygons)
def finish(obj,weight=True):
    # Smooth shading and area-weighted normals after triangulation. Seams stay split.
    if weight:
        m=obj.modifiers.new('Face area and angle','WEIGHTED_NORMAL')
        m.weight=55;m.keep_sharp=True
        m.mode='FACE_AREA_WITH_ANGLE'
        mesh=evaluated(obj)
        obj.modifiers.clear()
        old=obj.data;obj.data=mesh
        if not old.users:bpy.data.meshes.remove(old)
    obj.data.name=obj.name
    assert obj.type=='MESH' and obj.scale[:]==(1.,1.,1.)
    assert obj.data.uv_layers.active and len(obj.material_slots)>0
    return obj
def generate(part,name,geo,reduced):
    raw=part.mesh(name)
    obj=link_mesh(raw,geo)
    obj.name=name
    def bevel(segments):
        bm=obj.modifiers.new('Machined edges','BEVEL')
        bm.width=15.;bm.segments=segments;bm.limit_method='WEIGHT'
        bm.use_clamp_overlap=False;bm.affect='EDGES'
        bm.harden_normals=False
    def get_base(segments):
        if segments and max(part.bev)>0:bevel(segments)
        mesh=evaluated(obj)
        obj.modifiers.clear()
        return mesh
    full=get_base(2)
    try:clean(full)
    except ValueError:
        bpy.data.meshes.remove(full)
        bevel(1);obj.modifiers[0].use_clamp_overlap=True
        full=get_base(0);clean(full)
    low=reduced.mesh(name+'_Reduced')
    clean(low,True)
    obj.data=full
    bpy.data.meshes.remove(raw)
    finish(obj)
    reduced=link_mesh(low,geo);reduced.name=name.replace('_Near','_Far')
    finish(reduced)
    return obj,reduced
def proxy(points,name,col):
    # Support points in Fibonacci directions + the six cardinal directions.
    array=np.asarray(points,dtype=np.float64)
    size=array.max(axis=0)-array.min(axis=0)
    dirs=[(0,0,1),(0,0,-1),(0,1,0),(0,-1,0),(1,0,0),(-1,0,0)]
    for i in range(84):
        t=i*2.39996323
        z=2*((i+.5)/84)-1;r=sqrt(1-z*z)
        dirs.append((r*cos(t),r*sin(t),z))
    use=np.unique((array@np.asarray(dirs).T).argmax(axis=0))
    array=array[use]
    # Give flexible cards and very thin papers a minimum physical thickness.
    for j in range(3):
        if size[j]<3.2:
            mid=(array[:,j].max()+array[:,j].min())*.5
            array[:,j]=mid+(array[:,j]-mid)*3.2/max(.001,size[j])
    bm=bmesh.new()
    for p in array:bm.verts.new(p)
    bmesh.ops.convex_hull(bm,input=list(bm.verts))
    unused=[v for v in bm.verts if not v.link_faces]
    if unused:bmesh.ops.delete(bm,geom=unused,context='VERTS')
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert 4<=len(bm.faces)<240 and all(e.is_manifold for e in bm.edges),name
    mesh=bpy.data.meshes.new('COL_'+name)
    bm.to_mesh(mesh);bm.free()
    mesh.transform(M.Scale(.001,4))
    obj=link_mesh(mesh,col);obj.display_type='WIRE';obj.hide_render=True
    return obj
def remove_set(c):
    for ch in list(c.children):remove_set(ch)
    for obj in list(c.objects):
        data=obj.data
        bpy.data.objects.remove(obj,do_unlink=True)
        if isinstance(data,bpy.types.Mesh) and not data.users:bpy.data.meshes.remove(data)
    bpy.data.collections.remove(c)
def build_one(row,sc,keep,write=True):
    name=row['model']
    prev=sc.collection.children.get('COL_'+name)
    if prev:remove_set(prev)
    owned=collection('COL_'+name,sc.collection)
    geo=collection('GE0_'+name,owned)
    col=collection('COL_Collision_'+name,owned)
    b=Build(row);invoke(b)
    reduced=Build(row,True);invoke(reduced)
    points=[];near=[];far=[]
    for group,part in b.parts.items():
        a,z=generate(part,'SM_'+name+'_'+group+'_Near',geo,reduced.parts.get(group,part))
        near.append(a);far.append(z)
        if not group.startswith('Wear'):points.extend(part.vertices)
    collider=proxy(points,name,col)
    tri=sum(len(a.data.polygons) for a in near)
    small=sum(len(a.data.polygons) for a in far)
    assert 100<=tri<=85000,(name,tri,'triangle budget')
    assert all(o.name.startswith('SM_') and all(slot.material.name.startswith('MAT_') for slot in o.material_slots) for o in near+far)
    info=dict(row,triangles=tri,distant=small,collision=len(collider.data.polygons),mass=b.mass,
              radius=b.radius,hands=b.hands,fit=b.fit,angles=list(b.hold),floor=list(b.floor),note=b.note,
              dimensions=mm_unity(np.ptp(np.asarray(points),axis=0)),points=[dict(name=k,p=mm_unity(v)) for k,v in b.points.items()],
              pieces=[dict(name=a.name,materials=[s.material.name for s in a.material_slots]) for a in near+far])
    info['dimensions']=[abs(x) for x in info['dimensions']]
    if write:
        bpy.ops.object.select_all(action='DESELECT')
        for obj in near+far+[collider]:
            obj.select_set(True)
        bpy.context.view_layer.objects.active=near[0]
        dest=out/(name+'.fbx')
        opts=dict(filepath=str(dest),use_selection=True,global_scale=1,apply_unit_scale=True,
                  apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',use_space_transform=True,
                  bake_space_transform=True,object_types={'MESH'},use_mesh_modifiers=True,
                  mesh_smooth_type='FACE',add_leaf_bones=False,bake_anim=False,path_mode='STRIP',
                  use_tspace=True,use_triangles=True,use_custom_props=False)
        op=bpy.ops.export_scene.fbx(**opts)
        assert 'FINISHED' in op and dest.stat().st_size>5000
        from portable_fbx import make_portable
        make_portable(dest, root/'Assets/Textures/Items_Rust')
        (qa/(name+'.json')).write_text(json.dumps(info,ensure_ascii=False,indent=2),encoding='utf-8')
    if keep:
        for obj in far+[collider]:obj.hide_set(True);obj.hide_render=True
        for obj in near:
            obj.select_set(True);obj.hide_set(obj.name.split('_')[-2].startswith('Wear'))
    else:remove_set(owned)
    print('ITEM_OK',name,tri,small,len(info['pieces'])//2,flush=True)
    return info
def manifest():
    rows=[]
    for row in records:
        f=qa/(row['model']+'.json')
        if f.exists():rows.append(json.loads(f.read_text(encoding='utf-8')))
    (src/'assembly.json').write_text(json.dumps(dict(items=rows),ensure_ascii=False,indent=1)+'\n',encoding='utf-8')
    print('ASSEMBLY',len(rows),'/',len(records))
def run(args,keep=False):
    sc=scene_setup()
    failed=[]
    for row in records:
        name=row['model']
        if 'all' not in args and name not in args and name[5:] not in args and str(row['index']) not in args and not ('weapons' in args and 'family' in row):continue
        try:build_one(row,sc,keep)
        except Exception as e:
            print('ITEM_FAILED',name,e,flush=True)
            failed.append(name);traceback.print_exc()
    manifest()
    if failed:raise RuntimeError('Failed: '+', '.join(failed))
if __name__=='__main__':run(sys.argv[sys.argv.index('--')+1:])

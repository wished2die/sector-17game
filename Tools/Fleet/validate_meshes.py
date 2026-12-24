"""Run in Blender background with FleetWorkshop.blend loaded."""
import bpy,bmesh,math
from pathlib import Path
assert bpy.app.background
scene=bpy.context.scene
assert len([o for o in scene.objects if o.type=='EMPTY'])==7
deps=bpy.context.evaluated_depsgraph_get()
for parent in scene.objects:
    if parent.type!='EMPTY':continue
    tris=0;bad=0;max_offset=0
    wheels=[o for o in parent.children if 'Wheel_' in o.name]
    assert len(wheels)==(6 if '6x6' in parent.name else 4)
    for o in parent.children:
        mesh=o.evaluated_get(deps).data
        mesh.calc_loop_triangles()
        tris+=len(mesh.loop_triangles)
        bm=bmesh.new();bm.from_mesh(mesh)
        bad+=sum(not edge.is_manifold for edge in bm.edges)
        bm.free()
        if 'Wheel_' in o.name or o.name.endswith('Steering_Wheel'):
            for axis in range(3):
                coords=[v.co[axis] for v in mesh.vertices]
                max_offset=max(max_offset,abs(max(coords)+min(coords))*.5)
        assert mesh.uv_layers and all(math.isfinite(x) for v in mesh.vertices for x in v.co)
    print(parent.name,'tris',tris,'nonmanifold edges',bad,'pivot offset mm',round(max_offset*1000,3))
    assert 35000<=tris<=85000 and max_offset<.00001 and bad==0
assert all(Path(bpy.path.abspath(i.filepath)).exists() for i in bpy.data.images if i.filepath)
print('WORKSHOP PASS')

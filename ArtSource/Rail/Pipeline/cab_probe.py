import bpy,json
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
r=Path(__file__).parent
for name in ['Diesel','Workcart']:
 bpy.ops.wm.open_mainfile(filepath=str(r/'Delivery/ArtSource/Rail'/(name+'.blend')))
 ob=bpy.data.objects['body'];v=[ob.matrix_world@x.co for x in ob.data.vertices];f=[x.vertices[:] for x in ob.data.polygons];b=BVHTree.FromPolygons(v,f)
 for y in ([-8.5,-8,-7.5,-7,-6.5,-6,-5.5,-5,-4.5,-4,-3.5,-3,-2.5] if name=='Diesel' else [-3.1,-2.8,-2.5,-2.2,-1.9,-1.6,-1.3,-1,-.7,-.4,-.1,.2,.5]):
  hits=[]
  for x in (0,.55,-.55):
   z=5;row=[]
   for i in range(10):
    p,n,k,d=b.ray_cast(Vector((x,y,z)),Vector((0,0,-1)),5)
    if p is None:break
    row.append(round(p.z,3));z=p.z-.002
   hits.append(row)
  print(name,y,hits,flush=True)

import bpy,json,math
from pathlib import Path
from mathutils import Vector
from mathutils.bvhtree import BVHTree
r=Path(__file__).parent;d=r/'Delivery';report={}
for name in ('Subway','Diesel','Workcart'):
 bpy.ops.wm.open_mainfile(filepath=str(d/'ArtSource/Rail'/(name+'.blend')))
 sc=bpy.context.scene;body=bpy.data.objects['body'];pts=[body.matrix_world@v.co for v in body.data.vertices];faces=[f.vertices[:] for f in body.data.polygons];b=BVHTree.FromPolygons(pts,faces)
 def down(x,y,h):
  p,n,i,dist=b.ray_cast(Vector((x,y,h)),Vector((0,0,-1)),5);return round(p.z,3) if p else None
 # Floor is sampled below seat-height and below the source shell roof.
 if name=='Subway':
  report[name]=dict(aisleFloor=[(y,down(.32,y,2.4)) for y in (-7,-5,-3,-1,1,3,5,7)],seatSurface=[(y,down(1.05,y,2.4)) for y in (-7.6,-3.6,.4,4.4,8.2)])
 else:
  z=2.8 if name=='Diesel' else 2.4;ys=[-5.8,-5.3,-4.8,-4.3,-3.8,-3.3] if name=='Diesel' else [-2.0,-1.7,-1.2,-.7,-.2,.3]
  report[name]=dict(cabFloor=[(y,down(0,y,z)) for y in ys],seatProbe=[(y,down(.60,y,z)) for y in ys])
 if name=='Workcart':
  sc.render.engine='CYCLES';sc.cycles.device='CPU';sc.cycles.samples=6;sc.cycles.use_denoising=True;sc.cycles.denoising_use_gpu=False;sc.render.threads_mode='FIXED';sc.render.threads=1
  sc.world=bpy.data.worlds.new('Studio');sc.world.use_nodes=True;sc.world.node_tree.nodes['Background'].inputs[0].default_value=(.55,.60,.65,1);sc.world.node_tree.nodes['Background'].inputs[1].default_value=.65
  l=bpy.data.lights.new('Cab','AREA');l.energy=35;l.shape='DISK';l.size=.4;o=bpy.data.objects.new('Cab',l);sc.collection.objects.link(o);o.location=(0,-1.30,2.10)
  ca=bpy.data.cameras.new('CabCam');ob=bpy.data.objects.new('CabCam',ca);sc.collection.objects.link(ob);sc.camera=ob
  ob.location=(.20,-.94,2.12);ob.rotation_euler=(Vector((-.5,-1.65,1.70))-ob.location).to_track_quat('-Z','Y').to_euler();ca.lens=18;ca.clip_start=.025
  sc.render.resolution_x=560;sc.render.resolution_y=480;sc.render.resolution_percentage=100;sc.render.filepath=str(r/'Previews/Workcart_Seat.png');bpy.ops.render.render(write_still=True)
print('CAB_PROBES',json.dumps(report,indent=2));(r/'INTERIOR_QA.json').write_text(json.dumps(report,indent=2))

"""Contact sheet with physical materials on a neutral sweep. This is inspection, not a Unity capture."""
import sys
from pathlib import Path
src=Path(__file__).resolve().parent
if str(src) not in sys.path:sys.path.insert(0,str(src))
import export
from forge import *
def stage(args):
    name,cols,*keys=args;cols=int(cols);rows=math.ceil(len(keys)/cols)
    sc=export.scene_setup()
    try:sc.render.engine='CYCLES'
    except TypeError:raise
    prefs=bpy.context.preferences.addons['cycles'].preferences
    try:
        prefs.compute_device_type='OPTIX';prefs.refresh_devices()
        for d in prefs.devices:d.use=d.type=='OPTIX'
        if any(d.use for d in prefs.devices):sc.cycles.device='GPU'
    except TypeError:pass
    sc.cycles.samples=10;sc.cycles.use_denoising=True
    sc.cycles.max_bounces=8
    sc.render.resolution_percentage=100
    sc.render.resolution_x=cols*508;sc.render.resolution_y=rows*492
    sc.view_settings.exposure=-1.38
    sc.view_settings.look="AgX - Medium High Contrast"
    sc.world=bpy.data.worlds.new('Studio');sc.world.color=(.19,.25,.32)
    keymat=bpy.data.materials.new('MAT_Bench');keymat.diffuse_color=(.055,.061,.066,1)
    def light(p,power,size,clr):
        data=bpy.data.lights.new('Softbox','AREA');data.energy=power;data.size=size;data.color=clr
        ob=bpy.data.objects.new('Softbox',data);sc.collection.objects.link(ob)
        ob.location=p;ob.rotation_euler=(-V(p)).to_track_quat('-Z','Y').to_euler()
    extent=max(cols,rows)*1.3
    light((-extent,-extent,extent*1.6),165*extent**2,extent,(1,.89,.73))
    light((extent,extent*.2,extent),115*extent**2,extent*.68,(.69,.84,1))
    light((extent*.2,-extent,extent*.4),22*extent**2,extent*.4,(1,.96,.91))
    cam=bpy.data.cameras.new("Inspection");cam.type='ORTHO';cam.ortho_scale=max(cols*1.09,rows*1.06)
    camera=bpy.data.objects.new("Inspection",cam)
    sc.collection.objects.link(camera);sc.camera=camera
    camera.location=(0,-6,3);camera.rotation_euler=(-camera.location).to_track_quat('-Z','Y').to_euler()
    sc.render.image_settings.file_format='PNG'
    for i,short in enumerate(keys):
        row=next(row for row in export.records if row['model']=='Item_'+short)
        export.build_one(row,sc,True,False)
        obs=[o for o in sc.objects if o.name.startswith('SM_Item_'+short+'_') and o.name.endswith('_Near')]
        for ob in obs:
            if '_Wear' in ob.name:ob.hide_render=True
        b=np.concatenate([np.array(ob.bound_box) for ob in obs])
        size=np.ptp(b,axis=0)
        centre=(b.max(axis=0)+b.min(axis=0))*.5
        R=rot((0,0,-22 if 'family' not in row else -111))
        if short in ('Flashlight','Stick','Pipe','ElectricFuse','Spring','Arrow','Bolt','Wood','Ammo_Arrows','Ammo_Harpoons','Ammo_Darts'):R=rot((0,0,-54))
        if short.startswith('Keycard') or short in ('WorkbenchPlan','StovePlan','CircuitBoard'):R=rot((56,0,-19))
        if short in ('Bandage','Gears'):R=rot((0,0,-32))
        scale=.85/max(size)
        pos=V(((i%cols-(cols-1)/2)*1.08,0,0))+camera.rotation_euler.to_matrix()@V((0,((rows-1)/2-i//cols)*1.045,0))
        for obj in obs:obj.matrix_world=M.Translation(pos)@R@M.Scale(scale,4)@M.Translation(-V(centre))
    sc.render.filepath=str(export.qa/(name+'.png'))
    bpy.ops.render.render(write_still=True)
stage(sys.argv[sys.argv.index('--')+1:])

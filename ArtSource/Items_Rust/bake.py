"""Cycles microrelief for dielectric surfaces. Run with blender --background --factory-startup -P bake.py."""
import bpy, math, sys
from pathlib import Path
src=Path(__file__).resolve().parent
cache=src.parents[1]/'Build/ItemsQA/sources'
cache.mkdir(parents=True,exist_ok=True)
scene=bpy.context.scene
try: scene.render.engine='CYCLES'
except TypeError: raise RuntimeError('The surface pass requires Blender Cycles')
prefs=bpy.context.preferences.addons['cycles'].preferences
try:
    prefs.compute_device_type='OPTIX'
    prefs.refresh_devices()
    for dev in prefs.devices:dev.use=dev.type=='OPTIX'
    if any(d.use for d in prefs.devices):scene.cycles.device='GPU'
except TypeError: pass
scene.cycles.samples=1
scene.render.bake.margin=0
scene.render.bake.use_clear=True
scene.render.bake.use_selected_to_active=False
scene.render.bake.normal_space='TANGENT'
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.mesh.primitive_plane_add(size=1,location=(0,0,10))
ob=bpy.context.active_object
ob.name="SM_SurfaceBake"
mat=bpy.data.materials.new('MAT_Bake')
ob.data.materials.append(mat)
mat.use_nodes=True
nodes=mat.node_tree.nodes
link=mat.node_tree.links.new
def add(t): return nodes.new('ShaderNode'+t)
def arg(node,i,v):
    if isinstance(v,(float,int)):node.inputs[i].default_value=v
    else:link(v,node.inputs[i])
def mathop(op,a,b=0.):
    n=add('Math');n.operation=op
    arg(n,0,a);arg(n,1,b)
    return n.outputs[0]
def torus(uv,stretch):
    # A periodic 4D domain makes opposing sides of the baked tile agree.
    x=mathop('MULTIPLY',uv.outputs[0],math.tau)
    y=mathop('MULTIPLY',uv.outputs[1],math.tau)
    xyz=add('CombineXYZ')
    arg(xyz,0,mathop('COSINE',x));arg(xyz,1,mathop('SINE',x))
    arg(xyz,2,mathop('MULTIPLY',mathop('COSINE',y),stretch))
    return xyz.outputs[0],mathop('MULTIPLY',mathop('SINE',y),stretch)
def noise(domain,scale,detail,warp):
    n=add('TexNoise');n.noise_dimensions='4D'
    for k,v in zip(('Vector','W','Scale','Detail','Roughness','Distortion'),(*domain,scale,detail,.63,warp)):arg(n,k,v)
    return n.outputs[0]
def bake(surface,stretch,grain,distort,depth):
    nodes.clear()
    tex=add('TexCoord');uv=add('SeparateXYZ');link(tex.outputs['UV'],uv.inputs[0])
    domain=torus(uv,stretch)
    a=noise(domain,2.4,6,distort)
    b=noise(domain,17,5,distort*.42)
    c=noise(domain,grain,2,.08)
    rgb=add('CombineXYZ')
    for i,channel in enumerate((a,b,c)):arg(rgb,i,channel)
    emit=add('Emission');arg(emit,0,rgb.outputs[0])
    output=add('OutputMaterial');arg(output,0,emit.outputs[0])
    shader=add('BsdfPrincipled')
    bump=add('Bump')
    height=mathop('ADD',mathop('MULTIPLY',a,1.35),mathop('ADD',mathop('MULTIPLY',b,.52),mathop('MULTIPLY',c,.12)))
    arg(bump,'Height',height);arg(bump,'Distance',depth);arg(bump,'Strength',.63);arg(shader,'Normal',bump.outputs[0])
    imnode=add('TexImage')
    for signal in ('EMIT','NORMAL'):
        if signal=='NORMAL':arg(output,0,shader.outputs[0])
        im=bpy.data.images.new(surface+signal,2048,2048,alpha=False,float_buffer=False)
        im.colorspace_settings.name='Non-Color'
        imnode.image=im
        nodes.active=imnode;imnode.select=True
        result=bpy.ops.object.bake(type=signal)
        assert 'FINISHED' in result
        im.filepath_raw=str(cache/(surface+'_'+signal+'.png'))
        im.file_format='PNG';im.save()
        print('ITEMS_BAKE',surface,signal,scene.cycles.device,flush=True)
        imnode.image=None;bpy.data.images.remove(im)
for row in [('Polymer',1.,127,.36,.0042),('Glass',.57,80,2.9,.00072),('Fibre',.37,116,1.4,.009),
            ('Tissue',.45,64,3.8,.019),('Lacquer',1.,65,1.1,.003),('Turned',18.,12,.08,.0023)]:
    bake(*row)

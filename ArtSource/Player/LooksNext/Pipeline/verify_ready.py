import bpy,json,math,hashlib,numpy as np
from pathlib import Path
from mathutils import Vector
r=Path(__file__).parent;proj=Path.cwd();d=r/'Ready';tex=d/'Assets/Textures/Player/LooksNext';out=d/'ArtSource/Player/LooksNext/RustSurvivor_Looks.blend';src=proj/'Assets/Models/Player';fbx=d/'Assets/Models/Player/LooksNext/RustSurvivor_Looks.fbx'
def load(p):
 bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=str(p),use_anim=False)
 rig=next(o for o in bpy.context.scene.objects if o.type=='ARMATURE')
 bones={b.name:list(rig.matrix_world@b.head_local) for b in rig.data.bones}
 def coords(o):return np.array([list(o.matrix_world@v.co) for v in o.data.vertices])
 coords_by={o.name:coords(o) for o in bpy.context.scene.objects if o.type=='MESH'}
 return rig,bones,coords_by
_,a,m=load(src/'RustSurvivor.fbx');rig,b,n=load(fbx)
assert set(a)==set(b)
err=max((Vector(a[k])-Vector(b[k])).length for k in a);assert err<.0002,err
# Blender FBX importer can reorder coincident UV-seam vertices: compare sorted rounded metre-space vertex sets.
for name in ['Body_Mesh','Arms_Mesh','Head_Mesh']:
 X=np.unique(np.round(m[name],5),axis=0);Y=np.unique(np.round(n[name],5),axis=0);assert X.shape==Y.shape,(name,X.shape,Y.shape)
 from mathutils.kdtree import KDTree
 k=KDTree(len(X))
 for i,x in enumerate(X):k.insert(tuple(x),i)
 k.balance();e=max(k.find(tuple(y))[2] for y in Y);assert e<.0002,(name,e)
head=bpy.data.objects['Head_Mesh'];keys=head.data.shape_keys.key_blocks
for k in keys:k.value=0.
pb=rig.pose.bones['Head'];pb.rotation_mode='XYZ';pb.rotation_euler.z=.28;bpy.context.view_layer.update()
def posed():
 dg=bpy.context.evaluated_depsgraph_get();o=head.evaluated_get(dg);mesh=o.to_mesh();a=np.array([list(o.matrix_world@v.co) for v in mesh.vertices]);o.to_mesh_clear();return a
rest=posed();deltas={}
for name in ('FaceWide','FaceNarrow','FaceAdam'):
 keys[name].value=1;bpy.context.view_layer.update();change=np.linalg.norm(posed()-rest,axis=1);assert np.isfinite(change).all() and change.max()>.005
 deltas[name]=float(change.max());keys[name].value=0
for p in tex.glob('*'):
 im=bpy.data.images.load(str(p));assert list(im.size)==[2048,2048],p;bpy.data.images.remove(im)
# Save editable, texture-linked source scene with the actual base material maps packed; variants remain separate atlases.
bpy.ops.wm.open_mainfile(filepath=str(out))
def material(name,col,norm,mask=None):
 m=bpy.data.materials[name];m.use_nodes=True;nt=m.node_tree;nt.nodes.clear();bs=nt.nodes.new('ShaderNodeBsdfPrincipled');ot=nt.nodes.new('ShaderNodeOutputMaterial');nt.links.new(bs.outputs[0],ot.inputs[0]);bs.inputs['Roughness'].default_value=.68;bs.inputs['Specular IOR Level'].default_value=.30
 def img(path,cs):
  n=nt.nodes.new('ShaderNodeTexImage');n.image=bpy.data.images.load(str(path),check_existing=True);n.image.colorspace_settings.name=cs;return n
 n=img(col,'sRGB');nt.links.new(n.outputs['Color'],bs.inputs['Base Color'])
 n=img(norm,'Non-Color');nm=nt.nodes.new('ShaderNodeNormalMap');nm.inputs['Strength'].default_value=1.2;nt.links.new(n.outputs['Color'],nm.inputs['Color']);nt.links.new(nm.outputs[0],bs.inputs['Normal'])
 if mask:
  n=img(mask,'Non-Color');n.image.alpha_mode='CHANNEL_PACKED';sep=nt.nodes.new('ShaderNodeSeparateColor');nt.links.new(n.outputs['Color'],sep.inputs['Color']);nt.links.new(sep.outputs[0],bs.inputs['Metallic']);inv=nt.nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;nt.links.new(n.outputs['Alpha'],inv.inputs[1]);nt.links.new(inv.outputs[0],bs.inputs['Roughness'])
material('Survivor_Head_PBR',tex/'Head_S0_Neutral.jpg',src/'rig_normal.jpg',src/'rig_mask_hdrp.png');material('Survivor_PBR',tex/'Body_S0.jpg',src/'rig_normal.jpg',src/'rig_mask_hdrp.png')
for name in ('Canvas077','Leather077','Hardware077'):
 t=proj/'Assets/Textures/Player/Raw/Tactical077';material(name,t/(name+'_BaseColor.jpg'),t/(name+'_NormalGL.jpg'),t/(name+'_MaskMap.png'))
for im in list(bpy.data.images):
 if not im.users:continue
 if im.source=='FILE' and im.filepath and not im.packed_file:im.pack()
bpy.context.preferences.filepaths.save_version=0;bpy.ops.wm.save_as_mainfile(filepath=str(out),compress=True)
rep={'maxBoneHeadRestDeltaMeters':err,'morphMaxPosedDisplacementMeters':deltas,'texturesAllNative2K':True,'geometryMetersChecked':True}
(r/'ReadyProof.json').write_text(json.dumps(rep,indent=2));print('LOOKS_PROOF',json.dumps(rep))

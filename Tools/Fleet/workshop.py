"""Run via Blender MCP or blender -b --factory-startup -P Tools/Fleet/workshop.py."""
import bpy,runpy
from pathlib import Path
src=Path(__file__).resolve().parent
fleet=runpy.run_path(str(src/'model.py'))
root=src.parents[1]
textures=root/'Assets/Textures/Vehicles'
palette='Mustard Verdigris Cobalt Gunmetal Olive Ivory OxBlood'.split()
materials={}
def material(tag,i):
    if tag=='Paint':tag=palette[i]
    if tag in materials:return materials[tag]
    m=bpy.data.materials.new('MAT_S17_'+tag);materials[tag]=m
    m.use_nodes=True;nodes=m.node_tree.nodes;links=m.node_tree.links
    bs=next(n for n in nodes if n.type=='BSDF_PRINCIPLED')
    def tex(filename,x,y,data=False):
        a=nodes.new("ShaderNodeTexImage")
        a.location=(x,y);a.image=bpy.data.images.load(str(textures/filename),check_existing=False)
        if data:a.image.colorspace_settings.name='Non-Color'
        return a
    if tag=='Signal':tag='Mustard'
    if tag in ['Lamp','Reflector','Stop']:
        bs.inputs['Base Color'].default_value=(.85,.024,.009,1) if tag=='Stop' else (.83,.72,.51,1)
        bs.inputs['Metallic'].default_value=.75
        bs.inputs['Roughness'].default_value=.24
        return m
    kind={'Frame':'Steel','Solar':'Glass','Instrument':'Glass','Rubber':'Tire'}.get(tag,tag)
    mask='Paint' if kind in palette else kind
    albedo={'Canvas':'denim_fabric_Diffuse.jpg','Rubber':'rubber_tiles_Diffuse.jpg','Rust':'rusty_metal_04_Diffuse.jpg','Glass':'Glass.png'}.get(kind,kind+'.png')
    normal={'Tire':'rubber_tiles_nor_gl.jpg','Canvas':'denim_fabric_nor_gl.jpg','Rubber':'rubber_tiles_nor_gl.jpg','Steel':'rusty_metal_04_nor_gl.jpg','Rust':'rusty_metal_04_nor_gl.jpg'}.get(mask,mask+'_Normal.png')
    if tag=='Instrument':albedo='Instrument.png'
    base=tex(albedo,-960,520)
    mul=nodes.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY';mul.location=(-380,600)
    factor={'Frame':.06,'Solar':.15,'Canvas':.12,'Rubber':.89}.get(tag,1)
    mul.inputs[0].default_value=1;mul.inputs[2].default_value=(factor,factor,factor,1)
    links.new(base.outputs[0],mul.inputs[1]);links.new(mul.outputs[0],bs.inputs['Base Color'])
    n=tex(normal,-960,-160,True);nm=nodes.new('ShaderNodeNormalMap');nm.location=(-380,-280)
    nm.inputs['Strength'].default_value=.6
    links.new(n.outputs[0],nm.inputs['Color']);links.new(nm.outputs[0],bs.inputs['Normal'])
    packed=tex(mask+'_Mask.png',-960,180,True);packed.image.alpha_mode='CHANNEL_PACKED'
    split=nodes.new('ShaderNodeSeparateColor');split.location=(-400,310)
    links.new(packed.outputs[0],split.inputs[0]);links.new(split.outputs[0],bs.inputs['Metallic'])
    inv=nodes.new('ShaderNodeMath');inv.operation='SUBTRACT';inv.inputs[0].default_value=1;inv.location=(-390,70)
    links.new(packed.outputs['Alpha'],inv.inputs[1]);links.new(inv.outputs[0],bs.inputs['Roughness'])
    if tag=='Glass':
        bs.inputs['Transmission Weight'].default_value=.75
        bs.inputs['IOR'].default_value=1.51
    return m
scene=bpy.data.scenes.new("Sector17 Fleet • II")
original=bpy.context.window.scene
try:
    bpy.context.window.scene=scene
    for i,name in enumerate(fleet['names']):
        group=bpy.data.objects.new('GT_Rust_'+name,None);scene.collection.objects.link(group)
        group.location.x=(i-3)*3.81
        for obj in fleet['build'](i,True):
            obj.parent=group;obj.name='GT_'+name+'_'+obj.name.split('.')[0]
            for slot in obj.material_slots:
                slot.material=material(slot.material.name.split('.')[0].replace('Fleet_',''),i)
    bpy.data.libraries.write(str(root/'ArtSource/AssetPipeline/FleetWorkshop.blend'),{scene},path_remap='RELATIVE_ALL',compress=True)
finally:
    bpy.context.window.scene=original
print(len(scene.objects),original.name)

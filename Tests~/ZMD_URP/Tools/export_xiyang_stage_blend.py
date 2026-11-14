"""Export only the Scene collection's floor/backdrop from the supplied XIYAG blend.

Run Blender --background --disable-autoexec SOURCE.blend --python this.py -- OUTPUT_DIR.
The source blend is never saved. Goo shader graphs are recorded, not advertised as FBX-converted materials.
"""
import bpy
import hashlib
import json
import math
import re
import shutil
import sys
from pathlib import Path
from mathutils import Vector

out = Path(sys.argv[sys.argv.index('--') + 1])
out.mkdir(parents=True, exist_ok=True)
textures = out / 'Textures'
textures.mkdir(exist_ok=True)
source = Path(bpy.data.filepath)
source_hash = hashlib.sha256(source.read_bytes()).hexdigest()

def value(x):
    if isinstance(x, (str, int, float, bool)) or x is None:
        return x
    if isinstance(x, bpy.types.ID):
        return {'id': x.name, 'type': x.bl_rna.identifier}
    try:
        return [value(y) for y in x]
    except TypeError:
        return str(x)

def mat(x):
    return [list(row) for row in x]

def node_record(n):
    row = dict(name=n.name, type=n.bl_idname, label=n.label,
               inputs=[dict(index=i, name=s.name, linked=s.is_linked,
                            default=value(s.default_value) if hasattr(s, 'default_value') else None)
                       for i, s in enumerate(n.inputs)],
               outputs=[dict(index=i, name=s.name, linked=s.is_linked,
                             default=value(s.default_value) if hasattr(s, 'default_value') else None)
                        for i, s in enumerate(n.outputs)])
    for key in ['operation', 'blend_type', 'data_type', 'vector_type', 'attribute_name',
                'uv_map', 'projection', 'interpolation', 'extension', 'mapping',
                'use_clamp', 'clamp_factor', 'clamp_result']:
        if hasattr(n, key):
            row[key] = value(getattr(n, key))
    if hasattr(n, 'image') and n.image:
        row['image'] = n.image.name
    if hasattr(n, 'node_tree') and n.node_tree:
        row['group'] = n.node_tree.name
    if hasattr(n, 'color_ramp'):
        row['color_ramp'] = dict(interpolation=n.color_ramp.interpolation,
                                 color_mode=n.color_ramp.color_mode,
                                 elements=[dict(position=e.position, color=list(e.color)) for e in n.color_ramp.elements])
    return row

trees = {}
images = {}
def tree_record(tree, tree_key):
    if tree is None or tree_key in trees:
        return
    trees[tree_key] = dict(source_name=tree.name,nodes=[node_record(n) for n in tree.nodes],
                            links=[dict(source=l.from_node.name, source_socket=l.from_socket.name,
                                        source_index=list(l.from_node.outputs).index(l.from_socket),
                                        target=l.to_node.name, target_socket=l.to_socket.name,
                                        target_index=list(l.to_node.inputs).index(l.to_socket)) for l in tree.links])
    for node in tree.nodes:
        if hasattr(node, 'image') and node.image:
            images[node.image.name] = node.image
        if hasattr(node, 'node_tree') and node.node_tree:
            tree_record(node.node_tree, 'Group:' + node.node_tree.name)

stage = bpy.data.collections.get('Scene')
if not stage:
    raise RuntimeError('Expected audited Scene collection not found.')
sources = [o for o in stage.all_objects if o.type == 'MESH']
if {o.name for o in sources} != {'柱体', '球体.001'}:
    raise RuntimeError('Stage mesh allowlist changed; inspect audit before exporting.')

for obj in sources:
    for modifier in obj.modifiers:
        if hasattr(modifier, 'node_group') and modifier.node_group:
            tree_record(modifier.node_group, 'Geometry:' + modifier.node_group.name)
    for material in obj.data.materials:
        if material and material.use_nodes:
            tree_record(material.node_tree, 'Material:' + material.name)
world = bpy.context.scene.world
if world and world.use_nodes:
    # Record world graph plus connected group; Rain is a disconnected render experiment.
    tree_record(world.node_tree, 'World:' + world.name)

image_exports = []
aliases = {
    '1.png.001': 'GroundPattern.png',
    'T_hdri_003_Front_equi.png': 'EndfieldEnvironment003.png',
    'T_reflectionprobe_envdefault0_4_Front_equi.png': 'EndfieldReflectionDefault0.png',
    'T_reflectionprobe_envdefault4_Front_equi.png': 'EndfieldReflectionDefault4.png',
    'kloppenheim_04_1k.hdr': 'Kloppenheim04.hdr'
}
for name, img in sorted(images.items()):
    resolved = Path(bpy.path.abspath(img.filepath, library=img.library))
    filename = aliases.get(name, re.sub(r'[^A-Za-z0-9._-]', '_', name))
    destination = textures / filename
    if img.packed_file:
        payload = bytes(img.packed_file.data)
        destination.write_bytes(payload)
        method = 'packed_bytes_exact'
    elif resolved.is_file():
        shutil.copyfile(resolved, destination)
        method = 'external_copy_exact'
    else:
        image_exports.append(dict(image=name, missing=True, source=str(resolved)))
        continue
    image_exports.append(dict(image=name, path=str(destination.relative_to(out)).replace('\\', '/'),
                               method=method, bytes=destination.stat().st_size,
                               sha256=hashlib.sha256(destination.read_bytes()).hexdigest(),
                               source_path=img.filepath, size=list(img.size), colorspace=img.colorspace_settings.name,
                               alpha_mode=img.alpha_mode))

selected=[]
export_objects=[]
mapping={'柱体':'Endfield_UI_Ground', '球体.001':'Endfield_UI_Backdrop'}
depsgraph=bpy.context.evaluated_depsgraph_get()
for original in sources:
    evaluated=original.evaluated_get(depsgraph)
    mesh=bpy.data.meshes.new_from_object(evaluated, preserve_all_data_layers=True, depsgraph=depsgraph)
    mesh.name=mapping[original.name]+'_Mesh'
    obj=bpy.data.objects.new(mapping[original.name],mesh)
    bpy.context.scene.collection.objects.link(obj)
    obj.matrix_world=original.matrix_world.copy()
    export_objects.append(obj)
    selected.append(dict(source=original.name, exported=obj.name, vertices=len(mesh.vertices), polygons=len(mesh.polygons),
                          material_slots=[m.name if m else None for m in mesh.materials],
                          matrix_world_blender=mat(original.matrix_world),
                          source_modifiers=[dict(name=m.name,type=m.type) for m in original.modifiers],
                          modifiers_baked=True))

bpy.ops.object.select_all(action='DESELECT')
for obj in export_objects:
    obj.select_set(True)
bpy.context.view_layer.objects.active=export_objects[0]
fbx=out/'EndfieldUIStage.fbx'
bpy.ops.export_scene.fbx(filepath=str(fbx),use_selection=True,object_types={'MESH'},
                         use_mesh_modifiers=False,add_leaf_bones=False,bake_anim=False,
                         axis_forward='-Z',axis_up='Y',apply_unit_scale=True,
                         use_space_transform=True,global_scale=1.0,path_mode='AUTO',embed_textures=False)

camera_records=[]
for obj in bpy.data.objects:
    if obj.type=='CAMERA':
        camera_records.append(dict(name=obj.name,active=bpy.context.scene.camera==obj,
                                   matrix_world_blender=mat(obj.matrix_world),lens_mm=obj.data.lens,
                                   sensor_width_mm=obj.data.sensor_width,sensor_height_mm=obj.data.sensor_height,
                                   sensor_fit=obj.data.sensor_fit,angle_x=obj.data.angle_x,angle_y=obj.data.angle_y,
                                   clip_start=obj.data.clip_start,clip_end=obj.data.clip_end,
                                   shift_x=obj.data.shift_x,shift_y=obj.data.shift_y,
                                   source_render_view_frame_local=[list(v) for v in obj.data.view_frame(scene=bpy.context.scene)],
                                   source_render_vertical_fov_deg=2*math.degrees(math.atan(max(abs(v.y/v.z) for v in obj.data.view_frame(scene=bpy.context.scene)))),
                                   source_render_horizontal_fov_deg=2*math.degrees(math.atan(max(abs(v.x/v.z) for v in obj.data.view_frame(scene=bpy.context.scene))))))
light_records=[dict(name=obj.name,type=obj.data.type,color=list(obj.data.color),energy=obj.data.energy,
                    matrix_world_blender=mat(obj.matrix_world)) for obj in bpy.data.objects if obj.type=='LIGHT']
ground_z=min((original.matrix_world@Vector(corner)).z for original in sources if original.name=='柱体' for corner in original.bound_box)
view=bpy.context.scene.view_settings
view_record=dict(transform=view.view_transform,look=view.look,exposure=view.exposure,gamma=view.gamma,
                 use_curve_mapping=view.use_curve_mapping,
                 curve_mapping=dict(black_level=list(view.curve_mapping.black_level),white_level=list(view.curve_mapping.white_level),
                                    curves=[dict(points=[dict(location=list(p.location),handle_type=p.handle_type) for p in c.points]) for c in view.curve_mapping.curves]) if view.curve_mapping else None)
report=dict(schema='zmd-xiyang-stage-export-v1',source=str(source),source_sha256=source_hash,
            blender=bpy.app.version_string,fbx=fbx.name,fbx_sha256=hashlib.sha256(fbx.read_bytes()).hexdigest(),
            author='新杨XIYAG',notice='Local derivative only. Credit the original developer; source notice forbids sale. No source game or blend assets are included in the UPM package.',
            source_blend_saved=False,objects=selected,images=image_exports,node_trees=trees,
            cameras=camera_records,lights=light_records,
            world=world.name if world else None,view=view_record,
            display=dict(display_device=bpy.context.scene.display_settings.display_device,
                         sequencer_colorspace=bpy.context.scene.sequencer_colorspace_settings.name),
            ground_world_height_blender_z=ground_z,recommended_unity_stage_root_y=-ground_z,
            coordinates='FBX export -Z forward / Y up. Blender world (x,y,z) corresponds to Unity stage (x,z,-y); confirm imported basis before applying camera matrices.',
            material_conversion='FBX keeps mesh/material slots; Goo shaders are NOT converted. Rebuild ground pattern/gradient and dome gradient from recorded node graphs. Shader Info NodeUndefined is a Goo dependency.',
            excluded=dict(character_collection='集合 4',character='chr_0022_bounda_uimodel',
                          lights_exported=False,cameras_exported=False,rain_implemented=False),
            unresolved=[dict(tree=name,node=node['name'],type=node['type']) for name,tree in trees.items() for node in tree['nodes'] if node['type']=='NodeUndefined'])
(out/'stage-export.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
(out/'README.txt').write_text('XIYAG Endfield UI stage export\n\nOnly Scene/柱体 (ground) and Scene/球体.001 (backdrop) are exported.\nOriginal developer: 新杨XIYAG. Credit required; sale prohibited by the supplied RM notice.\nSource blend was opened with auto-execution disabled and was not saved.\nFBX materials do not implement Goo shader nodes. See stage-export.json for source graphs, cameras, lights, texture provenance and conversion limits.\nKeep these third-party assets out of the UPM package and Git.\n',encoding='utf-8')
assert hashlib.sha256(source.read_bytes()).hexdigest()==source_hash, 'Source blend changed during read-only export.'
print('STAGE_EXPORT',json.dumps(dict(fbx=str(fbx),objects=selected,images=len(image_exports),
                                    recommended_unity_stage_root_y=-ground_z,
                                    unresolved_goo_nodes=len(report['unresolved'])),ensure_ascii=False))

"""Read-only scene audit. Run Blender --background --disable-autoexec source.blend --python this.py -- report.json."""
import bpy
import hashlib
import json
import math
import sys
from pathlib import Path

output = Path(sys.argv[sys.argv.index('--') + 1])
source = Path(bpy.data.filepath)

def seq(value):
    return [float(x) for x in value]

def matrix(value):
    return [seq(row) for row in value]

def image_info(img):
    resolved = bpy.path.abspath(img.filepath, library=img.library)
    packed_count = len(img.packed_files) if hasattr(img, 'packed_files') else int(img.packed_file is not None)
    return dict(name=img.name, filepath=img.filepath, resolved=resolved,
                exists=Path(resolved).is_file(), packed=packed_count,
                size=list(img.size), source=img.source, colorspace=img.colorspace_settings.name,
                users=img.users, alpha_mode=img.alpha_mode, file_format=img.file_format)

def node_info(node):
    data = dict(name=node.name, type=node.bl_idname, label=node.label)
    if hasattr(node, 'image') and node.image:
        data['image'] = node.image.name
    if hasattr(node, 'node_tree') and node.node_tree:
        data['group'] = node.node_tree.name
    if node.bl_idname in {'ShaderNodeBsdfPrincipled','ShaderNodeEmission','ShaderNodeBackground'}:
        data['inputs'] = {p.name: seq(p.default_value) if hasattr(p.default_value, '__len__') else p.default_value
                          for p in node.inputs if hasattr(p, 'default_value') and not p.is_linked
                          and isinstance(p.default_value, (int,float)) or hasattr(p, 'default_value')
                          and not p.is_linked and hasattr(p.default_value, '__len__')}
    return data

materials = []
for mat in bpy.data.materials:
    materials.append(dict(name=mat.name, diffuse=seq(mat.diffuse_color), use_nodes=mat.use_nodes,
                          nodes=[node_info(n) for n in mat.node_tree.nodes] if mat.use_nodes else [],
                          links=[dict(source=n.from_node.name, source_socket=n.from_socket.name,
                                      target=n.to_node.name, target_socket=n.to_socket.name)
                                 for n in mat.node_tree.links] if mat.use_nodes else []))

objects = []
for obj in bpy.data.objects:
    row = dict(name=obj.name, type=obj.type, parent=obj.parent.name if obj.parent else None,
               collections=[c.name for c in obj.users_collection], hide_render=obj.hide_render,
               hide_viewport=obj.hide_viewport, hide_get=obj.hide_get(), matrix_world=matrix(obj.matrix_world),
               scale=seq(obj.scale), location=seq(obj.location), rotation_euler=seq(obj.rotation_euler),
               modifiers=[dict(name=m.name,type=m.type,show_render=m.show_render,
                               target=m.object.name if hasattr(m,'object') and m.object else None,
                               group=m.node_group.name if hasattr(m,'node_group') and m.node_group else None)
                          for m in obj.modifiers])
    if obj.type == 'MESH':
        row.update(vertices=len(obj.data.vertices), polygons=len(obj.data.polygons),
                   materials=[m.name if m else None for m in obj.data.materials],
                   vertex_groups=len(obj.vertex_groups),
                   uv_layers=[u.name for u in obj.data.uv_layers],
                   bounds=[seq(obj.matrix_world @ __import__('mathutils').Vector(v)) for v in obj.bound_box])
    if obj.type == 'CAMERA':
        row.update(lens=obj.data.lens,type_camera=obj.data.type,ortho_scale=obj.data.ortho_scale,
                   clip_start=obj.data.clip_start,clip_end=obj.data.clip_end,
                   shift_x=obj.data.shift_x,shift_y=obj.data.shift_y)
    if obj.type == 'LIGHT':
        row.update(light_type=obj.data.type,energy=obj.data.energy,color=seq(obj.data.color))
    objects.append(row)

scene = bpy.context.scene
world = scene.world
report = dict(schema='zmd-xiyang-stage-audit-v1',source=str(source),
              sha256=hashlib.sha256(source.read_bytes()).hexdigest(),blender=bpy.app.version_string,
              scene=scene.name,active_camera=scene.camera.name if scene.camera else None,
              render=dict(engine=scene.render.engine,resolution_x=scene.render.resolution_x,
                          resolution_y=scene.render.resolution_y,resolution_percentage=scene.render.resolution_percentage,
                          fps=scene.render.fps,frame_start=scene.frame_start,frame_end=scene.frame_end),
              view=dict(transform=scene.view_settings.view_transform,look=scene.view_settings.look,
                        exposure=scene.view_settings.exposure,gamma=scene.view_settings.gamma),
              collections=[dict(name=c.name,objects=[o.name for o in c.objects],children=[ch.name for ch in c.children],
                                hide_render=c.hide_render,hide_viewport=c.hide_viewport) for c in bpy.data.collections],
              objects=objects,materials=materials,images=[image_info(i) for i in bpy.data.images],
              world=dict(name=world.name,color=seq(world.color),nodes=[node_info(n) for n in world.node_tree.nodes]
                         if world.use_nodes else [],links=[dict(source=n.from_node.name,source_socket=n.from_socket.name,
                                                               target=n.to_node.name,target_socket=n.to_socket.name)
                                                           for n in world.node_tree.links] if world.use_nodes else []) if world else None)
output.parent.mkdir(parents=True,exist_ok=True)
output.write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print('STAGE_AUDIT',json.dumps(dict(output=str(output),objects=len(objects),meshes=sum(o['type']=='MESH' for o in objects),
                                   images=len(report['images']),packed_images=sum(i['packed']>0 for i in report['images']),
                                   missing_external=[i['name'] for i in report['images'] if not i['exists'] and not i['packed']]
                                   ),ensure_ascii=False))

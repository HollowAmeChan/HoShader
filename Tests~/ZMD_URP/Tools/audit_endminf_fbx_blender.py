"""Blender read-only FBX skeleton/action audit; run with --background --factory-startup."""
import bpy
import json
import sys
from pathlib import Path
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:]
source = Path(args[0])
output = Path(args[1])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=str(source), use_anim=True)
armatures = [o for o in bpy.data.objects if o.type == 'ARMATURE']
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
points = [o.matrix_world @ Vector(corner) for o in meshes for corner in o.bound_box]
actions = []
for action in bpy.data.actions:
    channels = []
    if hasattr(action, 'fcurves'):
        channels = list(action.fcurves)
    else:
        for layer in action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags:
                    channels.extend(bag.fcurves)
    actions.append(dict(name=action.name, frame_range=list(action.frame_range), channels=len(channels),
                        keyframes=sum(len(c.keyframe_points) for c in channels),
                        bone_names=sorted(set(c.data_path.split('"')[1] for c in channels if c.data_path.startswith('pose.bones["')))))
report = dict(schema='zmd-endminf-blender-fbx-audit-v1', source=str(source), blender=bpy.app.version_string,
              armatures=[dict(name=o.name, bones=[dict(name=b.name, parent=b.parent.name if b.parent else None) for b in o.data.bones]) for o in armatures],
              meshes=[dict(name=o.name, vertices=len(o.data.vertices), polygons=len(o.data.polygons),
                           materials=[s.name for s in o.material_slots],
                           world_bounds=dict(min=[min((o.matrix_world @ Vector(c))[i] for c in o.bound_box) for i in range(3)],
                                             max=[max((o.matrix_world @ Vector(c))[i] for c in o.bound_box) for i in range(3)]),
                           weighted_groups=sorted({o.vertex_groups[g.group].name for v in o.data.vertices for g in v.groups if g.weight > .0001}),
                           uv_layers=[l.name for l in o.data.uv_layers],
                           vertex_colors=[a.name for a in o.data.color_attributes],
                           armature_modifiers=[m.object.name if m.object else None for m in o.modifiers if m.type=='ARMATURE']) for o in meshes],
              actions=actions,
              bounds=dict(min=[min(p[i] for p in points) for i in range(3)],max=[max(p[i] for p in points) for i in range(3)]) if points else None)
output.parent.mkdir(parents=True, exist_ok=True)
output.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
print('ZMD_FBX_AUDIT', json.dumps(dict(output=str(output), armatures=len(armatures), meshes=len(meshes),actions=len(actions))))

"""Blender 4.5 background adapter. Motion-only FBX with a rest armature and one sampled action."""
import argparse
from pathlib import Path
import struct
import sys
import numpy as np


def read_take(path):
    with path.open("rb") as stream:
        if stream.read(8) != b"HOTAKE01":
            raise ValueError("Expected a HoLive motion take")
        n, frames, fps = struct.unpack("<iif", stream.read(12))
        if not 1 <= n <= 8192 or frames < 2 or not 0 < fps <= 500:
            raise ValueError("Invalid take dimensions")
        names, parents, rest = [], [], []
        for j in range(n):
            length, = struct.unpack("<i", stream.read(4))
            if not 1 <= length <= 63:
                raise ValueError(f"Bone {j} name exceeds Blender's 63-byte limit or is empty")
            names.append(stream.read(length).decode("utf-8"))
            parent, *values = struct.unpack("<i7f", stream.read(32))
            parents.append(parent)
            rest.append(values)
        if len(set(names)) != n or any(p < -1 or p >= n for p in parents):
            raise ValueError("Ambiguous or missing joint")
        for i in range(n):
            seen = set()
            while i != -1:
                if i in seen:
                    raise ValueError("Cyclic joint hierarchy")
                seen.add(i)
                i = parents[i]
        if path.stat().st_size - stream.tell() != n * frames * 28:
            raise ValueError("Truncated or incompatible take")
        samples = np.fromfile(stream, "<f4").reshape(frames, n, 7)
    world = np.concatenate((np.array(rest, dtype=np.float32)[None], samples))
    if not np.isfinite(world).all() or np.any(np.abs(np.linalg.norm(world[:, :, 3:], axis=-1)-1) > .001):
        raise ValueError("Invalid world pose")
    # Coordinate reflection from Unity to the FBX Y-up file basis.
    world *= np.array([-1, 1, 1, 1, -1, -1, 1], dtype=np.float32)
    return names, parents, fps, world


def rot(q):
    q = q.astype(float)
    q /= np.linalg.norm(q, axis=-1, keepdims=True)
    x, y, z, w = q.T
    return np.stack((1-2*(y*y+z*z), 2*(x*y-z*w), 2*(x*z+y*w),
                     2*(x*y+z*w), 1-2*(x*x+z*z), 2*(y*z-x*w),
                     2*(x*z-y*w), 2*(y*z+x*w), 1-2*(x*x+y*y)), axis=1).reshape(-1, 3, 3)


def curve(action, path, index, data, group):
    import bpy
    channel = action.fcurves.new(path, index=index, action_group=group)
    channel.keyframe_points.add(len(data))
    xy = np.column_stack([np.arange(-1, len(data)-1), data]).astype(np.float32)
    channel.keyframe_points.foreach_set("co", xy.ravel())
    linear = bpy.types.Keyframe.bl_rna.properties["interpolation"].enum_items["LINEAR"].value
    channel.keyframe_points.foreach_set("interpolation", np.full(len(data), linear, np.int32))
    channel.update()


def export(path, destination):
    import bpy
    from mathutils import Matrix, Vector
    if not bpy.app.background or bpy.data.filepath:
        raise RuntimeError("Use a fresh Blender 4.5 background process with --factory-startup")
    if destination.exists() or destination.suffix.lower() != ".fbx":
        raise ValueError("Supply a new .fbx output")
    names, parents, fps, world = read_take(path)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = max(1, round(fps))
    scene.render.fps_base = scene.render.fps / fps
    scene.frame_start, scene.frame_end = 0, len(world)-2
    arm = bpy.data.armatures.new("HoLiveRig")
    ob = bpy.data.objects.new("HoLiveArmature", arm)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    pos = world[0, :, :3].astype(float)
    rotation = rot(world[0, :, 3:])
    bpy.ops.object.mode_set(mode="EDIT")
    bones = [arm.edit_bones.new(name) for name in names]
    for j, bone in enumerate(bones):
        if bone.name != names[j]:
            raise ValueError("Unrepresentable bone name " + names[j])
        if parents[j] >= 0:
            bone.parent = bones[parents[j]]
        children = [i for i, p in enumerate(parents) if p == j]
        length = min((np.linalg.norm(pos[k]-pos[j]) for k in children), default=.025)
        bone.head = Vector(pos[j])
        bone.tail = Vector(pos[j] + rotation[j, :, 1] * max(length, .005))
        bone.align_roll(Vector(rotation[j, :, 2]))
        bone.use_connect = False
    bpy.ops.object.mode_set(mode="OBJECT")
    action = bpy.data.actions.new(destination.stem)
    for j, name in enumerate(names):
        parent = parents[j]
        bone = ob.pose.bones[name]
        bone.rotation_mode = "QUATERNION"
        bind = np.asarray(arm.bones[name].matrix_local, dtype=float)
        parent_inv = np.eye(4) if parent == -1 else np.linalg.inv(
            np.asarray(arm.bones[names[parent]].matrix_local, dtype=float))
        inverse = np.linalg.inv(parent_inv @ bind)
        local = world[:, j, :3].astype(float)
        basis = rot(world[:, j, 3:])
        if parent != -1:
            inv = rot(world[:, parent, 3:]).transpose(0, 2, 1)
            local = (inv @ (local-world[:, parent, :3])[:, :, None])[:, :, 0]
            basis = inv @ basis
        loc = local @ inverse[:3, :3].T + inverse[:3, 3]
        q = np.array([Matrix(m).to_quaternion()[:] for m in inverse[:3, :3] @ basis])
        q[1:] *= np.cumprod(np.where((q[1:]*q[:-1]).sum(1) < 0, -1., 1.))[:, None]
        loc[0] = 0
        q[0] = (1, 0, 0, 0)
        for i in range(3):
            curve(action, bone.path_from_id("location"), i, loc[:, i], name)
        for i in range(4):
            curve(action, bone.path_from_id("rotation_quaternion"), i, q[:, i], name)
    ob.animation_data_create().action = action
    # The bind key lives outside the take. Export only frame 0 through the last observation.
    scene.frame_set(-1)
    bpy.context.view_layer.update()
    result = bpy.ops.export_scene.fbx(filepath=str(destination), use_selection=True, object_types={"ARMATURE"},
        axis_forward="-Z", axis_up="Y", global_scale=1., apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        use_space_transform=False, bake_space_transform=False, armature_nodetype="NULL", use_armature_deform_only=True,
        primary_bone_axis="Y", secondary_bone_axis="X", add_leaf_bones=False, bake_anim=True,
        bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=False,
        bake_anim_force_startend_keying=True, bake_anim_step=1., bake_anim_simplify_factor=0., use_custom_props=False,
        path_mode="STRIP")
    if "FINISHED" not in result or not destination.exists():
        raise RuntimeError("FBX export failed")
    print(f"HoLive FBX {destination.name}: {len(names)} joints, {len(world)-1} frames, {fps:.6g} fps")


if __name__ == "__main__":
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("input", type=Path, nargs="+")
    p.add_argument("--out", type=Path, help="For a single take. Defaults to the input path with .fbx extension.")
    args = p.parse_args(sys.argv[sys.argv.index("--")+1:])
    if args.out and len(args.input) != 1:
        raise ValueError("Use --out only for a single take")
    for item in args.input:
        export(item.resolve(), (args.out or item.with_suffix(".fbx")).resolve())

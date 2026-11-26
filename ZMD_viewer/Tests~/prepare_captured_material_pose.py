"""Export capture 2 material-validation poses for the existing Viewer project.

Usage: python -B ZMD_viewer/Tests~/prepare_captured_material_pose.py --unpack-root D:/ZMD_unpack
Generated evidence lives in the Viewer's ignored TestResults directory.
"""

import argparse
from hashlib import sha256
import json
import math
from pathlib import Path
import re
import struct
import sys


PROFILES = (
    ("chr_0017_yvonne", "yvonne", "yvonne", "031414", 79, {
        "body_01": (71,), "iris_01": (72,), "face_01": (74,), "cloth_02": (75,),
        "cloth_04": (76,), "hair_01": (79, 98, 99), "eyeshadow_01": (93, 94),
        "hairshadow_01": (95, 96),
    }, {73: "Brow uses the pre-skinned vertex stream.",
        77: "Cloth01 capture and local LOD0 have different vertex and index counts.",
        78: "No matching original LOD0 mesh in the local manifest.",
        100: "Cloth03 capture and local LOD0 have different position and triangle multisets."}),
    ("chr_0016_laevat", "laevat", "laevatain", "030231", 67, {
        "cloth_04": (59,), "body_01": (60,), "iris_01": (61,), "face_01": (63,),
        "cloth_05": (64,), "cloth_02": (65,), "cloth_01": (66,), "hair_01": (67, 84, 85),
        "eyeshadow_01": (81, 82), "hairshadow_01": (86, 87), "cloth_03": (88,),
    }, {62: "Brow uses the pre-skinned vertex stream."}),
)
VIEWER_RESULTS = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/TestResults"


def check(condition, message):
    if not condition:
        raise ValueError(message)


def read_range(path, offset, length):
    with path.open("rb") as stream:
        stream.seek(offset)
        data = stream.read(length)
    check(len(data) == length, f"Short buffer {path} at {offset}+{length}")
    return data


def source_data(proof):
    data = Path(proof["path"]).read_bytes()
    check(len(data) == proof["bytes"] and sha256(data).hexdigest() == proof["sha256"].lower(),
          f"Source stream hash or size changed: {proof['path']}")
    return data


def floats(data):
    values = struct.unpack(f"<{len(data) // 4}f", data)
    check(all(map(math.isfinite, values)), "Non-finite capture matrix")
    return values


def vector_length(vector):
    return math.sqrt(sum(value * value for value in vector))


def cb_window(action, files, stage, slot, start, length):
    binding, = [item for item in action["constantBuffers"] if (item["stage"], item["slot"]) == (stage, slot)]
    path = files[f"{stage}-cb{slot}", "buf"]
    check(f"={binding['resourceHash']}-" in path.name, f"Log CB hash differs: {path}")
    check(start + length <= binding["numConstants"] * 16, f"CB window is too short: {path}")
    return read_range(path, binding["firstConstant"] * 16 + start, length)


def inspect_camera(action, files):
    data = cb_window(action, files, "vs", 0, 0, 45 * 16)
    inverse_view = floats(data[4 * 16:8 * 16])
    clip = floats(data[32 * 16:36 * 16])
    position = floats(data[44 * 16:45 * 16])[:3]
    up = inverse_view[4:7]
    forward = tuple(-value for value in inverse_view[8:11])
    check(inverse_view[12:15] == position and abs(vector_length(up) - 1) < 1e-5
          and abs(vector_length(forward) - 1) < 1e-5
          and max(abs(clip[4 * i + 3] - forward[i]) for i in range(3)) < 1e-5,
          "Camera view and projection do not describe the same rigid camera")
    sx, sy = (vector_length(clip[i:12:4]) for i in (0, 1))
    aspect = sy / sx
    description = files["o0", "dsc"].read_text(encoding="utf-8-sig")
    dimensions = re.search(r"\bwidth=(\d+) height=(\d+)\b", description)
    check(dimensions is not None, "Missing captured color target dimensions")
    width, height = map(int, dimensions.groups())
    check(abs(aspect - width / height) < 1e-5, "Color target aspect differs from camera projection")
    _, near, far, _ = floats(cb_window(action, files, "ps", 1, 3 * 16, 16))
    check(0 < near < far and abs(near * far / (far - near) - clip[14]) < 1e-6,
          "Clip planes disagree with camera projection")
    return {"sourcePosition": position, "sourceForward": forward, "sourceUp": up,
            "verticalFovDegrees": math.degrees(2 * math.atan(1 / sy)), "aspect": aspect,
            "width": width, "height": height, "near": near, "far": far,
            "inverseViewColumns": inverse_view, "cameraRelativeToClipColumns": clip}


def input_layout(path):
    with path.open(encoding="utf-8-sig") as stream:
        lines = []
        for line in stream:
            if not line.strip():
                break
            lines.append(line)
    fields = {name: int(value) for name, value in re.findall(r"^([^:\r\n]+): (\d+)\s*$", "".join(lines), re.M)}
    elements = dict((name, (fmt, int(slot), int(offset))) for name, fmt, slot, offset in re.findall(
        r"SemanticName: (POSITION|BLENDWEIGHTS|BLENDINDICES)\n  SemanticIndex: 0\n  Format: (\S+)\n"
        r"  InputSlot: (\d+)\n  AlignedByteOffset: (\d+)", "".join(lines)))
    return fields, elements, "".join(lines)


def verify_geometry(action, files, mesh):
    draw = action["arguments"]
    check(draw.get("InstanceCount", 1) == 1 and draw.get("StartInstanceLocation", 0) == 0
          and draw.get("BaseVertexLocation", 0) == 0, "Require a single unshifted indexed draw")
    count = draw.get("IndexCountPerInstance", draw.get("IndexCount"))
    vb, layout, _ = input_layout(files["vb0", "txt"])
    ib, _, ib_description = input_layout(files["ib", "txt"])
    submesh, = mesh["submeshes"]
    vertices = mesh["vertexCount"]
    check(vb["vertex count"] == vertices and count == submesh["indexCount"],
          f"Local/captured POSITION or index count differs for {mesh['name']}")
    check(vb["first vertex"] == 0 and submesh["baseVertex"] == 0
          and vb["stride"] == 16 and layout.get("POSITION") == ("R32G32B32_FLOAT", 0, 0),
          f"Unsupported position layout for {mesh['name']}")
    original_positions = source_data(mesh["positions"])
    capture_vertices = read_range(files["vb0", "buf"], vb.get("byte offset", 0), vertices * 16)
    check(original_positions == b"".join(capture_vertices[i:i + 12] for i in range(0, len(capture_vertices), 16)),
          f"Captured POSITION is not byte-identical to {mesh['name']}")
    formats = {"DXGI_FORMAT_R16_UINT": ("H", 2), "DXGI_FORMAT_R32_UINT": ("I", 4)}
    index_format, = re.findall(r"^format: (\S+)", ib_description, re.M)
    index_code, width = formats[index_format]
    offset = ib.get("byte offset", 0) + width * draw.get("StartIndexLocation", 0)
    original_indices = source_data(mesh["indices"])
    captured_indices = read_range(files["ib", "buf"], offset, count * width)
    check(struct.unpack(f"<{count}{index_code}", captured_indices) == struct.unpack(f"<{count}I", original_indices),
          f"Captured indices are not ordinal-identical to {mesh['name']}")
    return count, layout, sha256(original_positions).hexdigest(), sha256(original_indices).hexdigest()


def inspect_skin(action, files, mesh, layout):
    window = cb_window(action, files, "vs", 2, 0, 6 * 16)
    object_matrix = floats(window[:4 * 16])
    flags, base = struct.unpack_from("<2I", window, 4 * 16 + 12)
    stride, vb2 = ((12, "unorm16x4_uint8x4") if flags == 52 else (4, "uint8x4_first"))
    vertices = mesh["vertexCount"]
    skin, _, _ = input_layout(files["vb2", "txt"])
    check(flags in (49, 52) and skin["stride"] == stride and skin["vertex count"] == vertices
          and layout.get("BLENDINDICES") == ("R8G8B8A8_UINT", 2, stride - 4)
          and (flags == 49 or layout.get("BLENDWEIGHTS") == ("R16G16B16A16_UNORM", 2, 0)),
          f"Unsupported palette skin layout for {mesh['name']}")
    path = files["vb2", "buf"]
    offset = skin.get("byte offset", 0)
    skin_bytes = read_range(path, offset, vertices * stride)
    weights = struct.iter_unpack("<4H4B" if flags == 52 else "<4B", skin_bytes)
    source_weights = mesh["skinWeights"]
    check(len(source_weights) == vertices, f"Missing original skin stream for {mesh['name']}")
    bone_count = len(mesh["bindposesColumnMajor"])
    highest_index, highest_error = -1, 0.0
    for vertex, (raw, source) in enumerate(zip(weights, source_weights)):
        check(len(source["indices"]) == 4 and len(source["weights"]) == 4, f"Invalid native weights at vertex {vertex}")
        indices = raw[4:] if flags == 52 else raw
        captured = tuple(w / 65535 for w in raw[:4]) if flags == 52 else (1.0, 0.0, 0.0, 0.0)
        source_slots = sorted((index, weight) for index, weight in zip(source["indices"], source["weights"]) if weight > 0)
        capture_slots = sorted((index, weight) for index, weight in zip(indices, captured) if weight > 0)
        check(capture_slots and abs(sum(captured) - 1) <= 2 / 65535
              and all(index < bone_count for index in indices[:4 if flags == 52 else 1])
              and [index for index, _ in source_slots] == [index for index, _ in capture_slots],
              f"Source/capture active bone indices differ for {mesh['name']} vertex {vertex}")
        highest_error = max(highest_error, *(abs(w - v) for (_, w), (_, v) in zip(source_slots, capture_slots)))
        highest_index = max(highest_index, capture_slots[-1][0])
    check(highest_error < 2 / 65535, f"Source/capture weight quantization differs for {mesh['name']}: {highest_error}")
    check(highest_index + 1 == bone_count, f"Palette range differs from source bind pose count for {mesh['name']}")
    palette = read_range(files["vs-t0", "buf"], base * 16, (bone_count + 1) * 48)
    rows = floats(palette)
    return {"sourceObjectToWorldColumns": object_matrix, "paletteHeaderRows": rows[:12], "skinRows": rows[12:],
            "boneCount": bone_count, "paletteBase": base, "influenceCount": flags & 15, "skinFlags": flags,
            "paletteSha256": sha256(palette).hexdigest(), "maximumSourceWeightError": highest_error,
            "captureSkinStream": {"path": str(path.resolve()), "byteOffset": offset, "byteLength": len(skin_bytes),
                                  "stride": stride, "layout": vb2, "sha256": sha256(skin_bytes).hexdigest()}}


def export_character(root, captures, parse_actions, profile, yvonne_source_meshes=None):
    character_id, prefix, folder, stamp, camera_draw, renderers, exclusions = profile
    capture, = captures.glob(f"FrameAnalysis-*-{stamp}-*")
    manifest = root / "work" / f"{folder}_20261118/native-mesh-streams/mesh-streams.json"
    if prefix == "yvonne" and yvonne_source_meshes is not None:
        manifest = yvonne_source_meshes
        renderers = {**renderers, "cloth_01": (77,), "cloth_03": (100,)}
        exclusions = {event: reason for event, reason in exclusions.items() if event not in (77, 100)}
    manifest_bytes = manifest.read_bytes()
    source = json.loads(manifest_bytes)
    check(source["schema"] == "endfield-original-mesh-streams-v1", f"Unexpected source mesh manifest: {manifest}")
    log = (capture / "log.txt").read_bytes()
    actions = {action["event"]: action for action in parse_actions(log.decode("utf-8-sig").splitlines())}
    files = {event: {} for events in renderers.values() for event in events}
    for path in capture.iterdir():
        match = re.match(r"^(\d{6})-([^=]+)=.*\.(buf|txt|dsc)$", path.name)
        if match and int(match[1]) in files:
            event_files = files[int(match[1])]
            key = (match[2], match[3])
            check(key not in event_files, f"Duplicate capture dump: {path}")
            event_files[key] = path
    camera = inspect_camera(actions[camera_draw], files[camera_draw])
    records = []
    excluded = [{"draw": event, "reason": reason} for event, reason in exclusions.items()]
    for suffix, events in renderers.items():
        name = f"S_actor_{prefix}_{suffix}_lod0"
        mesh, = [item for item in source["meshes"] if item["name"] == name]
        primary = events[0]
        count, layout, position_sha, index_sha = verify_geometry(actions[primary], files[primary], mesh)
        pose = inspect_skin(actions[primary], files[primary], mesh, layout)
        for event in events:
            if event != primary:
                _, alternate_layout, _, _ = verify_geometry(actions[event], files[event], mesh)
                alternate = inspect_skin(actions[event], files[event], mesh, alternate_layout)
                check(alternate == pose, f"Draw {event} changed the pose of {name}")
            window = cb_window(actions[event], files[event], "vs", 0, 4 * 16, 41 * 16)
            check(floats(window[:4 * 16]) == camera["inverseViewColumns"]
                  and floats(window[28 * 16:32 * 16]) == camera["cameraRelativeToClipColumns"]
                  and floats(window[-16:])[:3] == camera["sourcePosition"], f"Draw {event} uses another camera")
        records.append({"sourceMeshName": name, "sourceRendererPath": mesh["rendererPath"], "sourceCab": mesh["cab"],
                        "sourcePathId": mesh["pathId"], "vertexCount": mesh["vertexCount"], "indexCount": count,
                        "draw": primary, "materialDraws": events, "captureShaders": actions[primary]["shaders"],
                        "sourcePositionSha256": position_sha,
                        "sourceIndexSha256": index_sha, **pose})
    return {"characterId": character_id, "captureDirectory": str(capture), "captureLogSha256": sha256(log).hexdigest(),
            "sourceMeshManifest": str(manifest), "sourceMeshManifestSha256": sha256(manifest_bytes).hexdigest(),
            "cameraDraw": camera_draw, "camera": camera, "renderers": records, "excludedDraws": excluded}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--unpack-root", type=Path, required=True)
    parser.add_argument("--output", type=Path, default=VIEWER_RESULTS / "CapturedMaterialPose/pose.json")
    parser.add_argument("--yvonne-source-meshes", type=Path,
                        help="Combined Yvonne test manifest containing the matched October Cloth01 and Cloth03 streams")
    args = parser.parse_args()
    root, output = args.unpack_root.resolve(strict=True), args.output.resolve()
    check(output.is_relative_to(VIEWER_RESULTS.resolve()), "Write capture validation data only in Viewer TestResults")
    sys.path.insert(0, str(root / "scripts"))
    from extract_frame_analysis_cb_windows import parse_actions

    captures = root / "work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI"
    yvonne_meshes = args.yvonne_source_meshes.resolve(strict=True) if args.yvonne_source_meshes else None
    characters = [export_character(root, captures, parse_actions, profile, yvonne_meshes) for profile in PROFILES]
    report = {"schema": "endfield-captured-material-poses-v1", "characters": characters,
              "basis": "Raw source Mesh and capture POSITION are byte-identical. Skin rows map source local into draw local.",
              "evidence": "Used skin indices and quantized weights match source per vertex. Captured palette contains combined matrices, so only the source bindpose count can be cross-checked."}
    data = json.dumps(report, ensure_ascii=False, separators=(",", ":"), allow_nan=False)
    output.parent.mkdir(parents=True, exist_ok=True)
    temporary = output.with_suffix(output.suffix + ".tmp")
    temporary.write_text(data + "\n", encoding="utf-8")
    temporary.replace(output)
    for actor in characters:
        print(f"{actor['characterId']}: {len(actor['renderers'])} verified renderers, {len(actor['excludedDraws'])} excluded draws")
    print(output)


if __name__ == "__main__":
    main()

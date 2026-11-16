"""Extract actor-local Seraph render evidence from existing EFMI captures.

Offline only. Every constant is sliced at its logged D3D11.1 CB window. This
prepares source data, not a Unity scene or a claim of original-frame parity.
"""
from __future__ import annotations
import argparse
import hashlib
import importlib.util
import json
import math
from pathlib import Path
import shutil
import struct


def read(path: Path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def sha(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest().upper()


def proof(path: Path):
    raw = path.read_bytes()
    return {"path": str(path.resolve()), "bytes": len(raw), "sha256": sha(raw)}


def fnv(raw: bytes) -> str:
    result = 0
    for byte in raw:
        result = ((result * 0x100000001B3) ^ byte) & 0xFFFFFFFFFFFFFFFF
    return f"{result:016x}"


def finite(value):
    return value if math.isfinite(value) else str(value)


def reg(raw: bytes, row: int):
    return {"row": row, "float32": [finite(x) for x in struct.unpack_from("<4f", raw, row * 16)],
            "uint32": list(struct.unpack_from("<4I", raw, row * 16))}


def vec(values):
    return dict(zip("xyzw", values))


def rows_to_matrix(rows):
    # HLSL cbuffer float4 rows represent the four columns of the Unity matrix.
    return [[rows[c][r] for c in range(4)] for r in range(4)]


def matmul(a, b):
    return [[sum(a[r][k] * b[k][c] for k in range(4)) for c in range(4)] for r in range(4)]


def normalize(v):
    length = math.sqrt(sum(x * x for x in v))
    if length < 1e-8:
        raise ValueError("Degenerate captured direction")
    return [x / length for x in v]


def safe_new_output(path: Path, allowed: list[Path]):
    original = path.absolute()
    for ancestor in [original, *original.parents]:
        if ancestor.exists() and (ancestor.is_symlink() or ancestor.is_junction()):
            raise ValueError("Refusing linked output ancestor: " + str(ancestor))
    resolved = original.resolve()
    if not any(resolved != root.resolve() and resolved.is_relative_to(root.resolve()) for root in allowed):
        raise ValueError("Output is outside the explicit ignored evidence roots")
    if resolved.exists():
        raise FileExistsError("Preserve existing evidence: " + str(resolved))
    return resolved


def main():
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument("--unpack-root", type=Path, default=Path("D:/ZMD_unpack"))
    p.add_argument("--output", type=Path, required=True)
    p.add_argument("--stage-to", type=Path)
    a = p.parse_args()
    repo = Path(__file__).resolve().parents[2]
    unpack = a.unpack_root.resolve(strict=True)
    work = unpack / "work/seraph_20261116"
    build = unpack / "output/endfield/builds/20261016_66da2b09"
    output = safe_new_output(a.output, [unpack / "work", unpack / "output"])
    stage = None
    if a.stage_to:
        allowed = repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Seraph"
        stage = safe_new_output(a.stage_to, [allowed])

    # Native696 -> parameter134 was recovered by the exact serialized pass row,
    # not by a highest-score reflection candidate. Reject an altered link.
    symbols_path = work / "silk-exact-symbols.json"
    symbols = read(symbols_path)
    link = symbols["link"]
    if (link["shader"], link["lod"], link["passName"], link["nativeEntry"], link["parameterEntry"]) != (
            "HGRP/CharacterNPR", 600, "ForwardLit", 696, 134) or symbols["unresolved"]:
        raise ValueError("Expected exact Silk program linkage")
    program_proofs, hashes = {}, {}
    for program in link["dxbc"]:
        path = Path(program["path"])
        checked = proof(path)
        if checked["sha256"] != program["sha256"].upper():
            raise ValueError("Native DXBC changed")
        stage_name = {"pixel": "ps", "vertex": "vs"}[program["stage"]]
        hashes[stage_name] = fnv(path.read_bytes())
        program_proofs[stage_name] = {**checked, "runtimeHash": hashes[stage_name]}
    if hashes != {"ps": "bb456dacd421499c", "vs": "5869b530fc5ca4cf"}:
        raise ValueError("Native Silk runtime hashes changed")

    # CP3/4 are not consumed by Silk, and CP14 is absent from that optimized
    # variant. Recover their names/offsets from the same build's exact shared
    # Global layout instead of inventing names for anonymous padding.
    cp_fields, layout_proofs = {}, []
    for family in ("HGRP_CharacterNPR", "HGRP_CharacterNPR_Skin"):
        metadata_path = build / f"work/shader_inline_recovery_v1/{family}/serialized_shader.json"
        metadata = read(metadata_path)
        forward, = [x for x in metadata["m_SubShaders"][0]["m_Passes"] if x["m_State"]["m_Name"] == "ForwardLit"]
        names = {x["Value"]: x["Key"] for x in forward["m_NameIndices"]}
        for cb in forward["progVertex"]["m_CommonParameters"]["m_ConstantBuffers"]:
            if names[cb["m_NameIndex"]] != "ShaderVariablesGlobal":
                continue
            for field in cb["m_VectorParams"]:
                name = names[field["m_NameIndex"]]
                if name.startswith("_CharacterParams"):
                    cp_fields[name] = {"byteOffset": field["m_Index"], "source": str(metadata_path)}
        layout_proofs.append(proof(metadata_path))
    links_path = unpack / "work/secondary_specular_validation/character-program-links.json"
    links = read(links_path)
    for reflection in links["reflections"]:
        if reflection.get("shader") != "HGRP/CharacterNPR_Skin" or reflection.get("entry") != 12:
            continue
        for cb in reflection.get("constantBuffers", []):
            if cb["name"] == "ShaderVariablesGlobal":
                for field in cb["parameters"]:
                    if field["name"] in ("_CharacterParams14", "_CharacterParams16"):
                        cp_fields[field["name"]] = {"byteOffset": field["byteOffset"],
                            "source": str(links_path), "shader": reflection["shader"], "parameterEntry": 12}
    if any(cp_fields.get(f"_CharacterParams{i}", {}).get("byteOffset") != (110 + i) * 16 for i in range(17)):
        raise ValueError("Complete source-named CP0..16 layout not established")

    extractor_path = unpack / "scripts/extract_frame_analysis_cb_windows.py"
    spec = importlib.util.spec_from_file_location("endfield_source_cb_extractor", extractor_path)
    extractor = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(extractor)
    capture_root = unpack / "work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI"
    captures = [capture_root / name for name in (
        "FrameAnalysis-2026-11-16-030625-赛希1", "FrameAnalysis-2026-11-16-030702-赛希2",
        "FrameAnalysis-2026-11-16-030723-赛希3")]
    if any(not (c / "log.txt").is_file() for c in captures):
        raise FileNotFoundError("The three original Seraph captures are required")

    prefab_path = work / "model-prefab-evidence/prefab-evidence.json"
    prefab = read(prefab_path)
    if prefab["failures"] or len(prefab["roots"]) != 1 or prefab["roots"][0]["name"] != "chr_0011_seraph_uimodel":
        raise ValueError("Invalid Seraph prefab evidence")
    helper, = [o for o in prefab["objects"] if o["scriptClass"] == "HG.Rendering.Runtime.HGCapsuleShadowHelper"]
    helper_path = prefab_path.parent / helper["tree"]
    capsule_source = read(helper_path)
    nodes = {n["transform"]["key"]: n for n in prefab["nodes"]}
    capsule_records = []
    for i, capsule in enumerate(capsule_source["m_capsuleShadowContainers"]):
        ptr = capsule["rootTransform"]
        if ptr["m_FileID"] != 0:
            raise ValueError("Unexpected external capsule bone")
        key = helper["identity"]["cab"] + ":" + str(ptr["m_PathID"])
        bone = nodes[key]
        capsule_records.append({"index": i, "sourceIdentity": key, "sourceBonePath": bone["path"],
            "sourceRootName": bone["identity"]["name"],
            "sourceOffset": [capsule["localOffset"][k] for k in "xyz"],
            "sourceEulerDegrees": [capsule["localRotation"][k] for k in "xyz"],
            "sourceRadius": capsule["capsuleRadius"], "sourceHeight": capsule["capsuleHeight"],
            "sourceIntensity": capsule["intensityScale"], "sourceEnabled": bool(capsule["enabled"]),
            "serializedIsFoot": bool(capsule["isFoot"])})
    if len(capsule_records) != 10 or not all(r["sourceEnabled"] for r in capsule_records):
        raise ValueError("Expected all ten authored Seraph capsules")

    output.mkdir(parents=True)
    def write(name, value):
        path = output / name
        path.parent.mkdir(parents=True, exist_ok=True)
        if isinstance(value, bytes):
            path.write_bytes(value)
        else:
            path.write_text(json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
        return {"asset": name, "sha256": sha(path.read_bytes()), "bytes": path.stat().st_size}

    def window(index_path, index, action, stage_name, slot):
        cb, = [b for b in action["constantBuffers"] if b["stage"] == stage_name and b["slot"] == slot]
        if cb["status"] != "extracted":
            raise ValueError("Missing captured window")
        record, = [w for w in index["windows"] if w["sha256"] == cb["windowSha256"]]
        path = (index_path.parent / record["binary"]).resolve(strict=True)
        if not path.is_relative_to(index_path.parent.resolve()):
            raise ValueError("Extracted window path escaped index")
        raw = path.read_bytes()
        capture = Path(index["capture"])
        pool = (capture / cb["pool"]).resolve(strict=True)
        if not pool.is_relative_to(capture.resolve()):
            raise ValueError("Source pool escaped capture")
        original = pool.read_bytes()[cb["byteOffset"]:cb["byteOffset"] + cb["byteLength"]]
        if sha(raw) != cb["windowSha256"] or raw != original:
            raise ValueError("Extracted/source bytes disagree")
        return raw, cb

    source_capsules = {"schema": "endfield-original-capsule-source-local-bindings-v1",
        "characterId": "chr_0011_seraph", "sourceHelperIdentity": helper["identity"],
        "prefabEvidence": proof(prefab_path), "sourceHelper": proof(helper_path),
        "records": capsule_records,
        "sourceHelperGlobals": {k: v for k, v in capsule_source.items() if k not in ("m_capsuleShadowContainers", "m_GameObject", "m_Script")},
        "boundary": "Exact authored source-local capsules. Imported-bone basis, dynamic CCD/culling/order and live capsule numeric parity require separate validation; no Endministrator basis is supplied."}
    capsule_asset = write("source-capsule-local-bindings-v1.bytes", source_capsules)
    hg_helper, = [o for o in prefab["objects"] if o["scriptClass"] == "HG.Rendering.Runtime.HGCharacterHelper"]
    hg_helper_path = prefab_path.parent / hg_helper["tree"]
    helper_asset = write("source-character-helper.json", {"identity": hg_helper["identity"],
        "source": proof(hg_helper_path), "values": read(hg_helper_path)})

    dof_hashes = ["462823980d41999b", "504c88d34a0d2d32", "f5246a72d67c9598", "49c431af86a7a3a8",
        "9cee3e3bbf815d50", "fc85695ab33a7e55", "033cb108e2dea421", "b7b9e675409df023",
        "5eac4738d00f1d3c", "9ed0956e298a9cb8", "8fe699f07f6aba81"]
    shadow_path = unpack / "work/live_capture_20261114/shadow-next-review-20261115/shadow-next-review.json"
    shadow_sources = read(shadow_path)["sourcePrograms"]
    for source in shadow_sources:
        if fnv(Path(source["pixel"]["path"]).read_bytes()) != source["runtimePixelHash"]:
            raise ValueError("Original screen-resolve source identity changed")
    receiver_root = unpack / "work/live_capture_20261114/stage-ground-audit-061736/shaders/HGRP_CharacterNPR_ShadowReceiver"
    receiver_programs = {"ps": receiver_root / "5AEBA88D729049446AA358D48A6B66D5A69F033F03BC433043D937B03A76697D.dxbc",
        "vs": receiver_root / "7846386A0F88303E21A4B2E751EE91DE07DD1D7A3438D076C9522DAB4DBB34EE.dxbc"}
    receiver_hashes = {s: fnv(path.read_bytes()) for s, path in receiver_programs.items()}
    if receiver_hashes != {"ps": "62949e6e6656810e", "vs": "a94ba6c724889352"}:
        raise ValueError("Original ShadowReceiver program identity changed")
    reports = []
    for capture_number, capture in enumerate(captures, 1):
        index_path = work / "cb-windows" / capture.name / "cb-windows.json"
        if not index_path.exists():
            extractor.extract(capture, index_path.parent)
        index = read(index_path)
        if index["logSha256"] != sha((capture / "log.txt").read_bytes()) or index["statistics"]["missingPayloads"]:
            raise ValueError("Capture log or complete window accounting mismatch")
        action, = [x for x in index["actions"] if x["shaders"].get("ps") == hashes["ps"] and x["shaders"].get("vs") == hashes["vs"]]
        if action["arguments"]["InstanceCount"] != 1 or action["arguments"]["StartInstanceLocation"] != 0:
            raise ValueError("Per-draw instance offset must be explicitly decoded for this capture")
        raw_by_slot, windows, assets = {}, [], []
        for slot in range(8):
            raw, cb = window(index_path, index, action, "ps", slot)
            raw_by_slot[slot] = raw
            assets.append(write(f"capture{capture_number}/silk-ps-b{slot}.bytes", raw))
            windows.append(cb)
        global_raw, transform_raw, object_raw = [raw_by_slot[x] for x in (1, 0, 2)]
        cp = [reg(global_raw, 110 + i) for i in range(17)]
        cp_slots = [{"value": vec(r["float32"])} for r in cp]
        transform_rows = [reg(transform_raw, i)["float32"] for i in range(45)]
        inv_view = rows_to_matrix(transform_rows[4:8])
        inv_view_rotation = [r[:] for r in inv_view]
        for i in range(3):
            inv_view_rotation[i][3] = 0
        projection = matmul(rows_to_matrix(transform_rows[32:36]), inv_view_rotation)
        position = transform_rows[44][:3]
        draw_origin = reg(object_raw, 3)["float32"][:3]
        forward = normalize([-inv_view[i][2] for i in range(3)])
        up = normalize([inv_view[i][1] for i in range(3)])
        vertical_fov = math.degrees(2 * math.atan(1 / abs(projection[1][1])))
        camera_contract = {"sourceWorldPosition": position, "sourceForward": forward, "sourceUp": up,
            "sourceDrawOrigin": draw_origin, "sourcePositionRelativeToDrawOrigin": [x-y for x,y in zip(position, draw_origin)],
            "verticalFovDegrees": vertical_fov, "aspect": abs(projection[1][1] / projection[0][0]),
            "nearClip": reg(global_raw, 3)["float32"][1], "farClip": reg(global_raw, 3)["float32"][2],
            "viewColumns": transform_rows[0:4], "inverseViewColumns": transform_rows[4:8],
            "nonJitteredViewNoTransProjectionColumns": transform_rows[32:36], "derivedProjectionRows": projection,
            "actorObjectToWorldColumns": [reg(object_raw, r)["float32"] for r in range(4)],
            "qualification": "Captured camera and actor draw transform. Column interpretation follows native696 vertex CB2[0..3] position and CB0[32..35] clip equations. Forward=-InvView column2, up=column1. FOV uses host double matrix math; imported actor/world-basis mapping is separate."}

        # Recover the exact bound tile/z mask union, not stale records beyond the
        # published lights. The original typed view reads one uint at each Load.
        t0_file, = list(capture.glob(f'{action["event"]:06d}-ps-t0=*.buf'))
        bin_raw = t0_file.read_bytes()
        raw_constants = raw_by_slot[4]
        header = reg(raw_constants, 0)["uint32"]
        tiles_x, tiles_y, slices = reg(raw_constants, 2)["float32"][1:4]
        tile_start, z_start = header[2], header[3]
        tile_groups, z_groups = int(tiles_x * tiles_y), int(slices)
        if tile_groups <= 0 or z_groups <= 0 or max(tile_start + tile_groups * 8, z_start + z_groups * 8) * 4 > len(bin_raw):
            raise ValueError("Captured binning extents outside resource")
        words = struct.unpack(f"<{len(bin_raw)//4}I", bin_raw)
        masks = []
        for group in range(8):
            tile_mask = z_mask = 0
            for tile in range(tile_groups):
                tile_mask |= words[tile_start + tile * 8 + group]
            for z in range(z_groups):
                z_mask |= words[z_start + z * 8 + group]
            masks.append(tile_mask & z_mask)
        native_indices = [group * 32 + bit for group, mask in enumerate(masks) for bit in range(32) if mask & (1 << bit)]
        lights = [{"nativeBufferIndex": light, "records": [reg(raw_by_slot[3], 6 + 8 * light + r) for r in range(8)],
            "nprKindUInt32": reg(raw_by_slot[3], 6 + 8 * light + 3)["uint32"][3]} for light in native_indices]
        assets.append(write(f"capture{capture_number}/global-binning-buffer.bytes", bin_raw))

        dof_actions = [x for x in index["actions"] if x["shaders"].get("cs") in dof_hashes]
        if [x["shaders"]["cs"] for x in dof_actions] != dof_hashes:
            raise ValueError("Expected exact native DoF eleven-program sequence")
        profiles, dof_records = [], []
        for ordinal, x in enumerate(dof_actions):
            raw, cb = window(index_path, index, x, "cs", 1 if ordinal in (0, 1, 10) else 0)
            profiles.append(raw[:160])
            dof_records.append({"event": x["event"], "cs": x["shaders"]["cs"], "arguments": x["arguments"], "binding": cb})
        if not all(raw == profiles[0] for raw in profiles):
            raise ValueError("DoF stages disagree on shared profile160")
        profile_asset = write(f"capture{capture_number}/native-dof-profile160.bytes", profiles[0])
        shadow = []
        for source in shadow_sources:
            x, = [x for x in index["actions"] if x["shaders"].get("ps") == source["runtimePixelHash"] and x["shaders"].get("vs") == source["runtimeVertexHash"]]
            raw, cb = window(index_path, index, x, "ps", 3)
            prefix = write(f'capture{capture_number}/{source["passName"]}-shadow-data.bytes', raw)
            shadow.append({"event": x["event"], "program": source, "binding": cb, "asset": prefix,
                "directionalShadowParams": reg(raw, 34), "directionalShadowParams2": reg(raw, 35),
                "forcedSceneBranchTaken": reg(raw, 35)["float32"][3] >= .99})
        receiver, = [x for x in index["actions"] if all(x["shaders"].get(s) == h for s, h in receiver_hashes.items())]
        receiver_raw, receiver_cb = window(index_path, index, receiver, "ps", 6)
        receiver_asset = write(f"capture{capture_number}/floor-receiver-material64.bytes", receiver_raw[:64])
        named_fields = []
        for slot, buffer in symbols["buffers"].items():
            raw = raw_by_slot[int(slot)]
            for field in buffer["parameters"]:
                if field["array_size"] or field["rows"] != 1:
                    continue
                offset, columns = field["byte_offset"], field["columns"]
                if offset + columns * 4 > len(raw):
                    continue
                named_fields.append({"name": field["name"], "buffer": buffer["name"], "slot": int(slot), "byteOffset": offset,
                    "float32": [finite(x) for x in struct.unpack_from(f"<{columns}f", raw, offset)],
                    "uint32": list(struct.unpack_from(f"<{columns}I", raw, offset))})
        report = {"capture": capture.name, "cbIndex": proof(index_path), "log": proof(capture / "log.txt"),
            "event": action["event"], "drawArguments": action["arguments"], "programHashes": action["shaders"],
            "windows": windows, "assets": assets, "characterParams": cp, "slots": cp_slots,
            "channelEvidence": [{"channel": f"CP{i}.{c}", "status": 3, "source": f'{capture.name}:event{action["event"]}:PSb1:row{110+i}.{c}; exact original ShaderVariablesGlobal layout'} for i in range(17) for c in "xyzw"],
            "namedFields": named_fields, "camera": camera_contract,
            "weather": {"cp10": cp[10], "instanceIndex": 0, "instanceWeatherRow13": reg(object_raw, 13),
                "overrideEnabled": cp[10]["float32"][0] > .5, "effectiveWeatherFlagsUInt32": cp[10]["uint32"][1] if cp[10]["float32"][0] > .5 else reg(object_raw, 13)["uint32"][0]},
            "punctual": {"binningHeaderRaw": header, "tileGroups": tile_groups, "zGroups": z_groups,
                "capturedNativeIndices": native_indices, "maskUnionWords": masks, "sourceBuffer": proof(t0_file), "lights": lights,
                "boundary": "Actual frame tile/z mask union and packed records in native index order. This does not reconstruct source light PPtr identities, animator followers, runtime re-sort or arbitrary-camera culling. Records outside this union may be stale and are excluded."},
            "dof": {"profile160": profile_asset, "registers": [reg(profiles[0], i) for i in range(10)], "stages": dof_records,
                "boundary": "All eleven actual shader hashes and every stage profile160 prefix agree. Original D3D11 code identity is established by the existing shader recovery/graph; this does not run the current-camera adapter or temporal history."},
            "shadow": shadow, "receiver": {"event": receiver["event"], "binding": receiver_cb, "material64": receiver_asset,
                "programs": {s: {**proof(path), "runtimeHash": receiver_hashes[s]} for s, path in receiver_programs.items()}}}
        write(f"capture{capture_number}/render-inputs.json", report)
        reports.append(report)
    final = {"schema": "endfield-seraph-captured-render-contract-v1", "characterId": "chr_0011_seraph",
        "extractor": proof(Path(__file__)), "sourceCbExtractor": proof(extractor_path), "sourceSymbols": proof(symbols_path),
        "programs": program_proofs, "sourceGlobalLayouts": layout_proofs, "sourceExactLinks": proof(links_path),
        "cpLayouts": cp_fields, "capsules": capsule_asset, "characterHelper": helper_asset, "captures": reports,
        "boundary": "Source preparation verified offline against the original pools. No Unity/GPU execution or final scene/material/animation parity. Each capture owns its camera, CP11, DoF and light state. Source-to-imported bone/world basis must be verified for Seraph; no Endministrator basis or capture matrix is reused."}
    write("render-contract.json", final)
    if stage:
        shutil.copytree(output, stage)
    print(json.dumps({"output": str(output), "stage": str(stage) if stage else None,
        "capsules": len(capsule_records), "captures": [{"name": r["capture"], "event": r["event"],
        "verticalFov": r["camera"]["verticalFovDegrees"], "lights": len(r["punctual"]["lights"]),
        "dofSha256": r["dof"]["profile160"]["sha256"]} for r in reports]}, ensure_ascii=False))


if __name__ == "__main__":
    main()

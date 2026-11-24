#!/usr/bin/env python3
"""Reconstruct Ardelia capture2 lighting provenance without Unity or GPU work.

Reads exact capture bindings/pools, original programs, binning, source prefab
PPtrs/TRS and the sole saved Unity prefab. Writes only the requested audit JSON.
This is not BSDF execution, live light culling, pose or original-image parity.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import shlex
import struct

from fur_instruction_oracle import disassemble

ROOT = Path(__file__).resolve().parents[2]
PROJECT = ROOT / "Tests~/ZMD_viewer/UnityProject"
CAPTURE_ROOT = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
SOURCE = Path("D:/ZMD_unpack/work/ardelia_20261122/model-prefab-evidence/prefab-evidence.json")
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
INDEX = Path("D:/ZMD_unpack/work/live_capture_20261114/capture-shader-identity-20261115/original-shader-fnv64-index.json")
PS, VS = "6c2a09200fc882b9", "2a196905f2a6b8f5"
PS_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
VS_SHA = "3e9e90c237f9ac952e154d822477cb1d8be7a139a9c7039a03991dbb580d67de"
WINDOWS = {
    0: (64512, 1536, "ccfd5c49bf30d0413cce25a224f5f20b20c9cc2f94bd921814c8f3afd3d143f9"),
    1: (66048, 3328, "7a61e51a10cf841ad787cd028e762982f7fea937b8c95988182062bf8130b6b6"),
    2: (147456, 65536, "89ab70e8e568adf491eea2cd8713a70892b018ce2a7dd43554b337013c198665"),
    3: (21760, 33024, "9ec065ac8752162829f3596d30172a74b0a72a695fe268ea939bab09f35dd010"),
    4: (54784, 256, "e21c7a5509e40640319cd78aa3824e0f4ddbfa53087427be34a280c3b777c220"),
    5: (138752, 6400, "07eda6636fc7474092345f84d35e3a02d15d12717eb99083a31e59778ae31e8a"),
    6: (3674624, 768, "539027051bca060e690fa98dc206a2853df16127eed93fa398ac13d6efb22371"),
    7: (69376, 2560, "f6d1ea0e30b792a60baa6ced78d43eeb6341590d67057b68c91981e7d4195b91"),
}
C = [[-1., 0., 0., 0.], [0., 1., 0., 0.], [0., 0., -1., 0.], [0., 0., 0., 1.]]
MESH_BASIS = [[-1., 0., 0., 0.], [0., 0., 1., 0.], [0., 1., 0., 0.], [0., 0., 0., 1.]]


def need(valid, reason):
    if not valid:
        raise ValueError(reason)


def sha(raw):
    return hashlib.sha256(raw).hexdigest()


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def proof(path):
    raw = path.read_bytes()
    return {"path": str(path), "resolvedPath": str(path.resolve()), "bytes": len(raw), "sha256": sha(raw)}


def one(values, reason):
    values = list(values)
    need(len(values) == 1, reason)
    return values[0]


def command(lines, event, name, slot=None):
    first = one((i for i, s in enumerate(lines) if s.startswith(f"{event:06d} {name}(")
                 and (slot is None or f"StartSlot:{slot}," in s)), f"Missing/ambiguous {event} {name} slot{slot}")
    end = next((i for i in range(first + 1, len(lines)) if re.match(r"^\d{6} ", lines[i])), len(lines))
    return first + 1, lines[first:end]


def cb_window(cap, lines, stage, event, slot, lock):
    line, block = command(lines, event, stage + "SetConstantBuffers1", slot)
    need(len(block) == 2, "Unexpected CB binding shape")
    match = re.fullmatch(r"\s+\d+: resource=(0x[\da-fA-F]+) hash=([\da-f]{8}) first_constant=(\d+) num_constants=(\d+)", block[1])
    need(match is not None, "CB does not expose its physical subrange")
    resource, hash32, first, count = match.groups()
    off, size = int(first) * 16, int(count) * 16
    path = one(cap.glob(f"{event:06d}-{stage.lower()}-cb{slot}={hash32}-vs=*-ps=*.buf"), "Physical CB pool missing")
    pool = path.read_bytes()
    need(off + size <= len(pool), "CB window exceeds physical pool")
    raw = pool[off:off + size]
    need((off, size, sha(raw)) == lock, f"Changed source CB window {stage}{event} b{slot}")
    return raw, {"stage": stage, "event": event, "slot": slot, "bindingLogLine": line,
                 "resource": resource, "resourceHash": hash32, "firstConstant": int(first), "numConstants": int(count),
                 "byteOffset": off, "byteLength": size, "windowSHA256": sha(raw), "physicalPool": proof(path)}


def resource_binding(cap, lines, slot):
    line, block = command(lines, 110, "PSSetShaderResources", 0)
    match = one((re.fullmatch(rf"\s+{slot}: view=(0x[\da-fA-F]+) resource=(0x[\da-fA-F]+) hash=([\da-f]{{8}})", s)
                 for s in block if re.match(rf"\s+{slot}: ", s)), f"Missing PS t{slot}")
    need(match is not None, "Resource binding cannot be parsed")
    _, resource, hash32 = match.groups()
    path = one(cap.glob(f"000110-ps-t{slot}={hash32}-vs={VS}-ps={PS}.dsc"), "Resource descriptor missing")
    descriptor = dict(part.split("=", 1) for part in shlex.split(path.read_text(encoding="utf-8-sig").strip()))
    return {"slot": slot, "bindingLogLine": line, "resource": resource, "resourceHash": hash32,
            "descriptor": descriptor, "descriptorFile": proof(path)}, path


def buffer_resource(cap, lines, slot, lock_sha, lock_size):
    binding, desc = resource_binding(cap, lines, slot)
    path = desc.with_suffix(".buf")
    raw = path.read_bytes()
    need(len(raw) == lock_size and sha(raw) == lock_sha, f"Source buffer t{slot} differs")
    binding["payload"] = proof(path)
    return raw, binding


def row(data, number):
    return list(struct.unpack_from("<4f", data, number * 16))


def words(data, number):
    return list(struct.unpack_from("<4I", data, number * 16))


def identity():
    return [[float(r == c) for c in range(4)] for r in range(4)]


def mul(a, b):
    return [[sum(a[r][k] * b[k][c] for k in range(4)) for c in range(4)] for r in range(4)]


def inverse(a):
    m = [list(r) + e for r, e in zip(a, identity())]
    for c in range(4):
        pivot = max(range(c, 4), key=lambda r: abs(m[r][c]))
        need(abs(m[pivot][c]) > 1e-12, "Singular transform")
        m[pivot], m[c] = m[c], m[pivot]
        scale = m[c][c]
        m[c] = [v / scale for v in m[c]]
        for r in range(4):
            if r != c:
                scale = m[r][c]
                m[r] = [v - scale * u for v, u in zip(m[r], m[c])]
    return [r[4:] for r in m]


def maximum(a, b):
    return max(abs(x - y) for r, s in zip(a, b) for x, y in zip(r, s))


def trs(p, q, s):
    x, y, z, w = q
    r = [[1-2*y*y-2*z*z, 2*x*y-2*z*w, 2*x*z+2*y*w],
         [2*x*y+2*z*w, 1-2*x*x-2*z*z, 2*y*z-2*x*w],
         [2*x*z-2*y*w, 2*y*z+2*x*w, 1-2*x*x-2*y*y]]
    return [[r[i][j]*s[j] for j in range(3)] + [p[i]] for i in range(3)] + [[0., 0., 0., 1.]]


def unity_worlds(path):
    """Read only this saved prefab's GameObject/Transform YAML subset."""
    text = path.read_text(encoding="utf-8-sig")
    names, transforms = {}, {}
    for kind, key, body in re.findall(r"--- !u!(\d+) &(-?\d+)\n(.*?)(?=--- !u!|\Z)", text, re.S):
        if kind == "1":
            name = re.search(r"^  m_Name: (.*)$", body, re.M)
            if name:
                names[key] = name[1]
        elif kind == "4":
            def vector(field, count):
                match = re.search(r"^  " + field + r": \{([^}]+)\}", body, re.M)
                need(match is not None, "Unsupported saved Transform YAML")
                values = [float(v) for v in re.findall(r": ([^,}]+)", match[1])]
                need(len(values) == count and all(math.isfinite(v) for v in values), "Invalid saved TRS")
                return values
            go = re.search(r"m_GameObject: \{fileID: (-?\d+)\}", body)[1]
            parent = re.search(r"m_Father: \{fileID: (-?\d+)\}", body)[1]
            transforms[key] = (go, parent, trs(vector("m_LocalPosition", 3), vector("m_LocalRotation", 4), vector("m_LocalScale", 3)))
    worlds, paths = {}, {}
    def visit(key):
        if key in worlds:
            return worlds[key]
        go, parent, local = transforms[key]
        world = mul(visit(parent), local) if parent != "0" else local
        path = (paths[parent] + "/" + names[go]).strip("/") if parent != "0" else ""
        need(path not in paths.values(), "Duplicate imported transform path")
        worlds[key], paths[key] = world, path
        return world
    for key in transforms:
        visit(key)
    return {paths[k]: m for k, m in worlds.items()}


def source_frames(source_path, prefab_path):
    evidence = read(source_path)
    need(sha(source_path.read_bytes()) == "6292349c87e7cdc9eaf1e420c42b1c132da4d9a2aeea722d954ea892ea51a068", "Source prefab evidence changed")
    need(evidence["schema"] == "endfield-prefab-evidence-v1" and not evidence["failures"], "Source prefab evidence incomplete")
    nodes = {n["transform"]["key"]: n for n in evidence["nodes"]}
    by_path = {n["path"]: n for n in evidence["nodes"]}
    objects = {o["identity"]["key"]: o for o in evidence["objects"]}
    src = {}
    def source_world(path):
        if path in src:
            return src[path]
        n = by_path[path]
        local = trs(n["localPosition"], n["localRotation"], n["localScale"])
        parent = path.rsplit("/", 1)[0] if "/" in path else ""
        src[path] = mul(source_world(parent), local) if path else local
        return src[path]
    for path in by_path:
        source_world(path)
    imported = unity_worlds(prefab_path)
    bindings = []
    for node in evidence["nodes"]:
        if not node["path"].startswith("Mesh_all/lod0/"):
            continue
        for component in node["components"]:
            if component["type"] != "SkinnedMeshRenderer":
                continue
            obj = objects[component["key"]]
            tree_path = source_path.parent / obj["tree"]
            tree = read(tree_path)
            ptr = tree["m_RootBone"]
            need(ptr["m_FileID"] == 0, "External rootBone needs independent resolution")
            bone_key = component["cab"] + ":" + str(ptr["m_PathID"])
            bone = nodes[bone_key]
            need(any(r.get("resolved") and (r.get("target") or {}).get("key") == bone_key for r in obj["references"]), "rootBone reference not independently resolved")
            path = bone["path"]
            need(path in imported, "Source rootBone path missing in saved Unity prefab: " + path)
            expected = mul(mul(C, src[path]), C)
            error = maximum(imported[path], expected)
            wrong_error = maximum(imported[path], mul(mul(MESH_BASIS, src[path]), MESH_BASIS))
            bindings.append({"rendererPath": node["path"], "rendererIdentity": component,
                             "rootBonePPtr": ptr, "rootBoneTransformIdentity": bone["transform"], "rootBonePath": path,
                             "sourceRendererTree": proof(tree_path), "sourceWorldMatrix": src[path],
                             "expectedImportedWorldMatrix": expected, "savedImportedWorldMatrix": imported[path],
                             "maximumConjugationError": error, "withinStaticRestTolerance": error < 2e-5,
                             "wrongMeshLocalBasisError": wrong_error})
    need(len(bindings) == 15, "Require all fifteen source LOD0 renderer rootBone bindings")
    face = one((b for b in bindings if b["rendererPath"].endswith("/S_actor_ardelia_face_01_lod0")), "Face renderer missing")
    fur = one((b for b in bindings if b["rendererPath"].endswith("/S_actor_ardelia_fur_01_lod0")), "Fur renderer missing")
    need(face["rootBoneTransformIdentity"]["pathId"] == "-4805123873660827830"
         and fur["rootBoneTransformIdentity"]["pathId"] == "-4529998999138105526", "Audited face/Fur root identity changed")
    need(face["withinStaticRestTolerance"] and fur["withinStaticRestTolerance"],
         "Face/Fur palette root static conjugation requires new investigation")
    need(max(b["wrongMeshLocalBasisError"] for b in bindings) > .5, "Negative basis control lacks a witness")
    return {"sourcePrefab": proof(source_path), "savedUnityPrefab": proof(prefab_path), "nativeToImportedBoneBasis": C,
            "basisEquation": "ImportedWorld = C * SourceWorld * inverse(C), C=diag(-1,1,-1,1)",
            "sourceTRSNodeCount": len(src), "savedTransformCount": len(imported), "rootBoneBindings": bindings,
            "maximumRootBoneConjugationError": max(b["maximumConjugationError"] for b in bindings),
            "faceAndFurRootFramesWithinTolerance": True,
            "allRootBoneFramesWithinTolerance": all(b["withinStaticRestTolerance"] for b in bindings),
            "otherStaticRestMismatches": [{"rendererPath": b["rendererPath"], "rootBonePath": b["rootBonePath"],
                                            "maximumConjugationError": b["maximumConjugationError"]}
                                           for b in bindings if not b["withinStaticRestTolerance"]],
            "negativeControl": "The independently observed mesh-local (-x,z,y) basis fails the bone-world conjugation comparison.",
            "facePaletteOriginCandidatePath": face["rootBonePath"], "furPaletteRootPath": fur["rootBonePath"],
            "scope": "All fifteen source rootBone PPtrs and their static matrix observations are recorded. Only the Face/Fur palette roots are required to match 2e-5 here; other rest-pose mismatches remain explicit and must not be claimed as passing. Not captured pose alignment or every descendant's animation basis."}, imported[""]


def source_programs(lines):
    links, index = read(LINKS), read(INDEX)
    link = one((x for x in links["links"] if x["shader"] == "HGRP/CharacterNPR" and x["nativeEntry"] == 769), "Original native link missing")
    need(link["parameterEntry"] == 198 and link["passName"] == "ForwardLit", "Original parameter association changed")
    programs = {}
    for stage, runtime, expected in [("pixel", PS, PS_SHA), ("vertex", VS, VS_SHA)]:
        p = one((x for x in link["dxbc"] if x["stage"] == stage), "Original stage missing")
        path = Path(p["path"])
        need(p["sha256"].lower() == expected and sha(path.read_bytes()) == expected, "Original DXBC identity changed")
        identities = [x for x in index if x.get("runtimeHash") == runtime]
        need(identities and {x["sha256"].lower() for x in identities} == {expected}, "Runtime/original identity association changed")
        line, bind = command(lines, 110, ("PS" if stage == "pixel" else "VS") + "SetShader")
        need(bind[0].endswith("hash=" + runtime), "Captured shader selection changed")
        programs[stage] = {"originalDXBC": proof(path), "runtimeHash": runtime, "bindingLogLine": line,
                           "runtimeIndexMatches": identities}
        if stage == "pixel":
            asm = disassemble(path, expected, 0x80)
            selectors = [s.strip() for s in asm if "ld_structured_indexable" in s and "t1." in s]
            need(len(selectors) == 2 and all("l(0x0000000c)" in s for s in selectors), "Original palette origin Load offset differs")
            cube = [s.strip() for s in asm if "sample_l_indexable(texturecube)" in s and " t21." in s]
            need(len(cube) == 1, "Original selected t21 cube consumer differs")
            programs[stage]["originalPaletteOriginInstructions"] = selectors
            programs[stage]["originalCubemapInstruction"] = cube[0]
    return {"linkIndex": proof(LINKS), "runtimeIndex": proof(INDEX), "nativeEntry": 769, "reflectionEntry": 198,
            "keywords": link["keywords"], "programs": programs}


def run(args):
    cap = one(args.capture_root.glob("FrameAnalysis-2026-11-16-025956-*"), "Capture2 directory not unique")
    log_path = cap / "log.txt"
    lines = log_path.read_text(encoding="utf-8-sig").splitlines()
    programs = source_programs(lines)
    _, draw = command(lines, 110, "DrawIndexedInstanced")
    need(draw[0] == "000110 DrawIndexedInstanced(IndexCountPerInstance:48735, InstanceCount:1, StartIndexLocation:2565, BaseVertexLocation:0, StartInstanceLocation:0)", "Fur draw or instance identity changed")
    constants, windows = {}, []
    for slot, lock in WINDOWS.items():
        raw, evidence = cb_window(cap, lines, "PS", 110, slot, lock)
        constants[slot] = raw
        windows.append(evidence)
    for slot in range(4):
        _, evidence = cb_window(cap, lines, "VS", 110, slot, WINDOWS[slot if slot < 3 else 6])
        windows.append(evidence)
    # Independently locate the source character resolve rather than borrowing another actor's ShadowData.
    resolve_events = [int(s[:6]) for s in lines if re.match(r"^\d{6} PSSetShader\(", s) and s.endswith("hash=1be870a2fa6e28c3")]
    event = one(resolve_events, "Character shadow resolve not unique")
    need(event == 74, "Audited character resolve draw changed")
    _, resolve = cb_window(cap, lines, "PS", event, 3, WINDOWS[5])
    windows.append(resolve)
    g, lights, cull, shadow, inst = (constants[i] for i in [1, 3, 4, 5, 2])
    cp = [row(g, 110+i) for i in range(17)]
    need(all(math.isfinite(x) for r in cp for x in r), "Captured CPs are nonfinite")
    need(cp[1][1] == 1 and cp[8][:3] == [0, 0, 0] and row(shadow, 35)[2:] == [1, 1], "Captured lighting branch assumptions changed")
    binning, bin_proof = buffer_resource(cap, lines, 0, "d850098becc48a251d0fa4161a30b6614b1d1757e015caed55de06efcedba50a", 213632)
    tile_start, z_start = words(cull, 0)[2:4]
    dimensions = row(cull, 2)
    tiles, slices = int(dimensions[1]*dimensions[2]), int(dimensions[3])
    need((tile_start, z_start, tiles, slices) == (0, 32000, 4000, 2048), "Binning layout changed")
    masks, indices = [], []
    for group in range(8):
        tile_mask = z_mask = 0
        for i in range(tiles):
            tile_mask |= struct.unpack_from("<I", binning, 4*(tile_start+8*i+group))[0]
        for i in range(slices):
            z_mask |= struct.unpack_from("<I", binning, 4*(z_start+8*i+group))[0]
        mask = tile_mask & z_mask
        masks.append(mask)
        indices.extend(group*32+i for i in range(32) if mask & (1 << i))
    need(masks == [255, 0, 0, 0, 0, 0, 0, 0] and indices == list(range(8)), "Captured light membership changed")
    entries = []
    for index, kind in enumerate([3, 0, 0, 0, 0, 3, 0, 4]):
        records = [row(lights, 6+8*index+i) for i in range(8)]
        raw_records = [words(lights, 6+8*index+i) for i in range(8)]
        need(raw_records[3][3] == kind and records[0][3] in [0, 1] and records[1][3] > 0
             and records[5][3] == 0 and records[7][1] == 0 and records[7][3] == -1 and records[3][2] == 1,
             "Light requires unsupported kind/volume/cookie transport")
        spot = records[0][3] == 0
        if spot:
            need(records[3][0] == (944 if index == 5 else -1), "Spot shadow identity changed")
        else:
            need(records[2][2] == -1 and raw_records[2][3] == raw_records[3][0] == 0x3fffffff,
                 "Point/tube or six-face shadow branch is not dormant")
        entries.append({"nativeBufferIndex": index, "nprKindUInt32": kind, "pointOrSpot": "Spot" if spot else "Point",
                        "byteOffsetWithinLightData": (6+8*index)*16, "records": records, "recordUInt32": raw_records,
                        "requiresShadow": index == 5, "originalShadowIndex": 944 if index == 5 else -1})
    t2, t2_proof = resource_binding(cap, lines, 2)
    buffer = t2_proof.with_suffix(".buf").read_bytes()
    base, offset = words(shadow, 65)[0], words(shadow, 65)[0] + 944*96
    record = buffer[offset:offset+96]
    need((base, offset, len(record), sha(record)) == (179376, 270000, 96, "2dc2bc00032baaf95dcd219777c6bf93f7e2b3b284a68711bf34eb093f74066b"), "Spot944 source record differs")
    t2["payload"] = proof(t2_proof.with_suffix(".buf"))
    palette, pal_path = resource_binding(cap, lines, 1)
    need(words(inst, 4)[3] & 16 and words(inst, 5)[0] == 77953, "Captured palette instance selector changed")
    root_index = words(inst, 5)[0]
    with pal_path.with_suffix(".buf").open("rb") as source:
        source.seek(root_index*16)
        root_bytes = source.read(48)
    need(sha(root_bytes) == "6ae9b7c64b1a28e6425a8e634cd1f5be024d791079b6a28d10f8cf4787250afe", "Actual captured root palette changed")
    palette["payload"] = proof(pal_path.with_suffix(".buf"))
    origin = [row(root_bytes, i)[3] for i in range(3)]
    frame_evidence, prefab_world = source_frames(args.source_prefab, args.unity_prefab)
    # The source packed instance rows are matrix columns, as consumed by the original VS.
    draw_columns = [row(inst, i) for i in range(4)]
    draw_matrix = [[draw_columns[c][r] for c in range(4)] for r in range(4)]
    need(max(abs(draw_matrix[i][3]-v) for i, v in enumerate([-300, 300, -300])) < 1e-5, "Source actor scene origin differs")
    rotation = [r[:3] for r in draw_matrix[:3]]
    orthogonal_error = max(abs(sum(rotation[k][i]*rotation[k][j] for k in range(3)) - float(i == j)) for i in range(3) for j in range(3))
    need(orthogonal_error < 1e-5, "Captured instance is not rigid")
    source_to_prefab = mul(mul(prefab_world, C), inverse(draw_matrix))
    cube_binding, _ = resource_binding(cap, lines, 21)
    need(cube_binding["resourceHash"] == "2e9b2b86", "Shared captured cube identity changed")
    desc = cube_binding["descriptor"]
    need(all(desc.get(k) == v for k, v in {"width":"128", "height":"128", "mips":"8", "array":"6", "format":"BC6H_UF16", "misc_flags":"texturecube"}.items()), "Captured cube descriptor differs")
    cubes = read(args.cubemap_manifest)
    cube = one((x for x in cubes["cubemaps"] if x["name"] == "T_hdri_reflection_char_01"), "Shared original cube missing")
    cube_path = args.cubemap_manifest.parent / cube["relativePath"]
    cube_raw = cube_path.read_bytes()
    need((cube["width"], cube["mipCount"], cube["imageCount"], cube["formatName"]) == (128, 8, 6, "BC6H")
         and sha(cube_raw) == cube["sha256"].lower() == "898ff663c8d447456666612e55697f7aecde13c03b19b74f9df5b73735e2c9df", "Original cubemap payload changed")
    need(len(cube["slices"]) == 48 and sum(s["bytes"] for s in cube["slices"]) == len(cube_raw), "Cube mip/face layout incomplete")
    for s in cube["slices"]:
        need(sha(cube_raw[s["offset"]:s["offset"]+s["bytes"]]) == s["sha256"].lower(), "Cube slice hash differs")
    return {"schema":"endfield-ardelia-native-lighting-source-audit-v1", "passed":True,
            "status":"SOURCE_INPUTS_VERIFIED_FRAME_SCOPE_PARTIAL",
            "fullRootBoneRestParity":frame_evidence["allRootBoneFramesWithinTolerance"],
            "sourceBuild":"20261016_66da2b09", "capture":str(cap), "event":110, "log":proof(log_path),
            "extractor":proof(Path(__file__)), "programIdentity":programs, "physicalConstantBindings":windows,
            "characterParams0Through16":cp, "characterParamUInt32":[words(g,110+i) for i in range(17)],
            "sceneInputs":{"directionalRows":{str(i):row(lights,i) for i in [0,1,3,4]}, "exposure":row(g,27),
                           "environment":row(g,29), "mipBias":row(g,26)[0], "directionalShadowStrength":row(shadow,34)[0],
                           "directionalShadowParams2":row(shadow,35), "autoIVNeeded":False, "autoRimDirectionActive":False,
                           "qualification":"Current CP1.y=1 avoids unresolved AutoIV volume sampling; CP8.rgb=0 disables auto-Rim color. These are captured branch facts, not a generic light/profile reconstruction."},
            "binning":{"resource":bin_proof,"tileStart":tile_start,"zStart":z_start,"tiles":tiles,"zSlices":slices,
                       "maskUnionWords":masks,"capturedNativeIndices":indices,"lights":entries,
                       "scope":"Membership of tile-mask union intersected with Z-mask union. Not per-pixel cluster membership or live priority/follower recovery."},
            "spot944":{"sourceT2":t2,"sourceBaseByteOffset":base,"nativeBufferIndex":5,"originalShadowIndex":944,
                       "byteOffset":offset,"bytes":96,"sha256":sha(record),"rows":[row(record,i) for i in range(6)],
                       "scope":"Original metadata is present; original depth-atlas pixels and actual producer/consumer GPU behavior were not verified here."},
            "rootPalette":{"resource":palette,"instanceRow4UInt32":words(inst,4),"instanceRow5UInt32":words(inst,5),
                           "rootIndex":root_index,"byteOffset":root_index*16,"bytes":48,"sha256":sha(root_bytes),
                           "rows":[row(root_bytes,i) for i in range(3)],"capturedOrigin":origin,
                           "scope":"Actual selected t1 root palette data. Association to the static source rootBone uses the serialized SMR contract; captured pose equality is not established."},
            "sourceFrames":frame_evidence,
            "coordinateMap":{"instanceMatrixColumns":draw_columns,"instanceMatrix":draw_matrix,"orthogonalError":orthogonal_error,
                             "formula":"savedPrefabRootWorld * nativeToImportedBoneBasis * inverse(capturedInstanceMatrix)",
                             "derivedMapForSavedPrefabRoot":source_to_prefab,
                             "qualification":"Includes the captured approximately 2-degree Y rotation. The saved prefab root matrix is not an independently validated current scene/pose/camera match."},
            "cubemap":{"capturedBinding":cube_binding,"sourceManifest":proof(args.cubemap_manifest),"sourcePayload":proof(cube_path),
                       "verifiedSourceSlices":48,"sourceIdentity":{"cab":cube["cab"],"pathId":cube["pathId"],"name":cube["name"]},
                       "scope":"Shared original CharInfo asset and capture resource-hash/descriptor association. Not cryptographic identity of captured GPU pixels or sampling precision."},
            "remainingIntegration":["Stage the captured lighting/profile and exact source frame contracts for this actor.",
                "Publish all eight captured light records; only native index5 maps to Spot944.",
                "Bind current role/Spot producers and validate each separately rather than borrowing another actor's atlases.",
                "Preserve Ardelia native-light mode across formal material refresh; the current importer retain gate is separate.",
                "Run actual original-project GPU/BSDF/scene controls before claiming production lighting or image parity."],
            "scope":"Offline source/provenance feasibility audit only. No Unity process, GPU execution, BSDF precision, original capture image, full shader equivalence, live light sorting/culling or animation parity is claimed."}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture-root", type=Path, default=CAPTURE_ROOT)
    parser.add_argument("--source-prefab", type=Path, default=SOURCE)
    parser.add_argument("--unity-prefab", type=Path, default=PROJECT / "Assets/EndfieldLocal/Ardelia/ArdeliaFormal.prefab")
    parser.add_argument("--cubemap-manifest", type=Path, default=PROJECT / "Assets/EndfieldLocal/CharInfoCubemap/cubemap_payloads.json")
    parser.add_argument("--output", type=Path, default=PROJECT / "TestResults/ArdeliaFurSource/native-lighting-source-audit.json")
    args = parser.parse_args()
    result = run(args)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2, ensure_ascii=False, allow_nan=False)+"\n", encoding="utf-8")
    print(json.dumps({"passed":result["passed"],"constantBindings":len(result["physicalConstantBindings"]),
                      "lights":len(result["binning"]["lights"]),"rootBoneBindings":len(result["sourceFrames"]["rootBoneBindings"]),
                      "maximumRootBoneError":result["sourceFrames"]["maximumRootBoneConjugationError"],
                      "allRootBoneFramesWithinTolerance":result["fullRootBoneRestParity"],"output":str(args.output)}))


if __name__ == "__main__":
    main()

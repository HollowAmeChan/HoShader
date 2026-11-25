#!/usr/bin/env python3
"""Audit original Ardelia source58 -> Outline94 DSV continuation, offline only.

Replay API bindings at actual draws/dispatches. Resolve original serialized
pass properties through source materials and match character geometry by exact
index bytes. No shader evaluation, CPU rasterization, Unity or GPU execution.
Unexported D3D state descriptions, viewport/scissor values and pixel payloads
remain explicit boundaries; passing this audit does not certify DSV equality.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re
import shlex
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_scene_depth_copy_audit import api_records, executions, targets
from ardelia_outline_depth_producers_followup_audit import stage_window
from fur_instruction_oracle import disassemble
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, fnv0, read

REPO = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource"
OUTPUT = OUT / "outline-final-dsv-continuation-source-audit.json"
DSV = "0x00000018B53158A0"
SHADERS = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
STAGE = Path("D:/ZMD_unpack/work/live_capture_20261114/stage-ground-audit-061736")
RECOVERY = OUT / "FinalDSVRecovery"
COMPARE = {0: "Disabled", 1: "Never", 2: "Less", 3: "Equal", 4: "LessEqual",
           5: "Greater", 6: "NotEqual", 7: "GreaterEqual", 8: "Always"}
CULL = {0: "Off", 1: "Front", 2: "Back"}
PREFIX_PROGRAM_SHAS = {
    "784f11ae11c97112": "8121da222c63eac6f484f28b6fd4fbd56596f7000c8e15034e877b58c887ae10",
    "ea3b0461ae572be3": "9806651f085587334a4301dfedc2659b5f966707dd4ab9e93325224afaf234ff",
    "303f45d5266d0369": "8d1b5244a505182b1e5e1745cb7fb53b2368af989d86e851aa5e0dddd097f090",
    "1041f0408b0e4fc3": "4a70988e39fc49b5cb40c4cc462b9c24e219b38d0ed28476aba5f5c3f3d8e3ec",
    "e1a2c63553bc7635": "a04e640e475f1e82fc57ca1f67628610059d51561dcabf4d6ce5b927fa683feb",
    "5d6113a79b0bfd6f": "ca2a9e81c4eb3d00b9ba27c6fa5ee3563422fc1e25010102858fd9796c8f04a1",
    "2e8c1ab6b13038cf": "f77aa106188e19aa00fba2dd15f20a3bfc1e5c0b0db12e14940698d58951272b",
}
EXTRA_PROGRAMS = {
    "7012cccc7727b990": (RECOVERY / "Inline/HGRP_DeferredLighting", "a6afe2c96caa3fd940004ce9ee725886d0f8df683d5f73403278743e32563155"),
    "b98c3fab75058dbd": (RECOVERY / "Inline/HGRP_DeferredLighting", "ec0f0876c321e491a5763672ad48baf1ccf00d56841cde617857568f0f9218fe"),
    "94703fd691d17ace": (RECOVERY / "Inline/HGRP_DeferredLighting", "8b73a9dcc2295bff54000cf0189e31d358d5f155e684d7875860ce47cc33c194"),
    "939014602878a0bd": (RECOVERY / "Inline/HGRP_DeferredLighting", "61079a99ee8ee1f6ef25c97c11245fe3ef2df4e6589ce4cdb197b5b7996d0580"),
    "0b2c21d04a1299b5": (STAGE / "shaders/HGRP_Effect_VFXBaseV2", "0bc5f2d341ef5019247efce481bdb94da87bb65da736e204a1d41016a33a4f7a"),
    "50d5e538409d32dc": (STAGE / "shaders/HGRP_Effect_VFXBaseV2", "f8849e812223c15f5099686a703e37929432a9c621dcb89538fec81fe3e7271e"),
    "b3d90b261d528645": (STAGE / "shaders/HGRP_Effect_VFXDistanceField", "db743afbe58fe13bfbd28ba7c6a67fc0516b81629da671fcf5d15cb83c3f09a1"),
    "986fa44907a0e15a": (STAGE / "shaders/HGRP_Effect_VFXDistanceField", "088cecc8554d97202e56f504277a643a790f0089c315ada560c6dfb3c118d4c0"),
    "3b49b70e0c131597": (STAGE / "shaders/HGRP_Effect_VFXDistanceField", "20b7caf186a6cfa565f2b6bfdd7505e25ca8960d0c4ea7370ad0bf1c2cad9154"),
}


def last(records, line, api):
    return one([r for r in records if r["logLine"] < line and r["api"] == api][-1:],
               "No inherited API state: " + api)


def selected(record):
    return {k: record[k] for k in ("event", "api", "logLine", "command", "details")}


def resolve(field, material, document):
    name = field["name"]
    if name in ("<noninit>", ""):
        return dict(value=field["val"], source="literal")
    values = {p["name"]: p["value"] for p in material.get("floats", []) + material.get("ints", [])}
    if name in values:
        return dict(value=values[name], property=name, source="original material DTO")
    prop = one((p for p in document["m_PropInfo"]["m_Props"] if p["m_Name"] == name),
               "Unresolved original state property: " + name)
    return dict(value=prop["m_DefValue"][0], property=name, source="original shader property default")


def original_program(index, runtime):
    choices = [p for p in index if p["runtimeHash"] == runtime]
    need(choices and len({p["sha256"] for p in choices}) == 1,
         "Missing or ambiguous original program: " + runtime)
    choice = choices[0]
    path = Path(choice["path"])
    raw = path.read_bytes()
    need(hashlib.sha256(raw).hexdigest() == choice["sha256"] and fnv0(raw) == runtime,
         "Original DXBC SHA/FNV identity changed")
    asm = disassemble(path, choice["sha256"], 0x80)
    relevant = [dict(disassemblyLine=i + 1, instruction=s.strip()) for i, s in enumerate(asm)
                if "discard" in s or "dcl_output" in s or "dcl_input_ps_siv" in s]
    return dict(runtimeHash=runtime, original=proof(path), declarationsAndDiscards=relevant,
                shaderDepthOutputDeclared=any("dcl_output" in s and "Depth" in s for s in asm),
                analysis="Disassembly inspection only; no PS arithmetic, texture sampling or coverage evaluation.")


def exact_geometry(cap, record, pregb_draws, records):
    event = record["event"]
    count = int(re.search(r"IndexCountPerInstance:(\d+)", record["command"])[1])
    ib = last(records, record["logLine"], "IASetIndexBuffer")
    fmt, offset = re.search(r"Format:(\d+), Offset:(\d+)", ib["args"]).groups()
    need(int(fmt) in (42, 57), "Expected original R16_UINT or R32_UINT indices")
    width, code = (2, "H") if int(fmt) == 57 else (4, "I")
    pool = one(cap.glob(f"{event:06d}-ib=*-vs=*-ps=*.buf"), "Unique draw index pool required")
    with pool.open("rb") as stream:
        stream.seek(int(offset)); raw = stream.read(count * width)
    need(len(raw) == count * width, "Draw index window exceeds captured pool")
    matches = []
    for source in pregb_draws:
        if source["indexCount"] != count:
            continue
        path = Path(source["indexSource"]["sourceNativeIndices"]["path"])
        expected = struct.unpack("<" + str(count) + "I", path.read_bytes()[:count * 4])
        if struct.pack("<" + str(count) + code, *expected) == raw:
            matches.append(source)
    source = one(matches, "Character draw has no unique exact original index match")
    return source, dict(indexBufferBinding=selected(ib), indexPool=proof(pool), byteOffset=int(offset),
        indexCount=count, indexFormat=int(fmt), indexWindowSHA256=hashlib.sha256(raw).hexdigest(),
        originalIndices=source["indexSource"]["sourceNativeIndices"],
        originalIndexSequenceByteExact=True, renderer=source["targetRendererName"],
        materialSlot=source["targetMaterialSlot"], material=source["sourceMaterial"],
        matchingPreGBEvent=source["sourceEvent"],
        boundary="Exact index identity and original renderer/material slot; animated position or pixel coverage is not re-evaluated.")


def character_state(cap, execution, records, order, materials, index, links):
    source, geometry = exact_geometry(cap, execution, order["draws"], records)
    material = one((m for m in materials if m["name"] == source["sourceMaterial"]), "Source material missing")
    ps = original_program(index, execution["pixelProgram"])
    vs = original_program(index, execution["vertexProgram"])
    hashes = {ps["original"]["sha256"], vs["original"]["sha256"]}
    pairs = [p for p in links["links"] if p["shader"] == source["sourceShader"] and
             hashes <= {b["sha256"].lower() for b in p["dxbc"]}]
    need(pairs and len({(p["subshaderIndex"], p["passIndex"], p["passName"]) for p in pairs}) == 1,
         "Exact original VS/PS pair does not select one serialized pass")
    pair = pairs[0]
    path = SHADERS / source["sourceShader"].replace("/", "_") / "serialized_shader.json"
    document = read(path)
    state = document["m_SubShaders"][pair["subshaderIndex"]]["m_Passes"][pair["passIndex"]]["m_State"]
    frozen = one((p for p in order["sourceShaderLab"] if Path(p["path"]) == path),
                 "Original serialized pass has no frozen upstream identity")
    need(proof(path)["sha256"] == frozen["sha256"], "Original serialized ShaderLab changed")
    resolved = {name: resolve(state[name], material, document) for name in
                ("zTest", "zWrite", "culling", "stencilRef", "stencilReadMask", "stencilWriteMask", "alphaToMask")}
    resolved["zTest"]["meaning"] = COMPARE[int(resolved["zTest"]["value"])]
    resolved["culling"]["meaning"] = CULL[int(resolved["culling"]["value"])]
    resolved["stencilOp"] = {name: resolve(field, material, document) for name, field in state["stencilOp"].items()}
    api = last(records, execution["logLine"], "OMSetDepthStencilState")
    ref = int(re.search(r"StencilRef:(\d+)", api["args"])[1])
    need(ref == int(resolved["stencilRef"]["value"]), "Source property/actual API StencilRef disagreement")
    floats = {p["name"]: p["value"] for p in material.get("floats", [])}
    return dict(geometry=geometry, sourceVS=vs, sourcePS=ps, originalShaderLab=proof(path),
        exactProgramPairs=[dict(nativeEntry=p["nativeEntry"], parameterEntry=p["parameterEntry"],
            subshaderIndex=p["subshaderIndex"], passIndex=p["passIndex"], passName=p["passName"],
            keywords=p["keywords"]) for p in pairs],
        serializedState={k: state[k] for k in ("zTest", "zWrite", "culling", "stencilOp",
            "stencilOpFront", "stencilOpBack", "stencilRef", "stencilReadMask", "stencilWriteMask", "alphaToMask")},
        resolvedSourceState=resolved, actualStencilRef=ref,
        sourceOutlineProperties={k: floats[k] for k in ("_EnableOutline", "_OutlineWidth", "_OutlineOffsetZ",
            "_OutlineAverageNormal", "_EnableOutlineMask", "_SurfaceType", "_PreZStencilRefOption") if k in floats},
        writesDepthIfCoveredAndTestsPass=bool(resolved["zWrite"]["value"]),
        writesStencilIfCoveredAndTestsPass=bool(resolved["stencilWriteMask"]["value"]) and
            any(resolved["stencilOp"][k]["value"] != 0 for k in ("pass", "fail", "zFail")),
        qualification="Original exact DXBC/pass + original material property resolution + actual bound state handle/ref. Full D3D state object descriptor was not exported; arbitrary SRP RenderStateBlock overrides cannot be excluded by this log.")


def assembly_proof(assembly):
    return dict(lineCount=len(assembly), sha256=hashlib.sha256("\n".join(assembly).encode()).hexdigest())


def extended_index(index):
    result = list(index)
    for runtime, (folder, digest) in EXTRA_PROGRAMS.items():
        path = folder / (digest.upper() + ".dxbc")
        need(proof(path)["sha256"] == digest and fnv0(path.read_bytes()) == runtime,
             "Recovered original program changed: " + runtime)
        result.append(dict(runtimeHash=runtime, sha256=digest, path=str(path)))
    return result


def shader_scan(program):
    assembly = disassemble(Path(program["original"]["path"]), program["original"]["sha256"], 0x80)
    def matching(pattern):
        return [dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(assembly) if re.search(pattern, s, re.I)]
    return dict(original=program["original"], runtimeHash=program["runtimeHash"], completeDisassembly=assembly_proof(assembly),
        completeInstructionScan=True, discardKillClipInstructions=matching(r"^\s*(?:discard|kill|clip)(?:_|\s|$)"),
        resourceAndInputDeclarations=matching(r"^\s*dcl_(?:input|sampler|resource|constantbuffer)"),
        shaderDepthOrCoverageDeclarations=matching(r"dcl_.*(?:depth|coverage|clipdistance|culldistance)|SV_(?:Depth|Coverage|ClipDistance|CullDistance)"),
        UAVStoreAtomicSyncInstructions=matching(r"^\s*(?:dcl_uav|store|atomic|imm_atomic|sync)(?:_|\s|$)"),
        outputDeclarations=matching(r"^\s*dcl_output"))


def resolved_state(state, material, document, execution, records):
    result = {name: resolve(state[name], material, document) for name in
              ("zTest", "zWrite", "zClip", "culling", "stencilRef", "stencilReadMask", "stencilWriteMask", "alphaToMask",
               "offsetFactor", "offsetUnits")}
    result["zTest"]["meaning"] = COMPARE[int(result["zTest"]["value"])]
    result["culling"]["meaning"] = CULL[int(result["culling"]["value"])]
    result["stencilOp"] = {name: resolve(field, material, document) for name, field in state["stencilOp"].items()}
    actual_ref = int(re.search(r"StencilRef:(\d+)", last(records, execution["logLine"], "OMSetDepthStencilState")["args"])[1])
    need(actual_ref == int(result["stencilRef"]["value"]), "Recovered pass/material and API stencil ref differ")
    return result


def native_record(blob, platform, entry):
    chunks = {c["chunk"]: c for c in blob["chunks"] if c["platform_index"] == platform}
    first = Path(chunks[0]["path"]).read_bytes()
    need(0 <= entry < struct.unpack_from("<I", first)[0], "Native entry exceeds original index")
    offset, size, segment = struct.unpack_from("<iii", first, 4 + entry * 12)
    path = Path(chunks[segment]["path"])
    raw = path.read_bytes()[offset:offset + size]
    need(len(raw) == size, "Native entry crosses original chunk")
    return raw, dict(entry=entry, indexChunk=proof(Path(chunks[0]["path"])), dataChunk=proof(path),
        byteOffset=offset, byteLength=size, windowSHA256=hashlib.sha256(raw).hexdigest())


def deferred_source_state(execution, records, index):
    report_path = RECOVERY / "Inline/inline_shader_report.json"
    report = read(report_path)
    path = RECOVERY / "Inline/HGRP_DeferredLighting/serialized_shader.json"
    document = read(path)
    shader = one((s for s in report["shaders"] if s.get("name") == "HGRP/DeferredLighting"), "Recovered DeferredLighting missing")
    need(shader["exact_object_consumption"], "Original DeferredLighting object was not exactly consumed")
    ps, vs = original_program(index, execution["pixelProgram"]), original_program(index, execution["vertexProgram"])
    desired = {ps["original"]["sha256"], vs["original"]["sha256"]}
    variants = read(RECOVERY / "Inline/native_variant_map.json")["native_variants"]
    matches = []
    for si, subshader in enumerate(document["m_SubShaders"]):
        for pi, source_pass in enumerate(subshader["m_Passes"]):
            for stage in ("progVertex", "progFragment"):
                program = source_pass[stage]
                for slot, players in enumerate(program["m_PlayerSubPrograms"]):
                    for row, player in enumerate(players):
                        if player["m_GpuProgramType"] != 33:
                            continue
                        compiled = one((v for v in variants if v["shader"] == "HGRP/DeferredLighting" and
                            v["lod"] == subshader["m_LOD"] and v["kind"] == 33 and v["entry"] == player["m_BlobIndex"]),
                            "Original native record identity ambiguous")
                        if desired != {b["sha256"].lower() for b in compiled["dxbc"]}:
                            continue
                        keywords = sorted(document["m_KeywordNames"][i] for i in player["m_KeywordIndices"])
                        need(keywords == sorted(compiled["keywords"]), "Original authored/native keywords differ")
                        blob = one((b for b in shader["inline_blobs"] if b["lod"] == subshader["m_LOD"]), "LOD blob missing")
                        raw, native = native_record(blob, compiled["platform"], compiled["entry"])
                        need(struct.unpack_from("<I", raw, 4)[0] == 33, "Selected native record is not a D3D11 pair")
                        for selected_program in (ps, vs):
                            code = Path(selected_program["original"]["path"]).read_bytes()
                            need(raw.count(code) == 1, "Exact VS/PS bytes not uniquely contained in original native record")
                        parameter_index = program["m_ParameterBlobIndices"][slot][row]
                        _, parameter = native_record(blob, compiled["platform"], parameter_index)
                        matches.append(dict(subshaderIndex=si, lod=subshader["m_LOD"], passIndex=pi,
                            passName=source_pass["m_State"]["m_Name"], metadataStage=stage, playerSlot=slot, playerRow=row,
                            nativeEntry=compiled["entry"], parameterEntry=parameter_index, keywords=keywords,
                            nativeRecord=native, parameterRecord=parameter, parameterDescriptorParsed=False))
    need(matches and len({(p["subshaderIndex"], p["passIndex"]) for p in matches}) == 1,
         "Actual Deferred VS/PS pair does not select one serialized pass")
    pair = matches[0]
    state = document["m_SubShaders"][pair["subshaderIndex"]]["m_Passes"][pair["passIndex"]]["m_State"]
    resolved = resolved_state(state, {}, document, execution, records)
    need(resolved["zWrite"]["value"] == 0 and resolved["stencilWriteMask"]["value"] == 0 and
         all(resolved["stencilOp"][k]["value"] == 0 for k in ("pass", "fail", "zFail")) and
         resolved["alphaToMask"]["value"] == 0, "Deferred75..77 no-write/A2C0 contract changed")
    scan = shader_scan(ps)
    need(not scan["discardKillClipInstructions"] and not scan["shaderDepthOrCoverageDeclarations"] and
         not scan["UAVStoreAtomicSyncInstructions"], "Deferred source PS has an unreviewed side effect")
    return dict(identified=True, shader="HGRP/DeferredLighting", originalShaderLab=proof(path), exactProgramPairs=matches,
        sourceVS=vs, sourcePS=ps, fullPSScan=scan, resolvedSourceState=resolved, writesDepth=False, writesStencil=False,
        materialQualification="All selected state fields are literal serialized pass state; no dynamic material state is needed.",
        recoveryEvidence=[proof(RECOVERY / "deferred-asset-paths.json"), proof(RECOVERY / "Bundles/extract_report.json"),
            proof(report_path), proof(RECOVERY / "Inline/native_variant_map.json")],
        reflectionBoundary="Generic descriptor parser rejects this parameter format. Exact parameter byte windows are retained and hashed; pass/native/keyword/PS+VS containment is independently verified without claiming parsed reflection.")


def stage_mesh(cap, execution, records, mesh_path):
    mesh = read(mesh_path)
    event = execution["event"]
    header_path = one(cap.glob(f"{event:06d}-vb0=*-vs=*-ps=*.txt"), "Unique stage position header required")
    header = header_path.read_text(encoding="utf-8-sig").split("vertex-data:", 1)[0]
    def field(name):
        return int(one(re.findall(r"(?m)^" + re.escape(name) + r": (\d+)$", header), "Stage vertex header field missing"))
    offset, stride, count = field("byte offset"), field("stride"), field("vertex count")
    need(count == mesh["m_VertexCount"] and "SemanticName: POSITION\n  SemanticIndex: 0\n  Format: R32G32B32_FLOAT\n  InputSlot: 0\n  AlignedByteOffset: 0" in header,
         "Original stage position format changed")
    pool = header_path.with_suffix(".buf")
    with pool.open("rb") as stream:
        stream.seek(offset); vertex = stream.read(stride * count)
    positions = b"".join(vertex[i * stride:i * stride + 12] for i in range(count))
    expected = struct.pack("<" + str(len(mesh["positions"])) + "f", *mesh["positions"])
    need(positions == expected, "Stage positions differ from original float32 sequence")
    ib = last(records, execution["logLine"], "IASetIndexBuffer")
    fmt, ib_offset = map(int, re.search(r"Format:(\d+), Offset:(\d+)", ib["args"]).groups())
    need(fmt == 57, "Expected stage R16_UINT indices")
    ipath = one(cap.glob(f"{event:06d}-ib=*-vs=*-ps=*.buf"), "Unique stage index pool required")
    with ipath.open("rb") as stream:
        stream.seek(ib_offset); indices = stream.read(len(mesh["indices"]) * 2)
    need(indices == struct.pack("<" + str(len(mesh["indices"])) + "H", *mesh["indices"]), "Stage original index order differs")
    need(int(re.search(r"IndexCountPerInstance:(\d+)", execution["command"])[1]) == len(mesh["indices"]), "Stage draw count mismatch")
    return dict(originalMesh=proof(mesh_path), positionHeader=proof(header_path), vertexPool=proof(pool),
        byteOffset=offset, stride=stride, vertexCount=count, positionWindowSHA256=hashlib.sha256(positions).hexdigest(),
        positionFloat32BytesExact=True, vertexWindowSHA256=hashlib.sha256(vertex).hexdigest(),
        indexBinding=selected(ib), indexPool=proof(ipath), indexOffset=ib_offset, indexCount=len(mesh["indices"]),
        indexWindowSHA256=hashlib.sha256(indices).hexdigest(), originalIndexOrderExact=True)


def stage_source_state(cap, lines, execution, records, index):
    event = execution["event"]
    node_name, shader = ("GeoSphere001", "HGRP/Effect/VFXBaseV2") if event == 88 else ("CharFloorEffect", "HGRP/Effect/VFXDistanceField")
    source_path, frame_path, links_path = STAGE / "source/stage-source.json", STAGE / "stage-frame-audit.json", STAGE / "character-program-links.json"
    source, frame, link_document = read(source_path), read(frame_path), read(links_path)
    need(frame["status"] == "PASS" and link_document["status"] == "PASS" and
         proof(source_path)["sha256"] == frame["sourceDTOSha256"].lower(),
         "Frozen original stage source/frame/link audit changed")
    node = one((n for n in source["nodes"] if n["name"] == node_name), "Original stage node missing")
    material_pointer = one(node["materials"], "Original stage material slot is not unique")["target"]
    material = one((m for m in source["materials"] if m["source"] == material_pointer), "Direct original material PPtr unresolved")
    need(material["shaderName"] == shader, "Direct original stage shader identity changed")
    mesh = one((m for m in source["meshes"] if m["source"] == node["meshFilter"]["mesh"]["target"]), "Direct original mesh PPtr unresolved")
    mesh_path = Path(mesh["path"])
    need(proof(mesh_path)["sha256"] == mesh["sha256"].lower(), "Original stage mesh source changed")
    geometry = stage_mesh(cap, execution, records, mesh_path)
    ps, vs = original_program(index, execution["pixelProgram"]), original_program(index, execution["vertexProgram"])
    desired = {ps["original"]["sha256"], vs["original"]["sha256"]}
    pairs = [p for p in link_document["links"] if p["shader"] == shader and desired == {b["sha256"].lower() for b in p["dxbc"]}]
    need(pairs and len({(p["subshaderIndex"], p["passIndex"]) for p in pairs}) == 1, "Stage exact pair/pass ambiguous")
    pair = pairs[0]
    shader_path = STAGE / "shaders" / shader.replace("/", "_") / "serialized_shader.json"
    document = read(shader_path)
    state = document["m_SubShaders"][pair["subshaderIndex"]]["m_Passes"][pair["passIndex"]]["m_State"]
    resolved = resolved_state(state, material, document, execution, records)
    scan = shader_scan(ps)
    need(not scan["discardKillClipInstructions"] and not scan["shaderDepthOrCoverageDeclarations"] and
         not scan["UAVStoreAtomicSyncInstructions"], "Stage88/89 PS has an unreviewed DSV side effect")
    constants, raw_constants = [], {}
    for slot in range(5 if event == 88 else 3):
        raw, evidence = stage_window(cap, lines, event, "VS", slot, execution["pixelProgram"])
        constants.append(evidence); raw_constants[slot] = raw
    object_slot = 3 if event == 88 else 2
    old = one((r for r in frame["records"] if r["node"] == node_name and r["psRuntimeHash"] == execution["pixelProgram"]),
              "Earlier direct source stage identity missing")
    old_object = Path(old["perDraw"]["first256"])
    need(raw_constants[object_slot][:256] == old_object.read_bytes(), "Current captured stage object packet differs from original stage proof")
    writes_stencil = bool(resolved["stencilWriteMask"]["value"]) and any(resolved["stencilOp"][k]["value"] != 0 for k in ("pass", "fail", "zFail"))
    result = dict(identified=True, shader=shader, node=node_name, sourceEvidence=proof(source_path), sourceFrame=proof(frame_path),
        sourceProgramLinks=proof(links_path), originalShaderLab=proof(shader_path),
        originalNode=node["source"], originalRenderer=node["renderer"]["source"], originalMeshPointer=node["meshFilter"]["mesh"],
        originalMaterialPointer=node["materials"][0], originalMaterialFloats=material["floats"],
        geometry=geometry, sourceVS=vs, sourcePS=ps, fullVSScan=shader_scan(vs), fullPSScan=scan, resolvedSourceState=resolved,
        exactProgramPairs=[{k: p[k] for k in ("shader", "lod", "subshaderIndex", "passIndex", "passName", "nativeEntry", "parameterEntry", "keywords")} for p in pairs],
        physicalVSConstantWindows=constants, objectInstanceZeroFirst256=dict(file=proof(old_object),
            windowSHA256=hashlib.sha256(raw_constants[object_slot][:256]).hexdigest(), exactOriginalStagePacket=True,
            matrixFirst16Float32=list(struct.unpack_from("<16f", raw_constants[object_slot])),
            row4UInt32=list(struct.unpack_from("<4I", raw_constants[object_slot], 64)),
            row5UInt32=list(struct.unpack_from("<4I", raw_constants[object_slot], 80))),
        actualVertexBindings=selected(last(records, execution["logLine"], "IASetVertexBuffers")),
        actualInputLayout=selected(last(records, execution["logLine"], "IASetInputLayout")),
        capturedVertexInputViews=[dict(header=proof(p), pool=proof(p.with_suffix(".buf")),
            layout=p.read_text(encoding="utf-8-sig").split("vertex-data:", 1)[0])
            for p in sorted(cap.glob(f"{event:06d}-vb*-vs=*-ps=*.txt"))],
        writesDepth=True, writesStencil=writes_stencil, stageIsDistinctFromCharacterUI=True,
        qualification="Exact captured geometry bytes + original mesh/renderer/material PPtrs + physical object packet + exact VS/PS/pass. Native D3D state object descriptions and numeric viewport/scissor remain unexported.")
    need(resolved["zWrite"]["value"] == 1 and resolved["zTest"]["value"] == 4 and resolved["alphaToMask"]["value"] == 0,
         "Original stage88/89 ZWrite1/LEqual/A2C0 changed")
    if event == 88:
        need(resolved["culling"]["value"] == 1 and resolved["stencilOp"]["comp"]["value"] == 8 and
             all(resolved["stencilOp"][k]["value"] == 0 for k in ("pass", "fail", "zFail")),
             "Original Wall88 CullFront/Always/Keep changed")
        frozen_path = REPO / "Tests~/ZMD_URP/Research/NativeMenuWallVertex_20261115/captured-unity-v1/captured-wall-unity-input.json"
        frozen = read(frozen_path)
        material_file = Path(frozen["vertexConstants"][4]["path"])
        original_material = material_file.read_bytes()
        need(raw_constants[4][:len(original_material)] == original_material, "Wall88 VS material packet differs from frozen original")
        result["frozenOriginalVertexMaterialPacket"] = dict(source=proof(frozen_path), file=proof(material_file),
            lengthBytes=len(original_material), currentWindowPrefixExact=True)
        result["depthDependency"] = "Distinct GeoSphere001 writer: cannot replace by SphereOutside53, whose mesh/index count/VS differ. For DSV-only replay preserve the original88 position-producing VS operands/branches and state; original PS has no discard/depth/coverage side effect."
        result["actualVertexResourceBinding"] = selected(last(records, execution["logLine"], "VSSetShaderResources"))
        result["positionProducingVSInstructionProof"] = [dict(line=i + 1, instruction=s.strip())
            for i, s in enumerate(disassemble(Path(vs["original"]["path"]), vs["original"]["sha256"], 0x80))
            if 149 <= i + 1 <= 173 or "0x3a83126f" in s]
        result["positionKernelBoundary"] = "Retain the original active camera-radial offset literal0x3a83126f and original source-absolute/relative-projection operand order. A generic object-to-clip transform alone is not the original88 vertex program. Physical shader/object/material/camera windows above are original inputs, not CPU-fitted geometry."
        result["source53EquivalentCertified"] = False
        outside = one((r for r in executions(records) if r["event"] == 53), "SphereOutside53 missing")
        need(outside["vertexProgram"] != execution["vertexProgram"] and
             "IndexCountPerInstance:2304" in outside["command"] and "IndexCountPerInstance:5400" in execution["command"],
             "SphereOutside53/Wall88 distinct actual geometry/program contract changed")
        result["source53Comparison"] = dict(source53VertexProgram=outside["vertexProgram"],
            source88VertexProgram=execution["vertexProgram"], source53DrawCommand=outside["command"],
            source88DrawCommand=execution["command"],
            source53Mesh=proof(STAGE / "source/SphereOutside.mesh.json"), source88Mesh=proof(mesh_path),
            source53VertexCount=read(STAGE / "source/SphereOutside.mesh.json")["m_VertexCount"],
            source88VertexCount=geometry["vertexCount"], samePositionOrIndexSequence=False)
    else:
        need(resolved["culling"]["value"] == 2 and resolved["stencilRef"]["value"] == 0 and
             resolved["stencilWriteMask"]["value"] == 32 and resolved["stencilOp"]["pass"]["value"] == 2 and
             resolved["stencilOp"]["comp"]["value"] == 8 and
             all(resolved["stencilOp"][k]["value"] == 0 for k in ("fail", "zFail")),
             "Original Floor89 CullBack/Always/Replace0 Mask32 changed")
        result["stencilConsumerBoundary"] = "Replace ref0 through WriteMask32 clears only bit32; cannot change Outline94's readMask16, nor90..93 CompAlways. Full source stencil bytes still differ."
    return result


def floor54_to89_evidence(cap, lines, active, records, index, floor):
    before = one((e for e in active if e["event"] == 54), "Floor54 draw missing")
    after = one((e for e in active if e["event"] == 89), "Floor89 draw missing")
    need(before["vertexProgram"] == after["vertexProgram"] == "b3d90b261d528645", "Floor54/89 VS changed")
    old_geometry = stage_mesh(cap, before, records, Path(floor["geometry"]["originalMesh"]["path"]))
    need(old_geometry["positionWindowSHA256"] == floor["geometry"]["positionWindowSHA256"] and
         old_geometry["indexWindowSHA256"] == floor["geometry"]["indexWindowSHA256"], "Floor54/89 geometry differs")
    windows = []
    for slot in range(3):
        raw_a, proof_a = stage_window(cap, lines, 54, "VS", slot, before["pixelProgram"])
        raw_b, proof_b = stage_window(cap, lines, 89, "VS", slot, after["pixelProgram"])
        size = 256 if slot == 2 else len(raw_a)
        need(raw_a[:size] == raw_b[:size], "Floor54/89 position-producing constants differ")
        windows.append(dict(slot=slot, before=proof_a, after=proof_b, comparedLengthBytes=size,
            comparedSHA256=hashlib.sha256(raw_a[:size]).hexdigest(), exact=True,
            reason="Instance0 uses only cb2 rows0..10; compare all16 first-instance rows." if slot == 2 else "Compare complete physical camera/global window."))
    assembly = disassemble(Path(floor["sourceVS"]["original"]["path"]), floor["sourceVS"]["original"]["sha256"], 0x80)
    need(any(s.strip() == "ishl r0.x, v5.x, l(0x00000004)" for s in assembly), "Floor source instance stride changed")
    need("InstanceCount:1" in before["command"] and "StartInstanceLocation:0" in before["command"] and
         "InstanceCount:1" in after["command"] and "StartInstanceLocation:0" in after["command"], "Floor instance selector changed")
    dynamic_rows = sorted({int(m[1]) for s in assembly for m in re.finditer(r"cb2\[r0.x \+ (\d+)\]", s)})
    need(dynamic_rows == [0, 1, 2, 3, 6, 7, 8, 9, 10], "Floor position operand rows changed")
    raster_a, raster_b = last(records, before["logLine"], "RSSetState"), last(records, after["logLine"], "RSSetState")
    need(raster_a["args"] == raster_b["args"], "Floor54/89 actual rasterizer object differs")
    pre_ps = shader_scan(original_program(index, before["pixelProgram"]))
    need(not pre_ps["discardKillClipInstructions"] and not pre_ps["shaderDepthOrCoverageDeclarations"], "Floor54 PS changes depth/coverage")
    return dict(beforeEvent=54, afterEvent=89, sameOriginalVSProgram=True, completeVSDisassembly=assembly_proof(assembly),
        positionGeometry=old_geometry, exactPositionAndIndexBytes=True, physicalPositionOperandComparisons=windows,
        consumedDynamicObjectRows=dynamic_rows, actualRasterizerBefore=selected(raster_a), actualRasterizerAfter=selected(raster_b),
        sameNativeRasterizerStateObject=True, beforePS=pre_ps, afterPS=floor["fullPSScan"],
        clipPositionOperandsAndProgramByteExact=True,
        depthIdempotenceConditional="With the same viewport depth transform and coverage grid,54 and89 produce identical raster depth.54 has no PS discard/depth/coverage output;75..77 do not write depth,78..87 use Equal, and88 uses LEqual. Therefore89 either rewrites equal floor depth or fails behind a nearer sample. No PS color/texture value is required for this conditional depth argument.",
        bit16ConsumerEquivalentIfDepthConditionHolds=True, completeDSVBitsEquivalent=False,
        remainingBoundary="54 and89 inherit different RSSetViewports/Scissor binding calls whose numeric values were not exported. Consequently source raster-depth/sample equality remains conditional; a private producer can explicitly require a shared viewport/grid instead of inferring raw source values.",
        beforeViewport=selected(last(records, before["logLine"], "RSSetViewports")),
        afterViewport=selected(last(records, after["logLine"], "RSSetViewports")))


def existing_wall_asset():
    mesh = PROJECT / "Assets/EndfieldPreview/NativeStage061736/Meshes/GeoSphere001.asset"
    metadata = mesh.with_suffix(".asset.meta")
    scene = PROJECT / "Assets/EndfieldPreview/EndministratorPreview.unity"
    guid = one(re.findall(r"(?m)^guid: ([\da-f]{32})$", metadata.read_text(encoding="utf-8-sig")), "Wall mesh GUID missing")
    text = scene.read_text(encoding="utf-8-sig")
    blocks = re.split(r"(?m)^--- ", text)
    filters = [b for b in blocks if b.startswith("!u!33 ") and "guid: " + guid in b]
    mesh_filter = one(filters, "Existing Viewer wall MeshFilter is not unique")
    go_id = re.search(r"m_GameObject: \{fileID: (\d+)\}", mesh_filter)[1]
    game_object = one((b for b in blocks if b.startswith("!u!1 &" + go_id + "\n")), "Existing wall GameObject missing")
    renderer = one((b for b in blocks if b.startswith("!u!23 ") and f"m_GameObject: {{fileID: {go_id}}}" in b), "Existing wall MeshRenderer missing")
    return dict(mesh=proof(mesh), metadata=proof(metadata), guid=guid, scene=proof(scene), gameObjectFileID=go_id,
        gameObjectName=re.search(r"(?m)^  m_Name: (.+)$", game_object)[1],
        active=int(re.search(r"(?m)^  m_IsActive: (\d+)$", game_object)[1]),
        rendererEnabled=int(re.search(r"(?m)^  m_Enabled: (\d+)$", renderer)[1]),
        rendererMaterialGUIDs=re.findall(r"guid: ([\da-f]{32})", renderer),
        reusableWithoutImport=True,
        qualification="Read-only existing serialized mesh/GUID/unique scene binding. This does not certify current stage material color or any live Editor state.")


def prefix_depth_only_evidence(prefix, records, cap, index, links):
    programs, assemblies = {}, {}
    for runtime, digest in PREFIX_PROGRAM_SHAS.items():
        program = original_program(index, runtime)
        need(program["original"]["sha256"] == digest, "Frozen prefix program changed")
        assembly = disassemble(Path(program["original"]["path"]), digest, 0x80)
        programs[runtime], assemblies[runtime] = program, assembly
        program["completeDisassembly"] = assembly_proof(assembly)
    scans = []
    for runtime in ("e1a2c63553bc7635", "5d6113a79b0bfd6f", "2e8c1ab6b13038cf"):
        assembly = assemblies[runtime]
        opcodes = [s.strip().split(" ", 1)[0] for s in assembly if s.strip() and not s.strip().startswith("//")]
        forbidden = [op for op in opcodes if re.match(r"(?:discard|kill|clip|dcl_uav|store|atomic|imm_atomic|sync)(?:_|$)", op)]
        outputs = [dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(assembly) if s.strip().startswith("dcl_output")]
        signatures = [dict(line=i + 1, text=s.strip()) for i, s in enumerate(assembly) if "SV_" in s]
        need(not forbidden and not any(re.search(r"depth|coverage|clipdistance|culldistance", s, re.I)
             for s in assembly), "Prefix PS has an unreviewed coverage/depth/side-effect operation")
        need([s["instruction"] for s in outputs] == ["dcl_output o0.xyzw", "dcl_output o1.xyzw"],
             "Prefix PS output contract changed")
        scans.append(dict(runtimeHash=runtime, original=programs[runtime]["original"],
            completeDisassembly=programs[runtime]["completeDisassembly"], completeInstructionScan=True,
            discardKillClipInstructions=[], shaderDepthOrCoverageSemantics=[], UAVStoreAtomicSyncInstructions=[],
            outputDeclarations=outputs, semanticSignatureLines=signatures,
            forcedAlphaOne=[dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(assembly)
                if s.strip() == "mov o0.w, l(0x3f800000)"]))
    families = []
    for name, source, target, expected_lines in (
            ("unmasked", "784f11ae11c97112", "303f45d5266d0369", 319),
            ("masked", "ea3b0461ae572be3", "1041f0408b0e4fc3", 324)):
        # Simultaneous token replacement: avoid cascading14->12 and16->14.
        mapping = {14: 12, 15: 13, 16: 14}
        normalized = [re.sub(r"(cb3|CB3)\[(\d+)\]", lambda m:
            m[1] + "[" + str(mapping.get(int(m[2]), int(m[2]))) + "]", s) for s in assemblies[source]]
        need(len(normalized) == expected_lines and normalized == assemblies[target],
             "Skin/Cloth full VS differs beyond known material CB layout")
        families.append(dict(name=name, skinVS=source, clothVS=target, fullDisassembliesEqualAfterNormalization=True,
            normalization=dict(CB3DeclarationCount="16->14", materialWidthAndZOffsetRow="14->12", averageNormalRow="15->13"),
            skinNormalizedDisassembly=assembly_proof(normalized), clothDisassembly=assembly_proof(assemblies[target]),
            materialCBLayout=dict(skinWidthZOffset="cb3[14].xy", skinAverageNormal="cb3[15].x",
                clothWidthZOffset="cb3[12].xy", clothAverageNormal="cb3[13].x")))
    masks = []
    for execution in prefix:
        event, runtime = execution["event"], execution["vertexProgram"]
        assembly = assemblies[runtime]
        mask_samples = [dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(assembly)
                        if "sample_l" in s and re.search(r"\bt1\.", s)]
        need(len(mask_samples) == (1 if event in (91, 93) else 0), "Unexpected outline mask sampling")
        need(execution["characterSourceState"]["resolvedSourceState"]["alphaToMask"]["value"] == 0,
             "Original prefix enables alpha-to-coverage")
        row = dict(event=event, hasOutlineMask=bool(mask_samples), maskSampling=mask_samples,
            alphaToMask=execution["characterSourceState"]["resolvedSourceState"]["alphaToMask"],
            geometrySuffixFirstLine=249 if mask_samples else 246, geometrySuffixLastLine=315 if mask_samples else 311,
            materialCBOperations=[dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(assembly) if "cb3[" in s])
        if mask_samples:
            need(mask_samples[0]["line"] == 261 and "l(0x00000000)" in mask_samples[0]["instruction"],
                 "Original mask is no longer explicit LOD0")
            exact = execution["characterSourceState"]["exactProgramPairs"][0]
            shader = "HGRP/CharacterNPR_Skin" if event == 91 else "HGRP/CharacterNPR"
            reflection = one((r for r in links["reflections"] if r["shader"] == shader and
                r["entry"] == exact["parameterEntry"]), "Original mask reflection missing")
            bindings = [b for ds in reflection["descriptorSets"] for b in ds["bindings"]
                        if b["name"] in ("_OutlineMask", "s_linear_repeat_sampler")]
            need({b["name"] for b in bindings} == {"_OutlineMask", "s_linear_repeat_sampler"},
                 "Original mask/reflection symbols changed")
            row.update(reflection=dict(shader=shader, entry=reflection["entry"], sha256=reflection["sha256"], bindings=bindings),
                actualMaskBinding=selected(last(records, execution["logLine"], "VSSetShaderResources")),
                actualSamplerBinding=selected(last(records, execution["logLine"], "VSSetSamplers")),
                maskDescriptor=proof(one(cap.glob(f"{event:06d}-vs-t1=*-vs=*-ps=*.dsc"), "Source mask descriptor missing")),
                sourceUses="t1 RG LOD0; R scales XY hull expansion, G scales Z offset; BaseUV derives from cb3[10].")
        else:
            need(not any(re.search(r"\bt1\b", s) for s in assembly), "Unmasked VS unexpectedly declares t1")
            row["sourceUses"] = "No t1 declaration/sample; maskRG=(1,1) in this source geometry family."
        masks.append(row)
    hull_path = REPO / "ZMD_URP/Runtime/Shaders/EndfieldNativeRimDepth.hlsl"
    hull = hull_path.read_text(encoding="utf-8-sig")
    return dict(originalProgramCount=len(programs), originalDXBCPrograms=list(programs.values()),
        allSevenOriginalProgramsSHAAndFNVLocked=True, fullOriginalPSScans=scans,
        normalizedCompleteVSFamilies=families, maskAndA2CByDraw=masks,
        minimalImplementationScope="A dedicated no-discard constant fragment may omit original lighting/color for90..93 DSV-only continuation if original hull geometry, source state, alphaToMask0, grid/camera and prior DSV are preserved. This is source dependency eligibility, not implemented or GPU validated raster parity.",
        forbiddenShortcut="Do not reuse EndfieldRimDepthHullFragment: it calls EndfieldNativePreGBClip, introducing a clip absent from all three original90..93 PS programs.",
        existingClipFragment=dict(file=proof(hull_path), sourceContainsPreGBClip="EndfieldNativePreGBClip" in hull),
        reuseCandidateFiles=[proof(REPO / "ZMD_URP/Runtime/Shaders" / p)
            for p in ("EndfieldOutlineNative.hlsl", "EndfieldOutlineGeometry.hlsl")],
        reuseBoundary="The full Skin/Cloth VS bytecode normalization is proven. Post-skinning geometry reuse was inspected, but current Unity skinning vs original palette, source sampler descriptors, numeric viewport/scissor and sample coverage are not certified by this audit.")


def run():
    cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Unique Ardelia capture2 required")
    log = cap / "log.txt"
    need(proof(log)["sha256"] == "decf11a82580d70fd438bbf33c95363eb1e6ad3e906cdc932c4a91cf1dc83129",
         "Frozen original capture2 log changed")
    lines = log.read_text(encoding="utf-8-sig").splitlines()
    records = api_records(lines)
    active = executions(records)
    order = read(OUT / "pregb-depth-order-source-manifest.json")
    depth = read(OUT / "outline-scene-depth-copy-source-audit.json")
    need(order["passed"] and depth["passed"] and depth["sourceDSV"] == DSV, "Upstream source audit changed")
    material_path = Path(order["sourceMaterials"]["path"])
    need(proof(material_path)["sha256"] == order["sourceMaterials"]["sha256"], "Original material DTO changed")
    materials, index, links = read(material_path)["materials"], extended_index(read(INDEX)), read(LINKS)
    bounded = [r for r in records if 55 <= r["event"] <= 94]
    names = Counter(r["api"] for r in bounded)
    need(not any(n.startswith(("Copy", "Resolve", "Update", "Map", "OMSetRenderTargetsAnd")) for n in names),
         "Unreviewed direct mutation/combined-UAV API in55..94")
    clears = [r for r in bounded if r["api"].startswith("Clear")]
    need(not any(DSV in str(r) or r["api"] == "ClearDepthStencilView" for r in clears),
         "New finalDSV clear in55..94")
    draws, dispatches = [], []
    for execution in active:
        if not 55 <= execution["event"] <= 94:
            continue
        if execution["operation"].startswith("Dispatch"):
            need(not any(x["resource"] == DSV for x in execution["unorderedAccess"].values()),
                 "Compute UAV aliases finalDSV")
            dispatches.append(execution)
            continue
        row = dict(execution)
        for key, api in (("actualOMTargets", "OMSetRenderTargets"), ("actualDepthStencilState", "OMSetDepthStencilState"),
                         ("actualRasterizerState", "RSSetState"), ("viewportBinding", "RSSetViewports"),
                         ("scissorBinding", "RSSetScissorRects")):
            row[key] = selected(last(records, execution["logLine"], api))
            row[key]["inheritedFromEarlierEvent"] = row[key]["event"] != execution["event"]
        if 78 <= execution["event"] <= 87 or 90 <= execution["event"] <= 94:
            row["characterSourceState"] = character_state(cap, execution, records, order, materials, index, links)
        elif execution["event"] in (75, 76, 77):
            row["sourceState"] = deferred_source_state(execution, records, index)
        elif execution["event"] in (88, 89):
            row["sourceState"] = stage_source_state(cap, lines, execution, records, index)
        elif execution["event"] in (73, 74):
            path = Path("D:/ZMD_unpack/work/source_shadow_recovery/shaders/HGRP_ScreenSpaceShadowResolve/serialized_shader.json")
            state = read(path)["m_SubShaders"][0]["m_Passes"][execution["event"] - 73]["m_State"]
            digest = {73: "5523ba1e0b229df37ba45fd0941112c543cf3af20ef634854ab1911facbabd11",
                      74: "1f30e122a6d9c3257fdc2cc3bdc2b72ef60f7d1926138f89dbd6962c7fa24c52"}[execution["event"]]
            original_ps = path.parent / (digest.upper() + ".dxbc")
            need(proof(original_ps)["sha256"] == digest and fnv0(original_ps.read_bytes()) == execution["pixelProgram"],
                 "Original Resolve73/74 PS identity changed")
            need(state["zWrite"] == dict(val=0, name="<noninit>") and
                 all(state["stencilOp"][k] == dict(val=0, name="<noninit>") for k in ("pass", "fail", "zFail")),
                 "Original Resolve73/74 no-write state changed")
            row["sourceState"] = dict(shader="HGRP/ScreenSpaceShadowResolve", originalShaderLab=proof(path),
                originalPS=proof(original_ps), originalPSFNVMatchesActualBinding=True,
                passName=state["m_Name"], state={k: state[k] for k in ("zWrite", "zTest", "stencilOp", "stencilRef", "stencilReadMask")},
                writesDepth=False, writesStencil=False,
                qualification="Original serialized pass, corroborated by actual captured PS binding; full native state descriptor absent.")
        elif (execution.get("depthStencil") or {}).get("resource") == DSV:
            row["sourceState"] = dict(identified=False, writesDepth=None, writesStencil=None,
                reason="Actual draw and native state handle are captured; no exact source pass/material or complete native state descriptor established here. Do not infer no-write from the ref or from a different draw.")
        draws.append(row)
    source_draws = [r for r in draws if (r["depthStencil"] or {}).get("resource") == DSV]
    need([r["event"] for r in source_draws] == list(range(73, 95)), "SourceDSV actual draw sequence changed")
    prefix = [r for r in source_draws if 90 <= r["event"] <= 93]
    for row in prefix:
        st = row["characterSourceState"]["resolvedSourceState"]
        need(st["zTest"]["value"] == 2 and st["zWrite"]["value"] == 1 and st["culling"]["value"] == 1
             and st["stencilOp"]["pass"]["value"] == 2 and st["stencilOp"]["fail"]["value"] == 0
             and st["stencilOp"]["zFail"]["value"] == 0 and st["stencilRef"]["value"] == 36
             and st["stencilWriteMask"]["value"] == 255, "Original Outline90..93 continuation state changed")
    outline = one((r for r in source_draws if r["event"] == 94), "Outline94 missing")
    st = outline["characterSourceState"]["resolvedSourceState"]
    need(st["zWrite"]["value"] == 1 and st["stencilOp"]["comp"]["value"] == 6 and
         st["stencilReadMask"]["value"] == 16 and st["stencilRef"]["value"] == 16,
         "Outline94 dynamic ZWrite1 / NotEqual16 contract changed")
    prefix_evidence = prefix_depth_only_evidence(prefix, records, cap, index, links)
    floor = one((r["sourceState"] for r in source_draws if r["event"] == 89), "Floor89 source state missing")
    floor_equivalence = floor54_to89_evidence(cap, lines, active, records, index, floor)
    dsv_descriptor = one(cap.glob("000094-oD=*-vs=*-ps=*.dsc"), "Outline94 DSV descriptor missing")
    transparent = []
    for execution in active:
        if execution["event"] not in (104, 105, 110, 111):
            continue
        known = any(p["runtimeHash"] == execution["pixelProgram"] for p in index)
        ps = original_program(index, execution["pixelProgram"]) if known else None
        pairs = [p for p in links["links"] if ps and any(b["sha256"].lower() == ps["original"]["sha256"] for b in p["dxbc"])]
        transparent.append(dict(event=execution["event"], pixelProgram=execution["pixelProgram"],
            vertexProgram=execution["vertexProgram"], passNames=sorted({p["passName"] for p in pairs}),
            originalProgramIdentifiedInCharacterIndex=known,
            actualDepthStencilState=selected(last(records, execution["logLine"], "OMSetDepthStencilState")),
            beforeOutline94=False, canAffectOutline94Entry=False))
    return dict(schema="endfield-ardelia-outline-final-dsv-continuation-source-v1", passed=True,
        scope="Original capture2 API execution-state audit55..94, exact character90..94 geometry/program/material state, complete75..77 Deferred pass resolution and88/89 stage writer dependencies. No Unity/GPU, PS evaluation, pixel coverage, full native D3D state export, numeric viewport/scissor or production modification.",
        extractor=proof(Path(__file__)), sourceLog=proof(log), sourceDSV=DSV,
        outline94DSVDescriptor=dict(file=proof(dsv_descriptor), values=dict(x.split("=", 1)
            for x in shlex.split(dsv_descriptor.read_text(encoding="utf-8-sig")))),
        upstream=[proof(OUT / n) for n in ("outline-scene-depth-copy-source-audit.json", "pregb-depth-order-source-manifest.json")],
        sourceMaterialDTO=proof(material_path), sourceProgramIndex=proof(INDEX), sourceProgramLinks=proof(LINKS),
        complete55Through94APICounts=dict(sorted(names.items())), actualRasterExecutions=draws,
        actualComputeExecutions=dispatches, finalDSVActualDrawEvents=[r["event"] for r in source_draws],
        executionCounts=dict(raster=len(draws), compute=len(dispatches), finalDSVDraws=len(source_draws),
            exactCharacterProgramMaterialGeometryDraws=15, knownSerializedReadOnlyDSVDraws=5,
            exactStageWriterDraws=2, unresolvedDSVWriteStateDraws=0),
        directCopyResolveUpdateMapOperations=[], clearOperations=[selected(r) for r in clears],
        finalDSVClearOperations=[],
        temporaryFinalDSVBindingsWithoutExecution=[selected(r) for r in bounded if r["api"] == "OMSetRenderTargets"
            and r["event"] in (55, 58) and targets(r).get("D", {}).get("resource") == DSV],
        outline90Through93Continuation=[dict(event=r["event"], geometry=r["characterSourceState"]["geometry"],
            vertexProgram=r["vertexProgram"], pixelProgram=r["pixelProgram"],
            resolvedSourceState=r["characterSourceState"]["resolvedSourceState"],
            actualDepthStencilState=r["actualDepthStencilState"], actualRasterizerState=r["actualRasterizerState"])
            for r in prefix],
        continuationWriteCondition="For a sample inside the actual viewport/scissor and nonculled Front-cull hull, with no PS discard and source Less depth test passing, original resolved _ZWrite1 stores interpolated outline depth and stencil Pass Replace writes36 through mask255. Since36&16=0, a prior bit16=1 can be cleared. No covered sample count or actual changed pixel is asserted.",
        forward78Through87="Original resolved state is ZTest Equal, _ZWrite1 and stencil Keep. These are depth-enabled actual draws; Equal passing samples can rewrite equal stored depth. Do not misread serialized dynamic _ZWrite val0 as Off.",
        prefixDepthOnlySourceDependency=prefix_evidence,
        additionalStageWriters=dict(events=[88, 89], distinctDepthWriter88=True,
            wall88=one((r["sourceState"] for r in source_draws if r["event"] == 88), "Wall88 missing"),
            existingViewerWallAsset=existing_wall_asset(), floor54To89=floor_equivalence,
            minimumNonIdempotentDepthContinuation=[88, 90, 91, 92, 93],
            fullDSVContinuationAlsoNeeds89Stencil32=True,
            omit89ForReadMask16ConsumerCertified=False),
        transparentStagesAfter94=transparent,
        unresolvedStateDraws=[r["event"] for r in source_draws if r.get("sourceState", {}).get("identified") is False],
        knownReadOnlyFullscreenDSVDraws=[73, 74, 75, 76, 77],
        viewportScissorBoundary=dict(numericViewportExported=False, numericScissorExported=False,
            outline94Viewport=outline["viewportBinding"], outline94Scissor=outline["scissorBinding"],
            explanation="The log records NumViewports/NumRects and CPU pointers only. Descriptors give2560x1600 attachments, not actual viewport origins/extents or scissor rectangles.94 inherits78 bindings; complete raster coverage equivalence is not proven."),
        nativeStateBoundary=dict(fullDepthStencilDescriptionsExported=False, fullRasterizerDescriptionsExported=False,
            actualBoundObjectHandlesAndStencilRefProven=True, exactSourcePassAndMaterialResolutionProven=True,
            arbitrarySRPOverridesExcluded=False),
        cloneDecision=dict(source58FinalDSVEqualsOutline94EntryCertified=False, directSource58CloneAuthorizedByEvidence=False,
            reason="The source58-cutpoint product stops after54.75..77 are now proven serialized no-write Deferred passes. Original88 is a distinct stage depth writer;89 writes depth plus stencil bit32;90..93 are later Outline depth/stencil writers. A clone alone cannot claim94 entry parity.",
            minimumNextEvidence=["Restore distinct88 GeoSphere001 writer with its exact position-producing VS/current-camera operands/state. SphereOutside53 cannot replace it.",
                "For complete source DSV preserve89 stencil bit32 too; omitting89 for94's readMask16 requires the documented shared viewport/depth-grid continuation contract.",
                "Restore90..93 original Skin/CharacterNPR Outline VS/PS/material/clipping/state/geometry prefix into a private94-entry DSV, or prove their relevant coverage absent with original evidence.",
                "Do not replay the Hair94 shader over Skin/Cloth meshes as a substitute for their original programs.",
                "Qualify the resulting private94-entry DSV jointly with producer frame/camera, D32S8 instance/size/MSAA/origin and raw58 sampling product before removing input/output URP bridges."],
            raw58SamplingProductUnchanged=True),
        GPUExecuted=False, PSArithmeticEvaluated=False, pixelDifferenceMeasured=False, productionModified=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps(dict(passed=True, finalDSVActualDrawEvents=report["finalDSVActualDrawEvents"],
        depthStencilContinuationEvents=[r["event"] for r in report["outline90Through93Continuation"]],
        additionalStageWriterEvents=report["additionalStageWriters"]["events"],
        knownReadOnlyFullscreenEvents=report["knownReadOnlyFullscreenDSVDraws"],
        unresolvedStateDraws=report["unresolvedStateDraws"], source58CloneCertified=False, output=str(args.output))))


if __name__ == "__main__":
    main()

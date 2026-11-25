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
from fur_instruction_oracle import disassemble
from outline_material_inputs_audit import CAPTURES, INDEX, LINKS, PROJECT, fnv0, read

REPO = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource"
OUTPUT = OUT / "outline-final-dsv-continuation-source-audit.json"
DSV = "0x00000018B53158A0"
SHADERS = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1")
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
    records = api_records(log.read_text(encoding="utf-8-sig").splitlines())
    active = executions(records)
    order = read(OUT / "pregb-depth-order-source-manifest.json")
    depth = read(OUT / "outline-scene-depth-copy-source-audit.json")
    need(order["passed"] and depth["passed"] and depth["sourceDSV"] == DSV, "Upstream source audit changed")
    material_path = Path(order["sourceMaterials"]["path"])
    need(proof(material_path)["sha256"] == order["sourceMaterials"]["sha256"], "Original material DTO changed")
    materials, index, links = read(material_path)["materials"], read(INDEX), read(LINKS)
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
        scope="Original capture2 API execution-state audit55..94 and exact character90..94 geometry/program/material state. No Unity/GPU, PS evaluation, pixel coverage, full native D3D state export, numeric viewport/scissor or production modification.",
        extractor=proof(Path(__file__)), sourceLog=proof(log), sourceDSV=DSV,
        outline94DSVDescriptor=dict(file=proof(dsv_descriptor), values=dict(x.split("=", 1)
            for x in shlex.split(dsv_descriptor.read_text(encoding="utf-8-sig")))),
        upstream=[proof(OUT / n) for n in ("outline-scene-depth-copy-source-audit.json", "pregb-depth-order-source-manifest.json")],
        sourceMaterialDTO=proof(material_path), sourceProgramIndex=proof(INDEX), sourceProgramLinks=proof(LINKS),
        complete55Through94APICounts=dict(sorted(names.items())), actualRasterExecutions=draws,
        actualComputeExecutions=dispatches, finalDSVActualDrawEvents=[r["event"] for r in source_draws],
        executionCounts=dict(raster=len(draws), compute=len(dispatches), finalDSVDraws=len(source_draws),
            exactCharacterProgramMaterialGeometryDraws=15, knownSerializedReadOnlyDSVDraws=2, unresolvedDSVWriteStateDraws=5),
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
        transparentStagesAfter94=transparent,
        unresolvedStateDraws=[r["event"] for r in source_draws if r.get("sourceState", {}).get("identified") is False],
        knownReadOnlyFullscreenDSVDraws=[73, 74],
        viewportScissorBoundary=dict(numericViewportExported=False, numericScissorExported=False,
            outline94Viewport=outline["viewportBinding"], outline94Scissor=outline["scissorBinding"],
            explanation="The log records NumViewports/NumRects and CPU pointers only. Descriptors give2560x1600 attachments, not actual viewport origins/extents or scissor rectangles.94 inherits78 bindings; complete raster coverage equivalence is not proven."),
        nativeStateBoundary=dict(fullDepthStencilDescriptionsExported=False, fullRasterizerDescriptionsExported=False,
            actualBoundObjectHandlesAndStencilRefProven=True, exactSourcePassAndMaterialResolutionProven=True,
            arbitrarySRPOverridesExcluded=False),
        cloneDecision=dict(source58FinalDSVEqualsOutline94EntryCertified=False, directSource58CloneAuthorizedByEvidence=False,
            reason="The source58-cutpoint product stops after54. Original90..93 are real later Outline draws with resolved depth/stencil writes;75..77 and88..89 still lack full write-state closure here. A clone alone cannot claim94 entry parity.",
            minimumNextEvidence=["Close75..77 and UI-stage88..89 exact original pass/material or native D3D depth/stencil descriptions.",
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
        unresolvedStateDraws=report["unresolvedStateDraws"], source58CloneCertified=False, output=str(args.output))))


if __name__ == "__main__":
    main()

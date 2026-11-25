#!/usr/bin/env python3
"""Freeze cached Wall88 DSV-only inputs and active original VS position slice.

Offline files and bounded original VS arithmetic only. No Unity, native replay,
GPU, PS arithmetic, replacement assets or production changes.
"""
from __future__ import annotations
import argparse
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_depth_producers_followup_audit import STAGE, original, row, words, stage_window
from ardelia_stage_depth_asset_contract import asset_proof, packed, transpose_columns
from outline_material_inputs_audit import PROJECT, read
from outline_prelight_oracle import OriginalSlice
from prepare_rim_tint_native_slice import source_program

ROOT = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource/OpaqueOutlinePrefix/Wall88"
CONTINUATION = PROJECT / "TestResults/ArdeliaFurSource/outline-final-dsv-continuation-source-audit.json"


def write_slice(output, label, assembly, source, first, last):
    text = [x.strip() for x in assembly[first - 1:last]]
    copied = [source["extract"](s) for s in text]
    tokens = b"".join(x["raw"] for x in copied)
    token_path = output / (label + ".original-shex-instructions.bin")
    token_path.write_bytes(tokens)
    return dict(firstDisassemblyLine=first, lastDisassemblyLine=last, instructions=text,
                instructionSHA256=hashlib.sha256("\n".join(text).encode()).hexdigest(), originalSHEXTokens=proof(token_path),
                sourceTokenSpans=[{k: v for k, v in x.items() if k != "raw"} for x in copied],
                scope="Raw original SHEX instruction bytes only; not a standalone shader/container.")


def run(output):
    output.mkdir(parents=True, exist_ok=True)
    upstream = read(CONTINUATION)
    need(upstream["passed"], "Upstream continuation evidence failed")
    cap = Path(upstream["sourceLog"]["path"]).parent
    lines = (cap / "log.txt").read_text(encoding="utf-8-sig").splitlines()
    draw = one((x for x in upstream["actualRasterExecutions"] if x["event"] == 88), "Original88 draw missing")
    need(draw["vertexProgram"] == "0b2c21d04a1299b5" and draw["pixelProgram"] == "50d5e538409d32dc"
         and "IndexCountPerInstance:5400, InstanceCount:1" in draw["command"] and "StartInstanceLocation:0" in draw["command"], "Wall88 execution identity changed")
    stage_frame = read(STAGE / "stage-frame-audit.json")
    reference = one((x for x in stage_frame["records"] if x["node"] == "GeoSphere001"), "Original stage wall reference missing")
    vi, va = original(reference["originalVS"][0]["path"], draw["vertexProgram"])
    pi, pa = original(reference["originalPS"][0]["path"], draw["pixelProgram"])
    va_path, pa_path = output / "wall88-original-vs.hex.asm", output / "wall88-original-ps.hex.asm"
    va_path.write_text("\n".join(va) + "\n", encoding="utf-8")
    pa_path.write_text("\n".join(pa) + "\n", encoding="utf-8")
    forbidden = [dict(line=i + 1, instruction=s.strip()) for i, s in enumerate(pa)
                 if re.search(r"discard|\bkill\b|\bclip\b|oDepth|coverage|dcl_uav|store_|atomic|sync", s, re.I)]
    need(not forbidden, "Wall PS has DSV/coverage effects or unreviewed side effects")
    program = source_program(Path(vi["source"]["path"]), vi["source"]["sha256"])
    slices = {key: write_slice(output, key, va, program, first, last) for key, first, last in (
        ("position-camera-offset", 151, 167), ("projection-before-raster-jitter", 168, 171),
        ("projection-and-raster-jitter", 168, 173), ("position-output", 225, 226))}
    constants, windows = {}, []
    for stage, slot in [("VS", 0), ("VS", 1), ("VS", 2), ("VS", 3), ("VS", 4), ("PS", 3)]:
        raw, identity = stage_window(cap, lines, 88, stage, slot, draw["pixelProgram"])
        path = output / f"wall88-{stage.lower()}-cb{slot}.bin"
        path.write_bytes(raw)
        constants[(stage, slot)] = raw
        windows.append(dict(**identity, copiedWindow=proof(path)))
    perpass, transforms, globals_, instance, material = [constants[("VS", slot)] for slot in range(5)]
    need(constants[("PS", 3)] == material, "VS4 and PS3 wall material physical windows differ")
    need(words(instance, 4)[3] == 0 and row(perpass, 1)[0] == 0 and row(material, 3)[1] == 0
         and row(material, 18)[:2] == [0, 0], "Wall active static/camera-offset/screen-warp gates changed")
    mesh_path = Path(reference["geometry"]["sourceMesh"])
    mesh = read(mesh_path)
    asset = asset_proof("GeoSphere001", mesh)
    assets = list((PROJECT / "Assets").rglob("GeoSphere001.asset"))
    need(len(assets) == 1 and assets[0] == Path(asset["asset"]["path"]), "Expected one existing canonical Viewer wall mesh")
    expected_position = packed(mesh["positions"])
    expected_indices = packed(mesh["indices"], "H")
    vb = one(cap.glob("000088-vb0=*-vs=0b2c21d04a1299b5-ps=50d5e538409d32dc.txt"), "Wall88 VB header missing")
    header = vb.read_text(encoding="utf-8-sig").split("vertex-data:", 1)[0]
    integer = lambda label: int(one(re.findall(r"(?m)^" + label + r": (\d+)$", header), "VB header missing: " + label))
    offset, stride, count = integer("byte offset"), integer("stride"), integer("vertex count")
    need(stride == 16 and count == mesh["m_VertexCount"] == 1028 and "Format: R32G32B32_FLOAT\n  InputSlot: 0\n  AlignedByteOffset: 0" in header, "Wall88 POSITION layout changed")
    with vb.with_suffix(".buf").open("rb") as stream:
        stream.seek(offset); vertex = stream.read(count * stride)
    actual_position = b"".join(vertex[i * stride:i * stride + 12] for i in range(count))
    ib = one(cap.glob("000088-ib=*-vs=0b2c21d04a1299b5-ps=50d5e538409d32dc.txt"), "Wall88 index header missing")
    ih = "\n".join(ib.read_text(encoding="utf-8-sig").splitlines()[:7])
    index_offset = int(one(re.findall(r"(?m)^byte offset: (\d+)$", ih), "Wall88 index offset missing"))
    need("index count: 5400" in ih and "format: DXGI_FORMAT_R16_UINT" in ih, "Wall88 index count/format changed")
    with ib.with_suffix(".buf").open("rb") as stream:
        stream.seek(index_offset); actual_indices = stream.read(5400 * 2)
    need(actual_position == expected_position and actual_indices == expected_indices, "Wall88 VB/IB differs from original mesh and existing Viewer asset")
    position_path, index_path = output / "mesh-positions-f32x3.bin", output / "mesh-indices-u16.bin"
    position_path.write_bytes(expected_position); index_path.write_bytes(expected_indices)
    # Evaluate only the original current-position instructions with actual CBs.
    # This preserves the source absolute world-add used for radial direction,
    # independently from the relative translation used for clip projection.
    seed = {**{f"cb0[{i}]": row(perpass, i) for i in range(2)},
            **{f"cb1[{i}]": row(transforms, i) for i in [32, 33, 34, 35, 44]},
            "cb2[19]": row(globals_, 19), "cb4[3]": row(material, 3),
            **{f"cb3[{i}]": row(instance, i) for i in range(4)}}
    active = [re.sub(r"cb3\[r0.y \+ (\d+)\]", lambda m: "cb3[" + m[1] + "]", s)
              for s in slices["position-camera-offset"]["instructions"] + slices["projection-and-raster-jitter"]["instructions"] + slices["position-output"]["instructions"]]
    clips, pre_jitter_clips, relative, offsets, fixtures = [], [], [], [], []
    for vertex_id in range(count):
        p = list(struct.unpack_from("<3f", expected_position, vertex_id * 12))
        registers = dict(seed, r0=[0., 0., p[0], p[1]], r3=[p[2], 0., 0., 0.])
        # Independent original instruction cutpoint immediately after171.
        # Never reconstruct this expectation by undoing the jitter on o0.
        machine = OriginalSlice(registers).run(active[:21])
        pre_jitter = list(machine.registers["r5"])
        machine.run(active[21:])
        clip, rel = machine.registers["o0"], machine.registers["r2"][:3]
        radial_offset = machine.registers["r3"][1:4]
        need(all(math.isfinite(v) for v in (*clip, *pre_jitter, *rel, *radial_offset)), "Bounded original VS position oracle is nonfinite")
        clips.extend(clip); pre_jitter_clips.extend(pre_jitter); relative.extend(rel); offsets.extend(radial_offset)
        if vertex_id in {0, 1, 2, count // 2, count - 1}:
            fixtures.append(dict(vertex=vertex_id, positionOS=p, sourceClip=clip, preJitterClip=pre_jitter,
                                 sourceOffsetRelativePosition=rel, sourceRadialOffset=radial_offset))
    clip_path, relative_path, offset_path = [output / name for name in (
        "source-current-clip-f32x4.bin", "source-offset-relative-position-f32x3.bin", "source-camera-radial-offset-f32x3.bin")]
    pre_jitter_path = output / "source-prejitter-clip-f32x4.bin"
    for path, values in [(clip_path, clips), (pre_jitter_path, pre_jitter_clips), (relative_path, relative), (offset_path, offsets)]: path.write_bytes(packed(values))
    sources = read(STAGE / "source/stage-source.json")
    wall = one((x for x in sources["materials"] if x["source"]["name"] == "M_charInfo_wall"), "Original source wall material missing")
    floats = {x["name"]: x["value"] for x in wall["floats"]}
    shader_path = STAGE / "shaders/HGRP_Effect_VFXBaseV2/serialized_shader.json"
    state = read(shader_path)["m_SubShaders"][0]["m_Passes"][0]["m_State"]
    def resolve(value):
        return dict(value=value["val"], source="literal") if value["name"] == "<noninit>" else dict(
            value=floats[value["name"]], property=value["name"], source="original source material")
    resolved = {k: resolve(state[k]) for k in ("zWrite", "zTest", "culling", "stencilRef", "stencilReadMask", "stencilWriteMask", "alphaToMask")}
    resolved["stencilOp"] = {k: resolve(v) for k, v in state["stencilOp"].items()}
    need([resolved[k]["value"] for k in ("zWrite", "zTest", "culling", "stencilRef", "stencilReadMask", "stencilWriteMask", "alphaToMask")] ==
         [1, 4, 1, 0, 255, 255, 0] and [resolved["stencilOp"][k]["value"] for k in ("pass", "fail", "zFail", "comp")] == [0, 0, 0, 8], "Original wall state changed")
    report = dict(schema="endfield-ardelia-wall88-depth-source-contract-v1", passed=True, extractor=proof(Path(__file__)),
                  sourceAudit=proof(CONTINUATION), sourceStageFrame=proof(STAGE / "stage-frame-audit.json"), sourceStageDTO=proof(STAGE / "source/stage-source.json"),
                  execution=draw, sourceVS=vi, sourcePS=pi, sourceVSAssembly=proof(va_path), sourcePSAssembly=proof(pa_path), exactProgramPair=reference["exactVSPSPairCandidates"],
                  pixelContract=dict(fullInstructionScanLineCount=len(pa), forbiddenEffects=forbidden, outputs=[s.strip() for s in pa if s.strip().startswith("dcl_output")],
                                     noDiscard=True, noCustomDepthOrCoverage=True, constantPixelShaderAllowed=True, texturesRequiredForDSVOnly=[],
                                     reason="The exact active source PS has no discard/custom depth/coverage or resource side effects and the source pass alphaToMask is literal0. Its texture-dependent color/alpha cannot change DSV writes."),
                  sourceState=resolved, sourceShaderLab=proof(shader_path), sourceMaterial=wall["source"],
                  sourceMaterialGate=dict(VS4EqualsPS3=True, physicalMaterialWindowSHA256=hashlib.sha256(material).hexdigest(),
                      sourceVertCameraOffset=dict(property="_VertCameraOffset", physicalByteOffset=52, value=row(material, 3)[1], uint32=words(material, 3)[1]),
                      instanceFlagsUInt32=words(instance, 4)[3], instanceId=0, perPassCameraOffsetFactorInput=dict(binding="VS cb0[1].x", value=row(perpass, 1)[0]),
                      screenWarpGateXY=row(material, 18)[:2],
                      frozenActiveBranches="Static raw POSITION branch146..150; camera radial offset151..167 remains active at approximately0.001; screen-warp200..218 false because both material flags are0.",
                      sourceOffsetConstant=dict(hex="0x3a83126f", float32=struct.unpack("<f", struct.pack("<I", 0x3a83126f))[0]),
                      formula="worldLinear=Y*ObjectCol1 -> MAD(X,ObjectCol0) -> MAD(Z,ObjectCol2); radial=CameraOrigin-(worldLinear+ObjectTranslation), normalize by sqrt(dot); magnitude=max(min(length-1,VertCameraOffset),0)+asfloat(0x3a83126f); relative=worldLinear+(ObjectTranslation-CameraOrigin); relative=MAD(radial*magnitude,(1-VScb0[1].x),relative); project then original jitter. Preserve the source absolute-add order for the radial direction separately from relative translation.",
                      noTextureVertexDisplacement=True, noSkinPaletteNeededInActualBranch=True),
                  physicalConstantWindows=windows, sourceObjectToWorld=transpose_columns([row(instance, i) for i in range(4)]),
                  sourceCameraOrigin=row(transforms, 44)[:3], sourceRasterJitterUV=row(globals_, 19)[2:], sourceRelativeVP=transpose_columns([row(transforms, i) for i in range(32, 36)]),
                  originalMesh=proof(mesh_path), existingViewerMesh=asset,
                  captureGeometry=dict(vertexHeader=proof(vb), indexHeader=proof(ib), vertexPool=proof(vb.with_suffix(".buf")), indexPool=proof(ib.with_suffix(".buf")),
                      vertexOffset=offset, vertexStride=stride, vertexCount=count, indexOffset=index_offset, indexCount=5400, allPositionFloat32BitsEqual=True, allIndexUInt16BytesEqual=True),
                  inputPositions=proof(position_path), inputIndices=proof(index_path), sourceInstructionSlices=slices,
                  boundedOriginalVSOracle=dict(vertexCount=count, clips=proof(clip_path), preJitterClips=proof(pre_jitter_path),
                      preJitterCutpoint="Original VS168..171 evaluated directly after the source151..167 position path; r5.xyzw before172..173. No subtraction/inversion of raster jitter.",
                      relativePosition=proof(relative_path), radialOffsets=proof(offset_path), fixtures=fixtures,
                      scope="CPU float32 evaluation of only the original active current-position instructions using actual88 CBs. This is an original-instruction geometry fixture, not GPU shader acceptance, PS RGB, raster coverage or source pixels."),
                  minimalReplay=dict(order="After source58 immutable raw-depth snapshot and before Outline90..93 continuation and Outline94 draw; write a private continuation D32S8 clone. Preserve source58 sampled depth unchanged.",
                      geometry="Reuse the unique existing GeoSphere001 mesh, original positions/indices/winding and frozen source object matrix. Add the active source camera radial offset; do not substitute SphereOutside53 or a primitive.",
                      state="ColorMask0; source CullFront/ZTestLEqual/ZWriteOn/A2COff/StencilAlways Keep all outcomes, ref0/read255/write255.",
                      pixelInputs="No texture/UV/color inputs needed for DSV-only constant PS; current source position kernel needs POSITION plus source object/view/origin/current grid and the frozen active camera-offset gates.",
                      adapter="For current Viewer use the same sourceToPreview map/current noTAA camera contract as source53/54, while keeping Wall88's additional source radial offset. Any changed position gate needs a new branch contract."),
                  boundaries=dict(viewportScissor=upstream["viewportScissorBoundary"],
                      nativeState="The API exports native state handles/ref; logical fixed state is resolved from exact native2149/ref698 shader pass and original material. Full native descriptors remain unexported.",
                      originalCurrentCamera="Current Viewer mapping/view is an adapter; source object/camera fixtures here use actual original88 CBs.",
                      runtime="No live current renderer, MPB, GPU residency or pixel coverage was inspected."),
                  UnityExecuted=False, GPUExecuted=False, PSArithmeticEvaluated=False, productionModified=False)
    (output / "wall88-depth-source-contract.json").write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUT)
    args = parser.parse_args()
    report = run(args.output.resolve())
    print(json.dumps({k: report[k] for k in ("passed", "GPUExecuted", "PSArithmeticEvaluated", "productionModified")}, indent=2))

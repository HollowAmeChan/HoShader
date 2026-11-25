#!/usr/bin/env python3
"""Freeze Laevatain Cloth03 original color-adjustment tokens for native replay.

Offline preparation/readback audit only: no Unity, D3D device, subprocess or
runner execution. The original gated SHEX interval is copied byte for byte.
Declarations, signatures and register MOV cutpoints are modified. No CPU shader
arithmetic or expected RGB is generated, including at the original width0 DIV.
"""
from __future__ import annotations

import argparse
from collections import Counter
import json
import math
from pathlib import Path
import re
import struct

import prepare_rim_tint_native_slice as rim
import prepare_fur_noise_native_slice as dxbc
from outline_material_inputs_audit import LINKS, fnv0

ROOT = Path(__file__).resolve().parents[2]
RESULTS = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/LaevatainVfxColorAdjustment"
OUTPUT = RESULTS / "NativeOracle"
SOURCE_AUDIT = RESULTS / "source-audit.json"
SOURCE_SHA = "135b25965ed786752775596a86f4069f58942eae340be4d143d291eea9429680"
RUNTIME_HASH = "168c2bd7f2a0ccdb"
SOURCE = rim.SOURCE_ROOT / (SOURCE_SHA.upper() + ".dxbc")
CAPTURE_CB_SHA = "115af0699656f84d89d6921ad47e953e77db1d37016678011d1b37511002c3ea"
FIELDS = ("preExposureRGB", "signedNoV", "enableBrightnessSaturationContrast",
          "rimWidthIntensity", "blendRGBA", "rimRGBA")
STAGES = ("complete",)
SELECTED = [
    "lt r1.x, l(0x3f000000), cb6[3].x",
    "if_nz r1.x",
    "dp3 r1.x, r16.xyzx, l(0x3e59c6ed, 0x3f371437, 0x3d93d07d, 0x00000000)",
    "add r3.xyz, -r1.xxxx, r16.xyzx",
    "mad r1.xyz, cb6[3].zzzz, r3.xyzx, r1.xxxx",
    "add r1.xyz, r1.xyzx, l(0xbf000000, 0xbf000000, 0xbf000000, 0x00000000)",
    "mad r1.xyz, cb6[3].wwww, r1.xyzx, l(0x3f000000, 0x3f000000, 0x3f000000, 0x00000000)",
    "mul r3.xyz, r1.xyzx, cb6[3].yyyy",
    "mad r1.xyz, -r1.xyzx, cb6[3].yyyy, cb6[8].xyzx",
    "mad r1.xyz, cb6[8].wwww, r1.xyzx, r3.xyzx",
    "add r2.w, l(0x3f800000), -cb6[4].x",
    "mov_sat r13.w, r13.w",
    "add r3.x, -r13.w, l(0x3f800000)",
    "add r3.y, -r2.w, l(0x3f800000)",
    "add r2.w, -r2.w, r3.x",
    "div r3.x, l(0x3f800000, 0x3f800000, 0x3f800000, 0x3f800000), r3.y",
    "mul_sat r2.w, r2.w, r3.x",
    "mad r3.x, r2.w, l(0xc0000000), l(0x40400000)",
    "mul r2.w, r2.w, r2.w",
    "mul r2.w, r2.w, r3.x",
    "mul r3.xyz, r2.wwww, cb6[9].xyzx",
    "mad r16.xyz, r3.xyzx, cb6[4].yyyy, r1.xyzx",
    "endif",
]
BOUNDARY = (
    "MODIFIED CONTROLLED ORIGINAL-TOKEN GATED ARITHMETIC SLICE; NOT UNCHANGED WHOLE ORIGINAL PS. "
    "Original2254..2276 SHEX bytes, operands, control flow and DP3/ADD/MUL/MAD/DIV order are retained, "
    "adjacent and without intermediate instrumentation. This interval has no LOG/EXP instructions. "
    "Wrapper signatures/declarations and input/output MOVs are controlled changes. "
    "Controlled pre-exposure RGB is injected into original r16.xyz; signed NoV into original r13.w. "
    "Original1611 view/normal DP3, lighting, textures and original2277 exposure are outside the slice. "
    "Material profile rows originate from the captured linear CB; RGB/NoV are controlled, not recovered original pixels. "
    "RGB output is original r16.xyz after the gate; A is original r13.w after the gate, an observation only, not material alpha. "
    "No CPU RGB expectation, extra clamp, width epsilon, algebraic reassociation or nonfinite tolerance is introduced. "
    "The runner originalPixelShaderUnchanged/original=true flags only identify a frozen loaded file. "
    "Only later native same-adapter execution supplies oracle bits. This certifies no wholePS, source texture, original frame or production parity."
)


def controls(captured):
    """Select float32 inputs only; never evaluate the shader on the CPU."""
    base = dict(preExposureRGB=[.24, .67, 1.27], signedNoV=.37,
                enableBrightnessSaturationContrast=captured["3"],
                rimWidthIntensity=captured["4"][:2], blendRGBA=captured["8"], rimRGBA=captured["9"])
    width_bits = struct.unpack("<I", struct.pack("<f", base["rimWidthIntensity"][0]))[0]
    profiles = [
        ("captured-profile-mid", "captured-linear-profile", {}),
        *[("captured-profile-nov-" + label, "signed-NoV-range", dict(signedNoV=nv))
          for label, nv in [("negative", -1.), ("zero", 0.), ("quarter", .25),
                            ("half", .5), ("width", base["rimWidthIntensity"][0]), ("one", 1.), ("above", 2.)]],
        ("rgb-black", "color-range", dict(preExposureRGB=[0., 0., 0.])),
        ("rgb-hdr", "color-range", dict(preExposureRGB=[3.25, 1.5, .07])),
        ("rgb-signed", "color-range", dict(preExposureRGB=[-.3, .81, 2.1])),
        ("rgb-red", "color-range", dict(preExposureRGB=[1., 0., 0.])),
        ("rgb-green", "color-range", dict(preExposureRGB=[0., 1., 0.])),
        ("rgb-blue", "color-range", dict(preExposureRGB=[0., 0., 1.])),
        ("gate-disabled", "enable-threshold", dict(enableBrightnessSaturationContrast=[0., 1., 1., 1.], signedNoV=-.25)),
        ("gate-below-half", "enable-threshold", dict(enableBrightnessSaturationContrast=[rim.from_bits(0x3effffff), 1., 1., 1.], signedNoV=-.25)),
        ("gate-exact-half", "enable-threshold", dict(enableBrightnessSaturationContrast=[.5, 1., 1., 1.], signedNoV=-.25)),
        ("gate-above-half", "enable-threshold", dict(enableBrightnessSaturationContrast=[rim.from_bits(0x3f000001), 1., 1., 1.], signedNoV=-.25)),
        ("blend-alpha-one", "replacement-blend", dict(blendRGBA=[1., 1., 1., 1.])),
        ("blend-alpha-fraction", "replacement-blend", dict(blendRGBA=[1., 1., 1., .3])),
        *[("brightness-" + label, "brightness", dict(enableBrightnessSaturationContrast=[1., x, 1., 1.]))
          for label, x in [("zero", 0.), ("half", .5), ("double", 2.)]],
        *[("saturation-" + label, "saturation", dict(enableBrightnessSaturationContrast=[1., 1., x, 1.]))
          for label, x in [("zero", 0.), ("double", 2.)]],
        *[("contrast-" + label, "contrast", dict(enableBrightnessSaturationContrast=[1., 1., 1., x]))
          for label, x in [("zero", 0.), ("double", 2.)]],
        ("bsc-nonunit", "combined-adjustment", dict(enableBrightnessSaturationContrast=[1., .7, 1.3, .6])),
        ("width-zero-nov-zero", "original-DIV-singularity", dict(rimWidthIntensity=[0., 2.49], signedNoV=0.)),
        ("width-one-nov-zero", "width-range", dict(rimWidthIntensity=[1., 2.49], signedNoV=0.)),
        ("width-small-nov-zero", "width-range", dict(rimWidthIntensity=[.0001, 2.49], signedNoV=0.)),
        ("width-above-one", "raw-unclamped-width", dict(rimWidthIntensity=[1.25, 2.49], signedNoV=.7)),
        ("width-negative", "raw-unclamped-width", dict(rimWidthIntensity=[-.25, 2.49], signedNoV=.5)),
        *[("intensity-" + label, "raw-unclamped-intensity", dict(rimWidthIntensity=[base["rimWidthIntensity"][0], x]))
          for label, x in [("zero", 0.), ("negative", -2.), ("large", 6.)]],
        ("rim-black", "rim-color", dict(rimRGBA=[0., 0., 0., 1.])),
        ("rim-multicolor", "rim-color", dict(rimRGBA=[.13, .4, .91, .17])),
        ("blend-custom-intensity-zero", "replacement-only", dict(blendRGBA=[.12, .34, .56, 1.], rimWidthIntensity=[.765, 0.])),
        ("rgb-cancellation-scale", "cancellation-input", dict(preExposureRGB=[8388609., 2.**-23, -.71],
            enableBrightnessSaturationContrast=[1., .7, 1.3, .6], blendRGBA=[.12, .34, .56, rim.from_bits(0x3f7fffff)])),
        ("rim-threshold-below", "rim-threshold-one-ULP", dict(signedNoV=rim.from_bits(width_bits - 1))),
        ("rim-threshold-above", "rim-threshold-one-ULP", dict(signedNoV=rim.from_bits(width_bits + 1))),
        ("blend-alpha-zero-intensity-zero", "identity-input", dict(rimWidthIntensity=[.765, 0.])),
        ("disabled-width-zero", "disabled-singular-profile", dict(enableBrightnessSaturationContrast=[0., 2., 0., 2.],
            rimWidthIntensity=[0., 6.], signedNoV=-.25, blendRGBA=[.12, .34, .56, 1.])),
    ]
    result = []
    for label, category, override in profiles:
        values = base | override
        values = {k: [dxbc.f32(x) for x in v] if isinstance(v, list) else dxbc.f32(v) for k, v in values.items()}
        if not all(math.isfinite(x) for v in values.values() for x in (v if isinstance(v, list) else [v])):
            raise ValueError("Nonfinite controlled input")
        result.append(dict(id=label, category=category, **values))
    if len(result) != 44 or len({c["id"] for c in result}) != 44:
        raise ValueError("Expected44 unique controlled cases")
    return result


def original_interval(source):
    starts = [i for i, (_, text) in enumerate(source["instructions"]) if text == SELECTED[0]]
    if len(starts) != 1:
        raise ValueError("Expected unique original gate")
    index = starts[0]
    instructions = source["instructions"]
    if [text for _, text in instructions[index:index + len(SELECTED)]] != SELECTED:
        raise ValueError("Original gated interval differs")
    result = []
    for i in range(index, index + len(SELECTED)):
        start, end = instructions[i][0], instructions[i + 1][0]
        raw = source["code"][start:end]
        result.append(dict(instruction=instructions[i][1], sourceSHEXByteStart=start,
                           sourceSHEXByteEndExclusive=end, bytes=len(raw), sha256=dxbc.sha(raw), raw=raw))
    return result


def prepare_shader(output, source, selected, donor, vertex):
    declarations = [source["extract"](text)["raw"] for text in (
        "dcl_globalFlags refactoringAllowed", "dcl_constantbuffer CB6[10], immediateIndexed")]
    declarations += [dxbc.words(0x04000059, 0x00208e46, 13, 1),
                     source["extract"]("dcl_output o0.xyzw")["raw"], source["extract"]("dcl_temps 34")["raw"]]
    body = b"".join(declarations)
    body += rim.mov("temp", 16, "xyz", rim.operand_source("cb", 13, row=0))
    body += rim.mov("temp", 13, "w", rim.operand_source("cb", 13, "wwww", row=0))
    copied = []
    for item in selected:
        copied.append({k: v for k, v in item.items() if k != "raw"} | {"sliceSHEXByteStart": 8 + len(body)})
        body += item["raw"]
    body += rim.mov("output", 0, "xyz", rim.operand_source("temp", 16))
    body += rim.mov("output", 0, "w", rim.operand_source("temp", 13, "wwww"))
    body += dxbc.words(0x0100003e)
    code = source["code"][:4] + dxbc.words(2 + len(body) // 4) + body
    raw = dxbc.container([(tag, payload) for tag, payload in dxbc.chunks(donor) if tag in (b"ISGN", b"OSGN")] + [(b"SHEX", code)])
    path = output / "complete-original-token-slice.dxbc"
    path.write_bytes(raw)
    decoded = rim.disassemble(path, dxbc.sha(raw), 0x80)
    lines = [line.strip() for line in decoded]
    start = lines.index(SELECTED[0])
    if lines[start:start + len(SELECTED)] != SELECTED or any("sample" in x.lower() for x in lines):
        raise ValueError("Original gated chain/order differs or a texture instruction survived")
    for item in copied:
        start = item["sliceSHEXByteStart"]
        if dxbc.sha(code[start:start + item["bytes"]]) != item["sha256"]:
            raise ValueError("Original instruction bytes changed")
    if any(b["sliceSHEXByteStart"] != a["sliceSHEXByteStart"] + a["bytes"] for a, b in zip(copied, copied[1:])):
        raise ValueError("Original interval must remain adjacent")
    original_raw = b"".join(x["raw"] for x in selected)
    if code[copied[0]["sliceSHEXByteStart"]:copied[-1]["sliceSHEXByteStart"] + copied[-1]["bytes"]] != original_raw:
        raise ValueError("Whole selected SHEX interval differs")
    token_path = output / "original2254-2276.shex.bin"
    token_path.write_bytes(original_raw)
    rim.validate_container_offline(raw)
    asm = path.with_suffix(".asm")
    asm.write_text("\n".join(decoded) + "\n", encoding="utf-8")
    return dict(stage="complete", **rim.proof(path), assembly=rim.proof(asm), copiedInstructions=copied,
                copiedInstructionBytesIdentical=True, originalChainAdjacent=True, originalSelectedSHEX=rim.proof(token_path),
                originalWholeShaderUnchanged=False, wrapperAndSignaturesModified=True,
                offlineContainerValidationPassed=True, offlineABI=rim.validate_abi(vertex, raw),
                outputChannels="RGB=original r16.xyz after original gate; A=original r13.w after gate (NoV observation, not material alpha)")


def cb_for_case(captured_raw, control):
    data = bytearray(captured_raw)
    for offset, values in [(48, control["enableBrightnessSaturationContrast"]), (64, control["rimWidthIntensity"]),
                           (128, control["blendRGBA"]), (144, control["rimRGBA"])]:
        struct.pack_into("<" + "f" * len(values), data, offset, *values)
    return bytes(data)


def run(output):
    output = output.resolve()
    if output.exists() and any(output.iterdir()):
        raise ValueError("Refusing to replace frozen output; use --audit-results: " + str(output))
    source = rim.source_program(SOURCE, SOURCE_SHA)
    if fnv0(SOURCE.read_bytes()) != RUNTIME_HASH:
        raise ValueError("Original runtime identity differs")
    links = json.loads(LINKS.read_text(encoding="utf-8-sig"))
    link = [r for r in links["links"] if r["shader"] == "HGRP/CharacterNPR" and r["nativeEntry"] == 675]
    if len(link) != 1 or link[0]["parameterEntry"] != 117 or not any(
            d["stage"] == "pixel" and d["sha256"].lower() == SOURCE_SHA for d in link[0]["dxbc"]):
        raise ValueError("Expected exact native675/ref117 sourcePS")
    source_asm = rim.disassemble(SOURCE, SOURCE_SHA, 0x80)
    if [x.strip() for x in source_asm[2253:2276]] != SELECTED:
        raise ValueError("Source disassembly2254..2276 anchors differ")
    if source_asm[1610].strip() != "dp3 r13.w, r2.xyzx, r12.yzwy" or any(
            re.match(r"\s*\w+\s+r13\.[xyzw]*w\s*,", x) for x in source_asm[1611:2253]):
        raise ValueError("Signed NoV provenance/write interval differs")
    if source_asm[2276].strip() != "mul r1.xyz, r16.xyzx, cb1[27].yyyy":
        raise ValueError("Pre-exposure RGB boundary differs")
    selected = original_interval(source)
    source_audit_raw = SOURCE_AUDIT.read_bytes()
    source_audit = json.loads(source_audit_raw.decode("utf-8-sig"))
    if not source_audit["passed"] or source_audit["program"]["originalPS"]["sha256"] != SOURCE_SHA:
        raise ValueError("Passed source material/capture audit required")
    capture = source_audit["captures"][0]["materialCB"]
    pool_path = Path(capture["physicalPool"]["resolvedPath"])
    pool = pool_path.read_bytes()
    if dxbc.sha(pool) != capture["physicalPool"]["sha256"] or capture["byteOffset"] != 3639552 or capture["byteLength"] != 512:
        raise ValueError("Original material CB pool/window differs")
    captured_raw = pool[capture["byteOffset"]:capture["byteOffset"] + capture["byteLength"]]
    if dxbc.sha(captured_raw) != CAPTURE_CB_SHA or capture["sha256"] != CAPTURE_CB_SHA:
        raise ValueError("Original material CB window SHA differs")
    captured = {str(row): list(struct.unpack_from("<4f", captured_raw, row * 16)) for row in (3, 4, 8, 9)}
    if captured != capture["selectedFloat4Rows"]:
        raise ValueError("Captured profile rows differ")
    output.mkdir(parents=True, exist_ok=True)
    snapshot_path = output / "source-audit-snapshot.json"
    snapshot_path.write_bytes(source_audit_raw)
    captured_path = output / "captured-cb6-window.raw"
    captured_path.write_bytes(captured_raw)
    source_asm_path = output / "original2254-2276.hex.asm"
    source_asm_path.write_text("\n".join(f"{2254 + i}: {line}" for i, line in enumerate(source_asm[2253:2276])) + "\n", encoding="utf-8")
    donor = dxbc.compile_shader("float4 PSMain():SV_Target{return float4(0,0,0,1);}", label="VfxAdjustmentSignatureOnly.hlsl")
    vertex_source = "struct V{float4 p:SV_Position;};\nV VSMain(uint id:SV_VertexID){V o;float2 p=float2((id<<1)&2,id&2);o.p=float4(p*float2(2,-2)+float2(-1,1),0,1);return o;}\n"
    vertex = dxbc.compile_shader(vertex_source, "VSMain", "vs_5_0", 0x8800, "ReplayVS.hlsl")
    vertex_path = output / "controlled-fullscreen-vs.dxbc"
    vertex_path.write_bytes(vertex)
    vertex_path.with_suffix(".hlsl").write_text(vertex_source, encoding="utf-8")
    shaders = {"complete": prepare_shader(output, source, selected, donor, vertex)}
    cases = []
    for control in controls(captured):
        cb6_path, cb13_path = output / (control["id"] + "-cb6.raw"), output / (control["id"] + "-cb13.raw")
        cb6_path.write_bytes(cb_for_case(captured_raw, control))
        cb13_path.write_bytes(struct.pack("<4f", *control["preExposureRGB"], control["signedNoV"]))
        uploads = [dict(Slot=slot, Stage="PS", **rim.proof(path)) for slot, path in ((6, cb6_path), (13, cb13_path))]
        label = control["id"] + "-complete"
        job = dict(Label=label, Output=str(output / "executions" / label),
                   PixelShader=shaders["complete"]["path"], PixelSha256=shaders["complete"]["sha256"].upper(),
                   VertexShader=str(vertex_path), VertexSha256=dxbc.sha(vertex).upper(),
                   Width=1, Height=1, TargetFormat="R32G32B32A32_Float", RenderTargets=1,
                   Constants=[dict(Slot=u["Slot"], Stage=u["Stage"], RawPath=u["path"]) for u in uploads], Boundary=BOUNDARY)
        job_path = output / (label + ".json")
        rim.write_json(job_path, job)
        bits = {k: [dxbc.f32_bits(x) for x in v] if isinstance(v, list) else dxbc.f32_bits(v)
                for k, v in control.items() if k in FIELDS}
        cases.append(dict(**control, inputFloat32Bits=bits, constantUploads=uploads,
                          stages=dict(complete=dict(job=rim.proof(job_path), shaderKey="complete",
                                                    result=str(Path(job["Output"]) / "replay-report.json")))))
    runner_source = dxbc.RUNNER.parent.parent / "runner-src/Program.cs"
    tool_source = Path("D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/Program.cs")
    if runner_source.read_bytes() != tool_source.read_bytes():
        raise ValueError("Frozen runner source differs from inspected tool ABI")
    report = dict(schema="endfield-vfx-color-adjustment-native-token-slices-v1", prepared=True, gpuExecuted=False,
                  originalWholeShaderUnchanged=False, wrapperAndSignaturesModified=True,
                  preparer=rim.proof(Path(__file__)), helpers=[rim.proof(Path(rim.__file__)), rim.proof(Path(dxbc.__file__))],
                  sourceProgram=rim.proof(SOURCE), runtimeHash=RUNTIME_HASH, sourceLinkage=rim.proof(LINKS), exactSourcePair=link[0],
                  sourceEvidence=dict(origin=str(SOURCE_AUDIT), snapshot=rim.proof(snapshot_path),
                                      reason="Snapshot is frozen; the originating audit includes a mutable implementation snapshot and may be rerun."),
                  sourceDisassembly=dict(flags="0x80", firstLine=2254, lastLine=2276, instructionCount=23,
                                         instructionSHA256=dxbc.sha("\n".join(SELECTED).encode()), assembly=rim.proof(source_asm_path),
                                         opcodeCounts=dict(Counter(x.split()[0] for x in SELECTED)), logExpInstructionsPresent=False),
                  inputProvenance=dict(signedNoVSourceLine=1611, instruction="dp3 r13.w, r2.xyzx, r12.yzwy",
                                       noR13wWritesBetweenSource1611And2254=True, nextSourceInstruction2277=source_asm[2276].strip(),
                                       originalMaterialPool=rim.proof(pool_path), byteOffset=capture["byteOffset"], byteLength=512,
                                       capturedWindow=rim.proof(captured_path), capturedLinearRows=captured,
                                       controlledRGBAndNoVAreNotCapturedPixelValues=True),
                  runner=str(dxbc.RUNNER), runnerIdentity=[rim.proof(p) for p in (dxbc.RUNNER, dxbc.RUNNER.with_suffix(".dll"), runner_source, tool_source)],
                  runnerSourceEqualsToolSource=True, vertexShader=rim.proof(vertex_path), shaders=shaders,
                  caseCount=len(cases), jobCount=len(cases), cases=cases,
                  offlineABI=dict(passed=True, width=1, height=1, renderTargetCount=1, renderTargetFormat="R32G32B32A32_Float",
                                  expectedRawTargetBytes=16, runtimeCompilationNeeded=False, hardwareCreatePixelShaderStillRequired=True,
                                  originalMaterialBinding="cb6[3].xyzw @48;[4].xy @64;[8].xyzw @128;[9].xyzw @144; original CB6[10] declaration, captured512-byte upload",
                                  controlledInputRegisters="cb13[0].xyz -> r16.xyz pre-exposure RGB; cb13[0].w -> r13.w signedNoV; no CPU dot or saturation",
                                  noTextureDeclarations=True, noInterpolatedInputs=True),
                  cpuExpectedRGBGenerated=False, productionComparisonPerformed=False, scope=BOUNDARY,
                  executionPolicy="Preparation only. Root owns later serialized same-adapter native GPU jobs and production comparison.",
                  executionOrder=[c["stages"]["complete"]["job"]["path"] for c in cases])
    rim.write_json(output / "prepare-report.json", report)
    return report


def float_class(word):
    exponent, mantissa = word & 0x7f800000, word & 0x007fffff
    if exponent != 0x7f800000:
        return "finite"
    return "nan" if mantissa else "-inf" if word & 0x80000000 else "+inf"


def audit_results(output):
    """Read existing native results only; do not execute runner or CPU shader math."""
    prepared = json.loads((output / "prepare-report.json").read_text(encoding="utf-8"))
    if prepared["originalWholeShaderUnchanged"] or not prepared["wrapperAndSignaturesModified"]:
        raise ValueError("Invalid whole-source scope claim")
    shader = prepared["shaders"]["complete"]
    identities = [prepared["preparer"], *prepared["helpers"], prepared["sourceProgram"], prepared["sourceLinkage"],
                  prepared["vertexShader"], *prepared["runnerIdentity"], shader, shader["assembly"], shader["originalSelectedSHEX"],
                  prepared["sourceEvidence"]["snapshot"], prepared["sourceDisassembly"]["assembly"],
                  prepared["inputProvenance"]["originalMaterialPool"], prepared["inputProvenance"]["capturedWindow"]]
    for identity in identities:
        actual = rim.proof(Path(identity["path"]))
        if any(actual[key] != identity[key] for key in ("path", "bytes", "sha256")):
            raise ValueError("Frozen identity changed: " + identity["path"])
    captured_raw = Path(prepared["inputProvenance"]["capturedWindow"]["path"]).read_bytes()
    rows, missing, adapters = [], [], set()
    for case in prepared["cases"]:
        observations, errors = {}, []
        for upload in case["constantUploads"]:
            if dxbc.sha(Path(upload["path"]).read_bytes()) != upload["sha256"]:
                raise ValueError("Frozen CB upload changed")
        cb6 = Path(case["constantUploads"][0]["path"]).read_bytes()
        cb13 = Path(case["constantUploads"][1]["path"]).read_bytes()
        if cb6 != cb_for_case(captured_raw, case) or cb13 != struct.pack("<4f", *case["preExposureRGB"], case["signedNoV"]):
            raise ValueError("Declared controlled inputs do not match original CB6/controlled CB13 bytes")
        for key in FIELDS:
            value = case[key]
            actual = [dxbc.f32_bits(x) for x in value] if isinstance(value, list) else dxbc.f32_bits(value)
            if actual != case["inputFloat32Bits"][key]:
                raise ValueError("Controlled input float32 bits differ")
        entry = case["stages"]["complete"]
        if rim.proof(Path(entry["job"]["path"])) != entry["job"]:
            raise ValueError("Frozen job changed")
        result_path = Path(entry["result"])
        if not result_path.is_file():
            missing.append(str(result_path))
        else:
            replay = json.loads(result_path.read_text(encoding="utf-8"))
            def need(ok, message):
                if not ok:
                    errors.append(message)
            need(replay.get("schema") == "endfield-native-dxbc-replay-v1" and replay.get("passed") is True
                 and replay.get("drawCount") == 1, "Runner did not complete one successful draw")
            need(replay.get("varyingSignatureValidated") is True, "Missing ABI validation")
            need(str(replay.get("inputSha256", "")).lower() == entry["job"]["sha256"], "Executed job SHA differs")
            need(str(replay.get("pixelShader", {}).get("sha256", "")).lower() == shader["sha256"], "Executed PS SHA differs")
            need(str(replay.get("vertexShader", {}).get("sha256", "")).lower() == prepared["vertexShader"]["sha256"], "Executed VS SHA differs")
            actual_cb = replay.get("constants", [])
            need(len(actual_cb) == len(case["constantUploads"]) and all(any(
                x.get("Slot") == expected["Slot"] and x.get("Stage") == expected["Stage"] and x.get("bytes") == expected["bytes"]
                and str(x.get("sha256", "")).lower() == expected["sha256"] for x in actual_cb) for expected in case["constantUploads"]), "Exact CB uploads differ")
            need(not replay.get("resources"), "Pure arithmetic slice unexpectedly received texture/buffer resources")
            adapter = replay.get("adapter", "")
            need(bool(adapter), "Missing hardware adapter identity")
            if adapter:
                adapters.add(adapter)
            targets = replay.get("renderTargets", [])
            need(len(targets) == 1, "Expected one output target")
            if len(targets) == 1:
                target = targets[0]
                need(target.get("width") == 1 and target.get("height") == 1 and target.get("format") == "R32G32B32A32_Float", "Target extent/format differs")
                raw_path = Path(target.get("path", ""))
                if not raw_path.is_file():
                    errors.append("Raw target missing")
                else:
                    raw = raw_path.read_bytes()
                    need(len(raw) == 16 and dxbc.sha(raw) == str(target.get("sha256", "")).lower(), "Raw target extent/SHA differs")
                    if len(raw) == 16:
                        words = struct.unpack("<4I", raw)
                        classes = [float_class(word) for word in words]
                        rgba = [value if cls == "finite" else None for value, cls in zip(struct.unpack("<4f", raw), classes)]
                        observations["complete"] = dict(rgba=rgba, float32Bits=[f"{word:08x}" for word in words],
                            classifications=classes, nonfiniteRGB=any(cls != "finite" for cls in classes[:3]),
                            raw=rim.proof(raw_path), replay=rim.proof(result_path))
        rows.append(dict(id=case["id"], passed=not errors and len(observations) == 1, errors=errors, observations=observations))
    result = dict(schema="endfield-vfx-color-adjustment-native-token-result-audit-v1", complete=not missing,
                  passed=not missing and len(adapters) == 1 and all(row["passed"] for row in rows),
                  prepareReport=rim.proof(output / "prepare-report.json"), caseCount=len(rows),
                  completedJobCount=sum(len(row["observations"]) for row in rows), expectedJobCount=prepared["jobCount"],
                  missing=missing, hardwareAdapters=sorted(adapters), sameAdapterAcrossOracleJobs=len(adapters) == 1,
                  rows=rows, nonfinitePolicy="Record exact raw uint32 bits and classification; no canonicalization, epsilon or finite-only filtering. Null rgba values denote nonfinite raw lanes, not missing results.",
                  originalWholeShaderUnchanged=False, productionComparisonPerformed=False, cpuExpectedRGBGenerated=False, scope=BOUNDARY)
    rim.write_json(output / "result-audit.json", result)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--audit-results", action="store_true", help="Read existing reports/readbacks only; never invoke runner")
    args = parser.parse_args()
    report = audit_results(args.output.resolve()) if args.audit_results else run(args.output)
    keys = ("complete", "passed", "completedJobCount", "expectedJobCount") if args.audit_results else ("prepared", "gpuExecuted", "caseCount", "jobCount", "originalWholeShaderUnchanged")
    print(json.dumps({key: report[key] for key in keys}, indent=2))
    if args.audit_results and not report["passed"]:
        raise SystemExit(1)

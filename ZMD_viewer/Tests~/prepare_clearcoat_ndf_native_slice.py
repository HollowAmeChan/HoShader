#!/usr/bin/env python3
"""Freeze original Yvonne main ClearCoat NDF tokens for later native replay.

Offline preparation/readback audit only; no Unity, device, subprocess or runner.
Original1616..1623 bytes remain adjacent, including two unrelated instructions.
Controlled declarations/signatures/MOVs are modified, not unchanged whole PS.
Smoothness cases use original430..432+1615 on the GPU, never CPU shader math.
"""
from __future__ import annotations

import argparse
from datetime import datetime, timezone
import json
import math
from pathlib import Path
import re
import struct

import prepare_rim_tint_native_slice as rim
import prepare_fur_noise_native_slice as dxbc
from outline_material_inputs_audit import LINKS, fnv0

ROOT = Path(__file__).resolve().parents[2]
RESULTS = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/YvonneClearCoat"
OUTPUT = RESULTS / "NativeOracle"
SOURCE_AUDIT = RESULTS / "source-audit.json"
SOURCE_AUDIT_SHA = "05160d15437aa582d44b7e12995df8755ffeb746ef0591a80e9f7bca43a26905"
SOURCE_SHA = "a49e7666f087e5d8f703d61d103dec548028be4d325dd970929a047e0c516592"
SOURCE = rim.SOURCE_ROOT / (SOURCE_SHA.upper() + ".dxbc")
RUNTIME_HASH = "9c7e7b7df24d3228"
CB_SHA = "384ce09ec31ce8fb4f673c400b08c5bc3b32738c5f787876bedc57779f87ddc8"
STAGES = ("direct", "smoothness")
SERIALIZER_CASE = "direct-diagnostic-tiny-normal-at-one"
POLICY_FILE = "audit-policy-v2.json"
POLICY_BOUNDARY = (
    "55 normal native replay reports are audited strictly. The single named tiny-normal/NoH1 direct diagnostic "
    "is a separate root-attested fresh GPU raw observation after the frozen runner failed to serialize +Inf center data. "
    "Its nativeReplaySucceeded remains false and no replay report is fabricated. It has no per-device upload report or "
    "independently reported adapter identity; frozen input hashes and root execution provenance are not upgraded into those proofs. "
    "All56 raw outputs can be compared bitwise, with formal55 and diagnostic1 counts kept separate. "
    "The tiny alphaSq is outside the selected source smoothness-prefix domain. Audit acceptance does not mean56 normal replay jobs passed."
)
NDF = [
    "mad r19.w, r15.w, r18.w, -r15.w",
    "mad r15.w, r19.w, r15.w, l(0x3f800000)",
    "mul r15.w, r15.w, r15.w",
    "mad r29.xyw, r10.wwww, -r28.yzyw, l(0x3f800000, 0x3f800000, 0x00000000, 0x3f800000)",
    "mul r22.xyz, r22.xyzx, r22.xyzx",
    "ne r19.w, r15.w, r18.w",
    "div r15.w, r18.w, r15.w",
    "movc r15.w, r19.w, r15.w, l(0x3f800000)",
]
PREFIX = [
    "add r8.w, l(0x3f800000), -cb6[12].x",
    "mul r15.y, r8.w, r8.w",
    "max r9.w, r15.y, l(0x3c000000)",
]
SQUARE = "mul r18.w, r9.w, r9.w"
BOUNDARY = (
    "MODIFIED CONTROLLED ORIGINAL-TOKEN MAIN CLEARCOAT NDF CUTPOINT; NOT UNCHANGED WHOLE ORIGINAL PS. "
    "Original1616..1623 SHEX bytes/operands/order are retained adjacent: six NDF instructions and two interleaved unrelated MAD/MUL. "
    "Their independent r10.w/r28/r22 live-ins are zero MOV controls, not replacements for NDF operations. "
    "No raw NoH clamp, epsilon, denominator maximum, reassociation or finite-only filter is introduced. "
    "Direct cases inject raw NoH and alphaSq. Smoothness cases retain original430..432 and1615 to form alphaSq from cb6[12].x on GPU; omitted intervening wholePS work is outside this cutpoint. "
    "Wrapper signatures/declarations/input-output MOVs differ. Output is RGBA=(source D, controlled raw NoH echo, source alphaSq,1). "
    "No CPU shader arithmetic or expected D is generated. Exact equal numerator/denominator uses the original MOVC selecting1, including diagnostic alphaSq0/NoH1. "
    "Raw nonphysical NoH/alphaSq cases are controlled boundaries, not claimed captured pixels. "
    "Original point2342..2350, coat mask/RS sampling, normal/half-vector construction, visibility/Fresnel/transmission, wholePS and frame parity are not certified. "
    "Runner originalPixelShaderUnchanged/original=true flags only identify the frozen loaded file. Root owns later serialized same-adapter GPU execution."
)


def controls(captured_smoothness):
    nohs = [("negative-outside", -1.25), ("negative-one", -1.), ("negative-half", -.5), ("zero", 0.),
            ("positive-half", .5), ("below-one", rim.from_bits(0x3f7fffff)), ("one", 1.), ("above-one", rim.from_bits(0x3f800001))]
    rows = []
    for profile, alpha_sq in [("zero", 0.), ("floor-square", 2.**-14), ("quarter", .25), ("one", 1.)]:
        for label, noh in nohs:
            rows.append(dict(id=f"direct-a2-{profile}-noh-{label}", category="direct-alphaSq-and-NoH", stage="direct",
                             NoH=noh, alphaSq=alpha_sq, smoothness=captured_smoothness))
    for label, alpha_sq, noh in [
        ("tiny-normal-at-one", rim.from_bits(0x00800000), 1.),
        ("tiny-subnormal-at-one", rim.from_bits(0x00000001), 1.),
        ("below-one-outside-noh", rim.from_bits(0x3f7fffff), 1.25),
        ("above-one-outside-noh", rim.from_bits(0x3f800001), 1.25),
        ("above-one-alphaSq-and-noh", 2., 2.), ("negative-alphaSq", -.25, 2.),
        ("raw-positive-two", .25, 2.), ("raw-negative-two", .25, -2.),
    ]:
        rows.append(dict(id="direct-diagnostic-" + label, category="raw-diagnostic-boundary", stage="direct",
                         NoH=noh, alphaSq=alpha_sq, smoothness=captured_smoothness))
    for profile, smoothness, selected_nohs in [("captured", captured_smoothness, nohs),
        ("zero", 0., [("negative-one", -1.), ("zero", 0.), ("one", 1.), ("outside", 1.25)]),
        ("one", 1., [("negative-one", -1.), ("zero", 0.), ("one", 1.), ("outside", 1.25)])]:
        for label, noh in selected_nohs:
            rows.append(dict(id=f"source-smoothness-{profile}-noh-{label}", category="GPU-original-smoothness-prefix",
                             stage="smoothness", NoH=noh, alphaSq=None, smoothness=smoothness))
    for row in rows:
        for field in ("NoH", "alphaSq", "smoothness"):
            if row[field] is not None:
                row[field] = dxbc.f32(row[field])
                if not math.isfinite(row[field]):
                    raise ValueError("Nonfinite controlled input")
    if len(rows) != 56 or len({r["id"] for r in rows}) != 56:
        raise ValueError("Expected56 unique cases")
    return rows


def source_interval(source, texts):
    starts = [i for i, (_, text) in enumerate(source["instructions"]) if text == texts[0]]
    if len(starts) != 1:
        raise ValueError("Expected unique source interval start: " + texts[0])
    start = starts[0]
    if [text for _, text in source["instructions"][start:start + len(texts)]] != texts:
        raise ValueError("Original source interval/order differs")
    rows = []
    for index in range(start, start + len(texts)):
        a, b = source["instructions"][index][0], source["instructions"][index + 1][0]
        raw = source["code"][a:b]
        rows.append(dict(instruction=source["instructions"][index][1], sourceSHEXByteStart=a,
                         sourceSHEXByteEndExclusive=b, bytes=len(raw), sha256=dxbc.sha(raw), raw=raw))
    return rows


def prepare_shader(output, source, stage, donor, vertex):
    declarations = [source["extract"](text)["raw"] for text in (
        "dcl_globalFlags refactoringAllowed", "dcl_constantbuffer CB6[14], immediateIndexed")]
    declarations += [dxbc.words(0x04000059, 0x00208e46, 13, 1), source["extract"]("dcl_output o0.xyzw")["raw"],
                     source["extract"]("dcl_temps 37")["raw"]]
    body = b"".join(declarations)
    body += rim.mov("temp", 15, "w", rim.operand_source("cb", 13, "xxxx", row=0))
    for register, mask in ((10, "w"), (28, "xyzw"), (22, "xyz")):
        body += rim.mov("temp", register, mask, rim.immediate(0))
    if stage == "direct":
        body += rim.mov("temp", 18, "w", rim.operand_source("cb", 13, "yyyy", row=0))
    chains = [("NDF", source_interval(source, NDF))]
    if stage == "smoothness":
        chains = [("smoothness-prefix", source_interval(source, PREFIX)), ("alphaSq", source_interval(source, [SQUARE]))] + chains
    copied = []
    for chain, rows in chains:
        for item in rows:
            copied.append({k: v for k, v in item.items() if k != "raw"} | {"chain": chain, "sliceSHEXByteStart": 8 + len(body)})
            body += item["raw"]
    body += rim.mov("output", 0, "x", rim.operand_source("temp", 15, "wwww"))
    body += rim.mov("output", 0, "y", rim.operand_source("cb", 13, "xxxx", row=0))
    body += rim.mov("output", 0, "z", rim.operand_source("temp", 18, "wwww"))
    body += rim.mov("output", 0, "w", rim.immediate(0x3f800000))
    body += dxbc.words(0x0100003e)
    code = source["code"][:4] + dxbc.words(2 + len(body) // 4) + body
    raw = dxbc.container([(tag, payload) for tag, payload in dxbc.chunks(donor) if tag in (b"ISGN", b"OSGN")] + [(b"SHEX", code)])
    path = output / (stage + "-original-token-slice.dxbc")
    path.write_bytes(raw)
    decoded = rim.disassemble(path, dxbc.sha(raw), 0x80)
    normalized = [line.strip() for line in decoded]
    start = normalized.index(NDF[0])
    if normalized[start:start + len(NDF)] != NDF or any("sample" in line.lower() for line in normalized):
        raise ValueError("Original NDF chain changed or texture instructions survived")
    for item in copied:
        a = item["sliceSHEXByteStart"]
        if dxbc.sha(code[a:a + item["bytes"]]) != item["sha256"]:
            raise ValueError("Original instruction bytes changed")
    for chain in {row["chain"] for row in copied}:
        rows = [row for row in copied if row["chain"] == chain]
        if any(b["sliceSHEXByteStart"] != a["sliceSHEXByteStart"] + a["bytes"] for a, b in zip(rows, rows[1:])):
            raise ValueError("Original chain is not adjacent")
    rim.validate_container_offline(raw)
    asm_path = path.with_suffix(".asm")
    asm_path.write_text("\n".join(decoded) + "\n", encoding="utf-8")
    return dict(stage=stage, **rim.proof(path), assembly=rim.proof(asm_path), copiedInstructions=copied,
                originalNDFChainAdjacent=True, copiedInstructionBytesIdentical=True,
                originalWholeShaderUnchanged=False, wrapperAndSignaturesModified=True,
                offlineContainerValidationPassed=True, offlineABI=rim.validate_abi(vertex, raw),
                outputChannels="R=source NDF D; G=controlled raw NoH echo; B=source alphaSq (GPU-derived for smoothness stage); A=1")


def cb6_for_case(captured_raw, case):
    raw = bytearray(captured_raw)
    struct.pack_into("<f", raw, 192, case["smoothness"])
    return bytes(raw)


def cb13_for_case(case):
    return struct.pack("<4f", case["NoH"], 0. if case["alphaSq"] is None else case["alphaSq"], 0., 0.)


def run(output):
    output = output.resolve()
    if output.exists() and any(output.iterdir()):
        raise ValueError("Refusing to replace frozen output; use --audit-results: " + str(output))
    source = rim.source_program(SOURCE, SOURCE_SHA)
    if fnv0(SOURCE.read_bytes()) != RUNTIME_HASH:
        raise ValueError("Original runtime identity differs")
    links = json.loads(LINKS.read_text(encoding="utf-8-sig"))
    link = [r for r in links["links"] if r["shader"] == "HGRP/CharacterNPR" and r["nativeEntry"] == 838]
    if len(link) != 1 or link[0]["parameterEntry"] != 250 or not any(d["stage"] == "pixel" and d["sha256"].lower() == SOURCE_SHA for d in link[0]["dxbc"]):
        raise ValueError("Expected exact native838/ref250 sourcePS")
    source_asm = rim.disassemble(SOURCE, SOURCE_SHA, 0x80)
    if [line.strip() for line in source_asm[1615:1623]] != NDF or [line.strip() for line in source_asm[429:432]] != PREFIX or source_asm[1614].strip() != SQUARE:
        raise ValueError("Original line anchors changed")
    if any(re.match(r"\s*\w+\s+r9\.[xyzw]*w\s*,", line) for line in source_asm[432:1614]):
        raise ValueError("Source alpha was overwritten between source432 and1615")
    audit_raw = SOURCE_AUDIT.read_bytes()
    if dxbc.sha(audit_raw) != SOURCE_AUDIT_SHA:
        raise ValueError("Frozen source audit changed")
    audit = json.loads(audit_raw.decode("utf-8-sig"))
    if not audit["passed"] or audit["program"]["originalPS"]["sha256"] != SOURCE_SHA:
        raise ValueError("Passed exact source audit required")
    window = audit["captures"][0]["materialCB"]
    pool_path = Path(window["physicalPool"]["resolvedPath"])
    pool = pool_path.read_bytes()
    if dxbc.sha(pool) != window["physicalPool"]["sha256"] or (window["byteOffset"], window["byteLength"]) != (2619136, 512):
        raise ValueError("Original CB pool/window differs")
    captured_raw = pool[2619136:2619136 + 512]
    if dxbc.sha(captured_raw) != CB_SHA:
        raise ValueError("Original CB6 window SHA differs")
    captured_smoothness = struct.unpack_from("<f", captured_raw, 192)[0]
    if captured_smoothness != rim.from_bits(0x3f59999a):
        raise ValueError("Actual captured smoothness changed")
    output.mkdir(parents=True, exist_ok=True)
    snapshot, material_path = output / "source-audit-snapshot.json", output / "captured-cb6-window.raw"
    snapshot.write_bytes(audit_raw); material_path.write_bytes(captured_raw)
    source_tokens = output / "original1616-1623.shex.bin"
    source_tokens.write_bytes(b"".join(row["raw"] for row in source_interval(source, NDF)))
    source_asm_path = output / "original-ndf-slices.hex.asm"
    source_asm_path.write_text("\n".join(f"{i + 1}: {line}" for i, line in enumerate(source_asm)
        if 430 <= i + 1 <= 432 or 1615 <= i + 1 <= 1623) + "\n", encoding="utf-8")
    donor = dxbc.compile_shader("float4 PSMain():SV_Target{return float4(0,0,0,1);}", label="ClearCoatNdfSignatureOnly.hlsl")
    vertex_source = "struct V{float4 p:SV_Position;};\nV VSMain(uint id:SV_VertexID){V o;float2 p=float2((id<<1)&2,id&2);o.p=float4(p*float2(2,-2)+float2(-1,1),0,1);return o;}\n"
    vertex = dxbc.compile_shader(vertex_source, "VSMain", "vs_5_0", 0x8800, "ReplayVS.hlsl")
    vertex_path = output / "controlled-fullscreen-vs.dxbc"
    vertex_path.write_bytes(vertex)
    vertex_path.with_suffix(".hlsl").write_text(vertex_source, encoding="utf-8")
    shaders = {stage: prepare_shader(output, source, stage, donor, vertex) for stage in STAGES}
    cases = []
    for case in controls(captured_smoothness):
        cb6_path, cb13_path = output / (case["id"] + "-cb6.raw"), output / (case["id"] + "-cb13.raw")
        cb6_path.write_bytes(cb6_for_case(captured_raw, case)); cb13_path.write_bytes(cb13_for_case(case))
        uploads = [dict(Slot=slot, Stage="PS", **rim.proof(path)) for slot, path in ((6, cb6_path), (13, cb13_path))]
        stage = case["stage"]
        job = dict(Label=case["id"], Output=str(output / "executions" / case["id"]),
            PixelShader=shaders[stage]["path"], PixelSha256=shaders[stage]["sha256"].upper(),
            VertexShader=str(vertex_path), VertexSha256=dxbc.sha(vertex).upper(),
            Width=1, Height=1, TargetFormat="R32G32B32A32_Float", RenderTargets=1,
            Constants=[dict(Slot=u["Slot"], Stage=u["Stage"], RawPath=u["path"]) for u in uploads], Boundary=BOUNDARY)
        job_path = output / (case["id"] + ".json")
        rim.write_json(job_path, job)
        input_bits = {key: None if case[key] is None else dxbc.f32_bits(case[key]) for key in ("NoH", "alphaSq", "smoothness")}
        cases.append(dict(**case, inputFloat32Bits=input_bits, alphaSqDerivedOnGPU=stage == "smoothness", constantUploads=uploads,
            stages={stage: dict(job=rim.proof(job_path), shaderKey=stage, result=str(Path(job["Output"]) / "replay-report.json"))}))
    runner_source = dxbc.RUNNER.parent.parent / "runner-src/Program.cs"
    tool_source = Path("D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/Program.cs")
    if runner_source.read_bytes() != tool_source.read_bytes():
        raise ValueError("Runner source differs from inspected tool ABI")
    report = dict(schema="endfield-clearcoat-ndf-native-token-slices-v1", prepared=True, gpuExecuted=False,
        originalWholeShaderUnchanged=False, wrapperAndSignaturesModified=True, preparer=rim.proof(Path(__file__)),
        helpers=[rim.proof(Path(rim.__file__)), rim.proof(Path(dxbc.__file__))], sourceProgram=rim.proof(SOURCE),
        runtimeHash=RUNTIME_HASH, sourceLinkage=rim.proof(LINKS), exactSourcePair=link[0],
        sourceEvidence=dict(origin=str(SOURCE_AUDIT), snapshot=rim.proof(snapshot)),
        sourceDisassembly=dict(firstLine=1616, lastLine=1623, instructionCount=8, NDFArithmeticInstructionCount=6,
            interleavedIndependentInstructionCount=2, instructionSHA256=dxbc.sha("\n".join(NDF).encode()),
            originalSelectedSHEX=rim.proof(source_tokens), assembly=rim.proof(source_asm_path)),
        inputProvenance=dict(originalMaterialPool=rim.proof(pool_path), byteOffset=2619136, byteLength=512,
            capturedWindow=rim.proof(material_path), capturedSmoothness=captured_smoothness, capturedSmoothnessFloat32Bits=dxbc.f32_bits(captured_smoothness),
            originalSmoothnessPrefixLines=[430, 431, 432, 1615], noAlphaR9wWritesBetween432And1615=True,
            controlledRawNoHIsNotCapturedPixelValue=True, controlledAlphaSqIsNotCPUExpectedD=True),
        runner=str(dxbc.RUNNER), runnerIdentity=[rim.proof(p) for p in (dxbc.RUNNER, dxbc.RUNNER.with_suffix(".dll"), runner_source, tool_source)],
        runnerSourceEqualsToolSource=True, vertexShader=rim.proof(vertex_path), shaders=shaders, cases=cases,
        caseCount=len(cases), jobCount=len(cases), directCaseCount=40, originalSmoothnessPrefixCaseCount=16,
        offlineABI=dict(passed=True, width=1, height=1, renderTargetCount=1, renderTargetFormat="R32G32B32A32_Float",
            expectedRawTargetBytes=16, runtimeCompilationNeeded=False, hardwareCreatePixelShaderStillRequired=True,
            originalMaterialBinding="Original CB6[14] declaration,512-byte captured upload; only selected smoothness @192 overwritten per case.",
            controlledInputRegisters="cb13[0].x -> original r15.w rawNoH; direct cb13[0].y -> original r18.w alphaSq; smoothness stage derives r18.w from cb6[12].x. r10.w/r28.xyzw/r22.xyz zero controls.",
            output="RGBA=(D,rawNoH,alphaSq,1); smoothness alphaSq is a native observation, not a CPU expected value.",
            noTextures=True, noInterpolatedInputs=True),
        cpuExpectedNDFGenerated=False, productionComparisonPerformed=False, scope=BOUNDARY,
        executionPolicy="Preparation only. Root owns later serialized same-adapter native GPU jobs and production comparison.",
        executionOrder=[next(iter(case["stages"].values()))["job"]["path"] for case in cases])
    rim.write_json(output / "prepare-report.json", report)
    return report


def float_class(word):
    if word & 0x7f800000 != 0x7f800000:
        return "finite"
    return "nan" if word & 0x007fffff else "-inf" if word & 0x80000000 else "+inf"


def same_proof(expected):
    actual = rim.proof(Path(expected["path"]))
    if any(actual[key] != expected[key] for key in ("path", "bytes", "sha256")):
        raise ValueError("Frozen identity changed: " + expected["path"])


def serializer_execution_evidence(output, prepared):
    """Validate one explicit failed serializer execution, never infer a GPU report."""
    case = next(c for c in prepared["cases"] if c["id"] == SERIALIZER_CASE)
    if case["stage"] != "direct" or case["inputFloat32Bits"]["NoH"] != "3f800000" or case["inputFloat32Bits"]["alphaSq"] != "00800000":
        raise ValueError("Serializer diagnostic allowlist inputs differ")
    entry = case["stages"]["direct"]
    same_proof(entry["job"])
    job = json.loads(Path(entry["job"]["path"]).read_text(encoding="utf-8"))
    shader = prepared["shaders"]["direct"]
    if (Path(job["PixelShader"]) != Path(shader["path"]) or job["PixelSha256"].lower() != shader["sha256"]
            or Path(job["VertexShader"]) != Path(prepared["vertexShader"]["path"])
            or job["VertexSha256"].lower() != prepared["vertexShader"]["sha256"]
            or (job["Width"], job["Height"], job["RenderTargets"], job["TargetFormat"]) != (1, 1, 1, "R32G32B32A32_Float")
            or any(job.get(key) for key in ("PixelHlsl", "VertexHlsl", "Textures", "Buffers", "Cubemaps"))):
        raise ValueError("Diagnostic frozen job program/target ABI differs")
    expected_uploads = [dict(Slot=u["Slot"], Stage=u["Stage"], RawPath=u["path"]) for u in case["constantUploads"]]
    if job["Constants"] != expected_uploads:
        raise ValueError("Diagnostic frozen job CB paths/slots differ")
    for identity in [shader, prepared["vertexShader"], *case["constantUploads"], *prepared["runnerIdentity"]]:
        same_proof(identity)
    manifest_path = output / "root-continuation-execution.json"
    execution = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    if Path(execution["runner"]) != Path(prepared["runner"]) or execution["runnerSHA256"].lower() != prepared["runnerIdentity"][0]["sha256"]:
        raise ValueError("Root continuation runner identity differs")
    matches = [row for row in execution["executions"] if Path(row["job"]) == Path(entry["job"]["path"])]
    if len(matches) != 1 or sum(row["exitCode"] != 0 for row in execution["executions"]) != 1:
        raise ValueError("Expected exactly one named failed continuation execution")
    row = matches[0]
    report_path = Path(entry["result"])
    raw_path = Path(job["Output"]) / "rt0.raw"
    log_path = Path(row["log"])
    if (row["exitCode"] != 3762504530 or not row["rawExists"] or row["replayReportExists"]
            or report_path.exists() or Path(row["raw"]) != raw_path or not row["rawWrittenDuringThisExecution"]):
        raise ValueError("Named serializer failure/raw-only state differs")
    log_raw, raw = log_path.read_bytes(), raw_path.read_bytes()
    if dxbc.sha(log_raw) != row["logSHA256"].lower() or dxbc.sha(raw) != row["rawSHA256"].lower() or len(raw) != row["rawBytes"] or len(raw) != 16:
        raise ValueError("Root-attested raw/log size or SHA differs")
    text = log_raw.decode("utf-8-sig")
    required = ("Unhandled exception. System.ArgumentException", "positive and negative infinity cannot be written as valid JSON",
                "System.Text.Json", "Program.cs:line 123")
    if not all(fragment in text for fragment in required):
        raise ValueError("Failure log does not identify the frozen JSON serializer failure")
    words = struct.unpack("<4I", raw)
    observed_bits = [f"{word:08x}" for word in words]
    if observed_bits != row["rawFloat32Bits"] or observed_bits != ["7f800000", "3f800000", "00800000", "3f800000"]:
        raise ValueError("Observed serializer diagnostic raw bits changed")
    started = datetime.fromisoformat(row["startedUtc"])
    completed = datetime.fromisoformat(row["completedUtc"])
    mtime = datetime.fromtimestamp(raw_path.stat().st_mtime, timezone.utc)
    if not started <= mtime <= completed:
        raise ValueError("Raw last-write time is outside the root-recorded execution interval")
    validation_path = output / "tiny-normal-input-validation-cpu.json"
    validation = json.loads(validation_path.read_text(encoding="utf-8-sig"))
    if (validation.get("schema") != "endfield-native-replay-input-validation-v1" or validation.get("passed") is not True
            or validation.get("gpuCreated") is not False or Path(validation["input"]) != Path(entry["job"]["path"])
            or validation["inputSha256"].lower() != entry["job"]["sha256"]):
        raise ValueError("CPU-only job parse/sampler validation differs")
    runner_source = Path(prepared["runnerIdentity"][2]["path"])
    runner_text = runner_source.read_text(encoding="utf-8-sig")
    if (runner_text.index("if(validateOnly){") >= runner_text.index("D3D11.D3D11CreateDevice")
            or 'File.WriteAllBytes(rawPath,raw)' not in runner_text
            or 'JsonSerializer.Serialize(report,Json)' not in runner_text.splitlines()[122]):
        raise ValueError("Frozen runner failure/CPU-only control flow differs")
    rim.validate_container_offline(Path(shader["path"]).read_bytes())
    abi = rim.validate_abi(Path(prepared["vertexShader"]["path"]).read_bytes(), Path(shader["path"]).read_bytes())
    return dict(caseId=SERIALIZER_CASE, classification="raw-serializer-diagnostic", nativeReplaySucceeded=False,
        acceptedForRawComparison=True, acceptedAsNormalReplay=False, nativeReplayReport=None,
        rootExecutionManifest=rim.proof(manifest_path), executionRecordIndex=execution["executions"].index(row),
        executionRecord=row, failedLog=rim.proof(log_path), raw=rim.proof(raw_path), rawLastWriteUtc=mtime.isoformat(),
        rawFreshWithinRecordedExecution=True, rawFloat32Bits=observed_bits,
        frozenJob=entry["job"], frozenPixelShader=rim.proof(Path(shader["path"])), frozenVertexShader=prepared["vertexShader"],
        frozenConstantInputs=case["constantUploads"], runnerIdentity=prepared["runnerIdentity"],
        cpuInputValidation=rim.proof(validation_path), cpuInputValidationGPUCreated=False,
        cpuInputValidationScope="Frozen runner --validate parses job JSON and validates samplers/cubemaps only; it returns before creating a D3D device. This is not a GPU report, PS/container validation or CB upload proof.",
        separateOfflineContainerValidationPassed=True, separateOfflineSignatureABI=abi,
        executedInputIdentityBasis="Root records this exact frozen job path and runner hash. Audit verifies unchanged frozen job/PS/VS/CB identities and fresh raw/log. Failed job emitted no per-device upload or adapter report.",
        GPUConstantUploadIdentityReported=False, GPUAdapterIdentityReported=False, adapterVerified=False,
        selectedSourceAlphaDomain=False, selectedSourceAlphaSqLowerBoundBits="38800000",
        boundary=POLICY_BOUNDARY)


def seal_serializer_policy(output):
    """Seal a separate audit policy; original prepare/jobs/shaders stay unchanged."""
    path = output / POLICY_FILE
    if path.exists():
        raise ValueError("Refusing to replace sealed policy: " + str(path))
    prepare_path = output / "prepare-report.json"
    prepared = json.loads(prepare_path.read_text(encoding="utf-8"))
    archived = rim.proof(output / "prepare-v1-frozen.py")
    if any(archived[key] != prepared["preparer"][key] for key in ("bytes", "sha256")):
        raise ValueError("Archived original preparer differs from immutable prepare manifest")
    evidence = serializer_execution_evidence(output, prepared)
    policy = dict(schema="endfield-clearcoat-ndf-raw-serializer-audit-policy-v2", sealed=True,
        auditImplementation=rim.proof(Path(__file__)), immutablePrepareReport=rim.proof(prepare_path),
        originalPreparer=prepared["preparer"], archivedOriginalPreparer=archived,
        normalReplayExpectedCount=55, rawSerializerDiagnosticExpectedCount=1,
        allowedSerializerCaseIds=[SERIALIZER_CASE], diagnosticEvidence=evidence,
        overallPassedMeaning="The original56 normal replay suite remains unsuccessful. auditPassed accepts55 strict normal reports plus1 explicitly classified raw serializer diagnostic; it does not set passed or nativeReplaySucceeded true for that diagnostic.",
        boundary=POLICY_BOUNDARY)
    rim.write_json(path, policy)
    return policy


def audit_results(output):
    """Read existing native outputs only, preserving every raw float32 bit."""
    prepared = json.loads((output / "prepare-report.json").read_text(encoding="utf-8"))
    if prepared["originalWholeShaderUnchanged"] or not prepared["wrapperAndSignaturesModified"]:
        raise ValueError("Invalid whole-original scope")
    policy_path = output / POLICY_FILE
    policy = json.loads(policy_path.read_text(encoding="utf-8")) if policy_path.is_file() else None
    original_preparer = prepared["preparer"]
    if policy:
        if policy.get("schema") != "endfield-clearcoat-ndf-raw-serializer-audit-policy-v2" or policy["allowedSerializerCaseIds"] != [SERIALIZER_CASE]:
            raise ValueError("Unexpected serializer diagnostic policy")
        same_proof(policy["auditImplementation"])
        same_proof(policy["immutablePrepareReport"])
        if policy["originalPreparer"] != original_preparer or any(policy["archivedOriginalPreparer"][k] != original_preparer[k] for k in ("bytes", "sha256")):
            raise ValueError("Original preparer archive provenance differs")
        original_preparer = policy["archivedOriginalPreparer"]
        diagnostic = serializer_execution_evidence(output, prepared)
        if diagnostic != policy["diagnosticEvidence"]:
            raise ValueError("Sealed raw serializer diagnostic evidence changed")
    identities = [original_preparer, *prepared["helpers"], prepared["sourceProgram"], prepared["sourceLinkage"],
        prepared["sourceEvidence"]["snapshot"], prepared["sourceDisassembly"]["originalSelectedSHEX"], prepared["sourceDisassembly"]["assembly"],
        prepared["inputProvenance"]["originalMaterialPool"], prepared["inputProvenance"]["capturedWindow"],
        prepared["vertexShader"], *prepared["runnerIdentity"]]
    for shader in prepared["shaders"].values():
        identities += [shader, shader["assembly"]]
    for identity in identities:
        same_proof(identity)
    captured_raw = Path(prepared["inputProvenance"]["capturedWindow"]["path"]).read_bytes()
    rows, missing, adapters = [], [], set()
    for case in prepared["cases"]:
        errors, observations = [], {}
        for upload in case["constantUploads"]:
            if dxbc.sha(Path(upload["path"]).read_bytes()) != upload["sha256"]:
                raise ValueError("Frozen CB upload changed")
        if Path(case["constantUploads"][0]["path"]).read_bytes() != cb6_for_case(captured_raw, case) or Path(case["constantUploads"][1]["path"]).read_bytes() != cb13_for_case(case):
            raise ValueError("Declared inputs differ from CB bytes")
        for key in ("NoH", "alphaSq", "smoothness"):
            if (None if case[key] is None else dxbc.f32_bits(case[key])) != case["inputFloat32Bits"][key]:
                raise ValueError("Controlled float32 input bits differ")
        for stage, entry in case["stages"].items():
            if rim.proof(Path(entry["job"]["path"])) != entry["job"]:
                raise ValueError("Frozen job changed")
            path = Path(entry["result"])
            if not path.is_file():
                if policy and case["id"] == SERIALIZER_CASE:
                    raw_path = Path(diagnostic["raw"]["path"])
                    words = struct.unpack("<4I", raw_path.read_bytes())
                    classes = [float_class(word) for word in words]
                    observations[stage] = dict(rgba=[None, 1., rim.from_bits(0x00800000), 1.],
                        float32Bits=[f"{word:08x}" for word in words], classifications=classes,
                        raw=diagnostic["raw"], replay=None, NDFNonfinite=True,
                        nativeReplaySucceeded=False, provenanceClass="raw-serializer-diagnostic",
                        GPUConstantUploadIdentityReported=False, GPUAdapterIdentityReported=False, adapterVerified=False,
                        diagnosticEvidence=diagnostic)
                    continue
                missing.append(str(path)); continue
            replay = json.loads(path.read_text(encoding="utf-8"))
            def need(ok, message):
                if not ok: errors.append(message)
            need(replay.get("schema") == "endfield-native-dxbc-replay-v1" and replay.get("passed") is True and replay.get("drawCount") == 1, "Native draw failed")
            need(replay.get("varyingSignatureValidated") is True, "Native varying ABI not validated")
            need(str(replay.get("inputSha256", "")).lower() == entry["job"]["sha256"], "Executed job SHA differs")
            need(str(replay.get("pixelShader", {}).get("sha256", "")).lower() == prepared["shaders"][stage]["sha256"], "Executed PS differs")
            need(str(replay.get("vertexShader", {}).get("sha256", "")).lower() == prepared["vertexShader"]["sha256"], "Executed VS differs")
            actual_cb = replay.get("constants", [])
            need(len(actual_cb) == 2 and all(any(x.get("Slot") == u["Slot"] and x.get("Stage") == u["Stage"] and x.get("bytes") == u["bytes"]
                and str(x.get("sha256", "")).lower() == u["sha256"] for x in actual_cb) for u in case["constantUploads"]), "Exact CB uploads differ")
            need(not replay.get("resources"), "Unexpected texture/buffer resources")
            adapter = replay.get("adapter", "")
            need(bool(adapter), "Missing hardware adapter identity")
            if adapter: adapters.add(adapter)
            targets = replay.get("renderTargets", [])
            need(len(targets) == 1, "Expected one output target")
            if len(targets) == 1:
                target = targets[0]
                need(target.get("width") == 1 and target.get("height") == 1 and target.get("format") == "R32G32B32A32_Float", "Output target ABI differs")
                raw_path = Path(target.get("path", ""))
                if not raw_path.is_file(): errors.append("Raw output missing")
                else:
                    raw = raw_path.read_bytes()
                    need(len(raw) == 16 and dxbc.sha(raw) == str(target.get("sha256", "")).lower(), "Raw output size/SHA differs")
                    if len(raw) == 16:
                        words = struct.unpack("<4I", raw); classes = [float_class(word) for word in words]
                        need(f"{words[1]:08x}" == case["inputFloat32Bits"]["NoH"] and words[3] == 0x3f800000, "NoH echo or alpha1 differs")
                        if stage == "direct":
                            need(f"{words[2]:08x}" == case["inputFloat32Bits"]["alphaSq"], "Direct alphaSq echo differs")
                        observations[stage] = dict(rgba=[value if cls == "finite" else None for value, cls in zip(struct.unpack("<4f", raw), classes)],
                            float32Bits=[f"{word:08x}" for word in words], classifications=classes,
                            raw=rim.proof(raw_path), replay=rim.proof(path), NDFNonfinite=classes[0] != "finite",
                            nativeReplaySucceeded=not errors, provenanceClass="normal-replay-report",
                            GPUConstantUploadIdentityReported=True, GPUAdapterIdentityReported=True,
                            adapter=adapter, adapterVerified=bool(adapter))
        raw_diagnostic = policy is not None and case["id"] == SERIALIZER_CASE
        accepted = not errors and len(observations) == 1
        rows.append(dict(id=case["id"], stage=case["stage"], passed=accepted and not raw_diagnostic,
            auditAccepted=accepted, classification="raw-serializer-diagnostic" if raw_diagnostic else "normal-replay",
            nativeReplaySucceeded=accepted and not raw_diagnostic, errors=errors, observations=observations))
    normal_count = sum(row["nativeReplaySucceeded"] for row in rows)
    raw_count = sum(len(row["observations"]) for row in rows)
    diagnostic_count = sum(row["classification"] == "raw-serializer-diagnostic" and row["auditAccepted"] for row in rows)
    audit_passed = not missing and len(adapters) == 1 and all(row["auditAccepted"] for row in rows)
    result = dict(schema="endfield-clearcoat-ndf-native-token-result-audit-v2" if policy else "endfield-clearcoat-ndf-native-token-result-audit-v1", complete=not missing,
        passed=not missing and len(adapters) == 1 and all(row["passed"] for row in rows), prepareReport=rim.proof(output / "prepare-report.json"),
        caseCount=len(rows), completedJobCount=normal_count, expectedJobCount=prepared["jobCount"],
        auditPassed=audit_passed, normalReplayCompletedCount=normal_count, rawSerializerDiagnosticCount=diagnostic_count,
        rawObservationCount=raw_count, rawObservationsComplete=raw_count == prepared["jobCount"] and audit_passed,
        formalReplaySuitePassed=normal_count == prepared["jobCount"] and audit_passed,
        normalReplaySubsetPassed=audit_passed and normal_count == (55 if policy else prepared["jobCount"]),
        sourceSmoothnessPrefixNormalReplayCount=sum(row["nativeReplaySucceeded"] and row["stage"] == "smoothness" for row in rows),
        auditPolicy=rim.proof(policy_path) if policy else None,
        missing=missing, hardwareAdapters=sorted(adapters), sameAdapterAcrossOracleJobs=len(adapters) == 1 and not diagnostic_count,
        sameAdapterAcrossNormalReplayJobs=len(adapters) == 1, rawDiagnosticAdapterVerified=False if diagnostic_count else None, rows=rows,
        nonfinitePolicy="Preserve original uint32 output bits/classifications, no filtering/canonicalization/epsilon; nonfinite rgba lanes are null only for JSON serialization.",
        auditCLIExitCodeBasis="auditPassed checks classified evidence, not all56 normal replay success",
        originalWholeShaderUnchanged=False, productionComparisonPerformed=False, cpuExpectedNDFGenerated=False,
        scope=BOUNDARY + (" " + POLICY_BOUNDARY if policy else ""))
    rim.write_json(output / "result-audit.json", result)
    return result


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--audit-results", action="store_true", help="Read existing reports/readbacks only; never invoke runner")
    parser.add_argument("--seal-serializer-diagnostic", action="store_true", help="Seal one named existing raw serializer diagnostic; no runner invocation")
    args = parser.parse_args()
    if args.audit_results and args.seal_serializer_diagnostic:
        parser.error("Seal and audit are separate steps")
    report = seal_serializer_policy(args.output.resolve()) if args.seal_serializer_diagnostic else audit_results(args.output.resolve()) if args.audit_results else run(args.output)
    keys = ("sealed", "normalReplayExpectedCount", "rawSerializerDiagnosticExpectedCount") if args.seal_serializer_diagnostic else ("complete", "auditPassed", "passed", "normalReplayCompletedCount", "rawSerializerDiagnosticCount", "rawObservationCount", "formalReplaySuitePassed") if args.audit_results else ("prepared", "gpuExecuted", "caseCount", "jobCount", "originalWholeShaderUnchanged")
    print(json.dumps({key: report[key] for key in keys}, indent=2))
    if args.audit_results and not report["auditPassed"]: raise SystemExit(1)

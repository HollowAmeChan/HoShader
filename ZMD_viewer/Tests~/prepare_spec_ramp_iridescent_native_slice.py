#!/usr/bin/env python3
"""Freeze original Rossi/Wulfa spec-ramp arithmetic for later native replay.

Offline preparation/audit only: no Unity, GPU/device creation, subprocess or
runner execution. Selected SHEX instruction bytes remain unchanged. Controlled
declarations, signatures and MOV cutpoints differ from the original whole PS.
There is deliberately no CPU expected RGB or CPU shader-arithmetic evaluator.
"""
from __future__ import annotations

import argparse
import json
import math
from pathlib import Path
import struct

import prepare_rim_tint_native_slice as rim
import prepare_fur_noise_native_slice as dxbc
from outline_material_inputs_audit import LINKS, fnv0

ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/RossiSpecRamp/NativeOracle"
SOURCE_SHA = "cb4d9e01dbbacef0ef4b634554ceb597d2728810675656f63bb1b73d7ab1c7ac"
RUNTIME_HASH = "1c713293230ca0d6"
SOURCE = rim.SOURCE_ROOT / (SOURCE_SHA.upper() + ".dxbc")
UV = [
    "mul r16.x, r26.x, r26.x",
    "mad r13.w, r7.w, r7.w, l(0x38d1b717)",
    "div r13.w, l(0x3f800000, 0x3f800000, 0x3f800000, 0x3f800000), r13.w",
    "div r13.w, r8.y, r13.w",
    "mad r15.w, r26.x, r26.x, -r13.w",
    "mad r23.x, cb6[1].x, r15.w, r13.w",
    "add r13.w, -r3.x, l(0x3f800000)",
    "mul r23.y, r3.y, r13.w",
]
SAMPLE = "sample_l_indexable(texture2d)(float,float,float,float) r22.xzw, r23.xyxx, t12.xwyz, s0, l(0x00000000)"
F0 = [
    "mul r23.xyz, r15.xyzx, r22.xzwx",
    "mad r22.xzw, r15.xxyz, r22.xxzw, -r15.xxyz",
    "mad r15.xyz, cb6[1].xxxx, r22.xzwx, r15.xyzx",
]
STAGES = ("uv", "direct-f0", "environment-f0")
BOUNDARY = (
    "MODIFIED CONTROLLED ORIGINAL-TOKEN ARITHMETIC SLICE; NOT UNCHANGED WHOLE ORIGINAL PS. "
    "Original selected instruction bytes, operands and MAD order are retained. "
    "Wrapper signatures/declarations and register input/output MOVs are controlled changes. "
    "Original texture instruction1216 is omitted: RGB sampled from RS is supplied by MOV as r22.xzw. "
    "UV executes original1208..1215 including two DIVs, without CPU precomputed ndfU/roughV. "
    "Direct F0 is a separate1217 probe; environment F0 retains adjacent1217..1219 without inserted instrumentation. "
    "The runner originalPixelShaderUnchanged/original=true flags only identify a frozen loaded file. "
    "Only later native same-adapter execution supplies oracle values; no CPU expected RGB is asserted. "
    "This does not certify original RS texture sampling, whole-PS shading, production integration or captured image parity."
)


def controls():
    # Float32 inputs only. Near-one RS channels deliberately stress cancellation
    # in original1218; no shader output is calculated by this input selector.
    below_one, above_one = rim.from_bits(0x3f7fffff), rim.from_bits(0x3f800001)
    profiles = [
        ("captured-shape", [.902, .969, 1.], [.24, .67, 1.27], .73, .466489, .37, .683, 1.),
        ("low-alpha", [.17, .46, .93], [.81, .32, 1.14], .11, .0078125, .05, .08, .13),
        ("mid-alpha", [.83, .21, .57], [1.31, .09, .76], 1.7, .25, .61, .5, .31),
        ("wide-alpha", [.34, .72, .12], [.61, 1.47, .23], .57, .89, .83, .93, .64),
        ("nv-zero", [.09, .53, .87], [.48, .94, 1.21], 2.3, .18, 0., .42, .27),
        ("nv-one", [.91, .37, .06], [1.7, .39, .88], .29, .73, 1., .81, .76),
        ("nv-below-one", [.63, .14, .49], [.27, 1.09, .51], 3.1, .53, below_one, .73, .47),
        ("ndf-zero", [.81, .27, .19], [1.61, .17, .93], 0., .31, .47, .57, .55),
        ("ndf-large", [.23, .69, .41], [.08, .79, 1.83], 19., .91, .16, .95, .02),
        ("metal-zero", [.37, .78, .16], [1.22, .54, .29], .63, .39, .72, .62, 0.),
        ("metal-one", [.96, .43, .31], [.73, 1.58, .14], 1.3, .66, .29, .84, 1.),
        ("raw-range", [-.3, .81, 2.1], [.1, .6, 1.8], .97, .48, .51, .7, .35),
        ("cancel-rs-ulp", [.7, .03125, 1.3], [below_one, 1., above_one], .9996, .5, .5, .5, .5),
        ("cancel-rs-reverse", [1.37, .19, .43], [above_one, below_one, 1.], 3.9984, .5, 1., .44, .8),
        ("cancel-scaled", [8388609., .00000011920928955078125, -.71], [below_one, above_one, 1.000000238418579], .2499, .25, .125, .23, .67),
        ("cancel-uv-inputs", [.57, 1.17, .13], [1.000000238418579, below_one, .9999998807907104], .9996, .5, .5, .61, .41),
    ]
    result = []
    for label, f0, rs, density, alpha, nv, roughness, metallic in profiles:
        for mode in (0., 1., .35, 1.3):
            values = dict(f0=f0, sampledRS=rs, ndfDensity=density, alpha=alpha,
                          satNoV=nv, roughness=roughness, metallic=metallic, mode=mode)
            values = {key: [dxbc.f32(x) for x in value] if isinstance(value, list) else dxbc.f32(value)
                      for key, value in values.items()}
            if not all(math.isfinite(x) for value in values.values() for x in (value if isinstance(value, list) else [value])):
                raise ValueError("Nonfinite controlled input")
            result.append(dict(id=f"{label}-mode-{dxbc.f32_bits(mode)}", profile=label,
                               category="cancellation-inputs" if label.startswith("cancel-") else "controlled-inputs", **values))
    if len(result) != 64 or len({x["id"] for x in result}) != 64:
        raise ValueError("Expected64 distinct controlled inputs")
    return result


def prepare_shader(output, source, stage, donor, vertex):
    selected = UV if stage == "uv" else F0[:1] if stage == "direct-f0" else F0
    declarations = [source["extract"](text)["raw"] for text in (
        "dcl_globalFlags refactoringAllowed", "dcl_constantbuffer CB6[10], immediateIndexed")]
    declarations += [dxbc.words(0x04000059, 0x00208e46, 13, 4),
                     source["extract"]("dcl_output o0.xyzw")["raw"],
                     source["extract"]("dcl_temps 35")["raw"]]
    body = b"".join(declarations)
    if stage == "uv":
        for register, mask, row, swizzle in [(8, "y", 2, "xxxx"), (7, "w", 2, "yyyy"),
                                              (26, "x", 2, "zzzz"), (3, "y", 3, "xxxx"), (3, "x", 3, "yyyy")]:
            body += rim.mov("temp", register, mask, rim.operand_source("cb", 13, swizzle, row=row))
    else:
        body += rim.mov("temp", 15, "xyz", rim.operand_source("cb", 13, row=0))
        # MOV xyz input -> xzw destination uses destination lanes x,z,w.
        body += rim.mov("temp", 22, "xzw", rim.operand_source("cb", 13, "xxyz", row=1))
    copied = []
    for instruction in selected:
        item = source["extract"](instruction)
        offset = 8 + len(body)
        body += item["raw"]
        copied.append({k: v for k, v in item.items() if k != "raw"} | {"sliceSHEXByteStart": offset})
    if stage == "uv":
        body += rim.mov("output", 0, "xy", rim.operand_source("temp", 23, "xyxx"))
        body += rim.mov("output", 0, "z", rim.operand_source("temp", 16, "xxxx"))
        body += rim.mov("output", 0, "w", rim.operand_source("temp", 13, "wwww"))
    else:
        body += rim.mov("output", 0, "xyz", rim.operand_source("temp", 23 if stage == "direct-f0" else 15))
        body += rim.mov("output", 0, "w", rim.immediate(0x3f800000))
    body += dxbc.words(0x0100003e)
    code = source["code"][:4] + dxbc.words(2 + len(body) // 4) + body
    raw = dxbc.container([(tag, data) for tag, data in dxbc.chunks(donor) if tag in (b"ISGN", b"OSGN")] + [(b"SHEX", code)])
    path = output / (stage + "-original-token-slice.dxbc")
    path.write_bytes(raw)
    decoded = rim.disassemble(path, dxbc.sha(raw), 0x80)
    arithmetic = [x.strip() for x in decoded if x.strip().split(" ", 1)[0] in ("mul", "mad", "div", "add")]
    if arithmetic != selected or any("sample" in x.lower() for x in decoded):
        raise ValueError("Original arithmetic selection/order differs or a texture instruction survived")
    for item in copied:
        start = item["sliceSHEXByteStart"]
        if dxbc.sha(code[start:start + item["bytes"]]) != item["sha256"]:
            raise ValueError("Original instruction bytes changed")
    if any(b["sliceSHEXByteStart"] != a["sliceSHEXByteStart"] + a["bytes"] for a, b in zip(copied, copied[1:])):
        raise ValueError("Original arithmetic chain must remain adjacent")
    rim.validate_container_offline(raw)
    asm = path.with_suffix(".asm")
    asm.write_text("\n".join(decoded) + "\n", encoding="utf-8")
    return dict(stage=stage, **rim.proof(path), assembly=rim.proof(asm), source=rim.proof(SOURCE),
                copiedInstructions=copied, copiedInstructionBytesIdentical=True, originalChainAdjacent=True,
                originalWholeShaderUnchanged=False, wrapperAndSignaturesModified=True,
                offlineContainerValidationPassed=True, offlineABI=rim.validate_abi(vertex, raw),
                outputChannels="R=RS U; G=RS V; B=source nv^2; A=source 1-metallic" if stage == "uv" else
                               "RGB=source F0*RS" + ("" if stage == "direct-f0" else " followed by original two-MAD environment F0") + "; A=1")


def run(output):
    output = output.resolve()
    if output.exists() and any(output.iterdir()):
        raise ValueError("Refusing to replace frozen output; use --audit-results: " + str(output))
    source = rim.source_program(SOURCE, SOURCE_SHA)
    if fnv0(SOURCE.read_bytes()) != RUNTIME_HASH:
        raise ValueError("Original runtime identity differs")
    # Lock exact serialized native/reflection linkage, independently of shader name.
    links = json.loads(LINKS.read_text(encoding="utf-8-sig"))
    link = [r for r in links["links"] if r["shader"] == "HGRP/CharacterNPR" and r["nativeEntry"] == 664]
    if len(link) != 1 or link[0]["parameterEntry"] != 111 or not any(
            d["stage"] == "pixel" and d["sha256"].lower() == SOURCE_SHA for d in link[0]["dxbc"]):
        raise ValueError("Expected exact native664/ref111 sourcePS")
    # Verify omitted texture instruction independently; its result is an explicit cutpoint.
    sample = source["extract"](SAMPLE)
    source_asm = rim.disassemble(SOURCE, SOURCE_SHA, 0x80)
    if [x.strip() for x in source_asm[1207:1219]] != UV + [SAMPLE] + F0:
        raise ValueError("Original disassembly line anchors1208..1219 changed")
    output.mkdir(parents=True, exist_ok=True)
    donor = dxbc.compile_shader("float4 PSMain():SV_Target{return float4(0,0,0,1);}", label="SpecRampSignatureOnly.hlsl")
    vertex_source = "struct V{float4 p:SV_Position;};\nV VSMain(uint id:SV_VertexID){V o;float2 p=float2((id<<1)&2,id&2);o.p=float4(p*float2(2,-2)+float2(-1,1),0,1);return o;}\n"
    vertex = dxbc.compile_shader(vertex_source, "VSMain", "vs_5_0", 0x8800, "ReplayVS.hlsl")
    vertex_path = output / "controlled-fullscreen-vs.dxbc"
    vertex_path.write_bytes(vertex)
    vertex_path.with_suffix(".hlsl").write_text(vertex_source, encoding="utf-8")
    shaders = {stage: prepare_shader(output, source, stage, donor, vertex) for stage in STAGES}
    cases, mode_cache = [], {}
    for control in controls():
        mode_key = dxbc.f32_bits(control["mode"])
        if mode_key not in mode_cache:
            cb6 = bytearray(160)
            struct.pack_into("<f", cb6, 16, control["mode"])
            path = output / ("cb6-mode-" + mode_key + ".raw")
            path.write_bytes(cb6)
            mode_cache[mode_key] = rim.proof(path)
        cb13 = struct.pack("<16f", *control["f0"], 0., *control["sampledRS"], 0.,
                           control["ndfDensity"], control["alpha"], control["satNoV"], 0.,
                           control["roughness"], control["metallic"], 0., 0.)
        input_path = output / (control["id"] + "-cb13.raw")
        input_path.write_bytes(cb13)
        uploads = [{"Slot": 6, "Stage": "PS", **mode_cache[mode_key]}, {"Slot": 13, "Stage": "PS", **rim.proof(input_path)}]
        stages = {}
        for stage in STAGES:
            label = control["id"] + "-" + stage
            job = dict(Label=label, Output=str(output / "executions" / label),
                       PixelShader=shaders[stage]["path"], PixelSha256=shaders[stage]["sha256"].upper(),
                       VertexShader=str(vertex_path), VertexSha256=dxbc.sha(vertex).upper(),
                       Width=1, Height=1, TargetFormat="R32G32B32A32_Float", RenderTargets=1,
                       Constants=[dict(Slot=u["Slot"], Stage=u["Stage"], RawPath=u["path"]) for u in uploads],
                       Samplers=[dict(Slot=0, State="PointClamp")], Boundary=BOUNDARY)
            job_path = output / (label + ".json")
            rim.write_json(job_path, job)
            stages[stage] = dict(job=rim.proof(job_path), shaderKey=stage, result=str(Path(job["Output"]) / "replay-report.json"))
        bits = {k: [dxbc.f32_bits(x) for x in v] if isinstance(v, list) else dxbc.f32_bits(v)
                for k, v in control.items() if k not in ("id", "profile", "category")}
        cases.append(dict(**control, inputFloat32Bits=bits, constantUploads=uploads, stages=stages))
    runner_source = dxbc.RUNNER.parent.parent / "runner-src/Program.cs"
    tool_source = Path("D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/Program.cs")
    if runner_source.read_bytes() != tool_source.read_bytes():
        raise ValueError("Frozen runner source differs from inspected tool ABI")
    report = dict(schema="endfield-spec-ramp-iridescent-native-token-slices-v1", prepared=True, gpuExecuted=False,
                  originalWholeShaderUnchanged=False, wrapperAndSignaturesModified=True,
                  preparer=rim.proof(Path(__file__)), helpers=[rim.proof(Path(rim.__file__)), rim.proof(Path(dxbc.__file__))],
                  sourceProgram=rim.proof(SOURCE), runtimeHash=RUNTIME_HASH, sourceLinkage=rim.proof(LINKS), exactSourcePair=link[0],
                  sourceDisassembly=dict(flags="0x80", firstLine=1208, lastLine=1219,
                                         instructionSHA256=dxbc.sha("\n".join(source_asm[1207:1219]).encode())),
                  omittedTextureInstruction={k: v for k, v in sample.items() if k != "raw"},
                  textureCutpoint="Original1216 omitted. Inject sampled RGB via MOV r22.xzw=cb13[1].xyz, preserving original sample t12.xwyz destination-mask RGB mapping; sampled alpha is ignored.",
                  runner=str(dxbc.RUNNER), runnerIdentity=[rim.proof(p) for p in (dxbc.RUNNER, dxbc.RUNNER.with_suffix(".dll"), runner_source, tool_source)],
                  runnerSourceEqualsToolSource=True, vertexShader=rim.proof(vertex_path), shaders=shaders,
                  caseCount=len(cases), jobCount=len(cases) * len(STAGES), cases=cases,
                  offlineABI=dict(passed=True, width=1, height=1, renderTargetCount=1, renderTargetFormat="R32G32B32A32_Float",
                                  expectedRawTargetBytes=16, runtimeCompilationNeeded=False, hardwareCreatePixelShaderStillRequired=True,
                                  originalModeBinding="cb6[1].x at original byteOffset16; full original CB6[10] allocation",
                                  controlledInputRegisters="cb13[0].xyz=F0; [1].xyz=sampledRS; [2].x=NDF r8.y,[2].y=alpha r7.w,[2].z=satNoV r26.x; [3].x=roughness r3.y,[3].y=metallic r3.x; all other components zero",
                                  originalUVRegisters="Source1208..1213 produces U from source-computed ndfU and nv^2;1214..1215 produces V from roughness and metallic. Neither ndfU nor roughV is CPU-computed.",
                                  noTextureDeclarations=True, noInterpolatedInputs=True),
                  cpuExpectedRGBGenerated=False, productionComparisonPerformed=False, scope=BOUNDARY,
                  executionPolicy="Preparation only. Root owns later serialized same-adapter native GPU jobs and production comparison.",
                  executionOrder=[c["stages"][stage]["job"]["path"] for c in cases for stage in STAGES])
    rim.write_json(output / "prepare-report.json", report)
    return report


def audit_results(output):
    """Read pre-existing reports/readbacks only. Never execute runner or CPU shader math."""
    prepared = json.loads((output / "prepare-report.json").read_text(encoding="utf-8"))
    if prepared["originalWholeShaderUnchanged"] or not prepared["wrapperAndSignaturesModified"]:
        raise ValueError("Invalid whole-source scope claim")
    for identity in [prepared["preparer"], *prepared["helpers"], prepared["sourceProgram"], prepared["sourceLinkage"],
                     prepared["vertexShader"], *prepared["runnerIdentity"], *prepared["shaders"].values()]:
        if dxbc.sha(Path(identity["path"]).read_bytes()) != identity["sha256"]:
            raise ValueError("Frozen identity changed: " + identity["path"])
    rows, missing, adapters = [], [], set()
    for case in prepared["cases"]:
        observations, errors = {}, []
        for upload in case["constantUploads"]:
            if dxbc.sha(Path(upload["path"]).read_bytes()) != upload["sha256"]:
                raise ValueError("Frozen input upload changed")
        cb6 = Path(case["constantUploads"][0]["path"]).read_bytes()
        if len(cb6) != 160 or dxbc.f32_bits(struct.unpack_from("<f", cb6, 16)[0]) != case["inputFloat32Bits"]["mode"]:
            raise ValueError("Original mode cb6 byteOffset16 differs")
        for stage, entry in case["stages"].items():
            if dxbc.sha(Path(entry["job"]["path"]).read_bytes()) != entry["job"]["sha256"]:
                raise ValueError("Frozen job changed")
            result_path = Path(entry["result"])
            if not result_path.is_file():
                missing.append(str(result_path)); continue
            replay = json.loads(result_path.read_text(encoding="utf-8"))
            shader = prepared["shaders"][entry["shaderKey"]]
            def need(ok, message):
                if not ok: errors.append(stage + ": " + message)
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
            if adapter: adapters.add(adapter)
            targets = replay.get("renderTargets", [])
            need(len(targets) == 1, "Expected one output target")
            if len(targets) == 1:
                target = targets[0]
                need(target.get("width") == 1 and target.get("height") == 1 and target.get("format") == "R32G32B32A32_Float", "Target extent/format differs")
                raw_path = Path(target.get("path", ""))
                if not raw_path.is_file(): errors.append(stage + ": raw target missing")
                else:
                    raw = raw_path.read_bytes()
                    need(len(raw) == 16 and dxbc.sha(raw) == str(target.get("sha256", "")).lower(), "Raw target extent/SHA differs")
                    if len(raw) == 16:
                        rgba = struct.unpack("<4f", raw)
                        need(all(math.isfinite(x) for x in rgba), "Nonfinite output")
                        observations[stage] = dict(rgba=list(rgba), float32Bits=[dxbc.f32_bits(x) for x in rgba], raw=rim.proof(raw_path), replay=rim.proof(result_path))
        rows.append(dict(id=case["id"], passed=not errors and len(observations) == len(STAGES), errors=errors, observations=observations))
    result = dict(schema="endfield-spec-ramp-iridescent-native-token-result-audit-v1", complete=not missing,
                  passed=not missing and len(adapters) == 1 and all(r["passed"] for r in rows),
                  caseCount=len(rows), completedJobCount=sum(len(r["observations"]) for r in rows), expectedJobCount=prepared["jobCount"],
                  missing=missing, hardwareAdapters=sorted(adapters), sameAdapterAcrossOracleJobs=len(adapters) == 1,
                  rows=rows, originalWholeShaderUnchanged=False, productionComparisonPerformed=False,
                  cpuExpectedRGBGenerated=False, scope=BOUNDARY)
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
    if args.audit_results and not report["passed"]: raise SystemExit(1)

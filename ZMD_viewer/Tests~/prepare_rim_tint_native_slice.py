#!/usr/bin/env python3
"""Freeze original Hair01/Fur02 rim-tint DXBC arithmetic for later GPU replay.

This is strictly an offline preparer/auditor: no Unity, D3D device, subprocess,
runner invocation, CPU MAD reference, or expected GPU RGB generation. Original
MAD tokens are copied verbatim. Signatures, declarations and MOV adapters are
controlled changes, so these programs are NOT unchanged whole original PSes.
"""
from __future__ import annotations

import argparse
import ctypes
from fractions import Fraction
import json
import math
from pathlib import Path
import re
import struct

from fur_instruction_oracle import SOURCE_ROOT, disassemble
from prepare_fur_noise_native_slice import (
    RUNNER, blob_bytes, chunks, compile_shader, container, dxbc_checksum,
    f32, f32_bits, read_signature, sha, words,
)

ROOT = Path(__file__).resolve().parents[2]
SOURCE_RESULTS = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/ArdeliaFurSource"
OUTPUT = SOURCE_RESULTS / "RimTint/NativeOracle"
HAIR_FIXTURE = SOURCE_RESULTS / "forward-hair01-rim-original-fixtures.json"
HAIR_FIXTURE_SHA = "eca25867affa47903d35cb39b7fa692636964ce94588fa80c714c8cddf73bc9f"
HAIR_SHA = "b84f4d70ba795ada599a0f78ca4f60c6d1efa39f2974e293d2d694e7222e5cee"
FUR_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
HAIR_SOURCE = SOURCE_ROOT.parent / "HGRP_CharacterNPR_Hair" / (HAIR_SHA.upper() + ".dxbc")
FUR_SOURCE = SOURCE_ROOT / (FUR_SHA.upper() + ".dxbc")
ENERGY = "mad r6.w, -r7.y, l(0x3f75c28f), l(0x3f75c28f)"
FUR_AUTO = [
    "mad r30.xyw, r5.xyxz, r6.wwww, l(0xbe800000, 0xbe800000, 0x00000000, 0xbe800000)",
    "mad r30.xyw, cb1[119].zzzz, r30.xyxw, l(0x3e800000, 0x3e800000, 0x00000000, 0x3e800000)",
]
FUR_NPR = [
    "mad r5.xyz, r5.xyzx, r6.wwww, l(0xbf000000, 0xbf000000, 0xbf000000, 0x00000000)",
    "mad r23.xyz, cb3[r21.y + 6].yyyy, r5.xyzx, l(0x3f000000, 0x3f000000, 0x3f000000, 0x00000000)",
]
BOUNDARY = (
    "MODIFIED CONTROLLED ORIGINAL-TOKEN ARITHMETIC SLICE; NOT UNCHANGED WHOLE ORIGINAL PS. "
    "Original MAD bytes/operands/order are retained. Wrapper/signature/declarations and register input/output MOVs differ. "
    "RGB is the selected first-MAD probe or complete two-MAD chain; A is energy. "
    "First-MAD probes are separate shaders/jobs so the final chain has no inserted instrumentation between its two original MADs. "
    "The runner originalPixelShaderUnchanged/original=true flags only mean loading a frozen file, not whole-original-PS equivalence. "
    "Only later same-adapter D3D11 execution supplies oracle RGB; no CPU arithmetic expectation is asserted."
)


def write_json(path, value):
    path.write_text(json.dumps(value, indent=2, ensure_ascii=False, allow_nan=False) + "\n", encoding="utf-8")


def from_bits(value):
    return struct.unpack("<f", struct.pack("<I", value))[0]


def proof(path):
    raw = path.read_bytes()
    return {"path": str(path), "bytes": len(raw), "sha256": sha(raw)}


def source_program(path, expected):
    raw = path.read_bytes()
    if sha(raw) != expected or dxbc_checksum(raw) != raw[4:20]:
        raise ValueError("Original source SHA/checksum differs: " + str(path))
    instructions = [(int(m[1], 16), m[2].strip()) for line in disassemble(path, expected, 0xa0)
                    if (m := re.match(r"0x([0-9A-F]+):\s*(.*)", line))]
    code = dict(chunks(raw))[b"SHEX"]

    def extract(text):
        matches = [i for i, (_, line) in enumerate(instructions) if line == text]
        if len(matches) != 1:
            raise ValueError("Expected unique original instruction/declaration: " + text)
        index = matches[0]
        start, end = instructions[index][0], instructions[index + 1][0]
        return {"instruction": text, "sourceSHEXByteStart": start, "sourceSHEXByteEndExclusive": end,
                "bytes": end - start, "sha256": sha(code[start:end]), "raw": code[start:end]}

    return {"path": path, "sha256": expected, "code": code, "instructions": instructions, "extract": extract}


def operand_source(kind, register, swizzle="xyzx", row=None):
    encoded_swizzle = sum("xyzw".index(c) << (4 + 2 * i) for i, c in enumerate(swizzle))
    if kind == "temp":
        return [0x00100006 | encoded_swizzle, register]
    if kind == "cb":
        return [0x00208006 | encoded_swizzle, register, row]
    raise ValueError(kind)


def mov(kind, register, mask, source):
    operand_type = 0 if kind == "temp" else 2
    destination = 0x00100002 | (operand_type << 12) | sum(1 << (4 + "xyzw".index(c)) for c in mask)
    args = [destination, register, *source]
    return words(((1 + len(args)) << 24) | 0x36, *args)


def immediate(value):
    return [0x00004001, value]


def validate_container_offline(raw):
    library = ctypes.WinDLL("d3dcompiler_47.dll")
    method = library.D3DStripShader
    method.argtypes = [ctypes.c_void_p, ctypes.c_size_t, ctypes.c_uint, ctypes.POINTER(ctypes.c_void_p)]
    method.restype = ctypes.c_long
    data = ctypes.create_string_buffer(raw)
    output = ctypes.c_void_p()
    hr = method(data, len(raw), 1, ctypes.byref(output))
    if hr < 0:
        raise ValueError(f"D3DStripShader rejected controlled slice: 0x{hr & 0xffffffff:08x}")
    validated = blob_bytes(output)
    if dict(chunks(validated))[b"SHEX"] != dict(chunks(raw))[b"SHEX"]:
        raise ValueError("Offline strip validation changed executable bytecode")


def validate_abi(vertex, pixel):
    vs = read_signature(vertex, b"OSGN")
    ps = read_signature(pixel, b"ISGN")
    required = [item for item in ps if item["SystemValue"] == 0 and item["UsedMask"] != 0]
    # The same check as the runner, plus the stronger no-varying requirement.
    for item in required:
        if not any(all(out[key] == item[key] for key in ("Register", "Semantic", "Index", "ComponentType"))
                   and out["Mask"] & item["UsedMask"] == item["UsedMask"] for out in vs):
            raise ValueError("Native runner varying ABI mismatch")
    if required or ps:
        raise ValueError("Controlled PS signature must have zero inputs, including no SV_Position")
    output = read_signature(pixel, b"OSGN")
    if len(output) != 1 or output[0]["Register"] != 0 or output[0]["Mask"] != 15 or output[0]["ComponentType"] != 3:
        raise ValueError("Expected exactly one RGBA float SV_Target0")
    return {"passed": True, "vertexOutputs": vs, "pixelInputs": ps, "pixelOutputs": output,
            "nativeRunnerSignatureRulePassed": True, "interpolatedInputCount": 0}


def prepare_shader(output, source, branch, stage, tint, donor, vertex):
    is_fur = branch.startswith("fur")
    is_auto = branch.endswith("auto")
    declarations = [source["extract"](text)["raw"] for text in [
        "dcl_globalFlags refactoringAllowed",
        "dcl_constantbuffer CB1[141], immediateIndexed" if is_auto else "dcl_constantbuffer CB3[2054], dynamicIndexed",
    ]]
    declarations += [words(0x04000059, 0x00208e46, 13, 2),
                     source["extract"]("dcl_output o0.xyzw")["raw"],
                     source["extract"]("dcl_temps 35" if is_fur else "dcl_temps 39")["raw"]]
    # cb13[0].xyz is original-prelight RGB, cb13[1].x is metallic.
    body = b"".join(declarations)
    body += mov("temp", 5 if is_fur else 9, "xyz", operand_source("cb", 13, row=0))
    if is_fur:
        body += mov("temp", 7, "y", operand_source("cb", 13, "xxxx", row=1))
    if not is_auto:
        # Integer zero preserves dynamic original cb3[r*.component + 6].yyyy.
        body += mov("temp", 21 if is_fur else 17, "y" if is_fur else "w", immediate(0))
    selection = ([ENERGY] if is_fur else []) + tint[:1 if stage == "first" else 2]
    copied = []
    for text in selection:
        instruction = source["extract"](text)
        offset = 8 + len(body)
        body += instruction["raw"]
        copied.append({key: value for key, value in instruction.items() if key != "raw"} | {"sliceSHEXByteStart": offset})
    result_register = (30 if is_auto else (5 if stage == "first" else 23)) if is_fur else (16 if is_auto else (9 if stage == "first" else 28))
    body += mov("output", 0, "xyz", operand_source("temp", result_register, "xywx" if is_fur and is_auto else "xyzx"))
    body += mov("output", 0, "w", operand_source("temp", 6, "wwww") if is_fur else immediate(0x3f75c28f))
    body += words(0x0100003e)
    code = source["code"][:4] + words(2 + len(body) // 4) + body
    shader = container([(tag, payload) for tag, payload in chunks(donor) if tag in (b"ISGN", b"OSGN")] + [(b"SHEX", code)])
    path = output / f"{branch}-{stage}-original-token-slice.dxbc"
    path.write_bytes(shader)
    decoded = disassemble(path, sha(shader), 0x80)
    decoded_mads = [line.strip() for line in decoded if line.strip().startswith("mad ")]
    if decoded_mads != selection:
        raise ValueError("Controlled shader MAD disassembly differs from source selection")
    for copied_instruction in copied:
        start = copied_instruction["sliceSHEXByteStart"]
        retained = code[start:start + copied_instruction["bytes"]]
        if sha(retained) != copied_instruction["sha256"]:
            raise ValueError("Copied original instruction token bytes changed")
    if stage == "final" and copied[-1]["sliceSHEXByteStart"] != copied[-2]["sliceSHEXByteStart"] + copied[-2]["bytes"]:
        raise ValueError("Final-chain original MAD pair must remain adjacent")
    validate_container_offline(shader)
    path.with_suffix(".asm").write_text("\n".join(decoded) + "\n", encoding="utf-8")
    return {"branch": branch, "stage": stage, **proof(path), "source": proof(source["path"]),
            "copiedInstructions": copied, "copiedInstructionBytesIdentical": True,
            "finalMADPairAdjacent": stage == "final", "offlineContainerValidationPassed": True,
            "originalWholeShaderUnchanged": False, "wrapperAndSignaturesModified": True,
            "outputChannels": "RGB=" + ("source offset after first MAD" if stage == "first" else "rim tint after both MADs") + "; A=energy",
            "offlineABI": validate_abi(vertex, shader)}


def controlled_inputs(hair_fixture):
    rows = []
    for index, item in enumerate(hair_fixture["tintResearch"]):
        branch = "hair-npr" if item["offset"] == .5 else "hair-auto"
        rows.append({"id": f"hair18-{index:02d}-{item['name'].lower().replace('.', 'p')}", "branch": branch,
                     "category": "original-hair18-inputs-only", "hairFixtureIndex": index,
                     "prelight": item["albedo"], "strength": item["strength"], "metallic": 0., "midpoint": item["offset"],
                     "inputSelection": "Exact pre-existing Hair18 float32 inputs. Historical CPU expected/legacy fields are deliberately not consumed."})
    # Fraction is used solely to select float32 inputs near cancellation.
    # It never supplies an expected energy, offset, or tint output.
    nominal_energy = Fraction(from_bits(0x3f75c28f))
    for branch, midpoint in [("fur-auto", .25), ("fur-npr", .5)]:
        for metallic in [0., f32(.23), .5, from_bits(0x3f7fffff), 1.]:
            energy_for_input_selection = nominal_energy * (1 - Fraction(metallic))
            if energy_for_input_selection:
                anchor = f32(float(Fraction(midpoint) / energy_for_input_selection))
                anchor_bits = int(f32_bits(anchor), 16)
                rgb_controls = [(f"adj{delta:+d}", [from_bits(anchor_bits + delta), f32(.137), f32(1.31)]) for delta in (-1, 0, 1)]
            else:
                rgb_controls = [("zero-energy-rgb" + str(i), rgb) for i, rgb in enumerate([
                    [f32(.17), f32(.137), f32(1.31)], [0., 0., 0.], [1., 1., 1.]])]
            for control, rgb in rgb_controls:
                for strength in [f32(.8), 1., f32(1.3)]:
                    rows.append({"id": f"{branch}-m{f32_bits(metallic)}-{control}-s{f32_bits(strength)}",
                                 "branch": branch, "category": "fur-metallic-energy-controlled-inputs", "prelight": rgb,
                                 "strength": strength, "metallic": metallic, "midpoint": midpoint,
                                 "inputSelection": "Nominal exact-rational energy used only for cancellation input selection; GPU original energy MAD remains the oracle, including metallic=1 zero-energy controls."})
    if len(rows) != 108 or sum(row["category"] == "original-hair18-inputs-only" for row in rows) != 18:
        raise ValueError("Expected Hair18 plus 90 Fur controlled inputs")
    return rows


def run(output):
    output = output.resolve()
    if output.exists() and any(output.iterdir()):
        raise ValueError("Refusing to replace frozen output. Choose a new --output or use --audit-results: " + str(output))
    fixture_raw = HAIR_FIXTURE.read_bytes()
    if sha(fixture_raw) != HAIR_FIXTURE_SHA:
        raise ValueError("Hair18 frozen source fixture SHA changed")
    fixture = json.loads(fixture_raw)
    if fixture["sourcePS"]["source"]["sha256"] != HAIR_SHA or len(fixture["tintResearch"]) != 18:
        raise ValueError("Hair18 source identity differs")
    sources = {"hair": source_program(HAIR_SOURCE, HAIR_SHA), "fur": source_program(FUR_SOURCE, FUR_SHA)}
    output.mkdir(parents=True, exist_ok=True)
    donor = compile_shader("float4 PSMain():SV_Target{return float4(0,0,0,1);}", label="RimTintSignatureOnly.hlsl")
    vertex_source = """struct V {float4 p:SV_Position;};
V VSMain(uint id:SV_VertexID){V o;float2 p=float2((id<<1)&2,id&2);o.p=float4(p*float2(2,-2)+float2(-1,1),0,1);return o;}
"""
    vertex = compile_shader(vertex_source, "VSMain", "vs_5_0", 0x8800, "ReplayVS.hlsl")
    vertex_path = output / "controlled-fullscreen-vs.dxbc"
    vertex_path.write_bytes(vertex)
    vertex_path.with_suffix(".hlsl").write_text(vertex_source, encoding="utf-8")
    hair_auto = fixture["originalSlices"]["autoTint"]["instructions"]
    hair_npr = [fixture["originalSlices"]["nprTint"][key]["instructions"][0] for key in ("firstMAD", "secondMAD")]
    shaders = {}
    for branch, tint in [("hair-auto", hair_auto), ("hair-npr", hair_npr), ("fur-auto", FUR_AUTO), ("fur-npr", FUR_NPR)]:
        for stage in ("first", "final"):
            shaders[branch + "/" + stage] = prepare_shader(output, sources[branch.split("-")[0]], branch, stage, tint, donor, vertex)
    cases = []
    cb_cache = {}
    for control in controlled_inputs(fixture):
        rgb = [f32(x) for x in control["prelight"]]
        strength, metallic = f32(control["strength"]), f32(control["metallic"])
        cb13_raw = struct.pack("<8f", *rgb, 0., metallic, 0., 0., 0.)
        cb13 = output / (control["id"] + "-cb13.raw")
        cb13.write_bytes(cb13_raw)
        slot = 1 if control["branch"].endswith("auto") else 3
        cache_key = (slot, f32_bits(strength))
        if cache_key not in cb_cache:
            cb_raw = bytearray(16 * (141 if slot == 1 else 2054))
            struct.pack_into("<f", cb_raw, 16 * (119 if slot == 1 else 6) + (8 if slot == 1 else 4), strength)
            cbpath = output / f"cb{slot}-strength-{f32_bits(strength)}.raw"
            cbpath.write_bytes(cb_raw)
            cb_cache[cache_key] = proof(cbpath)
        constants = [{"Slot": slot, "Stage": "PS", "RawPath": cb_cache[cache_key]["path"]}, {"Slot": 13, "Stage": "PS", "RawPath": str(cb13)}]
        stages = {}
        for stage in ("first", "final"):
            shader = shaders[control["branch"] + "/" + stage]
            label = control["id"] + "-" + stage
            job = {"Label": label, "Output": str(output / "executions" / label),
                   "PixelShader": shader["path"], "PixelSha256": shader["sha256"].upper(),
                   "VertexShader": str(vertex_path), "VertexSha256": sha(vertex).upper(),
                   "Width": 1, "Height": 1, "TargetFormat": "R32G32B32A32_Float", "RenderTargets": 1,
                   "Constants": constants, "Samplers": [{"Slot": 0, "State": "PointClamp"}], "Boundary": BOUNDARY}
            jobpath = output / (label + ".json")
            write_json(jobpath, job)
            stages[stage] = {"job": proof(jobpath), "shaderKey": control["branch"] + "/" + stage,
                             "result": str(Path(job["Output"]) / "replay-report.json")}
        cases.append({**control, "prelight": rgb, "strength": strength, "metallic": metallic,
                      "prelightFloat32Bits": [f32_bits(x) for x in rgb], "strengthFloat32Bits": f32_bits(strength),
                      "metallicFloat32Bits": f32_bits(metallic), "stages": stages,
                      "constantUploads": [{"Slot": slot, "Stage": "PS", **cb_cache[cache_key]}, {"Slot": 13, "Stage": "PS", **proof(cb13)}]})
    runner_source = RUNNER.parent.parent / "runner-src/Program.cs"
    tool_source = Path("D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/Program.cs")
    if runner_source.read_bytes() != tool_source.read_bytes():
        raise ValueError("Frozen runner source differs from inspected tool ABI")
    report = {"schema": "endfield-rim-tint-native-token-slices-v1", "prepared": True, "gpuExecuted": False,
              "originalWholeShaderUnchanged": False, "wrapperAndSignaturesModified": True,
              "sourceHairFixture": proof(HAIR_FIXTURE), "preparer": proof(Path(__file__)),
              "sourcePrograms": {key: proof(value["path"]) for key, value in sources.items()},
              "runner": str(RUNNER), "runnerIdentity": [proof(path) for path in (RUNNER, RUNNER.with_suffix(".dll"), runner_source, tool_source)],
              "runnerSourceEqualsToolSource": True, "vertexShader": proof(vertex_path), "shaders": shaders,
              "caseCount": len(cases), "jobCount": len(cases) * 2, "cases": cases,
              "offlineABI": {"passed": True, "renderTargetCount": 1, "renderTargetFormat": "R32G32B32A32_Float",
                             "width": 1, "height": 1, "expectedRawTargetBytes": 16, "runtimeCompilationNeeded": False,
                             "sourceConstantRegisters": {"AutoStrength": "cb1[119].z", "NPRStrength": "cb3[6].y"},
                             "controlledInputRegister": "cb13[0].xyz=prelight; cb13[1].x=metallic; all other cb13 components=0",
                             "dynamicIndexCutpoint": "Hair r17.w/Fur r21.y receive integer zero via controlled MOV; original relative CB operands are unchanged.",
                             "hardwareCreatePixelShaderStillRequired": True},
              "cpuExpectedRGBGenerated": False, "scope": BOUNDARY,
              "executionPolicy": "Prepared only. Root owns any later serialized GPU execution and same-adapter production comparison.",
              "executionOrder": [case["stages"][stage]["job"]["path"] for case in cases for stage in ("first", "final")]}
    write_json(output / "prepare-report.json", report)
    return report


def audit_results(output):
    """Audit already existing files. Never launches jobs or evaluates CPU MAD."""
    prepared = json.loads((output / "prepare-report.json").read_text(encoding="utf-8"))
    if prepared["originalWholeShaderUnchanged"] or not prepared["wrapperAndSignaturesModified"]:
        raise ValueError("Invalid whole-source scope claim")
    for identity in [prepared["vertexShader"], *prepared["sourcePrograms"].values(), *prepared["runnerIdentity"],
                     prepared["sourceHairFixture"], prepared["preparer"], *prepared["shaders"].values()]:
        if sha(Path(identity["path"]).read_bytes()) != identity["sha256"]:
            raise ValueError("Frozen identity changed: " + identity["path"])
    rows, missing, adapters = [], [], set()
    for case in prepared["cases"]:
        observations, errors = {}, []
        for upload in case["constantUploads"]:
            if sha(Path(upload["path"]).read_bytes()) != upload["sha256"]:
                raise ValueError("Frozen constant upload changed")
        for stage, entry in case["stages"].items():
            jobpath = Path(entry["job"]["path"])
            if sha(jobpath.read_bytes()) != entry["job"]["sha256"]:
                raise ValueError("Frozen job changed")
            resultpath = Path(entry["result"])
            if not resultpath.is_file():
                missing.append(str(resultpath)); continue
            replay = json.loads(resultpath.read_text(encoding="utf-8"))
            shader = prepared["shaders"][entry["shaderKey"]]
            def need(condition, message):
                if not condition:
                    errors.append(stage + ": " + message)
            need(replay.get("schema") == "endfield-native-dxbc-replay-v1" and replay.get("passed") is True and replay.get("drawCount") == 1, "Runner did not complete one successful draw")
            need(replay.get("varyingSignatureValidated") is True, "Missing varying ABI validation")
            need(str(replay.get("inputSha256", "")).lower() == entry["job"]["sha256"], "Executed frozen job SHA differs")
            need(str(replay.get("pixelShader", {}).get("sha256", "")).lower() == shader["sha256"], "Executed PS SHA differs")
            need(str(replay.get("vertexShader", {}).get("sha256", "")).lower() == prepared["vertexShader"]["sha256"], "Executed VS SHA differs")
            actual_cb = replay.get("constants", [])
            need(len(actual_cb) == len(case["constantUploads"]) and all(any(
                item.get("Slot") == expected["Slot"] and item.get("Stage") == expected["Stage"] and item.get("bytes") == expected["bytes"]
                and str(item.get("sha256", "")).lower() == expected["sha256"] for item in actual_cb) for expected in case["constantUploads"]), "Exact original/control CB upload differs")
            adapter = replay.get("adapter", "")
            need(bool(adapter), "Missing hardware adapter identity")
            if adapter:
                adapters.add(adapter)
            targets = replay.get("renderTargets", [])
            need(len(targets) == 1, "Expected one target")
            if len(targets) == 1:
                target = targets[0]
                need(target.get("width") == 1 and target.get("height") == 1 and target.get("format") == "R32G32B32A32_Float", "Target extent/format differs")
                rawpath = Path(target.get("path", ""))
                if not rawpath.is_file():
                    errors.append(stage + ": raw target missing")
                else:
                    raw = rawpath.read_bytes()
                    need(len(raw) == 16 and sha(raw) == str(target.get("sha256", "")).lower(), "Raw target SHA/extent differs")
                    if len(raw) == 16:
                        rgba = struct.unpack("<4f", raw)
                        need(all(math.isfinite(value) for value in rgba), "Nonfinite output")
                        observations[stage] = {"rgba": list(rgba), "float32Bits": [f32_bits(value) for value in rgba], "raw": proof(rawpath), "replay": proof(resultpath)}
        if set(observations) == {"first", "final"} and observations["first"]["float32Bits"][3] != observations["final"]["float32Bits"][3]:
            errors.append("Paired first/final energy bits differ")
        rows.append({"id": case["id"], "passed": not errors and len(observations) == 2, "errors": errors, "observations": observations})
    audit = {"schema": "endfield-rim-tint-native-token-result-audit-v1", "complete": not missing,
             "passed": not missing and len(adapters) == 1 and all(row["passed"] for row in rows),
             "caseCount": len(rows), "completedJobCount": sum(len(row["observations"]) for row in rows), "expectedJobCount": prepared["jobCount"],
             "missing": missing, "hardwareAdapters": sorted(adapters), "sameAdapterAcrossOracleJobs": len(adapters) == 1,
             "rows": rows, "originalWholeShaderUnchanged": False, "productionComparisonPerformed": False,
             "cpuExpectedRGBGenerated": False, "scope": BOUNDARY}
    write_json(output / "result-audit.json", audit)
    return audit


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--audit-results", action="store_true", help="Read pre-existing reports/readbacks only; never invokes runner")
    args = parser.parse_args()
    report = audit_results(args.output.resolve()) if args.audit_results else run(args.output)
    keys = ("complete", "passed", "completedJobCount", "expectedJobCount") if args.audit_results else ("prepared", "gpuExecuted", "caseCount", "jobCount", "originalWholeShaderUnchanged")
    print(json.dumps({key: report[key] for key in keys}, indent=2))
    if args.audit_results and not report["passed"]:
        raise SystemExit(1)

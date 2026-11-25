#!/usr/bin/env python3
"""Offline energy controls reusing the already frozen Fur NPR native slices.

Never invokes Unity, a GPU/device, a runner, or a subprocess. No shader is
compiled, patched or rewritten. No CPU expected energy/offset/tint is computed.
Only additional job documents and exact float32 CB uploads are prepared in a
separate directory. The frozen v1 preparer/manifest/shaders remain untouched.
"""
from __future__ import annotations

import argparse
import copy
import json
from pathlib import Path
import struct

from prepare_rim_tint_native_slice import (
    BOUNDARY, SOURCE_RESULTS, audit_results as audit_native_results,
    f32, f32_bits, from_bits, proof, sha, write_json,
)

V1 = SOURCE_RESULTS / "RimTint/NativeOracle/prepare-report.json"
V1_SHA = "84f30e84b4215ab70bf4a2d12639692e4cfe44388e5f072c35f66f077be2ac6b"
SOURCE_AUDIT = SOURCE_RESULTS / "forward-rim-tint-transport-source-audit.json"
OUTPUT = SOURCE_RESULTS / "RimTint/NativeOracleEnergy"
METALLIC_BITS = [0x00000000, 0x3ddce3f7, 0x3ed57c27, 0x3b265789,
                 0x3e7afdd2, 0x3f000000, 0x3f800000, 0xbe800000, 0x3fa00000]
COUNTEREXAMPLES = {0x3ddce3f7, 0x3e7afdd2}
ENERGY_BOUNDARY = (
    "Additional fixed-prelight energy controls. Original raw metallic is injected without clamp, "
    "including -0.25 and 1.25 and designated factored-energy rounding counterexample inputs. "
    "The original v1 Fur NPR first/final PS and fullscreen VS files are reused without modification. "
    "No CPU source-audit numeric outputs are imported as GPU expectations. " + BOUNDARY
)


def verify_identity(identity):
    path = Path(identity["path"])
    raw = path.read_bytes()
    if len(raw) != identity["bytes"] or sha(raw) != identity["sha256"]:
        raise ValueError("Frozen file identity changed: " + str(path))


def assert_v1_unchanged(identities):
    for identity in identities:
        verify_identity(identity)


def run(output):
    output = output.resolve()
    if output.exists() and any(output.iterdir()):
        raise ValueError("Refusing to replace frozen output; choose a new --output or use --audit-results")
    raw = V1.read_bytes()
    if sha(raw) != V1_SHA:
        raise ValueError("Frozen v1 prepare manifest SHA differs")
    parent = json.loads(raw)
    if parent["originalWholeShaderUnchanged"] or not parent["wrapperAndSignaturesModified"]:
        raise ValueError("Invalid inherited original-token slice scope")
    source_audit_raw = SOURCE_AUDIT.read_bytes()
    source_audit = json.loads(source_audit_raw)
    source_control_bits = [int(item["metallicBits"], 16) for item in source_audit["energy"]["controlFixtures"]]
    if source_control_bits != METALLIC_BITS:
        raise ValueError("Source-audit metallic input bit inventory differs")
    template_case = next(case for case in parent["cases"] if case["branch"] == "fur-npr"
                         and case["strengthFloat32Bits"] == "3f4ccccd")
    template_jobs = {stage: json.loads(Path(template_case["stages"][stage]["job"]["path"]).read_bytes())
                     for stage in ("first", "final")}
    strength_upload = next(item for item in template_case["constantUploads"] if item["Slot"] == 3)
    inherited = [proof(V1), parent["preparer"], parent["vertexShader"], strength_upload]
    inherited += [parent["shaders"]["fur-npr/" + stage] for stage in ("first", "final")]
    inherited += [template_case["stages"][stage]["job"] for stage in ("first", "final")]
    inherited += [parent["sourceHairFixture"], *parent["sourcePrograms"].values(), *parent["runnerIdentity"]]
    # Strip nested shader/upload metadata from the immutable identity snapshot.
    inherited = [{key: identity[key] for key in ("path", "bytes", "sha256")} for identity in inherited]
    assert_v1_unchanged(inherited)
    for stage, job in template_jobs.items():
        if job["PixelShader"] != parent["shaders"]["fur-npr/" + stage]["path"] \
                or job["VertexShader"] != parent["vertexShader"]["path"] \
                or (job["Width"], job["Height"], job["RenderTargets"], job["TargetFormat"]) != (1, 1, 1, "R32G32B32A32_Float"):
            raise ValueError("Unexpected inherited frozen replay ABI")
    output.mkdir(parents=True, exist_ok=True)
    # Copy the complete original CB3 upload byte-for-byte; strength remains at
    # cb3[6].y, with the v1 shader's unchanged dynamic-index integer-zero MOV.
    cb3_raw = Path(strength_upload["path"]).read_bytes()
    cb3_path = output / "cb3-strength-3f4ccccd.raw"
    cb3_path.write_bytes(cb3_raw)
    strength = from_bits(0x3f4ccccd)
    if len(cb3_raw) != 2054 * 16 or struct.unpack_from("<I", cb3_raw, 6 * 16 + 4)[0] != 0x3f4ccccd:
        raise ValueError("Frozen CB3 strength extent/bytes differ")
    rgb = [f32(.52), f32(.137), f32(1.31)]
    cases = []
    for metallic_bits in METALLIC_BITS:
        metallic = from_bits(metallic_bits)
        label = f"fur-npr-energy-m{metallic_bits:08x}"
        cb13_raw = struct.pack("<4f", *rgb, 0.) + struct.pack("<4I", metallic_bits, 0, 0, 0)
        cb13_path = output / (label + "-cb13.raw")
        cb13_path.write_bytes(cb13_raw)
        if len(cb13_raw) != 32 or struct.unpack_from("<I", cb13_raw, 16)[0] != metallic_bits:
            raise ValueError("Raw metallic bits were not retained")
        stages = {}
        for stage in ("first", "final"):
            job = copy.deepcopy(template_jobs[stage])
            job["Label"] = label + "-" + stage
            job["Output"] = str(output / "executions" / job["Label"])
            job["Constants"] = [
                {"Slot": 3, "Stage": "PS", "RawPath": str(cb3_path)},
                {"Slot": 13, "Stage": "PS", "RawPath": str(cb13_path)},
            ]
            job["Boundary"] = ENERGY_BOUNDARY
            # All fields other than naming/output/constants/boundary must retain
            # the actual frozen v1 job ABI, particularly both shader paths/SHA.
            changed = {key for key in job if job[key] != template_jobs[stage][key]}
            if changed - {"Label", "Output", "Constants", "Boundary"}:
                raise ValueError("Unexpected inherited replay ABI change")
            jobpath = output / (job["Label"] + ".json")
            write_json(jobpath, job)
            stages[stage] = {"job": proof(jobpath), "shaderKey": "fur-npr/" + stage,
                             "result": str(Path(job["Output"]) / "replay-report.json")}
        purpose = "factored-energy-rounding-counterexample-input" if metallic_bits in COUNTEREXAMPLES \
            else ("raw-metallic-unclamped-out-of-range-control" if metallic < 0 or metallic > 1 else "source-audit-energy-input")
        cases.append({"id": label, "branch": "fur-npr", "category": "fur-energy-mad-and-unclamped-controls",
                      "controlPurpose": purpose, "designatedCounterexampleInput": metallic_bits in COUNTEREXAMPLES,
                      "prelight": rgb, "strength": strength, "metallic": metallic, "midpoint": .5,
                      "prelightFloat32Bits": [f32_bits(value) for value in rgb],
                      "strengthFloat32Bits": f32_bits(strength), "metallicFloat32Bits": f"{metallic_bits:08x}",
                      "inputSelection": "Exact nine source-audit metal input bits only; source-audit numeric expected outputs are not copied or evaluated.",
                      "stages": stages, "constantUploads": [
                          {"Slot": 3, "Stage": "PS", **proof(cb3_path)},
                          {"Slot": 13, "Stage": "PS", **proof(cb13_path)}]})
    report = {"schema": "endfield-rim-tint-native-energy-controls-v1", "prepared": True, "gpuExecuted": False,
              "originalWholeShaderUnchanged": False, "wrapperAndSignaturesModified": True,
              "newShaderCompilationPerformed": False, "v1ShadersModified": False,
              "preparer": proof(Path(__file__)), "parentPrepareManifest": proof(V1), "v1FrozenIdentities": inherited,
              "v1FrozenFilesUnchangedAfterPreparation": True,
              "sourceControlInputProvenance": {"sourceAudit": proof(SOURCE_AUDIT),
                                               "metallicFloat32Bits": [f"{value:08x}" for value in METALLIC_BITS],
                                               "numericExpectedFieldsConsumed": False},
              "sourceHairFixture": parent["sourceHairFixture"], "sourcePrograms": parent["sourcePrograms"],
              "runner": parent["runner"], "runnerIdentity": parent["runnerIdentity"],
              "runnerSourceEqualsToolSource": parent["runnerSourceEqualsToolSource"],
              "vertexShader": parent["vertexShader"],
              "shaders": {key: parent["shaders"][key] for key in ("fur-npr/first", "fur-npr/final")},
              "caseCount": len(cases), "jobCount": len(cases) * 2, "cases": cases,
              "offlineABI": {**parent["offlineABI"], "reusedV1JobABI": True,
                             "copiedV1StrengthCBIdentical": proof(cb3_path)["sha256"] == strength_upload["sha256"]},
              "cpuExpectedRGBGenerated": False, "scope": ENERGY_BOUNDARY,
              "executionPolicy": "Prepared only; root owns any later serialized GPU execution and actual Forward/core comparison.",
              "executionOrder": [case["stages"][stage]["job"]["path"] for case in cases for stage in ("first", "final")]}
    assert_v1_unchanged(inherited)
    write_json(output / "prepare-report.json", report)
    write_json(output / "offline-preflight.json", {
        "schema": "endfield-rim-tint-energy-controls-offline-preflight-v1", "passed": True,
        "gpuExecuted": False, "runnerInvoked": False, "newShaderCompilationPerformed": False,
        "caseCount": len(cases), "jobCount": len(cases) * 2, "v1FrozenFilesUnchanged": True,
        "designatedCounterexampleBits": ["3ddce3f7", "3e7afdd2"],
        "unclampedOutOfRangeBits": ["be800000", "3fa00000"],
        "copiedV1StrengthCBIdentical": True, "rawMetallicFloat32BitsPreserved": True,
        "cpuExpectedRGBGenerated": False, "prepareManifest": proof(output / "prepare-report.json")})
    return report


def audit_results(output):
    """Read existing replay reports only, retaining v1 result rows structure."""
    prepared = json.loads((output / "prepare-report.json").read_bytes())
    assert_v1_unchanged(prepared["v1FrozenIdentities"])
    report = audit_native_results(output)
    # The inherited auditor validates frozen jobs/CBs/shaders, one successful
    # draw, actual readback bits, paired energy bits, and a single adapter. It
    # never evaluates an energy/offset/tint arithmetic reference on the CPU.
    report["schema"] = "endfield-rim-tint-native-energy-control-result-audit-v1"
    report["scope"] = ENERGY_BOUNDARY
    report["parentPrepareManifest"] = prepared["parentPrepareManifest"]
    report["v1FrozenFilesUnchanged"] = True
    report["newShaderCompilationPerformed"] = False
    controls = {case["id"]: case for case in prepared["cases"]}
    for row in report["rows"]:
        control = controls[row["id"]]
        row["metallicFloat32Bits"] = control["metallicFloat32Bits"]
        row["controlPurpose"] = control["controlPurpose"]
    assert_v1_unchanged(prepared["v1FrozenIdentities"])
    write_json(output / "result-audit.json", report)
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    parser.add_argument("--audit-results", action="store_true", help="Audit existing replay files only; never invokes runner")
    args = parser.parse_args()
    report = audit_results(args.output.resolve()) if args.audit_results else run(args.output)
    keys = ("complete", "passed", "completedJobCount", "expectedJobCount") if args.audit_results else \
        ("prepared", "gpuExecuted", "caseCount", "jobCount", "v1FrozenFilesUnchangedAfterPreparation")
    print(json.dumps({key: report[key] for key in keys}, indent=2))
    if args.audit_results and not report["passed"]:
        raise SystemExit(1)

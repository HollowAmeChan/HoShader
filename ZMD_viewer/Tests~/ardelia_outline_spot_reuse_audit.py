#!/usr/bin/env python3
"""Re-run both original Outline Spot arithmetic paths on the same 28 inputs.

HEX instructions are authoritative. Comparison sampler outputs are intercepted;
this is CPU source arithmetic, not a GPU/atlas/caller or whole-shader replay.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path

from ardelia_captured_lighting_audit import need, proof
from ardelia_outline_normal_producer_audit import PS, PS_SHA, shader
from fur_instruction_oracle import bits, from_bits
from outline_material_inputs_audit import INDEX, PROJECT, read
from outline_prelight_oracle import slice_evidence
from outline_spot_oracle import SpotMachine, run as run_original_ake

REPO = Path(__file__).resolve().parents[2]
OUTPUT = PROJECT / "TestResults/ArdeliaFurSource/outline-spot-reuse-source-audit.json"


def run():
    identity, source = shader(read(INDEX), PS, PS_SHA)
    # Re-execute Ake's original shader oracle in memory. Do not merely trust
    # old JSON expected numbers, and do not rewrite its frozen fixture file.
    ake = run_original_ake()
    need(ake["passed"] and ake["fixtureCount"] == 28, "Original Ake Spot source set changed")
    cuts = {name: slice_evidence(source, first-1, last-1) for name, first, last in (
        ("delta", 743, 743), ("biasAndProjection", 753, 764),
        ("comparisonKernel", 768, 845), ("fadeAndStrength", 846, 858),
        ("spotFlagSelection", 615, 617), ("requestedShadowFlag", 718, 723))}
    need(cuts["delta"]["instructions"] == ["add r21.xyz, r4.xyzx, -cb3[r19.x + 6].xyzx"],
         "Source Spot delta owner moved")
    delta = [cuts["delta"]["instructions"][0].replace("cb3[r19.x + 6]", "cb3[7]")]
    bias = cuts["biasAndProjection"]["instructions"]
    kernel = []
    intercepted = []
    for instruction in cuts["comparisonKernel"]["instructions"]:
        if instruction.startswith("iadd r14.y, r22.x,"):
            intercepted.append(instruction)
            continue
        if instruction.startswith("ld_raw_indexable"):
            need("r24.xy," in instruction, "Unexpected original raw read in Spot kernel")
            intercepted.append(instruction)
            kernel += ["mov r24.x, FixtureFade.z", "mov r24.y, FixtureFade.w"]
        else:
            kernel.append(instruction)
    need(len(intercepted) == 2 and sum(line.startswith("sample_c_lz") for line in kernel) == 9,
         "Original Spot fade-input interception or nine-comparison count changed")
    fade = cuts["fadeAndStrength"]["instructions"]
    maxima = {name: 0.0 for name in ("biasedWorld", "projectedClip", "shadowCoord", "tapUV", "tapDepth",
                                    "tapWeight", "filtered", "visibility")}
    rows = []
    for fixture in ake["fixtures"]:
        registers = {"r4": [*fixture["positionWS"], 0], "r6": [*fixture["normalWS"], 0],
                     "r24": [fixture["biasFade"][0], fixture["biasFade"][1], 0, 0],
                     "cb3[7]": [*fixture["lightPosition"], 0]}
        for index in range(4):
            registers["r"+str(25+index)] = fixture["receiverColumns"][index*4:index*4+4]
        machine = SpotMachine(registers).run(delta+bias[:7])
        world = machine.registers["r21"][:3]
        machine.run(bias[7:-1])
        clip = machine.registers["r21"].copy()
        machine.run(bias[-1:])
        coordinates = machine.registers["r21"][:3]
        prepared = {**machine.registers, "r24": fixture["tileMinMax"], "r22": [0, 0, 0, 0],
                    "r10": [0, 0, 0, from_bits(0xffffffff)], "cb5[64]": fixture["atlasInfo"],
                    "FixtureFade": fixture["biasFade"]}
        evaluated = SpotMachine(prepared).run(kernel)
        filtered = evaluated.registers["r13"][1]
        taps = evaluated.samples.copy()
        domain = bits(evaluated.registers["r14"][1]) == 0
        need(domain == fixture["domainValid"], "Original Ake/Arde invalid-domain mask differs")
        evaluated.run(fade)
        visibility = evaluated.registers["r10"][3]
        errors = {"filtered": abs(filtered-fixture["expectedFilteredDiagnostic"]),
                  "visibility": abs(visibility-fixture["expectedVisibilityDiagnostic"])}
        for name, value in (("biasedWorld", world), ("projectedClip", clip), ("shadowCoord", coordinates)):
            errors[name] = max(abs(a-b) for a, b in zip(value, fixture[name]))
        errors.update(tapUV=0.0, tapDepth=0.0, tapWeight=0.0)
        tap_rows = []
        for index, tap in enumerate(taps):
            reference = fixture["taps"][index]
            basis = SpotMachine(prepared, basis=index).run(kernel)
            weight = basis.registers["r13"][1]
            errors["tapUV"] = max(errors["tapUV"], *(abs(a-b) for a, b in zip(tap["uv"], reference["uv"])))
            errors["tapDepth"] = max(errors["tapDepth"], abs(tap["compareDepth"]-reference["compareDepth"]))
            errors["tapWeight"] = max(errors["tapWeight"], abs(weight-reference["weight"]))
            tap_rows.append(dict(index=index, ardeliaUV=tap["uv"], akekuriUV=reference["uv"],
                                 ardeliaWeight=weight, akekuriWeight=reference["weight"]))
        for name, value in errors.items(): maxima[name] = max(maxima[name], value)
        need(all(value == 0 for value in errors.values()), "Original Arde/Ake Spot cutpoints differ: "+fixture["name"])
        rows.append(dict(name=fixture["name"], domainValid=domain, errors=errors,
                         ardeliaVisibility=visibility, akekuriVisibility=fixture["expectedVisibilityDiagnostic"], taps=tap_rows))
    branch_path = PROJECT / "TestResults/ArdeliaFurSource/outline-opaque-captured-branch-source-audit.json"
    branch = read(branch_path)
    light = next(item for item in branch["localLights"]["records"] if item["nativeIndex"] == 5)
    need(light["nprKind"] == 3 and light["requiresSpotShadow"] and light["sourceShadowIndex"] == 944
         and light["records"][0][3] == 0, "Current Ardelia Spot944 is not the qualified Spot0 Rim input")
    return dict(schema="endfield-ardelia-outline-spot-reuse-source-v1", passed=True,
        scope="Two actual original HEX arithmetic paths, on the same28 source-oracle inputs with intercepted comparison samples. "
              "Bias/projection/domain, every tap UV/depth/basis weight, filtered diagnostic and visibility are identical. "
              "Limited to the Spot0 flag branch; not a Point/cube/general-flag/GPU/caster/whole-PS/caller assertion.",
        producer=proof(Path(__file__)), ardeliaPS=identity, akekuriPS=ake["sourceProgram"],
        originalAkekuriOracle=proof(Path(__file__).with_name("outline_spot_oracle.py")),
        originalArdeliaSlices=cuts, originalAkekuriSlices=ake["sourceSlices"],
        interception=dict(dynamicLightAlias="cb3[r19.x+6] is injected as cb3[7] for the supplied light position.",
                          rawReadReplaced=intercepted, suppliedValues="biasFade.z/w", comparisonResults="diagnostic ramp and nine one-hot bases; no CPU PCF approximation"),
        sourceBranch=proof(branch_path), actualSourceShadowLight=light,
        productionSharedKernel=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldOutlineSpot.hlsl"),
        fixtureCount=len(rows), maximumErrors=maxima, rows=rows,
        sourceFlagExplanation="Spot0 original lightType bit0=0 makes the direct-Spot selector true at615..617 and719..721. "
                              "Consequently855 selects min(smooth distance/edge fade,biasFade.w), as the existing shared kernel does. "
                              "Other flag/point-face paths are not generalized from this proof.",
        originalShadersUnchanged=True, fullShaderReplayed=False, GPUExecuted=False, assetsChanged=False)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False)+"\n", encoding="utf-8")
    print(json.dumps(dict(passed=True, fixtures=result["fixtureCount"], maximumErrors=result["maximumErrors"], output=str(args.output))))


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""Original Akekuri PS Main cutpoints, captured CB packets, injected RD/LUT.

This interpreter executes hash-locked original instruction text, never a
production Main reduction. RD/LUT/Role/radial/prelight are supplied arithmetic
cutpoints, not decoded original texels or geometry/shadow producers. It does
not run Unity/GPU, AutoIV, punctual, analytic/volume fog or the complete PS.
"""
from __future__ import annotations

import argparse
import copy
import itertools
import json
import math
from pathlib import Path

from ardelia_captured_lighting_audit import need, one, proof
from fur_instruction_oracle import f32
from outline_material_inputs_audit import ACTORS, CAPTURES, INDEX, cbuffer, program, read
from outline_pixel_pipeline_audit import WINDOWS, code_reference, row
from outline_prelight_oracle import OriginalSlice, slice_evidence


REPO = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-main-cutpoints-original-v2.json"
CANDIDATE = HERE / "EndfieldOutlineMainCutpoints_v2.hlsl"
RANGES = {
    "customEnvironmentIntensity": (114, 116), "customShadowTint": (306, 306),
    "diffuseEnergy": (308, 308), "lutEnergy": (315, 315),
    "mainSelector": (338, 342), "forcedScene": (611, 611),
    "roleAndSceneStrength": (613, 618), "radialNoLWrapAndOneRD": (619, 648),
    "rdChromaAndView": (649, 659), "directGate": (660, 661),
    "ambientAndFallbackGate": (662, 672), "liftGate": (673, 673),
    "diffuseColor": (674, 694), "alphaFactor": (695, 696),
    "radiance": (697, 712), "diffuseAndPremultiply": (713, 714),
    "mainLumaAndExcess": (715, 718), "sourceMainComposition": (750, 752),
}


def vec(values):
    return [f32(x) for x in values]


def normalize(values):
    scale = 1 / math.sqrt(sum(x * x for x in values))
    return vec([x * scale for x in values])


def packets():
    result = []
    for stamp, event in ACTORS[0]["captures"]:
        capture = one(CAPTURES.glob(f"FrameAnalysis-2026-11-16-{stamp}-*"), "Unique Akekuri frame required")
        log = capture / "log.txt"
        lines = log.read_text(encoding="utf-8-sig").splitlines()
        constants, evidence = {}, []
        for slot in (0, 1, 3, 5, 6):
            lock = WINDOWS["Akekuri"][slot] if stamp == "031607" else None
            constants[slot], binding = cbuffer(capture, lines, "PS", event, slot, lock)
            evidence.append(binding)
        cp = [row(constants[1], 110 + i) for i in range(17)]
        scene = dict(directionalDirection=row(constants[3], 0), directionalColor=row(constants[3], 1),
                     directionalCustomData1=row(constants[3], 3), directionalCustomData2=row(constants[3], 4),
                     environmentGlobalParams0=row(constants[1], 29), exposureWithMiscParams=row(constants[1], 27),
                     directionalShadowStrength=row(constants[5], 34)[0])
        forced = row(constants[5], 35)
        alpha = row(constants[6], 1)[2]
        need(cp[1][1] >= .5 and not any(cp[8][:3]) and forced[2:] == [1., 1.] and alpha == 0.,
             "Captured branch is no longer CustomTint/CP8zero/forcedScene1/AlphaFlag0")
        result.append(dict(name=f"Akekuri-{stamp}-draw{event}", capture=str(capture), event=event,
                           log=proof(log), cbWindows=evidence, cp=cp, scene=scene,
                           cameraBackward=row(constants[0], 6), forcedSceneControl=forced, sourceAlphaFlag=alpha,
                           activeBranch=dict(customTint=True, autoRimRGBZero=True, forceSceneVisibility=1.,
                                             originalAutoIVSampled=False, originalGlobalFogReady=False)))
    return result


def execute(slices, packet, fixture):
    cp, scene = fixture["cp"], fixture["scene"]
    lut = fixture["decodedInterpolatedLUT"]
    registers = {f"cb1[{110 + n}]": value for n, value in enumerate(cp)}
    registers.update({"cb0[6]": fixture["cameraBackward"], "cb1[29]": scene["environmentGlobalParams0"],
        "cb1[27]": scene["exposureWithMiscParams"], "cb3[0]": scene["directionalDirection"],
        "cb3[3]": scene["directionalCustomData1"], "cb5[34]": [scene["directionalShadowStrength"], 0., 0., 0.],
        "cb5[35]": fixture["forcedSceneControl"], "cb6[1]": [0., 0., fixture["sourceAlphaFlag"], 0.],
        "r2": [fixture["rawRole"], 0., 0., 0.], "r3": [*fixture["paletteRadial"], 0.],
        "r4": fixture["prelight"], "r5": [0., 0., 0., 0.], "r6": [lut[0], 0., lut[1], lut[2]]})
    machine = OriginalSlice(registers, {"t14": fixture["decodedRD"]})
    expected = {}
    for name in RANGES:
        machine.run(slices[name]["instructions"])
        r = machine.registers
        if name == "customEnvironmentIntensity": expected["environmentIntensity"] = r["r6"][1]
        elif name == "customShadowTint": expected["shadowTint"] = r["r10"][:3]
        elif name == "diffuseEnergy": expected["nativeDiffuse"] = r["r9"][:3]
        elif name == "lutEnergy": expected["nativeShadow"] = [r["r6"][i] for i in (0, 2, 3)]
        elif name == "mainSelector":
            expected.update(selectedDirection=r["r7"][:3], selectedColor=r["r11"][:3], selectedIntensity=r["r11"][3])
        elif name == "roleAndSceneStrength": expected.update(roleG=r["r2"][0], castShadow=r["r3"][3])
        elif name == "radialNoLWrapAndOneRD": expected["rampU"] = machine.samples[-1]["uv"][0]
        elif name == "rdChromaAndView": expected["viewGate"] = r["r7"][0]
        elif name == "directGate": expected["gates"] = [r["r7"][1]]
        elif name == "ambientAndFallbackGate": expected["gates"].append(r["r7"][2])
        elif name == "liftGate": expected["gates"].append(r["r7"][0])
        elif name == "diffuseColor": expected["diffuseColor"] = r["r13"][:3]
        elif name == "alphaFactor": expected["alphaFactor"] = r["r5"][3]
        elif name == "radiance": expected["radiance"] = r["r7"][:3]
        elif name == "diffuseAndPremultiply": expected.update(diffuse=r["r7"][:3], premultiplied=r["r10"][:3])
        elif name == "mainLumaAndExcess": expected.update(luminance=r["r6"][1], excess=r["r7"][3])
        elif name == "sourceMainComposition": expected["composed"] = r["r7"][:3]
    need(len(machine.samples) == 1 and machine.samples[0]["texture"] == "t14", "Main must use exactly one injected RD query")
    need(all(math.isfinite(x) for value in expected.values() for x in (value if isinstance(value, list) else [value])),
         "An original Main input lane is missing/non-finite")
    # These directly encode the source operand ownership and are not an
    # independently substituted EvaluateNativeMain implementation.
    strength = scene["directionalShadowStrength"]
    need(abs(expected["roleG"] - (1 + strength * (fixture["rawRole"] - 1))) < 2e-7,
         "Role strength source cutpoint changed")
    raw_cast = 1 + strength * (fixture["forcedSceneControl"][2] - 1)
    need(abs(expected["castShadow"] - (raw_cast + cp[1][2] * (1 - raw_cast))) < 2e-7,
         "CP1.z must affect scene cast only")
    fixture["expected"] = expected
    fixture["cpFlat"] = [value for parameter in cp for value in parameter]
    fixture["expectedSourceRDQuery"] = machine.samples[0]
    fixture["sourcePacketName"] = packet["name"]
    return fixture


def run():
    identity, source = program(read(INDEX), ACTORS[0]["ps"], ACTORS[0]["psSHA"])
    slices = {name: slice_evidence(source, a - 1, b - 1) for name, (a, b) in RANGES.items()}
    need(slices["customShadowTint"]["instructions"] == ["mov r10.xyz, cb1[112].xyzx"], "Wrong CustomTint branch")
    original_packets = packets()
    fixtures = []
    prelights = ((.08, .31, .72, .2), (.53, .71, .11, .71), (1.2, .7, 1.7, 1.))
    rds = ((.28, .44, .37, 0.), (.18, .91, .45, .37), (1., 1., 1., 1.))
    radial = [normalize(v) for v in ((.8, 2**-14, .6), (-.4, 2**-14, -.9165), (.1, 2**-14, -.99499))]

    def make(packet, name, number, scope):
        return dict(name=name, inputScope=scope, cp=copy.deepcopy(packet["cp"]), scene=copy.deepcopy(packet["scene"]),
                    cameraBackward=packet["cameraBackward"], sourceAlphaFlag=packet["sourceAlphaFlag"],
                    forcedSceneControl=list(packet["forcedSceneControl"]), paletteRadial=radial[number % 3],
                    prelight=vec(prelights[number % 3]), decodedRD=vec(rds[number % 3]),
                    decodedInterpolatedLUT=vec((.12, .21, .34)), rawRole=0.)

    for packet in original_packets:
        for number, (role, sample_index) in enumerate(itertools.product((0., .37, 1.), range(3))):
            f = make(packet, f"{packet['name']}-role{role}-cutpoint{sample_index}", sample_index,
                     "Captured CB packet; injected arithmetic cutpoints. Not original captured texels/geometry.")
            f["rawRole"] = f32(role)
            fixtures.append(execute(slices, packet, f))
    packet = original_packets[1]
    # Each labeled control changes selected source operands, while holding
    # all unmentioned values to the capture2 packet. This is not another game
    # frame. Distinguishes role/scene strength, CP1.z, LUT and alpha ownership.
    controls = [
        ("role-zero-strength035", {"strength": .35, "role": 0.}),
        ("role-fraction-strength035", {"strength": .35, "role": .37}),
        ("role-out-of-unit-no-clamp", {"strength": .35, "role": 1.3}),
        ("scene-zero-strength035", {"strength": .35, "forceScene": 0., "role": .37}),
        ("scene-fraction-strength035", {"strength": .35, "forceScene": .27, "role": .37}),
        ("scene-only-override-fraction", {"strength": .35, "forceScene": .27, "role": .37, "sceneOverride": .5}),
        ("scene-only-override-one", {"strength": .35, "forceScene": .27, "role": .37, "sceneOverride": 1.}),
        ("lut-black", {"lut": (0., 0., 0.), "role": .37, "forceScene": .42}),
        ("lut-colored", {"lut": (.3, .04, .72), "role": .37, "forceScene": .42}),
        ("lut-white", {"lut": (1., 1., 1.), "role": .37, "forceScene": .42}),
        ("premul-flag-one", {"alpha": 1.}), ("premul-flag-fraction", {"alpha": .35}),
        ("dialog-ambient-zero", {"dialog": 0., "forceScene": .21}),
        ("dialog-ambient-fraction", {"dialog": .43, "forceScene": .21}),
        ("main-direction-scene", {"directionOverride": 0.}),
        ("main-direction-fraction", {"directionOverride": .31}),
        ("main-color-scene", {"colorOverride": 0.}),
        ("main-color-fraction", {"colorOverride": .31}),
        ("main-intensity-custom", {"intensityOverride": 1.}),
        ("main-intensity-fraction", {"intensityOverride": .31}),
        ("wrap-enabled", {"wrap": .3}),
        ("wrap-zero-grade", {"wrap": 0., "grade": .29}),
        ("view-gate-negative", {"camera": (0., 0., -1., 0.)}),
        ("view-gate-positive", {"camera": (0., 0., 1., 0.)}),
        ("environment-bright", {"environment": 4., "forceScene": .41}),
        ("environment-zero", {"environment": 0., "forceScene": .41}),
        ("luma-floor-black", {"lut": (0., 0., 0.), "prelight": (0., 0., 0., .4), "role": .37}),
        ("premul-mad-high-energy", {"alpha": .35, "prelight": (.93, 1.71, .82, .37)}),
        ("premul-mad-low-energy", {"alpha": .79, "prelight": (.031, .071, .012, .27)}),
    ]
    for number, (name, control) in enumerate(controls):
        f = make(packet, "control-" + name, number,
                 "Counterfactual selected-branch operand control; not a captured frame.")
        cp, scene = f["cp"], f["scene"]
        f["rawRole"] = f32(control.get("role", .37))
        if "strength" in control: scene["directionalShadowStrength"] = f32(control["strength"])
        if "forceScene" in control: f["forcedSceneControl"][2] = f32(control["forceScene"])
        if "sceneOverride" in control: cp[1][2] = f32(control["sceneOverride"])
        if "lut" in control: f["decodedInterpolatedLUT"] = vec(control["lut"])
        if "alpha" in control: f["sourceAlphaFlag"] = f32(control["alpha"])
        if "prelight" in control: f["prelight"] = vec(control["prelight"])
        if "dialog" in control: cp[1][0] = f32(control["dialog"])
        if "directionOverride" in control: cp[1][3] = f32(control["directionOverride"])
        if "colorOverride" in control: cp[12][1] = f32(control["colorOverride"])
        if "intensityOverride" in control: cp[12][3] = f32(control["intensityOverride"])
        if "wrap" in control: cp[12][0] = f32(control["wrap"])
        if "grade" in control: cp[11][3] = f32(control["grade"])
        if "camera" in control: f["cameraBackward"] = vec(control["camera"])
        if "environment" in control: scene["environmentGlobalParams0"][0] = f32(control["environment"])
        fixtures.append(execute(slices, packet, f))
    return dict(schema="endfield-outline-main-cutpoints-original-v2", passed=True,
        scope="Original Akekuri native523/ref453 selected CustomTint/CP8rgb0 Main arithmetic at explicitly injected RD/LUT/Role/radial/prelight cutpoints. Three hash-locked captured CB packets plus labeled counterfactual source-operand controls. No original texel/geometry/sampler/shadow producer, AutoIV, global fog, full PS, Unity or GPU claim.",
        producer=proof(Path(__file__)), pixelProgram=identity, originalSlices=slices,
        candidateHLSL=proof(CANDIDATE), frozenLightingHLSL=proof(HERE / "EndfieldOutlineLightingCandidate.hlsl"),
        frozenPrelightHLSL=proof(HERE / "EndfieldOutlinePrelightCandidate.hlsl"),
        productionFunctions=[code_reference("EndfieldIllumination.hlsl", n) for n in
            ("EndfieldResolveIlluminationMainLight", "EndfieldResolveIlluminationEnvironment", "EndfieldResolveIlluminationCastShadow",
             "EndfieldIlluminationClothHairRampU", "EndfieldIlluminationClothHairGates", "EndfieldEvaluateIllumination")],
        capturedPackets=original_packets, fixtureCount=len(fixtures), fixtures=fixtures,
        expectedOutputsPerFixture=11, totalExpectedDraws=len(fixtures)*11+2,
        boundaries=dict(sourceGeometryProduced=False, originalTextureSamplingVerified=False, AutoIVReady=False,
                        globalFogReady=False, wholeOutlineReady=False, ArdeliaImplemented=False,
                        candidateGPUExecuted=False, CPUFloat32WritesUsed=True, GPUFMAExactnessClaimed=False),
        readinessNegativeControls=["CustomTint disabled requires real AutoIV", "CP8rgb nonzero requires separate AutoRim route"])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({key: report[key] for key in ("passed", "fixtureCount", "totalExpectedDraws")}
                     | {"output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()

#!/usr/bin/env python3
"""Original Ardelia opaque Outline94 Main, HEX-only arithmetic cutpoints.

Only this Tests~ script/candidate and one TestResults report are produced.
No normal/RG texture, source geometry, GPU, Unity or scene output is fabricated.
"""
from __future__ import annotations

import argparse
import copy
import json
import math
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_normal_producer_audit import PS, PS_SHA, constant_window, shader
from fur_instruction_oracle import f32
from outline_material_inputs_audit import CAPTURES, INDEX, PROJECT, read
from outline_pixel_pipeline_audit import WINDOWS
from outline_prelight_oracle import OriginalSlice, slice_evidence
from prepare_fur_noise_native_slice import compile_shader

REPO = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
BRANCH = PROJECT / "TestResults/ArdeliaFurSource/outline-opaque-captured-branch-source-audit.json"
CANDIDATE = HERE / "Candidates/ArdeliaOutlineMainCandidate.hlsl"
OUTPUT = PROJECT / "TestResults/ArdeliaFurSource/outline-main-original-fixtures.json"
RANGES = {
    "shadowBrightnessSeed": (106, 106), "customEnvironmentIntensity": (133, 135),
    "customShadowTint": (326, 326), "nonLUTDiffuseAndShadow": (328, 332),
    "mainSelector": (355, 359), "screenSceneStrengthOnly": (361, 364),
    "materialNormalNoLWrapAndOneRD": (365, 394), "rdChromaAndMaterialView": (395, 405),
    "directGate": (406, 407), "probeAmbientTint": (408, 414),
    "deepShadow": (415, 417), "fallbackAndLift": (418, 419),
    "diffuseColor": (420, 440), "alphaFactor": (441, 442),
    "radiance": (443, 458), "diffuse": (459, 459), "premultiply": (460, 460),
    "mainLumaAndExcess": (461, 464), "mainComposition": (505, 507),
}


def vec(value):
    return [f32(component) for component in value]


def normalized(value):
    scale = 1/math.sqrt(sum(component*component for component in value))
    return vec([component*scale for component in value])


def row(raw, index):
    return list(struct.unpack_from("<4f", raw, index*16))


def packet():
    branch = read(BRANCH)
    need(branch["passed"] and branch["event"] == 94 and branch["sourcePS"]["source"]["sha256"] == PS_SHA,
         "Existing exact source branch report changed")
    capture = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Require unique capture2")
    log = capture / "log.txt"
    lines = log.read_text(encoding="utf-8-sig").splitlines()
    constants, evidence = {}, []
    for slot in (0, 1, 3, 5, 6):
        raw, item = constant_window(capture, lines, 94, slot, PS)
        expected_offset, expected_length, expected_hash = WINDOWS["Ardelia"][slot]
        need(item["offsetBytes"] == expected_offset and item["lengthBytes"] == expected_length
             and item["windowSHA256"] == expected_hash, "Frozen source CB window differs")
        constants[slot] = raw
        evidence.append(item)
    cp = [row(constants[1], 110+index) for index in range(17)]
    scene = dict(directionalDirection=row(constants[3], 0), directionalColor=row(constants[3], 1),
                 directionalCustomData1=row(constants[3], 3), directionalCustomData2=row(constants[3], 4),
                 environmentGlobalParams0=row(constants[1], 29), exposureWithMiscParams=row(constants[1], 27),
                 directionalShadowStrength=row(constants[5], 34)[0])
    material = constants[6]
    need(cp[1] == [0, 1, 0, 1] and cp[8] == [0, 0, 0, 1] and cp[12] == [1, 1, 1, 0]
         and scene["directionalShadowStrength"] == 1, "Captured Main branch no longer qualified")
    source = branch["sourceSceneShadowProducer"]
    need(source["capturedBranchSceneR"] == 1 and source["identicalToOutlineShadowData"]
         and source["row35"] == [0, 0, 1, 1], "Captured forced sceneR proof changed")
    alpha = row(material, 1)[2]
    brightness, saturation = row(material, 4)[2:]
    need(alpha == 0 and brightness == f32(.55) and saturation == f32(1.1), "Source material branch changed")
    return dict(name="Ardelia-025956-draw94", capture=str(capture), event=94, log=proof(log), cbWindows=evidence,
                cp=cp, scene=scene, cameraBackward=row(constants[0], 6), sourceAlphaFlag=alpha,
                sourceShadowBrightness=brightness, sourceShadowSaturation=saturation,
                sourceForcedSceneR=1, sourceForcedSceneProof=source,
                scope="Captured CB/branch packet; role G, decoded normal, prelight and RD remain explicit injected cutpoints, not captured pixels.")


def execute(slices, fixture):
    cp, scene = fixture["cp"], fixture["scene"]
    registers = {f"cb1[{110+index}]": value for index, value in enumerate(cp)}
    registers.update({"cb0[6]": fixture["cameraBackward"], "cb1[29]": scene["environmentGlobalParams0"],
        "cb1[27]": scene["exposureWithMiscParams"], "cb3[0]": scene["directionalDirection"],
        "cb3[3]": scene["directionalCustomData1"], "cb5[34]": [scene["directionalShadowStrength"], 0, 0, 0],
        "cb6[1]": [0, 0, fixture["sourceAlphaFlag"], 0],
        "cb6[4]": [0, 0, fixture["sourceShadowBrightness"], fixture["sourceShadowSaturation"]],
        "r0": [0, *fixture["view"]], "r1": [fixture["prelight"][3], 0, 0, 0],
        "r3": [*fixture["prelight"][:3], 0], "r5": [*fixture["paletteRadial"], 0],
        "r6": [*fixture["normalizedBiasNormal"], 0], "r7": [0, 0, 0, 0],
        "r8": [0, 0, fixture["opaqueSceneR"], fixture["opaqueRoleG"]],
        "r10": [*fixture["materialNormal"], 0]})
    machine = OriginalSlice(registers, {"t12": fixture["decodedRD"]})
    expected = {}
    for name in RANGES:
        machine.run(slices[name]["instructions"])
        r = machine.registers
        if name == "customEnvironmentIntensity": expected["environmentIntensity"] = r["r1"][1]
        elif name == "customShadowTint": expected["shadowTint"] = r["r12"][:3]
        elif name == "nonLUTDiffuseAndShadow": expected.update(nativeDiffuse=r["r11"][:3], nativeShadow=r["r7"][:3])
        elif name == "mainSelector": expected.update(selectedDirection=r["r13"][:3], selectedColor=r["r14"][:3], selectedIntensity=r["r14"][3])
        elif name == "screenSceneStrengthOnly": expected.update(roleG=r["r8"][3], castShadow=r["r0"][0])
        elif name == "materialNormalNoLWrapAndOneRD": expected["rampU"] = machine.samples[-1]["uv"][0]
        elif name == "rdChromaAndMaterialView": expected["viewGate"] = r["r3"][3]
        elif name == "directGate": expected["gates"] = [r["r4"][3]]
        elif name == "probeAmbientTint": expected["ambientTint"] = r["r12"][:3]
        elif name == "fallbackAndLift": expected["gates"] += [r["r5"][3], r["r3"][3]]
        elif name == "diffuseColor": expected["diffuseColor"] = [r["r13"][index] for index in (0, 2, 3)]
        elif name == "alphaFactor": expected["alphaFactor"] = r["r2"][3]
        elif name == "radiance": expected["radiance"] = r["r12"][:3]
        elif name == "diffuse": expected["diffuse"] = r["r12"][:3]
        elif name == "premultiply": expected["premultiplied"] = r["r14"][:3]
        elif name == "mainLumaAndExcess": expected.update(luminance=r["r1"][1], excess=r["r3"][3])
        elif name == "mainComposition": expected["composed"] = r["r12"][:3]
    need(len(machine.samples) == 1 and machine.samples[0]["texture"] == "t12", "Source Main must consume one RD LOD0 fetch")
    need(expected["roleG"] == fixture["opaqueRoleG"], "Opaque G was incorrectly strengthened or clamped")
    need(all(math.isfinite(component) for value in expected.values() for component in (value if isinstance(value, list) else [value])), "Missing source input lane")
    fixture.update(expected=expected, expectedSourceRDQuery=machine.samples[0], cpFlat=[component for value in cp for component in value])
    return fixture


def flatten(path, seen=None):
    seen = set() if seen is None else seen
    path = path.resolve()
    if path in seen: return ""
    seen.add(path)
    text = path.read_text(encoding="utf-8-sig")
    def include(match):
        name = match[1]
        prefix = "Packages/com.hoshader.zmd-urp/"
        target = REPO / "ZMD_URP" / name[len(prefix):] if name.startswith(prefix) else path.parent / name
        return flatten(target, seen)
    return re.sub(r'^\s*#include\s+"([^"]+)"\s*$', include, text, flags=re.M)


def run():
    identity, source = shader(read(INDEX), PS, PS_SHA)
    slices = {name: slice_evidence(source, first-1, last-1) for name, (first, last) in RANGES.items()}
    need(slices["customShadowTint"]["instructions"] == ["mov r12.xyz, cb1[112].xyzx"], "Wrong CustomTint source slice")
    need(slices["screenSceneStrengthOnly"]["instructions"] == [
        "add r0.x, r8.z, l(0xbf800000)", "mad r0.x, cb5[34].x, r0.x, l(0x3f800000)",
        "add r2.w, -r0.x, l(0x3f800000)", "mad r0.x, cb1[111].z, r2.w, r0.x"], "Opaque G ownership changed")
    original = packet()
    normals = [normalized(value) for value in ((.12, .96, -.25), (-.74, .3, .6), (.63, -.12, .77))]
    radials = [normalized(value) for value in ((.8, 2**-14, .6), (-.4, 2**-14, -.9165), (.1, 2**-14, -.99499))]
    prelights = [vec(value) for value in ((.08, .31, .72, .2), (.53, .71, .11, .71), (1.2, .7, 1.7, 1))]
    rd = [vec(value) for value in ((.28, .44, .37, 0), (.18, .91, .45, .37), (1, 1, 1, 1))]
    def make(name, number=1):
        index = number % 3
        raw = vec((1.7, -.4, .9))
        return dict(name=name, inputScope="Captured CB packet with injected arithmetic cutpoints; not captured texels/normal/role geometry.",
            sourcePacketName=original["name"], cp=copy.deepcopy(original["cp"]), scene=copy.deepcopy(original["scene"]),
            cameraBackward=original["cameraBackward"], sourceAlphaFlag=original["sourceAlphaFlag"],
            sourceShadowBrightness=original["sourceShadowBrightness"], sourceShadowSaturation=original["sourceShadowSaturation"],
            materialNormal=normals[index], paletteRadial=radials[index], rawInterpolatedVSNormal=raw,
            normalizedBiasNormal=normalized(raw), view=normalized((.2, -.1, .97)),
            prelight=prelights[index], decodedRD=rd[index], opaqueRoleG=f32(.37), opaqueSceneR=1.)
    fixtures = []
    for normal_index in range(3):
        for role in (0, .37, 1):
            item = make(f"captured-packet-normal{normal_index}-opaqueG{role}", normal_index)
            item["opaqueRoleG"] = f32(role)
            fixtures.append(execute(slices, item))
    controls = [
        ("opaqueG-strength035", {"strength": .35}),
        ("opaqueG-no-clamp", {"strength": .35, "role": 1.3}),
        ("sceneR-zero", {"sceneR": 0., "strength": .35}),
        ("sceneR-fraction-override", {"sceneR": .27, "strength": .35, "sceneOverride": .5}),
        ("sceneR-override-one", {"sceneR": .27, "strength": .35, "sceneOverride": 1.}),
        ("shadow-brightness-zero", {"brightness": 0.}),
        ("shadow-saturation-zero", {"saturation": 0.}),
        ("shadow-nondefault", {"brightness": 1.3, "saturation": .4}),
        ("alpha-flag-one", {"alpha": 1.}),
        ("alpha-flag-fraction", {"alpha": .35}),
        ("environment-zero", {"environment": 0.}),
        ("environment-bright", {"environment": 4.}),
        ("camera-positive-view", {"camera": (0., 0., 1., 0.)}),
        ("camera-negative-view", {"camera": (0., 0., -1., 0.)}),
        ("wrap-grade", {"wrap": .3, "grade": .29}),
        ("nonunit-material-normal-no-extra-normalize", {"normal": (.4, 1.3, -.6)}),
        ("palette-only-change", {"radial": (.97, 2**-14, -.24)}),
        ("rawVS-only-change", {"rawVS": (-1.2, 2.7, -.11)}),
        ("prelight-black", {"prelight": (0., 0., 0., .4)}),
        ("prelight-HDR-alpha-fraction", {"prelight": (.93, 1.71, .82, .37), "alpha": .35}),
    ]
    for name, change in controls:
        item = make("control-"+name)
        item["inputScope"] = "Counterfactual source-operand ownership control, not a captured frame or normalized-normal producer claim."
        if "strength" in change: item["scene"]["directionalShadowStrength"] = f32(change["strength"])
        if "sceneR" in change: item["opaqueSceneR"] = f32(change["sceneR"])
        if "role" in change: item["opaqueRoleG"] = f32(change["role"])
        if "sceneOverride" in change: item["cp"][1][2] = f32(change["sceneOverride"])
        if "brightness" in change: item["sourceShadowBrightness"] = f32(change["brightness"])
        if "saturation" in change: item["sourceShadowSaturation"] = f32(change["saturation"])
        if "alpha" in change: item["sourceAlphaFlag"] = f32(change["alpha"])
        if "environment" in change: item["scene"]["environmentGlobalParams0"][0] = f32(change["environment"])
        if "camera" in change: item["cameraBackward"] = vec(change["camera"])
        if "wrap" in change: item["cp"][12][0] = f32(change["wrap"])
        if "grade" in change: item["cp"][11][3] = f32(change["grade"])
        if "normal" in change: item["materialNormal"] = vec(change["normal"])
        if "prelight" in change: item["prelight"] = vec(change["prelight"])
        if "radial" in change: item["paletteRadial"] = normalized(change["radial"])
        if "rawVS" in change:
            item["rawInterpolatedVSNormal"] = vec(change["rawVS"])
            item["normalizedBiasNormal"] = normalized(change["rawVS"])
        fixtures.append(execute(slices, item))
    baseline = execute(slices, make("ownership-baseline"))
    changed_radial = one((value for value in fixtures if value["name"] == "control-palette-only-change"), "Missing radial control")
    changed_vs = one((value for value in fixtures if value["name"] == "control-rawVS-only-change"), "Missing VS control")
    need(baseline["expected"] == changed_radial["expected"] == changed_vs["expected"], "Main must not consume palette-radial or raw-VS normal")
    wrong_radial = make("wrong-radial-as-material")
    wrong_radial["materialNormal"] = wrong_radial["paletteRadial"]
    wrong_radial = execute(slices, wrong_radial)
    need(abs(wrong_radial["expected"]["rampU"]-baseline["expected"]["rampU"]) > .01, "Radial substitution negative control is not discriminating")
    strength_control = one((value for value in fixtures if value["name"] == "control-opaqueG-strength035"), "Missing strength control")
    wrong_g = f32(1+strength_control["scene"]["directionalShadowStrength"]*(strength_control["opaqueRoleG"]-1))
    need(wrong_g != strength_control["expected"]["roleG"], "Role-strength negative control is not discriminating")
    # Unrelated465..504 work must not overwrite retained Main composition lanes.
    retained = {"r12": "xyz", "r2": "w", "r1": "y", "r3": "w"}
    for line in source[464:504]:
        match = re.match(r"\S+ (r\d+)\.([xyzw]+),", line.strip())
        need(not match or match[1] not in retained or not set(match[2]) & set(retained[match[1]]),
             "Skipped AutoRim/cluster work overwrites Main composition state")
    compiled_source = flatten(CANDIDATE) + """
cbuffer Inputs : register(b0) { EndfieldCharacterParams ProbeCP; EndfieldIlluminationScene ProbeScene;
float4 ProbeNormal,ProbeCamera,ProbePrelight,ProbeRD,ProbeShadowAndVisibility; }
float4 PSMain(float4 position:SV_Position):SV_Target
{
 EndfieldOutlineArdeliaFrameCandidate frame=(EndfieldOutlineArdeliaFrameCandidate)0;
 frame.sourceMaterialNormalWS=ProbeNormal.xyz;frame.cameraBackwardWS=ProbeCamera.xyz;
 frame.hasSourceCarrier=true;frame.hasSourceMaterialNormal=true;frame.hasSourceView=true;
 EndfieldOutlineArdeliaVisibilityCandidate visibility;
 visibility.opaqueScreenRoleG=ProbeShadowAndVisibility.z;visibility.opaqueScreenSceneR=ProbeShadowAndVisibility.w;
 visibility.hasSourceOpaqueRoleG=true;visibility.hasSourceSceneR=true;
 EndfieldOutlineArdeliaMainCandidate result;
 bool ready=EndfieldOutlineArdeliaEvaluateMainCandidate(frame,ProbeCP,ProbeScene,visibility,
   ProbePrelight,ProbeRD,ProbeShadowAndVisibility.x,ProbeShadowAndVisibility.y,0,result);
 return float4(result.composedMain,ready?1.:0.);
}
"""
    compiled = compile_shader(compiled_source, label="ArdeliaOutlineMainCandidate.hlsl")
    binary = OUTPUT.with_suffix(".candidate.dxbc")
    binary.parent.mkdir(parents=True, exist_ok=True)
    binary.write_bytes(compiled)
    return dict(schema="endfield-ardelia-outline-main-original-v1", passed=True,
        scope="Exact original opaque Hair01 Outline94 native526/ref455 CustomTint/CP8rgb0 Main arithmetic from HEX. Captured CB packet with independently injected material normal, opaque RG, RD and prelight; no normal/RG/texel/geometry producer or final-frame claim.",
        producer=proof(Path(__file__)), sourceBranch=proof(BRANCH), pixelProgram=identity, originalSlices=slices,
        opaqueRGLoad=slice_evidence(source,359,359), rawVSNormalize=slice_evidence(source,90,92),
        capturedPacket=original, fixtureCount=len(fixtures), fixtures=fixtures,
        candidate=proof(CANDIDATE), productionLowKernel=proof(REPO/"ZMD_URP/Runtime/Shaders/EndfieldOutlineLighting.hlsl"),
        offlineCompile=dict(passed=True, compiler="D3DCompile/d3dcompiler_47.dll", profile="ps_5_0", output=proof(binary), GPUExecuted=False),
        counterexamples=[dict(substitution="paletteRadial replaces materialNormal", source=baseline["expected"], wrong=wrong_radial["expected"]),
                         dict(substitution="Ake Role4 strength applied again to opaque G", source=strength_control["expected"]["roleG"], wrong=wrong_g)],
        normalRoles=dict(materialNormal="Source r10: RD/NoL, CP6/7 probe, material view gate; already decoded/normalized once upstream.",
                         paletteRadial="Source r5: later eligibility. Changing it alone does not affect these Main outputs.",
                         rawVSnormal="Source v3 normalized into r6 for inline Spot bias. Changing it alone does not affect these Main outputs."),
        deploymentAllowlist=dict(characterId="chr_0025_ardelia",renderer="Mesh_all/lod0/S_actor_ardelia_hair_01_lod0",materialSlot=0,
            material="M_actor_ardelia_hair_01",materialGUID="890313970b6012f4a8d4f17efdf9c121",scope="Only exact selected Hair01 opaque variant, not all opaque families/materials."),
        minimalAPI="Main(frame.sourceMaterialNormalWS,frame.cameraBackwardWS,CP,scene,verified opaque carrier-pixel G/R,prelight,RD,source shadow brightness/saturation,alphaFlag). Keep radial and normalized raw VS bias normal as separate fields for the later dispatcher. Do not call Ake EvaluateMain by filling radial with material normal: its G strength and unconditional LUT still differ.",
        boundaries=dict(originalTextureSamplingVerified=False,geometryProduced=False,normalProduced=False,opaqueRGProduced=False,
                        AutoIVReady=False,AutoRimReady=False,punctualValidated=False,globalFogReady=False,GPUExecuted=False,wholeOutlineReady=False),
        readinessNegativeControls=["Missing source carrier/material-normal/view rejects Main.","Missing opaque G or scene R rejects Main; no white visibility fallback.","CP1.y<.5 and CP8.rgb!=0 require independently supported routes."],
        limitations=["Original instruction interpreter uses f32 writes, not same-device GPU dot/MAD bit-exact replay.",
                     "The candidate compiles offline only; actual Runtime module/caller GPU acceptance remains separate.",
                     "Current R1 is source-Resolve-proven, but no captured role G pixels exist; G is not inferred as white.",
                     "Main excludes independent rim, local lights/Spot, color adjustment, exposure/fog and motion MRT."])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2, allow_nan=False)+"\n", encoding="utf-8")
    print(json.dumps(dict(passed=True, fixtures=result["fixtureCount"], offlineCompile=True, output=str(args.output))))


if __name__ == "__main__":
    main()

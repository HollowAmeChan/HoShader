#!/usr/bin/env python3
"""Audit Hair01/Fur02 prelight -> rim-tint transport without Unity or GPU.

Reads original hash-locked DXBC, frozen reports and physical CB windows. Writes
one new report; never changes Runtime, Assets, docs or prior research fixtures.
"""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import re
import struct

from ardelia_captured_lighting_audit import need, one, proof
from ardelia_outline_normal_producer_audit import constant_window, shader
from fur_instruction_oracle import bits, f32, from_bits
from outline_material_inputs_audit import CAPTURES, INDEX, PROJECT, read
from outline_prelight_oracle import OriginalSlice, slice_evidence

ROOT = Path(__file__).resolve().parents[2]
OUT = PROJECT / "TestResults/ArdeliaFurSource"
OUTPUT = OUT / "forward-rim-tint-transport-source-audit.json"
HAIR = ("3d2d6ee19fc7732f", "b84f4d70ba795ada599a0f78ca4f60c6d1efa39f2974e293d2d694e7222e5cee")
FUR = ("6c2a09200fc882b9", "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9")


def row(raw, index):
    return list(struct.unpack_from("<4f", raw, index * 16))


def words(raw, index):
    return list(struct.unpack_from("<4I", raw, index * 16))


def writes(assembly, register, first, last, lanes="xyz"):
    result = []
    for index in range(first - 1, last):
        match = re.match(r"\S+ " + register + r"\.([xyzw]+),", assembly[index].strip())
        if match and any(c in lanes for c in match[1]):
            result.append(dict(line=index + 1, instruction=assembly[index].strip()))
    return result


def evidence(assembly, ranges):
    return {name: slice_evidence(assembly, first - 1, last - 1)
            for name, first, last in ranges}


def run():
    identities = read(INDEX)
    hair_identity, hair = shader(identities, *HAIR)
    fur_identity, fur = shader(identities, *FUR)
    frozen_hair = read(OUT / "forward-hair01-rim-depth-source-audit.json")
    frozen_fur = read(OUT / "fur-variant-source-audit.json")
    tint_path = OUT / "forward-hair01-rim-original-fixtures.json"
    tint = read(tint_path)
    need(frozen_hair["passed"] and frozen_fur["passed"] and len(tint["tintResearch"]) == 18,
         "Frozen source qualifications / existing tint research missing")
    need([x["line"] for x in writes(hair, "r9", 123, 1524)] == [124, 1045, 1133, 1524],
         "Hair prelight RGB lifetime changed")
    need([x["line"] for x in writes(fur, "r5", 114, 1459)] == [115, 136, 138, 139, 140, 443, 504, 1459],
         "Fur prelight RGB lifetime changed")
    need(not writes(fur, "r6", 754, 1458, "w"), "Fur source energy overwritten before tint offset")
    need(hair[1523].strip().startswith("mad r9.xyz, r9.xyzx, l(0x3f75c28f")
         and fur[752].strip() == "mad r6.w, -r7.y, l(0x3f75c28f), l(0x3f75c28f)"
         and fur[1458].strip().startswith("mad r5.xyz, r5.xyzx, r6.wwww,"), "Source tint operands changed")

    cap = one(CAPTURES.glob("FrameAnalysis-2026-11-16-025956-*"), "Hair capture2 missing")
    lines = (cap / "log.txt").read_text(encoding="utf-8-sig").splitlines()
    hair_data, hair_windows = {}, []
    for slot in (1, 2, 6):
        raw, window = constant_window(cap, lines, 85, slot, HAIR[0])
        hair_data[slot] = raw
        hair_windows.append(window)
    need(row(hair_data[1], 120)[0] == 0.0 and words(hair_data[2], 13) == [0] * 4
         and row(hair_data[6], 5)[0] == 0.0, "Hair dry-instance qualification changed")
    hair_alpha_flag = row(hair_data[6], 1)[2]
    need(hair_alpha_flag == 0.0, "Captured opaque Hair alpha factor changed")

    fur_packets = []
    for capture in frozen_fur["captures"]:
        path = Path(capture["capture"]) / "deduped" / capture["physicalPool"]
        full = path.read_bytes()
        start, length = capture["byteOffset"], capture["byteLength"]
        raw = full[start:start + length]
        import hashlib
        need(hashlib.sha256(raw).hexdigest() == capture["windowSHA256"], "Fur CB6 packet changed")
        need(capture["instanceData"]["selectedMaskPackedUInt"] == 0
             and capture["instanceData"]["globalRow120Float4"][0] == 0.0
             and row(raw, 5)[0] == 0.0, "Fur dry-instance qualification changed")
        fur_packets.append(dict(capture=capture["capture"], cb6WindowSHA256=capture["windowSHA256"],
            sourceMetallic=row(raw, 0)[2], sourceAlphaPremultiplyFlag=row(raw, 1)[2],
            baseColor=row(raw, 6), dyeIntensity=row(raw, 14)[0],
            optionalVfxTotalAlphaFlag=row(raw, 24)[2],
            instanceTerrainSnowMask=0, globalTerrainSnowOverride=0.0))

    # New energy-only controls. Reuse the completed 18 Hair tint fixtures;
    # do not regenerate, extend or relabel them as a new integration result.
    metals = [0x00000000, 0x3ddce3f7, 0x3ed57c27, 0x3b265789,
              0x3e7afdd2, 0x3f000000, 0x3f800000, 0xbe800000, 0x3fa00000]
    energy_rows = []
    k = from_bits(0x3f75c28f)
    source_energy = slice_evidence(fur, 752, 752)
    for word in metals:
        metallic = from_bits(word)
        original = OriginalSlice({"r7": [0.0, metallic, 0.0, 0.0]}).run(
            source_energy["instructions"]).registers["r6"][3]
        factored = f32(k * f32(1.0 - metallic))
        clamped = f32(k * f32(1.0 - min(1.0, max(0.0, metallic))))
        energy_rows.append(dict(metallic=metallic, metallicBits=f"0x{word:08x}",
            originalMAD=original, factoredTwoStep=factored,
            clampedThenFactored=clamped,
            sourceBits=f"0x{bits(original):08x}", factoredBits=f"0x{bits(factored):08x}",
            differsFromFactored=bits(original) != bits(factored)))
    need(sum(x["differsFromFactored"] for x in energy_rows) >= 4, "Energy controls lost rounding counterexamples")

    files = ["EndfieldInput.hlsl", "EndfieldLighting.hlsl", "EndfieldIlluminationBinding.hlsl",
             "EndfieldPunctualBinding.hlsl", "EndfieldPunctual.hlsl", "EndfieldSecondarySpecular.hlsl",
             "EndfieldHair.hlsl", "EndfieldFur.hlsl", "EndfieldFurDye.hlsl"]
    runtime = []
    for name in files:
        path = ROOT / "ZMD_URP/Runtime/Shaders" / name
        text = path.read_text(encoding="utf-8-sig")
        markers = [(i + 1, line) for i, line in enumerate(text.splitlines()) if any(m in line for m in
            ("s.albedo = base.rgb", "baseSample =", "base =", "s.diffuseTint =", "float energy =",
             "material.diffuseColor = s.albedo", "punctual.nativeDiffuseColor=", "punctual.alphaPremultiply=",
             "nativeDiffuseColor - 0.5", "nativeDiffuseColor - 0.25", "_NativeHairRimSource",
             "_NativeRimTintSource", "s.metallic =", "s.alpha =", "EndfieldFurColor(base"))]
        runtime.append(dict(file=proof(path), markers=[dict(line=n, text=s) for n, s in markers]))

    return dict(schema="endfield-forward-rim-tint-transport-source-v1", passed=True,
        scope="Original Hair01 PS3d2d6ee19fc7732f native220/ref46 and Ardelia Fur02 PS6c2a09200fc882b9 native769/ref198 prelight, energy, tint and separate opacity lifetimes. Offline source/physical-CB evidence only. No Unity, GPU, Runtime/Assets/docs edit, old-report rewrite, new sampler or full-frame claim.",
        extractor=proof(Path(__file__)), sourcePrograms=dict(hair=hair_identity, fur=fur_identity),
        frozenInputs=[proof(OUT / "forward-hair01-rim-depth-source-audit.json"),
                      proof(OUT / "fur-variant-source-audit.json"), proof(tint_path)],
        existingTintResearch=dict(count=18, firstMADDifferentRows=sum(any(x["firstDifferentBits"]) for x in tint["tintResearch"]),
            secondMADDifferentRows=sum(any(x["finalDifferentBits"]) for x in tint["tintResearch"]),
            newlyExecuted=False, unchanged=True),
        hair=dict(exactKeywords=frozen_hair["exactKeywords"], physicalConstantWindows=hair_windows,
            capturedDry=True, capturedAlphaPremultiplyFlag=hair_alpha_flag,
            prelightDefinition="r9.xyz after Base SampleBias t16*s2 (122) and BaseColor cb6[6] multiply (124), then any active terrain/weather darkening (1044-1045) and snow .88 blend (1132-1133). All before energy, main/ramp/line, radiance, AlphaPremultiply, exposure/fog. Captured row13 mask0, global override0 and cb6[5].x0 leave both weather gates false: captured r9.xyz equals decodedBaseRGB*BaseColorRGB. No Fur Dye or VFX keyword exists in this selected program.",
            rgbWrites=writes(hair, "r9", 123, 1524),
            instructions=evidence(hair, [("base", 122, 124), ("weatherMask", 209, 220),
                ("weatherGate", 458, 462), ("weatherColor", 1042, 1045),
                ("snowGate", 1058, 1060), ("snowColorAndMainEnergy", 1130, 1139),
                ("alphaFactor", 1383, 1384), ("autoTint", 1467, 1468),
                ("nprFirstTint", 1524, 1524), ("nprSecondTint", 1952, 1952),
                ("nprAlphaComposition", 1997, 2004), ("finalAlpha", 2043, 2045)])),
        fur=dict(exactKeywords=frozen_fur["materialKeywords"], capturedPackets=fur_packets,
            prelightDefinition="r5.xyz after scrolling Base SampleBias t19 (112-113), BaseColor (115), layer FurColor factor (116-120), exact Dye MAD chain t15 RGB (131-140), then active weather darkening (443) / snow .88 blend (502-504). Dry captured masks0 disable both latter branches. VFX sample/coverage/Fresnel and additive1425-1440 do not write r5.xyz. They change independent coverage and already-shaded RGB. Alpha and Fur noise coverage remain separate r9.x. Thus NPR3 tint input includes Dye but excludes VFX additive and opacity premultiply.",
            rgbWrites=writes(fur, "r5", 114, 1459), energyLiveThroughTint=True,
            instructions=evidence(fur, [("baseLayerDye", 112, 140), ("weatherMask", 159, 169),
                ("weatherGate", 408, 412), ("weatherColor", 439, 445),
                ("snowGate", 447, 449), ("snowColorAndMetal", 502, 521),
                ("optionalVfxAlpha", 696, 698), ("coverageAndClip", 727, 732),
                ("energyMAD", 753, 758), ("alphaFactor", 1276, 1277),
                ("autoTint", 1373, 1374), ("vfxAdditive", 1425, 1440),
                ("nprFirstTint", 1459, 1459), ("nprSecondTint", 1887, 1887),
                ("nprAlphaComposition", 1949, 1956), ("finalAlpha", 1996, 1997)])),
        cutpointComparison=dict(semanticMatch="For selected dry Hair01 and dry Ardelia Fur02, current s.albedo*s.diffuseTint represents the energy-before, opacity-before prelight cutpoint; diffuseTint remains1 in both families. Fur already passes through EndfieldFurColor/Dye before s.albedo. EndfieldNativeHairSetup does not alter albedo. Eye-only diffuseTint and unrelated silk/skin inputs cannot qualify those families.",
            precisionBoundary="The current Surface albedo, baseSample/base and BaseColor are declared half. This is a source-type observation, not proof of physical FP16 truncation in this D3D11 variant. Prior actual Forward Dye31 controls reportedly ruled out fixed FP16 quantization; rerun float-target measurements at this new cutpoint. A float context copied after an actual reduced-precision write cannot recover source bits. Do not reconstruct prelight by nativeDiffuseColor/energy; energy can be zero and division cannot undo rounding.",
            weatherBoundary="Semantic match is qualified only to the recorded dry masks. Current generic albedo path does not port these programs' weather RGB changes. A future nonzero mask must update prelight at the same last weather/snow cutpoint and must preserve source-adjusted metallic for Fur.",
            alphaBoundary="First/second tint MADs consume unpremultiplied prelight and energy. Hair uses r3.w=mad(BaseAlpha,AlphaFlag,1-AlphaFlag), Fur r18.w=mad(FurCoverageAlpha,AlphaFlag,1-AlphaFlag); these multiply the final punctual diffuse/rim contribution through the accumulation MAD. AutoRim has no alpha premultiply here. Fur VFX optional-total-alpha flag may affect FurCoverageAlpha but never enters prelightRGB. Keep alpha exactly once at existing final accumulation.",
            legacyRounding="nativeDiffuseColor = prelight*energy followed by nativeDiffuseColor-midpoint creates a rounded product/subtract boundary. Source is MAD(prelight,energy,-midpoint), then MAD(strength,firstOffset,midpoint). Main/ramp diffuse must still retain its own independently rounded energy-scaled product."),
        energy=dict(source="Hair fixed asfloat(0x3f75c28f). Fur753 mad(-postSnowMetallic,asfloat(0x3f75c28f),asfloat(0x3f75c28f)); dry520 uses raw cb6[0].z, not a packed-map or saturate product.",
            range="For finite normalized metal in[0,1], energy lies[0,k]. Source has no clamp: metal<0 can yield energy>k and metal>1 can yield negative energy. Current generic saturate material setup has a narrower domain. Do not add a clamp inside the source Energy function.",
            captured="All recorded Fur02 sourceMetallic values are0, so source energy is fixed k in these captures. New nonzero-metal controls establish the arithmetic boundary, not a captured large RGB delta.",
            arithmeticBoundary="These CPU original-HEX controls round each instruction to f32. Their MAD model forms a binary64 product+sum then rounds once; they are not proof that a later GPU compiler emits a fused operation.",
            controlFixtures=energy_rows), runtimeSnapshot=runtime,
        minimalTransport=dict(fields=["float3 rimSourcePrelightRGB", "float rimSourceDiffuseEnergy", "uint rimTintSourceVariant (0 legacy,1 Hair01,2 Ardelia Fur02)"],
            placement="Freeze prelight before material.diffuseColor construction, after Base/FurColor/Dye and any source weather/snow edits. Freeze Fur source energy with its original raw post-snow metallic MAD. Keep those fields independent of sourceMainDiffuseColor/nativeDiffuseColor and alphaPremultiply. Either compute Auto/NPR firstOffsets once here or compute them from these original operands inside a pure tint module.",
            api="Energy(metallic); Offset(prelight,energy,midpoint)=mad(prelight,energy,-midpoint); Apply(offset,strength,midpoint)=mad(strength,offset,midpoint). Auto midpoint.25; NPR3 midpoint.5. Preserve source operand order and prevent a compiler rewrite through a stored prelight*energy product.",
            scopeGate="A hidden _NativeRimTintSource may opt in only importer-qualified source Hair01 PS3d2d6ee19fc7732f and Ardelia Fur02 PS6c2a09200fc882b9 with the recorded keyword/program identity. Default0 for Hair02/HairT/other Fur/Body/Face/Eye/Outline and every unqualified material. Current _NativeHairRimSource controls Hair01 depth/radial only; do not broaden that switch to Fur or infer tint qualification merely from _CHARACTER_FUR or _MaterialType1. Use a distinct source-variant discriminator for tint. Resource validity for Hair depth does not validate prelight/energy.",
            fallback="Legacy branch continues taking nativeDiffuseColor for every default0 source variant. Qualified NPR3 and AutoRim use source offsets; other NPR light types retain their existing sourceMainDiffuseColor/nativeDiffuseColor paths."),
        actualForwardValidation=[
            "Use the real Forward pass and material importer path for qualified Hair01/Fur02; write selected cutpoints to separate physical ARGBFloat targets. Inject values through actual Base/Fur Dye/material paths and compare transported prelightRGB, energy, firstOffset, secondTint and final contribution to independently interpreted original HEX. Do not use a helper-only compute result as proof of caller transport.",
            "Reuse existing18 tintResearch fixtures and new nonzero-metal energy controls, add black/HDR/zero-energy and real Dye on/off controls, and vary alpha/coverage independently. Prove changing opacity never changes prelight/offset; final NPR3 contribution changes once. Add a clearly labeled nonzeroCP8 diagnostic because captured Hair CP8.rgb0 otherwise hides AutoRim tint.",
            "Assert scope with default0 negative controls: Body/Face/HairT/Hair02/unqualified Fur/Outline remain on their previous path. Check qualified source variant1/2 under the exact keywords, no source-depth validity dependency for Fur tint, and missing source qualification rejects that branch.",
            "Capture compiled D3D11 Forward disassembly to verify first MAD operands are transported prelight and energy, not an already-rounded nativeDiffuse product, and verify original energy MAD. Compare at cutpoints before final half-color/exposure/fog/blending. Report actual compiler/graphics API; no mobile precision or whole-frame claim follows.",
        ], readiness=dict(sourceLifetimesClosed=True, existing18TintResearchPreserved=True,
            newEnergyCPUControlsExecuted=True, newActualForwardExecuted=False,
            productionModifiedByThisScript=False, fullFrameParity=False))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
    print(json.dumps(dict(passed=result["passed"], report=str(args.output),
        energyControls=len(result["energy"]["controlFixtures"]),
        energyRoundingCounterexamples=sum(x["differsFromFactored"] for x in result["energy"]["controlFixtures"]))))

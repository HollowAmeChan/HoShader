#!/usr/bin/env python3
"""Original Fur normal-derived occlusion cut points; CPU-only, no GPU replay.

Runs actual hash-locked DXBC arithmetic on injected decoded t20 samples.
BC7 mip0 range is corroboration only, not D3D sampler/raster validation.
"""
from __future__ import annotations

import argparse
import itertools
import json
import math
from pathlib import Path
import re
import struct

import numpy as np
from PIL import Image

from fur_instruction_oracle import SOURCE_ROOT, SliceMachine, disassemble, f32, sha, bits, from_bits
from prepare_fur_noise_native_slice import compile_shader

REPO = Path(__file__).resolve().parents[2]
PROJECT = REPO / "Tests~/ZMD_viewer/UnityProject"
RESULTS = PROJECT / "TestResults/ArdeliaFurSource"
PS_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
PS = SOURCE_ROOT / (PS_SHA.upper() + ".dxbc")
VARIANTS = RESULTS / "fur-variant-source-audit.json"
LINKS = Path("D:/ZMD_unpack/work/secondary_specular_validation/character-program-links.json")
PAYLOAD_ROOT = Path("D:/ZMD_unpack/work/ardelia_20261122/original-textures")
CANDIDATE = Path(__file__).with_name("EndfieldFurNormalOcclusionCandidate.hlsl")
OUTPUT = RESULTS / "fur-normal-occlusion-source-audit.json"
SOURCE_Z_FLOOR_BITS = 0x24e69595
SOURCE_Z_FLOOR = from_bits(SOURCE_Z_FLOOR_BITS)


def need(value, message):
    if not value:
        raise ValueError(message)


def evidence(path):
    return {"path": str(path), "sha256": sha(path.read_bytes()), "bytes": path.stat().st_size}


def slice_lines(decimal, hexa, first, last):
    instructions = [line.strip() for line in hexa[first-1:last]]
    return {"firstDisassemblyLine": first, "lastDisassemblyLine": last,
            "instructionCount": len(instructions), "instructions": instructions,
            "instructionSHA256": sha("\n".join(instructions).encode()),
            "decimalInstructions": [line.strip() for line in decimal[first-1:last]]}


def window(capture, event, slot, log):
    match = re.search(r"^" + event + rf" PSSetConstantBuffers1\(StartSlot:{slot}[^\n]*\n[^\n]*first_constant=(\d+) num_constants=(\d+)", log, re.M)
    pool = re.search(r"^" + event + rf" 3DMigoto Dumping Buffer [^\n]*-ps-cb{slot}=[^\n]*\.buf -> [^\n]*deduped\\([^\s]+\.buf)", log, re.M)
    need(match and pool, f"Missing physical PS CB{slot} capture window")
    offset, length = int(match[1])*16, int(match[2])*16
    path = capture / "deduped" / pool[1]
    with path.open("rb") as stream:
        stream.seek(offset)
        raw = stream.read(length)
    need(len(raw) == length, "Truncated original constant-buffer window")
    return raw, {"path": str(path), "offsetBytes": offset, "lengthBytes": length, "windowSHA256": sha(raw)}


def oracle(sample, bump_scale, fur_ao, layer, weather, slices):
    registers = {"v1": [0.23, 0.61, layer, 0], "cb1[26]": [-1, 0, 0, 0],
                 "cb6[0]": [0, 0, 0, bump_scale], "cb6[12]": [0, fur_ao, 0, 0]}
    machine = SliceMachine(registers, {"t20": sample}).run(slices["normalFetchDecodeScale"]["instructions"])
    pre_scale_z = machine.registers["r3"][3]
    scaled_xy = machine.registers["r4"][2:4]
    machine.registers["r4"][3] = f32(weather)
    machine.run(slices["normalAOAndWeatherLift"]["instructions"])
    return pre_scale_z, scaled_xy, machine.registers["r3"][3]


def candidate(z, fur_ao, layer, weather=0):
    z, fur_ao, layer, weather = map(f32, (z, fur_ao, layer, weather))
    q = f32(min(f32(z + z), 1))
    q = f32(q*q)
    root = f32(q*fur_ao)
    slope = f32(-q*fur_ao + 1)
    ao = f32(layer*slope + root)
    return f32(weather*f32(max(ao, f32(.88))-ao) + ao)


def candidate_normal_z(sample):
    red, green, _, alpha = map(f32, sample)
    red_alpha = f32(red*alpha)
    x, y = f32(red_alpha*2-1), f32(green*2-1)
    length_squared = f32(x*x+y*y)
    z = f32(math.sqrt(f32(1-min(length_squared, 1))))
    return max(z, SOURCE_Z_FLOOR)


def captured_weather(variant):
    rows = []
    for row in variant["captures"]:
        capture = Path(row["capture"])
        log = (capture / "log.txt").read_text(encoding="utf-8", errors="replace")
        event = re.search(r"^(\d+) PSSetShader\([^\n]+hash=6c2a09200fc882b9", log, re.M)[1]
        material, cb6 = window(capture, event, 6, log)
        globals_, cb1 = window(capture, event, 1, log)
        instance, cb2 = window(capture, event, 2, log)
        need(cb6["windowSHA256"] == row["windowSHA256"]
             and cb1["windowSHA256"] == row["instanceData"]["globalWindowSHA256"]
             and cb2["windowSHA256"] == row["instanceData"]["instanceWindowSHA256"], "Previous physical evidence changed")
        global120 = list(struct.unpack_from("<4f", globals_, 120*16))
        instance13 = list(struct.unpack_from("<4I", instance, 13*16))
        need(global120[0] == 0 and instance13 == [0, 0, 0, 0], "Captured weather mask is no longer dormant")
        material5 = list(struct.unpack_from("<4f", material, 5*16))
        material12 = list(struct.unpack_from("<4f", material, 12*16))
        need(material5 == [0, 0, 0, 0] and material12[1] == 1, "Captured FurAO/weather constants differ")
        rows.append({"capture": str(capture), "sourceEvent": int(event), "physicalMaterialCB": cb6,
                     "physicalGlobalsCB": cb1, "physicalInstanceCB": cb2, "globalRow120": global120,
                     "instanceRow13UInt4": instance13, "materialRow5": material5, "materialRow12": material12,
                     "sourceFurAO": material12[1], "sourceWeatherAOBlend": 0.0,
                     "proof": "Global override0 selects instance0 row13.x=0. Decoded weather RGB0 makes r4.w0 at line646 regardless of height. cb6[5].x=0 is only a captured raw constant, without inventing a property name."})
    need(len(rows) == 3, "Require all three original captured Fur draws")
    return rows


def texture_range():
    manifest_path = PAYLOAD_ROOT / "unity_texture_payloads.json"
    manifest = json.loads(manifest_path.read_text(encoding="utf-8-sig"))
    texture = next(value for value in manifest["textures"] if value["name"] == "T_actor_ardelia_fur_04_D")
    payload_path = PAYLOAD_ROOT / texture["relativePath"]
    raw = payload_path.read_bytes()
    need(sha(raw).lower() == texture["sha256"].lower() and texture["format"] == "BC7" and texture["sRGB"], "Source normal texture identity changed")
    packed = np.asarray(Image.frombytes("RGBA", (texture["width"], texture["height"]), raw, "bcn", (7, "BC7"))).astype(np.float64)/255
    rgb = packed[:, :, :3]
    rgb = np.where(rgb <= .04045, rgb/12.92, ((rgb+.055)/1.055)**2.4)
    x, y = 2*rgb[:, :, 0]*packed[:, :, 3]-1, 2*rgb[:, :, 1]-1
    z = np.maximum(np.sqrt(1-np.minimum(x*x+y*y, 1)), SOURCE_Z_FLOOR)
    q = np.minimum(2*z, 1)**2
    return {"manifest": evidence(manifest_path), "payload": evidence(payload_path), "texture": texture["name"],
            "format": "BC7_UNORM_SRGB", "width": texture["width"], "height": texture["height"], "mip": 0,
            "texels": int(q.size), "normalDerivedAO_belowOne": int(np.count_nonzero(q < 1)),
            "minimumNormalTerm": float(q.min()), "meanNormalTerm": float(q.mean()),
            "normalZRange": [float(z.min()), float(z.max())],
            "scope": "Pillow CPU BC7 mip0 followed by ideal sRGB transfer; disproves an all-flat texture assumption only. Not D3D decode/filter/mip, actual UV coverage or captured raster parity."}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    decimal, hexa = disassemble(PS, PS_SHA), disassemble(PS, PS_SHA, 0x80)
    need(len(decimal) == len(hexa), "Original disassembler line alignment differs")
    variant = json.loads(VARIANTS.read_text(encoding="utf-8-sig"))
    need(variant["sourcePS"] == PS_SHA and variant["nativeEntry"] == 769 and variant["reflectionEntry"] == 198, "Wrong selected Fur source")
    links = json.loads(LINKS.read_text(encoding="utf-8-sig"))
    link = next(value for value in links["links"] if value["nativeEntry"] == 769 and value["shader"] == "HGRP/CharacterNPR")
    need(link["parameterEntry"] == 198 and any(value["stage"] == "pixel" and value["sha256"].lower() == PS_SHA for value in link["dxbc"]), "Native/reflection source link changed")
    reflection = next(value for value in links["reflections"] if value["shader"] == link["shader"] and value["entry"] == 198)
    parameters = next(value["parameters"] for value in reflection["constantBuffers"] if value["name"] == "UnityPerMaterial")
    need(next(value["byteOffset"] for value in parameters if value["name"] == "_FurAO") == 196, "Original FurAO material offset changed")
    slices = {name: slice_lines(decimal, hexa, first, last) for name, first, last in [
        ("normalFetchDecodeScale", 122, 130), ("normalTBNAndFacing", 145, 157),
        ("instanceWeatherSelection", 159, 177), ("weatherAOBlend", 637, 648),
        ("normalAOAndWeatherLift", 761, 769), ("mainGates", 1201, 1204),
        ("mainRadianceGates", 1205, 1227), ("mainDiffuseGates", 1231, 1251),
        ("mainSpecularGate", 1252, 1255), ("mainSpecularRadiance", 1290, 1295),
        ("defaultRimAOGate", 1368, 1372), ("environmentAOGate", 1445, 1454)]}
    need(slices["normalFetchDecodeScale"]["decimalInstructions"][0].startswith("sample_b_")
         and "t20.xywz" in slices["normalFetchDecodeScale"]["decimalInstructions"][0]
         and slices["normalFetchDecodeScale"]["instructions"][-2] == "max r3.w, r3.w, l(0x24e69595)"
         and slices["normalAOAndWeatherLift"]["decimalInstructions"][0] == "add r3.w, r3.w, r3.w"
         and slices["normalAOAndWeatherLift"]["decimalInstructions"][-1] == "mad r3.w, r4.w, r11.w, r3.w", "Original AO cut points moved")
    samples = [("flat", [.5, .5, .2, 1]), ("steep", [.95, .5, .13, 1]),
               ("extreme", [1, 1, .97, 1]), ("alpha-RA", [.95, .5, .13, .5]),
               ("oblique", [.9, .75, .61, .73]), ("asymmetric", [.12, .81, .42, .9])]
    fixtures = []
    for (name, sample), scale, fur_ao, layer in itertools.product(samples, [0, .5, 2.12], [0, .35, 1, 1.3], [0, .5, 1]):
        z, scaled_xy, expected = oracle(sample, scale, fur_ao, layer, 0, slices)
        candidate_z = candidate_normal_z(sample)
        actual = candidate(candidate_z, fur_ao, layer)
        need(bits(candidate_z) == bits(z), "Candidate source-floored Z differs from original instructions")
        need(bits(actual) == bits(expected), "Candidate reduction differs from original instructions")
        fixtures.append({"category": name, "sampleRGBA": list(map(f32, sample)), "bumpScale": f32(scale),
                         "furAO": f32(fur_ao), "layer": f32(layer), "sourceWeatherAOBlend": 0.0,
                         "expectedNormalZBeforeScale": z, "expectedNormalZBits": f"0x{bits(z):08x}",
                         "candidateNormalZBeforeScale": candidate_z, "sourceScaledXY": scaled_xy,
                         "expectedAO": expected, "candidateAO": actual,
                         "expectedAOBits": f"0x{bits(expected):08x}",
                         "requiresExactFloorZBits": bits(z) == SOURCE_Z_FLOOR_BITS,
                         "requiresTinyAORelativeCheck": layer == 0 and 0 < expected < 1e-20,
                         "legacyScalarAO": f32(fur_ao+layer*(1-fur_ao))})
    weather = []
    for blend in [0, .25, 1]:
        z, _, expected = oracle([.95, .5, .13, 1], 2.12, 1, 0, blend, slices)
        need(candidate(z, 1, 0, blend) == expected, "Weather arithmetic differs")
        weather.append({"sourceWeatherAOBlend": blend, "expectedAO": expected, "scope": "Injected arithmetic control only; nonzero weather is not selected by these captures."})
    steep = next(row for row in fixtures if row["category"] == "steep" and row["bumpScale"] == f32(2.12) and row["furAO"] == 1 and row["layer"] == 0)
    wrong_scaled_z = max(math.sqrt(1-min(sum(value*value for value in steep["sourceScaledXY"]), 1)), SOURCE_Z_FLOOR)
    counterexamples = [{"substitution": "legacy scalar FurAO (current production)", "source": steep["expectedAO"], "wrong": steep["legacyScalarAO"]},
        {"substitution": "reconstruct Z after BumpScale", "source": steep["expectedAO"], "wrong": candidate(wrong_scaled_z, 1, 0)},
        {"substitution": "t14 NoiseR replaces pre-scale tangent Z", "source": steep["expectedAO"], "wrong": candidate(.13, 1, 0)},
        {"substitution": "rotated world normal Z replaces tangent Z", "source": steep["expectedAO"], "wrong": candidate(1, 1, 0)}]
    floor_fixture = next(row for row in fixtures if row["category"] == "extreme" and row["furAO"] == f32(.35) and row["layer"] == 0)
    counterexamples.append({"substitution": "decimal-disassembly0 replaces exact source floor0x24e69595",
                           "source": floor_fixture["expectedAO"], "sourceZ": floor_fixture["expectedNormalZBeforeScale"],
                           "sourceZBits": floor_fixture["expectedNormalZBits"], "sourceAOBits": floor_fixture["expectedAOBits"],
                           "wrong": candidate(0, .35, 0), "wrongZBits": "0x00000000"})
    need(all(value["source"] != value["wrong"] for value in counterexamples), "Negative controls do not distinguish the source")
    for name, sample in samples:
        for fur_ao, layer in itertools.product([0, .35, 1, 1.3], [0, .5, 1]):
            rows = [value for value in fixtures if value["category"] == name and value["furAO"] == f32(fur_ao) and value["layer"] == f32(layer)]
            need(len(rows) == 3 and len({value["expectedAO"] for value in rows}) == 1,
                 "Original AO must be invariant under the independent BumpScale")
    captures = captured_weather(variant)
    compile_input = CANDIDATE.read_text(encoding="utf-8") + """
cbuffer ProbeInputs : register(b0) { float4 ProbeSample; float4 ProbeParams; }
float4 PSMain(float4 pixel : SV_POSITION) : SV_Target
{
    float z = EndfieldFurCandidateNormalZBeforeScale(ProbeSample);
    float ao = EndfieldFurCandidateNormalOcclusion(z, ProbeParams.x, ProbeParams.y);
    return float4(z, ao, EndfieldFurCandidateWeatherOcclusion(ao, ProbeParams.z), 1);
}
"""
    compiled = compile_shader(compile_input, label="FurNormalOcclusionCandidate.hlsl")
    compiled_path = args.output.with_suffix(".candidate.dxbc")
    compiled_path.parent.mkdir(parents=True, exist_ok=True)
    compiled_path.write_bytes(compiled)
    output = {"schema": "endfield-fur-normal-occlusion-source-v1", "passed": True,
              "scope": "Selected PS769 original arithmetic and three physical input windows; candidate only. No production/GPU/sampler/full-stage/frame acceptance.",
              "sourcePS": evidence(PS), "runtimePS": "6c2a09200fc882b9", "nativeEntry": 769, "reflectionEntry": 198,
              "sourceNormalZFloorBits": f"0x{SOURCE_Z_FLOOR_BITS:08x}", "sourceNormalZFloor": SOURCE_Z_FLOOR,
              "sourceFloorCorrection": "HEX line129 max immediate0x24e69595 is1e-16, exactly the existing normal-core floor. Decimal disassembly renders it0 due formatting. Earlier pre-floor/zero-floor conclusions were incorrect; all expectations execute HEX instructions.",
              "sourceLinks": evidence(LINKS), "existingVariantAudit": evidence(VARIANTS), "candidate": evidence(CANDIDATE),
              "candidateOfflineCompile": {"passed": True, "compiler": "D3DCompile/d3dcompiler_47.dll", "profile": "ps_5_0",
                                          "sourceSHA256": sha(compile_input.encode()), "output": evidence(compiled_path), "gpuExecuted": False},
              "slices": slices, "captures": captures, "fixtures": fixtures, "fixtureCount": len(fixtures),
              "syntheticWeatherFixtures": weather, "counterexamples": counterexamples, "textureMip0Range": texture_range(),
              "sourceConsumers": [
                  "AO*RoleG and min(AO,RoleG) form fallback/direct ramp gates at1201..1205.",
                  "Those gates alter ambient/radiance, deep/lifted diffuse and shadow recovery at1206..1254.",
                  "Specular gate lerp(fallback,direct,castShadow) at1252..1255 alters source specular radiance at1290..1294.",
                  "The same AO-derived shadow factor r7.z multiplies environment cube at1451..1453.",
                  "Default Rim multiplies min(RoleG,AO,radialFactor) at1368..1372.",
                  "No direct AO variable survives r3.w overwrite1386 into punctual loop; main-color cut points can still carry its earlier result."],
              "integrationCutPoint": "Return source-floored/pre-scale tangentNormalZ beside EndfieldNormalWS from its existing single t20 fetch. Replace scalar Fur lerp at EndfieldLighting.hlsl Fur AO section before EndfieldEvaluateNativeMain. Do not add a second sampler, use t14.R, reconstruct after BumpScale or use normalized WS Z. AO remains independent of VFACE and TBN. Current packed-map sample is source-dormant (_UsePackedMap0); do not multiply unrelated packed B into this selected variant.",
              "normalReuseBoundary": "Source Fur and EndfieldNativeNormalCoreTangent share the exact Z floor0x24e69595. The tangent vector's Z can be reused before its TBN/WS normalization and without another sample. No-map Z1 preserves current scalar behavior but this mapped-PS oracle does not independently qualify the original no-map program. Floor-sensitive GPU checks require bit-exact Z and nonzero tiny layer0 AO with relative/ULP bounds; absolute tolerances alone cannot distinguish the earlier erroneous zero-floor candidate.",
              "limitations": ["CPU f32 instruction oracle is not same-device GPU MAD/rsqrt/texture proof.", "Candidate HLSL compiles offline but has not been executed.", "Texture mip0 range does not prove visible raster contribution or resident filtering.", "Nonzero weather synthetic controls do not restore weather producer.", "Main/Spec/IBL/Rim downstream full-stage comparison remains to validate after runtime integration."]}
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(output, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    print(json.dumps({"passed": True, "fixtureCount": len(fixtures), "captures": len(captures), "counterexamples": len(counterexamples), "output": str(args.output)}))


if __name__ == "__main__":
    main()

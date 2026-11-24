#!/usr/bin/env python3
"""Execute bounded original Outline PS color/alpha/BrowMask instruction slices.

Texture instructions return injected already-decoded RGBA fixtures. No GPU,
sampler implementation, geometry, normal, lighting, live final frame or Unity
work is performed. Expected fixture values come from original instructions,
not from the candidate HLSL or its independently written scalar reduction.
"""
from __future__ import annotations

import argparse
import hashlib
import itertools
import json
from pathlib import Path
import re

from ardelia_captured_lighting_audit import need, one, proof
from fur_instruction_oracle import SliceMachine, bits, f32, from_bits, sat, split_arguments
from outline_material_inputs_audit import ACTORS, INDEX, program, read


REPO = Path(__file__).resolve().parents[2]
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-prelight-original-fixtures.json"
CANDIDATE = Path(__file__).resolve().parent / "EndfieldOutlinePrelightCandidate.hlsl"


class OriginalSlice(SliceMachine):
    def run(self, instructions):
        for line in instructions:
            opcode, _, tail = line.partition(" ")
            args = split_arguments(tail)
            if opcode in ("ne", "eq"):
                a, b = [self.read(x) for x in args[1:]]
                self.write(args[0], [from_bits(0xffffffff if ((x != y) if opcode == "ne" else (x == y)) else 0)
                                     for x, y in zip(a, b)])
            elif opcode == "movc":
                condition, yes, no = [self.read(x) for x in args[1:]]
                self.write(args[0], [yes[i] if bits(condition[i]) != 0 else no[i] for i in range(4)])
            else:
                super().run([line])
        return self


def slice_evidence(lines, first, last):
    selected = [s.strip() for s in lines[first:last + 1]]
    return {"firstLine": first + 1, "lastLine": last + 1, "instructions": selected,
            "instructionSHA256": hashlib.sha256("\n".join(selected).encode()).hexdigest()}


def source_slices(actor, index):
    identity, lines = program(index, actor["ps"], actor["psSHA"])
    start = one((i for i, s in enumerate(lines) if s.startswith("ne ") and "cb6[14].w" in s), "Tint select input changed")
    end = one((i for i, s in enumerate(lines) if s.startswith("dp2_sat ")), "Source alpha dot changed")
    color = slice_evidence(lines, start, end)
    need(len(color["instructions"]) == 8, "Renew prelight data-flow audit for the changed instruction slice")
    base_register = split_arguments(lines[start + 1].split(" ", 1)[1])[0].split(".")[0]
    alpha_match = re.match(r"dp2_sat (r\d+)\.([xyzw]),", lines[end])
    need(alpha_match is not None, "Original source opacity destination changed")
    alpha_register, alpha_component = alpha_match.groups()
    final = one((i for i, s in enumerate(lines) if s.startswith("movc o0.w,")), "Source final alpha store changed")
    gate = slice_evidence(lines, final - 1, final)
    need(gate["instructions"][0].startswith("eq ") and "cb6[2].x" in gate["instructions"][0], "Source SurfaceType exact gate changed")
    # Demonstrate that the independent final gate receives the very same
    # opacity lane; do not assume an intervening lighting block preserves it.
    writes = []
    for i in range(end + 1, final):
        match = re.match(r"\S+ " + alpha_register + r"\.([xyzw]+),", lines[i].strip())
        if match and alpha_component in match[1]:
            writes.append({"line": i + 1, "instruction": lines[i].strip()})
    need(not writes, "The source opacity lane is overwritten before output; revise independent-gate extraction")
    brow = None
    if actor["actor"] == "Ardelia":
        first = one((i for i, s in enumerate(lines) if s.startswith("sample_b_") and "t15.yxzw" in s), "Original BrowMask input changed")
        brow = slice_evidence(lines, first, first + 3)
        need(brow["instructions"][-1].startswith("discard_nz "), "Brow clip suffix changed")
    return {"actor": actor["actor"], "pixelProgram": identity,
        "prelight": color, "finalAlpha": gate, "brow": brow,
        "sourceBaseTexelRegister": base_register, "sourceOpacityRegister": alpha_register,
        "sourceOpacityComponent": alpha_component,
        "opacityLaneLiveThroughLighting": {"startLine": end + 1, "endLine": final + 1,
            "interveningWrites": writes, "proven": True}}, lines


def registers(fixture):
    return {
        "cb6[6]": fixture["baseColor"],
        "cb6[13]": [.5, 0, fixture["brightness"], fixture["saturation"]],
        "cb6[14]": [1, 0, 0, fixture["tintEnable"]],
        "cb6[15]": fixture["tintColor"], "cb6[2]": [fixture["surfaceType"], 0, 0, 0],
    }


def original_color(slices, fixture):
    values = registers(fixture)
    values[slices["sourceBaseTexelRegister"]] = fixture["baseSample"]
    machine = OriginalSlice(values).run(slices["prelight"]["instructions"])
    color = machine.registers[slices["sourceBaseTexelRegister"]][:3]
    opacity = machine.registers[slices["sourceOpacityRegister"]]["xyzw".index(slices["sourceOpacityComponent"])]
    machine.run(slices["finalAlpha"]["instructions"])
    return [*color, opacity], machine.registers["o0"][3]


def reduced_color(fixture):
    # Independent double-precision expression, compared with the exact source
    # instruction interpreter at float32 cutpoints. It is not the expected-data
    # producer and does not assert original GPU MAD/dot bit identity.
    base = [x * y for x, y in zip(fixture["baseSample"][:3], fixture["baseColor"][:3])]
    scaled = [x * fixture["brightness"] for x in base]
    luminance = sum(x * from_bits(y) for x, y in zip(scaled, (0x3e59c6ed, 0x3f371437, 0x3d93d07d)))
    color = [luminance + fixture["saturation"] * (x - luminance) for x in scaled]
    if fixture["tintEnable"] != 0:
        color = fixture["tintColor"][:3]
    alpha = sat(2 * fixture["baseSample"][3] * fixture["baseColor"][3])
    return [*color, alpha], alpha if fixture["surfaceType"] == 1 else 1.


def fixture(name, base, color, brightness, saturation, enable, tint, surface):
    # Serialize exact float32 inputs before constructing source registers.
    return {"name": name, "baseSample": [f32(x) for x in base], "baseColor": [f32(x) for x in color],
            "brightness": f32(brightness), "saturation": f32(saturation), "tintEnable": f32(enable),
            "tintColor": [f32(x) for x in tint], "surfaceType": f32(surface)}


def fixtures_for(slices):
    fixtures = []
    for brightness, saturation, sample in itertools.product((0., .35, .5, 1.25), (-.5, 0., 1., 1.6, 2.7),
        ((.02, .25, .9, .2), (1.2, .07, .42, .7))):
        fixtures.append(fixture(f"b{brightness}-s{saturation}-a{sample[3]}", sample,
            (1.3, .71, .36, .77254903), brightness, saturation, 0., (.18, .61, 1.1, 0.), 1.))
    for flag in (0., -0., .00001, -.00001, .5, 1., -1.):
        for alpha in (0., 1.):
            fixtures.append(fixture(f"tint{flag}-tintAlpha{alpha}", (.13, .72, .27, .31),
                (.83, 1.27, .41, .77254903), .35, 1.2, flag, (.97, .04, .28, alpha), 1.))
    for surface in (0., .5, from_bits(0x3f7fffff), 1., from_bits(0x3f800001), 2., -1.):
        for sample_alpha, color_alpha in ((0., .77254903), (.2, .77254903), (.7, 1.), (1., 1.3), (-.2, 1.)):
            fixtures.append(fixture(f"surface{surface}-sampleA{sample_alpha}-colorA{color_alpha}",
                (.17, .26, .71, sample_alpha), (1., 1., 1., color_alpha), .5, 1.6, 0., (0., 0., 0., 0.), surface))
    maximum = 0.
    for f in fixtures:
        prelight, alpha = original_color(slices, f)
        reduced, reduced_alpha = reduced_color(f)
        error = max(*(abs(x - y) for x, y in zip(prelight, reduced)), abs(alpha - reduced_alpha))
        maximum = max(maximum, error)
        f.update({"variant": slices["actor"], "expectedPrelightRGBA": prelight, "expectedFinalAlpha": alpha,
                  "independentReductionMaxError": error})
    need(maximum < 3e-6, "Independent color/alpha reduction disagrees with original instructions")
    return fixtures, maximum


def brow_fixtures(slices):
    fixtures = []
    for red, threshold, gba in (
        (from_bits(0x3effffff), .5, (.9, .7, 1.)), (.5, .5, (.1, .8, 0.)),
        (from_bits(0x3f000001), .5, (.05, .6, .01)), (0., 0., (1., .5, 1.)),
        (-.01, 0., (1., .9, .9)), (1., 1., (0., 0., 0.)), (.9, 1., (1., 1., 1.)),
        (.1, -.2, (0., 0., 0.)), (.25, .5, (.75, .9, .1)), (.75, .5, (.25, .1, .9)),
        (.01, .5, (.99, .5, .5)), (.99, .5, (.01, .5, .5)),
    ):
        texel = [f32(x) for x in (red, *gba)]
        uv = [f32(.123), f32(.527)]
        machine = OriginalSlice({"v1": [*uv, 0., 0.], "cb6[12]": [f32(threshold), 0., 0., 0.],
                                 "cb1[26]": [-1., 0., 0., 0.]}, {"t15": texel})
        # Keep the sampled lane and subtract cutpoint separately from lt's
        # boolean overwrite, exactly as in the original four instructions.
        machine.run(slices["brow"]["instructions"][:1])
        sampled = machine.registers["r0"][1]
        machine.run(slices["brow"]["instructions"][1:2])
        delta = machine.registers["r0"][1]
        machine.run(slices["brow"]["instructions"][2:])
        need(sampled == texel[0] and machine.discarded == (texel[0] < f32(threshold)), "Original BrowMask is not an R-channel strict-less-than clip")
        need(machine.samples == [{"texture": "t15", "uv": uv}], "Original BrowMask uses a different upstream shared UV")
        fixtures.append({"name": f"browR{red}-threshold{threshold}", "variant": "Ardelia", "browSample": texel,
            "sharedBaseUV": uv, "sourceMipBias": -1., "threshold": f32(threshold),
            "expectedSampledRed": sampled, "expectedDelta": delta, "expectedSurvives": not machine.discarded,
            "originalInstructionSampleTrace": machine.samples})
    return fixtures


def run():
    index = read(INDEX)
    sources, color_fixtures, brow = [], [], []
    maximum = 0.
    for actor in ACTORS:
        slices, _ = source_slices(actor, index)
        generated, error = fixtures_for(slices)
        sources.append(slices); color_fixtures.extend(generated); maximum = max(maximum, error)
        if slices["brow"]:
            brow = brow_fixtures(slices)
    a = color_fixtures[:len(color_fixtures) // 2]
    b = color_fixtures[len(color_fixtures) // 2:]
    need(all(x["expectedPrelightRGBA"] == y["expectedPrelightRGBA"] and x["expectedFinalAlpha"] == y["expectedFinalAlpha"]
             for x, y in zip(a, b)), "The two original PS prelight/gate kernels no longer agree")
    return {"schema": "endfield-outline-prelight-original-fixtures-v1", "passed": True,
        "scope": "Bounded exact original DXBC instruction slices execute in the existing float32 CPU interpreter, with texture instructions returning injected decoded texels. Original per-instruction expected cutpoints are compared with an independent double-precision reduction. This is not GPU/FMA or texture filtering parity. No main-clip/carrier, palette, geometric/mapped/radial normal, light/probe/shadow producer or final PS is fabricated or executed.",
        "fixtureProducer": proof(Path(__file__)), "instructionInterpreter": proof(Path(__file__).resolve().parent / "fur_instruction_oracle.py"),
        "candidateHLSL": proof(CANDIDATE), "sources": sources,
        "maxIndependentReductionError": maximum, "independentReductionTolerance": 3e-6,
        "colorFixtureCount": len(color_fixtures), "browFixtureCount": len(brow),
        "colorFixtures": color_fixtures, "browFixtures": brow,
        "boundaries": [
            "Raw CB color values and texture samples are already decoded; ordinary ShaderLab Color property conversion must not be applied a second time in GPU checks.",
            "TintEnable is !=0, including small/negative nonzero values. TintColor.a does not change source opacity. RGB is not clamped at this cutpoint.",
            "Final alpha uses exact SurfaceType==1, rather than >.5. Equality to the Brow threshold survives; G/B/A do not select Brow coverage.",
            "Brow fixture coordinates are the already-transformed shared BaseUV from the original VS. Constant injected samples prove channel/swizzle/threshold flow, not spatial filtering, Repeat behavior, mip bias or default bound texture pixels.",
            "Shader model5 source sample/dot/MAD rounding on actual GPU remains separate validation; CPU results are not described as bit-exact GPU replay."
        ]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({k: report[k] for k in ("passed", "colorFixtureCount", "browFixtureCount", "maxIndependentReductionError")}
                     | {"output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()

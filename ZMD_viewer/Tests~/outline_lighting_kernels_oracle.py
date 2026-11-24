#!/usr/bin/env python3
"""Original Akekuri Outline PS bias-normal/view/NPR3/NPR4 CPU fixtures.

Synthetic values are explicit original arithmetic cutpoints, never a scene
carrier/normal/light producer. Dynamic CB operand names bind one injected
light record for these already-selected branch suffixes; no cluster/geometry
replay is claimed. Expected values come from original instruction strings.
"""
from __future__ import annotations

import argparse
import itertools
import json
import math
from pathlib import Path

from ardelia_captured_lighting_audit import need, proof
from fur_instruction_oracle import f32, from_bits, sat
from outline_material_inputs_audit import ACTORS, INDEX, program, read
from outline_prelight_oracle import OriginalSlice, slice_evidence


REPO = Path(__file__).resolve().parents[2]
CANDIDATE = Path(__file__).resolve().parent / "EndfieldOutlineLightingCandidate.hlsl"
OUTPUT = REPO / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-lighting-original-fixtures.json"


class BoundLightSlice(OriginalSlice):
    # The base scalar interpreter splits an operand at its first dot. These
    # frozen dynamic names contain a dot inside the bracket; bind only the two
    # explicitly injected records before invoking its unchanged lane parser.
    aliases = {"cb3[r17.y + 6]": "sourceNprRecord", "cb3[r10.y + 6]": "sourceLightColor"}

    def __init__(self, registers):
        super().__init__({self.aliases.get(k, k): v for k, v in registers.items()})

    def read(self, operand):
        for source, bound in self.aliases.items():
            operand = operand.replace(source, bound)
        return super().read(operand)


def vector(values):
    return [f32(x) for x in values]


def normalize(values):
    inverse = 1 / math.sqrt(sum(x * x for x in values))
    return vector([x * inverse for x in values])


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def cross(a, b):
    return [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]]


def smooth(value):
    value = sat(value)
    return value * value * (3 - 2 * value)


def run():
    actor = ACTORS[0]
    identity, source = program(read(INDEX), actor["ps"], actor["psSHA"])
    ranges = {"biasNormalAfterInterpolation": (87, 89), "viewGate": (654, 659), "rimViewEdge": (735, 736), "rimTintOffset": (777, 777), "rimWidthGate": (1125, 1132),
              "rimLighting": (1133, 1144), "rimLightColor": (1157, 1157), "rimAccumulate": (1159, 1163),
              "fog": (951, 953)}
    slices = {name: slice_evidence(source, first - 1, last - 1) for name, (first, last) in ranges.items()}
    need(slices["viewGate"]["instructions"][0] == "dp3 r7.x, r3.xyzx, cb0[6].xyzx", "Original source view normal changed")
    need(slices["rimViewEdge"]["instructions"][0] == "dp3 r8.w, r1.xyzx, r3.xyzx", "Original NPR3 source view normal changed")
    need(slices["fog"]["instructions"][0] == "mul r10.z, r10.x, cb3[r17.y + 6].x", "Original NPR4 Fog weight changed")
    normal_fixtures, view_fixtures, rim_fixtures, fog_fixtures = [], [], [], []
    maximum = 0.
    for number, raw in enumerate(((1., 0., 0.), (0., 1., 0.), (0., 0., -1.), (.2, .7, .6),
                                  (.3, -.8, .12), (.001, .002, .005), (10., 4., 2.), (-.13, -.22, -.71))):
        raw = vector(raw)
        machine = OriginalSlice({"v3": [*raw, 0.]}).run(slices["biasNormalAfterInterpolation"]["instructions"])
        expected = machine.registers["r5"][:3]
        reduced = normalize(raw)
        error = max(abs(x - y) for x, y in zip(expected, reduced))
        maximum = max(maximum, error)
        normal_fixtures.append({"name": f"PS-interpolated-bias-normal-{number}", "rawInterpolatedVSNormal": raw,
            "expectedSourceNormalizedBiasNormal": expected, "independentReductionError": error})
    normal = [0., from_bits(0x38800000), 1.]
    for no_v in (-.5, 0., from_bits(0x3e7fffff), .25, from_bits(0x3e800001), .5, .8, 1.):
        camera = vector([math.sqrt(max(0., 1 - no_v * no_v)), 0., no_v])
        machine = OriginalSlice({"r3": [*normal, 0.], "cb0[6]": [*camera, 0.]}).run(slices["viewGate"]["instructions"])
        expected = machine.registers["r7"][0]
        reduced = smooth((dot(normal, camera) - .25) * from_bits(0x3faaaaab))
        maximum = max(maximum, abs(expected - reduced))
        view_fixtures.append({"name": f"viewNoV{no_v}", "normal": normal, "cameraBackward": camera,
                              "expected": expected, "independentReductionError": abs(expected - reduced)})
    radial = normalize([.8, from_bits(0x38800000), .6])
    light_directions = [normalize([.9, .1, .42]), normalize([-.9, .1, .42])]
    views = [normalize([.6, .1, -.79]), normalize(radial), normalize([.4, .1, -.91])]
    for number, (width, view, light, eligibility, alpha) in enumerate(itertools.product(
        (0., .3, 1.), views, light_directions, (0., .35, 1.), (.2, 1.))):
        attenuation = f32((.001, .2, 1.3)[number % 3])
        npr = vector([width, (0., .5, 1.3)[number % 3], 0., 0.])
        color, prelight, prior = vector([.41, 1.2, .08]), vector([.3, .7, 1.1]), vector([.12, .31, .07])
        eligibility, alpha = f32(eligibility), f32(alpha)
        registers = {"r1": [*view, 0.], "r3": [*radial, 0.], "r20": [*light, 0.],
            "cb0[6]": [0., 0., 1., 0.], "cb3[r17.y + 6]": npr,
            "cb3[r10.y + 6]": [*color, 0.], "r10": [attenuation, 0., 0., 0.],
            "r14": [*prior, eligibility], "r5": [0., 0., 0., alpha], "r4": [*prelight, 0.]}
        machine = BoundLightSlice(registers).run(slices["rimTintOffset"]["instructions"])
        machine.run(slices["rimViewEdge"]["instructions"])
        edge = machine.registers["r9"][3]
        machine.run(slices["rimWidthGate"]["instructions"])
        width_gate = machine.registers["r15"][1]
        machine.run(slices["rimLighting"]["instructions"])
        machine.run(slices["rimLightColor"]["instructions"])
        machine.run(slices["rimAccumulate"]["instructions"])
        expected = machine.registers["r14"][:3]
        low = npr[0] * from_bits(0xbf19999a) + from_bits(0x3f4ccccd)
        high = npr[0] * from_bits(0xbecccccc) + from_bits(0x3f666666)
        reduced_gate = smooth((1 - abs(dot(view, radial)) - low) / (high - low))
        direction = normalize([-x for x in cross([0., 0., 1.], cross([0., 0., 1.], light))])
        nl = sat(dot(radial, direction))
        reduced = [p + alpha * (attenuation * (eligibility * reduced_gate) * c)
                   * (nl * (.5 + npr[1] * (d * from_bits(0x3f75c28f) - .5))) for p, c, d in zip(prior, color, prelight)]
        error = max(abs(width_gate - reduced_gate), *(abs(x - y) for x, y in zip(expected, reduced)))
        maximum = max(maximum, error)
        rim_fixtures.append({"name": f"npr3-{number}", "normal": radial, "view": view,
            "cameraBackward": [0., 0., 1.], "lightDirection": light, "lightColor": color,
            "prelightRGB": prelight, "accumulatedColor": prior, "attenuation": attenuation,
            "nativeEligibility": eligibility, "alphaPremultiply": alpha, "npr": npr,
            "expectedColor": expected, "expectedWidthGate": width_gate, "sourceViewEdge": edge,
            "independentReductionError": error})
    for number, (attenuation, strength, unused_w) in enumerate(itertools.product((.001, .3, 1.4), (0., .91, 1.3), (0., 1.))):
        attenuation, strength, unused_w = f32(attenuation), f32(strength), f32(unused_w)
        prior, color = vector([.13, 1.2, .71]), vector([.41, .29, 1.7])
        machine = BoundLightSlice({"r10": [attenuation, 0., 0., 0.], "r14": [*prior, 0.],
            "cb3[r17.y + 6]": [strength, .491, 0., unused_w],
            "cb3[r10.y + 6]": [*color, 0.]}).run(slices["fog"]["instructions"])
        expected = machine.registers["r18"][:3]
        reduced = [p + attenuation * strength * (c - p) for p, c in zip(prior, color)]
        error = max(abs(x - y) for x, y in zip(expected, reduced))
        maximum = max(maximum, error)
        fog_fixtures.append({"name": f"npr4-{number}", "accumulatedColor": prior, "lightColor": color,
            "attenuation": attenuation, "npr": [strength, .491, 0., unused_w],
            "expectedColor": expected, "independentReductionError": error})
    need(maximum < 3e-6, "Independent view/Rim/Fog reductions disagree with original source suffixes")
    return {"schema": "endfield-outline-lighting-original-fixtures-v1", "passed": True,
        "scope": "Tests-only original Akekuri PS instruction arithmetic at supplied cutpoints. Normal/view/light/visibility values are explicit synthetic scalar/vector fixtures, not substituted scene geometry, shadow/depth samples or source frame producers. NPR3 runs only its already-selected active branch and binds dynamic CB operand names to one injected source record. No whole-loop, skinning, carrier, lighting image, sampler or GPU/FMA parity is claimed.",
        "producer": proof(Path(__file__)), "pixelProgram": identity, "candidateHLSL": proof(CANDIDATE),
        "prelightCandidateHLSL": proof(CANDIDATE.with_name("EndfieldOutlinePrelightCandidate.hlsl")),
        "originalSlices": slices, "maxIndependentReductionError": maximum, "independentReductionTolerance": 3e-6,
        "normalFixtureCount": len(normal_fixtures), "viewFixtureCount": len(view_fixtures), "rimFixtureCount": len(rim_fixtures), "fogFixtureCount": len(fog_fixtures),
        "normalFixtures": normal_fixtures, "viewFixtures": view_fixtures, "rimFixtures": rim_fixtures, "fogFixtures": fog_fixtures,
        "readiness": {"sourceFixtureCPUChecksPassed": True, "candidateGPUExecuted": False,
            "sourceRole4OrSpot9Resolved": False, "wholeSourceLightingExecuted": False,
            "ArdeliaRouteImplemented": False}}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    report = run()
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2, allow_nan=False) + "\n", encoding="utf-8")
    print(json.dumps({k: report[k] for k in ("passed", "normalFixtureCount", "viewFixtureCount", "rimFixtureCount", "fogFixtureCount", "maxIndependentReductionError")}
                     | {"output": str(args.output)}, ensure_ascii=True))


if __name__ == "__main__":
    main()

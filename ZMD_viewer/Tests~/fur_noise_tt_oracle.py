#!/usr/bin/env python3
"""Export original-instruction TT/gate expectations; no GPU or CPU sin oracle."""
from __future__ import annotations
import itertools
import json
import math
from pathlib import Path

from fur_instruction_oracle import SOURCE_ROOT, SliceMachine, disassemble, sha, source_slice

SOURCE_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
OUTPUT = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/TestResults/FurNoiseNativeSlice/fur-noise-tt-fixtures.json"


def run():
    path = SOURCE_ROOT / (SOURCE_SHA.upper() + ".dxbc")
    lines = disassemble(path, SOURCE_SHA, 0x80)
    tt = source_slice(lines, "mul r15.w, r12.w, cb6[14].z", "min r7.x, r7.x, l(0x3f800000)")
    light = source_slice(lines, "mov r21.w, l(0x38800000)", "mul r22.xyz, r4.wwww, r21.xwzx")
    camera = source_slice(lines, "dp2 r12.w, cb0[6].xzxx, cb0[6].xzxx", "mov_sat r12.w, -r12.w")
    if tt["instructionCount"] != 12 or light["instructionCount"] != 4 or camera["instructionCount"] != 5:
        raise ValueError("Original TT/gate slice changed")
    fixtures = []
    for noise_r, strength, gate, base_tt, layer, nl in itertools.product(
            (0., .2, .65, 1.), (0., .25, 1.), (0., .3, 1.), (0., .166, .618), (0., .5, 1.), (-.4, .2)):
        registers = {"r12": [0, 0, 0, gate], "cb6[14]": [0, 1, strength, 0],
            "r8": [0, 0, 0, noise_r], "r7": [base_tt, 0, 0, 0], "r13": [0, 0, 0, nl],
            "v1": [0, 0, layer, 0]}
        coefficient = SliceMachine(registers).run(tt["instructions"][:9]).registers["r7"][0]
        final = SliceMachine(registers).run(tt["instructions"]).registers["r7"][0]
        fixtures.append({"baseTT": base_tt, "noiseSampleR": noise_r, "cameraLightGate": gate,
            "noiseStrength": strength, "layer": layer, "normalLight": nl,
            "expectedTT": coefficient, "expectedNoL": final})
    gates = []
    for direction, backward in itertools.product(
            ((0, 1, 0), (.4, .8, -.3), (-1, 0, 0), (0, 0, 1)),
            ((0, 0, 1), (0, 0, -1), (1, .5, .2), (.01, .999, -.02))):
        machine = SliceMachine({"r21": [*direction, 0], "cb0[6]": [*backward, 0]})
        machine.run(light["instructions"]).run(camera["instructions"])
        gates.append({"lightDirection": direction, "cameraBackward": backward,
            "expectedGate": machine.registers["r12"][3]})
    native_path = OUTPUT.parent / "result-audit.json"
    native = json.loads(native_path.read_text())
    if not native["passed"] or not native["complete"]:
        raise ValueError("Complete the independent source-token GPU oracle first")
    forward = []
    # LinearRepeat of a synthetic 2x2, mipless RGBAFloat texture. These
    # expected coordinates use measured ORIGINAL shader flow, never CPU sin.
    def sample_red(uv):
        x, y = uv[0]*2-.5, uv[1]*2-.5
        ix, iy = math.floor(x), math.floor(y)
        fx, fy = x-ix, y-iy
        texels = [.35, .55, .75, .95]
        texel = lambda xx, yy: texels[(yy % 2)*2 + xx % 2]
        return ((1-fx)*texel(ix,iy)+fx*texel(ix+1,iy))*(1-fy) + ((1-fx)*texel(ix,iy+1)+fx*texel(ix+1,iy+1))*fy
    for row in native["observations"]:
        layer = row["layer"]
        uv = [.37-row["rgba"][0]*layer, .41-row["rgba"][1]*layer]
        red = sample_red(uv)
        registers = {"r12": [0,0,0,1], "cb6[14]": [0,1,row["noise"],0],
            "r8": [0,0,0,red], "r7": [.618,0,0,0], "r13": [0,0,0,0], "v1": [0,0,layer,0]}
        machine = SliceMachine(registers).run(tt["instructions"])
        forward.append({"layer":layer,"noise":row["noise"],"direction":row["direction"],
            "noiseSampleR":red,"expectedNoiseUV":uv,"expectedGrade":machine.registers["r7"][0]*.5+.5,
            "fixtureCategory":row["fixtureCategory"],"layerFloat32Bits":row["layerFloat32Bits"]})
    result = {"schema": "endfield-fur-noise-tt-source-v1", "passed": True,
        "sourcePS": str(path), "sourcePS_SHA256": SOURCE_SHA,
        "slices": {"tt": tt, "lightHorizontal": light, "cameraLightGate": camera},
        "ttFixtures": fixtures, "gateFixtures": gates, "forwardFixtures":forward,
        "nativeObservationSHA256":sha(native_path.read_bytes()),
        "scope": "CPU float32 interpretation of hash-locked original basic arithmetic instructions. TT inputs are injected, including the already-sampled t14.R; no sin is interpreted. Not GPU source-token execution, texture sampling, source raster, weather/terrain state or full-image parity."}
    OUTPUT.parent.mkdir(parents=True, exist_ok=True)
    OUTPUT.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"ttFixtures": len(fixtures), "gateFixtures": len(gates),
        "fixtureSHA256": sha(OUTPUT.read_bytes())}))


if __name__ == "__main__":
    run()

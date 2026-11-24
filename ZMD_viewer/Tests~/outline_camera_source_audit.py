#!/usr/bin/env python3
"""Read Akekuri draw100's real Outline camera inputs, offline only.

Matrix comparisons classify the recorded carrier/jitter relationship; they do
not execute the shader, identify live Unity matrices or establish raster parity.
"""
import argparse
import math
from pathlib import Path

from ardelia_captured_lighting_audit import cb_window, command, identity, maximum, mul, need, proof, row
from outline_vertex_oracle import SOURCE, SHA, disassemble
import hashlib
import json

ROOT = Path(__file__).resolve().parents[2]
CAPTURES = Path("D:/ZMD_unpack/work/live_capture_20261114/xxmi-launcher-staging/portable/EFMI")
OUTPUT = ROOT / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-camera-source-inputs.json"


def matrix(data, first):
    columns = [row(data, first + i) for i in range(4)]
    return [[columns[c][r] for c in range(4)] for r in range(4)]


def run(capture_root):
    caps = list(capture_root.glob("FrameAnalysis-2026-11-16-031607-*"))
    need(len(caps) == 1, "Require unique Akekuri capture2")
    cap = caps[0]
    log = cap / "log.txt"
    lines = log.read_text(encoding="utf-8-sig").splitlines()
    _, shader = command(lines, 100, "VSSetShader")
    need(shader[0].endswith("hash=f3b955247775c7bf"), "Outline selected VS changed")
    camera, camera_proof = cb_window(cap, lines, "VS", 100, 0,
        (64512, 1536, "a8a9e367b5ae884c946d5dc1c837f1ed773a4ecd2a5e18497eb29225f47a1ddd"))
    globals_, globals_proof = cb_window(cap, lines, "VS", 100, 1,
        (66048, 3328, "7ade50205a0ffc64a116be3c1d5dd665631acab8005c901fba72d79239694d93"))
    asm = disassemble(SOURCE)
    first = asm.index("mul r2.xyz, r4.yyyy, cb2[r1.z + 1].xyzx")
    last = asm.index("mov o7.x, v8.x")
    source_instructions = [x.strip() for x in asm[first:last+1]]
    projection, carrier = matrix(camera, 8), matrix(camera, 32)
    rotation_view = matrix(camera, 0)
    for i in range(3):
        rotation_view[i][3] = 0.0
    projection_no_offset = [list(r) for r in projection]
    projection_no_offset[0][2] = projection_no_offset[1][2] = 0.0
    jitter = row(globals_, 19)
    raster_shift = identity()
    raster_shift[0][3] = -2*jitter[2]
    raster_shift[1][3] = 2*jitter[3]
    shifted_carrier = mul(raster_shift, carrier)
    projection_vp = mul(projection, rotation_view)
    no_offset_error = maximum(carrier, mul(projection_no_offset, rotation_view))
    raw_projection_error = maximum(carrier, projection_vp)
    raster_error = maximum(shifted_carrier, projection_vp)
    need(projection[1][1] < 0 and row(globals_, 4)[3] == 0, "Source signed perspective assumptions changed")
    need(no_offset_error < 1e-6 and raw_projection_error > 1e-4 and raster_error < 1e-6,
         "Revisit the actual carrier-versus-raster jitter relationship")
    need(abs(projection[0][2]-2*jitter[2]) < 5e-8
         and abs(projection[1][2]+2*jitter[3]) < 5e-8, "Source P off-axis terms no longer corroborate manual raster jitter")
    screen, projection_params = row(globals_, 1), row(globals_, 3)
    need(max(abs(screen[i+2]-1/screen[i]) for i in range(2)) < 1e-10, "Source ScreenSize is not raw reciprocal form")
    return {"schema":"endfield-outline-camera-source-inputs-v1", "passed":True,
        "extractor":proof(Path(__file__)), "capture":str(cap), "event":100, "log":proof(log),
        "originalVS":proof(SOURCE), "originalVS_SHA256":SHA, "runtimeVS":"f3b955247775c7bf",
        "constantBindings":[camera_proof,globals_proof], "sourceInstructionFirstLine":first+1,
        "sourceInstructionLastLine":last+1, "sourceInstructions":source_instructions,
        "sourceInstructionSHA256":hashlib.sha256("\n".join(source_instructions).encode()).hexdigest(),
        "projection":projection, "carrierVP":carrier, "rotationOnlyView":rotation_view,
        "Pyy":projection[1][1], "Pzz":projection[2][2], "Pzw":projection[2][3],
        "verticalFovFromAbsoluteMagnitudeDegrees":2*math.degrees(math.atan(1/abs(projection[1][1]))),
        "screenSize":screen,"unityConventionScreenParamsForComparison":row(globals_,5),
        "projectionParams":projection_params,"farPlane":projection_params[2],"orthographic":row(globals_,4)[3],
        "rasterJitterPixelsAndUV":jitter,"rasterShiftMatrix":raster_shift,
        "matrixClassification":{"carrierVsProjectionWithoutOffAxisTermsError":no_offset_error,
            "carrierVsRecordedProjectionError":raw_projection_error,
            "manuallyJitteredCarrierVsRecordedProjectionError":raster_error,
            "conclusion":"Carrier clip and raster-normal linear projection use cb0[32..35]. This recorded matrix omits the off-axis jitter in cb0[8..11]. The later (-2,+2)*w*row19.zw shift makes raster position agree with the recorded jittered P up to the shown captured-matrix rounding; do not subtract it again from an already-jittered carrier.",
            "qualification":"Algebraic classification from one locked capture, not original source variable names or bit-exact matrix multiplication."},
        "unityAdapterRequirements":[
            "Read actual current-camera GPU UNITY_MATRIX_P/VP. Preserve target flip/reversed-Z; Camera.projectionMatrix is CPU convention.",
            "Keep non-jittered carrier/normal projection separate from the actual jittered raster projection. Verify current camera ownership of _NonJitteredViewProjMatrix; URP motion history computes it with renderIntoTexture=true and availability must not be inferred from a nonzero global.",
            "URP UNITY_MATRIX_P is OptimizeProjectionMatrix(glstate_matrix_projection), UNITY_MATRIX_VP is unity_MatrixVP. These must be observed during the relevant camera draw, not after a later pass overwrites state.",
            "Source signed atan receives negative Pyy. For a positive-Pyy target, an explicit whole clip/VP Y-coordinate conversion needs validation; abs(Pyy) alone does not establish a correct adapter.",
            "Source ScreenSize is (width,height,1/width,1/height). URP _ScreenSize has that layout; _ScreenParams and _ScaledScreenParams.zw contain 1+reciprocal and cannot be forwarded unchanged.",
            "Supply current viewport/raster dimensions, far, orthographic and actual jitter. Captured 2560x1600/far10000/jitter belong only to the original snapshot.",
            "Previous expanded XYW also requires independent previous pose/view inputs. This audit does not install motion-vector producers."],
        "scope":"Pure offline actual-source field and matrix audit. The existing 33 GPU arithmetic fixtures do not prove a Unity current-camera adapter, real mask sampling, raster, Outline PS or full draw100 parity. No Unity or GPU work performed."}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--capture-root", type=Path, default=CAPTURES)
    parser.add_argument("--output", type=Path, default=OUTPUT)
    args = parser.parse_args()
    result = run(args.capture_root)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result,indent=2,ensure_ascii=False,allow_nan=False)+"\n",encoding="utf-8")
    print(json.dumps({"passed":True,"Pyy":result["Pyy"],"screenSize":result["screenSize"],
                      "matrixClassification":result["matrixClassification"],"output":str(args.output)},ensure_ascii=True))


if __name__ == "__main__":
    main()

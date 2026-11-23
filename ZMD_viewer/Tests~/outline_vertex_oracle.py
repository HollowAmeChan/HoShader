#!/usr/bin/env python3
"""Bounded exact-DXBC Outline VS post-skin arithmetic oracle.

No Unity, renderer, native palette or GPU replay. The actual source instruction
suffix runs on injected post-skin matrices/varyings and a constant mask sample.
Hex disassembly preserves literal bits. Results do not prove raster/image parity.
"""
from __future__ import annotations

import argparse
import ctypes
import hashlib
import json
import math
from pathlib import Path
import runpy
import struct

HERE = Path(__file__).resolve().parent
BASE = runpy.run_path(str(HERE / "fur_instruction_oracle.py"))
Machine, f32, bits, from_bits, arguments = (BASE[k] for k in
    ("SliceMachine", "f32", "bits", "from_bits", "split_arguments"))
SHA = "4f58c14b26897fb5163ce70705e0b7f3b4e6c292154d56f83ae9e66c829d1061"
SOURCE = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/HGRP_CharacterNPR_Hair") / (SHA.upper() + ".dxbc")
OUT = HERE.parents[1] / "Tests~/ZMD_viewer/UnityProject/TestResults/AkekuriFurNative/outline-vertex-oracle.json"


def disassemble(path: Path) -> list[str]:
    raw = path.read_bytes()
    if hashlib.sha256(raw).hexdigest() != SHA:
        raise ValueError("Exact Outline VS SHA differs")
    dll = ctypes.WinDLL("d3dcompiler_47.dll")
    method = dll.D3DDisassemble
    method.argtypes = [ctypes.c_void_p, ctypes.c_size_t, ctypes.c_uint, ctypes.c_char_p,
                       ctypes.POINTER(ctypes.c_void_p)]
    method.restype = ctypes.c_long
    data, blob = ctypes.create_string_buffer(raw), ctypes.c_void_p()
    result = method(data, len(raw), 0x80, None, ctypes.byref(blob))
    if result < 0:
        raise RuntimeError(f"D3DDisassemble 0x{result & 0xffffffff:x}")
    table = ctypes.cast(blob, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    ptr = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(table[3])
    size = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(table[4])
    release = ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(table[2])
    try:
        return ctypes.string_at(ptr(blob), size(blob)).rstrip(b"\0").decode().splitlines()
    finally:
        release(blob)


def execute(instructions: list[str], registers: dict, mask: list[float]) -> dict:
    machine = Machine(registers, {"t1": mask})
    for line in instructions:
        op, body = line.split(" ", 1)
        a = arguments(body)
        if op == "movc":
            condition, yes, no = [machine.read(x) for x in a[1:]]
            machine.write(a[0], [yes[i] if bits(condition[i]) != 0 else no[i] for i in range(4)])
        elif op == "eq":
            left, right = [machine.read(x) for x in a[1:]]
            machine.write(a[0], [from_bits(0xffffffff if x == y else 0) for x, y in zip(left, right)])
        elif op == "iadd":
            def integer(operand: str) -> list[int]:
                negative = operand.startswith("-")
                values = [bits(x) for x in machine.read(operand[1:] if negative else operand)]
                return [-x for x in values] if negative else values
            left, right = [integer(x) for x in a[1:]]
            machine.write(a[0], [from_bits((x + y) & 0xffffffff) for x, y in zip(left, right)])
        elif op == "itof":
            values = [bits(x) for x in machine.read(a[1])]
            machine.write(a[0], [float(x if x < 0x80000000 else x - 0x100000000) for x in values])
        else:
            machine.run([line])
    return machine.registers


def dot(a, b):
    return sum(x * y for x, y in zip(a, b))


def cross(a, b):
    return [a[1]*b[2]-a[2]*b[1], a[2]*b[0]-a[0]*b[2], a[0]*b[1]-a[1]*b[0]]


def normalize(v):
    length = math.sqrt(dot(v, v))
    return [x / length for x in v]


def half_fov(pyy):
    t = -1 / pyy
    q = min(abs(t), 1 / abs(t))
    polynomial = (from_bits(0x3db2c69f) * q*q + from_bits(0xbe9a91fb)) * q*q + 1
    small = q * polynomial
    angle = small if abs(t) < 1 else from_bits(0x3fc90fdb) - small
    return -angle if t < 0 else angle


def reduction(f):
    n, tangent = f["normalWS"], f["tangentWS"]
    smooth = f["smoothTS"]
    if f["averageNormal"] > .5:
        bitangent = [x * tangent[3] for x in cross(n, tangent[:3])]
        z = math.sqrt(1 - min(dot(smooth, smooth), 1))
        raster_normal = [tangent[i]*smooth[0] + bitangent[i]*smooth[1] + n[i]*z for i in range(3)]
    else:
        raster_normal = n
    projected = normalize([sum(raster_normal[i] * f["vpColumns"][i][axis] for i in range(3)) for axis in range(2)])
    theta = half_fov(f["pyy"])
    w = f["clipXYWZ"][2]
    distance = min(1, max(0, w * theta * from_bits(0x4092ad5d)))
    scale = from_bits(0x3ec90fd9) / theta * f["width"] * distance
    candidate = [projected[0] * f["screen"][1]/f["screen"][0] * scale,
                 projected[1] * scale]
    limit = min(max(w, 0), from_bits(0x3fc90fd9)/theta)
    offset = []
    for axis in range(2):
        proposed = candidate[axis] * from_bits(0x3ba3d70a)
        minimum = limit / f["screen"][axis]
        sign = 1 if candidate[axis] > 0 else -1 if candidate[axis] < 0 else 0
        offset.append(sign*minimum if abs(proposed) < minimum else proposed)
    masked = [x*f["maskRGBA"][0] for x in offset]
    x, y, _, old_z = f["clipXYWZ"]
    out_xy = [x-2*w*f["jitter"][0]+masked[0], y+2*w*f["jitter"][1]+masked[1]]
    displacement = .1*f["maskRGBA"][1]*f["offsetZ"]
    new_z = (w * ((-w-displacement)*f["pzz"] + f["pzw"]) / (w+displacement)
             if f["orthographic"] == 0 else old_z-displacement/f["far"])
    return {"positionCS": [*out_xy, new_z, w], "currentExpandedXYW": [x+masked[0], y+masked[1], w],
            "previousExpandedXYW": [f["previousXYW"][0]+masked[0], f["previousXYW"][1]+masked[1], f["previousXYW"][2]],
            "carrierWS": f["carrierWS"], "geometricNormalWS": n, "rasterOffsetXY": masked, "halfFov": theta}


def original_outputs(instructions, f):
    """Run the same exact source suffix for base and boundary GPU fixtures."""
    normal = f["normalWS"]
    regs = {"r0": f["tangentWS"], "r1": [normal[0], normal[1], 0, normal[2]],
            "r2": [*f["carrierWS"], 0], "r3": f["clipXYWZ"],
            "r4": [*f["previousXYW"], 0], "r6": [.123, .527, 0, 0],
            "v4": [*f["smoothTS"], 0, 0], "v8": [0, 0, 0, 0],
            "cb3[14]": [f["averageNormal"], 0, 0, 0],
            "cb3[13]": [f["width"], f["offsetZ"], .35, 1.2],
            "cb0[9]": [0, f["pyy"], 0, 0], "cb0[10]": [0, 0, f["pzz"], -1],
            "cb0[11]": [0, 0, f["pzw"], 0],
            "cb1[1]": [*f["screen"], 1 / f["screen"][0], 1 / f["screen"][1]],
            "cb1[3]": [-1, .1, f["far"], 1 / f["far"]],
            "cb1[4]": [0, 0, 0, f["orthographic"]], "cb1[19]": [0, 0, *f["jitter"]]}
    regs.update({f"cb0[{32+i}]": column for i, column in enumerate(f["vpColumns"])})
    actual = execute(instructions, regs, f["maskRGBA"])
    return {"positionCS": actual["o0"], "currentExpandedXYW": actual["o5"][:3],
            "previousExpandedXYW": actual["o6"][:3], "carrierWS": actual["o2"][:3],
            "geometricNormalWS": actual["o3"][:3]}


def gpu_fixture(name, f, expected):
    # JsonUtility does not support jagged arrays. Keep the audit-friendly
    # columns and additionally publish an explicitly flattened matrix.
    f = dict(f, vpColumnsFlat=[x for column in f["vpColumns"] for x in column])
    return {"name": name, "input": f, "expected": expected}


def run(source: Path):
    lines = disassemble(source)
    start = lines.index("lt r1.z, l(0x3f000000), cb3[14].x")
    end = lines.index("mov o7.x, v8.x")
    instructions = [x.strip() for x in lines[start:end+1]]
    count = 0
    maxima = {"positionCS": 0., "currentExpandedXYW": 0., "previousExpandedXYW": 0., "carrierWS": 0., "geometricNormalWS": 0.}
    gpu = []
    for fov in [20, 35, 60, 100, 140]:
        for width in [0, .02, .5, 2]:
            for w in [.05, .2, 1, 3.13, 20]:
                for average, smooth, mask, offset, ortho in [
                    (0, [0,0], [1,1,0,1], 0, 0),
                    (1, [.3,.4], [.7,.2,0,1], .3, 0),
                    (1, [.8,.8], [1,1,0,1], .3, 1)]:
                    pyy = f32(-1/math.tan(math.radians(fov/2)))
                    pzz, pzw = f32(.1/(10000-.1)), f32(.1*10000/(10000-.1))
                    f = {"fovDegrees":fov, "pyy":pyy, "pzz":pzz, "pzw":pzw, "width":width, "offsetZ":offset,
                         "averageNormal":average, "smoothTS":smooth, "maskRGBA":mask,
                         "normalWS":[0,.6,.8], "tangentWS":[1,0,0,-1], "screen":[2560,1600],
                         "jitter":[.0001464843808207661,.000034722237614914775], "far":10000., "orthographic":ortho,
                         "vpColumns":[[pyy/1.6,0,0,0],[0,pyy,0,0],[0,0,pzz,-1]],
                         "clipXYWZ":[.25,-.4,w,pzw-w*pzz], "previousXYW":[.2,-.3,w+.1], "carrierWS":[.2,.3,-w]}
                    expected = reduction(f)
                    actual_cutpoints = original_outputs(instructions, f)
                    for k in maxima:
                        maxima[k] = max(maxima[k], *(abs(a-b) for a,b in zip(actual_cutpoints[k],expected[k])))
                    if fov in [35,100] and width in [.02,.5] and w in [.05,3.13]:
                        gpu.append(gpu_fixture(f"fov{fov}-width{width}-w{w}-normal{average}-ortho{ortho}", f, actual_cutpoints))
                    count += 1
    supplementary = []
    for name, changes in [
        ("positive-projection-y", {"flipProjectionY": True}),
        ("zero-width-mask", {"maskRGBA": [0, 1, 0, 1], "offsetZ": .8}),
        ("zero-depth-mask", {"maskRGBA": [1, 0, 0, 1], "offsetZ": 3}),
        ("zero-jitter", {"jitter": [0, 0]}),
        ("signed-raster-normal", {"normalWS": [-.3, -.4, math.sqrt(.75)], "tangentWS": [.8, -.6, 0, -1]}),
        ("positive-tangent-handedness", {"tangentWS": [1, 0, 0, 1]}),
        ("average-normal-threshold-off", {"averageNormal": .5}),
        ("average-normal-threshold-on", {"averageNormal": .500001}),
        ("screen-1920x1080", {"screen": [1920, 1080]}),
    ]:
        f = json.loads(json.dumps(gpu[4]["input"]))
        if changes.pop("flipProjectionY", False):
            f["pyy"] = -f["pyy"]
            f["vpColumns"][0][0] = -f["vpColumns"][0][0]
            f["vpColumns"][1][1] = -f["vpColumns"][1][1]
        f.update(changes)
        actual = original_outputs(instructions, f)
        expected = reduction(f)
        for k in maxima:
            maxima[k] = max(maxima[k], *(abs(a-b) for a,b in zip(actual[k], expected[k])))
        supplementary.append(gpu_fixture(name, f, actual))
    passed = max(maxima.values()) < 3e-6
    return {"status":"PASS" if passed else "FAIL", "sourceVS":str(source), "sourceVS_SHA256":SHA,
            "scope":"Post-skin Outline VS instruction suffix; injected constant OutlineMask. Not native skinning, texture sampling, raster, PS, motion producer or final-frame parity.",
            "firstDisassemblyLine":start+1,"lastDisassemblyLine":end+1,"instructionCount":len(instructions),
            "instructionSHA256":hashlib.sha256("\n".join(instructions).encode()).hexdigest(),
            "literalEncoding":"D3DDisassemble flags0x80 hex, preserving float bits", "fixtures":count,
            "maxAbsError":maxima, "productionGPUFixtures":gpu, "supplementaryGPUFixtures":supplementary}


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source",type=Path,default=SOURCE)
    parser.add_argument("--output",type=Path,default=OUT)
    args=parser.parse_args()
    report=run(args.source)
    args.output.parent.mkdir(parents=True,exist_ok=True)
    args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
    print(json.dumps({k:v for k,v in report.items() if k not in ("productionGPUFixtures", "supplementaryGPUFixtures")},ensure_ascii=True))
    raise SystemExit(0 if report["status"]=="PASS" else 1)


if __name__=="__main__": main()

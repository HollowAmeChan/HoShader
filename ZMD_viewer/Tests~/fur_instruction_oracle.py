#!/usr/bin/env python3
"""Run bounded arithmetic slices from the original Akekuri DXBC on supplied inputs.

This is a CPU arithmetic audit, not a shader replay or a texture/sampler oracle.
The original hash-locked DXBC is disassembled by Microsoft's D3DDisassemble; the
small interpreter executes its actual masks and swizzles. Texture fetches return
fixture RGBA values. The compared reductions describe the currently implemented
zero-instance-effect / Noise=0 contract, including restored Color, Sharpen and
scalar DirEnable variants, not all Fur variants, full PS output, GPU bit
identity, or a captured final image.

Example (run from HoShader):
  python ZMD_viewer/Tests~/fur_instruction_oracle.py --capture <Akekuri2 directory>
"""

from __future__ import annotations

import argparse
import ctypes
import hashlib
import json
import math
from pathlib import Path
import re
import struct


PS_SHA = "0bce34c4e2053e6af71b348647c3129946ccc2fdfd254ccf71153facc7b0e98e"
VS_SHA = "5604eb1170af185c0fe5252b09d7ca60510aa1e1903ea0b8dc7d1a6fca5201d6"
SOURCE_ROOT = Path("D:/ZMD_unpack/output/endfield/builds/20261016_66da2b09/work/shader_inline_recovery_v1/HGRP_CharacterNPR")
INSTANCE_SHA = "e9dbd660606f0e06f3e17cf9cf422879e83537e2de6f3ed735ceb09bb9b925e4"
MATERIAL_SHA = "b2ecb9fec75e4ffed164bb1dc3a9393a9c7db538d509a8b40d60d7e5f3e48b7c"


def sha(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def f32(value: float) -> float:
    return struct.unpack("<f", struct.pack("<f", value))[0]


def bits(value: float) -> int:
    return struct.unpack("<I", struct.pack("<f", value))[0]


def from_bits(value: int) -> float:
    return struct.unpack("<f", struct.pack("<I", value & 0xffffffff))[0]


def sat(value: float) -> float:
    return min(1.0, max(0.0, value))


def disassemble(path: Path, expected_sha: str, flags: int = 0) -> list[str]:
    raw = path.read_bytes()
    if sha(raw) != expected_sha:
        raise ValueError(f"Original shader SHA mismatch: {path}")
    library = ctypes.WinDLL("d3dcompiler_47.dll")
    method = library.D3DDisassemble
    method.argtypes = [ctypes.c_void_p, ctypes.c_size_t, ctypes.c_uint,
                       ctypes.c_char_p, ctypes.POINTER(ctypes.c_void_p)]
    method.restype = ctypes.c_long
    source, blob = ctypes.create_string_buffer(raw), ctypes.c_void_p()
    result = method(source, len(raw), flags, None, ctypes.byref(blob))
    if result < 0:
        raise RuntimeError(f"D3DDisassemble failed: 0x{result & 0xffffffff:08x}")
    vtable = ctypes.cast(blob, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    pointer = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(vtable[3])
    size = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(vtable[4])
    release = ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(vtable[2])
    try:
        return ctypes.string_at(pointer(blob), size(blob)).rstrip(b"\0").decode().splitlines()
    finally:
        release(blob)


def source_slice(lines: list[str], first: str, last: str) -> dict:
    starts = [i for i, line in enumerate(lines) if line.strip() == first]
    if len(starts) != 1:
        raise ValueError(f"Expected unique slice start: {first}")
    start = starts[0]
    end = next(i for i in range(start, len(lines)) if lines[i].strip() == last)
    selected = [line.strip() for line in lines[start:end + 1]]
    return {"firstDisassemblyLine": start + 1, "lastDisassemblyLine": end + 1,
            "instructionCount": len(selected), "sha256": sha("\n".join(selected).encode()),
            "instructions": selected}


def split_arguments(text: str) -> list[str]:
    return [x.strip() for x in re.split(r",\s*(?![^()]*\))", text)]


class SliceMachine:
    """Only the straight-line SM5 arithmetic opcodes used by these slices."""

    def __init__(self, registers: dict, textures: dict | None = None):
        self.registers = {k: [f32(x) for x in v] for k, v in registers.items()}
        self.textures = textures or {}
        self.samples = []
        self.discarded = False

    def read(self, operand: str) -> list[float]:
        negative = operand.startswith("-")
        if negative:
            operand = operand[1:]
        absolute = operand.startswith("|") and operand.endswith("|")
        if absolute:
            operand = operand[1:-1]
        if operand.startswith("l("):
            values = [from_bits(int(v, 16)) if v.startswith("0x") else f32(float(v))
                      for v in split_arguments(operand[2:-1])]
            if len(values) == 1:
                values *= 4
        else:
            name, _, mask = operand.partition(".")
            values = self.registers[name]
            values = [values["xyzw".index(c)] for c in (mask or "xyzw")]
            if len(values) == 1:
                values *= 4
        if absolute:
            values = [abs(v) for v in values]
        return [-v for v in values] if negative else values

    def write(self, destination: str, values: list[float], saturate=False) -> None:
        if destination == "null":
            return
        name, _, mask = destination.partition(".")
        mask = mask or "xyzw"
        target = self.registers.setdefault(name, [float("nan")] * 4)
        # An SM5 destination mask picks the corresponding source lane, rather
        # than packing sources into the destination's first selected component.
        for c in mask:
            lane = "xyzw".index(c)
            value = values[lane]
            target[lane] = f32(sat(value) if saturate else value)

    def run(self, instructions: list[str]) -> "SliceMachine":
        for line in instructions:
            opcode, _, arguments = line.partition(" ")
            args = split_arguments(arguments)
            if opcode.startswith("sample_"):
                destination, coordinates, texture = args[:3]
                name, _, mask = texture.partition(".")
                rgba = self.textures[name]
                self.samples.append({"texture": name, "uv": self.read(coordinates)[:2]})
                self.write(destination, [rgba["xyzw".index(c)] for c in (mask or "xyzw")])
                continue
            if opcode == "sincos":
                value = self.read(args[2])[0]
                self.write(args[0], [math.sin(value)] * 4)
                self.write(args[1], [math.cos(value)] * 4)
                continue
            if opcode == "discard_nz":
                self.discarded = bits(self.read(args[0])[0]) != 0
                continue
            saturate = opcode.endswith("_sat")
            opcode = opcode.removesuffix("_sat")
            values = [self.read(x) for x in args[1:]]
            if opcode in ("dp2", "dp3", "dp4"):
                count = int(opcode[-1])
                result = [sum(values[0][i] * values[1][i] for i in range(count))] * 4
            else:
                functions = {
                    "mov": lambda a: a,
                    "add": lambda a, b: a + b,
                    "mul": lambda a, b: a * b,
                    "mad": lambda a, b, c: a * b + c,
                    "min": min,
                    "max": max,
                    "div": lambda a, b: a / b,
                    "sqrt": math.sqrt,
                    "rsq": lambda a: 1 / math.sqrt(a),
                    "frc": lambda a: a - math.floor(a),
                    "round_ni": lambda a: float(math.floor(a)),
                    "round_pi": lambda a: float(math.ceil(a)),
                    "ge": lambda a, b: from_bits(0xffffffff if a >= b else 0),
                    "lt": lambda a, b: from_bits(0xffffffff if a < b else 0),
                    "and": lambda a, b: from_bits(bits(a) & bits(b)),
                }
                if opcode not in functions:
                    raise ValueError(f"Unsupported opcode in bounded oracle: {line}")
                result = [functions[opcode](*(v[i] for v in values)) for i in range(4)]
            self.write(args[0], result, saturate)
        return self


def coverage_machine(instructions, layer, noise, direction, ndotv, *, sharpen=0.0, enable=1.0):
    # All instance-effect mask channels are zero in capture 031607 draw102.
    uv = [0.123, 0.527]
    registers = {
        "v1": [*uv, layer, 0], "v3": [0, 0, ndotv, 0], "r2": [0, 0, 1, 0],
        "r3": [0, 0, 0, 0], "r7": [0, 0, 0, 0], "r11": [0, 0, 0, 0],
        "cb1[26]": [-1, 0, 0, 0], "cb6[10]": [1, 1, 0, 0],
        "cb6[12]": [2.34, 0.636, 0.05, 0.525],
        "cb6[13]": [0.475, 0.45, 0.166, sharpen],
        "cb6[14]": [0, enable, 0, 0], "cb6[15]": [0.005, 0, 0, 0],
        "cb6[17]": [100, 100, 0, 0],
    }
    return SliceMachine(registers, {"t15": [*direction, 1], "t14": [noise] * 4}).run(instructions)


def coverage_reduction_cutoff(layer, sharpen=0.0):
    cutoff = 0.05 + layer * (0.525 - 0.05)
    return cutoff + sharpen * (math.sqrt(cutoff) - cutoff)


def coverage_reduction(layer, noise, direction, ndotv, *, sharpen=0.0):
    cutoff = coverage_reduction_cutoff(layer, sharpen)
    lower, upper = max(0, cutoff - 0.25), min(1, cutoff + 0.25)
    density = sat((direction[2] * noise - lower) / (upper - lower))
    density = density * density * (3 - 2 * density)
    if layer <= 0.01:
        density = 1
    return sat(density * (ndotv - 0.475 + 1 - layer ** 3)) if layer > 0 else 1.0


def material_fixtures(coverage, cutoff, color, displacement):
    """JsonUtility-compatible original-instruction expected values for GPU probes."""
    fixtures = []
    variations = [
        ("baseline", {}),
        ("sharpen-one", {"furSharpen": 1.0}),
        ("sharpen-fraction", {"furSharpen": 0.4}),
        ("direction-enable-zero", {"furDirMapEnable": 0.0}),
        ("direction-enable-fraction", {"furDirMapEnable": 0.25}),
        ("color-enable-one", {"furColorEnable": 1.0}),
        ("color-enable-fraction", {"furColorEnable": 0.4}),
        ("combined-fractions", {"furSharpen": 0.4, "furDirMapEnable": 0.25,
                                "furColorEnable": 0.4}),
        ("color-weight-saturated", {"layer": 1.0, "furColorEnable": 3.0}),
        ("layer-zero", {"layer": 0.0, "furSharpen": 0.4,
                         "furDirMapEnable": 0.0, "furColorEnable": 1.0}),
        ("outer-layer", {"layer": 1.0, "furColorEnable": 1.0}),
        ("length-alpha-zero", {"directionRGBA": [0.2, 0.8, 0.7, 0.0],
                                "furDirMapEnable": 0.0}),
        ("length-alpha-one", {"directionRGBA": [0.2, 0.8, 0.7, 1.0],
                               "furDirMapEnable": 0.25}),
        ("blue-density-zero-enable", {"directionRGBA": [0.2, 0.8, 0.4, 0.2],
                                      "furDirMapEnable": 0.0}),
        ("high-density", {"noiseR": 0.8, "furSharpen": 0.4,
                           "furDirMapEnable": 0.25, "furColorEnable": 0.4}),
    ]
    for name, overrides in variations:
        item = {"name": name, "layer": 0.5, "noiseR": 0.5,
            "furFlowBaseStrength": 0.005, "furCutoffStart": 0.05, "furCutoffEnd": 0.525,
            "furEdgeFade": 0.475, "furLengthIntensity": 2.34, "furGravityStrength": 0.45,
            "furSharpen": 0.0, "furDirMapEnable": 1.0, "furColorEnable": 0.0,
            "baseUV": [0.123, 0.527], "directionRGBA": [0.2, 0.8, 0.7, 0.2],
            "furMapST": [100.0, 100.0, 0.0, 0.0], "baseMapST": [1.0, 1.0, 0.0, 0.0],
            "albedoRGB": [0.2, 0.5, 0.8], "furColorRGBA": [0.3, 1.4, 0.6, 1.0],
            "normalWS": [0.0, 0.6, 0.8], "viewWS": [0.0, 0.0, 1.0],
            "positionWS": [0.2, -0.1, 0.3]}
        item.update(overrides)
        layer = item["layer"]
        cov = coverage_machine(coverage["instructions"], layer, item["noiseR"],
            item["directionRGBA"][:3], 0.8,
            sharpen=item["furSharpen"], enable=item["furDirMapEnable"])
        cutoff_state = SliceMachine({"v1": [0, 0, layer, 0],
            "cb6[12]": [2.34, 0.636, item["furCutoffStart"], item["furCutoffEnd"]],
            "cb6[13]": [0.475, 0.45, 0.166, item["furSharpen"]]}).run(cutoff["instructions"])
        col = SliceMachine({"v1": [0, 0, layer, 0], "r3": [0, *item["albedoRGB"]],
            "cb6[14]": [0, 0, 0, item["furColorEnable"]],
            "cb6[16]": item["furColorRGBA"]}).run(color["instructions"])
        normal = item["normalWS"]
        offset = SliceMachine({"r4": [0, 0, 0, item["furGravityStrength"]],
            "r9": [*normal, 0], "r3": [0, *normal], "r1": [0, 0, 1, 0],
            "v4": [layer, 0, 0, 0], "v1": [*item["baseUV"], 0, 0],
            "cb3[12]": [item["furLengthIntensity"], 0, 0, 0]},
            {"t1": item["directionRGBA"]}).run(displacement["instructions"])
        item["expectedCoverage"] = cov.registers["r6"][3]
        item["expectedCutoff"] = cutoff_state.registers["r6"][3]
        item["expectedColorRGB"] = col.registers["r3"][1:]
        item["expectedExpandXYZ"] = [f32(f32(p) + delta)
            for p, delta in zip(item["positionWS"], offset.registers["r3"][1:])]
        # Read this only for diagnostics: constant textures cannot distinguish
        # sampled coordinates. The CPU slice above also audits the live UV.
        item["expectedNoiseUV"] = next(s["uv"] for s in cov.samples if s["texture"] == "t14")
        fixtures.append(item)
    return {"schema": "endfield-fur-material-instruction-fixtures-v1",
        "sourcePsSHA256": PS_SHA, "sourceVsSHA256": VS_SHA,
        "scope": "Original instruction CPU expected values; injected constant texture samples; instance effect mask0 and Noise0. GPU fixture checks production functions only, not original full-stage or sampler equivalence.",
        "fixtures": fixtures}


def run_audit(source_root: Path, capture: Path | None):
    ps = disassemble(source_root / (PS_SHA.upper() + ".dxbc"), PS_SHA)
    vs = disassemble(source_root / (VS_SHA.upper() + ".dxbc"), VS_SHA)
    coverage = source_slice(ps, "add r8.xy, v1.xyxx, -cb6[10].zwzz", "discard_nz r4.w")
    tt = source_slice(ps, "dp3 r11.w, r10.xyzx, r18.xyzx", "mad r25.x, r5.w, l(0.500000), l(0.500000)")
    displacement = source_slice(vs, "add r5.w, -r4.w, l(1.000000)", "mul r3.yzw, r1.zzzz, r3.yyzw")
    color = source_slice(ps, "mul r4.w, v1.z, cb6[14].w", "mul r3.yzw, r3.yyzw, r6.xxyz")
    cutoff = source_slice(ps, "add r6.w, -cb6[12].z, cb6[12].w", "mad r6.w, cb6[13].w, r8.x, r6.w")
    # Flag0 rounds printed float literals to six decimal places. Retain the
    # readable anchors above, but execute the exact original immediate bits.
    ps_hex = disassemble(source_root / (PS_SHA.upper() + ".dxbc"), PS_SHA, 0x80)
    vs_hex = disassemble(source_root / (VS_SHA.upper() + ".dxbc"), VS_SHA, 0x80)
    if len(ps_hex) != len(ps) or len(vs_hex) != len(vs):
        raise ValueError("Hex-literal and readable disassembly line layouts differ")
    for selected, exact in [(coverage, ps_hex), (tt, ps_hex), (displacement, vs_hex), (color, ps_hex), (cutoff, ps_hex)]:
        selected["instructions"] = [line.strip() for line in exact[
            selected["firstDisassemblyLine"] - 1:selected["lastDisassemblyLine"]]]
        selected["sha256"] = sha("\n".join(selected["instructions"]).encode())
        selected["literalEncoding"] = "Original float32 immediate bits; D3DDisassemble PRINT_HEX_LITERALS=0x80"
    errors, count, max_alpha_error, max_uv_error = [], 0, 0.0, 0.0
    for layer in [0, 0.005, 0.01] + [i / 19 for i in range(1, 20)]:
        for noise in [0, 0.2, 0.5, 0.8, 1]:
            for direction in [(0.2, 0.8, 0.1), (0.8, 0.2, 0.7), (0.5, 0.5, 1)]:
                for ndotv in [-0.2, 0, 0.3, 0.9]:
                    machine = coverage_machine(coverage["instructions"], layer, noise, direction, ndotv)
                    alpha = machine.registers["r6"][3]
                    expected = coverage_reduction(layer, noise, direction, ndotv)
                    max_alpha_error = max(max_alpha_error, abs(alpha - expected))
                    actual_uv = next(s["uv"] for s in machine.samples if s["texture"] == "t14")
                    expected_uv = [(u - layer * 0.005 * (d * 2 - 1)) * 100
                                   for u, d in zip([0.123, 0.527], direction)]
                    max_uv_error = max(max_uv_error, *(abs(a - b) for a, b in zip(actual_uv, expected_uv)))
                    count += 1
    if max_alpha_error > 0.00001 or max_uv_error > 0.00002:
        errors.append("Coverage / flow reduction differs from original instruction slice")
    variant_count, max_variant_alpha_error, max_variant_uv_error = 0, 0.0, 0.0
    for layer in [0, 1 / 19, 0.5, 1]:
        for sharpen in [0, 0.35, 1]:
            for enable in [0, 0.4, 1]:
                for direction in [(0.2, 0.8, 0.1), (0.8, 0.2, 0.7), (0.5, 0.5, 1)]:
                    for noise in [0.2, 0.5, 0.8]:
                        machine = coverage_machine(coverage["instructions"], layer, noise, direction,
                                                   0.9, sharpen=sharpen, enable=enable)
                        expected = coverage_reduction(layer, noise, direction, 0.9, sharpen=sharpen)
                        max_variant_alpha_error = max(max_variant_alpha_error,
                                                      abs(machine.registers["r6"][3] - expected))
                        actual_uv = next(s["uv"] for s in machine.samples if s["texture"] == "t14")
                        expected_uv = [(u - layer * 0.005 * enable * (d * 2 - 1)) * 100
                                       for u, d in zip([0.123, 0.527], direction)]
                        max_variant_uv_error = max(max_variant_uv_error,
                            *(abs(a - b) for a, b in zip(actual_uv, expected_uv)))
                        variant_count += 1
    if max_variant_alpha_error > 0.00001 or max_variant_uv_error > 0.00002:
        errors.append("Restored Sharpen / scalar DirEnable reduction differs from original slice")
    color_count, max_color_error = 0, 0.0
    albedo, fur_color = [0.2, 0.5, 0.8], [0.3, 1.4, 0.6]
    for layer in [0, 1 / 19, 0.5, 0.75, 1]:
        for enable in [0, 0.4, 0.8, 1, 3]:
            registers = {"v1": [0, 0, layer, 0], "r3": [0, *albedo],
                         "cb6[14]": [0, 0, 0, enable], "cb6[16]": [*fur_color, 1]}
            actual = SliceMachine(registers).run(color["instructions"]).registers["r3"][1:]
            weight = sat(layer * enable * 0.5)
            expected = [a * (1 + weight * (c - 1)) for a, c in zip(albedo, fur_color)]
            max_color_error = max(max_color_error, *(abs(a - b) for a, b in zip(actual, expected)))
            color_count += 1
    if max_color_error > 0.000001:
        errors.append("Restored FurColor reduction differs from original slice")
    # TT uses the actual source instruction order; supplying cameraLight and
    # post-mask TT isolates it from unrelated directional-light construction.
    tt_count, max_tt_error = 0, 0.0
    for layer in [i / 19 for i in range(20)]:
        for nl in [-1, -0.5, 0, 0.5, 1]:
            for camera_light in [0, 0.5, 1]:
                cb_camera = [0.4, 0.2, 0.89442719, 0]
                registers = {"r10": [nl, 0, 0, camera_light], "r18": [1, 0, 0, 0],
                    "r8": [0, 0, 0.166, 0], "r5": [0, 0, 0, 0.7], "v1": [0, 0, layer, 0],
                    "cb6[14]": [0, 1, 0, 0], "cb0[6]": cb_camera,
                    "cb1[121]": [0, 0, 0, 0.1], "cb1[122]": [0.3, 0.2, 0, 0]}
                actual = SliceMachine(registers).run(tt["instructions"]).registers["r25"][0]
                normal_light = max(-1, min(1, nl + layer * 0.166))
                fade = sat(2 * (0.75 - abs(cb_camera[1])))
                fade = fade * fade * (3 - 2 * fade)
                increment = -normal_light * (normal_light * 0.5 - 1) - normal_light + 0.5
                wrapped = normal_light + (1 - 0.3) * camera_light * fade * increment
                expected = max(-1, min(1, wrapped + 0.1 * 0.3)) * 0.5 + 0.5
                max_tt_error = max(max_tt_error, abs(actual - expected))
                tt_count += 1
    if max_tt_error > 0.000002:
        errors.append("TT reduction differs from original instruction slice")
    displacement_count, max_displacement_error = 0, 0.0
    for n in [(0, 1, 0), (0, -1, 0), (0.6, 0, 0.8), (0, 0.6, 0.8)]:
        for layer in [i / 19 for i in range(20)]:
            for gravity in [0, 0.45, 1]:
                registers = {"r4": [0, 0, 0, gravity], "r9": [*n, 0],
                    "r3": [0, *n], "r1": [0, 0, 1, 0], "v4": [layer, 0, 0, 0],
                    "v1": [0.1, 0.2, 0, 0], "cb3[12]": [2.34, 0, 0, 0]}
                actual = SliceMachine(registers, {"t1": [0, 0, 0, 0.7]}).run(displacement["instructions"]).registers["r3"][1:]
                target = [(1 - gravity) * x for x in n]
                target[1] -= gravity
                mix = 0.5 * (1 - n[1]) * layer
                expected = [(x + mix * (y - x)) * (0.01 * 2.34 * layer * 0.7)
                            for x, y in zip(n, target)]
                max_displacement_error = max(max_displacement_error, *(abs(a - b) for a, b in zip(actual, expected)))
                displacement_count += 1
    if max_displacement_error > 0.0000001:
        errors.append("Displacement reduction differs from original instruction slice")
    capture_state = None
    if capture:
        pool = (capture / "deduped/f599c23e.buf").read_bytes()
        instance = pool[131328:131584]
        if sha(instance) != INSTANCE_SHA:
            errors.append("Captured instance block SHA mismatch")
        row13 = struct.unpack_from("<4I", instance, 13 * 16)
        override = struct.unpack_from("<f", pool, 66048 + 120 * 16)[0]
        if row13 != (0, 0, 0, 0) or override != 0:
            errors.append("Zero-instance-effect reduction is not valid for supplied capture")
        # b6 comes from a different physical pool. Do not slice it from the
        # global/instance pool merely because the logical cb slot is similar.
        material_pool = next(capture.glob("000102-ps-cb6=*.buf")).read_bytes()
        material = material_pool[156416:156864]
        if sha(material) != MATERIAL_SHA:
            errors.append("Captured Fur material block SHA mismatch")
        material_values = {name: struct.unpack_from("<f", material, offset)[0]
                           for name, offset in [("Sharpen", 220), ("DirEnable", 228),
                                                ("Noise", 232), ("ColorEnable", 236)]}
        if material_values != {"Sharpen": 0.0, "DirEnable": 1.0,
                               "Noise": 0.0, "ColorEnable": 0.0}:
            errors.append("Captured Fur switches invalidate the audited reduction")
        capture_state = {"instanceByteOffset": 131328, "instanceBytes": 256,
                         "instanceSHA256": sha(instance), "instanceRow13UInt4": row13,
                         "globalsRow120OverrideEnabled": override,
                         "selectedPackedEffectMask": row13[0] if override <= 0.5 else None,
                         "materialByteOffset": 156416, "materialBytes": 448,
                         "materialSHA256": sha(material), "materialSwitches": material_values}
    # Three bounded production-GPU fixture suggestions. Each expected result is
    # taken from the original instruction interpreter, not copied from HLSL.
    fixture = (0.5, 0.5, (0.2, 0.8, 0.7), 0.9)
    sharp0 = coverage_machine(coverage["instructions"], *fixture).registers["r6"][3]
    sharp1 = coverage_machine(coverage["instructions"], *fixture, sharpen=1).registers["r6"][3]
    sharp_fraction = coverage_machine(coverage["instructions"], *fixture, sharpen=0.35)
    enabled0 = coverage_machine(coverage["instructions"], *fixture, enable=0)
    enabled_fraction = coverage_machine(coverage["instructions"], *fixture, enable=0.4)
    color_fixture = SliceMachine({"v1": [0, 0, 0.75, 0], "r3": [0, *albedo],
        "cb6[14]": [0, 0, 0, 0.8], "cb6[16]": [*fur_color, 1]}).run(color["instructions"])
    displacement_fixture = SliceMachine({"r4": [0, 0, 0, 0.45], "r9": [0, 0.6, 0.8, 0],
        "r3": [0, 0, 0.6, 0.8], "r1": [0, 0, 1, 0], "v4": [0.5, 0, 0, 0],
        "v1": [0.1, 0.2, 0, 0], "cb3[12]": [2.34, 0, 0, 0]},
        {"t1": [0, 0, 0, 0.2]}).run(displacement["instructions"])
    return {"status": "PASS" if not errors else "FAIL", "errors": errors,
        "scope": "Original-DXBC straight-line CPU arithmetic slices with injected texture samples; no GPU, mip, sampling, whole-PS or final-frame equivalence claim",
        "shaderHashes": {"psSHA256": PS_SHA, "vsSHA256": VS_SHA},
        "slices": {name: {k: v for k, v in s.items() if k != "instructions"}
                   for name, s in [("coverage", coverage), ("tt", tt), ("displacement", displacement), ("color", color), ("cutoff", cutoff)]},
        "captureState": capture_state,
        "zeroMaskBaseline": {"coverageFixtures": count, "maxAlphaAbsError": max_alpha_error,
            "maxNoiseUVAbsError": max_uv_error, "ttFixtures": tt_count, "maxTTAbsError": max_tt_error,
            "displacementFixtures": displacement_count, "maxDisplacementAbsError": max_displacement_error},
        "restoredVariantAudit": {"coverageFlowFixtures": variant_count,
            "maxAlphaAbsError": max_variant_alpha_error, "maxNoiseUVAbsError": max_variant_uv_error,
            "colorFixtures": color_count, "maxColorAbsError": max_color_error,
            "probedSharpen": [0, 0.35, 1], "probedDirEnable": [0, 0.4, 1],
            "probedColorEnable": [0, 0.4, 0.8, 1, 3]},
        "suggestedGPUFixtures": [
            {"name": "FurColor fractional enable", "albedo": albedo, "furColor": fur_color,
             "layer": 0.75, "colorEnable": 0.8,
             "expectedAlbedo": color_fixture.registers["r3"][1:]},
            {"name": "FurSharpen fractional cutoff and coverage", "layer": 0.5,
             "cutoffStart": 0.05, "cutoffEnd": 0.525, "sharpen": 0.35,
             "directionRGBA": [0.2, 0.8, 0.7, 0.2], "noiseR": 0.5, "normalDotView": 0.9,
             "edgeFade": 0.475, "expectedCutoff": SliceMachine({"v1": [0, 0, 0.5, 0],
                 "cb6[12]": [2.34, 0.636, 0.05, 0.525], "cb6[13]": [0.475, 0.45, 0.166, 0.35]})
                 .run(cutoff["instructions"]).registers["r6"][3],
             "expectedAlpha": sharp_fraction.registers["r6"][3]},
            {"name": "DirEnable scalar preserves direction BA", "uv": [0.123, 0.527],
             "layer": 0.5, "directionRGBA": [0.2, 0.8, 0.7, 0.2], "dirEnable": 0.4,
             "flowStrength": 0.005, "furMapST": [100, 100, 0, 0],
             "expectedNoiseUV": next(s["uv"] for s in enabled_fraction.samples if s["texture"] == "t14"),
             "expectedAlphaAtEnable0andFraction": enabled0.registers["r6"][3],
             "vertexNormal": [0, 0.6, 0.8], "lengthIntensity": 2.34, "gravity": 0.45,
             "expectedVertexOffsetForAllDirEnableValues": displacement_fixture.registers["r3"][1:]}],
        "dormantCapabilityProbes": {"sharpen0Alpha": sharp0, "sharpen1Alpha": sharp1,
            "dirEnable0OriginalAlpha": enabled0.registers["r6"][3],
            "boundary": "Akekuri capture2 has Sharpen=0, Noise=0, DirEnable=1, ColorEnable=0; these variation probes are not active-frame mismatch evidence"},
        "materialFixtureSet": material_fixtures(coverage, cutoff, color, displacement)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source-root", type=Path, default=SOURCE_ROOT)
    parser.add_argument("--capture", type=Path)
    parser.add_argument("--output", type=Path)
    parser.add_argument("--material-fixtures", type=Path,
                        help="Write JsonUtility-compatible original-instruction GPU fixture expectations")
    args = parser.parse_args()
    result = run_audit(args.source_root, args.capture)
    fixture_set = result.pop("materialFixtureSet")
    if args.material_fixtures:
        args.material_fixtures.parent.mkdir(parents=True, exist_ok=True)
        args.material_fixtures.write_text(json.dumps(fixture_set, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        result["materialFixturePath"] = str(args.material_fixtures)
        result["materialFixtureCount"] = len(fixture_set["fixtures"])
    encoded = json.dumps(result, ensure_ascii=False, indent=2)
    if args.output:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(encoded + "\n", encoding="utf-8")
    print(encoded)
    raise SystemExit(0 if result["status"] == "PASS" else 1)


if __name__ == "__main__":
    main()

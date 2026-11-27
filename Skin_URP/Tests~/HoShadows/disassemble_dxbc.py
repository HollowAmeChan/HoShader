"""Use Microsoft's D3DDisassemble to verify compare-vs-load in the recorded DXBC pairs."""

import argparse
import ctypes
import json
import re
import struct
from pathlib import Path


def dxbc_payload(data):
    for match in re.finditer(b"DXBC", data):
        start = match.start()
        if len(data) - start < 32:
            continue
        version, length, chunks = struct.unpack_from("<3I", data, start + 20)
        if version == 1 and 0 < chunks < 50 and 32 + 4 * chunks < length <= len(data) - start:
            return data[start : start + length]
    raise ValueError("No valid DXBC container in Unity compiled shader data")


def disassemble(payload):
    size_t = ctypes.c_size_t
    ptr = ctypes.c_void_p
    d3d = ctypes.WinDLL("d3dcompiler_47.dll").D3DDisassemble
    d3d.argtypes = (ptr, size_t, ctypes.c_uint, ctypes.c_char_p, ctypes.POINTER(ptr))
    d3d.restype = ctypes.c_long
    blob = ptr()
    inp = ctypes.create_string_buffer(payload)
    result = d3d(inp, len(payload), 0, None, ctypes.byref(blob))
    if result:
        raise OSError(f"D3DDisassemble error 0x{result & 0xFFFFFFFF:08x}")
    vtable = ctypes.cast(blob, ctypes.POINTER(ctypes.POINTER(ptr))).contents
    release = ctypes.WINFUNCTYPE(ctypes.c_ulong, ptr)(vtable[2])
    get_pointer = ctypes.WINFUNCTYPE(ptr, ptr)(vtable[3])
    get_size = ctypes.WINFUNCTYPE(size_t, ptr)(vtable[4])
    try:
        return ctypes.string_at(get_pointer(blob), get_size(blob)).rstrip(b"\0").decode("ascii", errors="replace")
    finally:
        release(blob)


def resource_registers(bindings):
    return {
        name: "t" + register
        for kind, register, _, name in (binding.split(":", 3) for binding in bindings)
        if kind == "Texture"
    }


def matching_ops(asm, opcode, register):
    if not register:
        return []
    return re.findall(rf"^\s*({opcode})[ \t]+[^\r\n]*?(?<!\w){register}(?!\w)[^\r\n]*$", asm, re.M)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("run", type=Path)
    run = parser.parse_args().run
    report = json.loads((run / "materials-d3d-fragment.json").read_text(encoding="utf-8-sig"))
    rows = []
    for variant in report["variants"]:
        artifact = run / variant["artifact"]
        asm = disassemble(dxbc_payload(artifact.read_bytes()))
        artifact.with_suffix(".asm").write_text(asm, encoding="utf-8")
        registers = resource_registers(variant["resourceBindings"])
        suffix = r"(?:_indexable\([^)]*\)\([^)]*\))?(?:_aoffimmi\([^)]*\))?"
        compare = r"sample_c(?:_lz)?" + suffix
        punctual = "_ADDITIONAL_LIGHT_SHADOWS" in variant["keywords"]
        managed_textures = ("_HoShadowsMainVisibility", "_HoShadowsSurfaceDepth", "_HoShadowsCharacterVisibility")
        if punctual:
            managed_textures += ("_HoShadowsAdditionalVisibility",)
        row = {
            "artifact": artifact.name,
            "shader": variant["shader"],
            "keywords": variant["keywords"],
            "managed": variant["managed"],
            "allComparisonInstructions": len(re.findall(rf"^\s*{compare}[ \t]", asm, re.M)),
            "mainAtlasComparisonInstructions": len(
                matching_ops(asm, compare, registers.get("_MainLightShadowmapTexture"))
            ),
            "additionalAtlasComparisonInstructions": len(
                matching_ops(asm, compare, registers.get("_AdditionalLightsShadowmapTexture"))
            ),
            "samplers": len(re.findall(r"^\s*dcl_sampler[ \t]", asm, re.M)),
            "legacyHoTextureBindings": [
                name for name in registers if name.startswith(("_HoShadowCast", "_HoCSAtlas", "_HoRTShadow"))
            ],
            "managedTextureLoads": {
                name: len(matching_ops(asm, r"ld" + suffix, registers.get(name)))
                for name in managed_textures
            },
        }
        row["pass"] = (
            row["mainAtlasComparisonInstructions"] == 0 and all(row["managedTextureLoads"].values())
            and not row["legacyHoTextureBindings"]
            if variant["managed"]
            else row["mainAtlasComparisonInstructions"] > 0 and not any(row["managedTextureLoads"].values())
            and bool(row["legacyHoTextureBindings"])
        )
        if punctual:
            row["pass"] &= (row["additionalAtlasComparisonInstructions"] == 0) == variant["managed"]
        rows.append(row)
    output = {"passed": report["passed"] and all(row["pass"] for row in rows), "rows": rows}
    (run / "materials-d3d-disassembly.json").write_text(json.dumps(output, indent=2) + "\n", encoding="utf-8")
    if not output["passed"]:
        raise SystemExit("D3D bytecode comparison failed")


if __name__ == "__main__":
    main()

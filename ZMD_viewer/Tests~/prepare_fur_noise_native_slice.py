#!/usr/bin/env python3
"""Prepare a controlled PS retaining the original eight FurNoise DXBC instructions.

No GPU/device/process execution. The selected SHEX bytes are copied unchanged;
only input/output MOVs, declarations and container signatures are controlled.
The existing NativeShaderReplay can execute the generated jobs later, serially.
"""
from __future__ import annotations
import argparse
import ctypes
import hashlib
import json
from pathlib import Path
import re
import struct

from fur_instruction_oracle import SOURCE_ROOT, disassemble

SOURCE_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
FIRST = "dp2 r8.w, v1.zzzz, l(0x414fd639, 0x429c774c, 0x00000000, 0x00000000)"
LAST = "mad r9.xy, cb6[14].yyyy, r9.xyxx, r8.wwww"
OUTPUT = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/TestResults/FurNoiseNativeSlice"
RUNNER = Path("D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/runner-build/EndfieldNativeShaderReplay.exe")


def sha(data): return hashlib.sha256(data).hexdigest()
def words(*values): return struct.pack("<" + "I" * len(values), *values)


def chunks(data):
    if data[:4] != b"DXBC" or struct.unpack_from("<I", data, 24)[0] != len(data):
        raise ValueError("Invalid DXBC extent")
    count = struct.unpack_from("<I", data, 28)[0]
    result = []
    for offset in struct.unpack_from("<" + "I" * count, data, 32):
        size = struct.unpack_from("<I", data, offset + 4)[0]
        result.append((data[offset:offset+4], data[offset+8:offset+8+size]))
    return result


def dxbc_checksum(data):
    # DXBC padding layout follows vkd3d-proton checksum.c (MIT), which credits
    # RenderDoc's dxbc_container.cpp (Baldur Karlsson / Crytek, MIT).
    # https://github.com/HansKristian-Work/vkd3d-proton/blob/master/libs/vkd3d-shader/checksum.c
    # The compression rounds below are standard MD5; no float/sine shader
    # arithmetic is evaluated by this checksum helper.
    payload = data[20:]
    bitcount = (len(payload) * 8) & 0xffffffff
    tail = len(payload) % 64
    prefix = payload[:len(payload)-tail]
    remainder = payload[len(payload)-tail:] if tail else b""
    bitcount2 = (bitcount >> 2) | 1
    if tail >= 56:
        padded = prefix + remainder + b"\x80" + bytes(63-tail)
        padded += words(bitcount) + bytes(56) + words(bitcount2)
    else:
        padded = prefix + words(bitcount) + remainder + b"\x80" + bytes(55-tail) + words(bitcount2)
    if len(padded) % 64: raise ValueError("Internal checksum alignment")
    state = [0x67452301, 0xefcdab89, 0x98badcfe, 0x10325476]
    shifts = ([7,12,17,22]*4 + [5,9,14,20]*4 + [4,11,16,23]*4 + [6,10,15,21]*4)
    constants = [int(value,16) for value in """
        d76aa478 e8c7b756 242070db c1bdceee f57c0faf 4787c62a a8304613 fd469501
        698098d8 8b44f7af ffff5bb1 895cd7be 6b901122 fd987193 a679438e 49b40821
        f61e2562 c040b340 265e5a51 e9b6c7aa d62f105d 02441453 d8a1e681 e7d3fbc8
        21e1cde6 c33707d6 f4d50d87 455a14ed a9e3e905 fcefa3f8 676f02d9 8d2a4c8a
        fffa3942 8771f681 6d9d6122 fde5380c a4beea44 4bdecfa9 f6bb4b60 bebfbc70
        289b7ec6 eaa127fa d4ef3085 04881d05 d9d4d039 e6db99e5 1fa27cf8 c4ac5665
        f4292244 432aff97 ab9423a7 fc93a039 655b59c3 8f0ccc92 ffeff47d 85845dd1
        6fa87e4f fe2ce6e0 a3014314 4e0811a1 f7537e82 bd3af235 2ad7d2bb eb86d391
    """.split()]
    for start in range(0, len(padded), 64):
        block = struct.unpack_from("<16I", padded, start)
        a,b,c,d = state
        for i in range(64):
            if i < 16: f,g = (b&c)|(~b&d),i
            elif i < 32: f,g = (d&b)|(~d&c),(5*i+1)%16
            elif i < 48: f,g = b^c^d,(3*i+5)%16
            else: f,g = c^(b|~d),(7*i)%16
            value = (a+f+constants[i]+block[g]) & 0xffffffff
            rotate = ((value << shifts[i]) | (value >> (32-shifts[i]))) & 0xffffffff
            a,d,c,b = d,c,b,(b+rotate)&0xffffffff
        state = [(x+y)&0xffffffff for x,y in zip(state,(a,b,c,d))]
    return words(*state)


def container(parts):
    offset = 32 + 4 * len(parts)
    offsets, bodies = [], []
    for tag,payload in parts:
        offsets.append(offset)
        body = tag + words(len(payload)) + payload
        bodies.append(body); offset += len(body)
    data = b"DXBC" + bytes(16) + words(1,offset,len(parts)) + words(*offsets) + b"".join(bodies)
    return data[:4] + dxbc_checksum(data) + data[20:]


def blob_bytes(blob):
    table = ctypes.cast(blob, ctypes.POINTER(ctypes.POINTER(ctypes.c_void_p))).contents
    pointer = ctypes.WINFUNCTYPE(ctypes.c_void_p, ctypes.c_void_p)(table[3])(blob)
    size = ctypes.WINFUNCTYPE(ctypes.c_size_t, ctypes.c_void_p)(table[4])(blob)
    release = ctypes.WINFUNCTYPE(ctypes.c_ulong, ctypes.c_void_p)(table[2])
    try: return ctypes.string_at(pointer,size)
    finally: release(blob)


def compile_donor(source):
    library = ctypes.WinDLL("d3dcompiler_47.dll")
    method = library.D3DCompile
    method.argtypes = [ctypes.c_void_p,ctypes.c_size_t,ctypes.c_char_p,ctypes.c_void_p,ctypes.c_void_p,
        ctypes.c_char_p,ctypes.c_char_p,ctypes.c_uint,ctypes.c_uint,ctypes.POINTER(ctypes.c_void_p),ctypes.POINTER(ctypes.c_void_p)]
    method.restype = ctypes.c_long
    raw = source.encode(); buffer = ctypes.create_string_buffer(raw)
    result,error = ctypes.c_void_p(),ctypes.c_void_p()
    hr = method(buffer,len(raw),b"ControlledSliceSignature.hlsl",None,None,b"PSMain",b"ps_5_0",0,0,ctypes.byref(result),ctypes.byref(error))
    message = blob_bytes(error).decode(errors="replace") if error else ""
    if hr < 0: raise ValueError(message)
    return blob_bytes(result)


def run(output):
    output.mkdir(parents=True,exist_ok=True)
    source_path = SOURCE_ROOT / (SOURCE_SHA.upper()+".dxbc")
    original = source_path.read_bytes()
    if sha(original) != SOURCE_SHA: raise ValueError("Source whole-PS SHA mismatch")
    if dxbc_checksum(original) != original[4:20]: raise ValueError("Checksum implementation disagrees with source DXBC")
    lines = disassemble(source_path,SOURCE_SHA,0xa0)
    instructions = [(int(match[1],16),match[2]) for line in lines
        if (match := re.match(r"0x([0-9A-F]+):\s*(.*)",line))]
    start = next(i for i,item in enumerate(instructions) if item[1] == FIRST)
    end = next(i for i,item in enumerate(instructions) if item[1] == LAST) + 1
    selected = instructions[start:end]
    if len(selected) != 8: raise ValueError("Original hash slice instruction count changed")
    source_code = dict(chunks(original))[b"SHEX"]
    first_byte,last_byte = selected[0][0],instructions[end][0]
    source_slice = source_code[first_byte:last_byte]
    # Copy the actual source declarations by exact original disassembly text.
    def declaration(text):
        index = next(i for i,item in enumerate(instructions) if item[1] == text)
        return source_code[instructions[index][0]:instructions[index+1][0]]
    declarations = b"".join(declaration(text) for text in [
        "dcl_globalFlags refactoringAllowed", "dcl_constantbuffer CB6[33], immediateIndexed",
        "dcl_input_ps linear v1.xy", "dcl_input_ps linear v1.zw", "dcl_output o0.xyzw", "dcl_temps 35"])
    # These controlled MOVs are not claimed to come from the original PS.
    # Input layer=v1.z, flow=v1.xy; cb6 row14 y=DirEnable and z=Noise.
    prologue = words(0x05000036,0x00100032,9,0x00101046,1)
    epilogue = words(0x05000036,0x00102032,0,0x00100046,9,
        0x05000036,0x00102042,0,0x00100ff6,8,
        0x05000036,0x00102082,0,0x00101aa6,1,0x0100003e)
    body = declarations+prologue+source_slice+epilogue
    slice_code = source_code[:4]+words(2+len(body)//4)+body
    donor_source = "float4 PSMain(float4 pos:SV_Position,float4 data:TEXCOORD0):SV_Target{return float4(data.xyz,1);}"
    donor = compile_donor(donor_source)
    if dxbc_checksum(donor) != donor[4:20]: raise ValueError("Checksum implementation disagrees with compiler donor")
    shader = container([(tag,payload) for tag,payload in chunks(donor) if tag in (b"ISGN",b"OSGN")]+[(b"SHEX",slice_code)])
    path = output/"fur-noise-original-token-slice.dxbc"; path.write_bytes(shader)
    decoded = disassemble(path,sha(shader),0x80)
    selected_text = [line for _,line in selected]
    decoded_start = decoded.index(FIRST)
    if decoded[decoded_start:decoded_start+8] != selected_text: raise ValueError("Rebuilt slice changed decoded original instructions")
    code = dict(chunks(shader))[b"SHEX"]
    offset = 8+len(declarations)+len(prologue)
    if code[offset:offset+len(source_slice)] != source_slice: raise ValueError("Original instruction bytes were not retained")
    # StripShader validates the container/checksum offline; no D3D device exists.
    library = ctypes.WinDLL("d3dcompiler_47.dll"); strip = library.D3DStripShader
    strip.argtypes = [ctypes.c_void_p,ctypes.c_size_t,ctypes.c_uint,ctypes.POINTER(ctypes.c_void_p)]; strip.restype = ctypes.c_long
    data = ctypes.create_string_buffer(shader); stripped = ctypes.c_void_p()
    hr = strip(data,len(shader),1,ctypes.byref(stripped))
    if hr < 0: raise ValueError(f"Microsoft D3DStripShader rejected slice container 0x{hr&0xffffffff:x}")
    validated = blob_bytes(stripped)
    if dict(chunks(validated))[b"SHEX"] != code: raise ValueError("StripShader altered executable instructions")
    (output/"fur-noise-original-token-slice.asm").write_text("\n".join(decoded)+"\n",encoding="utf-8")
    cases = []
    for layer in [i/18 for i in range(19)]+[.123,.9999]:
        for noise,direction in [(0,1),(1,1),(.35,.23)]:
            label = f"layer-{layer:.9g}-noise-{noise}-dir-{direction}"
            flow = [.17,-.26]
            cb = [0.]*132; cb[14*4+1]=direction;cb[14*4+2]=noise
            vertex = f"""struct V {{float4 p:SV_Position;float4 data:TEXCOORD0;}};
V VSMain(uint id:SV_VertexID){{V o;float2 p=float2((id<<1)&2,id&2);o.p=float4(p*float2(2,-2)+float2(-1,1),0,1);o.data=float4({flow[0]},{flow[1]},{layer:.17g},0);return o;}}"""
            job = {"Label":label,"Output":str(output/"executions"/label),"PixelShader":str(path),
                "PixelSha256":sha(shader).upper(),"VertexHlsl":vertex,"Width":4,"Height":4,
                "TargetFormat":"R32G32B32A32_Float","Constants":[{"Slot":6,"Values":cb}],
                "Samplers":[{"Slot":0,"State":"PointClamp"}],
                "Boundary":"MODIFIED CONTROLLED PS SLICE, NOT UNCHANGED WHOLE ORIGINAL PS. Eight exact source SHEX instructions copied byte-for-byte; controlled MOV inputs/output. RG=flow*DirEnable+jitter; B=jitter; A=layer. Synthetic layer/flow/Noise controls, not captured raster inputs. The legacy runner originalPixelShaderUnchanged flag only means it loaded a frozen file and MUST NOT be interpreted as whole-source parity."}
            jobpath=output/(label+".json");jobpath.write_text(json.dumps(job,indent=2)+"\n",encoding="utf-8")
            cases.append({"job":str(jobpath),"layer":layer,"noise":noise,"direction":direction,"flow":flow})
    report={"schema":"endfield-fur-noise-native-token-slice-v1","prepared":True,"gpuExecuted":False,
        "originalWholeShaderUnchanged":False,"sourcePS":str(source_path),"sourcePS_SHA256":SOURCE_SHA,
        "sourceByteStart":first_byte,"sourceByteEndExclusive":last_byte,"originalInstructionCount":len(selected),
        "originalSliceBytes":len(source_slice),"originalSliceSHA256":sha(source_slice),"sourceInstructions":selected_text,
        "copiedInstructionBytesIdentical":True,"microsoftOfflineContainerValidationPassed":True,
        "sliceShader":str(path),"sliceSHA256":sha(shader),"runner":str(RUNNER),"cases":cases,
        "scope":"Ready for later serialized D3D11 hardware PS execution. Original sincos/frc chain token bytes are preserved; no GPU jitter expected values are manufactured by CPU math.sin or a second HLSL expression. This preparer creates no GPU device and never invokes the runner. Input stages and whole-shader/image parity remain outside this experiment."}
    (output/"prepare-report.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    return report


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__); parser.add_argument("--output",type=Path,default=OUTPUT)
    args=parser.parse_args(); report=run(args.output)
    print(json.dumps({key:report[key] for key in ("prepared","gpuExecuted","sourceByteStart","sourceByteEndExclusive",
        "originalInstructionCount","originalSliceBytes","copiedInstructionBytesIdentical","microsoftOfflineContainerValidationPassed","sliceSHA256")},indent=2))

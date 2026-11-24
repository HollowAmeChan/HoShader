#!/usr/bin/env python3
"""Prepare a controlled PS retaining the original eight FurNoise DXBC instructions.

No GPU/device/process execution. The selected SHEX bytes are copied unchanged;
only input/output MOVs, declarations and container signatures are controlled.
The existing NativeShaderReplay can execute the generated jobs later, serially.
"""
from __future__ import annotations
import argparse
from collections import Counter
import ctypes
import hashlib
import json
import math
from pathlib import Path
import re
import struct

from fur_instruction_oracle import SOURCE_ROOT, disassemble

SOURCE_SHA = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
FIRST = "dp2 r8.w, v1.zzzz, l(0x414fd639, 0x429c774c, 0x00000000, 0x00000000)"
LAST = "mad r9.xy, cb6[14].yyyy, r9.xyxx, r8.wwww"
OUTPUT = Path(__file__).resolve().parents[2] / "Tests~/ZMD_viewer/UnityProject/TestResults/FurNoiseNativeSlice"
RUNNER = Path("D:/ZMD_unpack/work/cloth_cube_contract_bilinear_20261114/runner-build/EndfieldNativeShaderReplay.exe")
SOURCE_MESH_MANIFEST = Path("D:/ZMD_unpack/work/ardelia_20261122/NativeMeshStreams/mesh-streams.json")
SOURCE_UV1_SHA = "cf5aa2359dd4da6f7bc28c289c3498d603bf40f05f487bcdd422b1b93f5a113e"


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
    # Copyright (c) 2022 Hans-Kristian Arntzen for Valve Corporation
    # Copyright (c) 2019-2022 Baldur Karlsson; Copyright (c) 2014 Crytek
    # Permission is hereby granted, free of charge, to any person obtaining a
    # copy of this software and associated documentation files (the "Software"),
    # to deal in the Software without restriction, including without limitation
    # the rights to use, copy, modify, merge, publish, distribute, sublicense,
    # and/or sell copies of the Software, and to permit persons to whom the
    # Software is furnished to do so, subject to the following conditions:
    # The above copyright notice and this permission notice shall be included
    # in all copies or substantial portions of the Software.
    # THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    # IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    # FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL
    # THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    # LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
    # FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER
    # DEALINGS IN THE SOFTWARE.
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


def compile_shader(source, entry="PSMain", profile="ps_5_0", flags=0, label="ControlledSliceSignature.hlsl"):
    library = ctypes.WinDLL("d3dcompiler_47.dll")
    method = library.D3DCompile
    method.argtypes = [ctypes.c_void_p,ctypes.c_size_t,ctypes.c_char_p,ctypes.c_void_p,ctypes.c_void_p,
        ctypes.c_char_p,ctypes.c_char_p,ctypes.c_uint,ctypes.c_uint,ctypes.POINTER(ctypes.c_void_p),ctypes.POINTER(ctypes.c_void_p)]
    method.restype = ctypes.c_long
    raw = source.encode(); buffer = ctypes.create_string_buffer(raw)
    result,error = ctypes.c_void_p(),ctypes.c_void_p()
    hr = method(buffer,len(raw),label.encode(),None,None,entry.encode(),profile.encode(),flags,0,ctypes.byref(result),ctypes.byref(error))
    message = blob_bytes(error).decode(errors="replace") if error else ""
    if hr < 0: raise ValueError(message)
    return blob_bytes(result)


def read_signature(shader, tag):
    """Mirror NativeShaderReplay.ReadSignature exactly, using no GPU calls."""
    payload = dict(chunks(shader))[tag]
    count = struct.unpack_from("<I",payload,0)[0]
    elements=[]
    for index in range(count):
        row=8+24*index
        name,semantic,system,component,register=struct.unpack_from("<5I",payload,row)
        end=payload.index(0,name)
        elements.append({"Semantic":payload[name:end].decode(),"Index":semantic,"SystemValue":system,
            "ComponentType":component,"Register":register,"Mask":payload[row+20],"UsedMask":payload[row+21]})
    return elements


def validate_abi(vertex, pixel):
    vs,ps=read_signature(vertex,b"OSGN"),read_signature(pixel,b"ISGN")
    required=[item for item in ps if item["SystemValue"]==0 and item["UsedMask"]!=0]
    for item in required:
        if not any(all(output[key]==item[key] for key in ("Register","Semantic","Index","ComponentType"))
            and output["Mask"]&item["UsedMask"]==item["UsedMask"] for output in vs):
            raise ValueError("NativeShaderReplay VS/PS varying ABI mismatch: "+str(item))
    if len(required)!=1 or required[0]["Register"]!=1 or required[0]["UsedMask"]!=7:
        raise ValueError("Noise slice does not consume exactly v1.xyz")
    output=read_signature(pixel,b"OSGN")
    if len(output)!=1 or output[0]["Register"]!=0 or output[0]["Mask"]!=15 or output[0]["ComponentType"]!=3:
        raise ValueError("Expected one four-component float SV_Target0")
    return {"vertexOutputs":vs,"pixelInputs":ps,"pixelOutputs":output,"nativeRunnerSignatureRulePassed":True}


def f32(value): return struct.unpack("<f",struct.pack("<f",value))[0]


def f32_bits(value): return f"{struct.unpack('<I',struct.pack('<f',value))[0]:08x}"


def source_layer_provenance():
    """Read actual authored UV1 bits, not a rounded i/N reconstruction."""
    manifest_bytes=SOURCE_MESH_MANIFEST.read_bytes()
    manifest=json.loads(manifest_bytes)
    meshes=[item for item in manifest["meshes"] if item["name"]=="S_actor_ardelia_fur_01_lod0_20"
        and str(item["pathId"])=="-2740753347919904246"]
    if len(meshes)!=1: raise ValueError("Expected the exact source Ardelia Fur mesh")
    mesh=meshes[0]
    channels=[item["payload"] for item in mesh["uv"] if item["index"]==1]
    if len(channels)!=1: raise ValueError("Expected one authored UV1 stream")
    payload=channels[0];path=Path(payload["path"]);raw=path.read_bytes()
    if sha(raw)!=SOURCE_UV1_SHA or sha(raw)!=payload["sha256"].lower():
        raise ValueError("Ardelia source UV1 payload SHA differs")
    if len(raw)!=76160 or len(raw)!=payload["bytes"] or payload["components"]!=2 \
        or payload["count"]!=9520 or mesh["vertexCount"]!=9520 or payload["scalarType"]!="float32-le":
        raise ValueError("Ardelia source UV1 payload ABI differs")
    values=struct.unpack("<19040f",raw)
    if values[::2]!=values[1::2]: raise ValueError("Source layer UV1.x/y no longer agree")
    # Deduplicate exact scalar bits, never a rounded decimal layer label.
    counts=Counter(struct.unpack_from("<I",raw,index*8)[0] for index in range(payload["count"]))
    if len(counts)!=20 or any(count!=476 for count in counts.values()):
        raise ValueError("Expected 20 authored Ardelia layers with 476 vertices each")
    layers=[{"value":struct.unpack("<f",struct.pack("<I",key))[0],
             "float32Bits":f"{key:08x}","vertexCount":count} for key,count in sorted(counts.items())]
    if any(not math.isfinite(item["value"]) for item in layers): raise ValueError("Nonfinite authored layer")
    return {"meshManifest":{"path":str(SOURCE_MESH_MANIFEST),"sha256":sha(manifest_bytes)},
        "meshName":mesh["name"],"meshPathId":str(mesh["pathId"]),"rendererPath":mesh["rendererPath"],
        "vertexCount":mesh["vertexCount"],"uvChannel":1,"component":0,
        "payload":{**payload,"path":str(path),"sha256":sha(raw)},"layers":layers}


def audit_results(output):
    """Read already-created runner results only. Never launch any executable."""
    prepared=json.loads((output/"prepare-report.json").read_text(encoding="utf-8"))
    if prepared["originalWholeShaderUnchanged"] or not prepared["copiedInstructionBytesIdentical"]:
        raise ValueError("Invalid source-slice provenance")
    pixel=Path(prepared["sliceShader"]).read_bytes()
    if sha(pixel)!=prepared["sliceSHA256"]: raise ValueError("Prepared slice was modified")
    rows=[];missing=[];observations=[];all_passed=True
    for case in prepared["cases"]:
        path=Path(case["job"]); jobbytes=path.read_bytes();job=json.loads(jobbytes)
        resultpath=Path(job["Output"])/"replay-report.json"
        if not resultpath.is_file(): missing.append(str(resultpath));continue
        result=json.loads(resultpath.read_text(encoding="utf-8"));errors=[]
        def need(condition,message):
            if not condition: errors.append(message)
        need(result.get("schema")=="endfield-native-dxbc-replay-v1","Unexpected replay schema")
        need(result.get("passed") is True and result.get("drawCount")==1,"Runner did not complete one successful draw")
        need(result.get("varyingSignatureValidated") is True,"Varying signature validation missing")
        need(str(result.get("inputSha256","")).lower()==sha(jobbytes),"Executed input JSON differs from frozen job")
        need(str(result.get("pixelShader",{}).get("sha256","")).lower()==prepared["sliceSHA256"],"Executed PS differs from slice")
        need(str(result.get("vertexShader",{}).get("sha256","")).lower()==case["vertexSHA256"],"Executed VS differs from frozen input adapter")
        actual_constants=result.get("constants",[])
        need(len(actual_constants)==1 and actual_constants[0].get("Slot")==6 and actual_constants[0].get("Stage")=="PS"
            and actual_constants[0].get("bytes")==528 and str(actual_constants[0].get("sha256","")).lower()==case["constantSHA256"],"PS cb6 byte upload differs")
        targets=result.get("renderTargets",[])
        if len(targets)!=1: errors.append("Expected exactly one target")
        else:
            target=targets[0]
            need(target.get("width")==4 and target.get("height")==4 and target.get("format")=="R32G32B32A32_Float","Target extent/format differs")
            rawpath=Path(target.get("path",""))
            if not rawpath.is_file(): errors.append("Raw target is missing")
            else:
                raw=rawpath.read_bytes();need(len(raw)==256,"Expected 16 RGBAFloat texels, 256 bytes")
                need(sha(raw)==str(target.get("sha256","")).lower(),"Raw target hash differs")
                if len(raw)==256:
                    values=struct.unpack("<64f",raw);need(all(math.isfinite(x) for x in values),"Nonfinite target")
                    texels=[values[i:i+4] for i in range(0,64,4)]
                    need(all(raw[i:i+16]==raw[:16] for i in range(0,256,16)),"Constant-input fixture is not constant over all 16 texels")
                    rgba=texels[0];need(rgba[3]==f32(case["layer"]),"VS layer does not match readback A")
                    # This checks the final MAD using measured jitter B; no CPU
                    # trigonometry or expected random value is introduced.
                    expected=[f32(f32(x)*f32(case["direction"])+rgba[2]) for x in case["flow"]]
                    need(max(abs(rgba[i]-expected[i]) for i in range(2))<=2e-7,"Final flow MAD disagrees with measured jitter")
                    need(abs(rgba[2])<=abs(f32(case["noise"])*f32(.05))+1e-7,"Jitter is outside signed Noise*.05 bounds")
                    if case["noise"]==0: need(rgba[2]==0,"Noise-zero control produced nonzero jitter")
                    observations.append(dict(case,rgba=list(rgba)))
        all_passed=all_passed and not errors
        rows.append({"job":str(path),"passed":not errors,"errors":errors,"runnerReportedWholePixelUnchanged":result.get("originalPixelShaderUnchanged"),
            "wholeOriginalPSParityClaimed":False})
    audit={"schema":"endfield-fur-noise-slice-result-audit-v1","complete":not missing,"passed":not missing and all_passed,
        "expectedCases":len(prepared["cases"]),"completedCases":len(rows),"missing":missing,"rows":rows,
        "observations":observations,"originalWholeShaderUnchanged":False,"productionComparisonPerformed":False,
        "scope":"Offline integrity/ABI/constant-control audit of previously executed original-token PS slice results. Native sincos/frc observations are retained, never replaced by CPU trigonometry. Not whole original PS, production hash equivalence, sampler, raster or image parity."}
    (output/"result-audit.json").write_text(json.dumps(audit,indent=2)+"\n",encoding="utf-8")
    return audit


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
    donor = compile_shader(donor_source)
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
    cases = []; vertex_cache={}; abi_rows=[]
    provenance=source_layer_provenance()
    # Retain all original 63 synthetic stress controls. The additional 60
    # controls use exact authored i/19 bits (20 layers), not the old i/18 grid.
    layer_controls=[("synthetic-stress",value) for value in [i/18 for i in range(19)]+[.123,.9999]]
    layer_controls += [("source-ardelia-uv1",item["value"]) for item in provenance["layers"]]
    for category,raw_layer in layer_controls:
        layer=f32(raw_layer);layer_bits=f32_bits(layer)
        for noise,direction in [(0,1),(1,1),(.35,.23)]:
            label = (f"layer-{raw_layer:.9g}-noise-{noise}-dir-{direction}" if category=="synthetic-stress"
                else f"source-ardelia-layer-f32-{layer_bits}-noise-{noise}-dir-{direction}")
            flow = [.17,-.26]
            cb = [0.]*132; cb[14*4+1]=direction;cb[14*4+2]=noise
            vertex = f"""struct V {{float4 p:SV_Position;float4 data:TEXCOORD0;}};
V VSMain(uint id:SV_VertexID){{V o;float2 p=float2((id<<1)&2,id&2);o.p=float4(p*float2(2,-2)+float2(-1,1),0,1);o.data=float4({flow[0]},{flow[1]},{layer:.17g},0);return o;}}"""
            vertex_path=output/(f"vertex-layer-f32-{layer_bits}.dxbc")
            if layer_bits not in vertex_cache:
                vertex_bytes=compile_shader(vertex,"VSMain","vs_5_0",0x8800,"ReplayVS.hlsl")
                vertex_cache[layer_bits]=vertex_bytes;vertex_path.write_bytes(vertex_bytes)
                vertex_path.with_suffix(".hlsl").write_text(vertex,encoding="utf-8")
                abi_rows.append({"layer":layer,"layerFloat32Bits":layer_bits,"vertexSHA256":sha(vertex_bytes),**validate_abi(vertex_bytes,shader)})
            vertex_bytes=vertex_cache[layer_bits]
            cbbytes=struct.pack("<132f",*cb); cbpath=output/f"cb6-noise-{noise}-dir-{direction}.raw";cbpath.write_bytes(cbbytes)
            if len(cbbytes)!=528 or struct.unpack_from("<2f",cbbytes,228)!=(f32(direction),f32(noise)):
                raise ValueError("CB6 raw byte ABI differs from selected source declaration/rows")
            job = {"Label":label,"Output":str(output/"executions"/label),"PixelShader":str(path),
                "PixelSha256":sha(shader).upper(),"VertexShader":str(vertex_path),"VertexSha256":sha(vertex_bytes).upper(),"Width":4,"Height":4,
                "TargetFormat":"R32G32B32A32_Float","RenderTargets":1,"Constants":[{"Slot":6,"Stage":"PS","RawPath":str(cbpath)}],
                "Samplers":[{"Slot":0,"State":"PointClamp"}],
                "Boundary":"MODIFIED CONTROLLED PS SLICE, NOT UNCHANGED WHOLE ORIGINAL PS. Eight exact source SHEX instructions copied byte-for-byte; controlled MOV inputs/output. RG=flow*DirEnable+jitter; B=jitter; A=layer. Fixture category="+category+"; source category uses SHA-locked authored UV1 layer bits, while flow/Noise are still controlled inputs, not captured raster replay. The legacy runner originalPixelShaderUnchanged flag only means it loaded a frozen file and MUST NOT be interpreted as whole-source parity."}
            jobpath=output/(label+".json");jobpath.write_text(json.dumps(job,indent=2)+"\n",encoding="utf-8")
            cases.append({"job":str(jobpath),"layer":layer,"noise":noise,"direction":direction,"flow":flow,
                "fixtureCategory":category,"layerFloat32Bits":layer_bits,
                "vertexSHA256":sha(vertex_bytes),"constantSHA256":sha(cbbytes)})
    category_counts=dict(Counter(case["fixtureCategory"] for case in cases))
    if category_counts!={"synthetic-stress":63,"source-ardelia-uv1":60} or len(cases)!=123:
        raise ValueError("Noise fixture category counts differ")
    runner_source=RUNNER.parent.parent/"runner-src/Program.cs"
    tool_source=Path("D:/ZMD_unpack/tools/EndfieldNativeShaderReplay/Program.cs")
    runner_files=[RUNNER,RUNNER.with_suffix(".dll"),runner_source]
    runner_identity=[{"path":str(item),"sha256":sha(item.read_bytes())} for item in runner_files]
    if runner_source.read_bytes()!=tool_source.read_bytes(): raise ValueError("Inspected runner source differs from tool source")
    report={"schema":"endfield-fur-noise-native-token-slice-v1","prepared":True,"gpuExecuted":False,
        "originalWholeShaderUnchanged":False,"sourcePS":str(source_path),"sourcePS_SHA256":SOURCE_SHA,
        "sourceByteStart":first_byte,"sourceByteEndExclusive":last_byte,"originalInstructionCount":len(selected),
        "originalSliceBytes":len(source_slice),"originalSliceSHA256":sha(source_slice),"sourceInstructions":selected_text,
        "copiedInstructionBytesIdentical":True,"microsoftOfflineContainerValidationPassed":True,
        "sliceShader":str(path),"sliceSHA256":sha(shader),"runner":str(RUNNER),"runnerIdentity":runner_identity,"cases":cases,
        "sourceLayerProvenance":provenance,"fixtureCategoryCounts":category_counts,
        "offlineABI":{"passed":True,"compiledVertexCount":len(vertex_cache),"rules":abi_rows,"constantBytes":528,
            "constantRegister":6,"directionByteOffset":228,"noiseByteOffset":232,"renderTargetFormat":"R32G32B32A32_Float",
            "expectedRawTargetBytes":256,"runnerSourceEqualsToolSource":True,"runtimeCompilationNeeded":False,
            "sourcePackedInputSemantics":"Original full PS packs TEXCOORD0.xy and TEXCOORD4.zw into v1. The controlled signature instead injects TEXCOORD0.xyzw into that same hardware v1; only the eight arithmetic instruction bytes are retained, not the original varying semantic producer.",
            "note":"Frozen VS bytes are precompiled with the same strictness/optimization flags as NativeShaderReplay. ISGN/OSGN rule mirrors its register/semantic/component/mask validation. D3DCreatePixelShader is deliberately not called offline and still must pass during later authorized execution."},
        "scope":"Ready for later serialized D3D11 hardware PS execution. Original sincos/frc chain token bytes are preserved; no GPU jitter expected values are manufactured by CPU math.sin or a second HLSL expression. This preparer creates no GPU device and never invokes the runner. Input stages and whole-shader/image parity remain outside this experiment."}
    (output/"prepare-report.json").write_text(json.dumps(report,indent=2)+"\n",encoding="utf-8")
    return report


if __name__ == "__main__":
    parser=argparse.ArgumentParser(description=__doc__); parser.add_argument("--output",type=Path,default=OUTPUT)
    parser.add_argument("--audit-results",action="store_true",help="Read existing replay reports/raw output only; never execute GPU jobs")
    args=parser.parse_args()
    if args.audit_results:
        report=audit_results(args.output)
        print(json.dumps({key:report[key] for key in ("complete","passed","expectedCases","completedCases")},indent=2))
        raise SystemExit(0 if report["passed"] else 1)
    report=run(args.output)
    print(json.dumps({key:report[key] for key in ("prepared","gpuExecuted","sourceByteStart","sourceByteEndExclusive",
        "originalInstructionCount","originalSliceBytes","copiedInstructionBytesIdentical","microsoftOfflineContainerValidationPassed","sliceSHA256")},indent=2))

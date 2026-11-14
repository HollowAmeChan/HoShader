"""Prepare original 061736 DoF controls without Unity/game/capture interaction.

Phase one is intentionally the first four observed kernels only. Production
compute generation is a separate explicit switch; ordinary preparation pins it.
"""
import argparse
import copy
import hashlib
import json
import math
import pathlib
import re
import struct
import subprocess
import sys
import uuid

TESTS = pathlib.Path(__file__).resolve().parents[1]
PACKAGE = TESTS.parent.parent / "ZMD_URP"
SOURCE = TESTS / "Research" / "Live061736CameraLight_20261115"
R16 = TESTS / "Research" / "DoFOracleR16"
COMPUTE = PACKAGE / "Runtime" / "Shaders" / "EndfieldNativeDepthOfField.compute"
KERNELS = ["CircleDoFComputeCoC", "CircleDoFDownsample", "CircleDoFTileCoC", "CircleDoFBlurTileCoC"]
OWNERS = [['_SceneDepthTexture'], ['_DepthOfFieldCoCTexture', '_SceneColorTexture'], ['_DepthOfFieldDownCoCTexture'], ['_DepthOfFieldTileCoCTexture']]
FORMATS = {"R16_FLOAT": "R16_Float", "R11G11B10_FLOAT": "R11G11B10_Float", "R16G16B16A16_FLOAT": "R16G16B16A16_Float"}
BPP = {"R16_Float": 2, "R11G11B10_Float": 4, "R16G16B16A16_Float": 8, "R32G32B32A32_Float": 16}
BOUNDARY = "Controlled offline textures and explicit sampler policies. No captured game pixels, no recovered original sampler creation descriptors. Dimensions adapted to exact 8x8 dispatch; no new bounds logic."


def sha(raw):
    return hashlib.sha256(raw).hexdigest().upper()


def proof(path):
    path = path.resolve()
    raw = path.read_bytes()
    return {"path": str(path), "sha256": sha(raw), "bytes": len(raw)}


def save(path, raw):
    assert not path.exists(), path
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(raw)
    return proof(path)


def save_json(path, value):
    return save(path, json.dumps(value, indent=2, ensure_ascii=False).encode("utf-8"))


def captured_cb(cb):
    raw = b"".join(struct.pack("<4I", *r["uint32"]) for r in cb["sourceLayoutRegisters"])
    assert len(raw) == cb["sourceLayoutBytes"] and sha(raw) == cb["sourceLayoutSha256"]
    return raw


def generate_compute(dispatches):
    assert not COMPUTE.exists(), "Production compute already exists; do not silently regenerate it."
    header = """// Original user061736 low-quality R11 DoF compute route, phase one (events107-110).
// Recovered arithmetic/CB/registers/8x8 thread IDs are retained verbatim.
// Only entry-point names and sampler symbol transport differ from ExactSymbolCS.
// Each original sampler aliases a texture-owned Unity sampler. Callers must set
// explicit filter/wrap/aniso state on the named owner; raw IDs84/85 do not prove
// original state descriptors. No implicit feature integration or extra guard.
// All declared UAV formats and any history provenance are caller contracts.
// Compilation is not numerical or original game-frame acceptance.
#pragma target 5.0
#pragma only_renderers d3d11
"""
    chunks, records = [], []
    for index, dispatch in enumerate(dispatches):
        kernel = dispatch["kernel"]
        macro = "ENDFIELD_NATIVE_DOF_" + str(dispatch["event"])
        header += f"#pragma kernel {kernel} {macro}\n"
        path = next((SOURCE / "dof-selected-ExactSymbolCS").glob(kernel + "_11*.hlsl"))
        original = path.read_text(encoding="utf-8")
        changed = original.replace("void main(SPIRV_Cross_Input stage_input)", f"void {kernel}(SPIRV_Cross_Input stage_input)")
        transport = []
        for match in re.finditer(r"SamplerState (EndfieldSamplerState\d+_Register(\d+)) : register\(s\d+\);", original):
            symbol, slot = match.group(1), int(match.group(2))
            owner = OWNERS[index][slot]
            declaration = f"SamplerState sampler{owner} : register(s{slot});\n#define {symbol} sampler{owner}"
            changed = changed.replace(match.group(0), declaration)
            transport.append({"slot": slot, "originalSymbol": symbol, "unitySymbol": "sampler" + owner, "ownerTexture": owner})
        # Prove that the complete body is unchanged after reversing transport.
        reversed_source = changed.replace(f"void {kernel}(SPIRV_Cross_Input stage_input)", "void main(SPIRV_Cross_Input stage_input)")
        for item in transport:
            declaration = f"SamplerState {item['unitySymbol']} : register(s{item['slot']});\n#define {item['originalSymbol']} {item['unitySymbol']}"
            reversed_source = reversed_source.replace(declaration, f"SamplerState {item['originalSymbol']} : register(s{item['slot']});")
        assert reversed_source == original
        chunks.append(f"\n#if defined({macro})\n\n{changed}\n#endif // {macro}\n")
        records.append({"event": dispatch["event"], "kernel": kernel, "exactSource": proof(path), "originalDxbcSha256": dispatch["originalCodeSha256"], "samplerTransport": transport, "arithmeticRoundtripUnchanged": True})
    save(COMPUTE, (header + "".join(chunks)).encode("utf-8"))
    save(COMPUTE.with_suffix(".compute.meta"), ("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\nComputeShaderImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n").encode())
    return records


def verify_transport(dispatches):
    production = COMPUTE.read_text(encoding="utf-8")
    records = []
    for index, dispatch in enumerate(dispatches):
        kernel, macro = dispatch["kernel"], "ENDFIELD_NATIVE_DOF_" + str(dispatch["event"])
        marker, end = f"#if defined({macro})\n\n", f"\n#endif // {macro}\n"
        assert production.count(marker) == 1 and production.count(end) == 1
        body = production.split(marker)[1].split(end)[0]
        path = next((SOURCE / "dof-selected-ExactSymbolCS").glob(kernel + "_11*.hlsl"))
        original = path.read_text(encoding="utf-8")
        reversed_source = body.replace(f"void {kernel}(SPIRV_Cross_Input stage_input)", "void main(SPIRV_Cross_Input stage_input)")
        transports = []
        for match in re.finditer(r"SamplerState (EndfieldSamplerState\d+_Register(\d+)) : register\(s\d+\);", original):
            symbol, slot = match.group(1), int(match.group(2))
            owner = OWNERS[index][slot]
            alias = f"SamplerState sampler{owner} : register(s{slot});\n#define {symbol} sampler{owner}"
            assert reversed_source.count(alias) == 1
            reversed_source = reversed_source.replace(alias, match.group(0))
            transports.append({"slot": slot, "originalSymbol": symbol, "ownerTexture": owner})
        assert reversed_source == original, "Production source differs beyond reversible entry/sampler transport"
        records.append({"event": dispatch["event"], "kernel": kernel, "exactSource": proof(path), "originalDxbcSha256": dispatch["originalCodeSha256"], "samplerTransport": transports, "arithmeticRoundtripUnchanged": True})
    return records


def pattern(format_name, width, height, kind, near, localized=False):
    data = bytearray()
    for y in range(height):
        for x in range(width):
            if format_name == "R11G11B10_Float":
                r, g, b = (15 << 6) | ((x * 7 + y * 3) % 64), (16 << 6) | ((x + y * 5) % 64), (14 << 5) | ((x + y * 11) % 32)
                if (x * 3 + y * 5) % 113 == 0:
                    r = (18 << 6) | (r & 63)
                if kind == "history":
                    r, g, b = (14 << 6) | ((y * 13 + x) % 64), (15 << 6) | ((x * 11 + y) % 64), (16 << 5) | ((x * 3 + y) % 32)
                data += struct.pack("<I", r | (g << 11) | (b << 22))
            elif format_name == "R16_Float":
                value = (((x * 11 + y * 7) % 53) - (26 if near else 0)) / 64
                data += struct.pack("<e", value)
            else:
                if kind == "depth":
                    eye = [0.11, 1.5, 3, 5, 8, 9, 10, 13.125, 14, 18, 20, 25, 49][(x // 5 + y // 3) % 13]
                    if localized:
                        eye = [1.5, 3, 5][(x // 8 + y // 5) % 3] if x < 40 and y < 40 else [10, 14, 18, 25, 49][(x // 7 + y // 11) % 5]
                    # Captured reverse-Z constants, rounded to float32 at upload.
                    z, w = struct.unpack("<2f", struct.pack("<2f", 9.979999542236328, 0.019999999552965164))
                    value = (1 / eye - w) / z
                    pixel = (value, 0, 0, 1)
                elif kind == "motion":
                    pixel = (.5 + ((x % 7) - 3) / 1024, .5 + ((y % 5) - 2) / 1024, 0, 1)
                else:
                    raise ValueError(kind)
                data += struct.pack("<4f", *pixel)
    return bytes(data)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=pathlib.Path, required=True)
    parser.add_argument("--generate-compute", action="store_true")
    args = parser.parse_args()
    out = args.output.resolve()
    assert not out.exists(), "Fresh research output required"
    out.mkdir(parents=True)
    preparation_script = save(out / "preparation-script.py", pathlib.Path(__file__).read_bytes())
    bindings = json.loads((SOURCE / "dof-live-bindings.json").read_text(encoding="utf-8"))
    dispatches = bindings["dispatches"][:4]
    assert [e["kernel"] for e in dispatches] == KERNELS
    if args.generate_compute:
        generate_compute(dispatches)
    assert COMPUTE.exists()
    generation = verify_transport(dispatches)
    save_json(out / "production-transport-proof.json", {"production": proof(COMPUTE), "kernels": generation})
    runner = R16 / "Binary-v3" / "EndfieldNativeComputeReplay.exe"
    assert proof(R16 / "Binary-v3" / "EndfieldNativeComputeReplay.dll")["sha256"] == "216FDE982E24F3191EC1DD045BE377EA01BA45FF973C077020479ABE529FA85B"
    build_identity = R16 / "tool-build-identity-indexabletemps-v3.json"
    cases, chains, resources, source_cbs = [], [], {}, []
    for near, width, height, localized in [(False, 128, 64, False), (True, 64, 128, False), (True, 256, 128, True)]:
        for policy in ["PointClamp", "LinearClamp"]:
            label = ("localized-near-island" if localized else "controlled-near-far" if near else "captured-focal-params") + "-s0" + policy
            case_dir = out / label
            case_dir.mkdir()
            down, tile = (width // 2, height // 2), (width // 8, height // 8)
            def texture(name, fmt, extent, kind):
                raw = pattern(fmt, *extent, kind, near, localized)
                file = save(case_dir / (name + ".raw"), raw)
                return {**file, "width": extent[0], "height": extent[1], "format": fmt, "rowPitch": extent[0] * BPP[fmt]}
            resources = {
                "_SceneDepthTexture": texture("depth-rgba32-controlled-standin", "R32G32B32A32_Float", (width, height), "depth"),
                "_SceneColorTexture": texture("scene-r11", "R11G11B10_Float", (width, height), "scene"),
                "_DepthOfFieldDownMotionVectorTexture": texture("motion-rgba32-controlled-standin", "R32G32B32A32_Float", (width, height), "motion"),
                "_DepthOfFieldDownPreviousSceneColorTexture": texture("history-scene-r11", "R11G11B10_Float", down, "history"),
                "_DepthOfFieldPreviousDownCoCTexture": texture("history-coc-r16", "R16_Float", down, "history")}
            resources["_DepthOfFieldWaterDepthTexture"] = resources["_SceneDepthTexture"]
            chain_names = []
            for index, event in enumerate(dispatches):
                name = label + "-" + str(event["event"])
                stage_dir = case_dir / str(event["event"])
                stage_dir.mkdir()
                cb_inputs, cb_test = [], []
                for cb in event["constantBuffers"]:
                    original = captured_cb(cb)
                    source_path = out / "captured-source-cb" / (cb["sourceLayoutSha256"] + ".raw")
                    if not source_path.exists():
                        source_cbs.append(save(source_path, original))
                    raw = bytearray(original[:cb["bytecodeDeclaredBytes"]])
                    modifications = []
                    def replace(offset, values, reason):
                        if offset + 16 <= len(raw):
                            previous = bytes(raw[offset:offset + 16])
                            replacement = struct.pack("<4f", *values)
                            raw[offset:offset + 16] = replacement
                            modifications.append({"byteOffset": offset, "reason": reason, "originalBits": list(struct.unpack("<4I", previous)), "controlledBits": list(struct.unpack("<4I", replacement))})
                    if cb["name"] == "ShaderVariablesGlobal":
                        replace(0, (width, height, 1 / width, 1 / height), "Controlled full-resolution extent only")
                    else:
                        replace(64, (*down, 1 / down[0], 1 / down[1]), "Controlled half-resolution extent only")
                        replace(80, (*tile, 1 / tile[0], 1 / tile[1]), "Controlled tile-resolution extent only")
                        if near:
                            replace(16, (2, 6, 1.5, 0), "Additional explicitly synthetic nonzero-near coverage; not captured focal parameters")
                    file = save(stage_dir / f"b{cb['slot']}.raw", raw)
                    cb_inputs.append({"slot": cb["slot"], "path": file["path"], "sha256": file["sha256"]})
                    cb_test.append({**file, "slot": cb["slot"], "name": f"CB{cb['slot']}UBO", "capturedSource": proof(source_path), "modifications": modifications})
                textures, texture_test = [], []
                for srv in event["srvs"]:
                    resource = resources[srv["name"]]
                    textures.append({"slot": srv["slot"], **{k: resource[k] for k in ["path", "sha256", "format", "width", "height", "rowPitch"]}})
                    texture_test.append({**resource, "slot": srv["slot"], "name": srv["name"], "samplerState": "LinearClamp" if srv["name"] == "_SceneColorTexture" else policy,
                        "capturedResourceFormat": srv["descriptor"]["fields"]["format"],
                        "controlledFormatStandin": srv["name"] in ["_SceneDepthTexture", "_DepthOfFieldWaterDepthTexture", "_DepthOfFieldDownMotionVectorTexture"]})
                extent = (width, height) if index == 0 else down if index == 1 else tile
                outputs = [{"slot": u["slot"], "width": extent[0], "height": extent[1], "format": FORMATS[u["descriptor"]["fields"]["format"]], "initialization": "NaN"} for u in event["uavs"]]
                samplers = [{"slot": slot, "state": policy if slot == 0 else "LinearClamp"} for slot in range(len(OWNERS[index]))]
                program = SOURCE / "dof-compute-raw" / "CircleDepthOfFieldCS_6150276962954174991" / (event["originalCodeSha256"] + ".dxbc")
                assert proof(program)["sha256"] == event["originalCodeSha256"]
                manifest = {"schema": "endfield-native-compute-input-v1", "label": name, "provenance": BOUNDARY + " " + label,
                    "output": str(stage_dir / "oracle"), "shader": {k: proof(program)[k] for k in ["path", "sha256"]}, "constants": cb_inputs,
                    "textures": textures, "samplers": samplers, "outputs": outputs, "dispatch": {"x": extent[0] // 8, "y": extent[1] // 8, "z": 1}}
                input_file = save_json(stage_dir / "input.json", manifest)
                completed = subprocess.run([str(runner), input_file["path"]], capture_output=True, encoding="utf-8")
                save(stage_dir / "oracle-stdout.json", completed.stdout.encode())
                oracle_path = stage_dir / "oracle" / "compute-replay-report.json"
                oracle = json.loads(oracle_path.read_text(encoding="utf-8"))
                assert completed.returncode == 0 and oracle["passed"] and oracle["allOutputsFinite"], (name, oracle.get("error"))
                assert oracle["originalComputeShaderUnchanged"] and oracle["dispatchCount"] == 1
                expected = []
                for out_input, uav in zip(outputs, event["uavs"]):
                    result = next(r for r in oracle["outputs"] if r["slot"] == uav["slot"])
                    raw_file, decoded_file = proof(pathlib.Path(result["rawPath"])), proof(pathlib.Path(result["decodedPath"]))
                    assert raw_file["sha256"] == result["rawSha256"] and decoded_file["sha256"] == result["decodedSha256"]
                    expected.append({**out_input, "name": uav["name"], "expectedRaw": raw_file, "expectedDecoded": decoded_file})
                    resource = {**raw_file, "width": extent[0], "height": extent[1], "format": out_input["format"], "rowPitch": extent[0] * BPP[out_input["format"]]}
                    resource_name = {"_DepthOfFieldCoCRWTexture": "_DepthOfFieldCoCTexture", "_DepthOfFieldDownCoCRWTexture": "_DepthOfFieldDownCoCTexture", "_DepthOfFieldTileCoCRWTexture": "_DepthOfFieldTileCoCTexture", "_DepthOfFieldBlurTileCoCRWTexture": "_DepthOfFieldBlurTileCoCTexture", "_DepthOfFieldDownSceneColorRWTexture": "_DepthOfFieldDownSceneColorTexture"}[uav["name"]]
                    resources[resource_name] = resource
                    if localized and index >= 2:
                        assert out_input["format"] == "R16_Float"
                        distinct = set(v[0] for v in struct.iter_unpack("<e", pathlib.Path(raw_file["path"]).read_bytes()))
                        assert len(distinct) >= 3 and min(distinct) == 0 and max(distinct) > 0, "Localized tile/blur control is spatially trivial"
                cases.append({"name": name, "kernel": event["kernel"], "event": event["event"], "coverage": label, "boundary": BOUNDARY,
                    "shader": proof(program), "originalInput": input_file, "originalReport": proof(oracle_path), "constants": cb_test, "textures": texture_test,
                    "samplers": [{**s, "ownerTexture": OWNERS[index][s["slot"]]} for s in samplers], "outputs": expected,
                    "dispatch": manifest["dispatch"], "threadGroup": [8, 8, 1]})
                chain_names.append(name)
            chains.append({"name": label, "stages": chain_names, "originalOutputPixelsTransferredExactlyBetweenStages": True,
                "originalGamePixels": False, "fullSize": [width, height], "downSize": list(down), "tileSize": list(tile)})
    manifest = {"schema": "endfield-native-dof-controls-v1", "boundary": BOUNDARY, "rowOrder": "x-fast-y0-first-no-transform",
        "originalGameFrame": False, "originalLiveSamplerStateKnown": False, "r16MustMatch": True, "packedR11MustMatch": True,
        "absoluteTolerance": 2e-5, "relativeTolerance": 2e-5, "runner": proof(runner), "runnerAssembly": proof(runner.with_suffix(".dll")),
        "buildIdentity": proof(build_identity), "r16CalibrationRdef": proof(R16 / "CalibrationR16-v3-RDEF" / "r16-calibration-report.json"),
        "r16CalibrationShex": proof(R16 / "CalibrationR16-v3-SHEX" / "r16-calibration-report.json"), "productionCompute": proof(COMPUTE),
        "captureBindingAudit": proof(SOURCE / "dof-live-bindings.json"), "preparationScript": preparation_script,
        "productionGeneration": generation, "capturedSourceCbs": source_cbs, "chains": chains, "cases": cases,
        "deferred": [{"event": 114, "reason": "Original typed-UAV load preserves previous RGB and writes alpha. Existing generic decompiler incorrectly inferred scalar UAV. Meaningful complete-chain replay needs an explicitly seeded UAV-payload contract absent from frozen v1 oracle. Not replaced by invented RGB or zero-filled acceptance."}]}
    final = save_json(out / "dof-controls-manifest.json", manifest)
    print(json.dumps({"manifest": final, "cases": len(cases), "chains": len(chains), "originalDispatches": len(cases), "passed": True, "boundary": BOUNDARY}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())

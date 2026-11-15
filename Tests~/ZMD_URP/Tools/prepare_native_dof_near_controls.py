"""Prepare isolated events112/113; never write the package or Unity project.

Original event111 and first-four fixtures, source, expected payloads and runner
binaries remain frozen. No Unity, GUI, game operation or capture is performed.
"""
from pathlib import Path
import argparse
import copy
import hashlib
import json
import re
import struct
import subprocess
import sys
import uuid

TESTS = Path(__file__).resolve().parents[1]
ROOT = TESTS / "Research" / "NativeDoFControlsNear112113_20261115"
PACKAGE = TESTS.parent.parent / "ZMD_URP"
LIVE = TESTS / "Research" / "Live061736CameraLight_20261115"
VERTICAL = TESTS / "Research" / "NativeDoFControlsVertical111_20261115"
UPSTREAM = VERTICAL / "dof-vertical-controls-manifest.json"
COMPUTE = ROOT / "PreparedSource" / "EndfieldNativeDepthOfFieldNearFilters.compute"
KERNELS = {112: "CircleDoFOneComponentHorizontalFilter", 113: "CircleDoFOneComponentDialteAlphaVertical"}
PROGRAMS = {112: "539725143D2EDA6EB3E26F71F6F4A6C603D4F168A81C8C42BFAB58A7E0D3539E",
            113: "B682A89D60496BECBD0CD3DC711E71B2185B15F8A7E65192510115378C2A0441"}
OWNERS = {112: ["_DepthOfFieldBlurTileCoCTexture", "_DepthOfFieldOneComponentVerticalTexture0"], 113: ["_DepthOfFieldNearTexture"]}
BPP = {"R16_Float": 2, "R11G11B10_Float": 4, "R16G16B16A16_Float": 8}
FORMATS = {"R16_FLOAT": "R16_Float", "R16G16B16A16_FLOAT": "R16G16B16A16_Float"}
BOUNDARY = ("Events112/113 only on unchanged controlled original111/first4 outputs; explicit sampler policies. "
            "No known original sampler creation descriptors or game pixels. No Unity validation, scene scheduling, "
            "event114 seeded-UAV, full11-kernel or game-frame acceptance. Prepared sources remain Research-only.")


def sha(raw):
    return hashlib.sha256(raw).hexdigest().upper()


def proof(path):
    path = Path(path).resolve()
    raw = path.read_bytes()
    return {"path": str(path), "sha256": sha(raw), "bytes": len(raw)}


def read_id(item):
    raw = Path(item["path"]).read_bytes()
    assert sha(raw) == item["sha256"] and len(raw) == item["bytes"], item["path"]
    return raw


def save(path, raw):
    path = path.resolve()
    assert path.is_relative_to(ROOT) and not path.exists(), path
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(raw)
    return proof(path)


def save_json(path, value):
    return save(path, json.dumps(value, indent=2, ensure_ascii=False).encode("utf-8"))


def adapted_source(event):
    kernel = KERNELS[event]
    paths = list((LIVE / "dof-selected-ExactSymbolCS").glob(kernel + "_11*.hlsl"))
    assert len(paths) == 1
    original = paths[0].read_text(encoding="utf-8")
    changed = original.replace("void main(SPIRV_Cross_Input stage_input)", f"void {kernel}(SPIRV_Cross_Input stage_input)")
    assert changed != original
    transport = []
    for match in re.finditer(r"SamplerState (EndfieldSamplerState\d+_Register(\d+)) : register\(s\d+\);", original):
        symbol, slot = match.group(1), int(match.group(2))
        owner = OWNERS[event][slot]
        alias = f"SamplerState sampler{owner} : register(s{slot});\n#define {symbol} sampler{owner}"
        changed = changed.replace(match.group(0), alias)
        transport.append({"slot": slot, "originalSymbol": symbol, "unitySymbol": "sampler" + owner, "ownerTexture": owner})
    assert len(transport) == len(OWNERS[event])
    reverse = changed.replace(f"void {kernel}(SPIRV_Cross_Input stage_input)", "void main(SPIRV_Cross_Input stage_input)")
    for item in transport:
        alias = f"SamplerState {item['unitySymbol']} : register(s{item['slot']});\n#define {item['originalSymbol']} {item['unitySymbol']}"
        reverse = reverse.replace(alias, f"SamplerState {item['originalSymbol']} : register(s{item['slot']});")
    assert reverse == original
    return changed, {"event": event, "kernel": kernel, "exactSource": proof(paths[0]), "originalDxbcSha256": PROGRAMS[event],
                     "samplerTransport": transport, "arithmeticRoundtripUnchanged": True, "lineEndingNormalization": "CRLF-to-LF only"}


def production(generate):
    header = """// Original user061736 events112/113 only; independent Research checkpoint.
// Validated first4 and separately prepared111 compute files remain frozen.
// Recovered arithmetic, constants, registers, bounds and threads remain verbatim.
// Only reversible entry names and texture-owned sampler aliases adapt to Unity.
// Kernel names/orientations follow the original; never transpose by their labels.
// Explicit sampler and exact R16/RGBA16F storage are caller contracts.
// No event114 seeded history, scene integration or full-chain/game-frame acceptance.
#pragma target 5.0
#pragma only_renderers d3d11
#pragma kernel CircleDoFOneComponentHorizontalFilter ENDFIELD_NATIVE_DOF_112
#pragma kernel CircleDoFOneComponentDialteAlphaVertical ENDFIELD_NATIVE_DOF_113
"""
    records, chunks = [], []
    for event in KERNELS:
        body, record = adapted_source(event)
        macro = f"ENDFIELD_NATIVE_DOF_{event}"
        chunks.append(f"\n#if defined({macro})\n\n{body}\n#endif // {macro}\n")
        records.append(record)
    expected = header + "".join(chunks)
    if generate:
        save(COMPUTE, expected.encode("utf-8"))
        save(COMPUTE.with_suffix(".compute.meta"), ("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex + "\nComputeShaderImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n").encode("utf-8"))
    assert COMPUTE.read_text(encoding="utf-8") == expected
    return records


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--generate-compute", action="store_true")
    args = parser.parse_args()
    out = args.output.resolve()
    assert out.is_relative_to(ROOT) and not out.exists(), "Fresh Research-only fixture required"
    out.mkdir(parents=True)
    preparation = save(out / "preparation-script.py", Path(__file__).read_bytes())
    upstream = json.loads(UPSTREAM.read_text(encoding="utf-8-sig"))
    assert proof(UPSTREAM)["sha256"] == "CA473E70D715E3A0E90458A76BD56549C6D2CAA594896618BCBDE139DF6BC1D5"
    assert len(upstream["cases"]) == 6
    first4 = json.loads(read_id(upstream["upstreamManifest"]).decode("utf-8-sig"))
    protected = [proof(UPSTREAM), proof(VERTICAL / "IndependentAudit-v2" / "independent-checkpoint.json"),
                 upstream["productionCompute"], proof(TESTS / "Editor" / "EndfieldNativeDepthOfFieldVerticalChecks.cs"),
                 upstream["upstreamManifest"], upstream["retainedFirst4Compute"], upstream["runner"], upstream["runnerAssembly"]]
    assert protected[1]["sha256"] == "BEA202CEEA9FD05FE8B083D5AF3284A99F256D5F26D101A1FDBCA373179051B2"
    assert protected[2]["sha256"] == "4ABB6A4F23C15204E27BBE31E734C45F3BA57F215DCA9371D7FC5B5866DC8460"
    assert protected[3]["sha256"] == "DBBD11175FD7B77F270CF58ECDA78066052A6F55CCC57FF48E1907DEE698FBB5"
    for item in protected:
        read_id(item)
    for fixture in upstream["cases"]:
        for item in [fixture["shader"], fixture["originalInput"], fixture["originalReport"], *fixture["constants"], *fixture["textures"]]:
            read_id(item)
        for uav in fixture["outputs"]:
            read_id(uav["expectedRaw"]); read_id(uav["expectedDecoded"])
    bindings = json.loads((LIVE / "dof-live-bindings.json").read_text(encoding="utf-8-sig"))
    dispatches = [d for d in bindings["dispatches"] if d["event"] in KERNELS]
    assert [d["event"] for d in dispatches] == [112, 113]
    generation = production(args.generate_compute)
    save_json(out / "production-transport-proof.json", {"production": proof(COMPUTE), "kernels": generation})
    cases, chains = [], []
    for vertical in upstream["cases"]:
        coverage, policy = vertical["coverage"], vertical["coverage"].rsplit("-s0", 1)[1]
        lookup = {c["event"]: c for c in first4["cases"] if c["coverage"] == coverage}
        lookup[111] = vertical
        stages = []
        for event in dispatches:
            number, kernel = event["event"], event["kernel"]
            assert kernel == KERNELS[number] and event["originalCodeSha256"] == PROGRAMS[number]
            folder = out / coverage / str(number)
            folder.mkdir(parents=True)
            old_cb = vertical["constants"][0]
            cb_raw = read_id(old_cb)
            assert len(cb_raw) == event["constantBuffers"][0]["bytecodeDeclaredBytes"] == 80
            cb = {**save(folder / "b0.raw", cb_raw), "slot": 0, "name": "CB0UBO",
                  "capturedSource": copy.deepcopy(old_cb["capturedSource"]), "modifications": copy.deepcopy(old_cb["modifications"])}
            textures = []
            for srv in event["srvs"]:
                producer = srv["producerInSelectedRange"]
                producer_case = lookup[producer["event"]]
                produced = next(o for o in producer_case["outputs"] if o["slot"] == producer["slot"])
                read_id(produced["expectedRaw"])
                textures.append({**produced["expectedRaw"], "name": srv["name"], "slot": srv["slot"], "format": produced["format"],
                                 "width": produced["width"], "height": produced["height"], "rowPitch": produced["width"] * BPP[produced["format"]],
                                 "samplerState": policy if number == 112 and srv["slot"] == 0 else "LinearClamp",
                                 "capturedResourceFormat": srv["descriptor"]["fields"]["format"], "controlledFormatStandin": False,
                                 "producerEvent": producer["event"], "producerSlot": producer["slot"], "producerCase": producer_case["name"]})
            width, height = vertical["outputs"][0]["width"], vertical["outputs"][0]["height"]
            outputs = [{"slot": u["slot"], "width": width, "height": height, "format": FORMATS[u["descriptor"]["fields"]["format"]], "initialization": "NaN"} for u in event["uavs"]]
            samplers = [{"slot": slot, "state": policy if number == 112 and slot == 0 else "LinearClamp"} for slot in range(len(OWNERS[number]))]
            program = proof(LIVE / "dof-compute-raw" / "CircleDepthOfFieldCS_6150276962954174991" / (PROGRAMS[number] + ".dxbc"))
            assert program["sha256"] == PROGRAMS[number]
            name = coverage + "-" + str(number)
            oracle_input = {"schema": "endfield-native-compute-input-v1", "label": name, "provenance": BOUNDARY + " " + coverage,
                            "output": str(folder / "oracle"), "shader": {k: program[k] for k in ("path", "sha256")},
                            "constants": [{k: cb[k] for k in ("slot", "path", "sha256")}],
                            "textures": [{k: t[k] for k in ("slot", "path", "sha256", "format", "width", "height", "rowPitch")} for t in textures],
                            "samplers": samplers, "outputs": outputs, "dispatch": {"x": width // 8, "y": height // 8, "z": 1}}
            input_file = save_json(folder / "input.json", oracle_input)
            completed = subprocess.run([upstream["runner"]["path"], input_file["path"]], capture_output=True, encoding="utf-8")
            save(folder / "oracle-stdout.json", completed.stdout.encode("utf-8"))
            if completed.stderr:
                save(folder / "oracle-stderr.txt", completed.stderr.encode("utf-8"))
            report_path = folder / "oracle" / "compute-replay-report.json"
            report = json.loads(report_path.read_text(encoding="utf-8-sig"))
            assert completed.returncode == 0 and report["passed"] and report["allOutputsFinite"], (name, report.get("error"))
            assert report["originalComputeShaderUnchanged"] and report["dispatchCount"] == 1 and report["shader"]["sha256"] == PROGRAMS[number]
            expected = []
            for descriptor, uav in zip(outputs, event["uavs"]):
                result = next(o for o in report["outputs"] if o["slot"] == uav["slot"])
                raw_file, decoded_file = proof(result["rawPath"]), proof(result["decodedPath"])
                assert raw_file["sha256"] == result["rawSha256"] and decoded_file["sha256"] == result["decodedSha256"]
                if coverage.startswith("localized-near-island"):
                    values = [v[0] for v in struct.iter_unpack("<e", Path(raw_file["path"]).read_bytes())]
                    alpha = values[3::4] if number == 112 else values
                    assert len(set(alpha)) >= 3 and min(alpha) == 0 and 0 < max(alpha) <= 1, "Spatial alpha coverage is trivial"
                expected.append({**descriptor, "name": uav["name"], "expectedRaw": raw_file, "expectedDecoded": decoded_file})
            fixture = {"name": name, "kernel": kernel, "event": number, "coverage": coverage, "boundary": BOUNDARY,
                       "shader": program, "originalInput": input_file, "originalReport": proof(report_path), "constants": [cb], "textures": textures,
                       "samplers": [{**s, "ownerTexture": OWNERS[number][s["slot"]]} for s in samplers], "outputs": expected,
                       "dispatch": oracle_input["dispatch"], "threadGroup": [8, 8, 1]}
            cases.append(fixture); lookup[number] = fixture; stages.append(name)
        chains.append({"name": coverage, "upstreamVerticalCase": vertical["name"], "stages": stages,
                       "originalOutputPixelsTransferredExactlyBetweenStages": True, "originalGamePixels": False, "downSize": [width, height]})
    for item in protected:
        read_id(item)
    manifest = {"schema": "endfield-native-dof-nearfilters-controls-v1", "boundary": BOUNDARY, "rowOrder": "x-fast-y0-first-no-transform",
                "originalGameFrame": False, "originalLiveSamplerStateKnown": False, "r16MustMatch": True, "packedR11MustMatch": True,
                "absoluteTolerance": 2e-5, "relativeTolerance": 2e-5,
                **{k: upstream[k] for k in ("runner", "runnerAssembly", "buildIdentity", "r16CalibrationRdef", "r16CalibrationShex", "captureBindingAudit")},
                "productionCompute": proof(COMPUTE), "preparationScript": preparation, "productionGeneration": generation,
                "upstreamManifest": proof(UPSTREAM), "upstreamAudit": protected[1], "retainedVerticalCompute": protected[2], "retainedVerticalChecker": protected[3],
                "first4Manifest": upstream["upstreamManifest"], "retainedFirst4Compute": upstream["retainedFirst4Compute"],
                "protectedInputsUnchanged": protected, "chains": chains, "cases": cases,
                "deferred": [{"event": 114, "reason": "Requires separately calibrated seeded float4 typed-UAV history from112 RGB and113 alpha. No Zero/NaN invented-history bypass."}]}
    final = save_json(out / "dof-nearfilters-controls-manifest.json", manifest)
    print(json.dumps({"passed": True, "manifest": final, "originalDispatches": len(cases), "cases": len(cases), "newUnityValidationPerformed": False, "packageOrProjectWritten": False, "boundary": BOUNDARY}, indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())

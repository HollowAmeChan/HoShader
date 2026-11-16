"""Stage exact original VFX input contracts under the sole ignored project.

Only the five observed ForwardOnly pairs (2149/2152/2155/2159/2182) are ported.
Screen UV and second-disturb active branches fail closed, without fallback assets.
"""
from __future__ import annotations
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import struct


def read(path): return json.loads(path.read_text(encoding="utf-8-sig"))
def sha(data): return hashlib.sha256(data).hexdigest().upper()
def linear(v):
    # Unity's native material color conversion preserves the extended HDR
    # branch pow(v,2.2) above one; extending the sRGB 2.4 segment is different.
    return v / 12.92 if v <= .04045 else ((v + .055) / 1.055) ** 2.4 if v < 1 else v ** 2.2


def main():
    p = argparse.ArgumentParser(description=__doc__)
    for name in ["materials", "shader", "program-pairs", "capture-audit", "texture-headers", "texture-payloads", "output"]:
        p.add_argument("--" + name, type=Path, required=True)
    a = p.parse_args()
    repo = Path(__file__).resolve().parents[2]
    allowed = (repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal").resolve()
    for parent in [a.output, *a.output.parents]:
        if parent.exists() and (parent.is_symlink() or parent.is_junction()): p.error("Refuse linked output ancestor.")
    output = a.output.resolve()
    if output == allowed or not output.is_relative_to(allowed): p.error("Require the sole ignored project's local assets.")
    evidence, shader, pairs, headers, payloads = [read(v) for v in [a.materials, a.shader, a.program_pairs, a.texture_headers, a.texture_payloads]]
    if evidence["schema"] != "endfield-fx-material-evidence-v1" or shader["m_Name"] != "HGRP/Effect/VFXBaseV2":
        p.error("Require complete original VFXBaseV2 materials and shader metadata.")
    if payloads["failures"]: p.error("Original GPU payload export has failures.")
    variants = {tuple(k for k in x["keywords"] if k not in ["HG_ENABLE_MV", "SRP_INSTANCING_ON"]): x
                for x in pairs["variants"] if x["nativeEntry"] in [2149, 2152, 2155, 2159, 2182]}
    expected_variants = {(): (2149, 698), ("_SAMPLE_TEX0",): (2152, 701),
                         ("_SAMPLE_TEX0", "_SAMPLE_TEX1"): (2155, 704),
                         ("_SAMPLE_TEX0", "_SAMPLE_TEX1", "_SAMPLE_TEX2"): (2159, 708),
                         ("_SAMPLE_TEX0", "_SAMPLE_TEX1", "_USE_POLARUV", "_USE_SCREENUV"): (2182, 731)}
    if set(variants) != set(expected_variants) or any(not x["captureEvents"] or
            (x["nativeEntry"], x["parameterEntry"]) != expected_variants[k] for k, x in variants.items()):
        p.error("Require all five exact captured VS+PS program pairs.")
    capture = read(a.capture_audit)
    action = next(x for x in capture["actions"] if x["event"] in variants[()]["captureEvents"])
    if action["shaders"]["ps"] != variants[()]["pair"]["pixel"]["runtimeHash"] or action["shaders"]["vs"] != variants[()]["pair"]["vertex"]["runtimeHash"]:
        p.error("Source globals are not associated with the exact captured base program pair.")
    windows = []
    def constants(stage, slot):
        cb = action["constant_buffers"][stage][str(slot)]
        file = next(x for x in cb["artifacts"] if x["path"].endswith(".buf"))
        path = Path(capture["source"]) / file["resolved_target"]
        raw = path.read_bytes()
        if sha(raw).lower() != file["sha256"].lower(): raise ValueError("Captured constant pool integrity mismatch.")
        start, size = cb["first_constant"] * 16, cb["num_constants"] * 16
        window = raw[start:start + size]
        if len(window) != size: raise ValueError("Truncated original constant window.")
        windows.append({"stage": stage, "slot": slot, "pool": str(path), "poolSha256": sha(raw),
                        "byteOffset": start, "byteLength": size, "windowSha256": sha(window)})
        return lambda row: list(struct.unpack_from("<4f", window, row * 16))
    global_row, object_row = constants("ps", 1), constants("vs", 3)
    context = {"event": action["event"], "globalMipBias": global_row(26)[0], "exposureReciprocal": global_row(27)[1],
               "vfxTime": global_row(105)[3], "lodFade": object_row(4), "instanceColorSubtract": object_row(13),
               "timeControls": object_row(14), "windows": windows}
    properties = {x["m_Name"]: x for x in shader["m_PropInfo"]["m_Props"]}
    texture_headers = {(x["cab"], str(x["path_id"])): x for x in headers["objects"] if x["type"] == "Texture2D"}
    texture_payloads = {(x["sourceCab"], str(x["sourcePathId"])): x for x in payloads["textures"] if x["status"] == "exported"}
    textures, materials = {}, []

    def write(relative, value):
        data = value if isinstance(value, bytes) else (json.dumps(value, ensure_ascii=False, indent=2, allow_nan=False) + "\n").encode("utf-8")
        path = output / relative
        if not path.resolve().is_relative_to(output): raise ValueError("Output path escaped contract root.")
        if path.exists() and path.read_bytes() != data: raise FileExistsError("Preserve differing existing evidence: " + str(path))
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(data)

    for m in evidence["materials"]:
        source = m["serialized"]
        floats = {x["Key"]: x["Value"] for x in source["m_SavedProperties"]["m_Floats"]}
        colors = {x["Key"]: x["Value"] for x in source["m_SavedProperties"]["m_Colors"]}
        envs = {x["Key"]: x["Value"] for x in source["m_SavedProperties"]["m_TexEnvs"]}
        kw = tuple(sorted(source["m_ValidKeywords"]))
        reason, bindings = [], []
        variant = variants.get(kw)
        if variant is None: reason.append("Unported exact keyword combination: " + ",".join(kw))
        required = {"_SurfaceType": 1, "_UseNearCameraFade": 0, "_SyncDisturbWithInkWash": 0,
                    "_OnlyShowAfterInkWash": 0, "_PaintOnVFX": 0, "_IsSceneEffect": 0, "_EnableHoudiniVAT": 0,
                    "_SrcBlend": 1, "_DstBlend": 10, "_AlphaSrcBlend": 1, "_AlphaDstBlend": 10, "_ZWrite": 0,
                    "_StencilComp": 8, "_StencilOp": 0, "_RenderTransparentAfterDOF": 1,
                    "_UseScreenUV": 0, "_UseDisturb2": 0, "_SampleTex1UseWeight1": 0,
                    "_UsePolarUV": 1 if "_USE_POLARUV" in kw else 0}
        if not kw: required.update({"_UseMask": 0, "_UseWeightTex": 0, "_UseDissolve": 0, "_UseDisturb": 0})
        for key, value in required.items():
            if floats.get(key) != value: reason.append(f"Unported {key}={floats.get(key)!r}; require {value}")
        if floats.get("_BlendMode") not in [0, 1]: reason.append("Multiply blend is unported.")
        active_slots = ["_MainTex"] + [f"_SampleTex{i}" for i in range(3) if f"_SAMPLE_TEX{i}" in kw]
        for slot in active_slots:
            uv_weights = colors.get(slot + "UVWeights")
            if uv_weights is None or uv_weights["a"] != 0 or ("_USE_POLARUV" not in kw and uv_weights["b"] != 0):
                reason.append("Unported polar/screen UV weights for " + slot)
            env = envs[slot]
            ptr = env["m_Texture"]
            if ptr["m_PathID"] == 0:
                default = properties[slot]["m_DefTexture"]["m_DefaultName"]
                if default != "white": reason.append("Unverified null texture default for " + slot)
                bindings.append({"name": slot, "identity": "", "defaultWhite": default == "white"})
                continue
            targets = {r["target"]["key"]: r["target"] for r in m["references"]
                       if r["fileId"] == ptr["m_FileID"] and r["pathId"] == str(ptr["m_PathID"]) and r.get("target")}
            if len(targets) != 1:
                reason.append("Unresolved/ambiguous source texture PPtr for " + slot)
                continue
            identity, target = next(iter(targets.items()))
            key = (target["cab"], target["pathId"])
            h, t = texture_headers.get(key), texture_payloads.get(key)
            if h is None or t is None or (h["width"], h["height"], h["mip_count"], h["format"]) != (t["width"], t["height"], t["mipCount"], t["formatId"]):
                reason.append("Original texture identity/header/payload mismatch for " + slot)
                continue
            if t["format"] not in ["BC7", "RGBA32"]:
                reason.append("Unverified GPU texture format " + t["format"])
                continue
            if identity not in textures:
                raw_path = a.texture_payloads.parent / t["relativePath"]
                raw = raw_path.read_bytes()
                if len(raw) != t["bytes"] or sha(raw) != t["sha256"]: raise ValueError("Payload hash mismatch.")
                relative = "RawTextures/" + sha(identity.encode("utf-8"))[:24] + ".bytes"
                write(relative, raw)
                textures[identity] = dict(identity=identity, name=t["name"], relativePath=relative,
                    sha256=t["sha256"], bytes=t["bytes"], width=t["width"], height=t["height"], mipCount=t["mipCount"],
                    format=t["format"], formatId=t["formatId"], sRGB=t["sRGB"], mips=t["mips"],
                    filterMode=h["filter"], anisoLevel=h["aniso"], mipMapBias=h["mip_bias"],
                    wrapModeU=h["wrap_u"], wrapModeV=h["wrap_v"], wrapModeW=h["wrap_w"],
                    headerExactObjectConsumption=h["exact_object_consumption"])
            bindings.append({"name": slot, "identity": identity, "defaultWhite": False})
        vectors = []
        for name, value in colors.items():
            if name not in properties: continue
            data = [value[c] for c in "rgba"]
            if properties[name]["m_Type"] == 0: data[:3] = [linear(v) for v in data[:3]]
            vectors.append({"name": name, "value": data,
                            "sourceGammaValue": [value[c] for c in "rgba"] if properties[name]["m_Type"] == 0 else []})
        for name, value in envs.items():
            vectors.append({"name": name + "_ST", "value": [value["m_Scale"]["x"], value["m_Scale"]["y"], value["m_Offset"]["x"], value["m_Offset"]["y"]]})
        materials.append({"identity": m["identity"]["key"], "name": source["m_Name"], "sourceKeywords": list(kw),
                          "supported": not reason, "reasons": reason, "nativeEntry": variant["nativeEntry"] if variant else -1,
                          "parameterEntry": variant["parameterEntry"] if variant else -1,
                          "renderQueue": source["m_CustomRenderQueue"],
                          "floats": [{"name": k, "value": v} for k, v in floats.items()],
                          "vectors": vectors, "textures": bindings})
    write("effect-material-contracts.json", {"schema": "endfield-original-effect-material-contracts-v1",
          "sourceShader": shader["m_Name"], "sourceBuild": payloads["sourceBuild"],
          "proofs": [{"path": str(v.resolve()), "sha256": sha(v.read_bytes())} for v in [a.materials, a.shader, a.program_pairs, a.capture_audit, a.texture_headers, a.texture_payloads]],
          "programs": list(variants.values()), "capturedContext": context, "materials": materials, "textures": list(textures.values()),
          "boundary": "Source asset values, linearized native Color properties, authored GPU mips. Runtime material curves, particle stream semantics, per-object context and actor attachment still require separate proof; no rendering parity claim."})
    print(json.dumps({"output": str(output), "supported": sum(m["supported"] for m in materials), "rejected": sum(not m["supported"] for m in materials),
                      "textures": len(textures), "reasons": dict(Counter(r for m in materials for r in m["reasons"]))}, ensure_ascii=False))


if __name__ == "__main__": main()

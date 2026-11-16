"""Validate the Seraph hair material override against the extracted source JSON.

The source package exposes the authored material values, while the runtime capture
shows that the native stroke variant is absent.  This check keeps that boundary
explicit instead of silently enabling a shader keyword from a scalar property.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import re
from pathlib import Path


FLOATS = (
    "_AnisotropyIntensity",
    "_AnisotropyRange2",
    "_AnisotropyValue",
    "_AnisotropyValue2",
    "_Cutoff",
    "_LineRange",
    "_LineSaturation",
    "_LineValue",
    "_Metallic",
    "_ReceiveShadows",
)


def digest(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest().upper()


def source_values(path: Path) -> dict:
    data = json.loads(path.read_text(encoding="utf-8"))
    saved = data["m_SavedProperties"]
    floats = {item["Key"]: item["Value"] for item in saved["m_Floats"]}
    colors = {item["Key"]: item["Value"] for item in saved["m_Colors"]}
    textures = {item["Key"]: item["Value"] for item in saved["m_TexEnvs"]}
    line = textures["_LineMap"]
    return {
        "name": data["m_Name"],
        "floats": {key: floats[key] for key in FLOATS},
        "lineMap": {
            "name": line["m_Texture"]["Name"],
            "scale": [line["m_Scale"]["X"], line["m_Scale"]["Y"]],
            "offset": [line["m_Offset"]["X"], line["m_Offset"]["Y"]],
        },
        "anisotropyColor2": colors["_AnisotropyColor2"],
        "authoredStrokeOn": floats["_StrokeOn"],
    }


def unity_values(path: Path) -> dict:
    text = path.read_text(encoding="utf-8")
    def number(key: str) -> float:
        match = re.search(rf"- {re.escape(key)}: ([^\r\n]+)", text)
        if not match:
            raise ValueError(f"missing {key} in {path}")
        return float(match.group(1).strip())

    line = re.search(
        r"- _HairLineMap:\s*\n\s+m_Texture: \{[^\n]+\}\s*\n"
        r"\s+m_Scale: \{x: ([^,]+), y: ([^}]+)\}\s*\n"
        r"\s+m_Offset: \{x: ([^,]+), y: ([^}]+)\}",
        text,
    )
    if not line:
        raise ValueError(f"missing _HairLineMap in {path}")
    color = re.search(
        r"- _AnisotropyColor2: \{r: ([^,]+), g: ([^,]+), b: ([^,]+), a: ([^}]+)\}",
        text,
    )
    if not color:
        raise ValueError(f"missing _AnisotropyColor2 in {path}")
    guid = re.search(
        r"- _HairLineMap:\s*\n\s+m_Texture: \{fileID: 2800000, guid: ([0-9a-f]+), type: 2\}",
        text,
    )
    return {
        "floats": {key: number(key) for key in FLOATS + ("_StrokeOn",)},
        "lineMap": {
            "guid": guid.group(1) if guid else "",
            "scale": [float(line.group(1)), float(line.group(2))],
            "offset": [float(line.group(3)), float(line.group(4))],
        },
        "anisotropyColor2": {
            "r": float(color.group(1)),
            "g": float(color.group(2)),
            "b": float(color.group(3)),
            "a": float(color.group(4)),
        },
        "strokeKeywordPresent": "_STROKE_ON" in re.search(
            r"m_ValidKeywords:\s*(.*?)(?:\n\s*m_InvalidKeywords:)", text, re.S
        ).group(1),
    }


def close(a: float, b: float) -> bool:
    return abs(a - b) < 1e-5


def srgb_to_linear(value: float) -> float:
    return value / 12.92 if value <= 0.04045 else ((value + 0.055) / 1.055) ** 2.4


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source-dir", type=Path, required=True)
    parser.add_argument("--actor-dir", type=Path, required=True)
    parser.add_argument("--report", type=Path, required=True)
    args = parser.parse_args()

    source = {
        name: source_values(args.source_dir / f"{name}.json")
        for name in ("M_actor_seraph_hair_01", "M_actor_seraph_hairt_01")
    }
    # The actor-local DTO is the source actually replayed by Unity. Its
    # anisotropy color is transported through the audited linear Color path;
    # the downloaded material JSON is retained as independent reference data.
    staged_doc = json.loads((args.actor_dir / "unity_material_inputs.json").read_text(encoding="utf-8"))
    staged = {item["name"]: item for item in staged_doc["materials"]}
    results = []
    for name, expected in source.items():
        material = unity_values(args.actor_dir / "Materials" / f"{name}.mat")
        mismatches = []
        for key, value in expected["floats"].items():
            if not close(material["floats"][key], value):
                mismatches.append({"field": key, "expected": value, "actual": material["floats"][key]})
        for key, value in expected["lineMap"].items():
            if key == "name":
                continue
            if any(not close(a, b) for a, b in zip(material["lineMap"][key], value)):
                mismatches.append({"field": f"_HairLineMap.{key}", "expected": value, "actual": material["lineMap"][key]})
        staged_color = next(item["value"] for item in staged[name]["colors"] if item["name"] == "_AnisotropyColor2")
        expected_target_color = {key: srgb_to_linear(staged_color[key]) for key in ("r", "g", "b")}
        expected_target_color["a"] = staged_color["a"]
        for key, value in expected_target_color.items():
            if not close(material["anisotropyColor2"][key], value):
                mismatches.append({"field": f"_AnisotropyColor2.{key}", "expected": value, "actual": material["anisotropyColor2"][key]})
        if material["floats"]["_StrokeOn"] != 0 or material["strokeKeywordPresent"]:
            mismatches.append({"field": "_STROKE_ON", "expected": "disabled by runtime evidence", "actual": material["floats"]["_StrokeOn"]})
        results.append({"material": name, "passed": not mismatches, "mismatches": mismatches,
                        "sourceAuthoredStrokeOn": expected["authoredStrokeOn"],
                        "stagedSourceAnisotropyColor2": staged_color,
                        "externalReferenceAnisotropyColor2": expected["anisotropyColor2"],
                        "expectedTargetAnisotropyColor2": expected_target_color,
                        "runtimeStrokeDecision": "disabled; capture reports native _STROKE_ON absent"})

    texture = args.actor_dir / "Textures" / "T_actor_common_hairline_01_M.png"
    meta = texture.with_name(texture.name + ".meta")
    meta_text = meta.read_text(encoding="utf-8")
    texture_check = {
        "path": str(texture),
        "exists": texture.exists(),
        "sha256": digest(texture) if texture.exists() else "",
        "metaGuid": re.search(r"^guid: ([0-9a-f]+)$", meta_text, re.M).group(1) if meta.exists() else "",
        "metaIsLinear": "sRGBTexture: 0" in meta_text and "linearTexture: 1" in meta_text,
    }
    report = {
        "schema": "endfield-seraph-hair-parity-v1",
        "passed": all(item["passed"] for item in results) and texture_check["exists"] and texture_check["metaIsLinear"],
        "sourceMaterials": results,
        "lineMapTexture": texture_check,
        "notes": [
            "The extracted authored scalar _StrokeOn is 1, but the captured native variant has no _STROKE_ON keyword; the target keeps the branch disabled until a source frame proves otherwise.",
            "The 01 line map is an external PNG inspection asset; the 03 native BC7 payload remains unchanged as source evidence.",
        ],
    }
    args.report.parent.mkdir(parents=True, exist_ok=True)
    args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"passed": report["passed"], "report": str(args.report), "materials": len(results)}, ensure_ascii=False))
    if not report["passed"]:
        raise SystemExit(1)


if __name__ == "__main__":
    main()

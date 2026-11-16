#!/usr/bin/env python3
"""Validate the maintained slot contract and render its Markdown table.

No game assets, Unity project or texture import settings are modified.
"""
from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import sys

PACKAGE = Path(__file__).resolve().parents[1]
REGISTRY = PACKAGE / "Editor/EndfieldTextureRegistry.json"
TABLE = PACKAGE / "Documentation~/TextureRegistry.md"


def refresh_source_inventory(document: dict, directory: Path) -> None:
    """Read metadata only; raw payload verification remains the importer's job."""
    filenames = ("unity_material_inputs.json", "unity_resource_settings.json", "unity_texture_payloads.json")
    raw = {name: (directory / name).read_bytes() for name in filenames}
    materials, settings, payloads = (json.loads(raw[name].decode("utf-8-sig")) for name in filenames)
    build = materials["sourceBuild"]
    if any(entry.get("sourceBuild") != build for entry in (settings, payloads)) or payloads.get("failures") != 0:
        raise ValueError("Source metadata builds differ or payload manifest has required failures")
    exported = {item["name"]: item for item in payloads["textures"] if item["status"] == "exported"}
    resources = []
    for item in settings["textures"]:
        payload = exported.get(item["name"])
        if payload is None or (payload["width"], payload["height"], payload["mipCount"], payload["format"], payload["sRGB"]) != (
                item["width"], item["height"], item["sourceMipCount"], item["sourceFormat"], item["sRGB"]):
            raise ValueError("Source payload/header mismatch: " + item["name"])
        references = [(material["name"], slot["name"]) for material in materials["materials"]
                      for slot in material.get("textures", []) if slot.get("textureName") == item["name"]]
        resources.append({"sourceBuild": build, "name": item["name"], "format": item["sourceFormat"],
                          "width": item["width"], "height": item["height"], "mipCount": item["sourceMipCount"],
                          "sRGB": item["sRGB"], "payloadSha256": payload["sha256"],
                          "originalSlots": sorted({slot for _, slot in references}),
                          "originalMaterials": sorted({material for material, _ in references})})
    # More than one actor can come from the same build. Never replace the
    # build's entire inventory when appending another actor's closure.
    merged = {(item["sourceBuild"], item["name"]): dict(item) for item in document.get("sourceResources", [])}
    for item in resources:
        identity = (item["sourceBuild"], item["name"])
        previous = merged.get(identity)
        if previous is not None:
            for field in ("format", "width", "height", "mipCount", "sRGB", "payloadSha256"):
                if previous[field] != item[field]:
                    raise ValueError(f"Source texture identity collision: {identity} differs in {field}")
            for field in ("originalSlots", "originalMaterials"):
                item[field] = sorted(set(previous[field]) | set(item[field]))
        merged[identity] = item
    document["sourceResources"] = sorted(merged.values(), key=lambda item: (item["sourceBuild"], item["name"]))
    manifest = {
        "sourceBuild": build, "source": "Local Endfield export; metadata only, no game payload distributed",
        "files": [{"name": name, "sha256": hashlib.sha256(raw[name]).hexdigest()} for name in filenames]}
    manifests = document.setdefault("sourceInventoryManifests", [])
    if not any(entry.get("sourceBuild") == build and entry.get("files") == manifest["files"] for entry in manifests):
        manifests.append(manifest)


def validate(document: dict) -> list[str]:
    errors: list[str] = []
    if document.get("schemaVersion") != 1:
        return ["Unsupported registry schemaVersion"]
    slots = document.get("slots", [])
    retired = document.get("retiredSlotIds", [])
    if len(set(retired)) != len(retired):
        errors.append("Duplicate retired slot IDs")
    ids, bindings = set(), set()
    targets = {shader["name"]: shader["path"] for shader in document.get("shaders", [])}
    registered: dict[str, set[str]] = {name: set() for name in targets}
    for slot in slots:
        identity = (slot.get("shader"), slot.get("property"))
        if slot.get("id") in ids or identity in bindings:
            errors.append(f"Duplicate slot: {slot.get('id')} {identity}")
        ids.add(slot.get("id"))
        if slot.get("id") in retired:
            errors.append(f"Retired slot ID cannot be reused: {slot.get('id')}")
        bindings.add(identity)
        for field in ("id", "shader", "property", "labelZh", "labelEn", "channelsZh", "channelsEn", "samplingZh", "samplingEn", "colorSpace", "status"):
            if not slot.get(field):
                errors.append(f"{slot.get('id')}: missing {field}")
        if slot.get("status") not in {"source-verified", "source-optional", "compatibility"}:
            errors.append(f"{slot.get('id')}: invalid evidence status")
        if slot.get("status") != "compatibility" and not slot.get("originalProperties"):
            errors.append(f"{slot.get('id')}: source-backed slot needs originalProperties")
        if slot.get("shader") not in targets:
            errors.append(f"{slot.get('id')}: unregistered shader")
        else:
            registered[slot["shader"]].add(slot["property"])
        if not slot.get("families") or any(not isinstance(f, int) or f < 0 or f >= len(document["families"]) for f in slot["families"]):
            errors.append(f"{slot.get('id')}: invalid family indices")
        for evidence in slot.get("evidence", []):
            if not (PACKAGE / "Documentation~" / evidence).is_file():
                errors.append(f"{slot.get('id')}: missing evidence document {evidence}")
        if not slot.get("consumers"):
            errors.append(f"{slot.get('id')}: no consumer paths")
        for filename in slot.get("consumers", []):
            path = PACKAGE / "Runtime/Shaders" / filename
            if not path.is_file() or slot.get("property", "") not in path.read_text(encoding="utf-8-sig"):
                errors.append(f"{slot.get('id')}: consumer does not mention property: {filename}")
    for name, filename in targets.items():
        path = PACKAGE / filename
        if not path.is_file():
            errors.append(f"Missing shader source {filename}")
            continue
        source = path.read_text(encoding="utf-8-sig")
        properties = source.split("SubShader", 1)[0]
        actual = set(re.findall(r'\b(_\w+)\s*\(\s*"[^"]*"\s*,\s*(?:2D|3D|Cube|2DArray|CubeArray)\s*\)', properties))
        for prop in sorted(actual - registered[name]):
            errors.append(f"Unregistered shader texture: {name} {prop}")
        for prop in sorted(registered[name] - actual):
            errors.append(f"Registry property is not a shader texture: {name} {prop}")
    runtime_source = "\n".join(path.read_text(encoding="utf-8-sig") for path in (PACKAGE / "Runtime").rglob("*")
                               if path.suffix in {".hlsl", ".shader", ".compute", ".cs"})
    for entry in document.get("runtimeInputs", []):
        if entry.get("id") in ids:
            errors.append(f"Duplicate ID: {entry.get('id')}")
        ids.add(entry.get("id"))
        if entry.get("property", "") not in runtime_source:
            errors.append(f"Runtime input has no source consumer: {entry.get('property')}")
        if not (PACKAGE / "Documentation~" / entry.get("evidence", "")).is_file():
            errors.append(f"Runtime input evidence missing: {entry.get('id')}")
    resource_ids = set()
    for resource in document.get("sourceResources", []):
        identity = (resource.get("sourceBuild"), resource.get("name"))
        if identity in resource_ids:
            errors.append(f"Duplicate source texture identity: {identity}")
        resource_ids.add(identity)
        if not all(isinstance(resource.get(k), int) and resource[k] > 0 for k in ("width", "height", "mipCount")):
            errors.append(f"Invalid source texture dimensions/mips: {identity}")
        if not re.fullmatch("[0-9a-fA-F]{64}", resource.get("payloadSha256", "")):
            errors.append(f"Missing source payload identity: {identity}")
    return errors


def cell(value: str) -> str:
    return value.replace("|", "\\|").replace("\n", "<br>")


def render(document: dict) -> str:
    lines = ["# ZMD 材质纹理注册表", "", f"更新：{document['revision']}。由 `Editor/EndfieldTextureRegistry.json` 生成；请修改 JSON 后运行 `Tools~/texture_registry.py --write`。Inspector 贴图中控直接读取同一份 JSON。", "",
             "稳定槽 ID 与 Shader property 是长期维护键；文件名仅为来源信息，禁止按后缀猜测绑定。原始资源不随 UPM 分发。当前数据取自 build `" + document['sourceBuild'] + "`，跨角色扩展必须重新核对原材质、选中变体与纹理 sidecar。", "",
             f"`source-verified`：当前选中原程序的槽/通道消费已核对，不表示最终画面完全一致。`source-optional`：原始可选槽或独立 Pass，当前分支关闭或验证边界独立。当前保留 {len(document['slots'])} 个有源数据消费者的槽；T16–T22 历史近似槽已退役，ID 不再复用。", "",
             "## 固定材质槽", "", "| ID / 当前槽 | 原槽 / 家族 | 颜色空间 / 证据 | RGBA 与作用 | 采样与边界 |", "|---|---|---|---|---|"]
    for slot in document["slots"]:
        families = "/".join(document["families"][i] for i in slot["families"])
        source = ", ".join(f"`{v}`" for v in slot["originalProperties"]) or "无原生一对一映射"
        evidence = " · ".join(f"[{Path(name).stem}]({name})" for name in slot["evidence"])
        lines.append("| " + " | ".join(map(cell, [f"{slot['id']} `{slot['property']}`<br>{slot['labelZh']}", source + "<br>" + families,
                     slot["colorSpace"] + "<br>" + slot["status"] + "<br>" + evidence,
                     slot["channelsZh"], slot["samplingZh"] + ("<br>" + slot["notesZh"] if slot.get("notesZh") else "")])) + " |")
    lines += ["", "## 同帧渲染输入（不是可拖入的材质槽）", "", "以下是材质直接消费的外部纹理合同。AO / DoF 的完整中间图不枚举为材质槽，详见 [集成指南](FeatureIntegration.md)。", "", "| ID / 输入 | 发布方 | 通道与合同 | 证据 |", "|---|---|---|---|"]
    for entry in document["runtimeInputs"]:
        lines.append("| " + " | ".join(map(cell, [entry["id"] + " `" + entry["property"] + "`", entry["producer"], entry["channels"], f"[{Path(entry['evidence']).stem}]({entry['evidence']})"])) + " |")
    lines += ["", "## 当前已登记的原始 Texture 库存", "", "这是当前角色闭包的原对象目录，包括未映射的 VFX 和其他 Pass 资源，不等于这些资源都应启用。sourceResources 在 JSON 记录 build、payload SHA256 与原材质引用；不保存资源字节。跨 build 同名对象分别登记。", "", "| 资源名称 | 原格式 / 色空间 / 尺寸 / mips | 原槽（含关闭/未实现分支） |", "|---|---|---|"]
    for resource in document.get("sourceResources", []):
        description = f"{resource['format']} / {'sRGB' if resource['sRGB'] else 'Linear'} / {resource['width']}×{resource['height']} / {resource['mipCount']}"
        lines.append("| " + " | ".join(map(cell, ["`" + resource["name"] + "`", description, ", ".join("`" + v + "`" for v in resource["originalSlots"])])) + " |")
    lines += ["", "## 原资源与分支边界", "", "- 原 `_HairBrowMask` 已登记 T24：仅把 Hair PreGB 的 R/阈值选择性裁剪片段接入 Unity Receiver 与 Overlay 接收深度，不加入 Forward 颜色。完整原 Stencil / 五 RT 输出仍是独立边界；HairT 没有原关键词时不因非空图强开。", "- 一个纹理对象可能被多个材质/Pass 引用，‘资源数’‘非空槽数’‘当前 Forward 采样槽数’‘可见贡献数’分别统计。历史女管闭包的 39 个 Texture 对象和 50 个主体 Forward 采样绑定是不同口径；当前跨角色对象目录见上表，不沿用历史总数。", "- 默认纹理、零权重、关闭关键词、未启用 Pass 都必须记录；不根据资源存在强开分支。", "", "## 维护约定", "", "1. 先保留原材质 DTO、shader variant/program identity、纹理 header/payload/mips 与来源 build，再登记映射。", "2. 新材质 shader（未来场景等）在 JSON `shaders` 追加真实源码路径，槽位追加唯一 ID / shader / property；复用 property 名时用 shader 区分。不要改变现有 ID 或已有材质的 property ABI。", "3. 在 `families` / `originalProperties` / `channels` / `sampling` / `evidence` 中填写实际证据，未验证项使用 compatibility 或 source-optional，不使用 source-verified。新增材质家族需同时扩展 Inspector 的家族判定。", "4. 运行 `python ZMD_URP/Tools~/texture_registry.py --write` 生成表，然后 `--check` 校验材质槽覆盖、重复项、源码消费者、证据链接与生成表一致性。该静态检查不证明 GPU 分支执行或图像一致。", "5. 查看器只引用原材质；不得另建第二套‘最终/预览’材质来掩盖材质合同差异。", "", "## 压缩、解压、导入与使用", "", "完整操作、命令与验收要求维护在 [TextureWorkflow.md](TextureWorkflow.md)，与本表共同维护。原始 BC payload 导入优先；PNG 是检查/明确降级路径，不能继承原 mip 链保真结果。", ""]
    return "\n".join(lines)


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--write", action="store_true", help="Regenerate the maintained Markdown table")
    parser.add_argument("--check", action="store_true", help="Also require exact Markdown/JSON synchronization")
    parser.add_argument("--report", type=Path, help="Optional local JSON result path")
    parser.add_argument("--refresh-source", type=Path, help="With --write, refresh metadata-only source inventory from an original export directory")
    args = parser.parse_args()
    document = json.loads(REGISTRY.read_text(encoding="utf-8-sig"))
    if args.refresh_source:
        if not args.write:
            parser.error("--refresh-source requires explicit --write")
        refresh_source_inventory(document, args.refresh_source)
    errors = validate(document)
    generated = render(document)
    if args.write and not errors:
        if args.refresh_source:
            REGISTRY.write_text(json.dumps(document, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
        TABLE.write_text(generated, encoding="utf-8")
    if args.check and (not TABLE.is_file() or TABLE.read_text(encoding="utf-8-sig") != generated):
        errors.append("TextureRegistry.md is not synchronized with JSON; run --write")
    report = {"schema": "endfield-texture-registry-audit-v1", "passed": not errors,
              "shaderCount": len(document["shaders"]), "materialSlotCount": len(document["slots"]),
              "runtimeInputCount": len(document["runtimeInputs"]), "registrySha256": hashlib.sha256(REGISTRY.read_bytes()).hexdigest(),
              "sourceResourceCount": len(document.get("sourceResources", [])),
              "errors": errors, "scope": "Static registry/consumer/document checks only; no GPU or visual parity claim."}
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0 if not errors else 1


if __name__ == "__main__":
    sys.exit(main())

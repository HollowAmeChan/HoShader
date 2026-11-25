"""Build an unreviewed, read-only specialized material preview plan.

Only the JSON output is written. Materials, references, importers and immutable
inventory backups are never edited. No Unity process is launched.
"""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path, PurePosixPath
import re


FAMILIES = {"Cloth", "Hair", "Skin", "Eye", "Environment"}
SHARED_ANCHORS = {
    "e5eebdfd8bd023d41b37d771d4580311": ("Skin", "face/body and nose skin"),
    "cd56cdb86442ba84db81bd0785ca7a67": ("Skin", "Body2/head/nose; currently declared SSS is enabled"),
    "0e322be4963a4a642a0a5fa5d5696af9": ("Cloth", "apron, costume trim, ribbon, sock lace and shoes"),
}
# These are reviewed evidence exceptions, not filename classifiers. GUIDs bind
# them to the actual source assets and their native renderer/texture evidence.
OVERRIDES = {
    "d1367458569845849bc90c66acd12054": ("Environment", False, "Native slots are sofa/furniture and the assigned atlas is the sofa texture. The old Hair guess matched the Chinese character 发 inside 沙发."),
    "b86a160b5aa632942a884c4a02b389b6": ("Cloth", False, "Native renderer is 发圈, using the ClothUp atlas. This is a hair tie/accessory, not a strand surface."),
    "d34104ce297b3294289f500f60e2d918": ("Cloth", True, "Native model slots are in _PART_马尾宇宙猫, on the decorative cats. Body in the material name does not establish human skin."),
    "17a85b2e9f1054d4ea29eb41e13a140f": ("Cloth", True, "Native cat-eye meshes belong to the same _PART_马尾宇宙猫 accessory, have no body/eye texture or enabled SSS. Use a simple prop surface approximation."),
    "accac73ca11beec4c9cd50236540d57a": ("Cloth", True, "Two model-default slots are 宇宙猫右嘴/左嘴 below _PART_马尾宇宙猫; this is the tail accessory mouth, not the character mouth."),
    "326a689820e81f6479e99ad4a12f1e69": ("Eye", True, "Native Sour 016 slot is a transparent hair-shadow overlay using the skin atlas, not the hair atlas. Use the Skin UPM's transparent Eye overlay approximation, not strand highlights."),
    "0282a5a26e600884d911b6d886e9e1cb": ("Eye", False, "Native Sour 005 slot uses the same eye2 texture GUID as the dedicated eye/iris materials; HL alone was not sufficient evidence, but the actual eye atlas corroborates it."),
    "a7abb132888953c46b1c746109d4b868": ("Cloth", False, "Native Sour 008 slot uses W.png, visually checked as the costume atlas with pleats, seams, trim and fasteners."),
    "4af7133fcb41479488870b1631a2b974": ("Cloth", False, "Native Sour 011 slot uses the same visually checked W.png costume atlas as the explicit skirt/pants slots."),
    "8940919f42d1e644fa0d6c8037da7547": ("Cloth", False, "Native Sour 012 slot uses the visually checked W.png costume atlas; its color label does not establish another family."),
    "be9ab23b22b0e3f4db964887176f8f02": ("Cloth", False, "Native Sour 013 slot uses the visually checked W.png costume atlas; retain its actual cutout surface mode."),
    "dcf3b402c7fb129409f8febd3b4789dc": ("Cloth", True, "Native Sour 015_01 is a transparent overlay using skin.png, which includes the visible 01 marking. Use a generic transparent marking approximation; its exact triangles remain unreviewed."),
    "abf5de4a1c9e15a4a87309220d0e8585": ("Cloth", True, "Native Alue Ear slot and Ear_basecolor texture establish the ear part, but not skin versus fur. Provisional Cloth retains the existing generic PBR/MatCap authoring without inventing strand data."),
    "39acc59c0e1e4a24591cddacea5a6752": ("Cloth", True, "Native water-stream meshes are attached to the potato character model. Provisional character-prop Cloth approximation; the actual source shader is opaque, so the water name must not silently turn it transparent."),
    "f04b450b5f6868948bedb47d7212d519": ("Skin", False, "Native SSS test sphere has currently declared _UseSSS enabled and uses the same Hiro body texture as the real skin material."),
    "9d2ee0eeb3db3c8489aa89233d5c00ea": ("Cloth", True, "Native generic F renderer is a GD-outline validation fixture. Provisional Cloth fixture replacement, not a confirmed clothing role."),
    "00132aac8c2fe874c99d38b6e63d1cb5": ("Cloth", True, "Native cylinder slots are a vertex-color validation fixture with no part texture or skin/hair role. Provisional Cloth fixture replacement."),
}


def sha256(path):
    digest = hashlib.sha256()
    with Path(path).open("rb") as source:
        for block in iter(lambda: source.read(1024 * 1024), b""):
            digest.update(block)
    return digest.hexdigest()


def read_json(path):
    return json.loads(Path(path).read_text(encoding="utf-8-sig"))


def leaf(slot):
    return re.sub(r"\[\d+\]$", "", slot["rendererPath"].split("/")[-1]).strip()


def main_texture(material):
    value = material.get("savedTextures", {}).get("_MainTex", {})
    return value.get("m_Texture", {}).get("guid", ""), value.get("resolvedPath") or ""


def effective(material, name, default=0):
    # Historical serialized flags are deliberately not a fallback here.
    return material.get("effectiveDeclaredInputs", {}).get(name, default)


def active_sss(material):
    return effective(material, "_UseSSS") > .5 and effective(material, "_SSSStrength") > 0


def active_silk(material):
    return (effective(material, "_UseReflection") > .5
            and effective(material, "_SpecularStrength") > 0
            and effective(material, "_UseSilk") > .5
            and effective(material, "_SilkStrength") > 0)


def surface_mode(material):
    shader = material.get("shader", "")
    return "Transparent" if "Transparent" in shader else "Cutout" if "Cutout" in shader else "Opaque"


def short_family(value):
    return value.removesuffix("_URP") if value else None


def choose_family(material, slots, role_review):
    guid = material["guid"]
    if guid in SHARED_ANCHORS:
        family, anchor = SHARED_ANCHORS[guid]
        return family, True, ["Explicit shared-material anchor: " + anchor]
    if guid in OVERRIDES:
        family, provisional, evidence = OVERRIDES[guid]
        return family, provisional, [evidence]
    roles = [leaf(s).lower() for s in slots]
    _, texture = main_texture(material)
    lower_texture = texture.lower()
    original = short_family(material.get("mapping", {}).get("family"))
    reviewed_family = short_family(role_review.get("suggestedFamily"))
    family = reviewed_family or original
    reasons = list(role_review.get("evidence", []))
    if slots:
        reasons.append("Actual native renderer roles: " + ", ".join(dict.fromkeys(leaf(s) for s in slots)))
    if texture:
        reasons.append("Assigned base texture: " + texture)
    if active_silk(material):
        return "Cloth", False, reasons + ["Currently declared and gated silk highlight is active (_UseReflection, _UseSilk and both strengths)."]
    if family == "Skin":
        if roles and all(any(token in r for token in ("瞳孔", "虹膜", "睫毛")) or r in ("眉", "眉毛", "豆豆眉") for r in roles):
            family = "Eye"
            reasons.append("All actual uses are dedicated eye/lash/brow renderers. Retain the original GUID as Eye; do not manufacture an unused Skin anchor.")
        elif any("瞳孔" in r or "虹膜" in r for r in roles) and not any(r in ("body", "body1", "body2", "head", "头") for r in roles):
            family = "Eye"
        elif re.search(r"(?:eye\d*|iris)(?:[_./]|$)", lower_texture):
            family = "Eye"
        elif surface_mode(material) == "Transparent":
            family = "Eye"
            reasons.append("Current Skin shader is opaque/cutout. Transparent facial coverage uses the same UPM's Eye overlay approximation; this is not a claim that every triangle is an eyeball.")
    if family not in FAMILIES:
        family = "Cloth"
        reasons.append("PROVISIONAL CLOTH FALLBACK: no sufficient anatomical/strand/environment evidence. This is a generic or unused material approximation, not a confirmed clothing classification.")
        return family, True, reasons
    if active_sss(material):
        reasons.append("Current declared SSS is enabled; it corroborates a skin/test response but does not override conflicting native part evidence.")
    # Without consumers, the old family may itself have been a name-only guess.
    if not slots:
        return family, True, reasons + ["No native renderer slot; this family still requires a referenced texture-peer or explicit fallback review."]
    provisional = role_review.get("confidence", "").startswith(("medium", "mixed", "test"))
    return family, provisional, reasons or ["Existing provisional family retained pending review."]


def slot_family(material, slot, anchor):
    role = leaf(slot)
    guid = material["guid"]
    if guid == "0e322be4963a4a642a0a5fa5d5696af9":
        if role == "耳朵":
            return "Skin", "PROVISIONAL ear-surface approximation from the actual ear renderer. The shared UV7 atlas does not prove skin versus cloth/fur; this fork must be visually reviewed."
        return "Cloth", "Costume/trim renderer retains the Cloth anchor."
    if guid == "cd56cdb86442ba84db81bd0785ca7a67":
        if "瞳孔" in role or "睫毛" in role:
            return "Eye", "Dedicated pupil/highlight/lash renderer; Eye-family approximation with facial capture."
        if any(x in role for x in ("发绳", "裙子", "鞋")) or role == "结":
            return "Cloth", "Dedicated garment, hair-tie or knot renderer, not a strand surface."
        if any(x in role for x in ("侧发", "前发", "前杂", "后内", "后杂", "呆毛", "马尾")) or role == "后":
            return "Hair", "Dedicated hair-strand renderer."
        return "Skin", "Body2/head/nose retains original GUID as the SSS-enabled skin anchor."
    # Other actual face atlases also need subdivision when separate renderers
    # expose eye/lash roles. A single mixed slot is never subdivided by guessing UVs.
    if anchor == "Skin" and ("瞳孔" in role or "睫毛" in role or role in ("眉", "眉毛", "豆豆眉")):
        return "Eye", "Separate eye/lash/brow renderer uses the Eye-family facial-coverage approximation; source skin atlas remains the same."
    return anchor, "Retain the original-GUID anchor for this native renderer role."


def proposed_differences(material, family, has_forks):
    differences = ["The specialized family uses a new lighting model; exact old lilToon appearance is not promised."]
    if active_sss(material) and family != "Skin":
        differences.append("Old SSS response is not present in this non-Skin approximation.")
    if effective(material, "_UseMatCap") > .5 and family in ("Skin", "Eye"):
        differences.append("The target Skin/Eye model does not reproduce the old authored MatCap component.")
    if "Outline" in material.get("shader", "") and effective(material, "_OutlineWidth", .08) > 0:
        if family == "Eye":
            differences.append("Eye has no inverted-hull outline; source outline geometry/color response is not reproduced.")
        if family == "Environment":
            differences.append("Environment has no character outline component; source outline hull is not reproduced.")
        if surface_mode(material) == "Transparent":
            differences.append("The specialized transparent path does not reproduce the old transparent outline hull.")
        if material.get("savedTextures", {}).get("_OutlineTex", {}).get("m_Texture", {}).get("fileID", 0):
            differences.append("Source outline color texture/lighting response needs a deliberate approximation.")
        if effective(material, "_OutlineDeleteMesh") > .5:
            differences.append("Zero-width removal uses fragment clipping rather than old invalid-vertex triangle deletion.")
    if family == "Eye" and not any(x in material.get("name", "").lower() for x in ("eye", "瞳", "目", "hl")):
        differences.append("Eye is also used as a transparent/facial-overlay approximation; anatomical eye identity is not inferred from the shader choice.")
    if has_forks:
        differences.append("Different native renderer roles require forks/rebinding. Model defaults and inherited prefab overrides require an owner decision before apply.")
    if surface_mode(material) == "Transparent" and "TwoPass" in material.get("shader", ""):
        differences.append("The old two-pass transparency model is approximated by the dedicated transparent path.")
    if effective(material, "_BackfaceForceShadow") > .5:
        differences.append("BackfaceForceShadow is not reproduced by adding a temporary compatibility control.")
    return differences


def fork_path(material, family):
    path = PurePosixPath(material["path"])
    return str(path.with_name(path.stem + "__Ho" + family + "_" + material["guid"][:8] + ".mat"))


def model_owner_evidence(native, actions):
    """Snapshot evidence only: no guessed renderer -> importer-key assignment."""
    groups = defaultdict(list)
    for action in actions:
        if action["kind"] == "model-remap-review":
            groups[(action["containerPath"], action["expectedMaterialGuid"], action["expectedMaterialLocalId"])].append(action)
    evidence = []
    for (path, guid, local_id), intents in sorted(groups.items()):
        keys = [dict(sourceType=r["sourceType"], sourceName=r["sourceName"],
                     expectedMaterialGuid=guid, expectedMaterialLocalId=local_id)
                for r in native.get("importerRemaps", [])
                if r["model"] == path and r.get("target") and r["target"].get("guid") == guid and r["target"].get("localId") == local_id]
        families = sorted({a["targetFamily"] for a in intents})
        evidence.append(dict(modelPath=path, expectedMaterialGuid=guid, expectedMaterialLocalId=local_id,
                             keyEvidence="native GetExternalObjectMap; v2 did not record unmapped sourceMaterials",
                             sourceKeys=sorted(keys, key=lambda k: (k["sourceType"], k["sourceName"])),
                             requestedFamilies=families, expandedIntentCount=len(intents),
                             ambiguousPerSlotSourceKey=len(keys) != 1,
                             mixedRendererFamilies=len(families) > 1,
                             requiresNativeOwnerResolution=True,
                             modelDefaultPolicy="UndecidedByGenerator",
                             wrapperMayBeRequired=len(families) > 1))
    return evidence


class ContainerStamps:
    def __init__(self, project_root, native):
        self.project = Path(project_root).resolve()
        self.packages = {}
        self.cache = {}
        for entry in native.get("packages", []):
            identity, _, location = entry.partition("|")
            if location:
                self.packages[identity.split("@", 1)[0]] = Path(location)

    def resolve(self, asset):
        parts = PurePosixPath(asset).parts
        if ".." in parts or not parts or parts[0] not in ("Assets", "Packages"):
            raise ValueError("Not a project/package asset path: " + asset)
        if parts[0] == "Packages" and len(parts) > 2 and parts[1] in self.packages:
            return self.packages[parts[1]].joinpath(*parts[2:])
        return self.project.joinpath(*parts)

    def __call__(self, asset):
        if asset not in self.cache:
            source = self.resolve(asset)
            meta = Path(str(source) + ".meta")
            if not source.is_file() or not meta.is_file():
                raise ValueError("Missing action container or meta: " + asset)
            match = re.search(r"(?m)^guid:\s*([a-fA-F0-9]{32})\s*$", meta.read_text(encoding="utf-8-sig"))
            if not match:
                raise ValueError("Missing container GUID: " + asset)
            self.cache[asset] = dict(containerGuid=match.group(1), containerSha256=sha256(source), containerMetaSha256=sha256(meta))
        return self.cache[asset]


def build_plan(inventory, native, role_review, *, project_root, batch_id,
               inventory_path, inventory_sha, native_path, native_sha,
               include_guids=None, stamp_container=None,
               resolve_reference_owners=False, retain_mixed_model_anchors=False, create_model_wrappers=False):
    if retain_mixed_model_anchors and not resolve_reference_owners:
        raise ValueError("Model anchor policy requires explicit native reference-owner resolution.")
    if create_model_wrappers and not (resolve_reference_owners and retain_mixed_model_anchors):
        raise ValueError("Model wrappers require explicit reference owners and retained model anchors.")
    materials = inventory["materials"]
    if any(not m["path"].startswith("Assets/") or m.get("fileID") != 2100000 for m in materials):
        raise ValueError("Only external Assets .mat rows with local ID 2100000 are supported.")
    if len({m["guid"] for m in materials}) != len(materials):
        raise ValueError("Duplicate material GUID in source inventory.")
    selected = set(include_guids or (m["guid"] for m in materials))
    if selected - {m["guid"] for m in materials}:
        raise ValueError("--include-guid contains a material outside the external source inventory.")
    slots = defaultdict(list)
    for slot in native["rendererSlots"]:
        reference = slot.get("material") or {}
        if reference.get("localId") == 2100000:
            slots[reference.get("guid")].append(slot)
    role_by_guid = {m["guid"]: m for m in role_review["materials"]}
    native_mats = {m["asset"]["guid"]: m for m in native["materials"] if m.get("legacy")}
    decisions = {m["guid"]: choose_family(m, slots[m["guid"]], role_by_guid.get(m["guid"], {})) for m in materials}
    # Unused copies can be corroborated by the exact same assigned texture GUID
    # on an actual used material. A filename match is never used for this step.
    peers = defaultdict(list)
    for material in materials:
        texture_guid, _ = main_texture(material)
        if texture_guid and slots[material["guid"]]:
            peers[texture_guid].append((material, decisions[material["guid"]][0]))
    for material in materials:
        guid = material["guid"]
        if slots[guid] or guid in OVERRIDES:
            continue
        texture_guid, _ = main_texture(material)
        counterparts = peers.get(texture_guid, [])
        choices = {family for _, family in counterparts}
        if len(choices) == 1:
            family = choices.pop()
            decisions[guid] = (family, True, ["No native slot. Provisional texture-peer family: the exact assigned base texture GUID is used by native referenced material(s): " + ", ".join(m["guid"] for m, _ in counterparts), "Texture sharing does not prove identical mesh/UV role; keep this a provisional unused-copy proposal."])
        else:
            decisions[guid] = ("Cloth", True, ["PROVISIONAL CLOTH FALLBACK: no native slot and no unique referenced texture-peer family. This is not a confirmed clothing role; keep the original GUID and review dynamic use."])
    plan = dict(schemaVersion=1, projectRoot=str(project_root), batchId=batch_id,
                resolveReferenceOwners=resolve_reference_owners,
                retainMixedModelAnchors=retain_mixed_model_anchors,
                createModelWrappers=create_model_wrappers,
                sourceInventoryPath=str(inventory_path), sourceInventorySha256=inventory_sha,
                nativeAuditPath=str(native_path), nativeAuditSha256=native_sha,
                globalRetirementNotes=[
                    "All rows/actions are unreviewed. No material, shader, meta, importer or reference was changed.",
                    "New specialized models may approximate old visuals; acceptedDifferences stays empty until explicit review.",
                    "The HoURP package default Runtime/Materials/Lit.mat is outside these Assets rows and must be retired by its owning pipeline. Preserve its preexisting user changes.",
                    "Source flags absent from current shader declarations (for example _UseHair, _UseSkinSSS) are not family evidence.",
                    "Source/material names alone are not family proof. Provisional Cloth fallback is explicitly labelled.",
                    "Expanded model/prefab/scene references are not independent rewrite instructions. Choose the authoring owner before applying shared-slot actions.",
                ], rows=[], slotActions=[])
    for material in materials:
        guid = material["guid"]
        if guid not in selected:
            continue
        family, provisional, rationale = decisions[guid]
        assignments = [(s, *slot_family(material, s, family)) for s in slots[guid]]
        has_forks = any(target != family for _, target, _ in assignments)
        native_material = native_mats.get(guid)
        if native_material is None or native_material["shader"]["guid"] != material["shaderReference"]["guid"]:
            raise ValueError("Native shader identity differs from inventory: " + guid)
        shader = native_material["shader"]
        row = dict(assetPath=material["path"], sourceGuid=guid, sourceLocalId=material["fileID"],
                   sourceSha256=material["sha256"], sourceMetaSha256=material["metaSha256"],
                   sourceShaderGuid=shader["guid"], sourceShaderPath=shader["path"],
                   sourceShaderSha256=material["sourceSha256"], targetFamily=family,
                   reviewed=False, acceptFamilyModelChanges=False, acceptedDifferences=[],
                   modelDecisions=[],
                   provisional=provisional, requiresSlotFork=has_forks, rationale=rationale,
                   proposedDifferences=proposed_differences(material, family, has_forks),
                   sourceSurfaceMode=surface_mode(material), nativeReferenceCount=len(slots[guid]),
                   anchorRole=SHARED_ANCHORS.get(guid, (family, "all current native uses, subject to mixed-atlas notes"))[1])
        if guid in SHARED_ANCHORS:
            row["rationale"].append("Preserve original GUID for anchor: " + row["anchorRole"])
        if not has_forks and family in ("Skin", "Eye") and slots[guid]:
            row["rationale"].append("A single renderer/material slot may contain a mixed face/body/eye atlas. A material-only plan cannot split its triangles or UV islands; the selected family is the whole-slot fallback until geometry/asset work is explicitly planned.")
        plan["rows"].append(row)
        if not has_forks:
            continue
        for slot, target, reason in assignments:
            container = slot["container"]
            model = Path(container).suffix.lower() in (".fbx", ".pmx", ".obj", ".blend")
            retain = target == family
            stamps = stamp_container(container) if stamp_container else dict(containerGuid="", containerSha256="", containerMetaSha256="")
            action = dict(kind="model-remap-review" if model else "retain-anchor" if retain else "assign-fork",
                          containerPath=container, **stamps,
                          rendererGlobalId=slot["rendererGlobalId"], rendererPath=slot["rendererPath"],
                          rendererType=slot["rendererType"], componentIndex=slot["componentIndex"], slot=slot["slot"],
                          expectedMaterialGuid=guid, expectedMaterialLocalId=material["fileID"], targetSourceGuid=guid,
                          targetFamily=target, targetAssetPath=material["path"] if retain else fork_path(material, target),
                          reviewed=False, rationale=[reason], semanticRole=leaf(slot),
                          correspondingPrefab=slot.get("correspondingPrefab", ""), ownerReviewRequired=True)
            if model:
                action["rationale"].append("Imported model-root default. Review importer remap or prefab/scene owner; never mutate the imported renderer subasset directly.")
            elif slot.get("correspondingPrefab"):
                action["rationale"].append("Inherited prefab object. Decide source versus instance override before any rebinding.")
            plan["slotActions"].append(action)
    plan["modelOwnerEvidence"] = model_owner_evidence(native, plan["slotActions"])
    return plan


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inventory", type=Path, required=True)
    parser.add_argument("--native-audit", type=Path, required=True)
    parser.add_argument("--role-review", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--batch-id", required=True)
    parser.add_argument("--include-guid", nargs="+", action="extend", default=[])
    parser.add_argument("--resolve-reference-owners", action="store_true",
                        help="Require Unity native authoring-owner resolution before apply.")
    parser.add_argument("--retain-mixed-model-anchors", action="store_true",
                        help="Explicitly keep mixed imported-model defaults on the original-GUID family; native report lists unsatisfied subdivisions/wrappers.")
    parser.add_argument("--create-model-wrappers", action="store_true", help="Prepare explicit specialized prefab variants for all mixed-model subdivisions; requires both owner flags.")
    args = parser.parse_args(argv)
    if args.retain_mixed_model_anchors and not args.resolve_reference_owners:
        parser.error("--retain-mixed-model-anchors requires --resolve-reference-owners.")
    if args.create_model_wrappers and not (args.resolve_reference_owners and args.retain_mixed_model_anchors):
        parser.error("--create-model-wrappers requires both reference-owner flags.")
    inventory, native, roles = map(read_json, (args.inventory, args.native_audit, args.role_review))
    inventory_sha, native_sha = sha256(args.inventory), sha256(args.native_audit)
    if native.get("errors"):
        parser.error("Native audit contains errors.")
    if roles.get("sourceAudit", {}).get("sha256") != native_sha:
        parser.error("Role review does not bind the selected native audit hash.")
    if roles.get("inputs", {}).get(args.inventory.name) != inventory_sha:
        parser.error("Role review does not bind the selected immutable text inventory hash.")
    project = Path(inventory["project"]).resolve()
    output = args.output.resolve()
    protected_names = {"serialized-material-audit.json", "native-production-audit.json", "native-production-audit-v2.json", "native-role-review.json", "material-inventory.json"}
    if output.is_relative_to(project) or output in {p.resolve() for p in (args.inventory, args.native_audit, args.role_review)} or output.name in protected_names or output.suffix.lower() != ".json":
        parser.error("Output must be a separate JSON outside the production project and input files.")
    stamps = ContainerStamps(project, native)
    # Refuse stale plans. Only source files are read, never reserialized.
    for material in inventory["materials"]:
        source = stamps.resolve(material["path"])
        meta = Path(str(source) + ".meta")
        if sha256(source) != material["sha256"] or sha256(meta) != material["metaSha256"]:
            parser.error("Source material/meta changed after inventory: " + material["path"])
        if sha256(material["source"]) != material["sourceSha256"]:
            parser.error("Source shader changed after inventory: " + material["source"])
    included = [guid for value in args.include_guid for guid in value.split(",") if guid]
    plan = build_plan(inventory, native, roles, project_root=project.as_posix(), batch_id=args.batch_id,
                      inventory_path=args.inventory.resolve().as_posix(), inventory_sha=inventory_sha,
                      native_path=args.native_audit.resolve().as_posix(), native_sha=native_sha,
                      include_guids=included, stamp_container=stamps,
                      resolve_reference_owners=args.resolve_reference_owners,
                      retain_mixed_model_anchors=args.retain_mixed_model_anchors,
                      create_model_wrappers=args.create_model_wrappers)
    plan["roleReviewPath"] = args.role_review.resolve().as_posix()
    plan["roleReviewSha256"] = sha256(args.role_review)
    plan["plannerPath"] = Path(__file__).resolve().as_posix()
    plan["plannerSha256"] = sha256(__file__)
    for action in plan["slotActions"]:
        if action["targetAssetPath"] != next(row["assetPath"] for row in plan["rows"] if row["sourceGuid"] == action["targetSourceGuid"]):
            if stamps.resolve(action["targetAssetPath"]).exists():
                parser.error("Proposed new fork path already exists: " + action["targetAssetPath"])
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(json.dumps(plan, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(dict(output=output.as_posix(), rows=len(plan["rows"]),
                         families=dict(Counter(r["targetFamily"] for r in plan["rows"])),
                         requiresSlotFork=sum(r["requiresSlotFork"] for r in plan["rows"]),
                         slotActions=len(plan["slotActions"]), reviewed=0), ensure_ascii=False))


if __name__ == "__main__":
    main()

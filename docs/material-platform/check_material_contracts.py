"""Check contract declarations against package sources without sharing runtime/UI code."""
import argparse
import json
from pathlib import Path
import re
import sys

PARTICIPANTS = {
    "Cloth_URP": "com.hoshader.cloth-urp",
    "Hair_URP": "com.hoshader.hair-urp",
    "Skin_URP": "com.hoshader.skin-urp-stylized",
    "Environment_URP": "com.hoshader.environment-urp",
    "Effect_URP": "com.hoshader.effect-urp",
    "Fur_URP": "com.hoshader.fur-urp",
    "Skin_URP_Commercial": "com.hoshader.skin-urp",
}


def read_json(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def check_advanced_blocks(source, label):
    """LWGUI starts a new Advanced block after any different property, even hidden ones."""
    errors, seen, previous, main = [], set(), None, ""
    for number, line in enumerate(source.splitlines(), 1):
        if not re.search(r'\s_\w+\s*\(', line):
            continue
        header = re.search(r'\[Main\(\s*([^,)]+)', line)
        if header:
            seen, previous, main = set(), None, header[1].strip()
        advanced = re.search(r'\[Advanced\(([^)]*)\)', line)
        title = advanced[1] if advanced else None
        if title is not None and title != previous:
            if title in seen:
                errors.append(f"{label}:{number}: split Advanced block {main}/{title}")
            seen.add(title)
        previous = title
    return errors


def check_package(root, directory, package_id, baseline):
    errors = []
    package_root = root / directory
    path = package_root / "Documentation~/MaterialContract.json"
    if not path.is_file():
        return [f"{directory}: missing MaterialContract.json"]
    declaration = read_json(path)
    manifest = read_json(package_root / "package.json")
    if declaration.get("package") != package_id or manifest.get("name") != package_id:
        errors.append(f"{directory}: package identity drift")
    if declaration.get("contractVersion", declaration.get("version")) != baseline["schemaVersion"]:
        errors.append(f"{directory}: contract version is missing or outdated")
    ui = declaration.get("ui", {})
    if ui.get("framework") != baseline["ui"]["framework"]:
        errors.append(f"{directory}: Inspector framework drift")
    if ui.get("optionalPackage") != baseline["ui"]["package"]:
        errors.append(f"{directory}: missing optional LWGUI declaration")
    if ui.get("testedVersion") != baseline["ui"]["testedVersion"]:
        errors.append(f"{directory}: LWGUI tested version drift")
    if ui.get("supportedVersion", baseline["ui"]["versionRange"]) != baseline["ui"]["versionRange"]:
        errors.append(f"{directory}: LWGUI supported range drift")
    if ui.get("defaultFoldoutState") != baseline["ui"]["defaultFoldoutState"]:
        errors.append(f"{directory}: default foldout state drift")
    if ui.get("localization") != baseline["ui"].get("localization"):
        errors.append(f"{directory}: Inspector language contract drift")
    order = ui.get("sectionOrder", [])
    if not order:
        errors.append(f"{directory}: missing UI section order")
    errors.extend(check_order(order, baseline["ui"]["relativeSectionOrder"], directory))
    source_order = ui.get("orderSource")
    if source_order:
        source = (package_root / source_order["path"]).read_text(encoding="utf-8-sig")
        errors.extend(check_source_order(source, order, source_order, directory))
    if ui.get("skyOrderSource"):
        sky = ui["skyOrderSource"]
        errors.extend(check_source_order((package_root / sky["path"]).read_text(encoding="utf-8-sig"), ui["skySectionOrder"], sky, directory + " skies"))
    for variant_name in ("eye",):
        variant_ui = declaration.get(variant_name, {}).get("ui", {})
        if variant_ui:
            if variant_ui.get("localization") != baseline["ui"].get("localization"):
                errors.append(f"{directory} {variant_name}: Inspector language contract drift")
            if variant_ui.get("testedVersion") != baseline["ui"]["testedVersion"]:
                errors.append(f"{directory} {variant_name}: LWGUI tested version drift")
            variant_order = variant_ui["sectionOrder"]
            errors.extend(check_order(variant_order, baseline["ui"]["relativeSectionOrder"], directory + " " + variant_name))
            variant_source = variant_ui.get("orderSource")
            if variant_source:
                errors.extend(check_source_order((package_root / variant_source["path"]).read_text(encoding="utf-8-sig"), variant_order, variant_source, directory + " " + variant_name))

    sources = [p for folder in ("Editor", "Runtime") if (package_root / folder).exists()
               for p in (package_root / folder).rglob("*")
               if p.is_file() and p.suffix in (".cs", ".shader", ".hlsl", ".asmdef")]
    texts = {p: p.read_text(encoding="utf-8-sig") for p in sources}
    editor_text = "\n".join(s for p, s in texts.items() if p.suffix == ".cs" and "Editor" in p.parts)
    errors.extend(check_optional_inspector(package_root, baseline["ui"], directory))
    shader_text = "\n".join(s for p, s in texts.items() if p.suffix == ".shader")
    errors.extend(check_packed_vectors(shader_text, ui.get("packedVectors", {}), directory))
    for source, content in texts.items():
        if source.suffix != ".shader":
            continue
        errors.extend(check_foldout_defaults(content, f"{directory}/{source.name}"))
        errors.extend(check_advanced_blocks(content, f"{directory}/{source.name}"))
        groups = re.findall(r'\[Main\(\s*([^,\s)]+)', content)
        for index, group in enumerate(groups):
            if any(other.startswith(group) or group.startswith(other) for other in groups[index + 1:]):
                errors.append(f"{directory}/{source.name}: LWGUI group prefix collision: {group}")
    if directory in ("Cloth_URP", "Hair_URP", "Skin_URP"):
        for source, content in texts.items():
            if source.suffix == ".shader":
                errors.extend(check_camera_stencil(content, f"{directory}/{source.name}"))
    declared_shaders = declaration.get("shaders", [declaration.get("shader")])
    for shader in declared_shaders:
        name = shader.get("name", shader.get("shader")) if isinstance(shader, dict) else shader
        if not name or not re.search(r'\bShader\s+"' + re.escape(name) + r'"', shader_text):
            errors.append(f"{directory}: declared shader missing: {name}")
    for source in ui.get("sources", [ui.get("source")]):
        if source and not (package_root / source).is_file():
            errors.append(f"{directory}: missing declared UI source: {source}")

    semantics = declaration.get("semantics", {})
    for semantic_id, binding in semantics.items():
        if not isinstance(binding, dict):
            continue
        for key in ("property", "value", "map", "texture", "mapMultiplier", "weightMap", "width", "depthBias"):
            prop = binding.get(key)
            if prop and isinstance(prop, str) and prop.startswith("_") and not re.search(r'\b' + re.escape(prop) + r'\s*\(', shader_text):
                errors.append(f"{directory}: {semantic_id} binds missing property {prop}")
        unit = binding.get("unit")
        declares_width = "width" in binding or str(binding.get("property", "")).endswith("Width")
        if semantic_id == "outline" and declares_width and unit not in ("screen pixels", "view-space meters", "world meters", "px", "m", "mm", "world millimeters", "view-space millimeters", "local millimeters"):
            errors.append(f"{directory}: outline width must declare px or physical length units")
        if semantic_id == "dielectricF0" and unit != "absolute linear reflectance":
            errors.append(f"{directory}: dielectric F0 must be absolute and linear")
        for label in binding.get("labels", {}).values():
            if label and not any(label in content for content in texts.values()):
                errors.append(f"{directory}: declared semantic label absent from sources: {label}")

    for pass_info in declaration.get("passes", []):
        mode = pass_info.get("lightMode") if isinstance(pass_info, dict) else pass_info
        if mode and not re.search(r'"LightMode"\s*=\s*"' + re.escape(mode) + '"', shader_text):
            errors.append(f"{directory}: declared LightMode missing: {mode}")
    material_ids = set(PARTICIPANTS.values())
    for dependency in manifest.get("dependencies", {}):
        if dependency in material_ids or "common" in dependency.lower() and dependency.startswith("com.hoshader"):
            errors.append(f"{directory}: cross-family/common package dependency: {dependency}")
    local_assemblies = {json.loads(s)["name"] for p, s in texts.items() if p.suffix == ".asmdef"}
    for source, content in texts.items():
        if re.search(r'#include[^\n]*Packages/jp\.lilxyzw\.liltoon/', content) or "lilToon.Editor" in content:
            errors.append(f"{directory}: lilToon material dependency in {source.name}")
        if source.suffix in (".shader", ".hlsl"):
            for included in re.findall(r'#include(?:_with_pragmas)?\s+"([^"]+)"', content):
                if included.startswith("Packages/"):
                    included_id = included.split("/")[1]
                    if included_id in material_ids and included_id != package_id:
                        errors.append(f"{directory}: cross-family shader include: {included}")
                elif not (source.parent / included).resolve().is_relative_to(package_root.resolve()):
                    errors.append(f"{directory}: include escapes package: {included}")
        if source.suffix == ".asmdef":
            for reference in json.loads(content).get("references", []):
                if reference.startswith("HoShader.") and reference not in local_assemblies:
                    errors.append(f"{directory}: cross-package assembly reference: {reference}")
    return errors


def check_foldout_defaults(source, label):
    """Foldout presentation must not be inferred from its runtime toggle value."""
    errors = []
    for match in re.finditer(r'\[Main\(([^\]\r\n]*)\)\]', source):
        arguments = [value.strip().strip('"') for value in match[1].split(",")]
        # The short upstream constructors already default to a closed foldout.
        if len(arguments) >= 3 and arguments[2].lower() != "off":
            errors.append(f"{label}: {arguments[0]} must default to a closed foldout")
    return errors


def check_packed_vectors(source, declarations, label):
    """Packed scalar presentation must preserve its one Vector storage property."""
    errors, actual = [], {}
    groups = set(re.findall(r'\[Main\(\s*([^,\s)]+)', source))
    for line in source.splitlines():
        drawer = re.search(r'\[PackedVector\(([^\]\r\n]+)\)\]', line)
        if not drawer:
            continue
        prop = re.search(r'\b(_\w+)\s*\(\s*"[^"]*"\s*,\s*Vector\s*\)', line)
        if not prop:
            errors.append(f"{label}: PackedVector must annotate a Vector property")
            continue
        args = [arg.strip() for arg in drawer[1].split(",")]
        if args[0] not in groups:
            errors.append(f"{label}: {prop[1]} PackedVector group is missing")
        if (len(args) - 1) % 3 or not 4 <= len(args) <= 13:
            errors.append(f"{label}: {prop[1]} PackedVector expects label/min/max triples")
            continue
        try:
            limit = lambda token: -float(token[3:].replace("_", ".")) if token.startswith("Neg") else float(token)
            actual[prop[1]] = [{"name": args[i].replace("_", " "), "slider": [limit(args[i + 1]), limit(args[i + 2])]}
                               for i in range(1, len(args), 3)]
        except ValueError:
            errors.append(f"{label}: {prop[1]} PackedVector has nonnumeric limits")
    if set(actual) != set(declarations):
        errors.append(f"{label}: PackedVector property declarations drift")
    for name, channels in actual.items():
        expected = [{"name": c["name"], "slider": c["slider"]} for c in declarations.get(name, {}).get("channels", [])]
        if channels != expected:
            errors.append(f"{label}: {name} packed channel labels/ranges differ from contract")
    return errors


def check_optional_inspector(package_root, policy, label):
    """Check both compiled variants, and keep LWGUI out of the always-on core."""
    errors = []
    editor_root = package_root / "Editor"
    for kind, constraint in (("Fallback", "!HO_HAS_LWGUI"), ("LWGUI", "HO_HAS_LWGUI")):
        folder = editor_root / kind
        definitions = list(folder.glob("*.asmdef"))
        if len(definitions) != 1:
            errors.append(f"{label}: {kind} must have one isolated Editor assembly")
            continue
        definition = read_json(definitions[0])
        if constraint not in definition.get("defineConstraints", []):
            errors.append(f"{label}: {kind} optional constraint missing")
        rules = definition.get("versionDefines", [])
        guards = [rule for rule in rules if rule.get("define") == "HO_HAS_LWGUI"]
        if len(guards) != 1 or guards[0].get("name") != policy["package"] or guards[0].get("expression") != policy["versionRange"]:
            errors.append(f"{label}: {kind} package version guard drift")
        refs = definition.get("references", [])
        if ("LWGUI" in refs) != (kind == "LWGUI"):
            errors.append(f"{label}: {kind} LWGUI assembly reference drift")
        text = "\n".join(path.read_text(encoding="utf-8-sig") for path in folder.glob("*.cs"))
        if kind == "LWGUI" and ": LWGUI.LWGUI" not in text:
            errors.append(f"{label}: installed Inspector must inherit upstream LWGUI")
        if kind == "Fallback" and "DefaultShaderProperty" not in text:
            errors.append(f"{label}: fallback must draw native properties without package drawers")
        if "ValidateMaterial" not in text or "AssignNewShaderToMaterial" not in text:
            errors.append(f"{label}: {kind} lost material validation callbacks")
    for path in editor_root.glob("*.asmdef"):
        if "LWGUI" in read_json(path).get("references", []):
            errors.append(f"{label}: optional framework referenced from always-on core")
    return errors


def check_camera_stencil(source, label):
    """Independent implementations must keep the same authored render-state ABI."""
    errors = []
    defaults = {"Ref": 0, "ReadMask": 255, "WriteMask": 255, "Comp": 8,
                "Pass": 0, "Fail": 0, "ZFail": 0}
    for prefix in ("_Stencil", "_OutlineStencil"):
        if prefix == "_OutlineStencil" and not re.search(prefix + r"Ref\s*\(", source):
            continue
        for suffix, expected in defaults.items():
            declaration = re.search(re.escape(prefix + suffix) + r'\s*\([^\n]*\)\s*=\s*([0-9.]+)', source)
            if not declaration or float(declaration[1]) != expected:
                errors.append(f"{label}: {prefix + suffix} must default to {expected}")
    camera_modes = {"UniversalForward", "UniversalForwardOnly", "HoOIT", "DepthOnly", "DepthNormals",
                    "DepthNormalsOnly", "MotionVectors", "HoGeometryBuffer", "HoObjectBuffer",
                    "HoGeometrySurfaceUnified", "HoGeometryCoverage", "HoSurfaceSemantic",
                    "HoSurfaceCorrelatedV1", "HoCharacterCapture"}
    # Remove comments/strings only when matching braces, retaining source positions.
    structural = re.sub(r'//[^\n]*|/\*[\s\S]*?\*/|"(?:\\.|[^"\\])*"',
                        lambda match: " " * len(match[0]), source)
    for match in re.finditer(r'\bPass\s*\{', structural):
        start = structural.index("{", match.start())
        depth, end = 1, start + 1
        while end < len(structural) and depth:
            depth += (structural[end] == "{") - (structural[end] == "}")
            end += 1
        body = source[start:end]
        mode = re.search(r'"LightMode"\s*=\s*"([^"]+)"', body)
        if not mode:
            continue
        mode = mode[1]
        stencil = re.search(r'\bStencil\s*\{([^}]+)\}', body)
        outline = mode in ("SRPDefaultUnlit", "HoGeometryBufferOutlineNormalDepth")
        prefix = "_OutlineStencil" if outline else "_Stencil"
        required = mode in camera_modes or outline and "_OutlineStencilRef" in source
        if required:
            for suffix in defaults:
                if not stencil or not re.search(r'\b' + suffix + r'\s*\[\s*' + prefix + suffix + r'\s*\]', stencil[1]):
                    errors.append(f"{label}: {mode} must bind {prefix + suffix}")
        elif mode in ("ShadowCaster", "Meta") or outline:
            if stencil:
                errors.append(f"{label}: {mode} must not inherit surface stencil")
    return errors


def check_source_order(source, order, spec, label):
    if spec["kind"] == "string-array":
        match = re.search(r'\b' + re.escape(spec["member"]) + r'\s*=\s*\{([^}]+)\}', source, re.S)
        actual = re.findall(r'"([^"\n]+)"', match.group(1)) if match else []
        return [] if actual == order else [f"{label}: source section array differs from contract"]
    anchors = spec.get("anchors", [])
    if len(anchors) != len(order):
        return [f"{label}: source anchor count differs from section order"]
    positions = [source.find(anchor) for anchor in anchors]
    if any(position < 0 for position in positions) or positions != sorted(set(positions)):
        return [f"{label}: actual source section anchors moved or disappeared"]
    return []


def check_order(order, expected, label):
    errors = []
    known = [name for name in order if not name.startswith("family.")]
    if len(known) != len(set(known)) or any(name not in expected for name in known):
        errors.append(f"{label}: duplicate or unknown common section ID")
    else:
        positions = [expected.index(name) for name in known]
        if positions != sorted(positions):
            errors.append(f"{label}: common section order drift")
    if "lighting" in known and "environment" in known and known.index("environment") != known.index("lighting") + 1:
        errors.append(f"{label}: environment must immediately follow lighting")
    return errors


def check(root, directories=None):
    baseline = read_json(root / "docs/material-platform/contract.json")
    errors = []
    fork = read_json(root / "LWGUI/package.json")
    if fork.get("name") != baseline["ui"]["package"] or fork.get("version") != baseline["ui"]["testedVersion"]:
        errors.append("LWGUI: fork identity/version differs from the tested Inspector contract")
    selected = directories or list(PARTICIPANTS)
    for directory in selected:
        errors.extend(check_package(root, directory, PARTICIPANTS[directory], baseline))
    if directories is None:
        # The Built-in companion shares the same Inspector policy without pretending
        # to be one of the seven URP material-family contract participants.
        errors.extend(check_optional_inspector(root / "Effect_BIRP", baseline["ui"], "Effect_BIRP"))
        birp = "\n".join(p.read_text(encoding="utf-8-sig") for p in (root / "Effect_BIRP/Runtime").rglob("*.shader"))
        effect = read_json(root / "Effect_URP/Documentation~/MaterialContract.json")["ui"].get("packedVectors", {})
        # The companion keeps the same controls for the Vector inputs that it implements.
        birp_fields = {name: spec for name, spec in effect.items()
                       if re.search(re.escape(name) + r'\s*\(\s*"[^"]*"\s*,\s*Vector\s*\)', birp)}
        errors.extend(check_packed_vectors(birp, birp_fields, "Effect_BIRP"))
        for source in (root / "Effect_BIRP/Runtime").rglob("*.shader"):
            errors.extend(check_foldout_defaults(source.read_text(encoding="utf-8-sig"),
                                                 "Effect_BIRP/" + source.name))
    released = {entry["path"] for entry in read_json(root / ".github/release-config.json")["packages"]}
    for directory in selected:
        if directory not in released:
            errors.append(f"{directory}: absent from release package list")
        if not (root / directory / "version_info.json.meta").is_file():
            errors.append(f"{directory}: missing tracked release metadata GUID")
    return errors


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, default=Path(__file__).resolve().parents[2])
    parser.add_argument("--package", action="append", choices=PARTICIPANTS)
    args = parser.parse_args()
    errors = check(args.root.resolve(), args.package)
    for error in errors:
        print(error, file=sys.stderr)
    if errors:
        return 1
    print("MATERIAL_CONTRACTS_OK " + ", ".join(args.package or PARTICIPANTS))
    return 0


if __name__ == "__main__":
    sys.exit(main())

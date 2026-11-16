#!/usr/bin/env python3
"""Merge exact Texture2D evidence into the maintained registry, metadata only.

Example (all inputs remain local and ignored)::

    python ZMD_URP/Tools~/merge_exact_texture_inventory.py \
      --payloads /local/exact-texture-payloads.json \
      --slots /local/physical-texture-slots.json \
      --contracts /local/effect-material-contracts.json --write

Only JSON metadata is read. Texture/bundle/shader bytes are neither read nor
copied; payload verification belongs to the exporter and Unity importer. The
request JSON supplies the already recorded original bundle hashes. Run
texture_registry.py --write --check after a successful merge.
"""
from __future__ import annotations

import argparse
from collections import Counter
from copy import deepcopy
import hashlib
import json
from pathlib import Path
import re
import sys

PACKAGE = Path(__file__).resolve().parents[1]
REGISTRY = PACKAGE / "Editor/EndfieldTextureRegistry.json"
EFFECT_SHADER = "HoShader/Endfield/URP/Effect"


def require(condition: bool, message: str) -> None:
    if not condition:
        raise ValueError(message)


def sha(raw: bytes) -> str:
    return hashlib.sha256(raw).hexdigest().upper()


def load(path: Path) -> tuple[object, str]:
    raw = path.read_bytes()
    return json.loads(raw.decode("utf-8-sig")), sha(raw)


def path_key(value: str) -> str:
    return value.replace("\\", "/").casefold()


def digest(value: str) -> str:
    require(isinstance(value, str) and re.fullmatch(r"[0-9a-fA-F]{64}", value) is not None,
            "Missing exact SHA256 evidence")
    return value.upper()


def signature(item: dict) -> tuple:
    require(all(type(item.get(k)) is int and item[k] > 0 for k in ("width", "height", "mipCount")),
            "Invalid Texture2D dimensions or mip count")
    require(type(item.get("sRGB")) is bool and isinstance(item.get("format"), str),
            "Texture2D format/color space must be explicit")
    return tuple(item[k] for k in ("format", "width", "height", "mipCount", "sRGB")) + (
        digest(item.get("payloadSha256", item.get("sha256"))),)


def unique(items: list[dict], key: str, label: str) -> dict[str, dict]:
    result = {item[key]: item for item in items}
    require(len(result) == len(items), "Duplicate " + label)
    return result


def append_unique(target: list[dict], items: list[dict]) -> int:
    before = len(target)
    for item in items:
        if item not in target:
            target.append(item)
    return len(target) - before


def slot_key(slot: dict) -> tuple:
    return (slot["material"], slot["name"], slot["nativeEntry"], slot["slot"],
            slot["textureIdentity"], slot["defaultWhite"])


def merge(document: dict, payloads: dict, request: dict, slots: list[dict], contracts: dict,
          files: list[dict], payload_hash: str, request_hash: str) -> tuple[dict, dict]:
    """Return a copy; conflicting evidence never partially mutates the input."""
    require(document.get("schemaVersion") == 1, "Unsupported maintained registry schema")
    require(payloads.get("schema") == "endfield-exact-texture-payloads-v1"
            and payloads.get("failures") == 0, "Require a complete exact texture export")
    require(request.get("schema") == "endfield-exact-texture-request-v1", "Unsupported request metadata")
    require(contracts.get("schema") == "endfield-endministrator-effect-material-contracts-v1",
            "Unsupported material/consumption contract metadata")
    build = payloads["sourceBuild"]
    require(request.get("sourceBuild") == contracts.get("sourceBuild") == build,
            "Texture, request and material metadata builds differ")
    require(digest(payloads["requestSHA256"]) == digest(request_hash), "Request bytes differ from export proof")
    require(any(digest(p["sha256"]) == digest(payload_hash) for p in contracts["proofs"]),
            "Material contract does not prove the exact payload-manifest bytes")
    textures = unique(payloads["textures"], "identity", "export Texture2D identity")
    required = unique(request["textures"], "identity", "request Texture2D identity")
    imported = unique(contracts["textures"], "identity", "material Texture2D identity")
    materials = unique(contracts["materials"], "identity", "material identity")
    require(payloads.get("exported") == len(textures) and textures.keys() == required.keys() == imported.keys(),
            "Requested, exported and material-contract Texture2D sets differ")
    expected = [{"material": m["identity"], "name": m["name"], "nativeEntry": m["nativeEntry"],
                 "slot": t["name"], "textureIdentity": t["identity"], "defaultWhite": t["defaultWhite"]}
                for m in materials.values() if m["supported"] for t in m["textures"]]
    require(Counter(map(slot_key, slots)) == Counter(map(slot_key, expected)),
            "Physical slots differ from the exact supported material contracts")
    require(len({(s["material"], s["slot"]) for s in slots}) == len(slots), "Duplicate physical material slot")
    for slot in slots:
        require(type(slot["defaultWhite"]) is bool, "Default texture policy must be explicit")
        require((slot["textureIdentity"] == "") if slot["defaultWhite"] else slot["textureIdentity"] in textures,
                "White defaults have no source identity; all original textures need exact evidence")
    bundles = unique(request["bundles"], "path", "source bundle path")
    bundle_lookup = {path_key(k): v for k, v in bundles.items()}
    result = deepcopy(document)
    resources = result.setdefault("sourceResources", [])
    before = len(resources)
    identity_index: dict[tuple, dict] = {}
    for resource in resources:
        signature(resource)
        for identity in resource.get("sourceIdentities", []):
            key = (resource["sourceBuild"], identity["identity"])
            require(key not in identity_index, "An exact source identity is already duplicated in the registry")
            identity_index[key] = resource
    active_slots = {s["property"]: s["id"] for s in result["slots"] if s["shader"] == EFFECT_SHADER}
    stats = {"inputTextures": len(textures), "physicalContractSlots": len(slots),
             "originalTextureBindings": sum(not s["defaultWhite"] for s in slots),
             "defaultWhiteSlots": sum(s["defaultWhite"] for s in slots),
             "addedSourceIdentities": 0, "addedObservedConsumers": 0, "addedSourceReferences": 0,
             "supplementedSourceProofs": 0, "disambiguatedNames": []}
    used_resources = set()
    for identity, texture in sorted(textures.items()):
        require(texture.get("status") == "exported", "Texture is not successfully exported: " + identity)
        require(identity == texture["sourceCab"] + ":" + texture["sourcePathId"]
                == required[identity]["cab"] + ":" + required[identity]["pathId"], "Exact CAB/PathID mismatch")
        require(texture["name"] == required[identity]["name"] == imported[identity]["name"], "Original name mismatch")
        require(signature(texture) == signature(imported[identity]), "Imported texture metadata differs from exact export")
        header = texture["header"]
        # The exact exporter keeps `consumed` at the image-data boundary for
        # inline images and separately proves their trailing 16-byte empty
        # StreamingInfo. Accept only that explicit, decoded suffix contract.
        inline_suffix = (header.get("emptyInlineStreamSuffix") is True and header["inlineBytes"] > 0
                         and header["resourcePath"] == "" and header["resourceOffset"] == header["resourceBytes"] == 0
                         and header["consumed"] + 16 == header["objectBytes"])
        complete = header["consumed"] == header["objectBytes"] or inline_suffix
        require(texture.get("headerExactObjectConsumption") is True
                and header.get("exactObjectConsumption") is True and complete,
                "Texture header has unconsumed or unknown source bytes: " + identity)
        require(header["cab"] == texture["sourceCab"] and str(header["pathId"]) == texture["sourcePathId"]
                and (header["width"], header["height"], header["mipCount"], header["formatId"], header["colorSpace"])
                == (texture["width"], texture["height"], texture["mipCount"], texture["formatId"], int(texture["sRGB"])),
                "Exact header and payload descriptors disagree: " + identity)
        bundle = bundle_lookup.get(path_key(texture["sourceBundle"]))
        require(bundle is not None and type(bundle["bytes"]) is int and bundle["bytes"] > 0,
                "Missing original bundle metadata: " + identity)
        proof = {"bundle": texture["sourceBundle"], "bundleSha256": digest(bundle["sha256"]),
                 "header": deepcopy(header), "headerSourceSha256": digest(payload_hash),
                 "payloadSourceSha256": digest(payload_hash), "requestSourceSha256": digest(request_hash)}
        resource = identity_index.get((build, identity))
        if resource is not None:
            require(signature(resource) == signature(texture), "Exact CAB/PathID changed its texture payload/descriptor")
        else:
            matches = [r for r in resources if r["sourceBuild"] == build and signature(r) == signature(texture)]
            require(len(matches) <= 1, "Ambiguous legacy resources with the same exact payload/descriptor")
            resource = matches[0] if matches else None
        if resource is None:
            name = texture["name"]
            if any(r["sourceBuild"] == build and r["name"] == name for r in resources):
                name += " [" + digest(texture["sha256"])[:12] + "]"
                require(not any(r["sourceBuild"] == build and r["name"] == name for r in resources),
                        "Deterministic payload name suffix collision")
                stats["disambiguatedNames"].append({"sourceName": texture["name"], "registryName": name})
            resource = {"sourceBuild": build, "name": name, "format": texture["format"],
                        **{k: texture[k] for k in ("width", "height", "mipCount", "sRGB")},
                        "payloadSha256": digest(texture["sha256"]), "originalSlots": [], "originalMaterials": []}
            if name != texture["name"]:
                resource["sourceNames"] = [texture["name"]]
            resources.append(resource)
        used_resources.add(id(resource))
        source_names = set(resource.get("sourceNames", [resource["name"]])); source_names.add(texture["name"])
        if len(source_names) > 1 or resource["name"] != texture["name"]:
            resource["sourceNames"] = sorted(source_names)
        identities = resource.setdefault("sourceIdentities", [])
        prior = next((v for v in identities if v["identity"] == identity), None)
        if prior is None:
            identities.append({"identity": identity, "cab": texture["sourceCab"], "pathId": texture["sourcePathId"], **proof})
            stats["addedSourceIdentities"] += 1
        elif any(prior.get(k) != v for k, v in proof.items()):
            stats["supplementedSourceProofs"] += append_unique(prior.setdefault("additionalSources", []), [proof])
        identity_index[(build, identity)] = resource
        observed = [{"material": materials[s["material"]]["name"], "materialIdentity": s["material"],
                     "property": s["slot"], "nativeEntry": s["nativeEntry"],
                     "parameterEntry": materials[s["material"]]["parameterEntry"]}
                    for s in slots if not s["defaultWhite"] and s["textureIdentity"] == identity]
        references = [{"material": m["name"], "materialIdentity": m["identity"], "property": t["slot"]}
                      for m in materials.values() for t in m["sourceTextureReferences"]
                      if t.get("identity", {}).get("key") == identity]
        stats["addedObservedConsumers"] += append_unique(resource.setdefault("observedConsumers", []), observed)
        stats["addedSourceReferences"] += append_unique(resource.setdefault("sourceReferences", []), references)
        resource["originalSlots"] = sorted(set(resource["originalSlots"]) | {x["property"] for x in observed + references})
        resource["originalMaterials"] = sorted(set(resource["originalMaterials"]) | {x["material"] for x in observed + references})
        require(all(x["property"] in active_slots for x in observed), "Consumed Effect slot has no maintained stable slot ID")
        resource["consumerSlots"] = sorted(set(resource.get("consumerSlots", [])) | {active_slots[x["property"]] for x in observed})
    accepted = sum(m["supported"] for m in materials.values())
    manifest = {"sourceBuild": build,
                "source": "Exact Endministrator VFXBaseV2 metadata only: source CAB/PathID, complete Texture2D headers and original bundle/payload hashes. Observed consumers are the " + str(accepted) + " accepted material-program contracts; closed/withheld source references remain distinct. Not full-sequence or rendering parity.",
                "inputTextureCount": stats["inputTextures"], "physicalContractSlotCount": stats["physicalContractSlots"],
                "originalTextureBindingCount": stats["originalTextureBindings"], "defaultWhiteSlotCount": stats["defaultWhiteSlots"],
                "files": files}
    append_unique(result.setdefault("sourceInventoryManifests", []), [manifest])
    # Keep the established inventory order. Append only new exact resources;
    # repeated imports must not reorder unrelated actors' evidence blocks.
    result["sourceResources"] = resources
    stats.update({"sourceResourceCountBefore": before, "sourceResourceCountAfter": len(resources),
                  "netAddedResources": len(resources) - before, "inputResourcesRepresented": len(used_resources)})
    return result, stats


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--payloads", type=Path, required=True)
    parser.add_argument("--slots", type=Path, required=True)
    parser.add_argument("--contracts", type=Path, required=True)
    parser.add_argument("--request", type=Path, help="Defaults to the export manifest's request path")
    parser.add_argument("--registry", type=Path, default=REGISTRY)
    parser.add_argument("--write", action="store_true", help="Write the merged metadata; otherwise dry-run")
    parser.add_argument("--report", type=Path, help="Optional local JSON report")
    args = parser.parse_args()
    payloads, payload_hash = load(args.payloads)
    request_path = args.request or Path(payloads["request"])
    request, request_hash = load(request_path)
    slots, slots_hash = load(args.slots)
    contracts, contracts_hash = load(args.contracts)
    document, before_hash = load(args.registry)
    files = [{"name": p.name, "sha256": h.lower()} for p, h in (
        (args.payloads, payload_hash), (request_path, request_hash), (args.slots, slots_hash), (args.contracts, contracts_hash))]
    merged, stats = merge(document, payloads, request, slots, contracts, files, payload_hash, request_hash)
    from texture_registry import validate
    errors = validate(merged)
    require(not errors, "Maintained registry validation failed: " + "; ".join(errors))
    changed = document != merged
    if args.write and changed:
        args.registry.write_text(json.dumps(merged, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    report = {"schema": "endfield-exact-texture-inventory-merge-v1", "passed": True, "metadataOnly": True,
              "writeRequested": args.write, "changed": changed, "registrySha256Before": before_hash,
              "registrySha256After": sha(args.registry.read_bytes()) if args.write else None,
              **stats, "scope": "Exact metadata and material-consumption consistency; no raw payload/bundle bytes read, no GPU or visual parity claim."}
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, ensure_ascii=False, indent=2))
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (KeyError, TypeError, ValueError) as error:
        print(json.dumps({"passed": False, "error": str(error)}, ensure_ascii=False), file=sys.stderr)
        sys.exit(1)

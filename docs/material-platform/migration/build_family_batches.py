"""Prepare new in-place family plans from concrete, compatible clone previews.

Shared role rows are excluded. Every emitted plan needs a fresh preview in its
destination project; clone reports cannot be applied to a different project.
"""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path
import re


def build(paths, project, prefix):
    rows, proposals, evidence, referenced = {}, {}, [], set()
    template = None
    for path in paths:
        report = json.loads(path.read_text(encoding="utf-8-sig"))
        plan = report["sourcePlan"]
        template = template or plan
        if plan["sourceInventorySha256"] != template["sourceInventorySha256"] or plan["nativeAuditSha256"] != template["nativeAuditSha256"]:
            raise ValueError("Reports use different source inventories.")
        evidence.append({"path": path.resolve().as_posix(), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()})
        for row in plan["rows"]:
            previous = rows.get(row["sourceGuid"])
            if previous and any(previous[key] != row[key] for key in ("assetPath", "sourceSha256", "sourceMetaSha256", "targetFamily")):
                raise ValueError("Reports disagree on source identity or anchor family: " + row["sourceGuid"])
            rows[row["sourceGuid"]] = row
        referenced.update(action["targetSourceGuid"] for action in plan.get("slotActions", []))
        for proposal in report["proposals"]:
            proposals[(proposal["sourceGuid"], proposal["targetFamily"])] = proposal
    batches, pending = {}, []
    for guid, row in rows.items():
        family_proposals = [p for (source, _), p in proposals.items() if source == guid]
        blocked = sorted({value.split(":", 1)[0] for p in family_proposals for value in p.get("blockers", [])})
        reasons = list(blocked)
        if row.get("requiresSlotFork") or guid in referenced:
            reasons.append("SHARED_ROLE_OWNER_BATCH")
        if (guid, row["targetFamily"]) not in proposals:
            reasons.append("MISSING_ANCHOR_PROPOSAL")
        if reasons:
            pending.append({"sourceGuid": guid, "assetPath": row["assetPath"], "targetFamily": row["targetFamily"], "reasons": reasons})
            continue
        family = row["targetFamily"]
        if family not in batches:
            batches[family] = {key: template[key] for key in ("schemaVersion", "sourceInventoryPath", "sourceInventorySha256", "nativeAuditPath", "nativeAuditSha256")}
            batches[family].update(projectRoot=project, batchId=prefix + "-" + family.lower(), resolveReferenceOwners=False,
                                   retainMixedModelAnchors=False, rows=[], slotActions=[],
                                   globalRetirementNotes=["Prepared from concrete clone proposals; run a fresh preview in this project before review or Apply.",
                                                          "Only original-GUID in-place material rows. Shared role sources and reference owners are excluded from this batch."],
                                   readinessEvidence=evidence)
        copied = json.loads(json.dumps(row))
        copied.update(reviewed=False, acceptFamilyModelChanges=False, acceptedDifferences=[])
        batches[family]["rows"].append(copied)
    return batches, pending, evidence


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preview", type=Path, nargs="+", required=True, help="Earlier to later; a later concrete source/family proposal replaces the previous one.")
    parser.add_argument("--project-root", required=True)
    parser.add_argument("--batch-prefix", required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z0-9_-]+", args.batch_prefix):
        parser.error("Batch prefix must contain letters, digits, underscore or hyphen.")
    if args.output.exists():
        parser.error("Use a new output directory.")
    batches, pending, evidence = build(args.preview, args.project_root.replace("\\", "/"), args.batch_prefix)
    args.output.mkdir(parents=True)
    for family, plan in batches.items():
        (args.output / (family.lower() + ".json")).write_text(json.dumps(plan, ensure_ascii=False, indent=2), encoding="utf-8")
    summary = {"status": "PreparedNeedsFreshPreview", "sourceCount": sum(len(plan["rows"]) for plan in batches.values()) + len(pending),
               "readyCounts": {family: len(plan["rows"]) for family, plan in batches.items()}, "pendingCount": len(pending),
               "pending": pending, "evidence": evidence, "reviewed": False, "applyReady": False}
    (args.output / "index.json").write_text(json.dumps(summary, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({key: summary[key] for key in ("sourceCount", "readyCounts", "pendingCount", "status")}))


if __name__ == "__main__":
    main()

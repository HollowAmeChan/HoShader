"""Write a new preview plan with explicitly bounded native model decisions.

These are product-model choices, not a claim of legacy pixel equivalence. The
output remains unreviewed and cannot suppress unrelated conversion blockers.
"""
import argparse
from collections import Counter
import hashlib
import json
from pathlib import Path


def select(preview, outline):
    plan = json.loads(json.dumps(preview["sourcePlan"]))
    rows = {row["sourceGuid"]: row for row in plan["rows"]}
    outlines = {row["guid"]: row for row in outline["materials"]}
    counts = Counter()
    for row in rows.values():
        if row.get("modelDecisions"):
            raise ValueError("Input already contains model decisions; review rather than replace them.")
        row["modelDecisions"] = []
        row["reviewed"] = row["acceptFamilyModelChanges"] = False
        row["acceptedDifferences"] = []
    for proposal in preview["proposals"]:
        row = rows[proposal["sourceGuid"]]
        family = proposal["targetFamily"]
        codes = {value.split(":", 1)[0] for value in proposal.get("blockers", [])}
        source = outlines[row["sourceGuid"]]
        decisions = []
        if "INVISIBLE_SOURCE" in codes:
            decisions.append(("PreserveHiddenCoverage", "Preserve the source material's hidden intent with a native Cloth cutout of zero coverage, with outline and emission disabled. "
                              "This deliberately removes the legacy RT ghost occlusion/hit behavior; it does not disable the whole shared Renderer."))
        active_shell = source["outlineVariant"] and (source["forwardPassEnabled"] or source["hoOutlinePassEnabled"])
        if active_shell and source["width"] == 0 and source["deleteMesh"] == 0:
            description = ("This imported shell has zero extrusion but a nonzero object-view bias. "
                           if source["bias"] != 0 else "This shell has zero extrusion and no object-view bias. ")
            decisions.append(("RetireZeroWidthOutline", description +
                              "Adopt the native family's explicit no-shell policy at zero width; any legacy coincident/backface or bias-only contribution is intentionally retired."))
        elif "OUTLINE_EYE" in codes:
            decisions.append(("RetireEyeOutline", "Use the dedicated Eye/face-overlay model without a hull pass. "
                              "Neighboring Skin/Cloth retain their own outlines; this Eye proposal deliberately retires the inherited generic lilToon shell."))
        if "TRANSPARENT_DEPTH_WRITE" in codes:
            decisions.append(("UseNativeTransparentDepth", "Use native Cloth/Hair transparent Forward depth-write Off. "
                              "Keep authored sorting and explicit Ho front-coverage policy; legacy transparent ZWrite On is intentionally replaced."))
        if "TWO_PASS_TRANSPARENCY" in codes:
            decisions.append(("ReplaceTwoPassTransparency", "Use the native transparent family in one double-sided pass (Cull Off). "
                              "Legacy front/back pass ordering is intentionally retired and still needs visual acceptance in the migrated scene."))
        for code, rationale in decisions:
            row["modelDecisions"].append({"targetFamily": family, "code": code, "rationale": rationale})
            counts[code] += 1
    for action in plan.get("slotActions", []):
        action["reviewed"] = False
    return plan, counts


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preview", type=Path, required=True)
    parser.add_argument("--outline-audit", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--batch-id", required=True)
    args = parser.parse_args()
    if args.output.exists():
        parser.error("Use a new plan path.")
    preview = json.loads(args.preview.read_text(encoding="utf-8-sig"))
    outline = json.loads(args.outline_audit.read_text(encoding="utf-8-sig"))
    plan, counts = select(preview, outline)
    plan["batchId"] = args.batch_id
    plan.setdefault("globalRetirementNotes", []).append("Named per-family decisions intentionally adopt native models; they are frozen into preview identity and never waive other blockers.")
    plan["modelDecisionEvidence"] = [{"path": path.resolve().as_posix(), "sha256": hashlib.sha256(path.read_bytes()).hexdigest()}
                                     for path in (args.preview, args.outline_audit)]
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(plan, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"sourceCount": len(plan["rows"]), "decisions": counts}))


if __name__ == "__main__":
    main()

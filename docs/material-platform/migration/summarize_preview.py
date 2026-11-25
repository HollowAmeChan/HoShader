"""Summarize concrete converter proposals without marking them reviewed."""
import argparse
from collections import Counter, defaultdict
import hashlib
import json
from pathlib import Path


def summarize(report_path):
    report = json.loads(report_path.read_text(encoding="utf-8-sig"))
    rows = {row["sourceGuid"]: row for row in report["sourcePlan"]["rows"]}
    actions = report["sourcePlan"].get("slotActions", [])
    groups, families, result = defaultdict(list), Counter(), []
    for proposal in report["proposals"]:
        row = rows[proposal["sourceGuid"]]
        blockers = proposal.get("blockers", [])
        codes = sorted({blocker.split(":", 1)[0] for blocker in blockers})
        item = {"sourceGuid": proposal["sourceGuid"], "sourcePath": row["assetPath"],
                "targetFamily": proposal["targetFamily"], "anchor": proposal["targetFamily"] == row["targetFamily"],
                "provisional": row.get("provisional", False), "requiresSlotFork": row.get("requiresSlotFork", False),
                "materialConversionClear": not blockers, "blockerCodes": codes, "blockers": blockers,
                "differences": proposal.get("differences", []), "resourceCount": len(proposal.get("resources", []))}
        result.append(item)
        families[proposal["targetFamily"]] += 1
        for code in codes:
            groups[code].append({key: item[key] for key in ("sourceGuid", "sourcePath", "targetFamily")})
    clear = [item for item in result if item["materialConversionClear"]]
    return {"schemaVersion": 1, "previewReport": report_path.resolve().as_posix(),
            "previewReportSha256": hashlib.sha256(report_path.read_bytes()).hexdigest(),
            "projectRoot": report["projectRoot"], "batchId": report["batchId"],
            "sourceCount": len(rows), "proposalCount": len(result), "families": dict(families),
            "clearMaterialProposals": len(clear), "blockedMaterialProposals": len(result) - len(clear),
            "clearAnchors": sum(item["anchor"] for item in clear),
            "slotActionCounts": dict(Counter(action["kind"] for action in actions)),
            "blockerCounts": {key: len(value) for key, value in sorted(groups.items())},
            "blockerGroups": dict(sorted(groups.items())), "proposals": result,
            "applyReady": False,
            "limitation": "Clear means material conversion only. Authoring owners, full plan review, model differences, final resource formats, packages and external dynamic consumers remain separate gates."}


def markdown(report):
    text = ["# Full material preview", "", f"Sources: {report['sourceCount']}; proposals: {report['proposalCount']}.", "",
            f"Material conversion clear: {report['clearMaterialProposals']}; blocked: {report['blockedMaterialProposals']}.", "",
            report["limitation"], "", "| Blocker | Proposals |", "| --- | ---: |"]
    text.extend(f"| {code} | {count} |" for code, count in report["blockerCounts"].items())
    text.extend(["", "## Material conversion clear", ""])
    text.extend(f"- {row['sourcePath']} → {row['targetFamily']}" for row in report["proposals"] if row["materialConversionClear"])
    return "\n".join(text) + "\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--report", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    if args.output.exists() or args.output.with_suffix(".md").exists():
        parser.error("Use a new output path.")
    result = summarize(args.report)
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
    args.output.with_suffix(".md").write_text(markdown(result), encoding="utf-8")
    print(json.dumps({key: result[key] for key in ("sourceCount", "proposalCount", "clearMaterialProposals", "blockedMaterialProposals", "blockerCounts")}))


if __name__ == "__main__":
    main()

"""Combine frozen replay rows for one production snapshot, preserving their authority."""
from __future__ import annotations

import argparse
import copy
import hashlib
import json
import re
from pathlib import Path


def digest(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest().upper()


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", action="append", required=True, metavar="LABEL=MANIFEST")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    sources, rows, names, adapter_modes = [], [], set(), set()
    for value in args.source:
        label, filename = value.split("=", 1)
        if not re.fullmatch(r"[a-z0-9-]+", label):
            raise ValueError("Use a short lowercase source label.")
        path = Path(filename).resolve(strict=True)
        source = json.loads(path.read_text(encoding="utf-8-sig"))
        facing = Path(source["facingReport"])
        facing_hash = digest(facing)
        if source.get("facingReportSha256", facing_hash).upper() != facing_hash:
            raise ValueError(f"Facing report identity changed: {path}")
        sources.append(dict(label=label, path=str(path), sha256=digest(path),
                            facingReport=str(facing), facingReportSha256=facing_hash,
                            rowCount=len(source["rows"])))
        for original in source["rows"]:
            row = copy.deepcopy(original)
            row["name"] = label + "--" + original["name"]
            if row["name"] in names:
                raise ValueError("Duplicate combined row name.")
            names.add(row["name"])
            # Only the reporting identifier changes. Expected outputs, original
            # resources, source flags, varyings and required controls stay exact.
            restored = copy.deepcopy(row)
            restored["name"] = original["name"]
            assert restored == original
            rows.append(row)
            adapter_modes.add(bool(original.get("varyings")))
    if len(adapter_modes) != 1:
        raise ValueError("Keep unmodified-vertex and explicit raw-varying runs separate.")
    result = dict(schema="endfield-frozen-consumer-aggregate-v1", sourceManifests=sources,
                  boundary="Frozen selected whole-PS fixtures under one production snapshot. "
                  "Only row reporting names are prefixed; all source inputs/expected values remain unchanged. "
                  "Not an original-model or final-scene parity assertion.",
                  facingReport=sources[0]["facingReport"],
                  facingReportSha256=sources[0]["facingReportSha256"], rows=rows)
    if args.output.exists():
        assert json.loads(args.output.read_text(encoding="utf-8-sig")) == result, "Refusing to replace different evidence."
    else:
        args.output.parent.mkdir(parents=True, exist_ok=True)
        args.output.write_text(json.dumps(result, indent=2), encoding="utf-8")
    assert json.loads(args.output.read_text(encoding="utf-8")) == result
    print(json.dumps(dict(path=str(args.output.resolve()), sha256=digest(args.output), rows=len(rows),
                          sourceManifests=len(sources), rawVaryingAdapter=adapter_modes.pop())))


if __name__ == "__main__":
    main()

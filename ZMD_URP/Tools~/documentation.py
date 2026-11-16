#!/usr/bin/env python3
"""Check the two ZMD documentation sets and their evidence indexes, offline.

Archive catalog paths and technique evidenceDocs are repository-relative;
texture-registry evidence paths are relative to ZMD_URP/Documentation~.
No Unity process, network request, asset import or source rewrite is performed.
"""
from __future__ import annotations

import argparse
from collections import Counter
import hashlib
import html
import json
from pathlib import Path, PureWindowsPath
import re
import sys
import unicodedata
from urllib.parse import unquote


ROOT = Path(__file__).resolve().parents[2]
PACKAGES = (ROOT / "ZMD_URP", ROOT / "ZMD_viewer")
HEX256 = re.compile(r"[0-9a-fA-F]{64}")
BASELINE_TECHNIQUE_IDS = set("""
SURF-001 SURF-002 SURF-010 SURF-020 SURF-030 SURF-031 SURF-040 SURF-041 SURF-050 SURF-060 SURF-070 SURF-080
LIGHT-001 LIGHT-002 LIGHT-010 LIGHT-011 LIGHT-020 LIGHT-030
PIPE-001 PIPE-010 PIPE-020 PIPE-021 PIPE-022 PIPE-030 PIPE-040 PIPE-041 PIPE-090
POST-001 POST-002 GEOM-001 STAGE-001 STAGE-002 STAGE-003 MOTION-001 MOTION-002 PHYS-001
""".split())
ESCAPE = re.compile(r"\\([!\"#$%&'()*+,\-./:;<=>?@\[\]^_`{|}~\\])")


def blank(value: str) -> str:
    return re.sub(r"[^\n]", " ", value)


def without_blocks(text: str) -> str:
    """Preserve offsets/lines while masking fenced and standalone indented code."""
    result, fence, indented, previous_blank = [], None, False, True
    for line in text.splitlines(keepends=True):
        marker = re.match(r"^ {0,3}(?:>\s*)?(`{3,}|~{3,})", line)
        if fence:
            result.append(blank(line))
            if re.match(r"^ {0,3}(?:>\s*)?" + re.escape(fence[0]) + r"{" + str(len(fence)) + r",}\s*$", line):
                fence = None
        elif marker:
            fence = marker.group(1)
            result.append(blank(line))
        elif (line.startswith("    ") or line.startswith("\t")) and (indented or previous_blank) \
                and not re.match(r"\s*(?:[-+*]|\d+[.)])\s", line):
            result.append(blank(line)); indented = True
        else:
            result.append(line); indented = False
        previous_blank = not line.strip()
    return re.sub(r"<!--[\s\S]*?-->", lambda m: blank(m.group()), "".join(result))


def without_inline_code(text: str) -> str:
    return re.sub(r"(?<!`)(`+)(?!`)([\s\S]*?)\1(?!`)", lambda m: blank(m.group()), text)


def anchors(text: str) -> set[str]:
    body = without_blocks(text)
    found = set(re.findall(r"<(?:a|h[1-6])\b[^>]*\b(?:id|name)=[\"']([^\"']+)[\"']", body, re.I))
    headings, lines = [], body.splitlines()
    for i, line in enumerate(lines):
        match = re.match(r"^ {0,3}#{1,6}\s+(.+?)\s*#*\s*$", line)
        if match:
            headings.append(match.group(1))
        elif i and re.fullmatch(r" {0,3}(?:={3,}|-{3,})\s*", line):
            previous = lines[i - 1].strip()
            if previous and not previous.startswith(("|", "#", ">", "-", "*", "+")):
                headings.append(previous)
    used: set[str] = set()
    for heading in headings:
        heading = re.sub(r"!?\[([^\]]*)\]\([^)]*\)", r"\1", heading)
        heading = re.sub(r"<[^>]*>", "", heading)
        heading = re.sub(r"(?<!\w)_{1,3}(.+?)_{1,3}(?!\w)", r"\1", heading)
        heading = html.unescape(ESCAPE.sub(r"\1", heading)).lower().replace("`", "").replace("*", "")
        slug = "".join("-" if c.isspace() else c for c in heading
                       if c.isspace() or c in "_-" or unicodedata.category(c)[0] in "LNM")
        candidate, number = slug, 0
        while candidate in used:
            number += 1
            candidate = f"{slug}-{number}"
        used.add(candidate); found.add(candidate)
    return found


def destination(body: str) -> str:
    match = re.match(r"\s*(?:<([^>]*)>|((?:\\.|[^\s])+))", body)
    return (match.group(1) if match.group(1) is not None else match.group(2)) if match else ""


def references(text: str):
    """Yield (line, destination, missing-reference-label) for links and images."""
    body = without_inline_code(without_blocks(text))
    normalize = lambda value: re.sub(r"\s+", " ", html.unescape(value)).strip().casefold()
    definitions, spans = {}, []
    for match in re.finditer(r"^ {0,3}\[([^\]\n]+)\]:[ \t]*(<?[^\n]+)", body, re.M):
        definitions[normalize(match.group(1))] = destination(match.group(2))
        spans.append(match.span())
    consumed = 0
    for match in re.finditer(r"!?\[([^\]\n]*)\]", body):
        if match.start() < consumed or any(a <= match.start() < b for a, b in spans):
            continue
        end, target, missing = match.end(), None, None
        if end < len(body) and body[end] == "(":
            depth, at, angle = 1, end + 1, False
            while at < len(body) and depth:
                char = body[at]
                if char == "\\":
                    at += 2; continue
                if char == "<": angle = True
                elif char == ">": angle = False
                elif not angle:
                    if char == "(": depth += 1
                    elif char == ")": depth -= 1
                at += 1
            if depth == 0:
                target = destination(body[end + 1:at - 1])
                consumed = at
        elif end < len(body) and body[end] == "[":
            close = body.find("]", end + 1)
            if close >= 0:
                label = normalize(body[end + 1:close] or match.group(1))
                target, missing = definitions.get(label), label if label not in definitions else None
                consumed = close + 1
        else:
            target = definitions.get(normalize(match.group(1)))
        if target is not None or missing:
            yield body.count("\n", 0, match.start()) + 1, target or "", missing


class Audit:
    def __init__(self, check_local: bool):
        self.check_local = check_local
        self.counts: Counter = Counter()
        self.errors: list[dict] = []
        self.warnings: list[dict] = []
        self.local: dict[str, dict] = {}
        self.anchor_cache: dict[Path, set[str]] = {}

    def issue(self, kind, source, target="", line=None, warning=False):
        item = {"kind": kind, "file": self.name(source), "target": str(target)}
        if line is not None: item["line"] = line
        (self.warnings if warning else self.errors).append(item)

    @staticmethod
    def name(path):
        path = Path(path).resolve()
        return path.relative_to(ROOT).as_posix() if path.is_relative_to(ROOT) else str(path)

    @staticmethod
    def ignored_evidence(path):
        """Known local-evidence roots from this repository's ignore contract."""
        parts = tuple(part.casefold() for part in path.relative_to(ROOT).parts)
        if parts[:1] in (("research",), ("research~",)): return True
        if "tests~" in parts and set(parts) & {"unityproject", "testresults"}: return True
        if parts[:2] == ("tests~", "zmd_urp") and len(parts) > 2:
            return parts[2] not in {"editor", "runtime", "shaders", "tools", "nativepreview", ".gitignore", "readme.md", "retargeting.md"}
        if parts[:2] == ("zmd_viewer", "tests~") and len(parts) > 2:
            return parts[2] not in {"editor", "runtime", "readme.md"}
        return False

    def link(self, source, target, line=None, base=None, metadata=False):
        target = html.unescape(ESCAPE.sub(r"\1", target.strip()))
        windows = bool(PureWindowsPath(target).drive)
        absolute = windows or Path(target).is_absolute()
        if metadata and (absolute or re.match(r"^[a-zA-Z][\w+.-]*:", target)):
            self.issue("non-relative-evidence-path", source, target, line)
            return
        if target.startswith("//") or (not windows and re.match(r"^[a-zA-Z][\w+.-]*:", target)):
            if metadata: self.issue("non-relative-evidence-path", source, target, line)
            else: self.counts["externalLinksSkipped"] += 1
            return
        filename, separator, fragment = target.partition("#")
        filename = unquote(filename.split("?", 1)[0]).replace("\\", "/")
        path = (Path(filename) if windows or Path(filename).is_absolute()
                else (base or source.parent) / filename).resolve() if filename else source.resolve()
        local = windows or not path.is_relative_to(ROOT) or self.ignored_evidence(path)
        if local and not metadata:
            self.counts["localEvidenceLinks"] += 1
            self.local.setdefault(str(path), {"path": str(path), "checked": self.check_local, "exists": None})
            if not self.check_local: return
            exists = path.exists(); self.local[str(path)]["exists"] = exists
            if not exists:
                self.issue("missing-local-evidence", source, target, line)
                return
        elif not path.is_relative_to(ROOT):
            self.issue("evidence-outside-repository", source, target, line)
            return
        elif not path.exists():
            self.issue("missing-repository-target", source, target, line)
            return
        self.counts["repositoryLinksChecked" if not local else "localEvidenceLinksChecked"] += 1
        if separator and fragment:
            markdown = path / "README.md" if path.is_dir() else path
            if markdown.suffix.lower() in {".md", ".markdown"} and markdown.is_file():
                if markdown not in self.anchor_cache:
                    try: self.anchor_cache[markdown] = anchors(markdown.read_text(encoding="utf-8-sig"))
                    except (OSError, UnicodeError) as error:
                        self.issue("unreadable-anchor-target", source, f"{target}: {error}", line)
                        return
                self.counts["anchorsChecked"] += 1
                if unquote(fragment) not in self.anchor_cache[markdown]:
                    self.issue("missing-markdown-anchor", source, target, line)

    def read_json(self, path):
        try:
            return json.loads(path.read_text(encoding="utf-8-sig"))
        except (OSError, ValueError) as error:
            self.issue("invalid-json", path, str(error))
            return None

    def indexes(self):
        registry = PACKAGES[0] / "Editor/EndfieldTextureRegistry.json"
        data = self.read_json(registry)
        if data is not None and not isinstance(data, dict):
            self.issue("invalid-registry-shape", registry)
        elif isinstance(data, dict):
            evidence = []
            for key in ("slots", "runtimeInputs"):
                entries = data.get(key)
                if not isinstance(entries, list):
                    self.issue("invalid-registry-shape", registry, key)
                    continue
                for entry in entries:
                    if not isinstance(entry, dict):
                        self.issue("invalid-registry-shape", registry, key)
                        continue
                    values = entry.get("evidence", [] if key == "slots" else "")
                    if key == "slots" and not isinstance(values, list):
                        self.issue("invalid-registry-evidence", registry, values)
                    else:
                        evidence.extend(values if key == "slots" else [values])
            for value in evidence:
                self.counts["registryEvidenceReferences"] += 1
                if isinstance(value, str) and value:
                    self.link(registry, value, base=PACKAGES[0] / "Documentation~", metadata=True)
                else: self.issue("invalid-registry-evidence", registry, value)
        techniques = PACKAGES[0] / "Documentation~/TechnicalAudit/techniques.json"
        data = self.read_json(techniques)
        if data is not None and (not isinstance(data, dict) or not isinstance(data.get("techniques"), list)):
            self.issue("invalid-techniques-shape", techniques)
        elif isinstance(data, dict):
            entries = data["techniques"]
            ids = [entry.get("id") if isinstance(entry, dict) else None for entry in entries]
            self.counts["techniques"] = len(ids)
            # New source-backed techniques may extend the index. Pin the
            # original identities rather than a count that forbids expansion.
            valid_ids = {value for value in ids if isinstance(value, str)}
            if any(not isinstance(value, str) or re.fullmatch(r"[A-Z]+-\d{3}", value) is None for value in ids) or len(valid_ids) != len(ids) or not BASELINE_TECHNIQUE_IDS <= valid_ids:
                self.issue("invalid-technique-ids", techniques, "Expected unique CATEGORY-000 IDs preserving every baseline stable ID.")
            for entry in entries:
                values = entry.get("evidenceDocs") if isinstance(entry, dict) else None
                if not isinstance(values, list):
                    self.issue("invalid-technique-evidence", techniques, entry)
                    continue
                for value in values:
                    self.counts["techniqueEvidenceReferences"] += 1
                    if isinstance(value, str) and value:
                        self.link(techniques, value, base=ROOT, metadata=True)
                    else: self.issue("invalid-technique-evidence", techniques, value)

    def catalogs(self):
        seen = set()
        for package in PACKAGES:
            path = package / "Documentation~/Archive/catalog.json"
            if not path.is_file():
                self.issue("archive-catalog-not-yet-present", path, warning=True)
                continue
            data = self.read_json(path)
            if data is None: continue
            self.counts["archiveCatalogs"] += 1
            if not isinstance(data, dict) or data.get("schema") != "hoshader.zmd.documentation-archive.v1" or not isinstance(data.get("entries"), list):
                self.issue("invalid-archive-catalog-schema", path)
                continue
            for entry in data["entries"]:
                self.counts["archiveEntries"] += 1
                if not isinstance(entry, dict):
                    self.issue("invalid-archive-entry", path, entry)
                    continue
                archived = entry.get("archivedPath")
                original = entry.get("originalPath")
                if any(not isinstance(value, str) or not value.strip() for value in (archived, original, entry.get("category"))) or not isinstance(entry.get("originalTracked"), bool):
                    self.issue("invalid-archive-entry", path, archived)
                    continue
                if any(char in value for value in (original, archived) for char in "#?"):
                    self.issue("invalid-archive-path", path, archived)
                    continue
                if PureWindowsPath(original).drive or Path(original).is_absolute() or re.match(r"^[a-zA-Z][\w+.-]*:", original) or not (ROOT / original).resolve().is_relative_to(ROOT):
                    self.issue("non-relative-archive-original", path, original)
                self.link(path, archived, base=ROOT, metadata=True)
                target = (ROOT / archived).resolve()
                if not target.is_relative_to(ROOT) or not target.is_file():
                    if target.is_dir(): self.issue("archive-target-not-file", path, archived)
                    continue
                if target in seen: self.issue("duplicate-archive-path", path, archived)
                seen.add(target)
                for key in ("sourceSha256", "archivedSha256"):
                    digest = entry.get(key, "")
                    if not digest:
                        self.issue("archive-hash-not-yet-populated", path, f"{archived}:{key}", warning=True)
                    elif not isinstance(digest, str) or not HEX256.fullmatch(digest):
                        self.issue("invalid-archive-sha256", path, f"{archived}:{key}")
                    elif key == "archivedSha256" and target.is_file() and target.is_relative_to(ROOT):
                        actual = hashlib.sha256(target.read_bytes()).hexdigest()
                        if actual != digest.lower(): self.issue("archive-hash-mismatch", path, archived)
                # originalPath may still be a maintained current document: never
                # require its deletion or compare its new contents to sourceSha256.

    def run(self):
        files = {ROOT / "README.md", ROOT / "docs/README.md", ROOT / "Tests~/ZMD_URP/README.md",
                 ROOT / "Tests~/ZMD_URP/Retargeting.md", ROOT / "Tests~/ZMD_URP/NativePreview/README.md"}
        files.update((ROOT / "Tests~/ZMD_URP/Tools").rglob("*.md"))
        for package in PACKAGES:
            files.update((package / "README.md", package / "LICENSE.md"))
            files.update((package / "Documentation~").rglob("*.md"))
            for optional in (package / "Tests~/README.md", ROOT / "Tests~" / package.name / "README.md"):
                if optional.is_file(): files.add(optional)
        for path in sorted(files):
            if not path.is_file():
                self.issue("missing-document", path)
                continue
            self.counts["markdownFiles"] += 1
            try: text = path.read_text(encoding="utf-8-sig")
            except (OSError, UnicodeError) as error:
                self.issue("unreadable-document", path, str(error)); continue
            for line, target, missing in references(text):
                self.counts["markdownLinks"] += 1
                if missing: self.issue("undefined-reference-link", path, missing, line)
                else: self.link(path, target, line)
        self.indexes(); self.catalogs()
        return {"schema": "hoshader.zmd.documentation-audit.v1", "passed": not self.errors,
                "scope": "Offline documentation/index/archive integrity only; no Unity, GPU or rendering parity claim.",
                "counts": dict(sorted(self.counts.items())), "errorCount": len(self.errors), "warningCount": len(self.warnings),
                "errors": self.errors, "warnings": self.warnings,
                "localEvidence": {"checked": self.check_local, "paths": list(self.local.values())}}


def main() -> int:
    # Keep redirected CLI/report bytes consistent on Windows CP936 consoles.
    if hasattr(sys.stdout, "reconfigure"): sys.stdout.reconfigure(encoding="utf-8")
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Check maintained docs, links, evidence indexes and archive hashes")
    parser.add_argument("--check-local-evidence", action="store_true", help="Also require optional machine-local evidence paths to exist")
    parser.add_argument("--report", type=Path, help="Write the same JSON result to an explicit output path")
    args = parser.parse_args()
    if not args.check: parser.error("Use --check; this tool never rewrites documentation.")
    report = Audit(args.check_local_evidence).run()
    rendered = json.dumps(report, ensure_ascii=False, indent=2) + "\n"
    if args.report:
        args.report.parent.mkdir(parents=True, exist_ok=True)
        args.report.write_text(rendered, encoding="utf-8")
    print(rendered, end="")
    return 0 if report["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())

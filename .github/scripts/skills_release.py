"""Create a standalone collection of individually installable AI skills."""

from __future__ import annotations

import ast
from datetime import datetime
import hashlib
import json
from pathlib import Path, PurePosixPath
import posixpath
import re
import subprocess
from urllib.parse import quote, unquote, urlsplit
import zipfile


SKILLS = ".agents/skills"
MOTION = "ho-live-motion"
ENGINE = f"{MOTION}/references/engine/"
WORKER = f"{MOTION}/scripts/HoMotionWorker.cs"
HOST = f"{MOTION}/scripts/motion_host.py"
# Do not use the UPM directory filter: it deliberately excludes .agents/.
IGNORED = {"__pycache__", "node_modules", "desktop.ini", "thumbs.db", "credentials.json"}
EXCLUDED = {".pyc", ".pyo", ".bak", ".tmp", ".log", ".pem", ".pfx", ".key", ".env", ".tgz", ".zip"}
# Skip literal examples before matching links, reference definitions and HTML attributes.
LINK = re.compile(
    r'(?P<example>^[ \t]*(?P<fence>```|~~~)[^\n]*\n.*?^[ \t]*(?P=fence)[ \t]*\r?$|`[^`\n]+`)'
    r'|(?P<start>\]\(|^[ \t]*\[[^]]+\]:[ \t]+|(?:src|href)=")(?P<url><[^>\n]+>|[^)>\s"]+)',
    re.M | re.S,
)


def tracked_files(root: Path, sources=()):
    """Read the index even for --worktree. Private drafts never enter the skill zip."""
    git = ["git", "-C", str(root)]
    paths = sources or (SKILLS, "LICENSE.md")
    records = subprocess.check_output(git + ["ls-files", "--stage", "-z", "--", *paths])
    seen = set()
    for row in records.decode("utf-8").split("\0"):
        if not row:
            continue
        header, source = row.split("\t", 1)
        mode, oid, stage = header.split()
        path = PurePosixPath(source)
        if sources:
            if source not in sources:
                raise ValueError(f"Unexpected motion source: {source}")
        elif source != "LICENSE.md":
            path = path.relative_to(SKILLS)
            if len(path.parts) < 2 or path.suffix.lower() in EXCLUDED:
                continue
            if any(part.startswith(".") or part.lower() in IGNORED for part in path.parts):
                continue
        if mode not in {"100644", "100755"} or stage != "0":
            raise ValueError(f"Expected a regular tracked file: {source}")
        if re.search(r'[\\:<>"|?*\x00-\x1f]', source) or any(p.endswith((" ", ".")) for p in path.parts):
            raise ValueError(f"Unsafe skill path: {source}")
        if source.casefold() in seen:
            raise ValueError(f"Case-insensitive path collision: {source}")
        seen.add(source.casefold())
        data = subprocess.check_output(git + ["cat-file", "blob", oid])
        if data.startswith(b"version https://git-lfs.github.com/spec/v1"):
            raise ValueError(f"Skill files must be stored directly in Git, not as an LFS pointer: {source}")
        yield str(path), data, int(mode, 8)


def motion_sources(host: bytes) -> dict[str, str]:
    """Use the indexed host's allowlist, without executing the script at build time."""
    tree = ast.parse(host.decode("utf-8-sig"))
    found = [node.value for node in tree.body if isinstance(node, ast.Assign)
             and any(isinstance(t, ast.Name) and t.id == "CORE" for t in node.targets)]
    names = ast.literal_eval(found[0]) if len(found) == 1 else None
    if (not isinstance(names, (list, tuple)) or not names
            or not all(isinstance(n, str) and re.fullmatch("[A-Za-z0-9]+", n) for n in names)
            or len({n.casefold() for n in names}) != len(names)):
        raise ValueError(f"Invalid motion engine CORE in {HOST}")
    return {f"HoLive/Editor/Motion/HoMotion{n}.cs": ENGINE + f"HoMotion{n}.cs" for n in names}


def bundle_motion(root: Path, files: dict, modes: dict):
    if f"{MOTION}/SKILL.md" not in files:
        return
    if not files.get(WORKER) or not files.get(HOST):
        raise ValueError("Incomplete ho-live-motion worker or host")
    if any(p.casefold().startswith(ENGINE) for p in files):
        raise ValueError("The motion engine is generated from HoLive, remove the copied sources")
    required = motion_sources(files[HOST])
    for source, data, mode in tracked_files(root, tuple(required)):
        path = required[source]
        files[path], modes[path] = data, mode
    missing = [p for p, dest in required.items() if not files.get(dest)]
    if missing:
        raise ValueError(f"Missing tracked motion sources: {missing}")


def portable_markdown(source: str, data: bytes, repo: str, commit: str, included: set[str]) -> bytes:
    """Preserve in-skill links. Other skills, repo manuals and sources may not be installed."""
    base = source.split("/")[0] + "/"

    def replace(match):
        if match["example"]:
            return match[0]
        link = urlsplit(match["url"].strip("<>"))
        if not link.path or link.scheme in {"https", "http", "mailto"}:
            return match[0]
        path = unquote(link.path)
        target = posixpath.normpath(posixpath.join(SKILLS, posixpath.dirname(source), path))
        if (link.scheme or link.netloc or path.startswith("/") or "\\" in path
                or target == ".." or target.startswith("../")):
            raise ValueError(f"Invalid local skill link in {source}: {link.path}")
        if target.startswith(f"{SKILLS}/{base}"):
            relative = target.removeprefix(SKILLS + "/")
            if relative not in included and not any(p.startswith(relative + "/") for p in included):
                raise ValueError(f"Missing skill resource in {source}: {link.path}")
            return match[0]
        url = f"/{repo}/blob/{commit}/{quote(target)}"
        return match["start"] + link._replace(scheme="https", netloc="github.com", path=url).geturl()

    return LINK.sub(replace, data.decode("utf-8-sig")).encode("utf-8")


def skill_index(files: dict[str, bytes]) -> list[dict]:
    entries = []
    for name in sorted({p.split("/")[0] for p in files if "/" in p}):
        if not re.fullmatch(r"[a-z0-9]+(?:-[a-z0-9]+)*", name) or len(name) > 64:
            raise ValueError(f"Invalid skill name: {name}")
        path = f"{name}/SKILL.md"
        text = files.get(path, b"").decode("utf-8-sig").replace("\r\n", "\n")
        header = re.match(r"\A---\n(.*?)\n---(?:\n|$)", text, re.S)
        fields = dict(re.findall(r"^(name|description):[ \t]+(.+)$", header[1] if header else "", re.M))
        description = fields.get("description", "").strip().strip("'\"")
        if (fields.get("name", "").strip().strip("'\"") != name
                or not description or description.startswith("[TODO")):
            raise ValueError(f"Missing or invalid skill metadata: {path}")
        entries.append({"name": name, "path": path, "description": description})
    return entries


def installation(entries: list[dict]) -> list[str]:
    lines = [
        "1. 解压后选需要的技能文件夹，连同其中的脚本和参考资料一起复制到项目根目录的 `.agents/skills/`。",
        f"2. 以 `{entries[0]['name']}` 为例，安装后应有 `.agents/skills/{entries[0]['path']}`。更新时请先备份同名目录，再整目录替换。",
        "3. 在 AI 工具中重新打开项目或启动新会话。Unity 运行时仍按需安装对应的 `.tgz`。", "",
    ]
    for entry in entries:
        lines.append(f"- `{entry['name']}`　{entry['description']}")
    return lines


def filename(manifest: dict) -> str:
    return f"{manifest['repository'].split('/')[1]}-Skills-{manifest['release_tag']}.zip"


def build(root: Path, output: Path, manifest: dict) -> dict | None:
    repo, tag, commit = manifest["repository"], manifest["release_tag"], manifest["commit"]
    files, modes = {}, {}
    for path, data, mode in tracked_files(root):
        files[path], modes[path] = data, mode
    bundle_motion(root, files, modes)
    entries = skill_index(files)
    if not entries:
        return None
    included = set(files)
    for path in included:
        if path.endswith(".md") and "/" in path:
            files[path] = portable_markdown(path, files[path], repo, commit, included)
    info = {"schemaVersion": 1, "repository": repo, "tag": tag, "commit": commit, "skills": entries}
    files["manifest.json"] = (json.dumps(info, ensure_ascii=False, indent=2) + "\n").encode("utf-8")
    readme = [
        f"# {repo.split('/')[1]} 的 AI 技能", "",
        f"[{tag}](https://github.com/{repo}/releases/tag/{tag}) · "
        f"[源提交 {commit}](https://github.com/{repo}/tree/{commit})", "",
        "## 按需安装", "", *installation(entries), "",
        "## 路径与依赖", "",
        "命令中的 `.agents/skills/` 从项目根目录开始，`scripts/` 从对应技能文件夹开始。"
        "若使用其他技能目录，请按安装位置调整命令。",
        "仓库手册与源码链接指向本次提交，在线打开需要能访问相应仓库。"
        "涉及 `Tools~/`、编译、修改包或跑仓库测试时，请另取上方源提交，在源码目录操作。"
        "各技能所需的外部软件和运行环境见其说明。", "",
    ]
    files["README.md"] = "\n".join(readme).encode("utf-8")
    path = output / filename(manifest)
    stamp = datetime.fromisoformat(manifest["built_at"].replace("Z", "+00:00")).timetuple()[:6]
    with zipfile.ZipFile(path, "x") as archive:
        for name, data in sorted(files.items()):
            item = zipfile.ZipInfo(name, stamp)
            item.create_system = 3
            item.external_attr = modes.get(name, 0o100644) << 16
            archive.writestr(item, data, compress_type=zipfile.ZIP_DEFLATED)
    return {"file": path.name, "bytes": path.stat().st_size,
            "sha256": hashlib.sha256(path.read_bytes()).hexdigest(), "entries": entries}


def verify(output: Path, manifest: dict) -> None:
    """Check the actual archive against the release page, including the source commit."""
    bundle = manifest["skills"]
    path = output / filename(manifest)
    if (bundle["file"] != path.name or not path.is_file() or bundle["bytes"] != path.stat().st_size
            or bundle["sha256"] != hashlib.sha256(path.read_bytes()).hexdigest()):
        raise ValueError(f"Skill archive name, size or checksum mismatch: {path.name}")
    expected = {"schemaVersion": 1, "repository": manifest["repository"], "tag": manifest["release_tag"],
                "commit": manifest["commit"], "skills": bundle["entries"]}
    with zipfile.ZipFile(path) as z:
        names = z.namelist()
        if (z.testzip() or len(names) != len(set(names)) or "README.md" not in names
                or "manifest.json" not in names or json.loads(z.read("manifest.json")) != expected):
            raise ValueError(f"Invalid skill archive or source metadata: {path.name}")
        if not bundle["entries"] or any(entry["path"] not in names for entry in bundle["entries"]):
            raise ValueError(f"Missing SKILL.md in {path.name}")
        if f"{MOTION}/SKILL.md" in names:
            if WORKER not in names or HOST not in names:
                raise ValueError("Incomplete ho-live-motion worker or host")
            expected_engine = set(motion_sources(z.read(HOST)).values())
            if {p for p in names if p.startswith(ENGINE)} != expected_engine:
                raise ValueError("Incomplete ho-live-motion engine")


def release_notes(manifest: dict) -> list[str]:
    bundle = manifest["skills"]
    url = f"https://github.com/{manifest['repository']}/releases/download/{manifest['release_tag']}"
    return ["## AI 技能（可选）", "", f"**[下载 {bundle['file']}]({url}/{bundle['file']})**", "",
            *installation(bundle["entries"]), ""]

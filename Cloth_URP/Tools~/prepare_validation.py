"""Create a new private Unity host, without lilToon or any other material package.

No existing project is overwritten. Run Unity through the CLI after preparation.
"""
import argparse
import json
from pathlib import Path
import shutil


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--project", type=Path, required=True)
    parser.add_argument("--urp", type=Path, required=True)
    parser.add_argument("--config", type=Path, required=True)
    parser.add_argument("--unity-version", default="6000.3.15f1")
    args = parser.parse_args()
    package = Path(__file__).resolve().parents[1]
    project = args.project.resolve()
    if project.exists():
        parser.error("Use a new project path; existing hosts are never overwritten.")
    for path in (args.urp, args.config):
        if not (path / "package.json").is_file():
            parser.error(f"Not a UPM package: {path}")
    (project / "Assets/Editor").mkdir(parents=True)
    (project / "Packages").mkdir()
    (project / "ProjectSettings").mkdir()
    dependencies = {
        "com.hoshader.cloth-urp": "file:" + package.as_posix(),
        "com.unity.render-pipelines.universal": "file:" + args.urp.resolve().as_posix(),
        "com.unity.render-pipelines.universal-config": "file:" + args.config.resolve().as_posix(),
        "com.unity.modules.imgui": "1.0.0",
        "com.unity.modules.animation": "1.0.0",
        "com.unity.modules.uielements": "1.0.0",
    }
    (project / "Packages/manifest.json").write_text(json.dumps({"dependencies": dependencies}, indent=2) + "\n", encoding="utf-8")
    (project / "ProjectSettings/ProjectVersion.txt").write_text(f"m_EditorVersion: {args.unity_version}\n", encoding="utf-8")
    for source in (package / "Tests~/Editor").glob("*.cs"):
        shutil.copy2(source, project / "Assets/Editor" / source.name)
    print(project)


if __name__ == "__main__":
    main()

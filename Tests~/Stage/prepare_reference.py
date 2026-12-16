"""Export the previous six shaders and current optional samples into a fresh test fixture."""

import argparse
import io
from pathlib import Path, PurePosixPath
import re
import shutil
import subprocess
import zipfile

ROOT = Path(__file__).resolve().parents[2]
BASELINE = "a369b86c9992561e026a053c2b9ba36efd23c56c"
SHADERS = {
    "Skin_URP": ("Skin.shader", "Eye.shader"),
    "Hair_URP": ("Hair.shader",),
    "Cloth_URP": ("Cloth.shader",),
    "Fur_URP": ("FuzzUrp.shader",),
    "Effect_URP": ("EffectToon.shader",),
}
SAMPLES = {"Effect_URP": "StageDisplays", "Environment_URP": "StageSurfaces"}


def git(*args):
    return subprocess.check_output(["git", *args], cwd=ROOT)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--source", default=BASELINE, help="Git revision before the additional light changes")
    parser.add_argument("--output", required=True, type=Path, help="New StageReferenceAssets directory")
    args = parser.parse_args()
    output = args.output.resolve()
    if output.name != "StageReferenceAssets" or output.exists():
        parser.error("Use a new directory named StageReferenceAssets.")
    commit = git("rev-parse", "--verify", "--end-of-options", args.source + "^{commit}").decode().strip()
    roots = [f"{pkg}/{sub}" for pkg in SHADERS for sub in ("ShaderLibrary", "Runtime/Shaders")]
    files = {}
    with zipfile.ZipFile(io.BytesIO(git("archive", "--format=zip", commit, "--", *roots))) as archive:
        for member in archive.namelist():
            path = PurePosixPath(member)
            if path.is_absolute() or ".." in path.parts or "\\" in member or ":" in member:
                raise ValueError(member)
            if path.suffix not in {".hlsl", ".hlsli", ".cginc", ".shader"}:
                continue
            data = archive.read(member)
            if path.suffix == ".shader":
                if path.name not in SHADERS[path.parts[0]]:
                    continue
                data, count = re.subn(rb'\bShader\s+"Ho/', b'Shader "Hidden/HoStageReference/', data, count=1)
                if count != 1 or b"_AdditionalLightSaturation" in data:
                    raise ValueError(f"Expected an original, unmodified Ho shader in {path}")
            files[path] = data
    if sum(p.suffix == ".shader" for p in files) != 6:
        raise ValueError("Expected all six reference shaders.")
    output.mkdir(parents=True)
    for path, data in files.items():
        target = output / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_bytes(data)
    # No .meta copies. Unity assigns independent GUIDs, even with existing UPM samples imported.
    for pkg, name in SAMPLES.items():
        samples = ROOT / pkg / "Samples~" / name
        (output / name).mkdir()
        for mat in sorted(samples.glob("*.mat")):
            shutil.copyfile(mat, output / name / mat.name)
    print(f"Reference {commit}, {len(files)} shader files and {len(list(output.rglob('*.mat')))} samples in {output}")


if __name__ == "__main__":
    main()

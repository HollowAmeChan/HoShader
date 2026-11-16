"""Resolve each Seraph source SkinnedMeshRenderer rootBone PPtr exactly."""
from __future__ import annotations
import argparse
import hashlib
import json
from pathlib import Path


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def proof(path):
    raw = path.read_bytes()
    return {"path": str(path.resolve()), "bytes": len(raw), "sha256": hashlib.sha256(raw).hexdigest().upper()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--stage-to", type=Path)
    args = parser.parse_args()
    repo = Path(__file__).resolve().parents[2]
    source = Path("D:/ZMD_unpack/work/seraph_20261116/model-prefab-evidence/prefab-evidence.json")
    prefab = read(source)
    if prefab["failures"] or prefab["roots"][0]["name"] != "chr_0011_seraph_uimodel":
        raise ValueError("Require the complete exact Seraph prefab evidence")
    go = {x["identity"]["key"]: x for x in prefab["nodes"]}
    tr = {x["transform"]["key"]: x for x in prefab["nodes"]}
    records = []
    for obj in prefab["objects"]:
        if obj["identity"]["type"] != "SkinnedMeshRenderer":
            continue
        tree_path = source.parent / obj["tree"]
        tree = read(tree_path)
        if tree["m_GameObject"]["m_FileID"] or tree["m_RootBone"]["m_FileID"]:
            raise ValueError("External renderer/bone PPtrs require their own resolution")
        cab = obj["identity"]["cab"]
        renderer = go[cab + ":" + str(tree["m_GameObject"]["m_PathID"])]
        bone = tr[cab + ":" + str(tree["m_RootBone"]["m_PathID"])]
        records.append({"rendererPath": renderer["path"], "rendererIdentity": obj["identity"],
            "sourceRootBonePath": bone["path"], "sourceRootBoneTransformIdentity": bone["transform"],
            "sourceRootBoneGameObjectIdentity": bone["identity"], "rootBonePPtr": tree["m_RootBone"],
            "sourceRendererTree": proof(tree_path)})
    if len(records) != 13 or len({x["rendererPath"] for x in records}) != 13:
        raise ValueError("Expected exactly thirteen unambiguous source skinned renderers")
    palette_path = "Mesh_all/lod0/S_actor_seraph_face_01_lod0"
    palette, = [x for x in records if x["rendererPath"] == palette_path]
    output = {"schema": "endfield-seraph-rootbone-bindings-v1", "characterId": "chr_0011_seraph",
        "extractor": proof(Path(__file__)), "sourcePrefab": proof(source), "records": records,
        "paletteOriginRendererPath": palette_path, "paletteOriginSourceRootBonePath": palette["sourceRootBonePath"],
        "boundary": "Exact serialized SMR m_RootBone identities and paths. Does not assume all renderers share a root. Imported native-to-reference matrix must be independently verified by the caller; no Endministrator calibration or head-name heuristic is supplied."}
    for path, allowed in ((args.output, Path("D:/ZMD_unpack/work/seraph_20261116")),
                          (args.stage_to, repo / "Tests~/ZMD_viewer/UnityProject/Assets/EndfieldLocal/Seraph")):
        if path is None:
            continue
        original = path.absolute()
        for ancestor in [original, *original.parents]:
            if ancestor.exists() and (ancestor.is_symlink() or ancestor.is_junction()):
                raise ValueError("Refusing linked output ancestor")
        path = original.resolve()
        if not path.is_relative_to(allowed.resolve()) or path.exists():
            raise ValueError("Refusing an existing/outside output: " + str(path))
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_text(json.dumps(output, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(json.dumps({"output": str(args.output), "stage": str(args.stage_to), "renderers": len(records),
        "distinctRootBones": len({x["sourceRootBonePath"] for x in records}), "paletteOrigin": palette["sourceRootBonePath"]}, ensure_ascii=False))


if __name__ == "__main__":
    main()

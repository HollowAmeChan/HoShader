"""Plan/install a narrowly scoped local MC1 source-Coat unused-slot adaptation.

Default invocation only reads and prints JSON. --install is required to modify
the isolated Unity project's SDK copy. The paid SDK source is never distributed
by this tool, and the original Warudo source is always read-only.
"""
import argparse
from datetime import datetime, timezone
import hashlib
import json
from pathlib import Path


PATCH_ID = "endfield-mc1-source-coat-unused-slot-38-v1"
SOURCE_SHA256 = "6797A791ABD04F68978C347BD47B3BD4F2AC0C8E0C1F1FC1E3033BF3C0B2F0D6"
ORIGINAL_SOURCE = Path(r"D:\Unity_Project\Warudo\Assets\Warudo\Plugins\MagicaCloth\Scripts\Core\Cloth\MagicaBoneCloth.cs")
RELATIVE_TARGET = Path("Assets/EndfieldLocalThirdParty/MagicaCloth1/Scripts/Core/Cloth/MagicaBoneCloth.cs")

# Entirely new validation logic. This does not reconstruct or rewrite MC1 data.
COMPATIBILITY_CODE = r'''
        // Local SDK adaptation: endfield-mc1-source-coat-unused-slot-38-v1.
        // Keep the source's unused null slot; never trim or rebuild its data.
        bool EndfieldSourceCoatUnusedSlot38IsSafe()
        {
            const int sourceCount = 70;
            const int particleCount = 44;
            var c = ClothData;
            var m = MeshData;
            var s = ClothSelection;
            if (name != "MC_Endminf_Coat" || c == null || m == null || s == null
                || SaveDataHash != 1321981761 || SaveDataVersion != 7
                || c.SaveDataHash != -853441359 || c.SaveDataVersion != 5
                || m.SaveDataHash != 600315922 || m.SaveDataVersion != 2
                || s.SaveDataHash != 123118687 || s.SaveDataVersion != 2
                || m.VertexCount != sourceCount || m.isSkinning || m.ChildCount != 0
                || clothTarget == null || clothTarget.RootCount != 5
                || useTransformList == null || useTransformList.Count != sourceCount
                || useTransformPositionList == null || useTransformPositionList.Count != sourceCount
                || useTransformRotationList == null || useTransformRotationList.Count != sourceCount
                || useTransformScaleList == null || useTransformScaleList.Count != sourceCount
                || s.selectionList == null || s.selectionList.Count != 1
                || s.selectionList[0] == null || s.selectionList[0].selectData == null
                || s.selectionList[0].selectData.Count != sourceCount
                || c.useVertexList == null || c.useVertexList.Count != particleCount
                || c.selectionData == null || c.selectionData.Count != particleCount)
                return false;

            // Exact source mapping. In particular compact particle 38 maps to
            // source Transform 58; it must not be confused with source slot 38.
            int[] sourceSlots = {
                2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,
                26,27,28,29,30,31,45,46,47,48,49,50,51,52,53,54,55,
                56,57,58,59,60,61,62,63
            };
            int[] sourceRoots = {0,11,26,43,54};
            for (int i = 0; i < sourceRoots.Length; ++i)
                if (clothTarget.GetRoot(i) == null
                    || clothTarget.GetRoot(i) != useTransformList[sourceRoots[i]]) return false;
            var selected = s.selectionList[0].selectData;
            int activeIndex = 0;
            for (int i = 0; i < sourceCount; ++i)
            {
                if ((useTransformList[i] == null) != (i == 38))
                    return false;
                int selection = selected[i];
                if (selection == SelectionData.Invalid)
                    continue;
                int requiredSelection = i == 2 || i == 6 || i == 11 || i == 26
                    || i == 45 || i == 49 || i == 54 ? SelectionData.Fixed : SelectionData.Move;
                if (selection != requiredSelection
                    || activeIndex >= particleCount || sourceSlots[activeIndex] != i
                    || c.useVertexList[activeIndex] != i || useTransformList[i] == null
                    || c.selectionData[activeIndex] != selection)
                    return false;
                ++activeIndex;
            }
            if (selected[38] != SelectionData.Invalid || activeIndex != particleCount)
                return false;

            // Reject future/unknown nonempty baked collections rather than
            // silently assuming their index space or particle access pattern.
            var expected = new System.Collections.Generic.Dictionary<string, int> {
                {"useVertexList",44}, {"selectionData",44},
                {"vertexFlagLevelList",44}, {"vertexDepthList",44},
                {"rootList",44}, {"parentList",44},
                {"structDistanceDataList",78}, {"structDistanceReferenceList",44},
                {"rootDistanceDataList",37}, {"rootDistanceReferenceList",44},
                {"compositeRotationDataList",37}, {"compositeRotationRootInfoList",7},
                {"lineRotationDataList",42}, {"lineRotationRootInfoList",5}
            };
            int recognized = 0;
            foreach (var field in typeof(ClothData).GetFields(
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic))
            {
                if (!typeof(System.Collections.IList).IsAssignableFrom(field.FieldType))
                    continue;
                var collection = field.GetValue(c) as System.Collections.ICollection;
                int count = collection == null ? 0 : collection.Count;
                int required;
                if (expected.TryGetValue(field.Name, out required))
                {
                    if (count != required) return false;
                    ++recognized;
                }
                else if (count != 0)
                    return false;
            }
            if (recognized != expected.Count) return false;
            for (int i = 0; i < particleCount; ++i)
                if (c.rootList[i] < -1 || c.rootList[i] >= particleCount
                    || c.parentList[i] < -1 || c.parentList[i] >= particleCount)
                    return false;

            int structNext = 0, rootNext = 0;
            for (int owner = 0; owner < particleCount; ++owner)
            {
                var reference = c.structDistanceReferenceList[owner];
                if (reference.startIndex != structNext
                    || !EndfieldRangeIsSafe(reference.startIndex, reference.count, 78)) return false;
                structNext += reference.count;
                for (int j = reference.startIndex; j < reference.startIndex + reference.count; ++j)
                {
                    var d = c.structDistanceDataList[j];
                    if (d.vertexIndex != owner || d.targetVertexIndex >= particleCount) return false;
                }
                reference = c.rootDistanceReferenceList[owner];
                if (reference.startIndex != rootNext
                    || !EndfieldRangeIsSafe(reference.startIndex, reference.count, 37)) return false;
                rootNext += reference.count;
                for (int j = reference.startIndex; j < reference.startIndex + reference.count; ++j)
                {
                    var d = c.rootDistanceDataList[j];
                    if (d.vertexIndex != owner || d.targetVertexIndex >= particleCount) return false;
                }
            }
            if (structNext != 78 || rootNext != 37) return false;
            foreach (var d in c.structDistanceDataList)
                if (d.vertexIndex >= particleCount || d.targetVertexIndex >= particleCount) return false;
            foreach (var d in c.rootDistanceDataList)
                if (d.vertexIndex >= particleCount || d.targetVertexIndex >= particleCount) return false;

            int next = 0;
            foreach (var root in c.compositeRotationRootInfoList)
            {
                if (root.startIndex != next || root.dataLength == 0
                    || !EndfieldRangeIsSafe(root.startIndex, root.dataLength, 37)) return false;
                next += root.dataLength;
            }
            if (next != 37) return false;
            foreach (var d in c.compositeRotationDataList)
                if (d.vertexIndex < 0 || d.vertexIndex >= particleCount
                    || d.parentVertexIndex < -1 || d.parentVertexIndex >= particleCount) return false;

            next = 0;
            foreach (var root in c.lineRotationRootInfoList)
            {
                if (root.startIndex != next || root.dataLength == 0
                    || !EndfieldRangeIsSafe(root.startIndex, root.dataLength, 42)) return false;
                int end = root.startIndex + root.dataLength;
                for (int j = root.startIndex; j < end; ++j)
                {
                    var d = c.lineRotationDataList[j];
                    if (d.vertexIndex < 0 || d.vertexIndex >= particleCount
                        || d.childCount < 0
                        || !EndfieldRangeIsSafe(d.childStartDataIndex, d.childCount, 42)
                        || d.childCount > 0 && (d.childStartDataIndex < root.startIndex
                            || d.childStartDataIndex + d.childCount > end)) return false;
                }
                next = end;
            }
            return next == 42;
        }

        static bool EndfieldRangeIsSafe(int start, int count, int length)
        {
            return start >= 0 && count >= 0 && start <= length && count <= length - start;
        }

'''

NULL_ANCHOR = """            foreach (var t in useTransformList)
                if (t == null)
                    return Define.Error.UseTransformNull;
"""
NULL_REPLACEMENT = """            bool hasNullTransform = false;
            foreach (var t in useTransformList)
                if (t == null) { hasNullTransform = true; break; }
            if (hasNullTransform && !EndfieldSourceCoatUnusedSlot38IsSafe())
                return Define.Error.UseTransformNull;
"""
METHOD_ANCHOR = "        Transform GetUseTransform(int index)\n"
REPLACE_ANCHOR = "                useTransformList[i] = MeshUtility.GetReplaceBone(useTransformList[i], boneReplaceDict);"


def sha256(data):
    return hashlib.sha256(data).hexdigest().upper()


def render_patch(source):
    """Return adapted bytes after exact source hash and unique-anchor checks."""
    if sha256(source) != SOURCE_SHA256:
        raise ValueError("Unsupported original SDK source SHA256; refusing a guessed patch")
    bom = b"\xef\xbb\xbf" if source.startswith(b"\xef\xbb\xbf") else b""
    newline = "\r\n" if b"\r\n" in source else "\n"
    code = source.decode("utf-8-sig").replace("\r\n", "\n")
    for anchor in (NULL_ANCHOR, METHOD_ANCHOR, REPLACE_ANCHOR):
        if code.count(anchor) != 1:
            raise ValueError("SDK patch anchor is missing or ambiguous")
    code = code.replace(NULL_ANCHOR, NULL_REPLACEMENT, 1)
    code = code.replace(METHOD_ANCHOR, COMPATIBILITY_CODE.lstrip("\n") + METHOD_ANCHOR, 1)
    code = code.replace(REPLACE_ANCHOR,
                        "                if (useTransformList[i] == null) continue; // Preserve an unused source slot.\n"
                        + REPLACE_ANCHOR, 1)
    return bom + code.replace("\n", newline).encode("utf-8")


def main():
    tests = Path(__file__).resolve().parents[1]
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--original-source", type=Path, default=ORIGINAL_SOURCE)
    parser.add_argument("--project", type=Path, default=tests / "UnityProject")
    parser.add_argument("--install", action="store_true", help="Explicitly patch only the existing isolated local SDK copy")
    parser.add_argument("--evidence-dir", type=Path, help="Explicitly write a small manifest into a NEW ignored Research directory")
    args = parser.parse_args()
    original = args.original_source.resolve(strict=True)
    project = args.project.resolve(strict=True)
    if project != (tests / "UnityProject").resolve(strict=True):
        raise ValueError("Only this package's Tests~/ZMD_URP/UnityProject is an allowed install target")
    target = (project / RELATIVE_TARGET).resolve(strict=True)
    if not target.is_relative_to(project) or target == original or target.samefile(original):
        raise ValueError("Target escaped the isolated project or aliases the read-only original source")
    if "m_EditorVersion: 6000.3.15f1" not in (project / "ProjectSettings/ProjectVersion.txt").read_text(encoding="utf-8-sig"):
        raise ValueError("Require the user-selected Unity 6000.3.15f1 isolated project")
    source = original.read_bytes()
    patched = render_patch(source)
    before = target.read_bytes()
    if before not in (source, patched):
        raise ValueError("The local SDK target differs from both exact original and exact expected adaptation")
    evidence = args.evidence_dir.resolve() if args.evidence_dir else None
    if args.install and evidence is None:
        stamp = datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%S.%fZ")
        evidence = tests / "Research" / "MC1UnusedSlotCompat" / stamp
    if evidence is not None:
        if not evidence.is_relative_to((tests / "Research").resolve()) or evidence.exists():
            raise ValueError("Evidence must use a NEW directory inside the ignored local Research tree")
    report = {
        "schema": "endfield-mc1-unused-source-slot-patch-v1", "patchId": PATCH_ID,
        "mode": "install" if args.install else "plan", "alreadyInstalled": before == patched,
        "originalSource": str(original), "originalSourceSha256": SOURCE_SHA256,
        "target": str(target), "targetBeforeSha256": sha256(before), "targetAdaptedSha256": sha256(patched),
        "sdkStatus": "Explicit local SDK customization; not an unchanged original MC1 SDK",
        "scope": "VerifyData conditional unused-slot branch and ReplaceBone null preservation only",
        "preserved": ["all original base/metadata/error checks", "source Transform slots and hashes",
                      "all MC1 data/rest/geometry", "source Warudo SDK", "scene state"],
        "guard": {"group": "MC_Endminf_Coat", "sourceTransformCount": 70, "onlyNullSourceSlot": 38,
                  "nullSelection": "Invalid", "activeParticleCount": 44,
                  "activeSourceSlots": list(range(2, 21)) + list(range(26, 32)) + list(range(45, 64)),
                  "nonemptyConstraints": {"structDistance": 78, "rootDistance": 37, "compositeRotation": 37, "lineRotation": 42},
                  "unknownNonemptyCollections": "reject", "rangeAndOwnerChecks": True},
        "unityStarted": False, "simulationStarted": False, "dataWritten": False,
        "serializedMc1DataWritten": False, "sceneWritten": False,
        "evidence": str(evidence) if evidence else None,
    }
    if args.install and before != patched:
        if target.read_bytes() != before:
            raise RuntimeError("Local SDK target changed after planning; refusing to overwrite it")
        temporary = target.with_name(target.name + ".tmp")
        if temporary.exists():
            raise FileExistsError(f"Preserve an existing temporary file: {temporary}")
        temporary.write_bytes(patched)
        temporary.replace(target)
    if args.install and target.read_bytes() != patched:
        raise RuntimeError("Adapted target read-back mismatch")
    if original.read_bytes() != source:
        raise RuntimeError("Read-only original SDK source changed unexpectedly")
    report["targetWritten"] = args.install and before != patched
    report["originalSourceUnchanged"] = True
    if evidence:
        evidence.mkdir(parents=True)
        (evidence / "patchmanifest.json").write_text(json.dumps(report, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(report, indent=2))


if __name__ == "__main__":
    main()

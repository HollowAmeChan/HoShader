"""Compare natural-Play MC1 diagnostic reports and make labelled visual evidence.

Pairs use nearest unwrapped Animator phase, with the actual phase mismatch kept
in the report. Image differences are observations, never physics/game parity.
"""
import argparse
import json
from collections import defaultdict
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


def report_path(value):
    path = Path(value).resolve()
    return path / "mc1-pose-diagnostics.json" if path.is_dir() else path


def read_report(path):
    data = json.loads(path.read_text(encoding="utf-8-sig"))
    if data.get("schema") != "endfield-mc1-pose-diagnostics-v1" or not data.get("samples"):
        raise ValueError(f"Not a populated MC1 pose report: {path}")
    return data


def short_bone(path):
    return path.rsplit("/", 1)[-1]


def clip_duration(data):
    samples = data["samples"]
    phase = samples[-1]["animatorNormalizedTime"] - samples[0]["animatorNormalizedTime"]
    return data["animationSeconds"] / phase if phase > 0 else None


def same_frame(sample, bone):
    return bone.get("sameFramePrePost", bone["preFrame"] == sample["frame"])


def summarize(data):
    groups = {group["name"]: dict(group) for group in data["groups"]}
    rows = defaultdict(list)
    owners = defaultdict(set)
    same, count = 0, 0
    for sample in data["samples"]:
        for bone in sample["bones"]:
            count += 1
            valid = same_frame(sample, bone)
            same += int(valid)
            owners[bone["path"]].add(bone["group"])
            if not valid:
                continue
            chain_change = abs(bone["postParentDistance"] - bone["preParentDistance"])
            rows[bone["group"]].append({
                "name": short_bone(bone["path"]), "path": bone["path"],
                "requestedTime": sample["requestedTime"],
                "animatorNormalizedTime": sample["animatorNormalizedTime"],
                "localRotationWritebackDegrees": bone["localRotationWritebackDegrees"],
                "localPositionWriteback": bone["localPositionWriteback"],
                "parentDistanceChange": chain_change,
                "parentDistanceRelativeChange": chain_change / bone["preParentDistance"] if bone["preParentDistance"] > 1e-8 else None,
            })
    result = []
    for name, group in groups.items():
        values = rows[name]
        shared = sorted(path for path, names in owners.items() if name in names and len(names) > 1)
        group["sampledMaxLocalRotationWritebackDegrees"] = max((row["localRotationWritebackDegrees"] for row in values), default=0)
        group["sampledMaxParentDistanceChange"] = max((row["parentDistanceChange"] for row in values), default=0)
        group["sharedBoneCount"] = len(shared)
        group["sharedWithEnabledGroups"] = sorted({other for path in shared for other in owners[path] if other != name and groups[other]["enabled"]})
        group["largestSampledRotationWritebacks"] = sorted(values, key=lambda row: row["localRotationWritebackDegrees"], reverse=True)[:5]
        group["largestSampledChainChanges"] = sorted(values, key=lambda row: row["parentDistanceChange"], reverse=True)[:5]
        result.append(group)
    return {
        "mode": data["mode"], "diagnosticCompleted": data["diagnosticCompleted"],
        "sourceFilesUnchanged": data["sourceFilesUnchanged"], "runtimeErrors": data["runtimeErrors"],
        "observedFrames": data["observedFrames"], "preUpdates": data["preUpdates"], "postUpdates": data["postUpdates"],
        "minDeltaTime": data["minDeltaTime"], "maxDeltaTime": data["maxDeltaTime"], "meanDeltaTime": data["meanDeltaTime"],
        "animationSeconds": data["animationSeconds"], "inferredClipSeconds": clip_duration(data),
        "firstAnimatorNormalizedTime": data["samples"][0]["animatorNormalizedTime"],
        "sameFrameBoneSamples": same, "totalBoneSamples": count, "groups": result,
    }


def load_image(sample, report):
    path = Path(sample["png"])
    if not path.is_file():
        path = report.parent / path.name
    return Image.open(path).convert("RGB")


def difference(left, right):
    if left.size != right.size:
        return {"comparableDimensions": False, "beforeSize": left.size, "afterSize": right.size}
    delta = np.asarray(left, dtype=np.int16) - np.asarray(right, dtype=np.int16)
    return {"comparableDimensions": True, "changedPixels": int(np.any(delta != 0, axis=2).sum()),
            "meanAbsoluteChannelDifference255": float(np.abs(delta).mean()),
            "maximumAbsoluteChannelDifference255": int(np.abs(delta).max())}


def head_crop(image):
    width, height = image.size
    return image.crop((round(width * .33), round(height * .035), round(width * .67), round(height * .37)))


def font(size):
    for path in ("C:/Windows/Fonts/arial.ttf", "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf"):
        if Path(path).is_file():
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def labelled_pair(left, right, title, head=False):
    if head:
        left, right = head_crop(left), head_crop(right)
        left, right = left.resize((480, 315)), right.resize((480, 315))
    else:
        left, right = left.resize((480, 320)), right.resize((480, 320))
    result = Image.new("RGB", (960, left.height + 58), "#202326")
    draw = ImageDraw.Draw(result)
    draw.text((12, 5), title, font=font(18), fill="white")
    draw.text((12, 29), "BEFORE", font=font(16), fill="#ebd9b5")
    draw.text((492, 29), "AFTER", font=font(16), fill="#b5ddd6")
    result.paste(left, (0, 58)); result.paste(right, (480, 58))
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--before", required=True, type=report_path)
    parser.add_argument("--after", required=True, type=report_path)
    parser.add_argument("--output", required=True, type=Path)
    args = parser.parse_args()
    output = args.output.resolve()
    if output.exists():
        raise FileExistsError(f"Preserve earlier evidence: {output}")
    before, after = read_report(args.before), read_report(args.after)
    output.mkdir(parents=True)
    result = {"schema": "endfield-mc1-pose-comparison-v1", "before": str(args.before), "after": str(args.after),
              "visualAccepted": False,
              "boundary": "Nearest unwrapped Animator phase pairing; residual phase/time mismatch is explicit. Pixel differences include natural animation phase and timing, not only physics. Pre/Post changes on shared bones do not prove the disabled owner's solver ran. No game-visual parity threshold is asserted.",
              "beforeSummary": summarize(before), "afterSummary": summarize(after), "pairs": []}
    duration = clip_duration(before)
    heads = []
    for index, sample in enumerate(before["samples"]):
        paired = min(after["samples"], key=lambda other: abs(sample["animatorNormalizedTime"] - other["animatorNormalizedTime"]))
        phase_difference = paired["animatorNormalizedTime"] - sample["animatorNormalizedTime"]
        left, right = load_image(sample, args.before), load_image(paired, args.after)
        title = (f"t={sample['requestedTime']:.1f}s / {paired['requestedTime']:.1f}s; "
                 f"Animator phase residual {phase_difference:+.5f} (~{phase_difference * duration:+.4f}s)")
        full_name = f"pair-{index:02d}-full.png"
        head_name = f"pair-{index:02d}-head.png"
        labelled_pair(left, right, title).save(output / full_name)
        head = labelled_pair(left, right, title, head=True)
        head.save(output / head_name)
        if sample["requestedTime"] in (0, .5, 2, 4):
            heads.append(head)
        result["pairs"].append({
            "beforeRequestedTime": sample["requestedTime"], "afterRequestedTime": paired["requestedTime"],
            "beforeActualTime": sample["actualTime"], "afterActualTime": paired["actualTime"],
            "beforeAnimatorNormalizedTime": sample["animatorNormalizedTime"], "afterAnimatorNormalizedTime": paired["animatorNormalizedTime"],
            "animatorPhaseResidual": phase_difference, "estimatedAnimationSecondsResidual": phase_difference * duration,
            "fullImageDifference": difference(left, right), "headCropDifference": difference(head_crop(left), head_crop(right)),
            "fullImage": str(output / full_name), "headImage": str(output / head_name),
        })
    if heads:
        sheet = Image.new("RGB", (960, sum(head.height for head in heads)), "#202326")
        y = 0
        for head in heads:
            sheet.paste(head, (0, y)); y += head.height
        sheet.save(output / "head-contact-sheet.png")
    (output / "mc1-pose-comparison.json").write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding="utf-8")
    print(json.dumps({"output": str(output), "pairs": len(result["pairs"]), "visualAccepted": False,
                      "beforeSameFrame": result["beforeSummary"]["sameFrameBoneSamples"],
                      "afterSameFrame": result["afterSummary"]["sameFrameBoneSamples"]}, indent=2))


if __name__ == "__main__":
    main()

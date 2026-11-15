"""Inspect actual same-pose formal-camera feature toggles, with local crops.

Image differences establish a visible contribution only. They do not establish
correct formulas, correct masking, or equality with an original game frame.
"""
import argparse
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont


PAIRS = [
    ("contact-ao", "01-all-enabled", "02-no-contact-ao", (0.32, 0.68, 0.70, 0.99)),
    ("native-dof", "01-all-enabled", "03-no-native-dof", (0.01, 0.02, 0.31, 0.67)),
    ("overlay", "07-head-all-enabled", "08-head-no-overlay", (0.12, 0.06, 0.88, 0.89)),
    ("role-shadow", "07-head-all-enabled", "09-head-no-role-shadow", (0.12, 0.06, 0.88, 0.89)),
    ("rim-occlusion", "01-all-enabled", "06-no-rim-occlusion", (0.32, 0.04, 0.68, 0.66)),
    ("overlay-no-visor", "11-head-no-visor-enabled", "12-head-no-visor-no-overlay", (0.31, 0.49, 0.57, 0.64)),
    ("role-shadow-no-visor", "11-head-no-visor-enabled", "13-head-no-visor-no-role-shadow", (0.24, 0.18, 0.72, 0.78)),
    ("rim-no-visor", "11-head-no-visor-enabled", "14-head-no-visor-no-rim-occlusion", (0.24, 0.18, 0.72, 0.78)),
    ("overlay-foreground", "15-foreground-overlay-enabled", "16-foreground-no-overlay", (0.31, 0.49, 0.57, 0.64)),
    ("contact-ao-odd", "17-odd-all-enabled", "18-odd-no-contact-ao", (0.32, 0.68, 0.70, 0.99)),
]


def rgb(path):
    with Image.open(path) as image:
        return np.asarray(image.convert("RGB")).copy()


def stats(a, b):
    if a.shape != b.shape:
        raise ValueError(f"Different camera target shapes: {a.shape}, {b.shape}")
    delta = a.astype(np.int16) - b.astype(np.int16)
    changed = np.max(np.abs(delta), axis=2)
    return {
        "pixelCount": int(changed.size), "changedPixels": int(np.count_nonzero(changed)),
        "changedOverOneCodeValue": int(np.count_nonzero(changed > 1)),
        "meanAbsoluteRgbCodeDifference": float(np.abs(delta).mean()),
        "maxAbsoluteRgbCodeDifference": int(changed.max()),
        "meanEnabledMinusDisabledRgb": delta.mean(axis=(0, 1)).tolist(),
    }


def pair_image(enabled, disabled, path, label):
    try:
        font = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 20)
    except OSError:
        font = ImageFont.load_default()
    a, b = Image.fromarray(enabled), Image.fromarray(disabled)
    max_width = 768
    if a.width > max_width:
        size = (max_width, round(a.height * max_width / a.width))
        a = a.resize(size, Image.Resampling.LANCZOS)
        b = b.resize(size, Image.Resampling.LANCZOS)
    output = Image.new("RGB", (2 * a.width, a.height + 60), (31, 34, 36))
    output.paste(a, (0, 60)); output.paste(b, (a.width, 60))
    draw = ImageDraw.Draw(output)
    draw.text((10, 7), label, font=font, fill="white")
    draw.text((10, 32), "Enabled", font=font, fill=(180, 225, 210))
    draw.text((a.width + 10, 32), "Disabled", font=font, fill=(230, 205, 160))
    output.save(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", type=Path)
    args = parser.parse_args()
    root = args.directory.resolve(strict=True)
    source = json.loads((root / "capability-preview.json").read_text(encoding="utf-8-sig"))
    frames = {frame["name"]: frame for frame in source["frames"]}
    result = {
        "schema": "endfield-capability-visual-observations-v1",
        "sourceCompleted": source["completed"], "reopened": source["reopened"],
        "boundary": "Same-pose toggle differences; visible contribution is not visual acceptance or original-game parity.",
        "observations": [],
    }
    for name, enabled_name, disabled_name, rectangle in PAIRS:
        if enabled_name not in frames or disabled_name not in frames:
            result["observations"].append({"name": name, "available": False})
            continue
        enabled = rgb(Path(frames[enabled_name]["png"]))
        disabled = rgb(Path(frames[disabled_name]["png"]))
        height, width = enabled.shape[:2]
        x0, y0, x1, y1 = [round(v * (width if n % 2 == 0 else height)) for n, v in enumerate(rectangle)]
        crop_a, crop_b = enabled[y0:y1, x0:x1], disabled[y0:y1, x0:x1]
        row = {"name": name, "available": True, "regionPixels": [x0, y0, x1, y1],
               "full": stats(enabled, disabled), "region": stats(crop_a, crop_b)}
        result["observations"].append(row)
        pair_image(crop_a, crop_b, root / f"compare-{name}.png", f"Current formal camera: {name}")
        difference = np.max(np.abs(enabled.astype(np.int16) - disabled.astype(np.int16)), axis=2)
        heat = np.zeros_like(enabled); heat[:, :, 0] = np.minimum(difference * 8, 255).astype(np.uint8)
        Image.fromarray(heat).save(root / f"difference-{name}.png")
    if "01-all-enabled" in frames and "10-reopened-all-enabled" in frames:
        result["saveReopenImageDifference"] = stats(rgb(Path(frames["01-all-enabled"]["png"])),
                                                     rgb(Path(frames["10-reopened-all-enabled"]["png"])))
    result["shadowResources"] = []
    for resource in source.get("shadowResources", []):
        if resource.get("error") or not resource.get("binary"):
            result["shadowResources"].append({"label": resource["label"], "error": resource.get("error", "Missing binary")})
            continue
        floating = resource["format"] == "RFloat"
        channels = 1 if floating else 4
        values = np.fromfile(resource["binary"], dtype="<f4" if floating else np.uint8).reshape(-1, channels)
        scale = 1 if floating else 255
        row = {"label": resource["label"], "pixelCount": len(values),
               "nonFinite": int(np.count_nonzero(~np.isfinite(values))),
               "channelMinimum": (values.min(axis=0) / scale).tolist(),
               "channelMaximum": (values.max(axis=0) / scale).tolist(),
               "channelMean": (values.mean(axis=0) / scale).tolist(),
               "pixelsBelowOne": np.count_nonzero(values < scale, axis=0).tolist(),
               "pixelsAboveZero": np.count_nonzero(values > 0, axis=0).tolist()}
        if resource["label"] == "punctual-compare-probe":
            row["samples"] = values[:, 0].tolist()
            row["expectedSamples"] = [0, 1]
            row["matchesExpected"] = bool(values.shape == (2, 1) and np.allclose(values[:, 0], [0, 1], atol=1e-6, rtol=0))
        result["shadowResources"].append(row)
    path = root / "capability-visual-observations.json"
    path.write_text(json.dumps(result, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(result, indent=2))


if __name__ == "__main__":
    main()

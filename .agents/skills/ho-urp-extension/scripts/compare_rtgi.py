"""Read-only comparison of two same-camera HoRTGI captures. Requires NumPy."""
import argparse
import json
from pathlib import Path

import numpy as np


def read(prefix, suffix, words, pixels, dtype="<u4"):
    path = Path(f"{prefix}-{suffix}")
    expected = pixels * words * 4
    if path.stat().st_size != expected:
        raise ValueError(f"{path} must contain {pixels} records of {words * 4} bytes")
    return np.fromfile(path, dtype=dtype).reshape(pixels, words)


def compare(a, b, pixels, radiance=None):
    if a.resolve() == b.resolve():
        raise ValueError("Use two different capture prefixes")
    hx, hy = (read(p, "history.bin", 5, pixels) for p in (a, b))
    x, y = (read(p, "secondary.bin", 12, pixels) for p in (a, b))
    # History is written after the previous guides have been consumed.
    # An invalid primary is zeroed. Only flag 1 indicates a material hit.
    valid = (hx[:, 0] != 0) & (hy[:, 0] != 0)
    for g in (x, y):
        if np.any(g[:, 11][valid] > 3):
            raise ValueError("Unexpected secondary flags. Check the shader layout and diagnostic overrides")
    hits = valid & (x[:, 11] == 1) & (y[:, 11] == 1)
    same = hits & np.all(x[:, :3] == y[:, :3], axis=1) & (x[:, 10] == y[:, 10])

    def count(mask):
        return int(np.count_nonzero(mask))

    result = {
        "pixels": pixels,
        "primary_valid_both": count(valid),
        "primary_depth_or_normals_changed": count(np.any(hx[:, :3] != hy[:, :3], axis=1)),
        "primary_material_changed": count(np.any(hx[:, 3:] != hy[:, 3:], axis=1)),
        "secondary_hits_both": count(hits),
        "matched_geometry": count(same),
        "material_changed": count(same & np.any(x[:, 4:6] != y[:, 4:6], axis=1)),
        "shading_normal_changed": count(same & (x[:, 3] != y[:, 3])),
        "emission_changed": count(same & np.any(x[:, 6:9] != y[:, 6:9], axis=1)),
    }
    if radiance:
        rgb = [read(p, f"{radiance}.f32", 4, pixels, "<f4")[:, :3] for p in (a, b)]
        if not all(np.isfinite(c).all() for c in rgb):
            raise ValueError("Non-finite RGB in radiance readback")
        result["radiance_buffer"] = radiance
        result["rgb_mean_ab"] = [float(c.mean(dtype=np.float64)) for c in rgb]
        delta = np.subtract(*rgb, dtype=np.float64)
        result["rgb_mae"] = float(np.abs(delta).mean())
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("a", type=Path, help="First prefix, without -history.bin")
    parser.add_argument("b", type=Path, help="Second prefix, without -history.bin")
    parser.add_argument("--pixels", required=True, type=int, help="Actual GI width times height")
    parser.add_argument("--radiance", choices=("gi", "raw", "filtered", "denoised"),
                        help="Optionally read a matching -NAME.f32 RGBAFloat pair")
    args = parser.parse_args()
    if args.pixels < 1:
        parser.error("--pixels must be positive")
    try:
        result = compare(args.a, args.b, args.pixels, args.radiance)
    except (ValueError, OSError) as exc:
        parser.error(str(exc))
    print(json.dumps(result, indent=2, allow_nan=False))
    if not result["matched_geometry"]:
        parser.exit(3, "No comparable material hits. This sample is inconclusive.\n")


if __name__ == "__main__":
    main()

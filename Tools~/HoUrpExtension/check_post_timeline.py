'''Strict offline authoring check against a HoPostTimeline.Describe export. Requires jsonschema 4.'''
import argparse
import json
import math
from pathlib import Path

SCHEMA = Path(__file__).resolve().parents[2] / "HoUrpExtension/Documentation~/HoPostTimeline.schema.json"


def unique_keys(items):
    result = {}
    for key, value in items:
        if key in result:
            raise ValueError(f"DUPLICATE_KEY {key!r}")
        result[key] = value
    return result


def finite(number):
    value = float(number)
    if not math.isfinite(value):
        raise ValueError(f"NONFINITE_NUMBER {number!r}")
    return value


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique_keys,
                      parse_float=finite, parse_constant=finite)


def check(script, inventory):
    from jsonschema import Draft202012Validator, validators

    # Unity int slots require JSON integer literals.
    strict = Draft202012Validator.TYPE_CHECKER.redefine("integer", lambda _, x: type(x) is int)
    schema = validators.extend(Draft202012Validator, type_checker=strict)(load(SCHEMA))
    for error in schema.iter_errors(script):
        raise ValueError(f"SCHEMA {error.json_path} {error.message}")
    if inventory["version"] != 1:
        raise ValueError("INVENTORY_VERSION")
    layers = {}
    notes = {}
    warnings = set()
    inactive = {}
    if not inventory["enabled"] or not inventory["overridesLayers"]:
        warnings.add("SOURCE_VOLUME_INACTIVE")
    for layer in inventory["layers"]:
        key = layer["layerId"]
        if not isinstance(key, str) or not key.strip() or key in layers:
            raise ValueError(f"INVALID_LAYER_ID {key!r}")
        layers[key] = layer
        note = (layer.get("bindingKey") or "").strip()
        if note:
            notes[note] = None if note in notes else layer
        if layer["enabled"] and layer["history"]:
            warnings.add(f"HISTORY_REQUIRES_PREROLL {key}")
    ids = set()
    count = 0
    for i, track in enumerate(script["tracks"]):
        path = f"tracks[{i}]"
        if track["id"] in ids:
            raise ValueError(f"DUPLICATE_TRACK_ID {path}.id")
        ids.add(track["id"])
        note = track.get("bindingKey", "").strip()
        address = note or track["layerId"]
        lookup = notes if note else layers
        field = None
        if address not in lookup:
            if not track.get("optional"):
                raise ValueError(f"LAYER_NOT_FOUND {path} {address!r}")
            warnings.add(f"OPTIONAL_LAYER_MISSING {track['id']} {address!r}")
            # The stage inventory only describes present effects. Use a matching
            # declaration if available. Unity also checks absent targets at compile time.
            field = next((f for item in layers.values() if item["effect"] == track["effect"]
                          for f in item["fields"] if f["field"] == track["field"]), None)
        else:
            layer = lookup[address]
            if layer is None:
                raise ValueError(f"AMBIGUOUS_BINDING_KEY {path}.bindingKey {address!r}")
            layer_id = layer["layerId"]
            if layer["effect"] != track["effect"]:
                raise ValueError(f"EFFECT_MISMATCH {path}.effect expected {layer['effect']}")
            if not layer["enabled"]:
                warnings.add(f"LAYER_MUTED {layer_id}")
            if layer.get("maskPreview"):
                warnings.add(f"MASK_PREVIEW {layer_id}")
            if layer["mask"]:
                warnings.add(f"CHECK_REGION_INPUT {layer_id}")
            field = next((f for f in layer["fields"] if f["field"] == track["field"]), None)
            if not field:
                raise ValueError(f"UNAVAILABLE_FIELD {path}.field {track['field']!r} ({layer['access']})")
            if field.get("activeInMode") is False:
                inactive.setdefault(layer_id, set()).add(field["field"])
        discrete = field is not None and field["kind"] == "Step"
        clips = set()
        for j, clip in enumerate(track["clips"]):
            count += 1
            at = f"{path}.clips[{j}]"
            if clip["id"] in clips:
                raise ValueError(f"DUPLICATE_CLIP_ID {at}.id")
            clips.add(clip["id"])
            length = clip["end"] - clip["start"]
            if length <= 0 or clip.get("fadeIn", 0) + clip.get("fadeOut", 0) > length:
                raise ValueError(f"INVALID_INTERVAL {at}")
            relative = clip.get("op", "") not in ("", "set")
            if relative and discrete:
                raise ValueError(f"DISCRETE_OPERATION {at}.op")
            size = len((field or clip)["value"])
            for name in ("value", "to"):
                if name == "to" and not clip.get(name):
                    continue
                values = clip[name]
                if len(values) != size or (discrete and name == "to"):
                    raise ValueError(f"FIELD_TYPE_MISMATCH {at}.{name} expected {size} component(s)")
                for k, x in enumerate(values):
                    if abs(x) > 3.4028234663852886e38 or not math.isfinite(x):
                        raise ValueError(f"NONFINITE_NUMBER {at}.{name}[{k}]")
                    if field and not relative and (
                            not field["min"] <= x <= field["max"] or (discrete and x != int(x))):
                        raise ValueError(f"FIELD_OUT_OF_RANGE {at}.{name}[{k}]")
    for key, names in inactive.items():
        warnings.add(f"FIELD_INACTIVE_IN_MODE {key} {','.join(sorted(names))}")
    return {"ok": True, "tracks": len(ids), "clips": count, "warnings": sorted(warnings)}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("script", type=Path)
    parser.add_argument("inventory", type=Path)
    args = parser.parse_args()
    try:
        result = check(load(args.script), load(args.inventory))
    except (OSError, ValueError, KeyError, TypeError, ImportError) as error:
        result = {"ok": False, "error": str(error)}
    print(json.dumps(result, ensure_ascii=False))
    return 0 if result["ok"] else 1


if __name__ == "__main__":
    raise SystemExit(main())

"""Offline input contracts. No production data or Unity installation is required."""
import hashlib
import importlib.util
import json
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest

SCRIPT = Path(__file__).resolve().parents[2] / ".agents/skills/ho-live/scripts/scan_stage_inputs.py"
spec = importlib.util.spec_from_file_location("stage_scan", SCRIPT)
scan = importlib.util.module_from_spec(spec)
spec.loader.exec_module(scan)


def put(path, item):
    path.parent.mkdir(parents=True, exist_ok=True)
    payload = json.dumps(item).encode()
    path.write_bytes(payload)
    return hashlib.sha256(payload).hexdigest()


class StageInputs(unittest.TestCase):
    def test_output_ownership_and_unmodified_indices(self):
        rig = dict(
            fixtures=[dict(type="component", id=2, light=dict(type="spot")),
                      dict(type="light", id=9, path="Mount", beam=dict(path="Mount/Head"))],
            values=[dict(index=4, ids=[2, 9])],
            tracks=[dict(job="camera", clips=[]), dict(job="light", value=4, clips=[
                dict(start=0, end=1, movingMode=1),
                dict(start=1, end=1, sub=True), dict(start=1, end=2, movingMode=2)])])
        lamp = dict(movingHead="Mount", path="Mount/Head", type="spot", tracks=[])
        table = dict(channels=list(range(16)), frames=3, file="raw.bin",
                     timeline=[lamp, dict(lamp, path="Mount/Other", tracks=[1]), dict(lamp, tracks=[2])])
        with TemporaryDirectory() as folder:
            root = Path(folder)
            # Different component, followed by an independently animated light with a similar path.
            sample = bytearray(3 * 3 * 64)
            sample[-1] = 1
            (root / "raw.bin").write_bytes(sample)
            result = scan.inspect_rig(root, rig, table)
            self.assertEqual(result["zeroLengthSubtracks"], [[1, 1, 4, 1]])
            self.assertEqual(result["standaloneRotations"], [dict(fixture=0, clips=2)])
            matches = result["overlappingSpots"]
            self.assertEqual([(x["slot"], x["constant"], x["noTrack"]) for x in matches],
                             [(0, True, True), (2, False, False)])
            self.assertEqual(matches[0]["fixtures"], [1])
            self.assertEqual(scan.inspect_rig(root, rig, None)["overlappingSpots"], [])
            self.assertEqual(len(rig["tracks"][1]["clips"]), 3)
            for bad in [dict(table, file="../raw.bin"), dict(table, frames=4),
                        dict(table, channels=[]), dict(table, frames=0)]:
                with self.assertRaises(ValueError):
                    scan.inspect_rig(root, rig, bad)

    def test_nested_palette_director_and_zero_slot(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            job = dict(stage="A", key="B", timeline="T")
            scope = dict(stage="A", showKey="B", timeline="T", directors=[
                dict(path="AudiencePenlight", enabled=False), dict(path="Master/AudiencePenlight")])
            put(root / "Shows/A/source-objects.json", scope)
            table = dict(start=0, end=1, colors=[[0, 1, 2, 3]])
            put(root / "Expansion/Crowds/A.json", dict(stage="A", showKey="B", timeline="T", colors=[table]))
            path = root / "Expansion/Audience/Bindings/A.json"
            mob = dict(stage="A", show="B", renderers=[dict(pen=0)], palette=[])
            put(path, mob)
            info = scan.inspect(root, job)
            self.assertEqual(info["penlights"]["paths"], ["Master/AudiencePenlight"])
            self.assertEqual(info["penlights"]["issues"], ["table count"])
            self.assertIn("AudiencePenlight", info["conflicts"])
            put(path, dict(mob, palette=[dict(table, projected=False)]))
            self.assertEqual(scan.inspect(root, job)["conflicts"], [])

    def test_palette_distinguishes_uv_and_identity(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            job = dict(stage="A", key="B", timeline="T")
            scope = dict(directors=[dict(path="AudiencePenlight")])
            t = dict(start=0, end=1, colors=[])
            path = root / "Expansion/Crowds/A.json"
            shared = dict(stage="A", showKey="B", timeline="T", colors=[
                dict(t, projection=True, uvMin=[0, 0], uvMax=[1, 1])])
            put(path, shared)
            binding = root / "Expansion/Audience/Bindings/A.json"
            v = dict(t, projected=True, projectionMin=[0, 0], projectionMax=[1, 1])
            mob = dict(stage="A", show="B", renderers=[dict(pen=1)], palette=[v])
            put(binding, mob)
            self.assertFalse(scan.inspect_penlights(root, job, scope)["issues"])
            for edit in (dict(projectionMax=[1, 0]), dict(projected=False), dict(colors=[1]), dict(end=2)):
                put(binding, dict(mob, palette=[dict(v, **edit)]))
                self.assertEqual(scan.inspect_penlights(root, job, scope)["issues"], ["table 0"])
            put(binding, dict(mob, show="C"))
            self.assertEqual(scan.inspect_penlights(root, job, scope)["issues"], ["binding identity"])
            put(binding, mob)
            put(path, dict(shared, timeline="T2"))
            self.assertEqual(scan.inspect_penlights(root, job, scope)["issues"], ["crowd identity"])

    def test_penlight_director_is_optional_and_ambiguity_is_visible(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            job = dict(stage="A", key="B", timeline="T")
            scope = dict(directors=[dict(path="A/NotAudiencePenlight")])
            self.assertEqual(scan.inspect_penlights(root, job, scope), dict(paths=[], issues=[]))
            scope["directors"].extend([dict(path="A/AudiencePenlight"), dict(path="B/AudiencePenlight")])
            self.assertEqual(scan.inspect_penlights(root, job, scope)["issues"], ["ambiguous director"])

    def test_keeps_only_explicit_empty_intervals(self):
        volumes = {"volumes": [{"id": 1, "profile": None}, {"id": 2, "profile": {}}, {"id": 3}],
                   "tracks": [{"clips": [{"volume": i, "start": i, "end": i + 0.25} for i in range(1, 4)]}]}
        report = scan.inspect_tracks({"tracks": []}, volumes)
        self.assertEqual(report["preservedIntervals"], [[1, 1, 1.25]])

    def test_zero_rotation_still_uses_its_mode(self):
        zero = dict(valid=True, value=0.0)
        one = dict(valid=True, value=1.0)
        clips = [dict(movingMode=2, rotateAngle=zero, rotateSpeed=zero),
                 dict(movingMode=1, rotateAngle=one, rotateSpeed=zero),
                 dict(movingMode=1, rotateAngle=one), dict(movingMode=0)]
        result = scan.inspect_tracks({"tracks": [dict(job="light", clips=clips)]},
                                     {"volumes": [], "tracks": []})
        self.assertEqual(result["motion"], dict(rotate=2, ignoreRoll=1, bothZero=1, oneZero=1, incomplete=1))

    def test_shape_and_draw_mesh_are_independent(self):
        renderer = dict(pathId="5", meshes=[-1], settings={"m_RenderMode": 4})
        ps = dict(meshes=1, systems=[dict(path="dust", renderer=renderer, shapeMesh=0),
                                    dict(path="snow", shapeMesh=1)])
        r = scan.inspect_fx(ps, {"beams": []})
        self.assertEqual(r["emptyDrawMeshes"][0][0], "dust")
        self.assertEqual(r["invalidShapeMeshes"], ["snow"])

    def test_queued_show_survives_an_invalid_neighbour(self):
        with TemporaryDirectory() as folder:
            results = scan.scan(Path(folder), [dict(stage="../escape", key="a"), dict(stage="B", key="b")])
            self.assertIn("outside input", results[0]["error"])
            self.assertTrue(results[1]["missing"])
            self.assertEqual(results[1]["order"], 2)

    def test_separate_instances_keep_their_identity(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            base = root / "Pyro/A/decor.json"
            payload = dict(stage="A", show="B", beams=[
                dict(path="rig/head", slot=-1, component=str(i), beam=dict(noiseMode=0, noiseIntensity=.5))
                for i in (4, 7)])
            folder = root / "Expansion/BeamReview"
            meta = {"base": put(base, payload), "overlay": put(folder / "A.json", dict(
                payload, bindingOverrides=[dict(index=1, goId="51", leaf="head [51]")]))}
            put(folder / "review.json", {"A": meta})
            clean, checked = scan.reviewed_air(root, "A", base, payload)
            self.assertEqual(checked, [["rig/head", "7", "51", "rig/head [51]"]])
            before = scan.inspect_fx({"systems": []}, payload)
            after = scan.inspect_fx({"systems": []}, clean)
            self.assertEqual(before["repeatedBeamPaths"]["rig/head"], ["4", "7"])
            self.assertEqual(after["repeatedBeamPaths"], {})
            self.assertEqual(after["flatNoiseCandidates"], 2)
            put(base, {})
            with self.assertRaisesRegex(ValueError, "stale beam"):
                scan.reviewed_air(root, "A", base, payload)

    def test_builtin_mesh_requires_archive_and_owner(self):
        with TemporaryDirectory() as folder:
            root = Path(folder)
            source = root / "Pyro/A/source.json"
            registry = root / "Expansion/Lighting/BuiltinMeshes.json"
            archive = root / "Match/Source/Player/TrueEnd_Data/Resources/unity default resources"
            particles = dict(sourceHash="showHash", systems=[
                dict(pathId="12", renderer=dict(serializedFile="F", pathId="1"))])
            ref = dict(owner="12", path="rig", file="F", external="unity default resources", mesh="Quad", id=5)
            stage = dict(hash="showHash", source=put(source, particles), renderers={"1": ref})
            version = dict(archive=put(archive, "test archive"), stages={"A": stage})
            put(registry, version)
            args = root, "A", source, particles, [["rig", "F", "1", True]]
            self.assertEqual(scan.builtin_meshes(*args), ([["rig", "1", 5, "Quad"]], []))
            ref["owner"] = "13"
            put(registry, version)
            with self.assertRaisesRegex(ValueError, "unverified built-in mesh"):
                scan.builtin_meshes(*args)
            put(archive, "changed")
            with self.assertRaisesRegex(ValueError, "archive"):
                scan.builtin_meshes(*args)


if __name__ == "__main__":
    unittest.main()

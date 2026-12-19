"""Installer contract tests; no Unity license or third-party Python modules required."""

from datetime import datetime, timezone
import hashlib
import importlib.util
import json
from pathlib import Path, PurePosixPath
import shutil
import subprocess
import tarfile
import tempfile
import unittest


SPEC = importlib.util.spec_from_file_location(
    "build_release", Path(__file__).resolve().parents[1] / "scripts/build_release.py"
)
release = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(release)
VERSION = "20261121-120000"
COMMIT = "a" * 40


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name)
        subprocess.run(["git", "init", "-q", str(self.root)], check=True)
        self.config = {"repository": "HollowAmeChan/Test", "packages": [{"path": "."}]}
        self.put("package.json", json.dumps({"name": "com.hollow.test", "version": "17.3.0",
                                              "dependencies": {"com.unity.test": "17.3.0"}}))
        self.put("Runtime/Shader.shader", "// shader")
        self.put("version_info.json", '{"version":"dev"}')
        self.put("version_info.json.meta", "fileFormatVersion: 2\nguid: " + "1" * 32 + "\n")
        self.put("Tests~/private.txt", "not an installer asset")
        self.put("Tools~/private.py", "not an installer asset")
        self.put("Tools~.meta", "not an installer asset")
        self.put("Test/LWGUI_Preset.asset", "package-internal test asset")
        self.put("Research~/ImplementationPlan.md", "package-internal research")
        self.put(".github/secret.txt", "not an installer asset")
        self.put("Documentation~/guide.md", "installation guide")
        self.put("LICENSE.md", "license")
        self.save_config()
        self.track()

    def put(self, path, data):
        target = self.root / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(data, encoding="utf-8")

    def save_config(self):
        self.put(".github/release-config.json", json.dumps(self.config))

    def track(self):
        subprocess.run(["git", "-C", str(self.root), "add", "."], check=True,
                       stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)

    def build(self, output="dist"):
        return release.build(self.root, self.root / output, VERSION, COMMIT)

    def test_installer_metadata_dependencies_and_checksums(self):
        self.put("untracked-private.txt", "never distribute untracked files")
        manifest = self.build()
        self.assertEqual(manifest["version"], VERSION)
        self.assertEqual(manifest["commit"], COMMIT)
        artifact = manifest["packages"][0]["artifacts"][0]
        path = self.root / "dist" / artifact["file"]
        self.assertEqual(hashlib.sha256(path.read_bytes()).hexdigest(), artifact["sha256"])
        with tarfile.open(path) as archive:
            names = archive.getnames()
            self.assertTrue(all(name.startswith("package/") for name in names))
            self.assertFalse(any(p in name for name in names for p in
                                 ("Tests~", "Tools~", "Test/", "Research~/", ".github", "untracked")))
            self.assertIn("package/Documentation~/guide.md", names)
            self.assertIn("package/LICENSE.md", names)
            package = json.load(archive.extractfile("package/package.json"))
            self.assertEqual(package["version"], "17.3.0")
            self.assertEqual(package["dependencies"], {"com.unity.test": "17.3.0"})
            info = json.load(archive.extractfile("package/version_info.json"))
            self.assertEqual(info["version"], VERSION)
            self.assertEqual(info["release_tag"], "v" + VERSION)
            self.assertEqual(info["channel"], "release")
        self.assertEqual(json.loads((self.root / "version_info.json").read_text())["version"], "dev")
        for line in (self.root / "dist/SHA256SUMS.txt").read_text().splitlines():
            digest, filename = line.split("  ")
            self.assertEqual(digest, hashlib.sha256((self.root / "dist" / filename).read_bytes()).hexdigest())

    def test_reproducible_archives(self):
        first = self.build("one")["packages"][0]["artifacts"][0]
        second = self.build("two")["packages"][0]["artifacts"][0]
        self.assertEqual(first["sha256"], second["sha256"])

    def test_checkout_line_endings_do_not_change_tracked_release(self):
        self.put(".gitattributes", "*.hlsl text eol=lf\n*.raw -text\n")
        shader = self.root / "Runtime/Probe.hlsl"
        shader.write_bytes(b"// comment\nfloat x;\n")
        binary = b"\0\xaa\r\n\xff"
        (self.root / "Runtime/Model.raw").write_bytes(binary)
        (self.root / "Runtime/Original.raw").write_bytes(b"as authored\r\n")
        self.track()
        first = self.build("lf")["packages"][0]
        checkout = shader.read_bytes().replace(b"\n", b"\r\n")
        shader.write_bytes(checkout)
        second = self.build("crlf")["packages"][0]
        self.assertEqual(first["content_sha256"], second["content_sha256"])
        self.assertEqual(first["artifacts"], second["artifacts"])
        self.assertEqual(shader.read_bytes(), checkout)
        shader.write_bytes(b"// comment\r\nfloat x;\n")
        self.assertEqual(first, self.build("mixed")["packages"][0])
        self.assertEqual(shader.read_bytes(), b"// comment\r\nfloat x;\n")
        shader.write_bytes(checkout)
        with tarfile.open(self.root / "crlf" / second["artifacts"][0]["file"]) as archive:
            self.assertEqual(archive.extractfile("package/Runtime/Model.raw").read(), binary)
            self.assertEqual(archive.extractfile("package/Runtime/Original.raw").read(), b"as authored\r\n")
        local = release.build(self.root, self.root / "draft", VERSION, COMMIT, worktree=True)
        with tarfile.open(self.root / "draft" / local["packages"][0]["artifacts"][0]["file"]) as archive:
            self.assertEqual(archive.extractfile("package/Runtime/Probe.hlsl").read(), checkout)

    def test_pending_edits_and_intentional_line_endings_are_left_intact(self):
        self.put(".gitattributes", "Runtime/Original.txt -text\n*.raw -text\n*.hlsl text eol=lf\n")
        original = b"Windows text\r\n"
        (self.root / "Runtime/Original.txt").write_bytes(original)
        (self.root / "Runtime/Intentional.raw").write_bytes(b"one\nmixed\r\n")
        mixed = self.root / "Runtime/Mixed.hlsl"
        mixed.write_bytes(b"line 1\nline 2\n")
        self.track()
        current = b"edited\r\nline 2\n"
        mixed.write_bytes(current)
        result = self.build()["packages"][0]["artifacts"][0]
        with tarfile.open(self.root / "dist" / result["file"]) as archive:
            self.assertEqual(archive.extractfile("package/Runtime/Original.txt").read(), original)
            self.assertEqual(archive.extractfile("package/Runtime/Intentional.raw").read(), b"one\nmixed\r\n")
            self.assertEqual(archive.extractfile("package/Runtime/Mixed.hlsl").read(), current)

    def test_lfs_pointer_rejected(self):
        self.put("Runtime/texture.png", release.LFS_POINTER.decode() + "\noid sha256:abc\n")
        self.track()
        with self.assertRaisesRegex(ValueError, "LFS pointer"):
            self.build()

    def test_invalid_date_rejected(self):
        for value in ("latest", "20261121-12", "20260230-120000", "20261121-120000\nhello"):
            with self.subTest(value=value), self.assertRaises(ValueError):
                release.parse_version(value)

    def test_refuses_stale_output(self):
        self.build()
        with self.assertRaisesRegex(ValueError, "empty"):
            self.build()

    def test_worktree_includes_new_assets_and_respects_deletions(self):
        self.put("Runtime/New.cs", "class New {}")
        self.put("Runtime/New.cs.meta", "guid: " + "5" * 32 + "\n")
        (self.root / "Runtime/Shader.shader").unlink()
        manifest = release.build(self.root, self.root / "worktree", VERSION, COMMIT, worktree=True)
        self.assertTrue(manifest["worktree_dirty"])
        self.assertEqual(manifest["source_mode"], "worktree")
        with tarfile.open(self.root / "worktree" / manifest["packages"][0]["artifacts"][0]["file"]) as archive:
            self.assertIn("package/Runtime/New.cs", archive.getnames())
            self.assertNotIn("package/Runtime/Shader.shader", archive.getnames())
            info = json.load(archive.extractfile("package/version_info.json"))
            self.assertEqual(len(info["content_sha256"]), 64)

    def test_package_path_cannot_escape(self):
        self.config["packages"][0]["path"] = "../other"
        self.save_config()
        with self.assertRaisesRegex(ValueError, "Unsafe package path"):
            self.build()

    def test_modules_are_isolated(self):
        self.config["packages"] = [{"path": "One"}, {"path": "Two"}]
        for folder in ("One", "Two"):
            self.put(f"{folder}/package.json", json.dumps({"name": "com.hollow." + folder.lower(), "version": "1.0.0"}))
            self.put(f"{folder}/version_info.json", '{"version":"dev"}')
            self.put(f"{folder}/version_info.json.meta", "guid: " + "2" * 32 + "\n")
            self.put(f"{folder}/Runtime/own.txt", folder)
        self.save_config()
        self.track()
        manifest = self.build()
        self.assertEqual(len(manifest["packages"]), 2)
        for package in manifest["packages"]:
            with tarfile.open(self.root / "dist" / package["artifacts"][0]["file"]) as archive:
                self.assertEqual(archive.extractfile("package/Runtime/own.txt").read().decode(), package["path"])

    def test_lwgui_fork_release_keeps_identity_license_and_editor_resources(self):
        repository = Path(__file__).resolve().parents[2]
        config = json.loads((repository / ".github/release-config.json").read_text(encoding="utf-8"))
        self.assertEqual(sum(package["path"] == "LWGUI" for package in config["packages"]), 1)
        source = repository / "LWGUI"
        visible = subprocess.check_output([
            "git", "-C", str(repository), "ls-files", "-z", "--cached", "--others", "--exclude-standard", "--", "LWGUI",
        ]).decode("utf-8").rstrip("\0").split("\0")
        actual_files = release.collect_package(repository, "LWGUI", visible, worktree=True)
        # The monorepo's broad *~ ignore must not silently drop upstream documentation images.
        source_images = {path.relative_to(source).as_posix() for path in (source / "assets~").rglob("*.png")}
        self.assertTrue(source_images)
        self.assertTrue(source_images.issubset(actual_files), sorted(source_images - actual_files.keys()))
        shutil.copytree(source, self.root / "LWGUI")
        self.config["repository"] = config["repository"]
        self.config["packages"] = [{"path": "LWGUI"}]
        self.save_config()
        self.track()
        manifest = self.build()
        package = manifest["packages"][0]
        original = json.loads((source / "package.json").read_text(encoding="utf-8-sig"))
        self.assertEqual(package["name"], "com.jasonma.lwgui")
        self.assertEqual(package["package_version"], original["version"])
        self.assertEqual(package["path"], "LWGUI")
        self.assertEqual(len(package["artifacts"]), 1)
        installer = self.root / "dist" / package["artifacts"][0]["file"]
        required = (
            "package.json", "LICENSE", "LICENSE.meta", "UPSTREAM.json", "UPSTREAM.json.meta",
            "Editor/LWGUI.cs", "Editor/LWGUI.cs.meta", "Editor/LWGUI.asmdef",
            "Editor/Icon/Logo2.png", "Editor/Icon/Logo2.png.meta",
            "Runtime/LWGUI.Runtime.asmdef", "Runtime/LwguiGradient/LwguiGradient.cs",
            "UnityEditorExtension/UnityEditorExtension.cs",
            "UnityEditorExtension/Unity.InternalAPIEditorBridge.020.asmdef",
        )
        with tarfile.open(installer) as archive:
            names = archive.getnames()
            for relative in required:
                # Compare every byte with the Git source, independently of OS checkout settings.
                indexed = subprocess.check_output(["git", "-C", str(self.root), "cat-file", "blob", ":LWGUI/" + relative])
                self.assertEqual(archive.extractfile("package/" + relative).read(), indexed)
                self.assertEqual(actual_files[relative], (source / relative).read_bytes())
            self.assertTrue(all(not release.is_excluded(PurePosixPath(name).relative_to("package")) for name in names))
            self.assertTrue(any(name.startswith("package/assets~/") for name in names))
            license_text = archive.extractfile("package/LICENSE").read().decode("utf-8-sig")
            self.assertIn("MIT License", license_text)
            self.assertIn("Jason Ma", license_text)
            metadata = json.load(archive.extractfile("package/version_info.json"))
            self.assertEqual(metadata["package_name"], "com.jasonma.lwgui")
            self.assertEqual(metadata["package_version"], original["version"])
            self.assertEqual(metadata["version"], VERSION)
            self.assertEqual(metadata["repository"], "HollowAmeChan/HoShader")
            provenance = json.load(archive.extractfile("package/UPSTREAM.json"))
            self.assertEqual(provenance["upstreamRepository"], "https://github.com/JasonMa0012/LWGUI")
            self.assertEqual(provenance["upstreamCommit"], "0acba799ec7d582ebb667ea6db0aefd32fd8c2ef")
        self.assertEqual(json.loads((source / "version_info.json").read_text(encoding="utf-8-sig"))["channel"], "dev")
        self.assertIn("com.jasonma.lwgui", (self.root / "dist/RELEASE_NOTES.md").read_text(encoding="utf-8"))

    def test_lwgui_repo_and_ide_files_never_enter_installer(self):
        self.put("LWGUI/package.json", '{"name":"com.jasonma.lwgui","version":"1.41.0"}')
        tracked = [
            "LWGUI/package.json", "LWGUI/.git/config", "LWGUI/.github/workflows/upstream.yml",
            "LWGUI/.trae/rules/private.md", "LWGUI/.gitignore",
        ]
        files = release.collect_package(self.root, "LWGUI", tracked)
        self.assertEqual(set(files), {"package.json"})

    def test_unitypackage_preserves_guids_and_asset_paths(self):
        files = {
            "Editor.meta": b"guid: " + b"2" * 32 + b"\nfolderAsset: yes\n",
            "Editor/Test.cs": b"class Test {}",
            "Editor/Test.cs.meta": b"guid: " + b"3" * 32 + b"\n",
        }
        output = self.root / "test.unitypackage"
        root_meta = b"guid: " + b"4" * 32 + b"\nfolderAsset: yes\n"
        epoch = int(datetime.now(timezone.utc).timestamp())
        release.write_unitypackage(output, files, "Assets/lilToon", root_meta, epoch)
        with tarfile.open(output) as archive:
            self.assertEqual(archive.extractfile("3" * 32 + "/pathname").read(), b"Assets/lilToon/Editor/Test.cs")
            self.assertEqual(archive.extractfile("3" * 32 + "/asset").read(), b"class Test {}")
            self.assertEqual(archive.extractfile("4" * 32 + "/asset.meta").read(), root_meta)
        files["Editor/Test.cs.meta"] = files["Editor.meta"]
        with self.assertRaisesRegex(ValueError, "duplicate Unity GUID"):
            release.write_unitypackage(output, files, "Assets/lilToon", root_meta, epoch)


if __name__ == "__main__":
    unittest.main()

import json
from pathlib import Path
import tempfile
import unittest

import check_shader_menu as menu


class ShaderMenuContractTests(unittest.TestCase):
    def setUp(self):
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        self.contract = json.loads((menu.HERE / "contract.json").read_text(encoding="utf-8"))
        self.previous = self.contract["shaders"][0]["previousName"]

    def test_stale_public_reference_and_usepass_are_detected_without_touching_hidden(self):
        self.assertTrue(menu.stale_references('Shader.Find("' + self.previous + '")', [self.previous]))
        self.assertTrue(menu.stale_references('UsePass "' + self.previous + '/Forward"', [self.previous]))
        self.assertFalse(menu.stale_references('Shader.Find("Hidden/' + self.previous + '")', [self.previous]))

    def test_shader_graph_visible_path_uses_the_same_public_menu_contract(self):
        graph = self.root / "Example.shadergraph"
        graph.write_text(json.dumps({"m_Path": "Ho/Test/URP"}), encoding="utf-8")
        self.assertEqual(menu.public_shader_name(graph), "Ho/Test/URP/Example")
        graph.write_text(json.dumps({"m_Path": "Hidden/Tests"}), encoding="utf-8")
        self.assertIsNone(menu.public_shader_name(graph))

    def test_legacy_comment_encoding_preserves_identifier_audit_without_rewriting(self):
        source = self.root / "Legacy.cs"
        payload = "// 历史注释\nShader.Find(\"" + self.previous + "\");"
        before = payload.encode("gb18030")
        source.write_bytes(before)
        self.assertTrue(menu.stale_references(menu.read_text(source), [self.previous]))
        self.assertEqual(source.read_bytes(), before)

    def test_shader_name_and_crlf_guid_are_both_checked(self):
        shader = self.root / "Lit.shader"
        shader.write_text('Shader "Ho/Test/URP/Lit" {}', encoding="utf-8")
        shader.with_name(shader.name + ".meta").write_bytes(b"fileFormatVersion: 2\r\nguid: 0123456789abcdef0123456789abcdef\r\n")
        self.assertEqual(menu.verify_declaration(self.root, "Lit.shader", "Ho/Test/URP/Lit", "0123456789abcdef0123456789abcdef"), [])
        self.assertTrue(menu.verify_declaration(self.root, "Lit.shader", "Ho/Test/URP/Other", "0123456789abcdef0123456789abcdef"))
        self.assertTrue(menu.verify_declaration(self.root, "Lit.shader", "Ho/Test/URP/Lit", "bad-guid"))

    def test_retired_tools_and_vendored_sources_are_outside_active_reference_scope(self):
        for relative in ("Editor/MaterialMigration/Old.cs", "research~/Reference.cs", "LWGUI/Test/Reference.cs"):
            path = self.root / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_text(self.previous, encoding="utf-8")
        active = self.root / "Editor/Current.cs"
        active.parent.mkdir(parents=True, exist_ok=True)
        active.write_text("// current", encoding="utf-8")
        self.assertEqual(list(menu.source_files(self.root, self.contract)), [active])

    def test_duplicate_active_public_name_is_rejected(self):
        old_here = menu.HERE
        menu.HERE = self.root
        self.addCleanup(setattr, menu, "HERE", old_here)
        name = "Ho/Test/URP/Lit"
        self.contract["shaders"] = [{"name": name, "previousName": self.previous, "declarations": [{"path": "Runtime/A.shader", "guid": None}]}]
        self.contract["externalMmdShaders"] = []
        (self.root / "contract.json").write_text(json.dumps(self.contract), encoding="utf-8")
        (self.root / "Runtime").mkdir()
        for filename in ("A.shader", "B.shader"):
            (self.root / "Runtime" / filename).write_text('Shader "' + name + '" {}', encoding="utf-8")
        result = menu.check(self.root)
        self.assertFalse(result["passed"])
        self.assertTrue(any("Duplicate active public" in error for error in result["errors"]))


if __name__ == "__main__":
    unittest.main()

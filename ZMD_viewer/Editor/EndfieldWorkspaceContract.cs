using System;
using System.IO;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Editor
{
    /// <summary>Validates the build-locked workspace identity before Unity imports any model.</summary>
    public static class EndfieldWorkspaceContract
    {
        [Serializable] sealed class WorkspaceCharacter
        {
            public string id, build_id, model_root_name;
            public long model_path_id;
        }

        [Serializable] sealed class Workspace
        {
            public string schema;
            public WorkspaceCharacter character;
        }

        [Serializable] sealed class AuditExpected
        {
            public string root_name;
            public long path_id;
        }

        [Serializable] sealed class AuditSelected
        {
            public long path_id;
            public int mesh_count, vertex_count, face_count, bone_binding_count, renderer_count;
        }

        [Serializable] sealed class Audit
        {
            public string schema;
            public bool passed;
            public AuditExpected expected;
            public AuditSelected selected;
        }

        public static string Require(string root, string characterId, string expectedRoot, long expectedPathId)
        {
            string workspacePath = root + "/workspace.json";
            string auditPath = root + "/model_contract_audit.json";
            if (!File.Exists(workspacePath) || !File.Exists(auditPath))
                throw new InvalidDataException("Build-locked character workspace contract is missing: " + root);

            var workspace = JsonUtility.FromJson<Workspace>(File.ReadAllText(workspacePath));
            var audit = JsonUtility.FromJson<Audit>(File.ReadAllText(auditPath));
            if (workspace == null || workspace.schema != "endfield-character-workspace-v1"
                || workspace.character == null
                || !string.Equals(workspace.character.id, characterId, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(workspace.character.model_root_name, expectedRoot, StringComparison.Ordinal)
                || workspace.character.model_path_id != expectedPathId)
                throw new InvalidDataException("Workspace identity does not match the requested character/root/path id: " + root);
            if (audit == null || audit.schema != "endfield-model-contract-audit-v1" || !audit.passed
                || audit.expected == null
                || !string.Equals(audit.expected.root_name, expectedRoot, StringComparison.Ordinal)
                || audit.expected.path_id != expectedPathId
                || audit.selected == null
                || audit.selected.path_id != expectedPathId
                || audit.selected.mesh_count <= 0
                || audit.selected.vertex_count <= 0
                || audit.selected.face_count <= 0
                || audit.selected.bone_binding_count <= 0
                || audit.selected.renderer_count <= 0)
                throw new InvalidDataException("Model contract audit did not pass for the requested character: " + root);
            return workspace.character.build_id;
        }
    }
}

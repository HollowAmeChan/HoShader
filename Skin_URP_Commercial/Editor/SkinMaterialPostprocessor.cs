using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    internal sealed class SkinMaterialPostprocessor : AssetPostprocessor
    {
        private static readonly HashSet<string> Pending = new HashSet<string>();

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] oldPaths)
        {
            if (AssetDatabase.IsAssetImportWorkerProcess()) return;
            foreach (string path in imported)
                if (path.StartsWith("Assets/", StringComparison.Ordinal) && path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) Pending.Add(path);
            if (Pending.Count == 0) return;
            EditorApplication.delayCall -= Flush;
            EditorApplication.delayCall += Flush;
        }

        private static void Flush()
        {
            string[] paths = new string[Pending.Count];
            Pending.CopyTo(paths);
            Pending.Clear();
            foreach (string path in paths)
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null || material.shader == null || material.shader.name != "HoShader/Skin/URP/Skin") continue;
                // Imported materials also need encoding/size/keyword migration when the shader
                // adds hidden state, even when their existing curve resources are already valid.
                SkinMaterialUtility.ValidateMaterial(material);
            }
            AssetDatabase.SaveAssets();
        }
    }
}

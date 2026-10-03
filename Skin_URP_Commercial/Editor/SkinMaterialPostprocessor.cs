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
                Texture curve = material.GetTexture("_ShadowCurveLUT");
                Texture palette = material.GetTexture("_SkinResponseLUT");
                if (curve == null || AssetDatabase.GetAssetPath(curve) != path || SkinLutAssets.FindCurve(curve) == null
                    || (palette == null && material.GetFloat("_ShadowPaletteCustom") < 0.5f) || AssetDatabase.GetAssetPath(palette) == SkinLutAssets.LegacyResponsePath)
                    SkinMaterialUtility.ValidateMaterial(material);
            }
            AssetDatabase.SaveAssets();
        }
    }
}

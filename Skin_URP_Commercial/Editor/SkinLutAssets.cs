using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    [InitializeOnLoad]
    public static class SkinLutAssets
    {
        public const string PackagePath = "Packages/com.hoshader.skin-urp";
        public const string LegacyResponsePath = PackagePath + "/Runtime/Luts/SkinResponseLUT.asset";
        public const string DefaultResponsePath = PackagePath + "/Runtime/Luts/SkinShadow_Natural.png";
        internal const string PaletteEncodingTag = "HoShader.SkinURP.sRGB16";
        public static readonly string[] PaletteNames =
        {
            "Natural", "Soft", "Stylized", "Rose", "Golden", "Pearl",
            "Beige", "Sage", "Mauve"
        };
        public const int ResponseWidth = 256;
        public const int ResponseHeight = 64;

        static SkinLutAssets() { Undo.undoRedoPerformed += RebuildLoadedCurves; }

        public static string PalettePath(int index)
        {
            return PackagePath + "/Runtime/Luts/SkinShadow_" + PaletteNames[index] + ".png";
        }

        public static SkinShadowCurve FindCurve(Texture texture)
        {
            if (texture == null) return null;
            string path = AssetDatabase.GetAssetPath(texture);
            if (string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<SkinShadowCurve>()
                .FirstOrDefault(curve => curve.LookupTexture == texture);
        }

        // Inspector reads never create or repair material subassets.
        public static SkinShadowCurve FindMaterialCurve(Material material)
        {
            if (material == null) return null;
            string path = AssetDatabase.GetAssetPath(material);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) return null;
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<SkinShadowCurve>().FirstOrDefault();
        }

        public static SkinShadowCurve MaterialCurve(Material material)
        {
            if (material == null || material.shader == null || material.shader.name != "Ho/Skin/URP/Commercial") return null;
            string path = AssetDatabase.GetAssetPath(material);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)
                || !AssetDatabase.IsMainAsset(material)) return null;
            var embedded = AssetDatabase.LoadAllAssetsAtPath(path).OfType<SkinShadowCurve>().FirstOrDefault();
            if (embedded == null)
            {
                if (!AssetDatabase.IsOpenForEdit(material)) return null;
                var source = FindCurve(material.GetTexture("_ShadowCurveLUT"));
                embedded = ScriptableObject.CreateInstance<SkinShadowCurve>();
                embedded.name = "Skin Shadow Curve";
                embedded.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
                if (source != null)
                {
                    var gradient = new Gradient { mode = source.Gradient.mode };
                    gradient.SetKeys(source.Gradient.colorKeys, source.Gradient.alphaKeys);
                    embedded.Gradient = gradient;
                    embedded.Curve = new AnimationCurve(source.Curve.keys)
                    {
                        preWrapMode = source.Curve.preWrapMode,
                        postWrapMode = source.Curve.postWrapMode
                    };
                    embedded.UseCurve = source.UseCurve;
                }
                AssetDatabase.AddObjectToAsset(embedded, material);
                AssetDatabase.SetMainObject(material, path);
            }
            if (embedded.LookupTexture == null || AssetDatabase.GetAssetPath(embedded.LookupTexture) != path)
            {
                // Copying a .mat must never retain another material's curve texture reference.
                embedded.LookupTexture = null;
                BakeCurve(embedded);
            }
            if (material.GetTexture("_ShadowCurveLUT") != embedded.LookupTexture)
            {
                material.SetTexture("_ShadowCurveLUT", embedded.LookupTexture);
                EditorUtility.SetDirty(material);
            }
            return embedded;
        }

        public static void BakeCurve(SkinShadowCurve profile)
        {
            if (profile == null || !AssetDatabase.Contains(profile)) return;
            Texture2D texture = profile.LookupTexture;
            if (texture == null)
            {
                texture = new Texture2D(SkinShadowCurve.Resolution, 1, TextureFormat.RHalf, false, true);
                texture.name = "Shadow Curve LUT";
                texture.hideFlags = HideFlags.HideInHierarchy;
                profile.LookupTexture = texture;
                AssetDatabase.AddObjectToAsset(texture, profile);
            }
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 0;
            var pixels = new Color[SkinShadowCurve.Resolution];
            for (int i = 0; i < pixels.Length; i++)
            {
                // First-stage input is a brightness remap; the PNG supplies final shadow color.
                float value = profile.Evaluate(i / (float)(pixels.Length - 1));
                pixels[i] = new Color(value, 0, 0, 1);
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            EditorUtility.SetDirty(texture);
            EditorUtility.SetDirty(profile);
        }

        // Development import setup only. PNG palette pixels are authored files, never generated at runtime.
        [MenuItem("Tools/HoShader/Skin/Refresh Shadow Resource Imports")]
        public static void GeneratePackageDefaults()
        {
            for (int i = 0; i < PaletteNames.Length; i++)
            {
                var importer = AssetImporter.GetAtPath(PalettePath(i)) as TextureImporter;
                if (importer == null) throw new InvalidOperationException("Missing shadow palette: " + PalettePath(i));
                importer.textureType = TextureImporterType.Default;
                // RGB16 sRGB sampling is unavailable on the target GPU format. Preserve encoded
                // PNG values and let the material's lookup path decode them in Linear projects.
                importer.sRGBTexture = false;
                importer.userData = PaletteEncodingTag;
                importer.mipmapEnabled = false;
                importer.isReadable = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.maxTextureSize = 256;
                var platform = importer.GetDefaultPlatformTextureSettings();
                platform.format = TextureImporterFormat.RGBA64;
                platform.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SetPlatformTextureSettings(platform);
                importer.SaveAndReimport();
            }
            var shaderImporter = AssetImporter.GetAtPath(PackagePath + "/Runtime/Shaders/SkinUrp.shader") as ShaderImporter;
            if (shaderImporter != null)
            {
                shaderImporter.SetDefaultTextures(new[] { "_ShadowCurveLUT", "_SkinResponseLUT" },
                    new Texture[] { null, AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultResponsePath) });
                shaderImporter.SaveAndReimport();
            }
        }

        private static void RebuildLoadedCurves()
        {
            foreach (var curve in Resources.FindObjectsOfTypeAll<SkinShadowCurve>())
                if (AssetDatabase.Contains(curve) && !AssetDatabase.GetAssetPath(curve).StartsWith("Packages/", StringComparison.Ordinal)) BakeCurve(curve);
        }
    }
}

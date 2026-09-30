using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace HoShader.SkinURP.Editor
{
    /// <summary>Creates our own LUT assets; never reads or copies reference-package assets.</summary>
    [InitializeOnLoad]
    public static class SkinLutAssets
    {
        public const string PackagePath = "Packages/com.hoshader.skin-urp";
        public const string DefaultCurvePath = PackagePath + "/Runtime/Luts/DefaultShadowCurve.asset";
        public const string DefaultResponsePath = PackagePath + "/Runtime/Luts/SkinResponseLUT.asset";
        public const int ResponseWidth = 256;
        public const int ResponseHeight = 64;

        static SkinLutAssets()
        {
            Undo.undoRedoPerformed += RebuildLoadedCurves;
        }

        [MenuItem("Assets/Create/HoShader/Skin Shadow Curve", priority = 310)]
        public static void CreateCurveAsset()
        {
            string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
            string folder = string.IsNullOrEmpty(selected) ? "Assets" : selected;
            if (!AssetDatabase.IsValidFolder(folder)) folder = Path.GetDirectoryName(folder).Replace('\\', '/');
            if (!folder.StartsWith("Assets", StringComparison.Ordinal)) folder = "Assets";
            string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/Skin Shadow Curve.asset");
            Selection.activeObject = CreateCurve(path, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        }

        public static SkinShadowCurve CreateCurve(string path, AnimationCurve curve)
        {
            var profile = ScriptableObject.CreateInstance<SkinShadowCurve>();
            profile.Curve = new AnimationCurve(curve.keys) { preWrapMode = WrapMode.ClampForever, postWrapMode = WrapMode.ClampForever };
            AssetDatabase.CreateAsset(profile, path);
            BakeCurve(profile);
            AssetDatabase.SaveAssets();
            return profile;
        }

        public static SkinShadowCurve FindCurve(Texture texture)
        {
            if (texture == null) return null;
            string path = AssetDatabase.GetAssetPath(texture);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<SkinShadowCurve>(path);
        }

        public static void BakeCurve(SkinShadowCurve profile)
        {
            if (profile == null || !AssetDatabase.Contains(profile)) return;
            Texture2D texture = profile.LookupTexture;
            if (texture == null)
            {
                texture = new Texture2D(SkinShadowCurve.Resolution, 1, TextureFormat.RHalf, false, true);
                profile.LookupTexture = texture;
                AssetDatabase.AddObjectToAsset(texture, profile);
            }
            texture.name = "Shadow Curve LUT (255 x 1)";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 0;
            var pixels = new Color[SkinShadowCurve.Resolution];
            AnimationCurve curve = profile.Curve ?? AnimationCurve.Linear(0f, 0f, 1f, 1f);
            // Clamp samples monotonically and pin both endpoints, including overshooting tangents.
            float previous = 0f;
            for (int i = 0; i < pixels.Length; i++)
            {
                float value = i == 0 ? 0f : (i == pixels.Length - 1 ? 1f : curve.Evaluate(i / (float)(pixels.Length - 1)));
                if (float.IsNaN(value) || float.IsInfinity(value)) value = previous;
                value = Mathf.Max(previous, Mathf.Clamp01(value));
                pixels[i] = new Color(value, 0f, 0f, 1f);
                previous = value;
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            EditorUtility.SetDirty(texture);
            EditorUtility.SetDirty(profile);
        }

        public static Color EvaluateResponse(float grade, float responseWeight)
        {
            float x = Mathf.Clamp01(grade);
            float y = Mathf.Clamp01(responseWeight);
            float brightness = Mathf.Lerp(x, Mathf.SmoothStep(0f, 1f, x), y * 0.65f);
            float warm = Mathf.Sin(x * Mathf.PI) * y;
            // Relative response: black at the dark endpoint, neutral white at the bright endpoint.
            return new Color(brightness * (1f + warm * 0.18f), brightness * (1f - warm * 0.10f), brightness * (1f - warm * 0.20f), 1f);
        }

        // Development-only entry point. Shipped packages already contain these resources.
        [MenuItem("Tools/HoShader/Skin/Generate Package Default LUTs")]
        public static void GeneratePackageDefaults()
        {
            if (!AssetDatabase.IsValidFolder(PackagePath + "/Runtime/Luts"))
                AssetDatabase.CreateFolder(PackagePath + "/Runtime", "Luts");
            var curve = AssetDatabase.LoadAssetAtPath<SkinShadowCurve>(DefaultCurvePath);
            if (curve == null) curve = CreateCurve(DefaultCurvePath, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            else BakeCurve(curve);

            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(DefaultResponsePath);
            if (texture == null)
            {
                texture = new Texture2D(ResponseWidth, ResponseHeight, TextureFormat.RGBAHalf, false, true);
                AssetDatabase.CreateAsset(texture, DefaultResponsePath);
            }
            texture.name = "SkinResponseLUT";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.anisoLevel = 0;
            var pixels = new Color[ResponseWidth * ResponseHeight];
            for (int y = 0; y < ResponseHeight; y++)
                for (int x = 0; x < ResponseWidth; x++)
                    pixels[y * ResponseWidth + x] = EvaluateResponse(x / (float)(ResponseWidth - 1), y / (float)(ResponseHeight - 1));
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssets();

            var importer = AssetImporter.GetAtPath(PackagePath + "/Runtime/Shaders/SkinUrp.shader") as ShaderImporter;
            if (importer != null)
            {
                importer.SetDefaultTextures(new[] { "_ShadowCurveLUT", "_SkinResponseLUT" }, new Texture[] { curve.LookupTexture, texture });
                importer.SaveAndReimport();
            }
        }

        private static void RebuildLoadedCurves()
        {
            foreach (var curve in Resources.FindObjectsOfTypeAll<SkinShadowCurve>())
                if (AssetDatabase.Contains(curve) && !AssetDatabase.GetAssetPath(curve).StartsWith("Packages/", StringComparison.Ordinal)) BakeCurve(curve);
        }
    }
}

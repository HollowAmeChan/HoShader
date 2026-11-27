using System;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class SkinMaterialChecks
{
    private const string Package = "Packages/com.hoshader.skin-urp-stylized/";
    private const string RampMap = "_RampMap";
    private const string UseRamp = "_UseRamp";
    private const string LightingModel = "_UseFaceSdf";
    private const string FaceMap = "_FaceSdfMap";
    private const string HoShadowMode = "_HoRPShadowMode";
    private const string TensionToggle = "_HoTesionEnabled";
    private const string TensionMaps = "_HoTesionMaps";

    public static void Run()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(Package + "Runtime/Shaders/Skin.shader");
        Require(shader != null, "Skin shader must be loaded through its package path");
        Require(shader.name == "Ho/Skin/URP/Stylized", "Skin shader has its own menu name");

        var inspector = new SkinShaderGUI();
        LocalKeyword face = shader.keywordSpace.FindKeyword("_SKIN_FACE_SDF");
        LocalKeyword tension = shader.keywordSpace.FindKeyword("_HO_GD_TENSION");
        LocalKeyword hoShadows = shader.keywordSpace.FindKeyword("_SKIN_HO_CAST_SHADOWS");
        Require(face.isValid && tension.isValid && !hoShadows.isValid, "Face and Tension retain variants; Ho reception needs no material keyword");

        Texture2D neutral = CheckRampImport("ShadowNeutral.png");
        Texture2D warm = CheckRampImport("ShadowWarm.png");
        var first = new Material(shader);
        var second = new Material(shader);
        var controlMap = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        try
        {
            CheckDefaults(inspector, first, face, tension);
            CheckRamp(inspector, first, neutral);
            CheckFace(inspector, first, controlMap, face);
            CheckTension(inspector, first, controlMap, tension);
            CheckHoShadows(inspector, first, second, hoShadows);
            CheckDefaults(inspector, second, face, tension);
            CheckSelectionUndo(inspector, first, second, neutral, warm);
        }
        finally
        {
            Undo.ClearUndo(first);
            Undo.ClearUndo(second);
            Object.DestroyImmediate(controlMap);
            Object.DestroyImmediate(second);
            Object.DestroyImmediate(first);
        }

        Debug.Log("Skin material checks passed: independent defaults, both imported RGBA ramps, Face map assignment and removal, Ho Shadows sync, Tension masks, and multi-material Undo/Redo.");
    }

    private static Texture2D CheckRampImport(string fileName)
    {
        string path = Package + "Runtime/Textures/" + fileName;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        Require(texture != null, fileName + " is available at the Inspector preset path");
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        Require(importer != null && !importer.sRGBTexture && !importer.mipmapEnabled, fileName + " imports as linear data without mipmaps");
        Require(importer.alphaSource == TextureImporterAlphaSource.FromInput && !importer.alphaIsTransparency,
            fileName + " preserves data alpha without transparent color dilation");
        Require(importer.textureCompression == TextureImporterCompression.Uncompressed, fileName + " does not compress packed channels");
        Require(texture.width == 256 && texture.height == 1 && texture.format == TextureFormat.RGBA32 && texture.mipmapCount == 1,
            fileName + " is an imported 256 x 1, single-mip RGBA8 texture");
        Require(texture.wrapModeU == TextureWrapMode.Clamp && texture.wrapModeV == TextureWrapMode.Clamp
            && texture.filterMode == FilterMode.Bilinear, fileName + " uses Clamp and Bilinear");
        return texture;
    }

    private static void CheckDefaults(SkinShaderGUI inspector, Material material, LocalKeyword face, LocalKeyword tension)
    {
        inspector.ValidateMaterial(material);
        Require(material.GetTexture(RampMap) == null && material.GetFloat(UseRamp) == 0f,
            "Fresh materials select the analytic ramp without an assigned texture");
        Require(material.GetFloat(LightingModel) == 0f && !material.IsKeywordEnabled(face), "Fresh materials use geometric diffuse");
        Require(material.GetFloat(TensionToggle) == 0f && !material.IsKeywordEnabled(tension)
            && material.GetVector(TensionMaps) == Vector4.zero, "Fresh materials have neutral Tension state");
        Require(material.GetFloat("_HoSSSProfileId") == 0f && material.GetFloat("_HoSurfaceThickness") == 0f,
            "Fresh materials have neutral Ho SSS state");
    }

    private static void CheckRamp(SkinShaderGUI inspector, Material material, Texture2D preset)
    {
        material.SetTexture(RampMap, preset);
        inspector.ValidateMaterial(material);
        Require(material.GetFloat(UseRamp) == 1f, "Assigning a Ramp enables texture sampling");

        material.SetTexture(RampMap, null);
        inspector.ValidateMaterial(material);
        Require(material.GetFloat(UseRamp) == 0f, "Clearing the Ramp restores the analytic curve");
    }

    private static void CheckFace(SkinShaderGUI inspector, Material material, Texture2D map, LocalKeyword keyword)
    {
        material.SetFloat(LightingModel, 1f);
        inspector.ValidateMaterial(material);
        Require(!material.IsKeywordEnabled(keyword) && material.GetFloat(LightingModel) == 1f,
            "Selecting SDF without a map retains the model choice and uses geometry");

        material.SetTexture(FaceMap, map);
        inspector.ValidateMaterial(material);
        Require(material.IsKeywordEnabled(keyword), "An enabled Face with a map selects the SDF variant");

        material.SetFloat("_ShadowMode", 1f);
        inspector.ValidateMaterial(material);
        Require(material.IsKeywordEnabled(keyword) && material.GetFloat(LightingModel) == 1f,
            "Switching to ThreeBand retains the SDF lighting model and variant");

        material.SetTexture(FaceMap, null);
        inspector.ValidateMaterial(material);
        Require(!material.IsKeywordEnabled(keyword) && material.GetFloat(LightingModel) == 1f,
            "Removing the map restores geometry while preserving user intent");

        material.SetTexture(FaceMap, map);
        material.SetFloat(LightingModel, 0f);
        inspector.ValidateMaterial(material);
        Require(!material.IsKeywordEnabled(keyword) && material.GetTexture(FaceMap) == map,
            "Selecting Default leaves the SDF texture assigned");
        material.SetFloat("_ShadowMode", 0f);
    }

    private static void CheckTension(SkinShaderGUI inspector, Material material, Texture2D map, LocalKeyword keyword)
    {
        string[] properties =
        {
            "_HoTesionStretchBaseColor", "_HoTesionCompressionBaseColor",
            "_HoTesionStretchNormal", "_HoTesionCompressionNormal"
        };
        material.SetFloat(TensionToggle, 1f);
        inspector.ValidateMaterial(material);
        Require(material.IsKeywordEnabled(keyword), "Tension toggle selects the local variant");
        for (int index = 0; index < properties.Length; index++)
        {
            material.SetTexture(properties[index], map);
            inspector.ValidateMaterial(material);
            Vector4 expected = Vector4.zero;
            expected[index] = 1f;
            Require(material.GetVector(TensionMaps) == expected, properties[index] + " toggles only its own packed map component");
            material.SetTexture(properties[index], null);
            inspector.ValidateMaterial(material);
            Require(material.GetVector(TensionMaps) == Vector4.zero, properties[index] + " clears its component when removed");
        }

        material.SetFloat(TensionToggle, 0f);
        inspector.ValidateMaterial(material);
        Require(!material.IsKeywordEnabled(keyword), "Turning Tension off deselects its variant");
    }

    private static void CheckHoShadows(SkinShaderGUI inspector, Material first, Material second, LocalKeyword keyword)
    {
        Require(first.GetFloat(HoShadowMode) == 1f && !keyword.isValid,
            "New materials use automatic Ho main reception");
        first.SetFloat(HoShadowMode, 2f);
        inspector.ValidateMaterial(first);
        Require(first.GetFloat(HoShadowMode) == 2f && second.GetFloat(HoShadowMode) == 1f,
            "Full reception changes only the selected material's uniform");
        first.SetFloat(HoShadowMode, 1f);
        inspector.ValidateMaterial(first);
        Require(first.GetFloat(HoShadowMode) == 1f, "Main reception persists without a keyword");
    }

    private static void CheckSelectionUndo(SkinShaderGUI inspector, Material first, Material second, Texture2D neutral, Texture2D warm)
    {
        first.SetTexture(RampMap, neutral);
        inspector.ValidateMaterial(first);
        inspector.ValidateMaterial(second);
        var targets = new Object[] { first, second };
        var editor = UnityEditor.Editor.CreateEditor(targets, typeof(MaterialEditor)) as MaterialEditor;
        Require(editor != null, "Unity creates a MaterialEditor for the multi-material test selection");
        try
        {
            MaterialProperty ramp = MaterialEditor.GetMaterialProperty(targets, RampMap);
            Require(ramp.hasMixedValue, "Neutral and empty slots start as a mixed multi-selection");
            Undo.IncrementCurrentGroup();
            editor.RegisterPropertyChangeUndo("Apply Warm Shadow Ramp");
            ramp.textureValue = warm;
            inspector.ValidateMaterial(first);
            inspector.ValidateMaterial(second);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Require(first.GetTexture(RampMap) == warm && second.GetTexture(RampMap) == warm
                && first.GetFloat(UseRamp) == 1f && second.GetFloat(UseRamp) == 1f, "One assignment applies the preset to both materials");

            Undo.PerformUndo();
            Require(first.GetTexture(RampMap) == neutral && first.GetFloat(UseRamp) == 1f
                && second.GetTexture(RampMap) == null && second.GetFloat(UseRamp) == 0f, "Undo restores both prior textures and flags");

            Undo.PerformRedo();
            Require(first.GetTexture(RampMap) == warm && second.GetTexture(RampMap) == warm
                && first.GetFloat(UseRamp) == 1f && second.GetFloat(UseRamp) == 1f, "Redo restores both preset textures and flags");
        }
        finally
        {
            Object.DestroyImmediate(editor);
        }
    }

    private static void Require(bool value, string message)
    {
        if (!value)
            throw new InvalidOperationException("Skin material check failed: " + message);
    }
}

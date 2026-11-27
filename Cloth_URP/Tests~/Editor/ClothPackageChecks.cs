using System;
using System.Linq;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

public static class ClothPackageChecks
{
    public static void Run()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        string path = "Packages/com.hoshader.cloth-urp/Runtime/Shaders/Cloth.shader";
        Require(PackageInfo.FindForAssetPath(path)?.name == "com.hoshader.cloth-urp", "UPM resolution");
        Require(!PackageInfo.GetAllRegisteredPackages().Any(p => p.name == "jp.lilxyzw.liltoon"), "no lilToon material package");
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
        Require(shader != null && shader.isSupported, "shader supported on " + SystemInfo.graphicsDeviceType);
        var material = new Material(shader);
        Require(material.passCount == 15 && material.FindPass("HO_OIT_SHADOW_RECEIVER") == 14,
            "Append the OIT shadow receiver while preserving existing pass indices");
        ClothShaderGUI.SyncMaterial(material);
        Require(material.GetVector("_PBRMapFlags") == Vector4.zero, "built-in defaults are not authored maps");
        Require(material.GetFloat("_Metallic") == 0 && material.GetFloat("_MetallicMapScale") == 1, "new metallic defaults");
        Require(material.GetFloat("_Reflectance") == .04f, "absolute dielectric F0");
        var texture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        foreach (string map in new[] { "_PBRMap", "_MetallicGlossMap", "_ReflectanceTex", "_SmoothnessTex" }) material.SetTexture(map, texture);
        ClothShaderGUI.SyncMaterial(material);
        Require(material.GetVector("_PBRMapFlags") == Vector4.one, "assigned-map derivation");
        foreach (string map in new[] { "_PBRMap", "_MetallicGlossMap", "_ReflectanceTex", "_SmoothnessTex" }) material.SetTexture(map, null);
        foreach (int mode in new[] { 0, 1, 2 })
        {
            material.SetFloat("_SurfaceMode", mode);
            ClothShaderGUI.SyncMaterial(material);
            Require(material.renderQueue == (mode == 0 ? 2000 : mode == 1 ? 2450 : 3000), "surface queue " + mode);
            Require(material.IsKeywordEnabled("_ALPHATEST_ON") == (mode == 1), "cutout keyword");
            Require(material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") == (mode == 2), "transparent keyword");
            Require(material.GetFloat("_SrcBlend") == 1 && material.GetFloat("_DstBlend") == (mode == 2 ? 10 : 0), "premultiplied blend");
        }
        material.SetFloat("_QueueControl", 1); material.renderQueue = 3123;
        ClothShaderGUI.SyncMaterial(material);
        Require(material.renderQueue == 3123 && material.GetFloat("_HoOITMaterialQueue") == 3123, "manual queue preserved");
        material.SetFloat("_SurfaceMode", 0); ClothShaderGUI.SyncMaterial(material);
        void Compile(int pass, string context)
        {
            Debug.Log("CLOTH_COMPILE " + pass + " " + context);
            ShaderUtil.CompilePass(material, pass, true);
            foreach (var message in ShaderUtil.GetShaderMessages(shader))
                if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error) Debug.LogError(message.message + " " + message.file + ":" + message.line);
            Require(ShaderUtil.IsPassCompiled(material, pass) && !ShaderUtil.ShaderHasError(shader), "compile " + pass + " " + context);
        }
        for (int pass = 0; pass < material.passCount; ++pass) Compile(pass, "baseline");
        material.SetFloat("_HoTesionEnabled", 1); material.SetFloat("_HoRPShadowMode", 2); material.SetFloat("_SurfaceMode", 1);
        ClothShaderGUI.SyncMaterial(material);
        foreach (int pass in new[] { 0, 5, 6, 8, 13 }) Compile(pass, "cutout + Tension + Ho shadows");
        Shader.EnableKeyword("_CLUSTER_LIGHT_LOOP"); Shader.EnableKeyword("_MAIN_LIGHT_SHADOWS_CASCADE");
        Shader.EnableKeyword("_ADDITIONAL_LIGHT_SHADOWS"); Shader.EnableKeyword("_SHADOWS_SOFT_HIGH");
        Compile(0, "Forward+ + cascades + additional shadows");
        Shader.DisableKeyword("_CLUSTER_LIGHT_LOOP"); Shader.DisableKeyword("_MAIN_LIGHT_SHADOWS_CASCADE");
        Shader.DisableKeyword("_ADDITIONAL_LIGHT_SHADOWS"); Shader.DisableKeyword("_SHADOWS_SOFT_HIGH");
        Shader.EnableKeyword("PROBE_VOLUMES_L1"); Compile(0, "APV L1"); Shader.DisableKeyword("PROBE_VOLUMES_L1");
        Shader.EnableKeyword("PROBE_VOLUMES_L2"); Compile(0, "APV L2"); Shader.DisableKeyword("PROBE_VOLUMES_L2");
        material.SetFloat("_SurfaceMode", 2); ClothShaderGUI.SyncMaterial(material);
        Compile(0, "transparent"); Compile(1, "OIT");
        Debug.Log("CLOTH_PACKAGE_CHECKS_OK " + Application.unityVersion + " " + SystemInfo.graphicsDeviceType);
        UnityEngine.Object.DestroyImmediate(material); UnityEngine.Object.DestroyImmediate(texture);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Cloth_URP: " + message);
    }
}

using System;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Mode = HoShader.HairURP.Editor.HairShaderGUI.SurfaceMode;

public static class HairSurfaceModeSmoke
{
    public static void Run()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader");
        Require(shader != null && shader.isSupported && !ShaderUtil.ShaderHasError(shader), "import Hair.shader");
        var material = new Material(shader);
        const string path = "Assets/HairSurfaceModeFixture.mat";
        AssetDatabase.CreateAsset(material, path);
        try
        {
            State(material, Mode.Opaque, "Opaque", -1, BlendMode.One, BlendMode.Zero, true, true, false);
            Set(material, Mode.Cutout);
            State(material, Mode.Cutout, "TransparentCutout", 2450, BlendMode.One, BlendMode.Zero, true, true, false);
            Set(material, Mode.Transparent);
            State(material, Mode.Transparent, "Transparent", 3000, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, false, false);

            material.SetFloat("_TransparentShadows", 1);
            material.SetFloat("_TransparentHoCoverage", 1);
            material.SetFloat("_UseHoOIT", 1);
            HairShaderGUI.SyncSurfaceMode(material);
            State(material, Mode.Transparent, "Transparent", 3000, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, true, true);
            Require(material.FindPass("HoOIT") >= 0 || material.FindPass("HO_OIT") >= 0, "Ho OIT shader pass exists");
            Require(material.GetShaderPassEnabled("Forward"), "Forward remains enabled with Ho OIT");

            material.renderQueue = -1;
            HairShaderGUI.SyncSurfaceMode(material);
            State(material, Mode.Transparent, "Transparent", 3000, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, true, true);

            CheckMixedInspectorEdit(material);

            material.renderQueue = 3115;
            Set(material, Mode.Opaque);
            State(material, Mode.Opaque, "Opaque", 3115, BlendMode.One, BlendMode.Zero, true, true, false);
            Require(material.GetFloat("_TransparentShadows") == 1 && material.GetFloat("_TransparentHoCoverage") == 1
                && material.GetFloat("_UseHoOIT") == 1, "retain dormant transparent settings");
            Set(material, Mode.Transparent);
            State(material, Mode.Transparent, "Transparent", 3115, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, true, true);
            material.renderQueue = 3000;
            Set(material, Mode.Opaque);
            material.SetFloat("_AlphaClip", 1);
            HairShaderGUI.SyncSurfaceMode(material);
            State(material, Mode.Cutout, "TransparentCutout", 2450, BlendMode.One, BlendMode.Zero, true, true, false);
            Require(material.GetFloat("_AlphaClip") == 0, "legacy cutout value migrated once");

            Undo.IncrementCurrentGroup();
            Undo.RecordObject(material, "Hair surface transition");
            Set(material, Mode.Transparent);
            Undo.FlushUndoRecordObjects();
            Undo.PerformUndo();
            State(material, Mode.Cutout, "TransparentCutout", 2450, BlendMode.One, BlendMode.Zero, true, true, false);
            Undo.PerformRedo();
            State(material, Mode.Transparent, "Transparent", 3000, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, true, true);

            int before = EditorUtility.GetDirtyCount(material);
            HairShaderGUI.SyncSurfaceMode(material);
            Require(EditorUtility.GetDirtyCount(material) == before, "unchanged material remains untouched by validation");
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            State(material, Mode.Transparent, "Transparent", 3000, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, true, true);
            Debug.Log("HAIR_SURFACE_MODE_STATE_OK migration/queue/keyword/blend/depthwrite/pass gating/undo/save");
        }
        finally
        {
            AssetDatabase.DeleteAsset(path);
        }
    }

    private static void Set(Material material, Mode mode) => HairShaderGUI.SetSurfaceMode(material, mode);

    private static void CheckMixedInspectorEdit(Material material)
    {
        var custom = new Material(material.shader) { renderQueue = 3115 };
        try
        {
            // One target has a standard queue left over from another mode.
            material.renderQueue = (int)RenderQueue.AlphaTest;
            var targets = new UnityEngine.Object[] { material, custom };
            float[] previousModes = HairMaterialUtility.CaptureSurfaceModes(targets);
            MaterialProperty mode = MaterialEditor.GetMaterialProperty(targets, "_SurfaceMode");
            Require(mode.hasMixedValue, "two different surface modes before selection");
            mode.floatValue = (float)Mode.Cutout;
            HairMaterialUtility.SyncInspectorChanges(targets, previousModes, inspectorChanged: false);
            State(material, Mode.Cutout, "TransparentCutout", 2450, BlendMode.One, BlendMode.Zero, true, true, false);
            State(custom, Mode.Cutout, "TransparentCutout", 3115, BlendMode.One, BlendMode.Zero, true, true, false);

            previousModes = HairMaterialUtility.CaptureSurfaceModes(targets);
            material.renderQueue = (int)RenderQueue.Transparent;
            mode = MaterialEditor.GetMaterialProperty(targets, "_SurfaceMode");
            mode.floatValue = (float)Mode.Opaque;
            HairMaterialUtility.SyncInspectorChanges(targets, previousModes, inspectorChanged: false);
            State(material, Mode.Opaque, "Opaque", -1, BlendMode.One, BlendMode.Zero, true, true, false);
            State(custom, Mode.Opaque, "Opaque", 3115, BlendMode.One, BlendMode.Zero, true, true, false);

            Set(material, Mode.Transparent);
            State(material, Mode.Transparent, "Transparent", 3000, BlendMode.SrcAlpha, BlendMode.OneMinusSrcAlpha, false, true, true);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(custom);
        }
    }

    private static void State(Material material, Mode mode, string tag, int queue, BlendMode source, BlendMode destination,
        bool depthWrite, bool shadow, bool oit)
    {
        Require(material.GetFloat("_SurfaceMode") == (float)mode, "surface " + mode);
        Require(material.GetTag("RenderType", false) == tag, "RenderType " + tag);
        Require(material.rawRenderQueue == queue, "raw queue=" + queue);
        Require(material.GetFloat("_HoOITMaterialQueue") == material.renderQueue, "effective OIT queue mirror " + mode);
        Require(material.GetFloat("_SrcBlend") == (float)source && material.GetFloat("_DstBlend") == (float)destination, "blend factors " + mode);
        Require(material.GetFloat("_DepthWrite") == (depthWrite ? 1 : 0), "depth write " + mode);
        Require(material.IsKeywordEnabled("_ALPHATEST_ON") == (mode == Mode.Cutout), "cutout keyword " + mode);
        Require(material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") == (mode == Mode.Transparent), "transparent keyword " + mode);
        Require(material.GetShaderPassEnabled("ShadowCaster") == shadow, "shadow pass " + mode);
        Require(material.GetShaderPassEnabled("HoOIT") == oit, "OIT pass " + mode);
    }

    private static void Require(bool pass, string message)
    {
        if (!pass)
            throw new InvalidOperationException("Hair surface mode state: " + message);
    }
}

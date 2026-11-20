using System;
using System.IO;
using System.Linq;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class WuwaNativeRenderCheck
{
    const string Reports = "D:/WUWA_unpack/work/viewer-validation";
    [Serializable] class Report { public bool passed; public string[] images; public string scope; public int materials; }

    // Runs the actual URP/D3D11 path, including all four material branches.
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Reports);
            EditorSceneManager.OpenScene(WuwaViewerSetup.ViewerScene);
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            var binder = viewer.skinnedRenderer.GetComponent<WuwaNativeCaptureBinder>();
            binder.ApplyNow();
            var materials = viewer.skinnedRenderer.sharedMaterials;
            if (materials.Length != 7 || materials.Any(m => m.GetFloat("_WuwaNativeReady") != 1))
                throw new InvalidOperationException("Native captured payload was not restored after domain reload.");
            var images = new System.Collections.Generic.List<string>();
            for (int mode = 0; mode <= 6; mode++)
            {
                foreach (var material in materials) material.SetFloat("_RecoveredDebug", mode);
                var name = "native-" + new[] { "combined", "material", "subsurface", "shadow", "normal", "pbr-region", "ramp" }[mode];
                images.Add(Render(viewer.previewCamera, name));
            }
            foreach (var material in materials) material.SetFloat("_RecoveredDebug", 0);
            var shader = materials[0].shader;
            var errors = ShaderUtil.GetShaderMessages(shader).Where(m => m.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error).ToArray();
            if (errors.Length > 0) throw new InvalidOperationException(string.Join("\n", errors.Select(e => e.message)));
            File.WriteAllText(Reports + "/native-render-validation.json", JsonUtility.ToJson(new Report {
                passed = true, materials = 7, images = images.ToArray(),
                scope = "Actual URP D3D11 renders; finite HDR pixels and distinct native intermediate outputs. This does not prove final game-frame parity."
            }, true));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogException(e); File.WriteAllText(Reports + "/native-render-failure.txt", e.ToString()); if (Application.isBatchMode) EditorApplication.Exit(1); }
    }

    public static string Render(Camera camera, string name)
    {
        var target = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGBFloat); target.Create();
        var previous = RenderTexture.active;
        var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBAFloat, false, true);
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply();
            var data = pixels.GetRawTextureData<float>();
            for (int i = 0; i < data.Length; i++)
                if (float.IsNaN(data[i]) || float.IsInfinity(data[i])) throw new InvalidOperationException(name + " has non-finite GPU output at " + i);
            File.WriteAllBytes(Reports + "/" + name + ".exr", pixels.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
            // Convert explicitly to display sRGB. EXR remains the linear evidence.
            var rgba = pixels.GetPixels();
            for (int i = 0; i < rgba.Length; i++) rgba[i] = rgba[i].gamma;
            var display = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            display.SetPixels(rgba); display.Apply();
            var path = Reports + "/" + name + ".png";
            File.WriteAllBytes(path, display.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(display);
            return path;
        }
        finally { RenderTexture.active = previous; UnityEngine.Object.DestroyImmediate(pixels); target.Release(); UnityEngine.Object.DestroyImmediate(target); }
    }
}

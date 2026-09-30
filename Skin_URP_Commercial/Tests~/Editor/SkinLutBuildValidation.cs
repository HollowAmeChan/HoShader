using System;
using System.IO;
using System.Linq;
using HoShader.SkinURP.Editor;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class SkinLutBuildValidation
{
    private static int warmup;
    private static string comparisonScene;

    public static void Run()
    {
        try
        {
            // A one-shot render must wait for the actual shader, not capture Unity's async placeholder.
            ShaderUtil.allowAsyncCompilation = false;
            SkinLutAssets.GeneratePackageDefaults();
            var pipeline = AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/SkinLutChecks" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>).First();
            var renderer = AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/SkinLutChecks" })
                .Select(AssetDatabase.GUIDToAssetPath).Select(AssetDatabase.LoadAssetAtPath<UniversalRendererData>).First();
            renderer.renderingMode = RenderingMode.ForwardPlus;
            renderer.SetDirty();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            comparisonScene = SkinLutDemoScene.CreateScene("Assets/SkinLutChecks", false, true);
            warmup = 0;
            EditorApplication.update += CaptureAndBuild;
            EditorApplication.QueuePlayerLoopUpdate();
        }
        catch (Exception e) { Debug.LogError("SKINLUT BUILD=FAIL " + e); EditorApplication.Exit(1); }
    }

    private static void CaptureAndBuild()
    {
        if (++warmup < 5)
        {
            // Batchmode has no ordinary Game View render loop. Warm the actual SRP, not only Editor updates.
            var warmTarget = RenderTexture.GetTemporary(960, 360, 24, RenderTextureFormat.ARGBFloat);
            RenderPipeline.SubmitRenderRequest(Camera.main, new UniversalRenderPipeline.SingleCameraRequest { destination = warmTarget });
            RenderTexture.ReleaseTemporary(warmTarget);
            EditorApplication.QueuePlayerLoopUpdate();
            return;
        }
        EditorApplication.update -= CaptureAndBuild;
        try
        {
            var camera = Camera.main;
            var target = new RenderTexture(960, 360, 24, RenderTextureFormat.ARGBFloat);
            target.Create();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var read = new Texture2D(960, 360, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            read.ReadPixels(new Rect(0, 0, 960, 360), 0, 0); read.Apply();
            Color[] colors = read.GetPixels();
            if (colors.Count(c => c.r > c.b * 1.15f && c.r > 0.15f) < 1000)
                throw new InvalidOperationException("Comparison capture contains no diffuse skin response");
            if (QualitySettings.activeColorSpace == ColorSpace.Linear)
                for (int i = 0; i < colors.Length; i++) colors[i] = colors[i].gamma;
            read.SetPixels(colors); read.Apply();
            string resultFolder = Path.GetFullPath(Path.Combine(Application.dataPath, "../TestResults/SkinLut"));
            Directory.CreateDirectory(resultFolder);
            File.WriteAllBytes(Path.Combine(resultFolder, "comparison.png"), read.EncodeToPNG());
            RenderTexture.active = null;
            UnityEngine.Object.DestroyImmediate(read);
            UnityEngine.Object.DestroyImmediate(target);
            AssetDatabase.SaveAssets();
            string player = Path.Combine(resultFolder, "Player/SkinLutCheck.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(player));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { comparisonScene }, locationPathName = player, target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded) throw new InvalidOperationException("Player build failed: " + report.summary.result);
            Debug.Log("SKINLUT BUILD=PASS player=" + player + " scene=" + comparisonScene);
            EditorApplication.Exit(0);
        }
        catch (Exception e) { Debug.LogError("SKINLUT BUILD=FAIL " + e); EditorApplication.Exit(1); }
    }
}

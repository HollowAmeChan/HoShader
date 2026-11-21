using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// P0 capture replay. This deliberately renders the imported static pose with
// the captured camera before any Animator or orbit-camera code can change it.
public static class WuwaNativeRenderCheck
{
    const string Reports = "D:/WUWA_unpack/work/viewer-validation";
    const int Width = 1920;
    const int Height = 1080;
    static readonly string[] IntermediateNames = { "combined", "material", "subsurface", "shadow", "normal", "pbr-region", "ramp" };

    [Serializable] class CameraReport
    {
        public Vector3 position, forward, up;
        public float fieldOfView, aspect;
    }
    [Serializable] class CaptureReport
    {
        public string name, meshAsset, captureFolder;
        public int vertices, submeshes;
        public CameraReport camera;
        public string[] images;
        public string[] linearReports;
    }
    [Serializable] class Report
    {
        public bool passed;
        public string scope;
        public CaptureReport[] captures;
    }

    [Serializable] class LinearChannelReport
    {
        public string name;
        public int finiteValues;
        public float min, max;
        public double mean;
    }

    [Serializable] class LinearReport
    {
        public string schema = "hoshader.wuwa.linear-render.v1";
        public string name, colorSpace = "Linear", textureFormat = "RGBAFloat";
        public int width, height;
        public string rawSha256, exrPath;
        public LinearChannelReport[] channels;
    }

    [MenuItem("HoShader/WUWA/Render P0 Capture Comparisons")]
    public static void RunBoth()
    {
        try
        {
            Directory.CreateDirectory(Reports);
            var results = new[] { RenderCapture(false), RenderCapture(true) };
            File.WriteAllText(Reports + "/p0-capture-comparison.json", JsonUtility.ToJson(new Report {
                passed = true,
                captures = results,
                scope = "WWMI static pose and captured camera; Unity URP D3D11 ForwardRecovered intermediate outputs. Raw MRT parity and final game-frame parity remain separate P0/P1 checks."
            }, true));
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Reports);
            File.WriteAllText(Reports + "/p0-capture-failure.txt", error.ToString());
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    // Kept as the old batch entry point; it now runs the fixed fullbody+closeup pair.
    public static void Run() => RunBoth();

    static CaptureReport RenderCapture(bool closeup)
    {
        EditorSceneManager.OpenScene(WuwaViewerSetup.ViewerScene);
        var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
        if (!viewer || !viewer.skinnedRenderer || !viewer.previewCamera)
            throw new InvalidOperationException("Viewer, renderer or preview camera is missing.");

        var renderer = viewer.skinnedRenderer;
        var camera = viewer.previewCamera;
        var originalMesh = renderer.sharedMesh;
        var originalMaterials = renderer.sharedMaterials;
        var originalRect = camera.rect;
        var originalFov = camera.fieldOfView;
        var originalAspect = camera.aspect;
        var originalCameraPosition = camera.transform.localPosition;
        var originalCameraRotation = camera.transform.localRotation;
        var originalRendererRotation = renderer.transform.localRotation;
        var originalRendererPosition = renderer.transform.localPosition;
        var originalRendererScale = renderer.transform.localScale;
        var originalBones = renderer.bones;
        var originalRootBone = renderer.rootBone;
        var originalBounds = renderer.localBounds;
        var originalUpdateWhenOffscreen = renderer.updateWhenOffscreen;
        Material[] clones = null;
        try
        {
            // Configure from the ignored native payload asset, then isolate all debug writes.
            WuwaNativeMaterialImport.ConfigureViewer(viewer);
            var captureMesh = WuwaCapturedPoseImport.Import(closeup);
            WuwaCapturedPoseBinding.ApplyStatic(renderer, captureMesh);
            WuwaCapturedPoseImport.ApplyCamera(camera, closeup);
            camera.rect = new Rect(0, 0, 1, 1);
            camera.pixelRect = new Rect(0, 0, Width, Height);
            clones = renderer.sharedMaterials.Select(source => new Material(source) { name = source.name + " (P0 clone)" }).ToArray();
            renderer.sharedMaterials = clones;
            var binder = renderer.GetComponent<WuwaNativeCaptureBinder>();
            if (!binder) throw new InvalidOperationException("Native capture binder is missing.");
            binder.targetRenderer = renderer;
            binder.capture = renderer.GetComponent<WuwaNativeCaptureBinder>().capture;
            binder.ApplyNow();

            var imagePaths = new List<string>();
            var linearReports = new List<string>();
            for (int mode = 0; mode < IntermediateNames.Length; mode++)
            {
                foreach (var material in clones) material.SetFloat("_RecoveredDebug", mode);
                var renderName = "p0-" + (closeup ? "closeup" : "fullbody") + "-" + IntermediateNames[mode];
                imagePaths.Add(Render(camera, renderName));
                linearReports.Add(Reports + "/" + renderName + ".linear.json");
            }

            var pose = WuwaCapturedPoseImport.ReadCamera(closeup);
            return new CaptureReport {
                name = closeup ? "closeup" : "fullbody",
                meshAsset = "Assets/WuwaPreview/Geometry/" + captureMesh.name + ".asset",
                captureFolder = closeup ? "FrameAnalysis-2026-11-20-132456-锁暝2" : "FrameAnalysis-2026-11-20-132248-锁暝1",
                vertices = captureMesh.vertexCount,
                submeshes = captureMesh.subMeshCount,
                camera = new CameraReport { position = pose.position, forward = pose.forward, up = pose.up, fieldOfView = pose.fieldOfView, aspect = pose.aspect },
                images = imagePaths.ToArray(), linearReports = linearReports.ToArray()
            };
        }
        finally
        {
            if (clones != null)
                foreach (var material in clones) if (material) UnityEngine.Object.DestroyImmediate(material);
            renderer.sharedMesh = originalMesh;
            renderer.sharedMaterials = originalMaterials;
            camera.rect = originalRect;
            camera.fieldOfView = originalFov;
            camera.aspect = originalAspect;
            camera.transform.localPosition = originalCameraPosition;
            camera.transform.localRotation = originalCameraRotation;
            renderer.transform.localRotation = originalRendererRotation;
            renderer.transform.localPosition = originalRendererPosition;
            renderer.transform.localScale = originalRendererScale;
            renderer.bones = originalBones;
            renderer.rootBone = originalRootBone;
            renderer.localBounds = originalBounds;
            renderer.updateWhenOffscreen = originalUpdateWhenOffscreen;
            // This command intentionally does not save the scene's temporary pose/camera changes.
        }
    }

    public static string Render(Camera camera, string name)
    {
        var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGBFloat) { name = name + " target" };
        target.Create();
        var previous = RenderTexture.active;
        var pixels = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true) { name = name + " readback" };
        try
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            pixels.Apply();
            var data = pixels.GetRawTextureData<float>();
            for (int i = 0; i < data.Length; i++)
                if (float.IsNaN(data[i]) || float.IsInfinity(data[i]))
                    throw new InvalidOperationException(name + " has non-finite GPU output at " + i);
            var exrPath = Reports + "/" + name + ".exr";
            File.WriteAllBytes(exrPath, pixels.EncodeToEXR(Texture2D.EXRFlags.CompressZIP));
            WriteLinearReport(name, exrPath, pixels, data);
            var rgba = pixels.GetPixels();
            for (int i = 0; i < rgba.Length; i++) rgba[i] = rgba[i].gamma;
            var display = new Texture2D(Width, Height, TextureFormat.RGBA32, false) { name = name + " display" };
            display.SetPixels(rgba);
            display.Apply();
            var pngPath = Reports + "/" + name + ".png";
            File.WriteAllBytes(pngPath, display.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(display);
            return pngPath;
        }
        finally
        {
            RenderTexture.active = previous;
            UnityEngine.Object.DestroyImmediate(pixels);
            target.Release();
            UnityEngine.Object.DestroyImmediate(target);
        }
    }

    static void WriteLinearReport(string name, string exrPath, Texture2D pixels, Unity.Collections.NativeArray<float> data)
    {
        var raw = pixels.GetRawTextureData<byte>().ToArray();
        var channels = new LinearChannelReport[4];
        var labels = new[] { "r", "g", "b", "a" };
        for (var channel = 0; channel < channels.Length; channel++)
        {
            var report = new LinearChannelReport { name = labels[channel], min = float.PositiveInfinity, max = float.NegativeInfinity };
            double sum = 0;
            for (var pixel = 0; pixel < pixels.width * pixels.height; pixel++)
            {
                var value = data[pixel * 4 + channel];
                if (float.IsNaN(value) || float.IsInfinity(value)) continue;
                report.finiteValues++;
                report.min = Mathf.Min(report.min, value);
                report.max = Mathf.Max(report.max, value);
                sum += value;
            }
            report.mean = report.finiteValues == 0 ? 0 : sum / report.finiteValues;
            if (report.finiteValues == 0) { report.min = 0; report.max = 0; }
            channels[channel] = report;
        }
        string sha256;
        using (var sha = SHA256.Create())
            sha256 = BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "").ToLowerInvariant();
        var path = Reports + "/" + name + ".linear.json";
        File.WriteAllText(path, JsonUtility.ToJson(new LinearReport {
            name = name,
            width = pixels.width,
            height = pixels.height,
            rawSha256 = sha256,
            exrPath = exrPath,
            channels = channels
        }, true));
    }
}

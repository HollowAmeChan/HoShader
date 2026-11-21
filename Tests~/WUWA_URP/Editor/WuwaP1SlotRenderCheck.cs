using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Isolates one material slot at a time so P1 does not compare a single native
// MRT snapshot against a seven-material composite Unity image.
public static class WuwaP1SlotRenderCheck
{
    const string Reports = "D:/WUWA_unpack/work/viewer-validation";
    static readonly string[] Slots = { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };
    static readonly (int mode, string name)[] Modes = { (1, "material"), (2, "subsurface"), (3, "shadow"), (4, "normal"), (6, "ramp") };

    [Serializable] class SlotReport { public string slot; public string[] images; public string nativeO1, nativeO2, nativeO3, nativeO6; }
    [Serializable] class Report { public bool passed; public string status, scope, background; public SlotReport[] slots; }

    [MenuItem("HoShader/WUWA/Render P1 Isolated Materials")]
    public static void Run()
    {
        try
        {
            Directory.CreateDirectory(Reports);
            var scene = EditorSceneManager.OpenScene(WuwaViewerSetup.ViewerScene);
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            if (!viewer || !viewer.skinnedRenderer || !viewer.previewCamera) throw new InvalidOperationException("Viewer is incomplete.");
            var renderer = viewer.skinnedRenderer; var camera = viewer.previewCamera;
            var oldMesh = renderer.sharedMesh; var oldMaterials = renderer.sharedMaterials;
            var oldShadowCasting = renderer.shadowCastingMode;
            var oldReceiveShadows = renderer.receiveShadows;
            var oldRotation = renderer.transform.localRotation; var oldPosition = renderer.transform.localPosition;
            var oldScale = renderer.transform.localScale;
            var oldBones = renderer.bones; var oldRootBone = renderer.rootBone;
            var oldBounds = renderer.localBounds; var oldUpdateWhenOffscreen = renderer.updateWhenOffscreen;
            var oldRect = camera.rect; var oldFov = camera.fieldOfView; var oldAspect = camera.aspect;
            Material[] clones = null;
            try
            {
                WuwaNativeMaterialImport.ConfigureViewer(viewer);
                WuwaCapturedPoseBinding.ApplyStatic(renderer, WuwaCapturedPoseImport.Import(false));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                WuwaCapturedPoseImport.ApplyCamera(camera, false);
                camera.rect = new Rect(0, 0, 1, 1); camera.pixelRect = new Rect(0, 0, 1920, 1080);
                clones = renderer.sharedMaterials.Select(source => new Material(source) { name = source.name + " (P1 clone)" }).ToArray();
                renderer.sharedMaterials = clones;
                var binder = renderer.GetComponent<WuwaNativeCaptureBinder>();
                if (!binder) throw new InvalidOperationException("Native capture binder is missing.");
                binder.targetRenderer = renderer; binder.ApplyNow();
                foreach (var material in clones) material.SetFloat("_RecoveredDebug", 7);
                var background = WuwaNativeRenderCheck.Render(camera, "p1-fullbody-background");
                var reports = new List<SlotReport>();
                for (int slot = 0; slot < Slots.Length; slot++)
                {
                    var paths = new List<string>();
                    foreach (var mode in Modes)
                    {
                        for (int i = 0; i < clones.Length; i++) clones[i].SetFloat("_RecoveredDebug", i == slot ? mode.mode : 7);
                        paths.Add(WuwaNativeRenderCheck.Render(camera, "p1-fullbody-" + Slots[slot] + "-" + mode.name));
                    }
                    reports.Add(new SlotReport {
                        slot = Slots[slot], images = paths.ToArray(),
                        nativeO1 = NativePath(slot, "o1"), nativeO2 = NativePath(slot, "o2"),
                        nativeO3 = NativePath(slot, "o3"), nativeO6 = NativePath(slot, "o6")
                    });
                }
                File.WriteAllText(Reports + "/p1-isolated-materials.json", JsonUtility.ToJson(new Report {
                    passed = true, status = "approximate-only", scope = "fullbody locked capture camera; isolated Unity slot outputs vs lossy native MRT snapshots", background = background, slots = reports.ToArray()
                }, true));
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            finally
            {
                if (clones != null) foreach (var material in clones) if (material) UnityEngine.Object.DestroyImmediate(material);
                renderer.sharedMesh = oldMesh; renderer.sharedMaterials = oldMaterials;
                renderer.shadowCastingMode = oldShadowCasting; renderer.receiveShadows = oldReceiveShadows;
                renderer.transform.localRotation = oldRotation; renderer.transform.localPosition = oldPosition;
                renderer.transform.localScale = oldScale;
                renderer.bones = oldBones; renderer.rootBone = oldRootBone;
                renderer.localBounds = oldBounds; renderer.updateWhenOffscreen = oldUpdateWhenOffscreen;
                camera.rect = oldRect; camera.fieldOfView = oldFov; camera.aspect = oldAspect;
            }
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Reports); File.WriteAllText(Reports + "/p1-isolated-failure.txt", error.ToString()); Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    static string NativePath(int slot, string output)
    {
        var draw = new[] { 134, 133, 129, 136, 137, 128, 127 }[slot];
        var folder = "D:/WUWA_unpack/captures/unknown/20261120-character-preview/raw/FrameAnalysis-2026-11-20-132248-锁暝1";
        var file = Directory.GetFiles(folder, draw.ToString("000000") + "-" + output + "=*.jpg").FirstOrDefault();
        return file ?? "";
    }
}

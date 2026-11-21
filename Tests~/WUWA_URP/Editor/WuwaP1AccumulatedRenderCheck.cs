using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.WUWA.Viewer;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Replays the native material draw order so ForwardRecovered outputs share the
// accumulated GBuffer domain used by the WWMI o1/o2/o3/o6 snapshots.
public static class WuwaP1AccumulatedRenderCheck
{
    const string Reports = "D:/WUWA_unpack/work/viewer-validation";
    static readonly string[] Slots = { "Bangs", "Hair", "Face", "Up", "Down", "Cloth", "Eye" };
    // Native draw order: Eye 127, Cloth 128, Face 129, Hair 133, Bangs 134, Up 136, Down 137.
    static readonly int[] NativeOrder = { 6, 5, 2, 1, 0, 3, 4 };
    static readonly (int mode, string name)[] Modes = { (1, "material"), (2, "subsurface"), (3, "shadow"), (4, "normal"), (6, "ramp") };

    [Serializable] class SlotReport
    {
        public string slot;
        public int draw, nativeOrder;
        public string[] images;
    }
    [Serializable] class Report
    {
        public bool passed;
        public string status, scope, background;
        public SlotReport[] slots;
    }

    [MenuItem("HoShader/WUWA/Render P1 Accumulated Materials")]
    public static void Run()
    {
        RunVariant(false);
    }

    [MenuItem("HoShader/WUWA/Render P1 Accumulated Closeup Materials")]
    public static void RunCloseup()
    {
        RunVariant(true);
    }

    static void RunVariant(bool closeup)
    {
        var variant = closeup ? "closeup" : "fullbody";
        var failure = Reports + "/p1-" + variant + "-accumulated-failure.txt";
        try
        {
            Directory.CreateDirectory(Reports);
            EditorSceneManager.OpenScene(WuwaViewerSetup.ViewerScene);
            var viewer = UnityEngine.Object.FindFirstObjectByType<WuwaViewerController>();
            if (!viewer || !viewer.skinnedRenderer || !viewer.previewCamera)
                throw new InvalidOperationException("Viewer is incomplete.");
            var renderer = viewer.skinnedRenderer;
            var camera = viewer.previewCamera;
            var oldMesh = renderer.sharedMesh;
            var oldMaterials = renderer.sharedMaterials;
            var oldShadowCasting = renderer.shadowCastingMode;
            var oldReceiveShadows = renderer.receiveShadows;
            var oldRotation = renderer.transform.localRotation;
            var oldPosition = renderer.transform.localPosition;
            var oldScale = renderer.transform.localScale;
            var oldBones = renderer.bones;
            var oldRootBone = renderer.rootBone;
            var oldBounds = renderer.localBounds;
            var oldUpdateWhenOffscreen = renderer.updateWhenOffscreen;
            var oldRect = camera.rect;
            var oldFov = camera.fieldOfView;
            var oldAspect = camera.aspect;
            Material[] clones = null;
            try
            {
                WuwaNativeMaterialImport.ConfigureViewer(viewer);
                WuwaCapturedPoseBinding.ApplyStatic(renderer, WuwaCapturedPoseImport.Import(closeup));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                WuwaCapturedPoseImport.ApplyCamera(camera, closeup);
                camera.rect = new Rect(0, 0, 1, 1);
                camera.pixelRect = new Rect(0, 0, 1920, 1080);
                clones = renderer.sharedMaterials.Select(source => new Material(source) { name = source.name + " (P1 accumulated clone)" }).ToArray();
                renderer.sharedMaterials = clones;
                var binder = renderer.GetComponent<WuwaNativeCaptureBinder>();
                if (!binder) throw new InvalidOperationException("Native capture binder is missing.");
                binder.targetRenderer = renderer;
                binder.ApplyNow();

                foreach (var material in clones) material.SetFloat("_RecoveredDebug", 7);
                var background = WuwaNativeRenderCheck.Render(camera, "p1-" + variant + "-accumulated-background");
                var reports = new List<SlotReport>();
                for (var order = 0; order < NativeOrder.Length; order++)
                {
                    var slot = NativeOrder[order];
                    var prefix = new HashSet<int>(NativeOrder.Take(order + 1));
                    var paths = new List<string>();
                    foreach (var mode in Modes)
                    {
                        for (var i = 0; i < clones.Length; i++)
                            clones[i].SetFloat("_RecoveredDebug", prefix.Contains(i) ? mode.mode : 7);
                        paths.Add(WuwaNativeRenderCheck.Render(camera,
                            "p1-" + variant + "-" + Slots[slot] + "-" + mode.name + "-accumulated"));
                    }
                    reports.Add(new SlotReport {
                        slot = Slots[slot], draw = new[] { 134, 133, 129, 136, 137, 128, 127 }[slot],
                        nativeOrder = order, images = paths.ToArray()
                    });
                }
                File.WriteAllText(Reports + "/p1-" + variant + "-accumulated-materials.json", JsonUtility.ToJson(new Report {
                    passed = true,
                    status = "approximate-only",
                    scope = "native " + variant + " draw-order accumulation; Unity ForwardRecovered debug intermediates",
                    background = background,
                    slots = reports.ToArray()
                }, true));
                if (Application.isBatchMode) EditorApplication.Exit(0);
            }
            finally
            {
                if (clones != null)
                    foreach (var material in clones) if (material) UnityEngine.Object.DestroyImmediate(material);
                renderer.sharedMesh = oldMesh;
                renderer.sharedMaterials = oldMaterials;
                renderer.shadowCastingMode = oldShadowCasting;
                renderer.receiveShadows = oldReceiveShadows;
                renderer.transform.localRotation = oldRotation;
                renderer.transform.localPosition = oldPosition;
                renderer.transform.localScale = oldScale;
                renderer.bones = oldBones;
                renderer.rootBone = oldRootBone;
                renderer.localBounds = oldBounds;
                renderer.updateWhenOffscreen = oldUpdateWhenOffscreen;
                camera.rect = oldRect;
                camera.fieldOfView = oldFov;
                camera.aspect = oldAspect;
            }
        }
        catch (Exception error)
        {
            Directory.CreateDirectory(Reports);
            File.WriteAllText(failure, error.ToString());
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}

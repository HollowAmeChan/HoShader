using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZZZPreview
{
    [DisallowMultipleComponent]
    public sealed class XiaoZhaoPlayerAudit : MonoBehaviour
    {
        [Serializable] private sealed class FrameAudit
        {
            public string phase, meshSignature, boneSignature;
            public float time, normalizedTime;
            public int vertices, enabledRenderers;
            public bool finite;
        }
        [Serializable] private sealed class Report
        {
            public string status, unityVersion, graphicsApi, selectedClip, colorSpace, error, mode;
            public bool controllerAssigned, avatarValid, mainCameraPresent, shaderSupported, noRendererFeatures, meshMotionObserved, boneMotionObserved;
            public bool screenshotValid;
            public int rendererFeatureCount, rendererCount, materialSlots, meshVertices, uniqueBones;
            public int screenshotWidth, screenshotHeight, screenshotNonBackgroundPixels, screenshotUniqueColors;
            public float selectedClipLengthSeconds;
            public List<FrameAudit> frames = new List<FrameAudit>();
        }

        private bool AuditRequested => Environment.GetCommandLineArgs().Contains("-zzzValidate");
        private IEnumerator Start()
        {
            if (!AuditRequested) yield break;
            var reportRoot = "D:/ZZZ_unpack/work/render-validation";
            var args = Environment.GetCommandLineArgs();
            var custom = Array.IndexOf(args, "-zzzReport");
            if (custom >= 0 && custom + 1 < args.Length) reportRoot = args[custom + 1];
            Directory.CreateDirectory(reportRoot);
            var report = new Report { status = "running", mode = Application.isEditor ? "EditorPlayMode" : "StandalonePlayer",
                unityVersion = Application.unityVersion, graphicsApi = SystemInfo.graphicsDeviceType.ToString(), colorSpace = QualitySettings.activeColorSpace.ToString() };
            yield return null;
            yield return null;
            try
            {
                var animator = GetComponentInChildren<Animator>(true);
                var renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
                report.controllerAssigned = animator && animator.runtimeAnimatorController;
                report.avatarValid = animator && animator.avatar && animator.avatar.isValid;
                report.mainCameraPresent = Camera.main != null;
                report.shaderSupported = renderers.SelectMany(r => r.sharedMaterials).All(m => m && m.shader && m.shader.isSupported);
                var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                report.rendererFeatureCount = -1;
                if (urp)
                {
                    report.rendererFeatureCount = 0;
                    var rendererList = urp.rendererDataList;
                    for (var index = 0; index < rendererList.Length; index++)
                        report.rendererFeatureCount += rendererList[index] ? rendererList[index].rendererFeatures.Count : 0;
                }
                report.noRendererFeatures = report.rendererFeatureCount == 0;
                report.rendererCount = renderers.Length;
                report.materialSlots = renderers.Sum(r => r.sharedMaterials.Length);
                report.meshVertices = renderers.Sum(r => r.sharedMesh ? r.sharedMesh.vertexCount : 0);
                report.uniqueBones = renderers.SelectMany(r => r.bones ?? new Transform[0]).Where(b => b).Distinct().Count();
                if (!report.controllerAssigned || !report.avatarValid || renderers.Length == 0) throw new InvalidDataException("Saved scene Animator/Avatar/renderers missing.");
                var clip = animator.runtimeAnimatorController.animationClips.FirstOrDefault(c => c);
                if (!clip) throw new InvalidDataException("Saved scene controller has no animation clip.");
                report.selectedClip = clip.name;
                report.selectedClipLengthSeconds = clip.length;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.applyRootMotion = false;
                animator.Rebind();
                var samplePoints = new[] { 0f, 0.25f, 0.5f, 0.75f };
                var phases = new[] { "start", "quarter", "half", "three-quarter" };
                for (var index = 0; index < samplePoints.Length; index++)
                {
                    var normalizedTime = samplePoints[index];
                    animator.Play(0, 0, normalizedTime);
                    animator.Update(0f);
                    report.frames.Add(Sample(animator, renderers, phases[index], clip.length * normalizedTime));
                }
                report.meshMotionObserved = report.frames.Select(f => f.meshSignature).Distinct().Count() > 1;
                report.boneMotionObserved = report.frames.Select(f => f.boneSignature).Distinct().Count() > 1;
                var passed = report.controllerAssigned && report.avatarValid && report.mainCameraPresent && report.shaderSupported && report.noRendererFeatures
                    && report.selectedClipLengthSeconds > 0f && report.meshMotionObserved && report.boneMotionObserved
                    && report.frames.All(f => f.finite && f.vertices > 0)
                    && report.frames.Select(f => f.normalizedTime).Distinct().Count() > 1;
                report.status = passed ? "passed-runtime-animation-validation" : "failed";
            }
            catch (Exception error)
            {
                report.status = "failed";
                report.error = error.ToString();
                Debug.LogException(error);
            }
            yield return new WaitForEndOfFrame();
            try
            {
                var screenshot = ScreenCapture.CaptureScreenshotAsTexture();
                if (!screenshot) throw new InvalidDataException("Player returned no rendered screenshot texture.");
                var pixels = screenshot.GetPixels32();
                report.screenshotWidth = screenshot.width;
                report.screenshotHeight = screenshot.height;
                if (pixels.Length > 0)
                {
                    var background = pixels[0];
                    var unique = new HashSet<Color32>();
                    for (var index = 0; index < pixels.Length; index++)
                    {
                        var pixel = pixels[index];
                        if (Math.Abs(pixel.r - background.r) + Math.Abs(pixel.g - background.g) + Math.Abs(pixel.b - background.b) > 7)
                        {
                            report.screenshotNonBackgroundPixels++;
                            unique.Add(pixel);
                        }
                    }
                    report.screenshotUniqueColors = unique.Count;
                }
                report.screenshotValid = report.screenshotWidth > 0 && report.screenshotHeight > 0
                    && report.screenshotNonBackgroundPixels > 500 && report.screenshotUniqueColors > 16;
                File.WriteAllBytes(Path.Combine(reportRoot, "xiao-zhao-player.png"), screenshot.EncodeToPNG());
                Destroy(screenshot);
            }
            catch (Exception error)
            {
                report.screenshotValid = false;
                report.status = "failed-player-render-capture";
                report.error = string.IsNullOrEmpty(report.error) ? error.ToString() : report.error + "\n" + error;
                Debug.LogException(error);
            }
            if (!report.screenshotValid)
            {
                report.status = "failed-player-render-capture";
                if (string.IsNullOrEmpty(report.error))
                    report.error = "Rendered Player screenshot did not contain enough non-background, distinct pixels.";
            }
            File.WriteAllText(Path.Combine(reportRoot, "unity-player-report.json"), JsonUtility.ToJson(report, true), new UTF8Encoding(false));
            yield return null;
            yield return null;
            Debug.Log("ZZZ_RUNTIME_AUDIT " + report.status);
            if (!Application.isEditor) Application.Quit(report.status == "passed-runtime-animation-validation" ? 0 : 2);
        }

        private static FrameAudit Sample(Animator animator, SkinnedMeshRenderer[] renderers, string phase, float time)
        {
            var frame = new FrameAudit { phase = phase, time = time, normalizedTime = animator.GetCurrentAnimatorStateInfo(0).normalizedTime, finite = true };
            var meshText = new StringBuilder();
            foreach (var renderer in renderers)
            {
                var baked = new Mesh();
                renderer.BakeMesh(baked);
                var vertices = baked.vertices;
                frame.vertices += vertices.Length;
                if (renderer.enabled) frame.enabledRenderers++;
                meshText.Append(renderer.name).Append('|');
                for (var index = 0; index < vertices.Length; index += Math.Max(1, vertices.Length / 256))
                {
                    var vertex = vertices[index];
                    frame.finite &= Finite(vertex);
                    meshText.Append(vertex.x.ToString("R")).Append(',').Append(vertex.y.ToString("R")).Append(',').Append(vertex.z.ToString("R")).Append(';');
                }
                Destroy(baked);
            }
            var boneText = new StringBuilder();
            foreach (var bone in renderers.SelectMany(r => r.bones ?? new Transform[0]).Where(b => b).Distinct())
            {
                frame.finite &= Finite(bone.localPosition) && Finite(bone.localScale);
                boneText.Append(bone.name).Append('|').Append(bone.localPosition.ToString("R")).Append('|').Append(bone.localRotation.ToString("R")).Append('|').Append(bone.localScale.ToString("R"));
            }
            frame.meshSignature = Hash(meshText.ToString());
            frame.boneSignature = Hash(boneText.ToString());
            return frame;
        }

        private static bool Finite(Vector3 value) => !float.IsNaN(value.x) && !float.IsInfinity(value.x)
            && !float.IsNaN(value.y) && !float.IsInfinity(value.y) && !float.IsNaN(value.z) && !float.IsInfinity(value.z);
        private static string Hash(string value)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "").ToLowerInvariant();
        }
    }
}

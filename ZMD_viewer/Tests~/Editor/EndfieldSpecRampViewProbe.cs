using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Root-owned resident probe. No imports, saves, new material/scene or Editor exit.</summary>
    public static class EndfieldSpecRampViewProbe
    {
        const string Output = "TestResults/RossiSpecRamp";
        const string MaterialPath = "Assets/EndfieldLocal/Wulfa/Materials/M_actor_wulfa_cloth_03.mat";
        const int Size = 768;
        const float BoundaryU = .685546875f;
        sealed class View
        {
            public int index, maskPixels, aboveWhiteBoundaryPixels;
            public float minNoVSquared, medianNoVSquared, maxNoVSquared;
            public Vector3 avgMappedNormal, currentCameraDirection;
        }
        sealed class Report
        {
            public string schema = "endfield-spec-ramp-view-probe-v1", error;
            public string scope = "Existing Rossi material/renderer and original RS, 14 ARGBFloat renders. Black/white actual-F0 difference selects target pixels; mapped-normal debug2 plus negative perspective viewport ray supplies CPU NoV-squared statistics. These statistics are a camera/normal diagnostic, not an original-instruction oracle or captured-frame claim. F0 and visible beauty differences are reported separately; no scene/material assets saved.";
            public bool passed; public int renders, alignedF0Pixels, alignedBeautyPixels;
            public float alignedF0MaxRGB, alignedBeautyMaxRGB;
            public Vector3 alignedCameraDirection;
            public List<View> views = new List<View>();
            public List<string> beforeProperties = new List<string>();
        }
        public static void Run()
        {
            var report = new Report(); EndfieldViewerController viewer = null; Camera camera = null;
            Material material = null; SkinnedMeshRenderer renderer = null; int slot = -1, oldIndex = -1;
            MaterialPropertyBlock oldRendererPB = null, oldSlotPB = null, workingPB = null;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldUI = false, oldPaused = true, materialCaptured = false, cameraCaptured = false, blocksCaptured = false;
            float oldTime = 0, oldSpeed = 1, oldFov = 0, oldAspect = 0;
            Vector3 oldPosition = default; Quaternion oldRotation = default;
            var oldFloats = new Dictionary<string, float>(); Texture oldRamp = null; Texture2D black = null, white = null;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Require the sole original D3D11 Viewer.");
                Directory.CreateDirectory(Output); ShaderUtil.allowAsyncCompilation = false;
                material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                Need(material != null && material.shader.name == "HoShader/Endfield/URP/Character", "Original Rossi material missing.");
                foreach (string name in new[] { "_SpecRampIridescentMode", "_ClothRsStrength", "_SpecRampStrength", "_UseSpecRamp", "_DebugMode" }) oldFloats[name] = material.GetFloat(name);
                oldRamp = material.GetTexture("_SpecRampMap"); materialCaptured = true; Need(oldRamp != null, "Original source RS missing.");
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include); Need(viewer != null, "Viewer missing.");
                oldIndex = viewer.selectedCharacter; oldUI = viewer.document != null && viewer.document.enabled;
                if (viewer.Controls != null) { oldPaused = viewer.Controls.paused; oldTime = viewer.NormalizedTime; oldSpeed = viewer.Controls.playbackSpeed; }
                if (viewer.document != null) viewer.document.enabled = false;
                int index = Array.FindIndex(viewer.characters, x => x?.definition?.characterId?.EndsWith("_wulfa", StringComparison.Ordinal) == true);
                Need(index >= 0 && viewer.SelectCharacter(index), "Registered Rossi unavailable."); viewer.SetPaused(true); viewer.ResetCamera();
                var entry = viewer.Character; camera = entry.controls.previewCamera; Need(camera != null && !camera.orthographic, "Perspective Rossi camera missing.");
                oldPosition = camera.transform.position; oldRotation = camera.transform.rotation; oldFov = camera.fieldOfView; oldAspect = camera.aspect; cameraCaptured = true;
                renderer = entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x => x.sharedMaterials.Contains(material));
                Need(renderer.enabled && renderer.gameObject.activeInHierarchy, "Original source renderer disabled."); slot = Array.IndexOf(renderer.sharedMaterials, material);
                oldRendererPB = new MaterialPropertyBlock(); oldSlotPB = new MaterialPropertyBlock(); workingPB = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(oldRendererPB); renderer.GetPropertyBlock(oldSlotPB, slot);
                if (oldSlotPB.isEmpty) renderer.GetPropertyBlock(workingPB); else renderer.GetPropertyBlock(workingPB, slot); blocksCaptured = true;
                foreach (string name in oldFloats.Keys) { int id = Shader.PropertyToID(name); report.beforeProperties.Add(name + ": material=" + oldFloats[name] + " renderer=" + oldRendererPB.HasFloat(id) + "/" + oldRendererPB.GetFloat(id) + " slot=" + oldSlotPB.HasFloat(id) + "/" + oldSlotPB.GetFloat(id)); }
                black = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true); black.SetPixel(0, 0, Color.black); black.Apply();
                white = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true); white.SetPixel(0, 0, Color.white); white.Apply();
                var baked = new Mesh(); Vector3 center; float distance;
                try { renderer.BakeMesh(baked); baked.RecalculateBounds(); center = renderer.transform.TransformPoint(baked.bounds.center); distance = Mathf.Max(.35f, renderer.transform.TransformVector(baked.bounds.extents).magnitude * 3.5f); }
                finally { Object.DestroyImmediate(baked); }
                Vector3 front = Vector3.ProjectOnPlane(oldPosition - entry.root.transform.position, Vector3.up).normalized;
                Need(front.sqrMagnitude > .5f, "Invalid original front direction."); camera.fieldOfView = 30; camera.aspect = 1;
                for (int view = 0; view < 2; view++)
                {
                    Vector3 direction = Quaternion.AngleAxis(view == 0 ? 0 : 35, Vector3.up) * front; Pose(direction);
                    Configure(1, 33, black); var a = Render(null); Configure(1, 33, white); var b = Render(null);
                    Configure(1, 2, oldRamp); var normals = Render("probe-normal-view" + view + ".png");
                    var statistics = new View { index = view, currentCameraDirection = direction, minNoVSquared = float.PositiveInfinity };
                    var values = new List<float>(); Vector3 sum = Vector3.zero;
                    for (int pixel = 0; pixel < a.Length; pixel++)
                    {
                        if (RGBError(a[pixel], b[pixel]) <= 1e-5f) continue;
                        Vector3 normal = new Vector3(normals[pixel].r * 2 - 1, normals[pixel].g * 2 - 1, normals[pixel].b * 2 - 1);
                        var ray = camera.ViewportPointToRay(new Vector3(((pixel % Size) + .5f) / Size, ((pixel / Size) + .5f) / Size, 0));
                        float nv = Mathf.Clamp01(Vector3.Dot(normal, -ray.direction)), squared = nv * nv;
                        values.Add(squared); sum += normal; if (squared > BoundaryU) statistics.aboveWhiteBoundaryPixels++;
                    }
                    Need(values.Count > 0, "Black/white F0 produced no target mask."); values.Sort(); statistics.maskPixels = values.Count;
                    statistics.minNoVSquared = values[0]; statistics.maxNoVSquared = values[values.Count - 1]; statistics.medianNoVSquared = values[values.Count / 2];
                    statistics.avgMappedNormal = sum / values.Count; report.views.Add(statistics);
                }
                Pose(front);Configure(0,34,oldRamp);var uniform0=Render("probe-uniform-mode0.png");Configure(1,34,oldRamp);var uniform1=Render("probe-uniform-mode1.png");
                Configure(0,35,oldRamp);var uv0=Render("probe-uv-mode0.png");Configure(1,35,oldRamp);var uv1=Render("probe-uv-mode1.png");
                var transport=new {uniformChangedPixels=uniform0.Zip(uniform1,RGBError).Count(x=>x>1e-5f),queryUVChangedPixels=uv0.Zip(uv1,RGBError).Count(x=>x>1e-5f)};
                File.WriteAllText(Output+"/scalar-transport-probe.json",JsonConvert.SerializeObject(transport,Formatting.Indented));
                Vector3 aligned = report.views[0].avgMappedNormal.normalized; Need(aligned.sqrMagnitude > .5f, "Mapped-normal mean cannot define an aligned view.");
                report.alignedCameraDirection = aligned; Pose(aligned);
                Configure(0, 33, oldRamp); var f0a = Render("probe-aligned-mode0-f0.png"); Configure(1, 33, oldRamp); var f0b = Render("probe-aligned-mode1-f0.png");
                Configure(0, 0, oldRamp); var beautyA = Render("probe-aligned-mode0-beauty.png"); Configure(1, 0, oldRamp); var beautyB = Render("probe-aligned-mode1-beauty.png");
                for (int pixel = 0; pixel < f0a.Length; pixel++)
                {
                    float f = RGBError(f0a[pixel], f0b[pixel]), b = RGBError(beautyA[pixel], beautyB[pixel]);
                    if (f > 1e-5f) report.alignedF0Pixels++; if (b > 1e-5f) report.alignedBeautyPixels++;
                    report.alignedF0MaxRGB = Mathf.Max(report.alignedF0MaxRGB, f); report.alignedBeautyMaxRGB = Mathf.Max(report.alignedBeautyMaxRGB, b);
                }
                Need(report.renders == 14, "Expected six normal, four scalar/UV and four aligned-view renders.");
                Need(report.alignedF0Pixels > 0 || report.alignedBeautyPixels > 0, "Aligned mapped-normal view still has no source-mode contribution; retain the failed measurements."); report.passed = true;

                void Pose(Vector3 direction) { camera.transform.SetPositionAndRotation(center + direction * distance, Quaternion.LookRotation(-direction, Mathf.Abs(Vector3.Dot(direction, Vector3.up)) > .98f ? Vector3.forward : Vector3.up)); }
                void Configure(float mode, float debug, Texture ramp)
                {
                    foreach (var pair in new Dictionary<string, float> { ["_SpecRampIridescentMode"] = mode, ["_ClothRsStrength"] = 1, ["_SpecRampStrength"] = 1, ["_UseSpecRamp"] = 1, ["_DebugMode"] = debug }) { material.SetFloat(pair.Key, pair.Value); workingPB.SetFloat(pair.Key, pair.Value); }
                    material.SetTexture("_SpecRampMap", ramp); workingPB.SetTexture("_SpecRampMap", ramp); renderer.SetPropertyBlock(workingPB, slot);
                }
                Color[] Render(string png)
                {
                    var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
                    var image = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true); var previousTarget = camera.targetTexture; var active = RenderTexture.active;
                    try
                    {
                        Need(target.Create(), "ARGBFloat target allocation failed."); camera.targetTexture = target; camera.Render(); report.renders++;
                        foreach (var message in ShaderUtil.GetShaderMessages(material.shader)) Need(message.severity.ToString() != "Error", message.message);
                        RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); image.Apply(); Color[] pixels = image.GetPixels();
                        Need(pixels.All(x => float.IsFinite(x.r) && float.IsFinite(x.g) && float.IsFinite(x.b) && float.IsFinite(x.a)), "Nonfinite HDR readback.");
                        if (png != null)
                        {
                            var picture = new Texture2D(Size, Size, TextureFormat.RGB24, false, false);
                            try { picture.SetPixels(pixels.Select(x => new Color(Mathf.LinearToGammaSpace(x.r), Mathf.LinearToGammaSpace(x.g), Mathf.LinearToGammaSpace(x.b), 1)).ToArray()); picture.Apply(); File.WriteAllBytes(Output + "/" + png, picture.EncodeToPNG()); }
                            finally { Object.DestroyImmediate(picture); }
                        }
                        return pixels;
                    }
                    finally { camera.targetTexture = previousTarget; RenderTexture.active = active; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); }
                }
            }
            catch (Exception error) { report.error = error.ToString(); throw; }
            finally
            {
                if (materialCaptured) { foreach (var pair in oldFloats) material.SetFloat(pair.Key, pair.Value); material.SetTexture("_SpecRampMap", oldRamp); }
                if (blocksCaptured) { renderer.SetPropertyBlock(oldRendererPB.isEmpty ? null : oldRendererPB); if (slot >= 0) renderer.SetPropertyBlock(oldSlotPB.isEmpty ? null : oldSlotPB, slot); }
                if (black != null) Object.DestroyImmediate(black); if (white != null) Object.DestroyImmediate(white);
                if (cameraCaptured) { camera.transform.SetPositionAndRotation(oldPosition, oldRotation); camera.fieldOfView = oldFov; camera.aspect = oldAspect; }
                if (viewer != null) { if (oldIndex >= 0 && viewer.selectedCharacter != oldIndex) viewer.SelectCharacter(oldIndex); viewer.SetSpeed(oldSpeed); viewer.Seek(oldTime); viewer.SetPaused(oldPaused); if (viewer.document != null) viewer.document.enabled = oldUI; }
                ShaderUtil.allowAsyncCompilation = oldAsync; Directory.CreateDirectory(Output);
                File.WriteAllText(Output + "/view-probe.json", JsonConvert.SerializeObject(report, Formatting.Indented, new JsonSerializerSettings { ContractResolver = new FieldsOnlyResolver() }));
            }
        }
        static float RGBError(Color a, Color b) { return Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)); }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        sealed class FieldsOnlyResolver : DefaultContractResolver
        { protected override List<MemberInfo> GetSerializableMembers(Type type) { return type.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList(); } }
    }
}

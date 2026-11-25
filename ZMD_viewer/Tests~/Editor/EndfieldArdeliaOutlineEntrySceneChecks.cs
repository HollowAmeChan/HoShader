using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Loaded-camera validation only; the root runner owns execution.</summary>
    public static class EndfieldArdeliaOutlineEntrySceneChecks
    {
        const int W = 768, H = 768;
        const string Output = "TestResults/ArdeliaFurSource/OutlineEntry";
        const string EntryLabel = "source94-entry-depth-r32", Source58Label = "source-final-depth-r32";
        static readonly string[] OldLabels = { "native-normal-r10", "native-coverage-r8", "native-selected-depth-r32",
            "geometric-normal-r10", "geometric-depth-r32", "source-pregb-depth-r32", "source-hull-depth-r32", Source58Label };
        sealed class Observation
        {
            public string name, entryStatus, outlineStatus, entrySHA256;
            public int camera, frame, entryDraws, native94Draws;
            public bool entryPublished, rolePublished, previewAdapter;
            public Dictionary<string, string> sharedSHA256 = new Dictionary<string, string>();
        }
        sealed class Difference
        {
            public string name;
            public int colourPixels, entryDepthPixels = -1;
            public float maxRGB, maxAlpha, maxEntryDepth;
        }
        sealed class Report
        {
            public string schema = "endfield-ardelia-outline-entry-scene-v1", error;
            public string scope = "Sole loaded canonical Viewer; actual current-camera source88/89/90-93 private D32S8 continuation and Native94. Source58 sampling cutpoints and original five PreGB/geometry products are independently hashed. Fullbody preview-depth A/B plus six event omissions; closeup exact repeat and failed-input controls. Current Unity skinning, source-profile stage camera/map and noTAA raster remain adapters. No original same-frame framebuffer, source viewport/scissor, full-PS or full-stencil pixel parity claim. No save or scene JSON.";
            public bool passed, savedDeployment, configuredTransiently, sharedProductsUnchanged, privateEntryReadbackObserved;
            public int renders;
            public List<Observation> observations = new List<Observation>();
            public List<Difference> comparisons = new List<Difference>();
            public List<string> displayImages = new List<string>();
        }
        sealed class Capture
        {
            internal Color[] hdr;
            internal byte[] entryDepth, source58;
            internal Observation observation;
        }
        sealed class EntryState
        {
            readonly Transform subject;
            readonly EndfieldNativeRimDepth depth;
            readonly Mesh wall;
            readonly Matrix4x4 matrix;
            readonly EndfieldNativeOutlineEntry.ActorBinding[] actors;
            readonly string evidence;
            readonly bool enabled, preview;
            readonly int omit;
            internal EntryState(EndfieldNativeOutlineEntry value)
            {
                subject = value.subject; depth = value.sourceDepth; wall = value.wallMesh; matrix = value.wallObjectToSource;
                actors = value.actors == null ? null : value.actors.Select(x => x == null ? null : new EndfieldNativeOutlineEntry.ActorBinding {
                    sourceEvent = x.sourceEvent, renderer = x.renderer, material = x.material, materialSlot = x.materialSlot,
                    sourceVertexProgram = x.sourceVertexProgram, sourcePixelProgram = x.sourcePixelProgram, outlineMask = x.outlineMask }).ToArray();
                evidence = value.sourceEvidence; enabled = value.enabled;
                preview = value.previewRasterDepthForDiagnostics; omit = value.omitSourceEventForDiagnostics;
            }
            internal void Restore(EndfieldNativeOutlineEntry value)
            {
                value.subject = subject; value.sourceDepth = depth; value.wallMesh = wall; value.wallObjectToSource = matrix;
                value.actors = actors; value.sourceEvidence = evidence; value.previewRasterDepthForDiagnostics = preview;
                value.omitSourceEventForDiagnostics = omit; value.enabled = enabled;
            }
        }
        public static void RunLoaded() => Run(false);
        public static void RunSavedLoaded() => Run(true);
        static void Run(bool saved)
        {
            var report = new Report { savedDeployment = saved };
            EndfieldViewerController viewer = null;
            Camera camera = null;
            EndfieldNativePreGB normal = null;
            EndfieldNativeRimDepth rim = null;
            EndfieldNativeRoleReceiver role = null;
            EndfieldNativeOpaqueOutline outline = null;
            EndfieldNativeOutlineEntry native = null;
            EntryState oldEntry = null;
            bool created = false, oldUI = false, oldPaused = true, oldOutline = false, oldRole = false;
            bool oldAsync = ShaderUtil.allowAsyncCompilation;
            int oldIndex = -1;
            float oldTime = 0, oldSpeed = 1, oldFov = 0, oldAspect = 0;
            Vector3 oldPosition = default;
            Quaternion oldRotation = default;
            try
            {
                Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Require the sole original D3D11 Viewer.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path == "Assets/EndfieldPreview/EndministratorPreview.unity", "Load canonical Viewer first.");
                Directory.CreateDirectory(Output); ShaderUtil.allowAsyncCompilation = false;
                viewer = Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Need(viewer != null, "Viewer missing.");
                oldIndex = viewer.selectedCharacter; oldUI = viewer.document != null && viewer.document.enabled;
                if (viewer.Controls != null) { oldPaused = viewer.Controls.paused; oldTime = viewer.NormalizedTime; oldSpeed = viewer.Controls.playbackSpeed; }
                if (viewer.document != null) viewer.document.enabled = false;
                int index = Array.FindIndex(viewer.characters, x => x?.definition?.characterId == EndfieldArdeliaNativePreGB.CharacterId);
                Need(index >= 0 && viewer.SelectCharacter(index), "Ardelia unavailable."); viewer.SetPaused(true);
                var entry = viewer.Character; camera = entry.controls.previewCamera;
                oldPosition = camera.transform.position; oldRotation = camera.transform.rotation; oldFov = camera.fieldOfView; oldAspect = camera.aspect;
                normal = camera.GetComponent<EndfieldNativePreGB>(); rim = camera.GetComponent<EndfieldNativeRimDepth>();
                role = camera.GetComponent<EndfieldNativeRoleReceiver>(); outline = camera.GetComponent<EndfieldNativeOpaqueOutline>();
                if (outline != null) oldOutline = outline.enabled; if (role != null) oldRole = role.enabled;
                Need(normal != null && normal.enabled && rim != null && rim.enabled && role != null && role.enabled && outline != null && outline.enabled, "Saved source PreGB/Rim/Role/94 components missing or disabled.");
                Need(role.inputsForDiagnostics == 0 && rim.forwardHairRimForDiagnostics == 0, "Require normal source74/Forward inputs before this isolated entry test.");
                native = camera.GetComponent<EndfieldNativeOutlineEntry>(); created = native == null;
                if (native != null) oldEntry = new EntryState(native);
                if (saved) Need(native != null && native.enabled, "Saved source88-93 entry component missing or disabled.");
                else { native = EndfieldArdeliaNativeOutlineEntry.Configure(entry); report.configuredTransiently = true; }
                Need(native != null && native.actors?.Length == 4 && native.sourceDepth == rim && native.subject == entry.root.transform,
                    "Complete typed entry contract missing.");
                Need(!native.previewRasterDepthForDiagnostics && native.omitSourceEventForDiagnostics == 0, "Saved/source baseline must have no diagnostic adapter or omission.");
                native.enabled = true; outline.enabled = true;
                var hair = entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x => x.name == "S_actor_ardelia_hair_01_lod0");
                Vector3 front = Vector3.ProjectOnPlane(camera.transform.position - entry.root.transform.position, Vector3.up).normalized;
                Need(front.sqrMagnitude > .5f, "Actual Viewer camera has no horizontal front direction.");
                Need(normal.bindings?.Length == 10 && normal.bindings.All(x => x?.renderer != null), "Source actor bounds unavailable.");
                var bounds = normal.bindings[0].renderer.bounds;
                foreach (var binding in normal.bindings) bounds.Encapsulate(binding.renderer.bounds);
                camera.fieldOfView = 30; camera.aspect = 1;
                float distance = Mathf.Max(2f, bounds.extents.y * 1.15f / Mathf.Tan(15 * Mathf.Deg2Rad) + bounds.extents.z);
                camera.transform.SetPositionAndRotation(bounds.center + front * distance, Quaternion.LookRotation(-front, Vector3.up));

                Render("warm", false, -1, -1, false);
                var body = Render("fullbody source88-93 +94", true, 6, 1);
                SaveDisplay("fullbody-source-entry", body);
                RecordDepth("fullbody source58 versus independent pre94 entry", body.source58, body.entryDepth, true);
                native.previewRasterDepthForDiagnostics = true;
                var preview = Render("fullbody explicit old preview-raster adapter", false, 0, 1);
                SaveDisplay("fullbody-previous-preview-adapter", preview);
                SameShared(body, preview); Compare("fullbody source entry versus explicit preview raster; sampled source58 unchanged", body, preview);
                native.previewRasterDepthForDiagnostics = false;
                for (int sourceEvent = 88; sourceEvent <= 93; sourceEvent++)
                {
                    native.omitSourceEventForDiagnostics = sourceEvent;
                    var omitted = Render("fullbody omit source" + sourceEvent, true, 5, 1);
                    SameShared(body, omitted);
                    RecordDepth("source" + sourceEvent + " depth contribution; zero permitted when occluded", omitted.entryDepth, body.entryDepth, true);
                    Compare("source" + sourceEvent + " omission HDR contribution", body, omitted);
                }
                native.omitSourceEventForDiagnostics = 0;
                var restoredBody = Render("fullbody restored all six draws", true, 6, 1);
                Exact("fullbody baseline restored", body, restoredBody, true);

                camera.fieldOfView = 30;
                camera.transform.SetPositionAndRotation(hair.bounds.center + front * 1.2f, Quaternion.LookRotation(-front, Vector3.up));
                var close = Render("closeup source88-93 +94", true, 6, 1);
                SaveDisplay("closeup-source-entry", close);
                RecordDepth("closeup source58 versus independent pre94 entry", close.source58, close.entryDepth, true);
                var repeat = Render("closeup exact repeat", true, 6, 1);
                Exact("closeup HDR/depth/shared repeat", close, repeat, true);
                // Exercise disable immediately after a healthy publication,
                // before any failed-input frame could reset its diagnostics.
                native.previewRasterDepthForDiagnostics = true;
                native.enabled = false;
                var disabled = Render("closeup healthy entry then disabled with preview diagnostic requested", false, 0, 0);
                native.previewRasterDepthForDiagnostics = false;
                native.enabled = true;
                role.enabled = false;
                var missingRole = Render("closeup missing source74 Role", false, 0, 0);
                Need(!role.LastPublished, "Missing source74 Role published fallback.");
                outline.enabled = false;
                var missingRoleOff = Render("closeup same missing Role with94 explicitly off", false, 0, 0);
                Exact("missing Role equals94off with identical missing inputs; colour and alpha", missingRole, missingRoleOff, false);
                SameShared(close, missingRole); SameShared(close, missingRoleOff);
                role.enabled = true;
                var off = Render("closeup healthy producers with94 explicitly off", true, 6, 0);
                SaveDisplay("closeup-native94-off", off);
                Exact("disabled healthy entry revokes publication without preview fallback", off, disabled, false);
                SameShared(close, off); Need(close.entryDepth.SequenceEqual(off.entryDepth), "94 mutated the independent published entry depth.");
                Compare("closeup actual Native94 colour/alpha contribution", off, close);
                outline.enabled = true;
                int slot = native.actors[0].materialSlot;
                try
                {
                    native.actors[0].materialSlot = -1;
                    int rejectedCallbacks = 0;
                    native.RequestReadback(value =>
                    {
                        Need(!string.IsNullOrEmpty(value.error) && value.bytes == null, "Rejected entry supplied depth or omitted its error.");
                        rejectedCallbacks++;
                    });
                    var wrongSlot = Render("closeup invalid source90 material slot", false, 0, 0);
                    Need(rejectedCallbacks == 1, "Rejected entry readback was retained for a later camera.");
                    Exact("invalid prefix slot rejects without preview fallback", off, wrongSlot, false);
                }
                finally { native.actors[0].materialSlot = slot; }
                var mask = native.actors[1].outlineMask;
                Need(mask != null, "Original source91 mask contract missing.");
                try
                {
                    native.actors[1].outlineMask = null;
                    var wrongMask = Render("closeup invalid source91 outline mask", false, 0, 0);
                    Exact("invalid prefix mask rejects without preview fallback", off, wrongMask, false);
                }
                finally { native.actors[1].outlineMask = mask; }
                var restoredClose = Render("closeup restored source chain", true, 6, 1);
                Exact("closeup all inputs restored", close, restoredClose, true);
                Need(report.renders == 19, "Unexpected render count; keep this bounded two-view test.");
                report.sharedProductsUnchanged = report.privateEntryReadbackObserved = report.passed = true;
                Debug.Log("ZMD_ARDELIA_OUTLINE_ENTRY_SCENE_PASS renders=" + report.renders + " sourceDraws=6 Native94=1");

                Capture Render(string name, bool readEntry, int expectedEntry, int expected94, bool shared = true)
                {
                    var capture = new Capture { observation = new Observation { name = name } };
                    var errors = new List<string>(); int frame = Time.frameCount, cameraId = camera.GetInstanceID(), entryCallbacks = 0;
                    if (shared)
                    {
                        normal.RequestReadback(value => Accept(value.label, value.error, value.data, value.camera, value.frame, value.width, value.height));
                        rim.RequestReadback(value => Accept(value.label, value.error, value.bytes, value.camera, value.frame, value.width, value.height));
                    }
                    if (readEntry) native.RequestReadback(value =>
                    {
                        if (++entryCallbacks != 1) errors.Add("Duplicate independent entry R32 callback.");
                        Validate(value.error, value.camera, value.frame, value.width, value.height);
                        if (value.bytes == null || value.label != EntryLabel || value.bytes.Length != W * H * 4) errors.Add("Incomplete independent entry R32 readback.");
                        else { capture.entryDepth = value.bytes; capture.observation.entrySHA256 = Hash(value.bytes); }
                    });
                    var target = new RenderTexture(W, H, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
                    var image = new Texture2D(W, H, TextureFormat.RGBAHalf, false, true);
                    var previousTarget = camera.targetTexture; var previousActive = RenderTexture.active;
                    try
                    {
                        Need(target.Create(), "HDR target allocation failed."); camera.targetTexture = target; camera.Render(); report.renders++;
                        AsyncGPUReadback.WaitAllRequests(); Need(errors.Count == 0, string.Join("\n", errors));
                        if (shared)
                        {
                            Need(capture.observation.sharedSHA256.Count == OldLabels.Length && OldLabels.All(capture.observation.sharedSHA256.ContainsKey), "Original PreGB5/source58-cutpoint3 readback incomplete.");
                            Need(normal.LastExecutedDrawCount == 10 && rim.LastExecutedHullDrawCount == 3 && rim.LastExecutedStageDrawCount == 2,
                                "Independent source40-58 producers did not execute their complete sequence.");
                        }
                        if (readEntry) Need(entryCallbacks == 1 && capture.entryDepth != null, "Entry R32 callback did not complete: " + native.LastStatus);
                        capture.observation.camera = cameraId; capture.observation.frame = frame;
                        capture.observation.entryPublished = native.LastPublished; capture.observation.entryDraws = native.LastExecutedDrawCount;
                        capture.observation.native94Draws = outline.LastExecutedDrawCount; capture.observation.rolePublished = role.LastPublished;
                        capture.observation.entryStatus = native.LastStatus; capture.observation.outlineStatus = outline.LastStatus;
                        capture.observation.previewAdapter = native.previewRasterDepthForDiagnostics;
                        if (expectedEntry >= 0)
                        {
                            Need(native.LastExecutedDrawCount == expectedEntry && native.LastPublished == (expectedEntry > 0), "Entry publication/count mismatch: " + name + " / " + native.LastStatus);
                            if (expectedEntry > 0) Need(native.LastExecutedCameraInstanceId == cameraId && native.LastExecutedFrame == frame, "Entry belongs to another camera/frame.");
                        }
                        if (expected94 >= 0)
                        {
                            Need(outline.LastExecutedDrawCount == expected94, "Native94 count mismatch: " + name + " / " + outline.LastStatus);
                            if (expected94 > 0) Need(outline.LastExecutedCameraInstanceId == cameraId && outline.LastExecutedFrame == frame, "Native94 belongs to another camera/frame.");
                        }
                        var shaderErrors = ShaderUtil.GetShaderMessages(hair.sharedMaterials[0].shader).Where(x => x.severity.ToString() == "Error").ToArray();
                        Need(shaderErrors.Length == 0, string.Join("\n", shaderErrors.Select(x => x.message)));
                        RenderTexture.active = target; image.ReadPixels(new Rect(0, 0, W, H), 0, 0); image.Apply(); capture.hdr = image.GetPixels();
                        Need(capture.hdr.All(x => float.IsFinite(x.r) && float.IsFinite(x.g) && float.IsFinite(x.b) && float.IsFinite(x.a)), "Nonfinite scene HDR/alpha.");
                        report.observations.Add(capture.observation); return capture;
                    }
                    finally { camera.targetTexture = previousTarget; RenderTexture.active = previousActive; target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(image); }
                    void Validate(string error, int callbackCamera, int callbackFrame, int width, int height)
                    { if (!string.IsNullOrEmpty(error) || callbackCamera != cameraId || callbackFrame != frame || width != W || height != H) errors.Add(name + " readback identity/error: " + error); }
                    void Accept(string label, string error, byte[] bytes, int callbackCamera, int callbackFrame, int width, int height)
                    {
                        Validate(error, callbackCamera, callbackFrame, width, height);
                        if (bytes == null || !OldLabels.Contains(label) || capture.observation.sharedSHA256.ContainsKey(label)) { errors.Add("Invalid/duplicate shared readback " + label); return; }
                        capture.observation.sharedSHA256.Add(label, Hash(bytes)); if (label == Source58Label) capture.source58 = bytes;
                    }
                }
                Difference Compare(string name, Capture a, Capture b)
                {
                    var difference = new Difference { name = name };
                    for (int i = 0; i < W * H; i++)
                    {
                        float rgb = Mathf.Max(Mathf.Abs(a.hdr[i].r - b.hdr[i].r), Mathf.Abs(a.hdr[i].g - b.hdr[i].g), Mathf.Abs(a.hdr[i].b - b.hdr[i].b));
                        if (rgb > 1e-5f) difference.colourPixels++; difference.maxRGB = Mathf.Max(difference.maxRGB, rgb);
                        difference.maxAlpha = Mathf.Max(difference.maxAlpha, Mathf.Abs(a.hdr[i].a - b.hdr[i].a));
                    }
                    report.comparisons.Add(difference); return difference;
                }
                void SaveDisplay(string name, Capture capture)
                {
                    // Inspection image only: clamp HDR after linear-to-sRGB,
                    // retaining the original alpha. Numeric checks use raw HDR.
                    var image = new Texture2D(W, H, TextureFormat.RGBA32, false, true);
                    try
                    {
                        image.SetPixels(capture.hdr.Select(x => new Color(
                            Mathf.LinearToGammaSpace(Mathf.Max(0, x.r)),
                            Mathf.LinearToGammaSpace(Mathf.Max(0, x.g)),
                            Mathf.LinearToGammaSpace(Mathf.Max(0, x.b)), x.a)).ToArray());
                        image.Apply();
                        string path = Output + "/" + (saved ? "saved-" : "transient-") + name + ".png";
                        File.WriteAllBytes(path, image.EncodeToPNG()); report.displayImages.Add(path);
                    }
                    finally { Object.DestroyImmediate(image); }
                }
                void Exact(string name, Capture a, Capture b, bool entryDepth)
                {
                    SameShared(a, b); var difference = Compare(name, a, b);
                    Need(difference.maxRGB == 0 && difference.maxAlpha == 0, "Nonzero reject/repeat HDR or alpha: " + name);
                    if (entryDepth) Need(a.entryDepth != null && b.entryDepth != null && a.entryDepth.SequenceEqual(b.entryDepth), "Private entry did not repeat/restore: " + name);
                }
                void RecordDepth(string name, byte[] before, byte[] after, bool monotonic)
                {
                    Need(before != null && after != null && before.Length == W * H * 4 && after.Length == before.Length, "Invalid R32 observation: " + name);
                    var difference = new Difference { name = name, entryDepthPixels = 0 };
                    for (int i = 0; i < before.Length; i += 4)
                    {
                        float a = BitConverter.ToSingle(before, i), b = BitConverter.ToSingle(after, i);
                        Need(float.IsFinite(a) && float.IsFinite(b) && a >= 0 && a <= 1 && b >= 0 && b <= 1, "Invalid raw depth: " + name);
                        if (monotonic) Need(b + 1e-7f >= a, "Source continuation moved reversed-Z depth backwards: " + name);
                        if (BitConverter.ToUInt32(before, i) != BitConverter.ToUInt32(after, i)) difference.entryDepthPixels++;
                        difference.maxEntryDepth = Mathf.Max(difference.maxEntryDepth, Mathf.Abs(a - b));
                    }
                    report.comparisons.Add(difference);
                }
            }
            catch (Exception error) { report.error = error.ToString(); Debug.LogException(error); throw; }
            finally
            {
                if (camera != null)
                {
                    if (created) { var installed = native != null ? native : camera.GetComponent<EndfieldNativeOutlineEntry>(); if (installed != null) Object.DestroyImmediate(installed); }
                    else if (native != null && oldEntry != null) oldEntry.Restore(native);
                    camera.transform.SetPositionAndRotation(oldPosition, oldRotation); camera.fieldOfView = oldFov; camera.aspect = oldAspect;
                }
                if (outline != null) outline.enabled = oldOutline; if (role != null) role.enabled = oldRole;
                if (viewer != null) { if (oldIndex >= 0 && viewer.selectedCharacter != oldIndex) viewer.SelectCharacter(oldIndex); viewer.SetSpeed(oldSpeed); viewer.Seek(oldTime); viewer.SetPaused(oldPaused); if (viewer.document != null) viewer.document.enabled = oldUI; }
                ShaderUtil.allowAsyncCompilation = oldAsync; Directory.CreateDirectory(Output);
                File.WriteAllText(Output + (saved ? "/scene-saved-reopen-gpu.json" : "/scene-gpu.json"), JsonConvert.SerializeObject(report, Formatting.Indented,
                    new JsonSerializerSettings { ContractResolver = new FieldsOnlyResolver() }));
            }
        }
        static void SameShared(Capture a, Capture b)
        { foreach (string label in OldLabels) Need(a.observation.sharedSHA256.TryGetValue(label, out var left) && b.observation.sharedSHA256.TryGetValue(label, out var right) && left == right, "Private source94 entry changed shared product " + label); }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", "").ToLowerInvariant(); }
        sealed class FieldsOnlyResolver : DefaultContractResolver
        { protected override List<MemberInfo> GetSerializableMembers(Type type) => type.GetFields(BindingFlags.Public | BindingFlags.Instance).Cast<MemberInfo>().ToList(); }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}

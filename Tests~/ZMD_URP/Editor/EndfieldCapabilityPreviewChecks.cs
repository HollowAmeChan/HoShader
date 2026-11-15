using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>One formal scene, one pose and current-camera feature A/B evidence.
    /// This is an integration check, never a claim of original-game image parity.</summary>
    public static class EndfieldCapabilityPreviewChecks
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Root = "Assets/EndfieldPreview";
        [Serializable] public sealed class Status { public string type, name, values; public bool enabled; }
        [Serializable] public sealed class Frame
        {
            public string name, png;
            public int width, height, finitePixels, magentaPixels;
            public float meanLuminance;
            public List<Status> status = new List<Status>();
        }
        [Serializable] public sealed class FileProof { public string path, before, after; public bool unchanged; }
        [Serializable] public sealed class DebugProof
        {
            public string label, error, format, binary, png;
            public int cameraInstanceId, frame, width, height, expectedReadbacks, nonFinite;
            public float minimum, maximum, mean;
        }
        [Serializable] public sealed class Report
        {
            public string schema = "endfield-capability-preview-v1", startedUtc, completedUtc, output, unity, error, scope, resourceRetirement, graphicsApi;
            public string boundary = "Actual formal Character scene with current-camera feature A/B. Fixed real animation pose for the image pairs; natural Play/Player must be checked separately. No original-game visual-equivalence claim.";
            public bool completed, reopened, mainMaterialFilesUnchanged, readOnly, graphicsApiOverride;
            public string[] setupMethods, features;
            public List<Frame> frames = new List<Frame>();
            public List<FileProof> mainMaterials = new List<FileProof>();
            public List<string> runtimeErrors = new List<string>();
            public List<DebugProof> shadowResources = new List<DebugProof>();
        }
        static Report report;
        static Camera camera;
        static EndfieldPreviewControls controls;
        static EndfieldPunctualPublisher punctual;
        static UniversalRendererData rendererData;
        static VolumeProfile volume;
        static AnimationClip clip;
        static Transform subject;
        static Vector3 savedPosition;
        static Quaternion savedRotation;
        static float savedFov;
        static int phase, waitTicks;
        static bool finished, checkOddResolution;

        public static void Run()
        {
            try
            {
                Need(!Application.isPlaying, "Run in Edit Mode.");
                Need(Application.unityVersion == "6000.3.15f1", "Use the user-selected Unity version.");
                string[] args = Environment.GetCommandLineArgs();
                string output = Path.GetFullPath(Arg(args, "-endfieldCapabilityOutput"));
                Need(!Directory.Exists(output), "Use a new output directory.");
                Directory.CreateDirectory(output);
                report = new Report { output = output, startedUtc = DateTime.UtcNow.ToString("o"), unity = Application.unityVersion, scope = Arg(args, "-endfieldCapabilityScope", "all"),
                    setupMethods = Arg(args, "-endfieldCapabilitySetup", "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries),
                    readOnly = args.Contains("-endfieldCapabilityReadOnly"), graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                    graphicsApiOverride = args.Contains("-force-d3d11") || args.Contains("-force-d3d12") || args.Contains("-force-vulkan") };
                checkOddResolution = args.Contains("-endfieldCapabilityOddResolution");
                Need(report.setupMethods.Length > 0 || report.readOnly, "Supply explicit scoped setup methods, or inspect the already saved scene read-only.");
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                Bind();
                foreach (string path in Directory.GetFiles(Root + "/Materials", "*.mat")
                    .Where(p => Path.GetFileName(p).StartsWith("M_actor_endminf_", StringComparison.Ordinal)))
                    report.mainMaterials.Add(new FileProof { path = path, before = Hash(path) });
                Need(report.mainMaterials.Count >= 9, "Missing formal character materials.");
                File.Copy(ScenePath, Path.Combine(output, "before-capabilities.unity"));
                foreach (string path in new[] { AssetDatabase.GetAssetPath(rendererData), AssetDatabase.GetAssetPath(volume) }.Distinct())
                    File.Copy(path, Path.Combine(output, "before-" + Path.GetFileName(path)));
                Application.logMessageReceived += OnLog;
                controls.enabled = false; controls.showControls = false;
                savedPosition = camera.transform.position; savedRotation = camera.transform.rotation; savedFov = camera.fieldOfView;
                Sample();
                phase = 0; waitTicks = 0; finished = false;
                EditorApplication.update += Tick;
            }
            catch (Exception error) { Finish(error); }
        }

        static void Bind()
        {
            camera = Camera.main;
            controls = Object.FindFirstObjectByType<EndfieldPreviewControls>();
            Need(camera != null && controls != null && controls.animator != null, "Formal scene camera/actor missing.");
            subject = controls.animator.transform;
            punctual = Object.FindFirstObjectByType<EndfieldPunctualPublisher>();
            rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(Root + "/PreviewRenderer.asset");
            if (rendererData == null)
                rendererData = AssetDatabase.FindAssets("t:UniversalRendererData", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath)
                    .Select(AssetDatabase.LoadAssetAtPath<UniversalRendererData>).Single();
            volume = AssetDatabase.FindAssets("t:VolumeProfile", new[] { Root }).Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<VolumeProfile>).Single();
            clip = controls.clips.First(c => c != null && c.name.Contains("ui_overview_loop"));
        }

        static void Sample()
        {
            controls.animator.enabled = false;
            clip.SampleAnimation(subject.gameObject, clip.length * .45f);
        }

        static void Tick()
        {
            if (finished) return;
            try
            {
                if (++waitTicks < 4) { EditorApplication.QueuePlayerLoopUpdate(); return; }
                switch (phase)
                {
                    case 0:
                        Capture("00-baseline", 1280, 896);
                        foreach (string setup in report.setupMethods) InvokeSetup(setup);
                        if (!report.readOnly) UpdateFeatureMap();
                        if (report.scope == "all")
                            rendererData.rendererFeatures.OfType<EndfieldCharacterShadowRendererFeature>().Single()
                                .RequestDebugReadbacks(camera.GetInstanceID(), SaveDebugReadback);
                        break;
                    case 1: Capture("01-all-enabled", 1280, 896); break;
                    case 2: WithDisabled("EndfieldGroundContactOcclusion", "02-no-contact-ao"); break;
                    case 3: WithDisabled("EndfieldCameraNativeDepthOfField", "03-no-native-dof"); break;
                    case 4: if (report.scope == "all") WithDisabled("EndfieldCharacterOverlay", "04-no-overlay"); break;
                    case 5: if (report.scope == "all") WithFlag("EndfieldCharacterShadow", "enableRoleShadows", false, "05-no-role-shadow"); break;
                    case 6: if (report.scope == "all") WithFlag("EndfieldCharacterShadow", "enablePunctualShadows", false, "06-no-rim-occlusion"); break;
                    case 7:
                        HeadCamera(); Capture("07-head-all-enabled", 1024, 768);
                        if (report.scope == "all")
                        {
                            WithDisabled("EndfieldCharacterOverlay", "08-head-no-overlay", 1024, 768);
                            WithFlag("EndfieldCharacterShadow", "enableRoleShadows", false, "09-head-no-role-shadow", 1024, 768);
                            bool visor = controls.visorVisible;
                            try
                            {
                                controls.SetVisorVisible(false);
                                Capture("11-head-no-visor-enabled", 1024, 768);
                                WithDisabled("EndfieldCharacterOverlay", "12-head-no-visor-no-overlay", 1024, 768);
                                WithFlag("EndfieldCharacterShadow", "enableRoleShadows", false, "13-head-no-visor-no-role-shadow", 1024, 768);
                                WithFlag("EndfieldCharacterShadow", "enablePunctualShadows", false, "14-head-no-visor-no-rim-occlusion", 1024, 768);
                                ForegroundOverlayCheck();
                            }
                            finally { controls.SetVisorVisible(visor); }
                        }
                        RestoreCamera();
                        if (checkOddResolution)
                        {
                            Capture("17-odd-all-enabled", 1279, 899);
                            WithDisabled("EndfieldGroundContactOcclusion", "18-odd-no-contact-ao", 1279, 899);
                        }
                        break;
                    case 8:
                        controls.enabled = true; controls.showControls = true; controls.animator.enabled = true;
                        if (!report.readOnly)
                        {
                            EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
                            EditorSceneManager.SaveScene(camera.gameObject.scene, ScenePath);
                            EditorUtility.SetDirty(rendererData); rendererData.SetDirty(); AssetDatabase.SaveAssets();
                        }
                        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                        Bind(); controls.enabled = false; controls.showControls = false; Sample();
                        report.reopened = true;
                        break;
                    case 9:
                        Capture("10-reopened-all-enabled", 1280, 896);
                        report.features = rendererData.rendererFeatures.Where(f => f != null).Select(f => f.GetType().Name + ":" + f.isActive).ToArray();
                        foreach (var proof in report.mainMaterials) { proof.after = Hash(proof.path); proof.unchanged = proof.before == proof.after; }
                        report.mainMaterialFilesUnchanged = report.mainMaterials.All(p => p.unchanged);
                        Need(report.mainMaterialFilesUnchanged, "Main character material bytes changed during capability installation.");
                        Need(report.frames.All(f => f.meanLuminance > .02f), "A captured frame is nearly black.");
                        if (report.scope == "all") Need(report.shadowResources.Count > 0
                            && report.shadowResources.Count == report.shadowResources[0].expectedReadbacks, "Missing explicit shadow debug readbacks.");
                        report.resourceRetirement = "AO states=" + rendererData.rendererFeatures.OfType<EndfieldGroundContactOcclusionRendererFeature>().Single().ActiveCameraStateCount
                            + "; DoF states=" + rendererData.rendererFeatures.OfType<EndfieldCameraNativeDepthOfFieldRendererFeature>().Single().ActiveCameraStateCount
                            + "; waiting=" + EndfieldCameraCapabilityResourceRetirement.WaitingCount
                            + "; inFlight=" + EndfieldCameraCapabilityResourceRetirement.InFlightCount
                            + "; completed=" + EndfieldCameraCapabilityResourceRetirement.CompletedCount
                            + "; failed=" + EndfieldCameraCapabilityResourceRetirement.FailedCount;
                        Need(EndfieldCameraCapabilityResourceRetirement.FailedCount == 0, "GPU resource retirement failed.");
                        Need(report.runtimeErrors.Count == 0, "Errors occurred during actual rendering; see report.");
                        Finish(null); return;
                }
                phase++; waitTicks = 0; EditorApplication.QueuePlayerLoopUpdate();
            }
            catch (Exception error) { Finish(error); }
        }

        static void InvokeSetup(string specification)
        {
            int split = specification.LastIndexOf('.');
            Need(split > 0, "Use a full static setup type.method.");
            string typeName = specification.Substring(0, split), methodName = specification.Substring(split + 1);
            Type type = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType(typeName, false)).FirstOrDefault(t => t != null);
            Need(type != null, "Setup type missing: " + typeName);
            var candidates = type.GetMethods(BindingFlags.Public | BindingFlags.Static).Where(m => m.Name == methodName).ToArray();
            Need(candidates.Length == 1, "Expected one explicit setup method: " + specification);
            object[] known = { camera, subject, rendererData, volume };
            object[] arguments = candidates[0].GetParameters().Select(p => known.FirstOrDefault(p.ParameterType.IsInstanceOfType)
                ?? (p.HasDefaultValue ? p.DefaultValue : throw new InvalidOperationException("Unbound setup argument " + p.Name))).ToArray();
            try { candidates[0].Invoke(null, arguments); }
            catch (TargetInvocationException error) { throw error.InnerException ?? error; }
        }

        static Behaviour Component(string shortName)
        {
            var all = camera.GetComponents<Behaviour>().Where(b => b != null && b.GetType().Name == shortName).ToArray();
            Need(all.Length == 1, "Expected one camera capability " + shortName); return all[0];
        }
        static void WithDisabled(string component, string name, int width = 1280, int height = 896)
        {
            var value = Component(component); bool enabled = value.enabled;
            try { value.enabled = false; Capture(name, width, height); }
            finally { value.enabled = enabled; }
        }
        static void WithFlag(string component, string field, bool enabled, string name, int width = 1280, int height = 896)
        {
            var value = Component(component); var property = value.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance);
            Need(property != null && property.FieldType == typeof(bool), "Missing explicit capability switch: " + field);
            bool old = (bool)property.GetValue(value);
            try { property.SetValue(value, enabled); Capture(name, width, height); }
            finally { property.SetValue(value, old); }
        }
        static void HeadCamera()
        {
            var bounds = subject.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && r.sharedMesh != null).First().bounds;
            foreach (var renderer in subject.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.enabled && r.sharedMesh != null)) bounds.Encapsulate(renderer.bounds);
            Vector3 focus = bounds.center + Vector3.up * bounds.size.y * .395f;
            camera.transform.position = focus - savedRotation * Vector3.forward * .75f;
            camera.transform.LookAt(focus, Vector3.up); camera.fieldOfView = 38f;
        }
        static void RestoreCamera() { camera.transform.SetPositionAndRotation(savedPosition, savedRotation); camera.fieldOfView = savedFov; }
        static void ForegroundOverlayCheck()
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad); Material material = null;
            try
            {
                quad.name = "Temporary foreground Overlay occlusion check"; quad.hideFlags = HideFlags.HideAndDontSave;
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { hideFlags = HideFlags.HideAndDontSave };
                material.SetColor("_BaseColor", new Color(.08f, .3f, .25f, 1f)); material.SetFloat("_Cull", 0);
                quad.GetComponent<Renderer>().sharedMaterial = material;
                quad.transform.SetPositionAndRotation(camera.transform.position + camera.transform.forward * .45f, camera.transform.rotation);
                quad.transform.localScale = new Vector3(.45f, .25f, 1f);
                Capture("15-foreground-overlay-enabled", 1024, 768);
                WithDisabled("EndfieldCharacterOverlay", "16-foreground-no-overlay", 1024, 768);
            }
            finally { Object.DestroyImmediate(quad); if (material != null) Object.DestroyImmediate(material); }
        }
        static void UpdateFeatureMap()
        {
            var serialized = new SerializedObject(rendererData); var map = serialized.FindProperty("m_RendererFeatureMap");
            map.arraySize = rendererData.rendererFeatures.Count;
            for (int i = 0; i < map.arraySize; i++)
            {
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(rendererData.rendererFeatures[i], out string _, out long id);
                map.GetArrayElementAtIndex(i).longValue = id;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo(); rendererData.SetDirty(); EditorUtility.SetDirty(rendererData);
        }

        static void Capture(string name, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var old = RenderTexture.active; float aspect = camera.aspect;
            Texture2D read = null, png = null;
            try
            {
                Need(target.Create(), "Cannot create the real GPU capture target."); camera.aspect = (float)width / height;
                punctual?.Apply(camera);
                RenderPipeline.SubmitRenderRequest(camera, new RenderPipeline.StandardRequest { destination = target });
                RenderTexture.active = target;
                read = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
                read.ReadPixels(new Rect(0, 0, width, height), 0, 0); read.Apply();
                Color[] pixels = read.GetPixels(); int finite = 0, magenta = 0; double sum = 0;
                for (int i = 0; i < pixels.Length; i++)
                {
                    var c = pixels[i];
                    if (float.IsFinite(c.r) && float.IsFinite(c.g) && float.IsFinite(c.b)) finite++;
                    if (c.r > .9f && c.b > .9f && c.g < .05f) magenta++;
                    pixels[i] = c.gamma; sum += pixels[i].r * .2126 + pixels[i].g * .7152 + pixels[i].b * .0722;
                }
                Need(finite == pixels.Length && magenta < pixels.Length / 100, "Nonfinite/error output: " + name);
                png = new Texture2D(width, height, TextureFormat.RGB24, false); png.SetPixels(pixels); png.Apply();
                string path = Path.Combine(report.output, name + ".png"); File.WriteAllBytes(path, png.EncodeToPNG());
                var frame = new Frame { name = name, png = path, width = width, height = height, finitePixels = finite,
                    magentaPixels = magenta, meanLuminance = (float)(sum / pixels.Length) };
                foreach (var value in camera.GetComponents<Behaviour>().Where(b => b != null && b.GetType().Namespace == "HoShader.ZMDURP.Universal"))
                {
                    var values = new List<string>();
                    foreach (var p in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.Name.StartsWith("Last", StringComparison.Ordinal) && p.GetIndexParameters().Length == 0))
                        values.Add(p.Name + "=" + p.GetValue(value));
                    frame.status.Add(new Status { type = value.GetType().FullName, name = value.name, enabled = value.enabled, values = string.Join("; ", values) });
                }
                report.frames.Add(frame);
            }
            finally
            {
                RenderTexture.active = old; camera.aspect = aspect;
                if (read != null) Object.DestroyImmediate(read); if (png != null) Object.DestroyImmediate(png);
                target.Release(); Object.DestroyImmediate(target);
            }
        }
        static void OnLog(string message, string stack, LogType type)
        { if (report != null && (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)) report.runtimeErrors.Add(message); }
        static void SaveDebugReadback(EndfieldCharacterShadowRendererFeature.DebugReadback value)
        {
            var proof = new DebugProof { label = value.label, error = value.error, format = value.format.ToString(),
                cameraInstanceId = value.cameraInstanceId, frame = value.frame, width = value.width, height = value.height,
                expectedReadbacks = value.expectedReadbacks };
            report.shadowResources.Add(proof);
            if (!string.IsNullOrEmpty(value.error) || value.data == null)
            { report.runtimeErrors.Add("Shadow readback " + value.label + ": " + value.error); return; }
            string stem = Path.Combine(report.output, "debug-" + value.label);
            proof.binary = stem + ".bin"; File.WriteAllBytes(proof.binary, value.data);
            Texture2D picture = null;
            try
            {
                picture = new Texture2D(value.width, value.height, TextureFormat.RGBA32, false, true);
                if (value.format == TextureFormat.RFloat)
                {
                    int count = value.width * value.height; var samples = new float[count];
                    Buffer.BlockCopy(value.data, 0, samples, 0, count * sizeof(float));
                    float min = float.PositiveInfinity, max = float.NegativeInfinity; double sum = 0;
                    foreach (float s in samples)
                    {
                        if (!float.IsFinite(s)) { proof.nonFinite++; continue; }
                        min = Mathf.Min(min, s); max = Mathf.Max(max, s); sum += s;
                    }
                    proof.minimum = min; proof.maximum = max; proof.mean = (float)(sum / Math.Max(1, count - proof.nonFinite));
                    var colors = samples.Select(s => { float v = max > min && float.IsFinite(s) ? (s - min) / (max - min) : 0; return new Color(v, v, v, 1); }).ToArray();
                    picture.SetPixels(colors);
                }
                else picture.LoadRawTextureData(value.data);
                picture.Apply(); proof.png = stem + ".png"; File.WriteAllBytes(proof.png, picture.EncodeToPNG());
            }
            catch (Exception e) { proof.error = e.Message; report.runtimeErrors.Add("Shadow readback save: " + e.Message); }
            finally { if (picture != null) Object.DestroyImmediate(picture); }
        }
        static string Hash(string path) { using (var s = SHA256.Create()) using (var f = File.OpenRead(path)) return BitConverter.ToString(s.ComputeHash(f)).Replace("-", ""); }
        static string Arg(string[] args, string key, string fallback = null)
        { int i = Array.IndexOf(args, key); if (i >= 0 && i + 1 < args.Length) return args[i + 1]; return fallback ?? throw new ArgumentException("Supply " + key); }
        static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
        static void Finish(Exception error)
        {
            if (finished) return; finished = true; EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
            if (report != null)
            {
                report.error = error?.ToString() ?? ""; report.completed = error == null; report.completedUtc = DateTime.UtcNow.ToString("o");
                File.WriteAllText(Path.Combine(report.output, "capability-preview.json"), JsonUtility.ToJson(report, true));
            }
            if (error != null) Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}

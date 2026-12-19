using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.HairURP.Editor;
using HoShader.SkinStylizedURP.Editor;
using HoUrpExtension.Shadows;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HairTransparentScreenShadowSmoke
{
    const string LateEligible = "_HAIR_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const string EarlyEligible = "_HAIR_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const string EarlyReceiver = "HoEarlyTransparentShadowReceiver";
    const string LateReceiver = "HoTransparentShadowReceiver";
    const int Size = 192;
    const int ExcludedOpaqueLayer = 9;
    const uint Front = (31u << 8) | 9u, Rear = (77u << 8) | 3u;
    [Serializable] sealed class Row
    {
        public string name;
        public Color hairShadow, hairLit, eyeShadow, eyeLit;
        public float referenceMaximumError;
        [NonSerialized] public Color[] pixels;
    }
    [Serializable] sealed class Report
    {
        public bool passed;
        public string api, gpu, error;
        public List<string> compiled = new();
        public List<Row> rows = new();
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HO_HAIR_STANDARD_TRANSPARENT_OUTPUT");
        if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null
            || QualitySettings.activeColorSpace != ColorSpace.Linear
            || !Directory.Exists(output) || File.Exists(Path.Combine(output, "report.json")))
            throw new InvalidOperationException("Use an isolated Linear batch host with a GPU and a fresh output directory.");
        var report = new Report { api = SystemInfo.graphicsDeviceType.ToString(), gpu = SystemInfo.graphicsDeviceName };
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var hair = Shader.Find("Ho/Hair/URP/Hair");
            Need(hair != null, "Missing Hair");
            VerifyBindings(hair, report);
            VerifyPixels(hair, report, output);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally { ShaderUtil.allowAsyncCompilation = previousAsync; File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true)); }
        Debug.Log("HO_HAIR_TRANSPARENT_SHADOW_OK");
    }

    static void VerifyBindings(Shader shader, Report report)
    {
        var sub = ShaderUtil.GetShaderData(shader).GetSubshader(0);
        HashSet<string> Bindings(string passName, string[] keywords)
        {
            var pass = Enumerable.Range(0, sub.PassCount).Select(sub.GetPass).First(p => p.Name == passName);
            var variant = pass.CompileVariant(ShaderType.Fragment, keywords, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            Need(variant.Success, passName + " fragment compilation failed: " + string.Join("; ", variant.Messages.Select(m => m.message)));
            return variant.ResourceBindings.Select(resource => resource.Name).ToHashSet();
        }

        const string late = "_HoShadowsLayer", early = "_HoShadowsEarlyLayer";
        const string mainAtlas = "_MainLightShadowmapTexture", additionalAtlas = "_AdditionalLightsShadowmapTexture";
        string[] forwardKeys = { "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS", "_SURFACE_TYPE_TRANSPARENT" };
        var legacy = Bindings("Forward", forwardKeys);
        Need(legacy.Contains(mainAtlas) && legacy.Contains(additionalAtlas)
             && !legacy.Contains(late + "Surface0") && !legacy.Contains(early + "Surface0"),
            "Ineligible transparent Hair must use the native bindings.");
        report.compiled.Add("ineligible transparent Hair: both native shadow atlases");
        void VerifyPhase(string prefix, string otherPrefix, string keyword, string gatherName)
        {
            var forward = Bindings("Forward", forwardKeys.Append(keyword).ToArray());
            Need(forward.Contains(prefix + "Surface0") && forward.Contains(prefix + "Visibility1")
                 && forward.Contains(prefix + "AdditionalVisibility") && !forward.Contains(otherPrefix + "Surface0")
                 && !forward.Contains(mainAtlas) && !forward.Contains(additionalAtlas),
                "Eligible fragment must exclusively bind receiver textures for " + prefix);
            report.compiled.Add(prefix + ": phase-specific layered surfaces and zero native atlas bindings");
            var gather = Bindings(gatherName, new[] { keyword });
            Need(gather.Contains("_HoShadowReceiverOpaqueDepth"), gatherName + " must bind its opaque depth input.");
            report.compiled.Add(gatherName + ": opaque depth bound");
        }

        VerifyPhase(late, early, LateEligible, "HO_TRANSPARENT_SHADOW_RECEIVER");
        VerifyPhase(early, late, EarlyEligible, "HO_EARLY_TRANSPARENT_SHADOW_RECEIVER");
    }

    static void VerifyPixels(Shader shader, Report report, string output)
    {
        var owned = new List<Object>();
        T Keep<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        renderer.renderingMode = RenderingMode.Forward;
        renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
        renderer.depthPrimingMode = DepthPrimingMode.Disabled;
        renderer.opaqueLayerMask = ~(1 << ExcludedOpaqueLayer);
        renderer.prepassLayerMask = renderer.opaqueLayerMask;
        var feature = Keep(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        var shadowProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
        var shadowVolume = Keep(new GameObject("Ho Shadows controls")).AddComponent<Volume>();
        shadowVolume.isGlobal = true;
        shadowVolume.sharedProfile = shadowProfile;
        var switches = shadowProfile.Add<HoShadowsVolume>();
        switches.enable.Override(true);
        switches.regularShadows.Override(true);
        switches.transparentEyeShadows.Override(true);
        switches.earlyTransparentShadows.Override(true);
        renderer.rendererFeatures.Add(feature);
        var pipeline = Keep(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 20;
        pipeline.shadowCascadeCount = 1;
        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_MainLightShadowmapResolution").intValue = 512;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        var previousGraphics = GraphicsSettings.defaultRenderPipeline;
        var previousQuality = QualitySettings.renderPipeline;
        var previousSun = RenderSettings.sun;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        var root = Keep(new GameObject("Hair transparent shadow witness"));
        try
        {
            void Surface(Material m, Color color)
            {
                m.SetColor("_BaseColor", color);
                m.SetFloat("_UseShadow", 1);
                m.SetFloat("_ShadowReceive", 1);
                m.SetColor("_ShadowColor", new Color(.05f, .05f, .05f, 1));
                m.SetColor("_Shadow2ndColor", Color.clear);
                m.SetFloat("_UseSpecular", 0);
                m.SetFloat("_UseEnvironmentLighting", 0);
            }
            Material HairMaterial(Color color, float opacity)
            {
                var mat = Keep(new Material(shader));
                Surface(mat, color);
                HairMaterialUtility.SetSurfaceMode(mat, HairMaterialUtility.SurfaceMode.Transparent);
                Need(mat.IsKeywordEnabled(LateEligible) && !mat.IsKeywordEnabled(EarlyEligible),
                    "New transparent Hair in the standard queue is immediately eligible for late reception.");
                mat.SetFloat("_Opacity", opacity);
                mat.SetFloat("_ReceiveShadowStrength", 1f);
                HairMaterialUtility.SyncScreenShadowSurface(mat);
                Need(mat.renderQueue == 3000 && mat.IsKeywordEnabled(LateEligible) && mat.GetFloat("_HoRPShadowMode") == 2,
                    "Hair routing keeps Full and queue 3000.");
                return mat;
            }

            var first = HairMaterial(Color.red, .7f);
            var second = HairMaterial(Color.blue, .7f);
            var standard = HairMaterial(Color.green, .5f);
            var eye = Keep(new Material(Shader.Find("Ho/Skin/URP/Eye")));
            Surface(eye, new Color(.2f, 1, .3f, .83f));
            eye.SetFloat("_SurfaceMode", 2);
            eye.SetFloat("_ShadowMode", 1);
            EyeMaterialUtility.SyncMaterial(eye);

            MeshRenderer Mesh(PrimitiveType shape, Vector3 pos, Vector3 scale, Material mat, uint? owner)
            {
                var gameObject = GameObject.CreatePrimitive(shape);
                gameObject.transform.SetParent(root.transform, false);
                gameObject.transform.localPosition = pos;
                gameObject.transform.localScale = scale;
                var mesh = gameObject.GetComponent<MeshRenderer>();
                mesh.sharedMaterial = mat;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                if (owner.HasValue) mesh.SetShaderUserValue(owner.Value);
                return mesh;
            }
            var front = Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, 0), new Vector3(1.65f, .75f, 1), first, Front);
            var unassigned = Mesh(PrimitiveType.Quad, front.transform.localPosition, front.transform.localScale, first, null);
            unassigned.gameObject.SetActive(false);
            Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, .44f), new Vector3(1.65f, .75f, 1), second, Rear);
            var late = Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, .66f), new Vector3(1.65f, .75f, 1), standard, Front);
            late.gameObject.SetActive(false);
            Mesh(PrimitiveType.Quad, new Vector3(0, .52f, .1f), new Vector3(1.65f, .55f, 1), eye, (63u << 8) | 2u);
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            var blocker = Mesh(PrimitiveType.Cube, new Vector3(-.43f, 0, -1.4f), new Vector3(.63f, 1.8f, .28f), lit, 0);
            blocker.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var sun = new GameObject("Hard directional").AddComponent<Light>();
            sun.transform.SetParent(root.transform);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.07f, 0, 1));
            sun.shadowBias = .012f;
            sun.shadowNormalBias = 0;
            sun.shadows = LightShadows.Hard;
            RenderSettings.sun = sun;
            var cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.SetParent(root.transform);
            cam.transform.position = new Vector3(0, 0, -6);
            cam.orthographic = true;
            cam.orthographicSize = 1;
            cam.farClipPlane = 24;
            cam.enabled = false;
            cam.allowMSAA = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;

            Need(first.GetFloat("_ReceiveShadowStrength") == 1f && second.GetFloat("_ReceiveShadowStrength") == 1f,
                "Temporary Hair materials must have the authored reception strength before first submit.");
            Capture(report, output, cam, "first-submit");
            Capture(report, output, cam, "second-submit-no-material-writes");
            var both = Capture(report, output, cam, "canonical-both-owners");
            Need(both.hairLit.r - both.hairShadow.r > .2f && both.hairLit.b - both.hairShadow.b > .12f, "Both Hair identities match their own visible shadow.");
            Need(both.eyeLit.g - both.eyeShadow.g > .25f, "Existing Eye tag still collects its own receiver.");
            first.SetShaderPassEnabled(LateReceiver, false);
            var missedFront = Capture(report, output, cam, "absent-front-candidate");
            Need(missedFront.hairShadow.r - both.hairShadow.r > .2f && Mathf.Abs(missedFront.hairShadow.b - both.hairShadow.b) < .025f,
                "Front receiver must never borrow rear owner's shadow.");
            first.SetShaderPassEnabled(LateReceiver, true);
            second.SetShaderPassEnabled(LateReceiver, false);
            var missedRear = Capture(report, output, cam, "absent-rear-candidate");
            Need(missedRear.hairShadow.b - both.hairShadow.b > .12f && Mathf.Abs(missedRear.hairShadow.r - both.hairShadow.r) < .025f,
                "Rear receiver must never borrow front owner's shadow.");
            second.SetShaderPassEnabled(LateReceiver, true);

            uint unassignedIdentity = unassigned.GetShaderUserValue();
            front.gameObject.SetActive(false);
            unassigned.gameObject.SetActive(true);
            var unassignedLate = Capture(report, output, cam, "native-late-without-group");
            Need(unassignedIdentity < 256u && unassigned.GetShaderUserValue() == unassignedIdentity
                 && Delta(unassignedLate.hairShadow, both.hairShadow) < .002f
                 && Delta(unassignedLate.hairLit, both.hairLit) < .002f,
                "An unassigned ordinary late receiver gets the same native shadow without changing its identity.");
            unassigned.gameObject.SetActive(false);
            front.gameObject.SetActive(true);

            void QueueEarly(Material material, int queue)
            {
                material.renderQueue = queue;
                HairMaterialUtility.SyncSurfaceMode(material);
                Need(material.renderQueue == queue && material.GetFloat("_DepthWrite") == 0f
                     && material.IsKeywordEnabled(EarlyEligible) && !material.IsKeywordEnabled(LateEligible),
                    "Early transparent material must keep its authored queue and depth write state.");
            }
            QueueEarly(first, 2000);
            QueueEarly(second, 2400);
            late.gameObject.SetActive(true);
            var excluded0 = Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, -.4f), new Vector3(1.65f, .75f, 1), first, (90u << 8) | 1u);
            var excluded1 = Mesh(PrimitiveType.Quad, new Vector3(0, -.4f, -.2f), new Vector3(1.65f, .75f, 1), second, (90u << 8) | 2u);
            excluded0.gameObject.layer = ExcludedOpaqueLayer;
            excluded1.gameObject.layer = ExcludedOpaqueLayer;

            Capture(report, output, cam, "mixed-phase-first-submit");
            var mixed = Capture(report, output, cam, "mixed-phase-same-pixel-and-owner");
            Need(mixed.hairLit.r - mixed.hairShadow.r > .08f && mixed.hairLit.b - mixed.hairShadow.b > .25f
                 && mixed.hairLit.g - mixed.hairShadow.g > .35f,
                "Both early layers and one late layer must receive the correct shadow with the first two opaque-mask-excluded candidates present.");
            Need(Delta(both.eyeShadow, mixed.eyeShadow) < .001f, "Enabling early receivers must preserve the Eye shadow.");

            void VerifyOnlyOwnerChanges(Color changed, bool early)
            {
                Color original = mixed.hairShadow;
                float gain = early ? changed.r - original.r : changed.g - original.g;
                float stable = early ? changed.g - original.g : changed.r - original.r;
                Need(gain > (early ? .08f : .35f) && Mathf.Abs(stable) < .002f && Mathf.Abs(changed.b - original.b) < .002f,
                    "Removing one owner match must only remove the shadow in its phase.");
            }
            first.SetShaderPassEnabled(EarlyReceiver, false);
            VerifyOnlyOwnerChanges(Capture(report, output, cam, "absent-early-candidate").hairShadow, early: true);
            first.SetShaderPassEnabled(EarlyReceiver, true);
            standard.SetShaderPassEnabled(LateReceiver, false);
            VerifyOnlyOwnerChanges(Capture(report, output, cam, "absent-late-candidate").hairShadow, early: false);
            standard.SetShaderPassEnabled(LateReceiver, true);

            switches.earlyTransparentShadows.Override(false);
            var earlyDisabled = Capture(report, output, cam, "early-disabled-late-reception-intact");
            Need(earlyDisabled.hairShadow.r - mixed.hairShadow.r > .08f && earlyDisabled.hairShadow.b - mixed.hairShadow.b > .25f
                 && Mathf.Abs(earlyDisabled.hairShadow.g - mixed.hairShadow.g) < .002f
                 && Delta(earlyDisabled.eyeShadow, mixed.eyeShadow) < .001f,
                "The next camera submit must sample neutral early visibility and retain late Hair and Eye shadows.");
            switches.earlyTransparentShadows.Override(true);

            foreach (var mat in new[] { first, second, standard })
                mat.SetFloat("_UseShadow", 0);
            var litPreview = Capture(report, output, cam, "no-shadow-managed-ordering");
            foreach (var mat in new[] { first, second, standard })
            {
                mat.DisableKeyword(EarlyEligible);
                mat.DisableKeyword(LateEligible);
            }
            var litNative = Capture(report, output, cam, "no-shadow-native-ordering");
            for (int i = 0; i < litNative.pixels.Length; ++i)
                litPreview.referenceMaximumError = Mathf.Max(litPreview.referenceMaximumError, Delta(litPreview.pixels[i], litNative.pixels[i]));
            Need(litPreview.referenceMaximumError < .001f && first.renderQueue == 2000 && second.renderQueue == 2400 && standard.renderQueue == 3000,
                "Switching reception must preserve the native compositing and authored queues.");

            first.SetFloat("_DepthWrite", 1);
            HairMaterialUtility.SyncScreenShadowSurface(first);
            Need(first.renderQueue == 2000 && first.GetFloat("_DepthWrite") == 1 && !first.IsKeywordEnabled(EarlyEligible),
                "The explicit request must preserve and reject a custom early depth-write state.");
            first.SetFloat("_DepthWrite", 0);
            HairMaterialUtility.SyncScreenShadowSurface(first);
            Need(first.IsKeywordEnabled(EarlyEligible) && !first.IsKeywordEnabled(LateEligible), "Restoring depth write off must restore early eligibility.");

            first.renderQueue = 3000;
            HairMaterialUtility.SyncScreenShadowSurface(first);
            Need(first.IsKeywordEnabled(LateEligible) && !first.IsKeywordEnabled(EarlyEligible), "An explicit request restores late qualification at queue 3000.");
            first.SetFloat("_UseHoOIT", 1);
            HairMaterialUtility.SyncSurfaceMode(first);
            Need(!first.IsKeywordEnabled(LateEligible) && !first.IsKeywordEnabled(EarlyEligible) && first.renderQueue == 3000, "OIT materials retain the old shadow route.");
            first.SetFloat("_UseHoOIT", 0);
            first.SetFloat("_StencilComp", (int)CompareFunction.Equal);
            HairMaterialUtility.SyncSurfaceMode(first);
            Need(!first.IsKeywordEnabled(LateEligible) && !first.IsKeywordEnabled(EarlyEligible), "A custom stencil comparison is outside preview qualification.");
            first.SetFloat("_StencilComp", (int)CompareFunction.Always);
            HairMaterialUtility.SyncSurfaceMode(first);
            Need(first.IsKeywordEnabled(LateEligible) && first.GetFloat("_HoRPShadowMode") == 2,
                "Revalidation restores qualification without altering Cast Scope.");
            first.SetFloat("_UseHoOIT", 1);
            HairMaterialUtility.SyncScreenShadowSurface(first);
            Need(!first.IsKeywordEnabled(LateEligible) && !first.IsKeywordEnabled(EarlyEligible) && first.renderQueue == 3000,
                "Selecting OIT removes ordinary transparent qualification and keeps the authored queue.");
        }
        finally
        {
            RenderSettings.sun = previousSun;
            GraphicsSettings.defaultRenderPipeline = previousGraphics;
            QualitySettings.renderPipeline = previousQuality;
            for (int i = owned.Count - 1; i >= 0; --i) Object.DestroyImmediate(owned[i]);
        }
    }

    static Row Capture(Report report, string output, Camera camera, string name)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var image = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        var previous = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Need(RenderPipeline.SupportsRenderRequest(camera, request), "No single-camera capture");
            Debug.Log("Hair transparent capture " + name);
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply(false);
            var row = new Row { name = name, hairShadow = image.GetPixel(60, 57), hairLit = image.GetPixel(134, 57),
                eyeShadow = image.GetPixel(60, 146), eyeLit = image.GetPixel(134, 146), pixels = image.GetPixels() };
            report.rows.Add(row);
            File.WriteAllBytes(Path.Combine(output, name + ".exr"), image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
            Debug.Log($"Hair transparent {name} hair={row.hairShadow}/{row.hairLit} eye={row.eyeShadow}/{row.eyeLit}");
            return row;
        }
        finally { RenderTexture.active = previous; Object.DestroyImmediate(image); Object.DestroyImmediate(target); }
    }

    static float Delta(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));
    static void Need(bool value, string message) { if (!value) throw new InvalidOperationException(message); }

}

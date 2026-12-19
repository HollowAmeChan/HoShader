using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ClothURP.Editor;
using HoUrpExtension.Shadows;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class ClothTransparentScreenShadowSmoke
{
    const string Early = "_CLOTH_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const string Late = "_CLOTH_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const string EarlyReceiver = "HoEarlyTransparentShadowReceiver";
    const string LateReceiver = "HoTransparentShadowReceiver";
    const int Size = 128;
    const uint Owner = (23u << 8) | 1u;

    [Serializable] sealed class Capture
    {
        public string name;
        public Color shadow, lit;
        public float maximumImageDifference;
        [NonSerialized] public Color[] pixels;
    }

    [Serializable] sealed class Report
    {
        public bool passed;
        public string api, error;
        public List<string> compiled = new();
        public List<Capture> captures = new();
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HO_CLOTH_TRANSPARENT_OUTPUT");
        Require(Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
            && QualitySettings.activeColorSpace == ColorSpace.Linear && Directory.Exists(output)
            && !File.Exists(Path.Combine(output, "report.json")),
            "Use an isolated Linear batch project with a GPU and a fresh output directory.");
        var report = new Report { api = SystemInfo.graphicsDeviceType.ToString() };
        bool asyncCompilation = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var shader = Shader.Find("Ho/Cloth/URP/Cloth");
            Require(shader != null, "Missing Cloth shader.");
            CheckBindings(shader, report);
            CheckPixels(shader, report, output);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally
        {
            ShaderUtil.allowAsyncCompilation = asyncCompilation;
            File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_CLOTH_TRANSPARENT_SCREEN_SHADOW_OK");
    }

    static void CheckBindings(Shader shader, Report report)
    {
        var sub = ShaderUtil.GetShaderData(shader).GetSubshader(0);
        var passes = Enumerable.Range(0, sub.PassCount).Select(sub.GetPass).ToDictionary(pass => pass.Name);
        string[] lights = { "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS" };

        HashSet<string> Fragment(string pass, string[] keys)
        {
            var variant = passes[pass].CompileVariant(ShaderType.Fragment, keys, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            Require(variant.Success, pass + ": " + string.Join(", ", variant.Messages.Select(message => message.message)));
            return variant.ResourceBindings.Select(binding => binding.Name).ToHashSet();
        }

        void Screen(string pass, string[] keys, string prefix, params string[] otherPrefixes)
        {
            var bindings = Fragment(pass, keys);
            Require(bindings.Contains(prefix + "Surface0") && bindings.Contains(prefix + "Visibility1")
                && bindings.Contains(prefix + "AdditionalVisibility")
                && !otherPrefixes.Any(other => bindings.Contains(other + "Surface0"))
                && !bindings.Any(name => name.EndsWith("ShadowmapTexture", StringComparison.Ordinal)
                    || name.StartsWith("_HoShadowCast", StringComparison.Ordinal) || name == "_HoCSAtlas"),
                "The phase variant must bind only its own resolved shadow inputs: " + prefix);
            report.compiled.Add(pass + " uses " + prefix);
        }

        foreach (var keywords in new[] { lights, lights.Append("_ALPHATEST_ON").ToArray() })
        {
            var bindings = Fragment("Forward", keywords);
            Require(bindings.Contains("_HoShadowsMainVisibility") && bindings.Contains("_HoShadowsAdditionalVisibility")
                && !bindings.Any(name => name.EndsWith("ShadowmapTexture", StringComparison.Ordinal)
                    || name.StartsWith("_HoShadowCast", StringComparison.Ordinal) || name == "_HoCSAtlas"),
                "Opaque and cutout Forward must use the managed receiver without a material preview keyword.");
        }

        string[] standard = lights.Append("_SURFACE_TYPE_TRANSPARENT").ToArray();
        Screen("Forward", standard.Append(Early).ToArray(), "_HoShadowsEarlyLayer", "_HoShadowsLayer", "_HoShadowsOit");
        Screen("Forward", standard.Append(Late).ToArray(), "_HoShadowsLayer", "_HoShadowsEarlyLayer", "_HoShadowsOit");
        Screen("HO_OIT", lights, "_HoShadowsOit", "_HoShadowsEarlyLayer", "_HoShadowsLayer");
        foreach (var (pass, keyword) in new[] { ("HO_EARLY_TRANSPARENT_SHADOW_RECEIVER", Early), ("HO_TRANSPARENT_SHADOW_RECEIVER", Late) })
        {
            Require(Fragment(pass, new[] { keyword }).Contains("_HoShadowReceiverOpaqueDepth"), pass + " must read opaque depth.");
            report.compiled.Add(pass + " uses opaque depth");
        }
    }

    static void CheckPixels(Shader shader, Report report, string output)
    {
        var owned = new List<Object>();
        T Keep<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        renderer.renderingMode = RenderingMode.ForwardPlus;
        renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
        renderer.depthPrimingMode = DepthPrimingMode.Disabled;
        var feature = Keep(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        var shadowProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
        var shadowVolume = Keep(new GameObject("Ho Shadows controls")).AddComponent<Volume>();
        shadowVolume.isGlobal = true;
        shadowVolume.sharedProfile = shadowProfile;
        var switches = shadowProfile.Add<HoShadowsVolume>();
        switches.enable.Override(true);
        switches.regularShadows.Override(true);
        switches.earlyTransparentShadows.Override(true);
        switches.transparentEyeShadows.Override(true);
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
        var root = Keep(new GameObject("Cloth ordinary transparent screen shadows"));
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            Material Surface(Color color, int queue)
            {
                var material = Keep(new Material(shader));
                material.SetFloat("_SurfaceMode", 2);
                material.SetFloat("_QueueControl", 1);
                material.renderQueue = queue;
                material.SetFloat("_UseHoOIT", 0);
                material.SetFloat("_UseShadow", 1);
                material.SetFloat("_ReceiveShadows", 1);
                material.SetFloat("_HoRPShadowMode", 1);
                material.SetFloat("_UseSpecular", 0);
                material.SetFloat("_UseEnvironmentLighting", 0);
                material.SetFloat("_ShadowStrength", 1);
                material.SetFloat("_ShadowReceive", 1);
                material.SetColor("_BaseColor", color);
                material.SetColor("_ShadowColor", new Color(.05f, .05f, .05f, 1));
                material.SetColor("_Shadow2ndColor", Color.clear);
                ClothMaterialUtility.SyncMaterial(material);
                Require(material.renderQueue == queue && material.GetFloat("_ZWrite") == 0 && material.GetFloat("_HoRPShadowMode") == 1
                    && material.GetFloat("_SrcBlend") == (int)BlendMode.One && material.GetFloat("_DstBlend") == (int)BlendMode.OneMinusSrcAlpha
                    && material.IsKeywordEnabled(queue <= 2500 ? Early : Late), "Phase sync must keep the authored queue and premultiplied state.");
                return material;
            }

            MeshRenderer Mesh(PrimitiveType shape, Vector3 position, Vector3 scale, Material material, uint owner)
            {
                var obj = GameObject.CreatePrimitive(shape);
                obj.transform.SetParent(root.transform, false);
                obj.transform.localPosition = position;
                obj.transform.localScale = scale;
                var mesh = obj.GetComponent<MeshRenderer>();
                mesh.sharedMaterial = material;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                mesh.SetShaderUserValue(owner);
                return mesh;
            }

            var red = Surface(new Color(1, 0, 0, .65f), 2000);
            var blue = Surface(new Color(0, 0, 1, .75f), 2450);
            var green = Surface(new Color(0, 1, 0, .45f), 3000);
            var hole = Surface(Color.yellow, 2450);
            hole.SetTexture("_AlphaMask", Texture2D.blackTexture);
            hole.SetFloat("_AlphaMaskMode", 1);
            var size = new Vector3(1.6f, 1.3f, 1);
            Mesh(PrimitiveType.Quad, new Vector3(0, 0, -.2f), size, hole, Owner + 7u);
            var front = Mesh(PrimitiveType.Quad, Vector3.zero, size, red, Owner);
            var groupZero = Mesh(PrimitiveType.Quad, Vector3.zero, size, red, 7u);
            groupZero.gameObject.SetActive(false);
            var rear = Mesh(PrimitiveType.Quad, new Vector3(0, 0, .38f), size, blue, Owner + 1u);
            Mesh(PrimitiveType.Quad, new Vector3(0, 0, .58f), size, green, Owner);
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            Mesh(PrimitiveType.Cube, new Vector3(-.43f, 0, -1.4f), new Vector3(.63f, 1.8f, .28f), lit, 0)
                .shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var sun = new GameObject("Hard directional").AddComponent<Light>();
            sun.transform.SetParent(root.transform);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.07f, 0, 1));
            sun.shadowBias = .012f;
            sun.shadowNormalBias = 0;
            sun.shadows = LightShadows.Hard;
            RenderSettings.sun = sun;
            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0, 0, -6);
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.farClipPlane = 24;
            camera.enabled = camera.allowMSAA = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;

            Draw(camera, report, output, "warmup-0");
            Draw(camera, report, output, "warmup-1");
            var both = Draw(camera, report, output, "both-scopes-mask-hole");
            Color gain = both.lit - both.shadow;
            Require(gain.r > .05f && gain.g > .24f && gain.b > .23f,
                "Two early surfaces must receive through the front mask hole and the late surface must receive independently.");
            red.SetShaderPassEnabled(EarlyReceiver, false);
            Color earlyMiss = Draw(camera, report, output, "absent-early-candidate").shadow - both.shadow;
            Require(earlyMiss.r > .05f && Mathf.Abs(earlyMiss.g) < .002f && Mathf.Abs(earlyMiss.b) < .002f, "Early owner isolated.");
            red.SetShaderPassEnabled(EarlyReceiver, true);
            green.SetShaderPassEnabled(LateReceiver, false);
            Color lateMiss = Draw(camera, report, output, "absent-late-candidate").shadow - both.shadow;
            Require(lateMiss.g > .24f && Mathf.Abs(lateMiss.r) < .002f && Mathf.Abs(lateMiss.b) < .002f, "Late owner isolated.");
            green.SetShaderPassEnabled(LateReceiver, true);

            front.gameObject.SetActive(false);
            groupZero.gameObject.SetActive(true);
            Color anonymousNative = Draw(camera, report, output, "native-early-group-zero").shadow - both.shadow;
            Require(groupZero.GetShaderUserValue() == 7u && Mathf.Abs(anonymousNative.r) < .002f
                && Mathf.Abs(anonymousNative.g) < .002f && Mathf.Abs(anonymousNative.b) < .002f,
                "A nonzero slot with group zero receives native shadow while its renderer value stays untouched.");

            var originalRear = rear.transform.localPosition;
            rear.transform.localPosition = groupZero.transform.localPosition;
            blue.SetShaderPassEnabled(EarlyReceiver, false);
            Color anonymousOnly = Draw(camera, report, output, "same-depth-anonymous-candidate").shadow - both.shadow;
            Require(Mathf.Abs(anonymousOnly.r) < .002f && anonymousOnly.b > .23f,
                "The registered surface may not borrow an anonymous packet at identical depth.");
            blue.SetShaderPassEnabled(EarlyReceiver, true);
            red.SetShaderPassEnabled(EarlyReceiver, false);
            Color registeredOnly = Draw(camera, report, output, "same-depth-registered-candidate").shadow - both.shadow;
            Require(registeredOnly.r > .05f && Mathf.Abs(registeredOnly.b) < .002f && groupZero.GetShaderUserValue() == 7u,
                "The anonymous surface may not borrow a registered packet at identical depth.");
            red.SetShaderPassEnabled(EarlyReceiver, true);
            rear.transform.localPosition = originalRear;
            groupZero.gameObject.SetActive(false);
            front.gameObject.SetActive(true);

            switches.earlyTransparentShadows.Override(false);
            Color earlyDisabled = Draw(camera, report, output, "early-disabled").shadow - both.shadow;
            Require(earlyDisabled.r > .05f && earlyDisabled.b > .23f && Mathf.Abs(earlyDisabled.g) < .002f, "Early scope clears independently.");
            switches.earlyTransparentShadows.Override(true);

            foreach (var material in new[] { red, blue, green, hole }) material.SetFloat("_UseShadow", 0);
            var managed = Draw(camera, report, output, "phases-available-no-shadow");
            switches.earlyTransparentShadows.Override(false);
            switches.transparentEyeShadows.Override(false);
            var neutral = Draw(camera, report, output, "phases-unavailable-no-shadow");
            for (int i = 0; i < managed.pixels.Length; ++i)
            {
                Color d = managed.pixels[i] - neutral.pixels[i];
                managed.maximumImageDifference = Mathf.Max(managed.maximumImageDifference, Mathf.Max(Mathf.Abs(d.r), Mathf.Abs(d.g), Mathf.Abs(d.b)));
            }
            Require(managed.maximumImageDifference < .001f && red.renderQueue == 2000 && blue.renderQueue == 2450 && green.renderQueue == 3000,
                "Screen shadow phase availability must preserve premultiplied compositing, mask and queue order.");

            red.renderQueue = 3000;
            ClothMaterialUtility.SyncScreenShadowSurface(red);
            Require(red.renderQueue == 3000 && red.IsKeywordEnabled(Late) && !red.IsKeywordEnabled(Early), "Queue edits move between phases.");
            red.renderQueue = 2000;
            red.SetFloat("_ZWrite", 1);
            ClothMaterialUtility.SyncScreenShadowSurface(red);
            Require(red.GetFloat("_ZWrite") == 1 && !red.IsKeywordEnabled(Early), "Early depth-write override is preserved and ineligible.");
            red.SetFloat("_ZWrite", 0);
            red.SetFloat("_StencilComp", (int)CompareFunction.Equal);
            ClothMaterialUtility.SyncScreenShadowSurface(red);
            Require(!red.IsKeywordEnabled(Early), "Non-Always stencil is ineligible.");
            green.SetFloat("_UseHoOIT", 1);
            ClothMaterialUtility.SyncMaterial(green);
            Require(green.GetShaderPassEnabled("HoOIT") && !green.IsKeywordEnabled(Late) && !green.IsKeywordEnabled(Early), "OIT retains separate eligibility.");
        }
        finally
        {
            RenderSettings.sun = previousSun;
            GraphicsSettings.defaultRenderPipeline = previousGraphics;
            QualitySettings.renderPipeline = previousQuality;
            for (int i = owned.Count - 1; i >= 0; --i) Object.DestroyImmediate(owned[i]);
        }
    }

    static Capture Draw(Camera camera, Report report, string output, string name)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var image = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        var previous = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "Camera render request unsupported.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            image.Apply(false);
            var result = new Capture { name = name, shadow = image.GetPixel(40, 64), lit = image.GetPixel(89, 64), pixels = image.GetPixels() };
            report.captures.Add(result);
            File.WriteAllBytes(Path.Combine(output, name + ".exr"), image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
            Debug.Log($"Cloth {name} shadow/lit {result.shadow}/{result.lit}");
            return result;
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
        }
    }

    static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.SkinStylizedURP.Editor;
using HoUrpExtension.Shadows;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EyeEarlyScreenShadowSmoke
{
    const string Early = "_EYE_EARLY_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const string Late = "_EYE_TRANSPARENT_SCREEN_SHADOW_SURFACE";
    const string EarlyReceiver = "HoEarlyTransparentShadowReceiver";
    const int Size = 128;
    const uint FrontOwner = 0x1901;

    [Serializable] sealed class Capture
    {
        public string name;
        public Color frontShadow, frontLit, holeShadow, holeLit, opaque;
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
        string output = Environment.GetEnvironmentVariable("HO_EYE_EARLY_OUTPUT");
        Require(Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
            && QualitySettings.activeColorSpace == ColorSpace.Linear && Directory.Exists(output)
            && !File.Exists(Path.Combine(output, "report.json")),
            "Use an isolated Linear batch project with a GPU and a fresh output directory.");
        var report = new Report { api = SystemInfo.graphicsDeviceType.ToString() };
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var shader = Shader.Find(EyeMaterialUtility.ShaderName);
            Require(shader != null, "Missing Eye shader.");
            CheckBindings(shader, report);
            CheckPixels(shader, report, output);
            report.passed = true;
        }
        catch (Exception error) { report.error = error.ToString(); throw; }
        finally
        {
            ShaderUtil.allowAsyncCompilation = previousAsync;
            File.WriteAllText(Path.Combine(output, "report.json"), JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_EYE_EARLY_PREVIEW_OK");
    }

    static void CheckBindings(Shader shader, Report report)
    {
        var sub = ShaderUtil.GetShaderData(shader).GetSubshader(0);
        var passes = Enumerable.Range(0, sub.PassCount).Select(sub.GetPass).ToDictionary(pass => pass.Name);
        string[] rules = { "_SURFACE_TYPE_TRANSPARENT", "_MAIN_LIGHT_SHADOWS", "_ADDITIONAL_LIGHTS", "_ADDITIONAL_LIGHT_SHADOWS" };

        HashSet<string> Fragment(string pass, string[] keys)
        {
            var variant = passes[pass].CompileVariant(ShaderType.Fragment, keys, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            Require(variant.Success, pass + ": " + string.Join(", ", variant.Messages.Select(m => m.message)));
            return variant.ResourceBindings.Select(binding => binding.Name).ToHashSet();
        }

        foreach (var (keys, prefix, other) in new[] {
            (rules.Append(Late).ToArray(), "_HoShadowsLayer", "_HoShadowsEarlyLayer"),
            (rules.Append(Early).ToArray(), "_HoShadowsEarlyLayer", "_HoShadowsLayer") })
        {
            var bindings = Fragment("Forward", keys);
            Require(bindings.Contains(prefix + "Surface0") && bindings.Contains(prefix + "AdditionalVisibility")
                && !bindings.Contains(other + "Surface0")
                && !bindings.Any(name => name.EndsWith("ShadowmapTexture", StringComparison.Ordinal)
                    || name.StartsWith("_HoShadowCast", StringComparison.Ordinal) || name == "_HoCSAtlas"),
                "Screen variant must use only its phase's resolved textures.");
            report.compiled.Add("Forward uses " + prefix);
        }
        var ineligible = Fragment("Forward", rules);
        Require(ineligible.Contains("_MainLightShadowmapTexture") && ineligible.Contains("_AdditionalLightsShadowmapTexture")
            && !ineligible.Any(name => name.StartsWith("_HoShadows", StringComparison.Ordinal)),
            "Ineligible transparent Eye retains ordinary URP atlas reception.");
        foreach (var (pass, key) in new[] { ("HO_EYE_EARLY_SHADOW_RECEIVER", Early), ("HO_EYE_SHADOW_RECEIVER", Late) })
        {
            var gather = Fragment(pass, new[] { key });
            Require(gather.Contains("_BaseMap") && gather.Contains("_CoverageMap") && gather.Contains("_HoShadowReceiverOpaqueDepth"),
                "Gather visibility must use selectable alpha and opaque depth.");
            report.compiled.Add(pass + " uses selectable alpha and opaque depth");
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
        var root = Keep(new GameObject("Early Eye depth and coverage witness"));
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            Material Surface(Color color, int queue, bool writeDepth)
            {
                var material = Keep(new Material(shader));
                material.SetFloat("_SurfaceMode", 2);
                material.SetFloat("_QueueOffset", queue - 3000);
                material.SetFloat("_TransparentZWrite", writeDepth ? 1 : 0);
                material.SetFloat("_TransparentAlphaFloor", .001f);
                material.SetFloat("_Cutoff", .5f);
                material.SetFloat("_AOSource", 0);
                material.SetFloat("_UseShadow", 1);
                material.SetFloat("_ReceiveShadows", 1);
                material.SetFloat("_ShadowMode", 1);
                material.SetFloat("_HoRPShadowMode", 1);
                material.SetFloat("_UseSpecular", 0);
                material.SetFloat("_UseEnvironmentLighting", 0);
                material.SetFloat("_ShadowStrength", 1);
                material.SetFloat("_ShadowReceive", 1);
                material.SetColor("_BaseColor", color);
                material.SetColor("_ShadowColor", new Color(.05f, .05f, .05f, 1));
                material.SetColor("_Shadow2ndColor", Color.clear);
                EyeMaterialUtility.SyncMaterial(material);
                Require(material.renderQueue == queue && !material.GetShaderPassEnabled("DepthOnly")
                    && !material.GetShaderPassEnabled("DepthNormalsOnly") && material.GetFloat("_ZWrite") == (writeDepth ? 1 : 0)
                    && material.IsKeywordEnabled(Early) && !material.IsKeywordEnabled(Late),
                    "Early reception preserves the authored queue and transparent forward depth.");
                return material;
            }

            MeshRenderer Mesh(PrimitiveType shape, Vector3 position, Vector3 scale, Material material, uint? owner)
            {
                var obj = GameObject.CreatePrimitive(shape);
                obj.transform.SetParent(root.transform, false);
                obj.transform.localPosition = position;
                obj.transform.localScale = scale;
                var mesh = obj.GetComponent<MeshRenderer>();
                mesh.sharedMaterial = material;
                mesh.shadowCastingMode = ShadowCastingMode.Off;
                if (owner.HasValue) mesh.SetShaderUserValue(owner.Value);
                return mesh;
            }

            var red = Surface(new Color(1, 0, 0, .8f), 2000, true);
            var blue = Surface(new Color(0, 0, 1, .8f), 2500, false);
            var coverage = Keep(new Texture2D(2, 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp });
            coverage.SetPixels(new[] { Color.white, new Color(.0005f, 0, 0, 1) });
            coverage.Apply();
            red.SetTexture("_CoverageMap", coverage);
            red.SetFloat("_AlphaSource", 1);
            var baseMap = Keep(new Texture2D(1, 1, TextureFormat.RGBA32, false, true));
            baseMap.SetPixel(0, 0, new Color(1, 1, 1, 0));
            baseMap.Apply();
            red.SetTexture("_BaseMap", baseMap);

            var card = new Vector3(1.65f, 1.2f, 1);
            var front = Mesh(PrimitiveType.Quad, Vector3.zero, card, red, FrontOwner);
            var unassigned = Mesh(PrimitiveType.Quad, Vector3.zero, card, red, null);
            unassigned.gameObject.SetActive(false);
            Mesh(PrimitiveType.Quad, new Vector3(0, 0, .38f), card, blue, FrontOwner + 1u);
            var unlit = Keep(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            unlit.SetColor("_BaseColor", Color.green);
            Mesh(PrimitiveType.Quad, new Vector3(-.63f, .25f, -.22f), new Vector3(.22f, .26f, 1), unlit, 0);
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            Mesh(PrimitiveType.Cube, new Vector3(0, -.28f, -1.4f), new Vector3(1.9f, .45f, .28f), lit, 0)
                .shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var sun = new GameObject("Hard directional").AddComponent<Light>();
            sun.transform.SetParent(root.transform);
            sun.type = LightType.Directional;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.03f, 0, 1));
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
            var both = Draw(camera, report, output, "both-early-depth-states");
            Require(both.frontLit.r > .5f && both.frontLit.b < .02f && both.frontLit.r - both.frontShadow.r > .3f,
                "Queue 2000 ZWrite-On Eye must receive and occlude the deeper sibling in covered pixels, independent of Base A.");
            Require(both.holeLit.b > .5f && both.holeLit.r < .02f && both.holeLit.b - both.holeShadow.b > .3f,
                "The authored coverage floor must leave a hole for the deeper ZWrite-Off Eye to receive.");
            Require(both.opaque.g > .7f && both.opaque.r < .02f && both.opaque.b < .02f, "Opaque pre-depth must retain its visible foreground.");
            red.SetShaderPassEnabled(EarlyReceiver, false);
            var miss = Draw(camera, report, output, "absent-front-candidate");
            Require(miss.frontShadow.r - both.frontShadow.r > .3f && miss.frontShadow.b < .02f
                && Mathf.Abs(miss.holeShadow.b - both.holeShadow.b) < .002f,
                "Removing reception leaves the early forward depth occlusion unchanged.");
            red.SetShaderPassEnabled(EarlyReceiver, true);
            uint unassignedIdentity = unassigned.GetShaderUserValue();
            front.gameObject.SetActive(false);
            unassigned.gameObject.SetActive(true);
            var nativeWithoutOwner = Draw(camera, report, output, "native-depth-writer-without-group");
            Require(unassignedIdentity < 256u && unassigned.GetShaderUserValue() == unassignedIdentity
                && Mathf.Abs(nativeWithoutOwner.frontShadow.r - both.frontShadow.r) < .002f
                && nativeWithoutOwner.frontLit.r > .5f && nativeWithoutOwner.frontLit.b < .02f
                && Mathf.Abs(nativeWithoutOwner.holeShadow.b - both.holeShadow.b) < .002f,
                "An unassigned Eye keeps native shadow, visible depth, covered and clipped pixels and its renderer value.");
            switches.earlyTransparentShadows.Override(false);
            var disabled = Draw(camera, report, output, "receiver-disabled");
            Require(disabled.frontShadow.r - both.frontShadow.r > .3f && disabled.holeShadow.b - both.holeShadow.b > .3f,
                "Early visibility must clear for the next camera submit.");
            red.SetFloat("_StencilComp", (int)CompareFunction.Equal);
            EyeMaterialUtility.SyncScreenShadowSurface(red);
            Require(!red.IsKeywordEnabled(Early) && !red.IsKeywordEnabled(Late)
                && red.renderQueue == 2000 && red.GetFloat("_ZWrite") == 1, "Unsupported stencil keeps authored state and native reception.");
            red.renderQueue = 3000;
            EyeMaterialUtility.SyncScreenShadowSurface(red);
            Require(!red.IsKeywordEnabled(Early) && red.IsKeywordEnabled(Late)
                && red.renderQueue == 3000 && red.GetFloat("_ZWrite") == 1, "Late routing keeps the explicit queue and forward depth write.");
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
            var result = new Capture { name = name, frontShadow = image.GetPixel(42, 45), frontLit = image.GetPixel(42, 82),
                holeShadow = image.GetPixel(86, 45), holeLit = image.GetPixel(86, 82), opaque = image.GetPixel(24, 80) };
            report.captures.Add(result);
            File.WriteAllBytes(Path.Combine(output, name + ".exr"), image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
            Debug.Log($"Eye {name} front={result.frontShadow}/{result.frontLit} hole={result.holeShadow}/{result.holeLit} opaque={result.opaque}");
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

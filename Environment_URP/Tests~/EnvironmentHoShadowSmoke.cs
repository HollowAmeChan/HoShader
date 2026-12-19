using System;
using System.IO;
using HoShader.EnvironmentURP.Editor;
using HoUrpExtension.Shadows;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EnvironmentHoShadowSmoke
{
    const int Size = 96;
    const string RedLightName = "Eligible red light";

    public static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int marker = Array.IndexOf(args, "-environmentEvidence");
        Require(marker >= 0 && marker + 1 < args.Length, "Pass -environmentEvidence <directory>.");
        string evidence = args[marker + 1];
        Directory.CreateDirectory(evidence);

        Require(Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "Use a disposable GPU host.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderPipelineAsset oldDefault = GraphicsSettings.defaultRenderPipeline;
        RenderPipelineAsset oldQuality = QualitySettings.renderPipeline;
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        var feature = ScriptableObject.CreateInstance<HoShadowsRendererFeature>();
        var witness = ScriptableObject.CreateInstance<Products>();
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var switches = profile.Add<HoShadowsVolume>();
        switches.regularShadows.Override(true);
        var volume = new GameObject("Shadow controls").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        renderer.renderingMode = RenderingMode.ForwardPlus;
        renderer.rendererFeatures.Add(feature);
        renderer.rendererFeatures.Add(witness);
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 20;
        pipeline.shadowCascadeCount = 1;
        var serialized = new SerializedObject(pipeline);
        serialized.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        serialized.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        try
        {
            var shader = Shader.Find("Ho/Environment/URP/Lit");
            Require(shader != null && shader.isSupported, "Environment shader is available.");
            foreach (LightType kind in new[] { LightType.Directional, LightType.Point, LightType.Spot })
                CheckCase(switches, witness, shader, evidence, kind);
            Require(!ShaderUtil.ShaderHasError(shader), "Environment shader compiled.");
            Debug.Log($"ENVIRONMENT_HO_SHADOW_GPU_OK {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = oldDefault;
            QualitySettings.renderPipeline = oldQuality;
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(feature);
            Object.DestroyImmediate(witness);
            Object.DestroyImmediate(volume.gameObject);
            Object.DestroyImmediate(profile);
            ShaderUtil.allowAsyncCompilation = oldAsync;
        }
    }

    static void CheckCase(HoShadowsVolume switches, Products witness, Shader shader, string evidence, LightType kind)
    {
        string name = kind.ToString();
        bool directional = kind == LightType.Directional;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.ambientIntensity = 0;
        RenderSettings.reflectionIntensity = 0;

        var root = new GameObject(name);
        var receiver = new Material(shader);
        var caster = new Material(shader);
        try
        {
            receiver.SetFloat("_SpecularHighlights", 0);
            receiver.SetFloat("_UseShadow", 1);
            receiver.SetColor("_ShadowColor", Color.black);
            receiver.SetColor("_Shadow2ndColor", Color.clear);
            receiver.SetFloat("_ShadowReceive", 1);
            receiver.SetFloat("_ReceiveShadows", 1);
            receiver.SetFloat("_EnvironmentReflections", 0);
            EnvironmentShaderGUI.SyncMaterial(caster);

            var plane = GameObject.CreatePrimitive(PrimitiveType.Quad);
            plane.name = "Receiver";
            plane.transform.SetParent(root.transform, false);
            plane.transform.localScale = new Vector3(4, 4, 1);
            var meshRenderer = plane.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = receiver;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;

            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = "Red-only shadow caster";
            blocker.transform.SetParent(root.transform, false);
            blocker.transform.position = new Vector3(-0.75f, 0, -1);
            blocker.transform.localScale = new Vector3(0.65f, 0.7f, 0.2f);
            var casterRenderer = blocker.GetComponent<MeshRenderer>();
            casterRenderer.sharedMaterial = caster;
            casterRenderer.shadowCastingMode = ShadowCastingMode.On;
            caster.SetFloat("_Cull", (float)CullMode.Off);
            EnvironmentShaderGUI.SyncMaterial(caster);

            Light red = MakeLight(RedLightName, kind, Color.red, directional ? 1 : 8,
                new Vector3(-1.5f, 0, -2), LightShadows.Hard);
            red.transform.rotation = Quaternion.LookRotation(new Vector3(.75f, 0, 1));
            if (kind == LightType.Spot) red.spotAngle = 80;
            Light blue = MakeLight("Unshadowed blue", LightType.Point, Color.blue, 8,
                new Vector3(1.5f, 0, -2), LightShadows.None);
            red.transform.SetParent(root.transform, false);
            blue.transform.SetParent(root.transform, false);
            RenderSettings.sun = directional ? red : null;

            var camera = new GameObject(name + " camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.position = new Vector3(0, 0, -4);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.farClipPlane = 25;

            Color Render(bool full, string label)
            {
                receiver.SetFloat("_HoRPShadowMode", full ? 2 : 1);
                EnvironmentShaderGUI.SyncMaterial(receiver);
                witness.ran = false;
                VolumeManager.instance.Update(camera.transform, 1);
                Color center = ReadCamera(camera, label == null ? null : Path.Combine(evidence, name + "-" + label + ".png"));
                Require(witness.ran, name + " " + label + " graph probe.");
                return center;
            }

            switches.enable.Override(false);
            casterRenderer.enabled = false;
            Render(true, null);
            Color open = Render(true, "unblocked");
            casterRenderer.enabled = true;
            Color disabled = Render(true, "disabled");
            Require(!witness.main && witness.slots == 0, name + " off by default.");
            switches.enable.Override(true);
            Color main = Render(false, "main");
            Color full = Render(true, "full");
            Require(witness.main == directional && witness.slots == (directional ? 0 : 1), name + " expected shadow products.");
            switches.enable.Override(false);
            Color restored = Render(true, "restored");
            Require(!witness.main && witness.slots == 0, name + " released after disable.");

            float epsilon = Mathf.Max(.003f, open.maxColorComponent * .02f);
            Debug.Log($"ENVIRONMENT_HO_SHADOW_CASE {name} open={open} disabled={disabled} main={main} full={full} restored={restored}");
            Require(open.r > .05f && open.b > .05f && full.r < open.r * .95f, name + " altered the eligible light.");
            Require(Mathf.Abs(full.b - open.b) < epsilon, name + " isolated the unshadowed light.");
            Require(Difference(open, disabled) < epsilon && Difference(disabled, restored) < epsilon,
                name + " disabled producer is neutral.");
            Require(Difference(main, directional ? full : open) < epsilon, name + " main and full scope.");
        }
        finally
        {
            RenderSettings.sun = null;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(receiver);
            Object.DestroyImmediate(caster);
        }
    }

    sealed class Products : ScriptableRendererFeature
    {
        internal bool ran, main;
        internal int slots;
        Probe probe;
        public override void Create() => probe = new Probe(this) { renderPassEvent = RenderPassEvent.AfterRendering };
        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data) => renderer.EnqueuePass(probe);

        sealed class Probe : ScriptableRenderPass
        {
            readonly Products owner;
            internal Probe(Products owner) => this.owner = owner;

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                owner.ran = true;
                int camera = frame.Get<UniversalCameraData>().camera.GetInstanceID();
                var main = frame.Contains<HoOpaqueShadowFrameData>() ? frame.Get<HoOpaqueShadowFrameData>() : null;
                var additional = frame.Contains<HoAdditionalShadowFrameData>() ? frame.Get<HoAdditionalShadowFrameData>() : null;
                owner.main = main != null && main.Matches(camera) && main.MainVisibility.IsValid();
                owner.slots = additional != null && additional.CameraInstanceId == camera
                    && additional.Visibility.IsValid() && additional.SurfaceDepth.IsValid() ? additional.Count : 0;
            }
        }
    }

    static Light MakeLight(string name, LightType type, Color color, float intensity, Vector3 position, LightShadows shadows)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.intensity = intensity;
        light.transform.position = position;
        light.shadows = shadows;
        light.range = 8;
        light.shadowStrength = 1;
        light.shadowBias = 0.02f;
        light.shadowNormalBias = 0;
        return light;
    }

    static Color ReadCamera(Camera camera, string path)
    {
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        RenderTexture old = RenderTexture.active;
        try
        {
            var request = new UniversalRenderPipeline.StandardRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "Single camera request.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            readback.Apply(false);
            if (path != null)
            {
                var image = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
                try
                {
                    image.SetPixels(Array.ConvertAll(readback.GetPixels(), value => value.gamma));
                    image.Apply(false);
                    File.WriteAllBytes(path, image.EncodeToPNG());
                }
                finally
                {
                    Object.DestroyImmediate(image);
                }
            }
            return readback.GetPixel(Size / 2, Size / 2);
        }
        finally
        {
            RenderTexture.active = old;
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(target);
        }
    }

    static float Difference(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Environment Ho shadows: " + message);
    }
}

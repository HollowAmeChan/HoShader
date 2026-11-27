using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using HoShader.ClothURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HoClothReceiverProbe
{
    const int FrontOwner = (250 << 8) | 253;
    const int BackOwner = (77 << 8) | 193;
    const int ThirdOwner = (63 << 8) | 74;
    const int RasterSize = 128;
    const float FirstDepth = 4.65f;
    const float SecondDepth = 5.4f;
    const string ReportName = "cloth-receiver-report.json";
    const string PreviewKeyword = "_HO_SHADOWS_SCREEN_PREVIEW";

    [Serializable] sealed class Sample
    {
        public string name, rgbaSHA256;
        public Color left, right;
        public int alphaCoverage;
    }

    [Serializable] sealed class Report
    {
        public string unity, device, error;
        public bool passed;
        public List<Sample> samples = new();
    }

    public static void Run()
    {
        string output = Environment.GetEnvironmentVariable("HO_CLOTH_RECEIVER_OUTPUT");
        if (!Application.isBatchMode || !Directory.Exists(output) || File.Exists(Path.Combine(output, ReportName)))
            throw new InvalidOperationException("Use an isolated batch project and fresh output directory.");
        var report = new Report { unity = Application.unityVersion, device = SystemInfo.graphicsDeviceType.ToString() };
        bool oldAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            PlayerSettings.colorSpace = ColorSpace.Linear;
            Require(QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null,
                "Linear rendering and a GPU are required.");
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Verify(report, output);
            report.passed = true;
        }
        catch (Exception error)
        {
            report.error = error.ToString();
            throw;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = oldAsync;
            File.WriteAllText(Path.Combine(output, ReportName), JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_CLOTH_RECEIVER_P3C_OK");
    }

    static void Verify(Report report, string output)
    {
        const string path = "Packages/com.hoshader.cloth-urp/Runtime/Shaders/Cloth.shader";
        var cloth = AssetDatabase.LoadAssetAtPath<Shader>(path);
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        Require(cloth != null && lit != null && Shader.Find("Hidden/HoShadows/ClothOITReceiverReadback") != null,
            "The physically isolated Cloth and probe shaders must be present.");
        var owned = new List<Object>();
        T Keep<T>(T obj) where T : Object { owned.Add(obj); return obj; }
        var root = Keep(new GameObject("P3c Weighted OIT independent receiver witness"));
        var frontMat = Keep(new Material(cloth));
        var backMat = Keep(new Material(cloth));
        var thirdMat = Keep(new Material(cloth));
        var opaqueMat = Keep(new Material(lit));
        var baseMap = Keep(MakeMap(new Color(1, 1, 1, .5f), new Color(1, 1, 1, .8f)));
        var maskMap = Keep(MakeMap(new Color(.1f, 0, 0, 1), new Color(.8f, 0, 0, 1)));
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        renderer.renderingMode = RenderingMode.Forward;
        renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
        var feature = Keep(ScriptableObject.CreateInstance<ClothReceiverFeature>());
        renderer.rendererFeatures.Add(feature);
        var pipeline = Keep(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.supportsCameraDepthTexture = true;
        pipeline.msaaSampleCount = 1;
        pipeline.renderScale = 1;
        var previousGraphics = GraphicsSettings.defaultRenderPipeline;
        var previousQuality = QualitySettings.renderPipeline;
        QualitySettings.renderPipeline = pipeline;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        try
        {
            var cameraObj = new GameObject("Isolated orthographic Base Camera");
            cameraObj.transform.SetParent(root.transform, false);
            var camera = cameraObj.AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -5);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 20;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.allowMSAA = false;

            SetCloth(frontMat, .75f, -10);
            SetCloth(backMat, .6f, 10);
            SetCloth(thirdMat, .4f, 20);
            frontMat.SetTexture("_BaseMap", baseMap);
            frontMat.SetTexture("_AlphaMask", maskMap);
            frontMat.SetFloat("_AlphaMaskMode", 2);
            var front = MakeQuad(root, "Front OIT Cloth", -.35f, frontMat, FrontOwner);
            var back = MakeQuad(root, "Second OIT Cloth", .4f, backMat, BackOwner);
            var third = MakeQuad(root, "Third OIT Cloth", .76f, thirdMat, ThirdOwner);
            var cover = MakeQuad(root, "Opaque foreground on right", -.65f, opaqueMat, 0);
            cover.transform.localPosition = new Vector3(.4f, 0, -.65f);
            cover.transform.localScale = new Vector3(.78f, 1.6f, 1);
            MakeQuad(root, "Opaque background", 1, opaqueMat, 0);
            back.gameObject.SetActive(false);
            third.gameObject.SetActive(false);
            cover.gameObject.SetActive(false);

            Sample Get(string name, int mode, int owner = 0, float depth = 0) =>
                Capture(report, output, feature, camera, name, new Vector4(mode, owner, depth, 0));
            Debug.Log("P3c beginning GPU captures.");
            var alpha = Get("alpha-mask-floor-receiver", 0);
            Empty(alpha.left, "Alpha mask puts left below the weighted OIT floor.");
            Candidate(alpha.right, FirstDepth, FrontOwner, .48f);
            var reveal = Get("alpha-mask-floor-actual-oit-revealage", 2);
            Near(reveal.left.r, 1, "Actual OIT also rejects left");
            Near(reveal.right.r, 1 - alpha.right.b, "Actual OIT revealage matches the receiver alpha", .002f);

            var preview = new LocalKeyword(frontMat.shader, PreviewKeyword);
            frontMat.SetKeyword(preview, false);
            Empty(Get("preview-off-receiver", 0).right, "Preview-off cloth must not occupy a receiver layer.");
            Near(Get("preview-off-actual-oit", 2).right.r, reveal.right.r, "Preview-off cloth still contributes to OIT");
            frontMat.SetKeyword(preview, true);

            frontMat.SetTexture("_BaseMap", Texture2D.whiteTexture);
            frontMat.SetFloat("_AlphaMaskMode", 0);
            front.transform.localRotation = Quaternion.Euler(0, 180, 0);
            frontMat.SetFloat("_Cull", (float)CullMode.Back);
            Empty(Get("back-face-cull-receiver", 0).right, "Receiver obeys authored back-face culling.");
            Near(Get("back-face-cull-actual-oit", 2).right.r, 1, "Actual OIT also culls the back face");
            frontMat.SetFloat("_Cull", (float)CullMode.Off);
            Candidate(Get("back-face-double-sided-receiver", 0).right, FirstDepth, FrontOwner, .75f);
            Near(Get("back-face-double-sided-actual-oit", 2).right.r, .25f, "Actual OIT returns when Cull Off");
            front.transform.localRotation = Quaternion.identity;
            frontMat.SetFloat("_Cull", (float)CullMode.Back);

            cover.gameObject.SetActive(true);
            var blocked = Get("opaque-depth-receiver", 0);
            Candidate(blocked.left, FirstDepth, FrontOwner, .75f);
            Empty(blocked.right, "Camera opaque depth rejects the candidate on the right.");
            var blockedOit = Get("opaque-depth-actual-oit", 2);
            Near(blockedOit.left.r, .25f, "Actual OIT remains on left");
            Near(blockedOit.right.r, 1, "Actual OIT is occluded on right");
            cover.gameObject.SetActive(false);

            back.gameObject.SetActive(true);
            Require(frontMat.renderQueue < backMat.renderQueue, "Initial queue must submit front first.");
            var frontFirst = Get("front-drawn-first-layer0", 0);
            var rearSecond = Get("front-drawn-first-layer1", 1);
            Candidate(frontFirst.right, FirstDepth, FrontOwner, .75f);
            Candidate(rearSecond.right, SecondDepth, BackOwner, .6f);
            var blended = Get("front-drawn-first-revealage", 2);
            Near(blended.right.r, (1 - .75f) * (1 - .6f), "Actual weighted transparency includes both layers");
            SetQueue(frontMat, 10);
            SetQueue(backMat, -10);
            Require(backMat.renderQueue < frontMat.renderQueue, "Second queue setup must submit rear first.");
            Require(frontFirst.rgbaSHA256 == Get("rear-drawn-first-layer0", 0).rgbaSHA256,
                "All first-layer pixels must be independent of renderer order.");
            Require(rearSecond.rgbaSHA256 == Get("rear-drawn-first-layer1", 1).rgbaSHA256,
                "All second-layer pixels must be independent of renderer order.");
            Near(Get("rear-drawn-first-revealage", 2).right.r, blended.right.r, "Actual OIT revealage is independent of order");

            Match(Get("different-owner-first-match", 3, FrontOwner, FirstDepth).right, .25f, 1);
            Match(Get("different-owner-second-match", 3, BackOwner, SecondDepth).right, .75f, 2);
            Neutral(Get("different-owner-cross-query-neutral", 3, FrontOwner, SecondDepth).right);
            back.SetShaderUserValue(FrontOwner);
            Candidate(Get("same-owner-second-candidate", 1).right, SecondDepth, FrontOwner, .6f);
            Match(Get("same-owner-first-match", 3, FrontOwner, FirstDepth).right, .25f, 1);
            Match(Get("same-owner-second-match", 3, FrontOwner, SecondDepth).right, .75f, 2);
            Neutral(Get("same-owner-middle-depth-neutral", 3, FrontOwner, 5.0f).right);
            third.gameObject.SetActive(true);
            Neutral(Get("overflow-third-layer-neutral", 3, ThirdOwner, 5.76f).right);
            Candidate(Get("overflow-preserves-nearer-layers", 1).right, SecondDepth, FrontOwner, .6f);
            Near(Get("overflow-still-composites-oit", 2).right.r, .25f * .4f * .6f,
                "The third layer still participates in actual OIT with no cached receiver.");

            Require(!ShaderUtil.ShaderHasError(cloth), "Actual Cloth shader failed compilation.");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = previousGraphics;
            QualitySettings.renderPipeline = previousQuality;
            for (int i = owned.Count - 1; i >= 0; --i) Object.DestroyImmediate(owned[i]);
        }
    }

    static MeshRenderer MakeQuad(GameObject root, string name, float depth, Material material, int owner)
    {
        var obj = GameObject.CreatePrimitive(PrimitiveType.Quad);
        obj.name = name;
        obj.transform.SetParent(root.transform, false);
        obj.transform.localPosition = new Vector3(0, 0, depth);
        obj.transform.localScale = new Vector3(1.6f, 1.6f, 1);
        var mesh = obj.GetComponent<MeshRenderer>();
        mesh.sharedMaterial = material;
        mesh.SetShaderUserValue((uint)owner);
        mesh.shadowCastingMode = ShadowCastingMode.Off;
        return mesh;
    }

    static Texture2D MakeMap(Color left, Color right)
    {
        var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false, true);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Point;
        texture.SetPixels(new[] { left, right });
        texture.Apply(false);
        return texture;
    }

    static void SetCloth(Material material, float tintAlpha, int offset)
    {
        material.SetFloat("_SurfaceMode", 2);
        material.SetFloat("_UseHoOIT", 1);
        material.SetFloat("_AlphaMaskScale", 1);
        material.SetFloat("_AlphaMaskValue", 0);
        material.SetColor("_BaseColor", new Color(1, 1, 1, tintAlpha));
        var preview = new LocalKeyword(material.shader, PreviewKeyword);
        Require(preview.isValid, "The production receiver preview keyword is absent.");
        material.SetKeyword(preview, true);
        SetQueue(material, offset);
        Require(material.FindPass("HO_OIT_SHADOW_RECEIVER") >= 0 && material.GetShaderPassEnabled("HoOIT"),
            "Cloth must contain both the private receiver and actual OIT passes.");
    }

    static void SetQueue(Material material, int offset)
    {
        material.SetFloat("_QueueOffset", offset);
        ClothMaterialUtility.SyncMaterial(material);
    }

    static Sample Capture(Report report, string output, ClothReceiverFeature feature, Camera camera, string name, Vector4 settings)
    {
        var target = new RenderTexture(RasterSize, RasterSize, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var image = new Texture2D(RasterSize, RasterSize, TextureFormat.RGBAFloat, false, true);
        var previous = RenderTexture.active;
        try
        {
            feature.probe = settings;
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "The offscreen camera request is unavailable.");
            if (report.samples.Count == 0) Debug.Log("P3c before camera submit.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            if (report.samples.Count == 0) Debug.Log("P3c before ReadPixels.");
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, RasterSize, RasterSize), 0, 0);
            image.Apply(false);
            if (report.samples.Count == 0) Debug.Log("P3c after ReadPixels.");
            using var hash = SHA256.Create();
            string checksum = BitConverter.ToString(hash.ComputeHash(image.GetRawTextureData())).Replace("-", "");
            int accepted = 0;
            foreach (Color pixel in image.GetPixels()) if (pixel.a > .5f) ++accepted;
            var sample = new Sample { name = name, left = image.GetPixel(34, 64), right = image.GetPixel(92, 64), alphaCoverage = accepted, rgbaSHA256 = checksum };
            report.samples.Add(sample);
            File.WriteAllBytes(Path.Combine(output, name + ".exr"), image.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
            Debug.Log($"P3c {name} left={sample.left} right={sample.right} accepted={accepted}");
            return sample;
        }
        finally
        {
            RenderTexture.active = previous;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(target);
        }
    }

    static void Candidate(Color pixel, float depth, int owner, float alpha)
    {
        Near(pixel.r, depth, "Candidate eye depth");
        Require(pixel.g == owner && pixel.a == 1, "Exact 16-bit owner and validity: " + pixel);
        Near(pixel.b, alpha, "Candidate weighted alpha", .004f);
    }

    static void Match(Color pixel, float value, int layer) => Require(pixel.r == value && pixel.g == layer && pixel.a == 1,
        "Expected unique match for layer " + layer + ": " + pixel);
    static void Empty(Color pixel, string message) => Require(pixel == Color.clear, message + " " + pixel);
    static void Neutral(Color pixel) => Require(pixel == new Color(1, 0, 0, 0), "An unmatched receiver must yield neutral: " + pixel);
    static void Near(float value, float expected, string message, float tolerance = .0015f) =>
        Require(Mathf.Abs(value - expected) <= tolerance, message + " actual=" + value + " expected=" + expected);
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }

    sealed class ReceiverFrame : ContextItem
    {
        public TextureHandle first, second, revealage;
        public override void Reset() => first = second = revealage = TextureHandle.nullHandle;
    }

    sealed class ClothReceiverFeature : ScriptableRendererFeature
    {
        public Vector4 probe;
        Material readback;

        public override void Create()
        {
            CoreUtils.Destroy(readback);
            readback = CoreUtils.CreateEngineMaterial(Shader.Find("Hidden/HoShadows/ClothOITReceiverReadback"));
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            renderer.EnqueuePass(new BuildReceivers());
            renderer.EnqueuePass(new ReadReceivers(readback, probe));
        }

        protected override void Dispose(bool disposing) => CoreUtils.Destroy(readback);
    }

    sealed class BuildReceivers : ScriptableRenderPass
    {
        static readonly ShaderTagId ReceiverTag = new("HoOITShadowReceiver");
        static readonly ShaderTagId OitTag = new("HoOIT");
        static readonly int OpaqueId = Shader.PropertyToID("_HoShadowReceiverOpaqueDepth");
        static readonly int PreviousId = Shader.PropertyToID("_HoShadowReceiverPreviousLayer");
        static readonly int PeelId = Shader.PropertyToID("_HoShadowReceiverPeel");
        static readonly int ActiveId = Shader.PropertyToID("_HoOITActive");
        static readonly int ThresholdId = Shader.PropertyToID("_HoOITAlphaClipThreshold");
        static readonly int WeightId = Shader.PropertyToID("_HoOITWeight");
        static readonly int QueueId = Shader.PropertyToID("_HoOITQueueRange");
        static readonly RenderQueueRange Queues = new(2900, 3100);
        const GraphicsFormat Format = GraphicsFormat.R32G32_UInt;

        sealed class DrawData
        {
            public TextureHandle opaque, previous;
            public RendererListHandle list;
            public bool peel;
        }

        public BuildReceivers()
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var camera = frameData.Get<UniversalCameraData>();
            var rendering = frameData.Get<UniversalRenderingData>();
            var lights = frameData.Get<UniversalLightData>();
            var resources = frameData.Get<UniversalResourceData>();
            var opaque = resources.cameraDepthTexture;
            var activeDepth = resources.activeDepthTexture;
            bool renderable = SystemInfo.IsFormatSupported(Format, GraphicsFormatUsage.Render);
            bool sampleable = SystemInfo.IsFormatSupported(Format, GraphicsFormatUsage.Sample);
            Require(opaque.IsValid() && activeDepth.IsValid() && camera.cameraTargetDescriptor.msaaSamples == 1 && renderable,
                $"Opaque={opaque.IsValid()} activeDepth={activeDepth.IsValid()} samples={camera.cameraTargetDescriptor.msaaSamples} format={Format} render={renderable} sample={sampleable}.");
            var filtering = new FilteringSettings(Queues, camera.camera.cullingMask);
            var receiver = RenderingUtils.CreateDrawingSettings(ReceiverTag, rendering, camera, lights, SortingCriteria.RenderQueue);
            var realOit = RenderingUtils.CreateDrawingSettings(OitTag, rendering, camera, lights, SortingCriteria.RenderQueue);
            var receivers = new RendererListParams(rendering.cullResults, receiver, filtering);
            var actual = new RendererListParams(rendering.cullResults, realOit, filtering);
            var output = frameData.GetOrCreate<ReceiverFrame>();
            output.first = AddLayer(graph, opaque, graph.CreateRendererList(receivers), TextureHandle.nullHandle);
            output.second = AddLayer(graph, opaque, graph.CreateRendererList(receivers), output.first);
            output.revealage = AddActualOit(graph, activeDepth, graph.CreateRendererList(actual));
        }

        static TextureHandle AddLayer(RenderGraph graph, TextureHandle opaque, RendererListHandle list, TextureHandle previous)
        {
            bool peel = previous.IsValid();
            var raster = opaque.GetDescriptor(graph);
            string label = peel ? "P3c OIT candidate layer 2" : "P3c OIT candidate layer 1";
            var dataTex = graph.CreateTexture(MakeColor(raster, Format, label, Color.clear));
            var depth = graph.CreateTexture(new TextureDesc(raster.width, raster.height)
                { depthBufferBits = DepthBits.Depth32, clearBuffer = true, name = label + " Depth32" });
            using var builder = graph.AddRasterRenderPass<DrawData>(label, out var data);
            data.opaque = opaque;
            data.previous = previous;
            data.peel = peel;
            data.list = list;
            builder.UseTexture(opaque, AccessFlags.Read);
            if (peel) builder.UseTexture(previous, AccessFlags.Read);
            builder.UseRendererList(list);
            builder.SetRenderAttachment(dataTex, 0, AccessFlags.Write);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.Write);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (DrawData pass, RasterGraphContext context) =>
            {
                SetOit(context.cmd);
                context.cmd.SetGlobalTexture(OpaqueId, pass.opaque);
                if (pass.peel) context.cmd.SetGlobalTexture(PreviousId, pass.previous);
                context.cmd.SetGlobalInt(PeelId, pass.peel ? 1 : 0);
                context.cmd.DrawRendererList(pass.list);
            });
            return dataTex;
        }

        static TextureHandle AddActualOit(RenderGraph graph, TextureHandle depth, RendererListHandle list)
        {
            var raster = depth.GetDescriptor(graph);
            var accumulation = graph.CreateTexture(MakeColor(raster, GraphicsFormat.R16G16B16A16_SFloat, "P3c actual OIT accumulation", Color.clear));
            var revealage = graph.CreateTexture(MakeColor(raster, GraphicsFormat.R16_SFloat, "P3c actual OIT revealage", Color.white));
            using var builder = graph.AddRasterRenderPass<DrawData>("P3c actual Cloth HoOIT pass reference", out var data);
            data.list = list;
            builder.UseRendererList(list);
            builder.SetRenderAttachment(accumulation, 0, AccessFlags.Write);
            builder.SetRenderAttachment(revealage, 1, AccessFlags.Write);
            builder.SetRenderAttachmentDepth(depth, AccessFlags.Read);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (DrawData pass, RasterGraphContext context) =>
            {
                SetOit(context.cmd);
                context.cmd.DrawRendererList(pass.list);
            });
            return revealage;
        }

        static TextureDesc MakeColor(TextureDesc raster, GraphicsFormat format, string name, Color clear) =>
            new(raster.width, raster.height) { name = name, colorFormat = format, clearBuffer = true, clearColor = clear, filterMode = FilterMode.Point };

        static void SetOit(RasterCommandBuffer commands)
        {
            commands.SetGlobalFloat(ActiveId, 1);
            commands.SetGlobalFloat(ThresholdId, .12f);
            commands.SetGlobalFloat(WeightId, 1);
            commands.SetGlobalVector(QueueId, new Vector4(Queues.lowerBound, Queues.upperBound, 0, 0));
        }
    }

    sealed class ReadReceivers : ScriptableRenderPass
    {
        static readonly int FirstId = Shader.PropertyToID("_HoClothProbeFirst");
        static readonly int SecondId = Shader.PropertyToID("_HoClothProbeSecond");
        static readonly int RevealId = Shader.PropertyToID("_HoClothProbeRevealage");
        static readonly int ProbeId = Shader.PropertyToID("_HoClothProbe");
        static readonly int ActiveId = Shader.PropertyToID("_HoOITActive");
        readonly Material material;
        readonly Vector4 probe;

        sealed class ReadData
        {
            public TextureHandle first, second, revealage;
            public Material material;
            public Vector4 probe;
        }

        public ReadReceivers(Material material, Vector4 probe)
        {
            this.material = material;
            this.probe = probe;
            renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var resources = frameData.Get<UniversalResourceData>();
            var layers = frameData.Get<ReceiverFrame>();
            using var builder = graph.AddRasterRenderPass<ReadData>("P3c Cloth receiver report", out var data);
            data.first = layers.first;
            data.second = layers.second;
            data.revealage = layers.revealage;
            data.material = material;
            data.probe = probe;
            builder.UseTexture(data.first, AccessFlags.Read);
            builder.UseTexture(data.second, AccessFlags.Read);
            builder.UseTexture(data.revealage, AccessFlags.Read);
            builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.WriteAll);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (ReadData pass, RasterGraphContext context) =>
            {
                var properties = context.renderGraphPool.GetTempMaterialPropertyBlock();
                properties.SetTexture(FirstId, (Texture)pass.first);
                properties.SetTexture(SecondId, (Texture)pass.second);
                properties.SetTexture(RevealId, (Texture)pass.revealage);
                properties.SetVector(ProbeId, pass.probe);
                CoreUtils.DrawFullScreen(context.cmd, pass.material, properties);
                context.cmd.SetGlobalFloat(ActiveId, 0);
            });
        }
    }
}

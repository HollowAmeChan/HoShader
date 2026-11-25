using System;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Mode = HoShader.HairURP.Editor.HairShaderGUI.SurfaceMode;

public static class HairMotionMetaSmoke
{
    private const int Size = 33;
    private static readonly Color Sentinel = new Color(0.42f, 0.35f, 0.31f, 1);

    public static void Run()
    {
        ShaderUtil.allowAsyncCompilation = false;
        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<HairMotionFixtureFeature>();
        rendererData.rendererFeatures.Add(feature);
        GraphicsSettings.defaultRenderPipeline = UniversalRenderPipelineAsset.Create(rendererData);
        QualitySettings.renderPipeline = GraphicsSettings.defaultRenderPipeline;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader");
        Require(shader != null && shader.isSupported, "shader");
        var material = new Material(shader);
        material.SetFloat("_Cull", 0);
        material.SetColor("_BaseColor", new Color(0.4f, 0.6f, 0.8f, 1));
        var map = new Texture2D(2, 1, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        map.SetPixels32(new[] { new Color32(128, 255, 64, 64), new Color32(64, 128, 255, 192) });
        map.Apply();
        material.SetTexture("_BaseMap", map);

        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        var subject = new GameObject("Hair Motion and Meta subject");
        subject.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = subject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.motionVectorGenerationMode = MotionVectorGenerationMode.Object;

        var camera = new GameObject("Motion and Meta camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.orthographic = true;
        camera.orthographicSize = 1.25f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.depthTextureMode = DepthTextureMode.MotionVectors;

        (Color left, Color right) ReadMeta()
        {
            using var cmd = new CommandBuffer();
            var output = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            output.Create();
            cmd.SetRenderTarget(output);
            cmd.ClearRenderTarget(true, true, Sentinel);
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            cmd.SetGlobalVector("unity_MetaVertexControl", Vector4.zero);
            cmd.SetGlobalVector("unity_MetaFragmentControl", new Vector4(1, 0, 0, 0));
            cmd.SetGlobalFloat("unity_OneOverOutputBoost", 1);
            cmd.SetGlobalFloat("unity_MaxOutputValue", 1);
            int pass = material.FindPass("Meta");
            Require(pass >= 0, "Meta pass");
            ShaderUtil.CompilePass(material, pass, true);
            cmd.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass);
            Graphics.ExecuteCommandBuffer(cmd);
            var result = Read(output);
            UnityEngine.Object.DestroyImmediate(output);
            return result;
        }

        (Color left, Color right) ReadMotion(float previousClipSpaceX)
        {
            var color = new RenderTexture(new RenderTextureDescriptor(Size, Size, GraphicsFormat.R32G32B32A32_SFloat, GraphicsFormat.None));
            var depth = new RenderTexture(new RenderTextureDescriptor(Size, Size, GraphicsFormat.None, GraphicsFormat.D32_SFloat));
            var destination = new RenderTexture(Size, Size, 24);
            Require(color.Create() && depth.Create() && destination.Create(), "motion targets");
            using var pass = new HairMotionFixtureFeature.CapturePass(color, depth, previousClipSpaceX);
            feature.Capture = pass;
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = destination });
            var result = Read(color);
            feature.Capture = null;
            UnityEngine.Object.DestroyImmediate(destination);
            return result;
        }

        HairShaderGUI.SetSurfaceMode(material, Mode.Opaque);
        var metaOpaque = ReadMeta();
        MatchRgb(metaOpaque.left, new Color(0.4f * 128/255, 0.6f, 0.8f * 64/255), "Meta opaque left albedo");
        MatchRgb(metaOpaque.right, new Color(0.4f * 64/255, 0.6f * 128/255, 0.8f), "Meta opaque right albedo");

        const float clipDeltaX = -0.4f;
        var staticMotion = ReadMotion(0);
        var cameraShift = ReadMotion(clipDeltaX);
        Debug.Log($"HAIR_MOTION_PROBE static={staticMotion} shifted={cameraShift}");
        Require(Mathf.Abs(staticMotion.right.r) < 0.01f && Mathf.Abs(staticMotion.right.g) < 0.01f, "static rigid motion");
        Require(Mathf.Abs(cameraShift.right.r - 0.2f) < 0.01f && Mathf.Abs(cameraShift.right.g) < 0.01f, "camera previous/current projection motion");

        HairShaderGUI.SetSurfaceMode(material, Mode.Cutout);
        var metaCutout = ReadMeta();
        var motionCutout = ReadMotion(clipDeltaX);
        MatchRgb(metaCutout.left, Sentinel, "Meta cutout hole");
        MatchRgb(metaCutout.right, metaOpaque.right, "Meta cutout retained albedo");
        Require(Mathf.Abs(motionCutout.left.r - Sentinel.r) < 0.01f && Mathf.Abs(motionCutout.right.r - 0.2f) < 0.01f,
            "MotionVectors cutout " + motionCutout);
        Require(!ShaderUtil.ShaderHasError(shader), "Hair.shader compiled");
        Debug.Log($"HAIR_MOTION_META_GPU_OK {SystemInfo.graphicsDeviceType} meta={metaOpaque}/{metaCutout} motion={staticMotion}/{cameraShift}/{motionCutout}");
    }

    private static (Color left, Color right) Read(RenderTexture target)
    {
        var read = AsyncGPUReadback.Request(target);
        read.WaitForCompletion();
        Require(!read.hasError, "GPU readback");
        var pixels = read.GetData<Color>();
        return (pixels[16 * Size + 10], pixels[16 * Size + 22]);
    }

    private static void MatchRgb(Color actual, Color expected, string what)
    {
        Require(Mathf.Abs(actual.r - expected.r) < 0.004f && Mathf.Abs(actual.g - expected.g) < 0.004f
            && Mathf.Abs(actual.b - expected.b) < 0.004f, what + " got " + actual.ToString("F5"));
    }

    private static void Require(bool condition, string what)
    {
        if (!condition)
            throw new InvalidOperationException("Hair Motion/Meta: " + what);
    }
}

public sealed class HairMotionFixtureFeature : ScriptableRendererFeature
{
    public CapturePass Capture;
    public override void Create() { }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData data)
    {
        if (Capture != null)
            renderer.EnqueuePass(Capture);
    }

    public sealed class CapturePass : ScriptableRenderPass, IDisposable
    {
        private readonly RTHandle color;
        private readonly RTHandle depth;
        private readonly float previousClipSpaceX;

        public CapturePass(RenderTexture color, RenderTexture depth, float previousClipSpaceX)
        {
            this.color = RTHandles.Alloc(color, transferOwnership: true);
            this.depth = RTHandles.Alloc(depth, transferOwnership: true);
            this.previousClipSpaceX = previousClipSpaceX;
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var data = frame.Get<UniversalRenderingData>();
            var camera = frame.Get<UniversalCameraData>().camera;
            var sorting = new SortingSettings(camera) { criteria = SortingCriteria.CommonOpaque };
            var drawing = new DrawingSettings(new ShaderTagId("MotionVectors"), sorting)
            {
                perObjectData = PerObjectData.MotionVectors,
                enableInstancing = true
            };
            var filtering = new FilteringSettings(RenderQueueRange.opaque) { forceAllMotionVectorObjects = true };
            using var builder = graph.AddRasterRenderPass<PassData>("Hair Motion fixture", out var pass);
            pass.renderers = graph.CreateRendererList(new RendererListParams(data.cullResults, drawing, filtering));
            pass.current = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;
            pass.previous = Matrix4x4.Translate(new Vector3(previousClipSpaceX, 0, 0)) * pass.current;
            builder.UseRendererList(pass.renderers);
            builder.SetRenderAttachment(graph.ImportTexture(color), 0, AccessFlags.WriteAll);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth), AccessFlags.WriteAll);
            builder.AllowPassCulling(false);
            builder.AllowGlobalStateModification(true);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext ctx) =>
            {
                ctx.cmd.ClearRenderTarget(RTClearFlags.All, new Color(0.42f, 0.35f, 0.31f, 1), 1, 0);
                ctx.cmd.SetGlobalMatrix(Shader.PropertyToID("_NonJitteredViewProjMatrix"), data.current);
                ctx.cmd.SetGlobalMatrix(Shader.PropertyToID("_PrevViewProjMatrix"), data.previous);
                ctx.cmd.DrawRendererList(data.renderers);
            });
        }

        public void Dispose()
        {
            RTHandles.Release(color);
            RTHandles.Release(depth);
        }

        private sealed class PassData
        {
            public RendererListHandle renderers;
            public Matrix4x4 current, previous;
        }
    }
}

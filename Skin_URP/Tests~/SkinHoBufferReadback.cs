using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class SkinHoBufferReadback
{
    private const int Size = 32;
    private const int Center = Size * (Size / 2) + Size / 2;
    private const uint Owner = 0xABCD;
    private const string MsaaKeyword = "_HO_OBJECT_BUFFER_MSAA";
    private const string SelectionKeyword = "_HO_OBJECT_BUFFER_SELECTION";

    public static void Run()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader");
        Require(shader != null && shader.isSupported, "Skin.shader");
        var material = new Material(shader);
        material.SetFloat("_Cull", 0);
        material.SetFloat("_Smoothness", 0.5f);
        material.SetFloat("_HoSurfaceThickness", 0.5f);
        material.SetFloat("_HoSSSProfileId", 17);
        material.SetFloat("_HoSurfaceMaterialClassId", 42);
        material.SetFloat("_HoTesionEnabled", 1);
        material.SetVector("_HoTesionMaps", new Vector4(1, 1, 0, 0));
        material.SetTexture("_HoTesionStretchBaseColor", Texture2D.whiteTexture);
        material.SetTexture("_HoTesionCompressionBaseColor", Texture2D.whiteTexture);
        material.SetColor("_HoTesionStretchColor", Color.red);
        material.SetColor("_HoTesionCompressionColor", Color.blue);
        var obj = new GameObject("Skin buffer fixture");
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1,-1), new Vector3(-1,1), new Vector3(1,1), new Vector3(1,-1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            tangents = new[] { new Vector4(1,0,0,1), new Vector4(1,0,0,1),
                new Vector4(1,0,0,1), new Vector4(1,0,0,1) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        var renderer = obj.AddComponent<MeshRenderer>();
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        renderer.sharedMaterial = material;

        var cameraObject = new GameObject("Skin buffer camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -3);
        camera.fieldOfView = 45;
        camera.nearClipPlane = 0.1f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.enabled = false;
        var oldPipeline = GraphicsSettings.defaultRenderPipeline;
        var oldQualityPipeline = QualitySettings.renderPipeline;
        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        var feature = ScriptableObject.CreateInstance<SkinBufferValidationFeature>();
        rendererData.rendererFeatures.Add(feature);
        var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        var textures = new List<RenderTexture>();
        RenderTexture Target(GraphicsFormat format)
        {
            var rt = new RenderTexture(new RenderTextureDescriptor(Size, Size, format,
                format == GraphicsFormat.None ? GraphicsFormat.D32_SFloat : GraphicsFormat.None));
            Require(rt.Create(), "create " + format);
            textures.Add(rt);
            return rt;
        }

        RenderTexture depth = Target(GraphicsFormat.None);
        var destination = new RenderTexture(Size, Size, 24);
        destination.Create();
        textures.Add(destination);

        void Render(string mode, params RenderTexture[] targets)
        {
            feature.Capture = new SkinBufferValidationFeature.CapturePass(mode, depth, targets);
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = destination });
            }
            finally
            {
                feature.Capture.Dispose();
                feature.Capture = null;
            }
        }

        bool oldSelection = Shader.IsKeywordEnabled(SelectionKeyword);
        bool oldMsaa = Shader.IsKeywordEnabled(MsaaKeyword);
        try
        {
            var geometry = Target(GraphicsFormat.R16G16B16A16_SFloat);
            Render("HoGeometryBuffer", geometry);
            var geometryRead = Read(geometry).GetData<ushort>();
            var rgba = new Vector4(Mathf.HalfToFloat(geometryRead[Center*4]), Mathf.HalfToFloat(geometryRead[Center*4+1]),
                Mathf.HalfToFloat(geometryRead[Center*4+2]), Mathf.HalfToFloat(geometryRead[Center*4+3]));
            Require(Mathf.Abs(rgba.x - 0.5f) < 0.006f && Mathf.Abs(rgba.y - 0.5f) < 0.006f && Mathf.Abs(rgba.z - 0.5f) > 0.494f,
                "GeometryBuffer packed normal " + rgba.ToString("F6"));
            Require(Mathf.Abs(rgba.w - 3) < 0.01f, "GeometryBuffer linear eye depth " + rgba);

            var id0 = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var id1 = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var coverage = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var selection = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var sampleId = Target(GraphicsFormat.R16_UNorm);
            Shader.EnableKeyword(SelectionKeyword);
            Shader.DisableKeyword(MsaaKeyword);
            renderer.SetShaderUserValue(0);
            Render("HoObjectBuffer", id0, id1, coverage, selection);
            Require(ColorAt(id0).r == 64, "ObjectBuffer unregistered background " + ColorAt(id0));

            renderer.SetShaderUserValue(Owner);
            Render("HoObjectBuffer", id0, id1, coverage, selection);
            RequireColor(id0, new Color32(0xAB, 0xCD, 0, 0), "ObjectBuffer owner bytes");
            RequireColor(id1, new Color32(0, 0, 0, 0), "ObjectBuffer secondary IDs");
            RequireColor(coverage, new Color32(255, 0, 0, 0), "ObjectBuffer coverage");
            RequireColor(selection, new Color32(0, 0, 0, 0), "ObjectBuffer selection");

            Shader.EnableKeyword(MsaaKeyword);
            Render("HoObjectBuffer", sampleId, selection);
            ushort sample = Read(sampleId).GetData<ushort>()[Center];
            Require(sample == Owner, "ObjectBuffer R16_UNorm owner " + sample);
            RequireColor(selection, new Color32(0, 0, 0, 0), "ObjectBuffer MSAA selection target slot");

            var surfaceColor = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var surfaceNormal = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var surfaceMaterial = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var surfaceReflect = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var surfaceClass = Target(GraphicsFormat.R8G8B8A8_UNorm);
            var surfaceGeometry = Target(GraphicsFormat.R16G16B16A16_SFloat);
            var surfaceEmission = Target(GraphicsFormat.R8G8B8A8_UNorm);
            Render("HoGeometrySurfaceUnified", surfaceColor, surfaceNormal, surfaceMaterial, surfaceReflect,
                surfaceClass, surfaceEmission, surfaceGeometry);
            RequireColor(surfaceColor, new Color32(255, 255, 255, 255), "Combined surface diffuse");
            RequireCloseColor(surfaceMaterial, new Color32(128, 0, 128, 255), "Combined surface roughness and thinness");
            RequireColor(surfaceClass, new Color32(17, 0, 0, 42), "Combined surface profile and class");
            using var tensionEntries = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 3, 16);
            using var tensionValues = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 8, 16);
            tensionEntries.SetData(new[] { new TensionEntry(), new TensionEntry { count = 4, valid = 1 },
                new TensionEntry { offset = 4, count = 4, valid = 1 } });
            tensionValues.SetData(Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4)
                .Concat(Enumerable.Repeat(new Vector4(0, 1, 0, 1), 4)).ToArray());
            Shader.SetGlobalBuffer("_HoGDTensionEntries", tensionEntries);
            Shader.SetGlobalBuffer("_HoGDTensionValues", tensionValues);
            Shader.SetGlobalInt("_HoGDTensionEntryCount", 3);
            var tensionKeyword = new LocalKeyword(shader, "_HO_GD_TENSION");
            material.SetKeyword(tensionKeyword, true);
            ShaderUtil.CompilePass(material, material.FindPass("HoGeometrySurfaceUnified"), true);
            Shader.SetGlobalFloat("_HoGDTensionAvailable", 1);
            void RenderSurface() => Render("HoGeometrySurfaceUnified", surfaceColor, surfaceNormal, surfaceMaterial,
                surfaceReflect, surfaceClass, surfaceEmission, surfaceGeometry);
            try
            {
                renderer.SetShaderUserValue((1u << 16) | Owner);
                RenderSurface();
                RequireColor(surfaceColor, new Color32(255, 0, 0, 255), "Tension stretch slot");
                renderer.SetShaderUserValue((2u << 16) | Owner);
                RenderSurface();
                RequireColor(surfaceColor, new Color32(0, 0, 255, 255), "Tension compression slot");
                Shader.SetGlobalFloat("_HoGDTensionAvailable", 0);
                RenderSurface();
                RequireColor(surfaceColor, new Color32(255, 255, 255, 255), "Tension unavailable fallback");
            }
            finally
            {
                Shader.SetGlobalFloat("_HoGDTensionAvailable", 0);
                material.SetKeyword(tensionKeyword, false);
            }
            Color32 packedSurface = ColorAt(surfaceReflect);
            Require(packedSurface.g == 0xAB && packedSurface.b == 0xCD, "Combined surface owner bytes " + packedSurface);
            RequireColor(surfaceEmission, new Color32(0, 0, 0, 255), "Combined surface written marker");
            Debug.Log("SKIN_HO_BUFFER_GPU_OK " + SystemInfo.graphicsDeviceType + " normal/depth=" + rgba + " owner=" + sample);
        }
        finally
        {
            SetKeyword(SelectionKeyword, oldSelection);
            SetKeyword(MsaaKeyword, oldMsaa);
            GraphicsSettings.defaultRenderPipeline = oldPipeline;
            QualitySettings.renderPipeline = oldQualityPipeline;
            foreach (RenderTexture rt in textures)
                Object.DestroyImmediate(rt);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(obj);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(feature);
            Object.DestroyImmediate(rendererData);
        }
    }

    private static AsyncGPUReadbackRequest Read(RenderTexture target)
    {
        AsyncGPUReadbackRequest req = AsyncGPUReadback.Request(target);
        req.WaitForCompletion();
        Require(!req.hasError, "readback " + target.graphicsFormat);
        return req;
    }

    private static Color32 ColorAt(RenderTexture target) => Read(target).GetData<Color32>()[Center];

    private static void RequireColor(RenderTexture target, Color32 expected, string name)
    {
        Color32 actual = ColorAt(target);
        Require(actual.Equals(expected), name + " expected=" + expected + " actual=" + actual);
    }

    private static void RequireCloseColor(RenderTexture target, Color32 expected, string name)
    {
        Color32 actual = ColorAt(target);
        Require(Math.Abs(actual.r - expected.r) <= 1 && Math.Abs(actual.g - expected.g) <= 1
            && Math.Abs(actual.b - expected.b) <= 1 && Math.Abs(actual.a - expected.a) <= 1,
            name + " expected=" + expected + " actual=" + actual);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TensionEntry
    {
        public uint offset;
        public uint count;
        public uint valid;
        public uint reserved;
    }

    private static void SetKeyword(string keyword, bool enabled)
    {
        if (enabled) Shader.EnableKeyword(keyword);
        else Shader.DisableKeyword(keyword);
    }

    private static void Require(bool condition, string what)
    {
        if (!condition)
            throw new InvalidOperationException(what);
    }
}

public sealed class SkinBufferValidationFeature : ScriptableRendererFeature
{
    public CapturePass Capture;

    public override void Create() { }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (Capture != null)
            renderer.EnqueuePass(Capture);
    }

    public sealed class CapturePass : ScriptableRenderPass, IDisposable
    {
        private readonly ShaderTagId mode;
        private readonly RTHandle depth;
        private readonly RTHandle[] targets;

        public CapturePass(string mode, RenderTexture depth, RenderTexture[] targets)
        {
            this.mode = new ShaderTagId(mode);
            this.depth = RTHandles.Alloc(depth);
            this.targets = targets.Select(target => RTHandles.Alloc(target)).ToArray();
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var rendering = frameData.Get<UniversalRenderingData>();
            var camera = frameData.Get<UniversalCameraData>();
            var light = frameData.Get<UniversalLightData>();
            var settings = RenderingUtils.CreateDrawingSettings(mode, rendering, camera, light, SortingCriteria.CommonOpaque);
            var filter = new FilteringSettings(RenderQueueRange.opaque);
            using var builder = graph.AddRasterRenderPass<PassData>(mode.name, out var pass);
            pass.renderers = graph.CreateRendererList(new RendererListParams(rendering.cullResults, settings, filter));
            builder.UseRendererList(pass.renderers);
            for (int i = 0; i < targets.Length; ++i)
                builder.SetRenderAttachment(graph.ImportTexture(targets[i]), i, AccessFlags.WriteAll);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth), AccessFlags.WriteAll);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext ctx) =>
            {
                ctx.cmd.ClearRenderTarget(RTClearFlags.All, new Color(0.25f, 0.25f, 0.25f, 0.25f), 1.0f, 0);
                ctx.cmd.DrawRendererList(data.renderers);
            });
        }

        public void Dispose()
        {
            RTHandles.Release(depth);
            foreach (RTHandle target in targets)
                RTHandles.Release(target);
        }

        private sealed class PassData
        {
            public RendererListHandle renderers;
        }
    }
}

using System;
using System.Runtime.InteropServices;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy this file to Assets/Editor in a Linear test project with Skin_URP installed.
public static class EyeRenderChecks
{
    private const string ShaderPath = "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Eye.shader";
    private const float LeftAo = 0.75f;
    private const float RightAo = 0.25f;
    private const float LeftCoverage = 0.04f;
    private const float RightCoverage = 0.5f;
    private const float Tolerance = 0.004f;
    private const int ImageSize = 48;

    public static void Run()
    {
        Require(Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
            && QualitySettings.activeColorSpace == ColorSpace.Linear, "Use an isolated Linear batch project with a graphics device.");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        Require(shader != null && shader.name == "Ho/Skin/URP/Eye" && shader.isSupported, "Eye package shader is available.");
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            using var fixture = new Fixture(shader);
            CheckMaterialStates(fixture.Eye);
            CheckTransparentScreenShadowVariants(fixture.Eye);
            CheckPixels(fixture);
            CheckHoCapture(fixture);
            Require(!ShaderUtil.ShaderHasError(shader), "Eye shader has no errors after the real camera draws.");
            Debug.Log("EYE_RENDER_CHECKS_OK " + SystemInfo.graphicsDeviceType);
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = previousAsync;
        }
    }

    private static void CheckMaterialStates(Material eye)
    {
        Require(eye.FindPass("Forward") >= 0 && eye.FindPass("HO_CHARACTER_CAPTURE") >= 0,
            "Eye has Forward and Ho character capture passes.");
        eye.SetFloat("_QueueOffset", 4f);
        eye.SetFloat("_AlphaToCoverage", 1f);
        eye.SetFloat("_TransparentZWrite", 1f);
        eye.SetFloat("_CastShadows", 1f);

        SetMode(eye, 0);
        ExpectState(eye, RenderQueue.Geometry, "Opaque", BlendMode.Zero, 1f, 0f);
        ExpectSolidPasses(eye, true);

        SetMode(eye, 1);
        ExpectState(eye, RenderQueue.AlphaTest, "TransparentCutout", BlendMode.Zero, 1f, 1f);
        ExpectSolidPasses(eye, true);
        eye.SetFloat("_AlphaToCoverage", 0f);
        eye.SetFloat("_CastShadows", 0f);
        EyeShaderGUI.SyncMaterial(eye);
        Require(eye.GetFloat("_AlphaToMask") == 0f && !eye.GetShaderPassEnabled("ShadowCaster"),
            "Cutout independently disables alpha-to-coverage and shadow casting.");

        eye.SetFloat("_AlphaToCoverage", 1f);
        eye.SetFloat("_CastShadows", 1f);
        SetMode(eye, 2);
        ExpectState(eye, RenderQueue.Transparent, "Transparent", BlendMode.OneMinusSrcAlpha, 1f, 0f);
        ExpectSolidPasses(eye, false);
        Require(eye.GetShaderPassEnabled("UniversalForwardOnly") && eye.GetShaderPassEnabled("HoCharacterCapture"),
            "Transparent Eye retains its Forward and character capture paths.");
        eye.SetFloat("_TransparentZWrite", 0f);
        EyeShaderGUI.SyncMaterial(eye);
        ExpectState(eye, RenderQueue.Transparent, "Transparent", BlendMode.OneMinusSrcAlpha, 0f, 0f);

        eye.SetFloat("_QueueOffset", 0f);
        eye.SetFloat("_AlphaToCoverage", 0f);
        SetMode(eye, 0);
        Require(!eye.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT"), "Returning to Opaque clears the transparent keyword.");
    }

    private static void CheckTransparentScreenShadowVariants(Material eye)
    {
        const string screenShadows = "_MAIN_LIGHT_SHADOWS_SCREEN";
        const string transparent = "_SURFACE_TYPE_TRANSPARENT";
        Shader shader = eye.shader;
        LocalKeyword screenKeyword = shader.keywordSpace.FindKeyword(screenShadows);
        LocalKeyword transparentKeyword = shader.keywordSpace.FindKeyword(transparent);
        Require(screenKeyword.isValid && transparentKeyword.isValid, "The native screen and local transparent keywords exist.");

        SetMode(eye, 2);
        int subshader = ShaderUtil.GetShaderData(shader).ActiveSubshaderIndex;
        Require(subshader >= 0 && eye.IsKeywordEnabled(transparentKeyword), "Transparent selects its native shadow variant.");
        eye.SetKeyword(screenKeyword, true);
        try
        {
            foreach (string name in new[] { "Forward", "HO_CHARACTER_CAPTURE" })
            {
                int index = eye.FindPass(name);
                Require(index >= 0, "Eye pass " + name);
                var pass = new PassIdentifier((uint)subshader, (uint)index);
                Require(ShaderUtil.PassHasKeyword(shader, pass, screenKeyword)
                    && ShaderUtil.PassHasKeyword(shader, pass, transparentKeyword),
                    name + " declares both keywords for the transparent atlas fallback.");
                ShaderUtil.CompilePass(eye, index, true);
                Require(ShaderUtil.IsPassCompiled(eye, index) && !ShaderUtil.ShaderHasError(shader),
                    name + " compiles with screen shadows and the transparent keyword.");
            }
        }
        finally
        {
            eye.SetKeyword(screenKeyword, false);
            SetMode(eye, 0);
        }
        Debug.Log("EYE_TRANSPARENT_SCREEN_SHADOW_VARIANTS_OK " + SystemInfo.graphicsDeviceType);
    }

    private static void ExpectState(Material eye, RenderQueue queue, string renderType, BlendMode destinationBlend,
        float zWrite, float alphaToMask)
    {
        Require(eye.renderQueue == (int)queue + 4 && eye.GetTag("RenderType", false) == renderType
            && eye.GetFloat("_DstBlend") == (float)destinationBlend
            && eye.GetFloat("_ZWrite") == zWrite && eye.GetFloat("_AlphaToMask") == alphaToMask
            && eye.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") == (queue == RenderQueue.Transparent),
            $"{renderType} synchronizes its queue, blend, depth and alpha-to-coverage state.");
    }

    private static void ExpectSolidPasses(Material eye, bool enabled)
    {
        foreach (var pass in new[] { "ShadowCaster", "DepthOnly", "DepthNormalsOnly", "HoGeometryBuffer",
                     "HoObjectBuffer", "HoSurfaceBuffer" })
            Require(eye.GetShaderPassEnabled(pass) == enabled, $"{pass} enabled is {enabled} in the selected mode.");
    }

    private static void CheckPixels(Fixture fixture)
    {
        Material eye = fixture.Eye;
        fixture.Near.enabled = false;
        Pixels background = fixture.Render();
        fixture.Near.enabled = true;
        Pixels opaque = fixture.Render();
        Require(opaque.Left.r > background.Left.r + 0.24f, "An opaque Eye visibly shades the left pixel even with low coverage R.");
        RequireSame(opaque.Left, opaque.Right, "Opaque uses solid coverage and independently samples the default AO input.");
        Require(Mathf.Abs(opaque.Left.a - 1f) <= Tolerance, "Opaque output covers the pixel.");

        eye.SetTexture("_OcclusionMap", fixture.AoMap);
        Pixels ao = fixture.Render();
        RequireSame(ao.Left, ScaleRgb(opaque.Left, LeftAo), "AO Map R drives RGB ambient response on the left.");
        RequireSame(ao.Right, ScaleRgb(opaque.Right, RightAo), "AO Map R drives RGB ambient response on the right.");

        eye.SetFloat("_Cutoff", 0.4f);
        SetMode(eye, 1);
        Pixels baseCutout = fixture.Render();
        RequireSame(baseCutout.Left, ao.Left, "Default Eye cutout samples Base Map alpha.");
        RequireSame(baseCutout.Right, background.Right, "Default Eye cutout clips low Base Map alpha.");

        SetMode(eye, 2);
        eye.SetColor("_BaseColor", new Color(1, 1, 1, 0.5f));
        Pixels baseTransparent = fixture.Render();
        RequireSame(baseTransparent.Left, Color.Lerp(background.Left, ao.Left, LeftAo * 0.5f),
            "Default Eye transparency combines Base Map alpha with Base Color alpha.");
        RequireSame(baseTransparent.Right, Color.Lerp(background.Right, ao.Right, RightAo * 0.5f),
            "Default Eye transparency reads the right texel's Base Map alpha.");
        eye.SetColor("_BaseColor", Color.white);

        eye.SetFloat("_AlphaSource", 1f);
        SetMode(eye, 1);
        Pixels cutout = fixture.Render();
        RequireSame(cutout.Left, background.Left, "Cutout discards low coverage R despite high Base Map alpha.");
        RequireSame(cutout.Right, ao.Right, "Cutout keeps high coverage R despite low Base Map alpha.");

        SetMode(eye, 2);
        eye.SetFloat("_TransparentAlphaFloor", 0.001f);
        Pixels transparent = fixture.Render();
        RequireSame(transparent.Left, Color.Lerp(background.Left, ao.Left, LeftCoverage), "Transparent uses coverage R and premultiplied blending on the left.");
        RequireSame(transparent.Right, Color.Lerp(background.Right, ao.Right, RightCoverage), "Transparent uses coverage R and premultiplied blending on the right.");
        eye.SetFloat("_TransparentAlphaFloor", 0.075f);
        Pixels floored = fixture.Render();
        RequireSame(floored.Left, background.Left, "A nonzero coverage below the transparency floor leaves a hole.");
        RequireSame(floored.Right, transparent.Right, "The floor preserves the covered eye pixel.");

        fixture.Far.enabled = true;
        fixture.Near.enabled = false;
        Pixels farAlone = fixture.Render();
        Require(farAlone.Right.b > floored.Right.b + 0.15f, "The farther eye layer is visually distinct.");
        fixture.Near.enabled = true;
        Pixels noDepth = fixture.Render();
        RequireSame(noDepth.Left, farAlone.Left, "The later far layer reaches the near transparent hole.");
        RequireSame(noDepth.Right, farAlone.Right, "The later far layer can cover a near eye with depth write off.");

        eye.SetFloat("_TransparentZWrite", 1f);
        EyeShaderGUI.SyncMaterial(eye);
        Pixels withDepth = fixture.Render();
        RequireSame(withDepth.Left, farAlone.Left, "A clipped transparent fragment leaves the depth hole open.");
        RequireSame(withDepth.Right, floored.Right, "Transparent Forward depth prevents the later far layer through covered pixels.");
        Debug.Log($"EYE_FORWARD_PIXEL_CHECKS {SystemInfo.graphicsDeviceType} opaque={opaque.Left} "
            + $"AO left={ao.Left} right={ao.Right} cutout={cutout.Left}/{cutout.Right} "
            + $"premul={transparent.Right} depth={noDepth.Right}/{withDepth.Right}");
    }

    [StructLayout(LayoutKind.Explicit, Size = 64)]
    private struct CapturePart
    {
        [FieldOffset(0)] public uint id;
        [FieldOffset(8)] public uint tags;
    }

    [StructLayout(LayoutKind.Explicit, Size = 16)]
    private struct CaptureGroup
    {
        [FieldOffset(4)] public uint slotCount;
    }

    private static void CheckHoCapture(Fixture fixture)
    {
        const uint group = 0x34u;
        const uint eyeOwner = (group << 8) | 1u;
        const uint faceOwner = (group << 8) | 2u;
        const float captureOpacity = 0.8f;
        const string captureOpacityProperty = "_HoCharacterCaptureOpacity";
        var material = fixture.Eye;
        Require(material.HasProperty(captureOpacityProperty) && material.GetFloat(captureOpacityProperty) == 1f,
            "Eye capture defaults to full independent opacity.");

        fixture.Near.enabled = true;
        fixture.Far.enabled = false;
        SetMode(material, 0);
        Color shaded = fixture.Render().Right;
        material.SetFloat("_TransparentZWrite", 0f);
        material.SetFloat(captureOpacityProperty, captureOpacity);
        SetMode(material, 2);

        var parts = new[] { default(CapturePart), new CapturePart { id = eyeOwner, tags = 8u },
            new CapturePart { id = faceOwner, tags = 2u } };
        var groups = new CaptureGroup[256];
        groups[group].slotCount = (uint)parts.Length;
        using var partBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, parts.Length, 64);
        using var groupBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Structured, groups.Length, 16);
        partBuffer.SetData(parts);
        groupBuffer.SetData(groups);

        // GeometryData high bits must not become part of the OB owner lookup.
        fixture.Near.SetShaderUserValue(0xBEEF0000u | eyeOwner);
        var eye = fixture.RenderCapture(2f, partBuffer, groupBuffer);
        RequireSame(eye.Color, new Color(shaded.r * captureOpacity, shaded.g * captureOpacity,
            shaded.b * captureOpacity, captureOpacity), "Eye capture opacity is independent of display coverage 0.5.");
        RequireSame(eye.Aux, new Color(captureOpacity, 3f * captureOpacity,
            group / 255f * captureOpacity, captureOpacity), "Eye aux stores premultiplied coverage, eye depth and group.");
        var wrongMode = fixture.RenderCapture(1f, partBuffer, groupBuffer);
        RequireSame(wrongMode.Color, Color.clear, "Eye tag cannot contribute to Face capture.");
        RequireSame(wrongMode.Aux, Color.clear, "An unmatched tag leaves aux clear.");

        fixture.Near.SetShaderUserValue(faceOwner);
        var face = fixture.RenderCapture(1f, partBuffer, groupBuffer);
        RequireSame(face.Color, new Color(shaded.r, shaded.g, shaded.b, 1f), "Face capture stores full shaded RGB and alpha one.");
        RequireSame(face.Aux, Color.clear, "Face capture leaves Eye aux clear.");

        fixture.Near.SetShaderUserValue(eyeOwner);
        fixture.Far.SetShaderUserValue(eyeOwner);
        fixture.Far.enabled = true;
        fixture.Near.enabled = false;
        var farOnly = fixture.RenderCapture(2f, partBuffer, groupBuffer);
        RequireSame(farOnly.Aux, new Color(1f, 3.2f, group / 255f, 1f), "The later far Eye can reach the private capture by itself.");
        fixture.Near.enabled = true;
        var layered = fixture.RenderCapture(2f, partBuffer, groupBuffer);
        RequireSame(layered.Color, eye.Color, "Capture writes private depth even with transparent Forward ZWrite off.");
        RequireSame(layered.Aux, eye.Aux, "Private capture depth rejects the later far Eye packet.");
        Debug.Log($"EYE_CAPTURE_GPU_OK eye={eye.Color}/{eye.Aux} face={face.Color}/{face.Aux} layered={layered.Color}/{layered.Aux}");
    }

    private static void SetMode(Material material, int mode)
    {
        material.SetFloat("_SurfaceMode", mode);
        EyeShaderGUI.SyncMaterial(material);
    }

    private static Color ScaleRgb(Color color, float weight) => new Color(color.r * weight, color.g * weight, color.b * weight, color.a);

    private static void RequireSame(Color actual, Color expected, string check)
    {
        float delta = Mathf.Max(Mathf.Abs(actual.r - expected.r), Mathf.Abs(actual.g - expected.g),
            Mathf.Abs(actual.b - expected.b), Mathf.Abs(actual.a - expected.a));
        Require(delta <= Tolerance, $"{check} Expected {expected}, received {actual}, max delta {delta}.");
    }

    private static void Require(bool condition, string check)
    {
        if (!condition)
            throw new InvalidOperationException("Eye graphics check: " + check);
    }

    private readonly struct Pixels
    {
        public readonly Color Left;
        public readonly Color Right;

        public Pixels(Color left, Color right)
        {
            Left = left;
            Right = right;
        }
    }

    private sealed class Fixture : IDisposable
    {
        public readonly Material Eye;
        public readonly MeshRenderer Near;
        public readonly MeshRenderer Far;

        private readonly UniversalRendererData renderer;
        private readonly EyeRenderCaptureFeature captureFeature;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly RenderPipelineAsset previousDefault = GraphicsSettings.defaultRenderPipeline;
        private readonly RenderPipelineAsset previousQuality = QualitySettings.renderPipeline;
        private readonly Camera camera;
        private readonly Material farMaterial;
        private readonly Texture2D baseMap;
        private readonly Texture2D coverageMap;
        public Texture2D AoMap { get; }
        private readonly RenderTexture target;
        private readonly RenderTexture captureColor;
        private readonly RenderTexture captureAux;
        private readonly RenderTexture captureDepth;
        private readonly Texture2D readback;

        public Fixture(Shader shader)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            renderer.renderingMode = RenderingMode.Forward;
            captureFeature = ScriptableObject.CreateInstance<EyeRenderCaptureFeature>();
            renderer.rendererFeatures.Add(captureFeature);
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            RenderSettings.fog = false;

            Eye = new Material(shader);
            Eye.SetFloat("_Cull", (float)CullMode.Off);
            Eye.SetFloat("_EnvironmentDiffuse", 1f);
            Eye.SetFloat("_EnvironmentReflection", 0f);
            Eye.SetFloat("_MainLightStrength", 0f);
            Eye.SetFloat("_SpecularStrength", 0f);
            Eye.SetTexture("_OcclusionMap", Texture2D.whiteTexture);
            AoMap = CreateTwoTexelMap(new Color(LeftAo, 0f, 0f, 1f), new Color(RightAo, 0f, 0f, 1f));
            baseMap = CreateTwoTexelMap(new Color(0.75f, 0.45f, 0.3f, LeftAo), new Color(0.75f, 0.45f, 0.3f, RightAo));
            coverageMap = CreateTwoTexelMap(new Color(LeftCoverage, 1f, 1f, 1f), new Color(RightCoverage, 0f, 0f, 0f));
            Eye.SetTexture("_BaseMap", baseMap);
            Eye.SetTexture("_CoverageMap", coverageMap);
            Near = CreateQuad("Near eye", Eye, 0f);

            farMaterial = new Material(Eye);
            farMaterial.SetTexture("_BaseMap", Texture2D.whiteTexture);
            farMaterial.SetTexture("_CoverageMap", Texture2D.whiteTexture);
            farMaterial.SetColor("_BaseColor", new Color(0.18f, 0.65f, 0.95f, 1f));
            farMaterial.SetFloat("_QueueOffset", 20f);
            SetMode(farMaterial, 2);
            Far = CreateQuad("Later far eye", farMaterial, 0.2f);
            Far.enabled = false;

            camera = new GameObject("Eye graphics camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.transform.position = new Vector3(0f, 0f, -3f);
            camera.orthographic = true;
            camera.orthographicSize = 0.49f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.08f, 0.16f, 0.32f, 1f);
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            target = CreateTarget(24, RenderTextureFormat.ARGBFloat);
            captureColor = CreateTarget(0, RenderTextureFormat.ARGBFloat);
            captureAux = CreateTarget(0, RenderTextureFormat.ARGBFloat);
            captureDepth = CreateTarget(24, RenderTextureFormat.Depth);
            readback = new Texture2D(ImageSize, ImageSize, TextureFormat.RGBAFloat, false, true);
        }

        private static RenderTexture CreateTarget(int depthBits, RenderTextureFormat format)
        {
            var result = new RenderTexture(ImageSize, ImageSize, depthBits, format, RenderTextureReadWrite.Linear);
            Require(result.Create(), "Create render target " + format + ".");
            return result;
        }

        private static MeshRenderer CreateQuad(string name, Material material, float z)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.transform.position = new Vector3(0f, 0f, z);
            var meshRenderer = quad.GetComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = material;
            meshRenderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(Color.white);
            var block = new MaterialPropertyBlock();
            block.CopySHCoefficientArraysFrom(new[] { ambient });
            meshRenderer.SetPropertyBlock(block);
            return meshRenderer;
        }

        private static Texture2D CreateTwoTexelMap(Color left, Color right)
        {
            var texture = new Texture2D(2, 1, TextureFormat.RGBAFloat, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(new[] { left, right });
            texture.Apply(false);
            return texture;
        }

        public Pixels Render()
        {
            Submit();
            return Read(target);
        }

        public (Color Color, Color Aux) RenderCapture(float mode, GraphicsBuffer parts, GraphicsBuffer groups)
        {
            using var capture = new EyeRenderCaptureFeature.CapturePass(mode, parts, groups, captureColor, captureAux, captureDepth);
            captureFeature.ActiveCapture = capture;
            try
            {
                Submit();
                return (Read(captureColor).Right, Read(captureAux).Right);
            }
            finally
            {
                captureFeature.ActiveCapture = null;
            }
        }

        private void Submit()
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "URP camera render request is supported.");
            RenderPipeline.SubmitRenderRequest(camera, request);
        }

        private Pixels Read(RenderTexture source)
        {
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = source;
                readback.ReadPixels(new Rect(0f, 0f, ImageSize, ImageSize), 0, 0, false);
                return new Pixels(readback.GetPixel(ImageSize / 4, ImageSize / 2), readback.GetPixel(ImageSize * 3 / 4, ImageSize / 2));
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        public void Dispose()
        {
            GraphicsSettings.defaultRenderPipeline = previousDefault;
            QualitySettings.renderPipeline = previousQuality;
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(Far.gameObject);
            Object.DestroyImmediate(Near.gameObject);
            Object.DestroyImmediate(farMaterial);
            Object.DestroyImmediate(Eye);
            Object.DestroyImmediate(baseMap);
            Object.DestroyImmediate(coverageMap);
            Object.DestroyImmediate(AoMap);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(captureDepth);
            Object.DestroyImmediate(captureAux);
            Object.DestroyImmediate(captureColor);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(captureFeature);
            Object.DestroyImmediate(renderer);
        }
    }
}

public sealed class EyeRenderCaptureFeature : ScriptableRendererFeature
{
    public CapturePass ActiveCapture;

    public override void Create() { }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (ActiveCapture != null)
            renderer.EnqueuePass(ActiveCapture);
    }

    public sealed class CapturePass : ScriptableRenderPass, IDisposable
    {
        private static readonly ShaderTagId CaptureMode = new ShaderTagId("HoCharacterCapture");
        private static readonly int Mode = Shader.PropertyToID("_HoCharacterCaptureMode");
        private static readonly int PartCount = Shader.PropertyToID("_HoObjectBufferPartCount");
        private static readonly int Parts = Shader.PropertyToID("_HoObjectBufferEntries");
        private static readonly int Groups = Shader.PropertyToID("_HoObjectBufferGroups");

        private readonly float mode;
        private readonly GraphicsBuffer parts;
        private readonly GraphicsBuffer groups;
        private readonly RTHandle color;
        private readonly RTHandle aux;
        private readonly RTHandle depth;

        public CapturePass(float mode, GraphicsBuffer parts, GraphicsBuffer groups,
            RenderTexture color, RenderTexture aux, RenderTexture depth)
        {
            this.mode = mode;
            this.parts = parts;
            this.groups = groups;
            this.color = RTHandles.Alloc(color);
            this.aux = RTHandles.Alloc(aux);
            this.depth = RTHandles.Alloc(depth);
            renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var rendering = frameData.Get<UniversalRenderingData>();
            var camera = frameData.Get<UniversalCameraData>();
            var light = frameData.Get<UniversalLightData>();
            var settings = RenderingUtils.CreateDrawingSettings(CaptureMode, rendering, camera, light, SortingCriteria.CommonTransparent);
            var filter = new FilteringSettings(RenderQueueRange.transparent);
            using var builder = graph.AddRasterRenderPass<PassData>("Eye capture regression", out var pass);
            pass.mode = mode;
            pass.partCount = parts.count;
            pass.parts = graph.ImportBuffer(parts);
            pass.groups = graph.ImportBuffer(groups);
            pass.renderers = graph.CreateRendererList(new RendererListParams(rendering.cullResults, settings, filter));
            builder.UseBuffer(pass.parts, AccessFlags.Read);
            builder.UseBuffer(pass.groups, AccessFlags.Read);
            builder.UseRendererList(pass.renderers);
            builder.SetRenderAttachment(graph.ImportTexture(color), 0, AccessFlags.WriteAll);
            builder.SetRenderAttachment(graph.ImportTexture(aux), 1, AccessFlags.WriteAll);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth), AccessFlags.WriteAll);
            builder.AllowGlobalStateModification(true);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
            {
                context.cmd.ClearRenderTarget(RTClearFlags.All, Color.clear, 1.0f, 0);
                context.cmd.SetGlobalFloat(Mode, data.mode);
                context.cmd.SetGlobalFloat(PartCount, data.partCount);
                context.cmd.SetGlobalBuffer(Parts, data.parts);
                context.cmd.SetGlobalBuffer(Groups, data.groups);
                context.cmd.DrawRendererList(data.renderers);
                context.cmd.SetGlobalFloat(Mode, 0f);
                context.cmd.SetGlobalFloat(PartCount, 0f);
            });
        }

        public void Dispose()
        {
            RTHandles.Release(color);
            RTHandles.Release(aux);
            RTHandles.Release(depth);
        }

        private sealed class PassData
        {
            public float mode;
            public int partCount;
            public BufferHandle parts;
            public BufferHandle groups;
            public RendererListHandle renderers;
        }
    }
}

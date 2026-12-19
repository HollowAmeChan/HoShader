using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HoShader.SkinStylizedURP.Editor;
using HoUrpExtension.Shadows;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HoEyeScreenShadowChecks
{
    private const int Size = 128;
    private static readonly int PacketId = Shader.PropertyToID("_HoEyePacketProbeTexture");
    private const string DecodeShader = @"Shader ""Hidden/HoTests/EyePacketDecode""
    {
        SubShader
        {
            Pass
            {
                ZTest Always ZWrite Off Cull Off
                HLSLPROGRAM
                #pragma target 4.5
                #pragma vertex Vert
                #pragma fragment Frag
                Texture2D<uint2> _HoEyePacketProbeTexture;
                float4 Vert(uint vertex : SV_VertexID) : SV_POSITION
                {
                    float2 corner = float2((vertex << 1) & 2u, vertex & 2u);
                    return float4(corner * 2.0 - 1.0, 0.0, 1.0);
                }
                float4 Frag(float4 position : SV_POSITION) : SV_Target
                {
                    uint2 packet = _HoEyePacketProbeTexture.Load(int3((int2)position.xy, 0));
                    return float4(asfloat(packet.x), (float)(packet.y & 65535u), (float)(packet.y >> 16u), 1.0);
                }
                ENDHLSL
            }
        }
    }";

    [Serializable] private sealed class Report
    {
        public string api, error;
        public bool passed;
        public float directionalChange, directionalRestore, zWriteDifference, localChange, mainLocalDifference;
        public PunctualWitness anonymousSpot, anonymousPoint;
    }

    [Serializable] private sealed class PunctualWitness
    {
        public SurfaceWitness fullSurface, disabledSurface;
        public float fullDarkening, noCastDifference, disabledModeDifference, disabledLightDifference;
    }

    [Serializable] private sealed class SurfaceWitness
    {
        public int coveredPixels, clearPixels, nonZeroOwners, malformedPixels, additionalSlots;
        public int minimumCoverage = 65535;
        public int maximumCoverage;
        public bool rawCopied, readbackValid;
    }

    public static void Run()
    {
        string directory = Environment.GetEnvironmentVariable("HO_SHADOWS_EYE_OUTPUT");
        if (!Directory.Exists(directory) || File.Exists(Path.Combine(directory, "eye-screen-shadow.json")))
            throw new InvalidOperationException("Use a fresh isolated output directory.");
        var report = new Report { api = SystemInfo.graphicsDeviceType.ToString() };
        bool async = ShaderUtil.allowAsyncCompilation;
        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Verify(report, directory);
            report.passed = true;
        }
        catch (Exception error)
        {
            report.error = error.ToString();
            throw;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = async;
            File.WriteAllText(Path.Combine(directory, "eye-screen-shadow.json"), JsonUtility.ToJson(report, true));
        }
        Debug.Log("HO_TRANSPARENT_EYE_SCREEN_SHADOW_OK");
    }

    private static void Verify(Report report, string directory)
    {
        var objects = new List<Object>();
        T Keep<T>(T item) where T : Object { objects.Add(item); return item; }
        var renderer = Keep(ScriptableObject.CreateInstance<UniversalRendererData>());
        var feature = Keep(ScriptableObject.CreateInstance<HoShadowsRendererFeature>());
        var shadowProfile = Keep(ScriptableObject.CreateInstance<VolumeProfile>());
        var shadowVolume = Keep(new GameObject("Ho Shadows controls")).AddComponent<Volume>();
        shadowVolume.isGlobal = true;
        shadowVolume.sharedProfile = shadowProfile;
        var switches = shadowProfile.Add<HoShadowsVolume>();
        switches.enable.Override(true);
        switches.regularShadows.Override(true);
        switches.transparentEyeShadows.Override(false);
        var probe = Keep(ScriptableObject.CreateInstance<SurfaceProbe>());
        renderer.renderingMode = RenderingMode.Forward;
        renderer.copyDepthMode = CopyDepthMode.AfterOpaques;
        renderer.shadowTransparentReceive = true;
        renderer.rendererFeatures.Add(feature);
        renderer.rendererFeatures.Add(probe);
        var pipeline = Keep(UniversalRenderPipelineAsset.Create(renderer));
        pipeline.supportsCameraDepthTexture = true;
        pipeline.msaaSampleCount = 1;
        pipeline.shadowDistance = 18;
        var options = new SerializedObject(pipeline);
        options.FindProperty("m_MainLightShadowsSupported").boolValue = true;
        options.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        options.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
        options.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 1024;
        options.ApplyModifiedPropertiesWithoutUndo();

        var originalGraphics = GraphicsSettings.defaultRenderPipeline;
        var originalQuality = QualitySettings.renderPipeline;
        var originalSun = RenderSettings.sun;
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            var root = Keep(new GameObject("Eye transparent screen shadows"));
            var mat = Keep(new Material(Shader.Find("Ho/Skin/URP/Eye")));
            mat.SetFloat("_SurfaceMode", 2);
            mat.SetFloat("_UseShadow", 1);
            mat.SetFloat("_ShadowMode", 0);
            mat.SetFloat("_ReceiveShadows", 1);
            mat.SetFloat("_UseEnvironmentLighting", 0);
            mat.SetFloat("_UseSpecular", 0);
            mat.SetFloat("_TransparentZWrite", 0);
            mat.SetColor("_BaseColor", new Color(1, 1, 1, .75f));
            mat.SetColor("_ShadowTint", new Color(.08f, .08f, .08f, 1));
            mat.SetFloat("_HoRPShadowMode", 1);
            EyeMaterialUtility.SyncMaterial(mat);
            var lit = Keep(new Material(Shader.Find("Universal Render Pipeline/Lit")));
            var eye = Primitive(root.transform, PrimitiveType.Quad, Vector3.zero, new Vector3(3, 3, 1), mat, ShadowCastingMode.Off);
            eye.SetShaderUserValue((31u << 8) | 9u);
            Primitive(root.transform, PrimitiveType.Cube, new Vector3(-.4f, 0, -1.5f), new Vector3(.65f, 1.3f, .22f), lit, ShadowCastingMode.ShadowsOnly);

            var sun = MakeLight(root.transform, LightType.Directional, Vector3.zero);
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(.18f, .22f, 1));
            RenderSettings.sun = sun;
            var spot = MakeLight(root.transform, LightType.Spot, new Vector3(-.55f, .1f, -3.5f));
            spot.spotAngle = 100;
            spot.intensity = 5;
            spot.enabled = false;

            var camera = new GameObject("Eye witness camera").AddComponent<Camera>();
            camera.transform.SetParent(root.transform);
            camera.transform.position = new Vector3(0, 0, -6);
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 1.2f;
            camera.nearClipPlane = .25f;
            camera.farClipPlane = 22;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowMSAA = false;
            probe.camera = camera;

            var cameraTarget = Keep(new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
            var readback = Keep(new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true));
            Color[] Snapshot(string name, SurfaceWitness surface = null)
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = cameraTarget };
                if (surface == null) RenderPipeline.SubmitRenderRequest(camera, request);
                probe.witness = surface;
                try
                {
                    RenderPipeline.SubmitRenderRequest(camera, request);
                    if (surface != null && surface.rawCopied) ReadSurface(probe.target.rt, surface);
                }
                finally { probe.witness = null; }
                RenderTexture selected = RenderTexture.active;
                try
                {
                    RenderTexture.active = cameraTarget;
                    readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    readback.Apply(false);
                    File.WriteAllBytes(Path.Combine(directory, name + ".exr"), readback.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                    return readback.GetPixels();
                }
                finally { RenderTexture.active = selected; }
            }

            Color[] noProduct = Snapshot("directional-no-product");
            switches.transparentEyeShadows.Override(true);
            Color[] withProduct = Snapshot("directional-main");
            report.directionalChange = Maximum(noProduct, withProduct);
            mat.SetFloat("_TransparentZWrite", 1);
            EyeMaterialUtility.SyncMaterial(mat);
            report.zWriteDifference = Maximum(withProduct, Snapshot("directional-write-depth"));
            sun.shadows = LightShadows.None;
            report.directionalRestore = Maximum(noProduct, Snapshot("directional-no-cast"));

            sun.enabled = false;
            RenderSettings.sun = null;
            spot.enabled = true;
            Color[] mainLocal = Snapshot("spot-main");
            mat.SetFloat("_HoRPShadowMode", 2);
            Color[] fullLocal = Snapshot("spot-full");
            report.localChange = Maximum(mainLocal, fullLocal);
            spot.shadows = LightShadows.None;
            report.mainLocalDifference = Maximum(mainLocal, Snapshot("spot-full-no-cast"));
            Debug.Log($"P3 Eye directional={report.directionalChange}, zWrite={report.zWriteDifference}, restore={report.directionalRestore}, punctual={report.localChange}, noPunctual={report.mainLocalDifference}");

            Require(report.directionalChange > .025f && report.directionalRestore < .002f, "The Eye uses its own direction shadow and clears the previous light result.");
            Require(report.zWriteDifference < .002f, "The Eye receiver remains stable when the final draw starts writing depth.");
            Require(report.localChange > .025f && report.mainLocalDifference < .002f, "Only Full uses the transparent punctual shadow result.");

            spot.enabled = false;
            eye.SetShaderUserValue(0);
            // Leave uncovered pixels at the viewport edges to distinguish a clear layer from covered owner zero.
            eye.transform.localScale = new Vector3(1.9f, 1.9f, 1);
            mat.SetFloat("_TransparentZWrite", 0);
            EyeMaterialUtility.SyncMaterial(mat);
            var decoder = Keep(ShaderUtil.CreateShaderAsset(DecodeShader));
            Require(decoder != null, "Need the integer receiver packet decode shader.");
            decoder.hideFlags = HideFlags.HideAndDontSave;
            probe.material = Keep(new Material(decoder) { hideFlags = HideFlags.HideAndDontSave });
            const GraphicsFormat readbackFormat = GraphicsFormat.R32G32B32A32_SFloat;
            var raw = Keep(new RenderTexture(new RenderTextureDescriptor(Size, Size, readbackFormat, 0)));
            Require(raw.Create() && raw.graphicsFormat == readbackFormat,
                "Need a float target for the exact owner and coverage decode.");
            probe.target = RTHandles.Alloc(raw);
            var point = MakeLight(root.transform, LightType.Point, spot.transform.position);
            point.intensity = spot.intensity;
            point.enabled = false;

            void CheckAnonymousPunctual(Light light, string label, PunctualWitness result)
            {
                light.enabled = true;
                light.shadows = LightShadows.Hard;
                mat.SetFloat("_HoRPShadowMode", 1);
                Color[] main = Snapshot(label + "-main");
                mat.SetFloat("_HoRPShadowMode", 2);
                Color[] full = Snapshot(label + "-full", result.fullSurface);
                result.fullDarkening = MaximumDarkening(main, full);

                // Disable immediately after the native shadow product so a stale slot cannot go unnoticed.
                light.enabled = false;
                Color[] disabledFull = Snapshot(label + "-full-disabled", result.disabledSurface);
                mat.SetFloat("_HoRPShadowMode", 1);
                result.disabledModeDifference = Maximum(disabledFull, Snapshot(label + "-main-disabled"));
                result.disabledLightDifference = Maximum(main, disabledFull);

                light.shadows = LightShadows.None;
                light.enabled = true;
                mat.SetFloat("_HoRPShadowMode", 2);
                result.noCastDifference = Maximum(main, Snapshot(label + "-full-no-cast"));
                light.enabled = false;

                Require(eye.GetShaderUserValue() == 0u, label + " must leave the actual renderer owner at zero.");
                CheckSurface(result.fullSurface, 1, label + " enabled");
                CheckSurface(result.disabledSurface, 0, label + " disabled");
                Require(result.fullDarkening > .025f && result.noCastDifference < .002f,
                    label + " must darken the anonymous Eye only in Full with a native shadow.");
                Require(result.disabledModeDifference < .002f && result.disabledLightDifference > .025f,
                    label + " must stop illuminating and leave Main and Full equal when disabled.");
            }

            report.anonymousSpot = new PunctualWitness { fullSurface = new SurfaceWitness(), disabledSurface = new SurfaceWitness() };
            CheckAnonymousPunctual(spot, "anonymous-spot", report.anonymousSpot);
            report.anonymousPoint = new PunctualWitness { fullSurface = new SurfaceWitness(), disabledSurface = new SurfaceWitness() };
            CheckAnonymousPunctual(point, "anonymous-point", report.anonymousPoint);
            Require(!ShaderUtil.ShaderHasError(mat.shader), "Eye shader compile diagnostic.");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = originalGraphics;
            QualitySettings.renderPipeline = originalQuality;
            RenderSettings.sun = originalSun;
            probe.target?.Release();
            for (int index = objects.Count - 1; index >= 0; index--) Object.DestroyImmediate(objects[index]);
        }
    }

    private static void CheckSurface(SurfaceWitness witness, int expectedSlots, string label)
    {
        Require(witness.readbackValid, label + " needs a valid depth, owner and coverage decode from the integer receiver layer.");
        Require(witness.coveredPixels > Size * Size / 4 && witness.clearPixels > Size * Size / 8,
            label + " must include Eye coverage and the cleared area outside it.");
        Require(witness.nonZeroOwners == 0 && witness.malformedPixels == 0,
            label + " must leave the low 16 owner bits at zero and clear the uncovered layer.");
        Require(witness.minimumCoverage >= 49149 && witness.maximumCoverage <= 49153,
            label + " must store the Eye's 0.75 coverage in the high 16 bits.");
        Require(witness.additionalSlots == expectedSlots, label + " must match this camera's native additional slot count.");
    }

    private static void ReadSurface(RenderTexture target, SurfaceWitness witness)
    {
        var request = AsyncGPUReadback.Request(target);
        request.WaitForCompletion();
        if (request.hasError) return;
        var values = request.GetData<Color>();
        if (values.Length != Size * Size) return;
        foreach (Color value in values)
        {
            int owner = Mathf.RoundToInt(value.g);
            int coverage = Mathf.RoundToInt(value.b);
            if (value.a != 1 || owner < 0 || owner > 65535 || coverage < 0 || coverage > 65535
                || value.g != owner || value.b != coverage) return;
            if (owner != 0) witness.nonZeroOwners++;
            if (coverage == 0)
            {
                witness.clearPixels++;
                if (value.r != 0) witness.malformedPixels++;
                continue;
            }
            witness.coveredPixels++;
            if (!(value.r > 0 && value.r <= 1)) witness.malformedPixels++;
            witness.minimumCoverage = Mathf.Min(witness.minimumCoverage, coverage);
            witness.maximumCoverage = Mathf.Max(witness.maximumCoverage, coverage);
        }
        witness.readbackValid = true;
    }

    private sealed class SurfaceProbe : ScriptableRendererFeature
    {
        public Camera camera;
        public SurfaceWitness witness;
        public RTHandle target;
        public Material material;
        private ProbePass pass;

        public override void Create() => pass = new ProbePass(this);

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (witness != null && renderingData.cameraData.camera == camera)
                renderer.EnqueuePass(pass);
        }

        private sealed class ProbePass : ScriptableRenderPass
        {
            // The raw layered surface is internal; keep test access here instead of exposing a production API.
            private static readonly Type SurfaceData = typeof(HoShadowsRendererFeature).Assembly
                .GetType("HoUrpExtension.Shadows.HoTransparentShadowSurfaceData", throwOnError: true);
            private static readonly MethodInfo ContainsSurface = typeof(ContextContainer).GetMethod("Contains").MakeGenericMethod(SurfaceData);
            private static readonly MethodInfo GetSurface = typeof(ContextContainer).GetMethod("Get").MakeGenericMethod(SurfaceData);
            private static readonly PropertyInfo FirstSurface = SurfaceData.GetProperty("First", BindingFlags.Instance | BindingFlags.NonPublic);
            private readonly SurfaceProbe owner;

            private sealed class PassData
            {
                public TextureHandle source;
                public Material material;
                public SurfaceWitness witness;
            }

            public ProbePass(SurfaceProbe owner)
            {
                this.owner = owner;
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
            {
                var witness = owner.witness;
                if (frameData.Contains<HoAdditionalShadowFrameData>())
                {
                    var additional = frameData.Get<HoAdditionalShadowFrameData>();
                    witness.additionalSlots = additional.Count;
                    if (additional.Count != 0)
                        Require(additional.CameraInstanceId == owner.camera.GetInstanceID() && additional.Visibility.IsValid(),
                            "The punctual product must belong to the current camera.");
                }
                if (!(bool)ContainsSurface.Invoke(frameData, null)) return;
                var source = (TextureHandle)FirstSurface.GetValue(GetSurface.Invoke(frameData, null));
                if (!source.IsValid()) return;
                var descriptor = source.GetDescriptor(graph);
                Require(descriptor.colorFormat == GraphicsFormat.R32G32_UInt && descriptor.width == Size && descriptor.height == Size,
                    "The Eye packet decoder expects the exact native receiver format and size.");
                using var builder = graph.AddRasterRenderPass<PassData>("Decode anonymous Eye surface bits", out var data);
                data.source = source;
                data.material = owner.material;
                data.witness = witness;
                builder.UseTexture(source, AccessFlags.Read);
                builder.SetRenderAttachment(graph.ImportTexture(owner.target), 0, AccessFlags.WriteAll);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (PassData pass, RasterGraphContext context) =>
                {
                    var properties = new MaterialPropertyBlock();
                    properties.SetTexture(PacketId, (Texture)pass.source);
                    context.cmd.DrawProcedural(Matrix4x4.identity, pass.material, 0, MeshTopology.Triangles, 3, 1, properties);
                    pass.witness.rawCopied = true;
                });
            }
        }
    }

    private static MeshRenderer Primitive(Transform parent, PrimitiveType kind, Vector3 position, Vector3 scale,
        Material material, ShadowCastingMode shadow)
    {
        var item = GameObject.CreatePrimitive(kind);
        item.transform.SetParent(parent);
        item.transform.position = position;
        item.transform.localScale = scale;
        var renderer = item.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = shadow;
        return renderer;
    }

    private static Light MakeLight(Transform parent, LightType type, Vector3 position)
    {
        var light = new GameObject(type.ToString()).AddComponent<Light>();
        light.transform.SetParent(parent);
        light.transform.position = position;
        light.type = type;
        light.shadows = LightShadows.Hard;
        light.shadowStrength = 1;
        light.shadowBias = .012f;
        light.shadowNormalBias = 0;
        light.range = 12;
        return light;
    }

    private static float Maximum(Color[] a, Color[] b)
    {
        float maximum = 0;
        for (int index = 0; index < a.Length; index++)
        {
            Color difference = a[index] - b[index];
            maximum = Mathf.Max(maximum, Mathf.Abs(difference.r), Mathf.Abs(difference.g), Mathf.Abs(difference.b));
        }
        return maximum;
    }

    private static float MaximumDarkening(Color[] main, Color[] full)
    {
        float maximum = 0;
        for (int index = 0; index < main.Length; index++)
        {
            Color difference = main[index] - full[index];
            maximum = Mathf.Max(maximum, Mathf.Max(difference.r, Mathf.Max(difference.g, difference.b)));
        }
        return maximum;
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

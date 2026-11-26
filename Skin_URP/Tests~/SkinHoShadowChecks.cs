using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class SkinHoShadowChecks
{
    private const string ShaderPath = "Packages/com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader";
    private const string ShadowKeyword = "_SKIN_HO_CAST_SHADOWS";
    private const uint Receiver = 0x0101u;
    private const int ImageSize = 32;
    private const int AtlasSize = 8;
    private const int TileOrigin = 6;
    private const int TileSize = 2;
    private const float Tolerance = 0.004f;

    public static void Run() => RunChecks(false);

    public static void RunAo() => RunChecks(true);

    private static void RunChecks(bool aoOnly)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, "-skinHoShadowOutput");
        string output = index >= 0 && index + 1 < args.Length ? args[index + 1] : "SkinHoShadowChecks.json";
        var report = new Report
        {
            unity = Application.unityVersion,
            api = SystemInfo.graphicsDeviceType.ToString(),
            device = SystemInfo.graphicsDeviceName,
            shaderDependencyHash = AssetDatabase.GetAssetDependencyHash(ShaderPath).ToString()
        };
        bool previousAsync = ShaderUtil.allowAsyncCompilation;
        try
        {
            Require(Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null
                && QualitySettings.activeColorSpace == ColorSpace.Linear, "Use an isolated Linear batch project with a graphics device.");
            ShaderUtil.allowAsyncCompilation = false;
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            Require(shader != null && !ShaderUtil.ShaderHasError(shader), "The Skin production shader must compile.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (RenderingMode mode in new[] { RenderingMode.Forward, RenderingMode.ForwardPlus })
            {
                if (aoOnly)
                {
                    using var fixture = new Fixture(shader, mode, report);
                    CheckHoAmbientOcclusion(fixture);
                }
                else
                {
                    CheckRendering(shader, mode, report);
                }
            }
            Require(!ShaderUtil.ShaderHasError(shader), "There are no errors after rendering the Ho shadow variants.");
            report.passed = true;
            string marker = aoOnly ? "SKIN_HO_AO_CHECKS_OK " : "SKIN_HO_SHADOW_CHECKS_OK ";
            Debug.Log(marker + report.api + " captures=" + report.samples.Count);
        }
        catch (Exception error)
        {
            report.error = error.ToString();
            throw;
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = previousAsync;
            File.WriteAllText(Path.GetFullPath(output), JsonUtility.ToJson(report, true));
        }
    }

    private static void CheckRendering(Shader shader, RenderingMode mode, Report report)
    {
        using var fixture = new Fixture(shader, mode, report);
        float lit = fixture.Draw("main native");
        Require(lit > 0.25f, "The directional light must visibly light Skin.");

        fixture.Material.EnableKeyword(ShadowKeyword);
        RequireSame(fixture.Draw("main Ho unavailable"), lit, "Missing Ho resources leave main lighting unchanged.");
        PublishCharacterAtlas(fixture.Atlas);
        float shadowed = fixture.Draw("main matching character");
        Require(shadowed < lit * 0.35f, "A published atlas must darken the matching Skin receiver.");

        fixture.Renderer.SetShaderUserValue(0x0102u);
        RequireSame(fixture.Draw("main wrong receiver slot"), lit, "A different slot falls back to native lighting.");
        fixture.Renderer.SetShaderUserValue(0x0201u);
        RequireSame(fixture.Draw("main wrong receiver group"), lit, "A different group falls back to native lighting.");
        fixture.Renderer.SetShaderUserValue(0xBEEF0000u | Receiver);
        RequireSame(fixture.Draw("main matching low bits"), shadowed, "GeometryData bits must not change the receiver identity.");

        CheckCastResponseControls(fixture, lit, shadowed);

        fixture.Material.SetFloat("_ReceiveShadows", 0f);
        RequireSame(fixture.Draw("main receive zero"), lit, "ReceiveShadows zero restores native unshadowed light.");
        fixture.Material.SetFloat("_ReceiveShadows", 1f);
        fixture.Material.DisableKeyword(ShadowKeyword);
        RequireSame(fixture.Draw("main keyword disabled"), lit, "Disabled keyword ignores live Ho data.");

        Shader.SetGlobalFloat("_HoCSActive", 0f);
        fixture.Material.SetFloat("_MainLightStrength", 0f);
        fixture.Additional.enabled = true;
        float additionalLit = fixture.Draw("spot native");
        Require(additionalLit > 0.05f, "The spot light must visibly light Skin through the additional-light loop.");
        fixture.Material.EnableKeyword(ShadowKeyword);
        RequireSame(fixture.Draw("spot Ho unavailable"), additionalLit, "Missing Ho resources leave spot lighting unchanged.");

        PublishSpotAtlas(fixture.ShadowCastAtlas);
        RequireSame(fixture.Draw("spot matched source index"), additionalLit * 0.35f,
            "The matching source index samples its packed tile and replaces native visibility with the Cast floor.");
        fixture.Material.SetFloat("_ReceiveShadows", 0.5f);
        RequireSame(fixture.Draw("spot receive half"), additionalLit * 0.675f, "ReceiveShadows blends the matched result once.");
        fixture.Material.SetFloat("_ReceiveShadows", 0f);
        RequireSame(fixture.Draw("spot receive zero"), additionalLit, "ReceiveShadows zero disables the matched spot shadow.");
        fixture.Material.SetFloat("_ReceiveShadows", 1f);

        CheckThreeBandAdditionalCast(fixture, additionalLit * 0.35f);

        PublishSpotMap(1);
        RequireSame(fixture.Draw("spot wrong source index"), additionalLit, "Unmatched URP light index preserves native visibility.");
        PublishSpotMap(0);
        fixture.Material.DisableKeyword(ShadowKeyword);
        RequireSame(fixture.Draw("spot keyword disabled"), additionalLit, "Disabled keyword ignores matching spot data.");

        if (mode == RenderingMode.ForwardPlus)
            CheckClusteredLights(fixture, additionalLit);
        CheckHoAmbientOcclusion(fixture);
    }

    private static void CheckCastResponseControls(Fixture fixture, float lit, float shadowed)
    {
        const string toggle = "_ReceiveCastShadows";
        const string mask = "_ShadowReceiveMask";
        Material material = fixture.Material;
        Texture2D zero = fixture.CreateScalarTexture(0f);
        Texture2D half = fixture.CreateScalarTexture(0.5f);
        Require(material.GetFloat(toggle) == 1f, "Cast reception is enabled by default for existing Skin materials.");

        material.SetTexture(mask, zero);
        RequireSame(fixture.Draw("cast response mask black"), lit, "Black receive mask removes cast shading from the native ramp.");
        material.SetTexture(mask, half);
        RequireSame(fixture.Draw("cast response mask half"), (lit + shadowed) * 0.5f,
            "Native cast visibility is weighted by the mask once.");
        material.SetTexture(mask, null);
        material.SetFloat(toggle, 0f);
        RequireSame(fixture.Draw("cast response disabled"), lit, "The Cast response toggle removes native ramp reception.");

        Require(material.GetFloat("_ShadowMode") == 0f && material.GetInt("_UseShadow") == 0,
            "Skin defaults to Native and ThreeBand retains the legacy off default.");
        material.SetFloat("_ShadowMode", 1f);
        RequireSame(fixture.Draw("three-band response off"), lit, "Turning off ThreeBand leaves the main diffuse unshaded.");
        material.SetInt("_UseShadow", 1);
        material.SetFloat("_ShadowBorder", 0.5f);
        material.SetFloat("_ShadowBlur", 1f);
        material.SetFloat("_ShadowReceive", 1f);
        material.SetColor("_ShadowColor", Color.black);
        material.SetColor("_Shadow2ndColor", Color.clear);
        material.SetColor("_ShadowBorderColor", Color.black);
        float layeredLit = fixture.Draw("three-band cast response disabled");
        material.SetFloat(toggle, 1f);
        float layeredShadow = fixture.Draw("three-band cast response white");
        Require(layeredShadow < layeredLit * 0.35f, "Layered response receives the same published main shadow.");
        material.SetTexture(mask, zero);
        RequireSame(fixture.Draw("three-band cast response black"), layeredLit, "Black mask removes band reception.");
        material.SetTexture(mask, half);
        RequireSame(fixture.Draw("three-band cast response half"), (layeredLit + layeredShadow) * 0.5f,
            "ThreeBand applies the receive mask exactly once.");

        material.SetTexture(mask, null);
        material.DisableKeyword(ShadowKeyword);
        RequireSame(fixture.Draw("three-band standalone cast on"), layeredShadow, "ThreeBand uses its own Ho source.");
        material.SetFloat(toggle, 0f);
        RequireSame(fixture.Draw("three-band standalone cast off"), layeredLit,
            "The Cast response toggle also disables the independent ThreeBand Ho source.");
        material.SetFloat(toggle, 1f);
        material.EnableKeyword(ShadowKeyword);

        material.SetColor("_Shadow2ndColor", Color.white);
        material.SetTexture("_Shadow2ndColorTex", Texture2D.whiteTexture);
        float noSecondReception = fixture.Draw("three-band second reception off");
        material.SetFloat("_Shadow2ndReceive", 1f);
        Require(fixture.Draw("three-band second reception on") > noSecondReception + 0.2f,
            "The second shade contribution has its own cast reception control.");

        material.SetFloat("_ShadowMode", 0f);
    }

    private static void CheckThreeBandAdditionalCast(Fixture fixture, float nativeShadowed)
    {
        Material material = fixture.Material;
        material.SetFloat("_ShadowMode", 1f);
        material.SetInt("_UseShadow", 0);
        RequireSame(fixture.Draw("three-band spot response off"), nativeShadowed,
            "With ThreeBand off, added lights retain their Native response.");

        material.SetInt("_UseShadow", 1);
        material.SetFloat("_ShadowBorder", 0.5f);
        material.SetFloat("_ShadowBlur", 1f);
        material.SetFloat("_ShadowReceive", 1f);
        material.SetColor("_ShadowColor", Color.black);
        material.SetColor("_Shadow2ndColor", Color.clear);
        material.SetColor("_ShadowBorderColor", Color.black);

        material.SetFloat("_ReceiveCastShadows", 0f);
        float lit = fixture.Draw("three-band spot cast off");
        material.SetFloat("_ReceiveCastShadows", 1f);
        float shadowed = fixture.Draw("three-band spot cast on");
        Require(shadowed < lit * 0.4f, "The first band receives the additional light's published cast shadow.");

        material.SetFloat("_ReceiveShadows", 0f);
        RequireSame(fixture.Draw("three-band spot ordinary receive off"), lit,
            "Global shadow reception zero restores the unoccluded ThreeBand spot response.");
        material.SetFloat("_ReceiveShadows", 1f);
        material.SetTexture("_ShadowReceiveMask", fixture.CreateScalarTexture(0.5f));
        RequireSame(fixture.Draw("three-band spot receive mask half"), (lit + shadowed) * 0.5f,
            "The additional light uses the shared mask exactly once.");
        material.SetTexture("_ShadowReceiveMask", null);

        material.SetColor("_Shadow2ndColor", Color.white);
        material.SetTexture("_Shadow2ndColorTex", Texture2D.whiteTexture);
        material.SetFloat("_Shadow2ndBorder", 0.7f);
        material.SetFloat("_Shadow2ndReceive", 0f);
        RequireSame(fixture.Draw("three-band spot second receive off"), shadowed,
            "The second band can independently opt out of the same light's cast shadow.");
        material.SetFloat("_Shadow2ndReceive", 1f);
        RequireSame(fixture.Draw("three-band spot second receive on"), lit,
            "The second band's shadow color appears when its cast reception is enabled.");

        material.SetFloat("_ShadowMode", 0f);
        material.SetInt("_UseShadow", 0);
    }

    private static void CheckClusteredLights(Fixture fixture, float spotLit)
    {
        var directional = fixture.AddSecondDirectional();
        float bothLit = fixture.Draw("clustered directional and spot native");
        Require(bothLit > spotLit + 0.15f, "The additional directional must visibly add to the clustered spot.");

        PublishSecondDirectionalAtlas(fixture.ShadowCastAtlas);
        fixture.Material.EnableKeyword(ShadowKeyword);
        RequireSame(fixture.Draw("clustered directional and spot matched"), bothLit * 0.35f,
            "Both light types must apply their Ho shadow through the same clustered loop.");
        SetVectorRow("_HoShadowCastAdditionalLightMap", 256, 1, new Vector4(1f, 0f, 0f, 0f));
        RequireSame(fixture.Draw("clustered directional unmapped"), bothLit - spotLit + spotLit * 0.35f,
            "Removing the first entry restores only the additional directional's native light.");
        directional.enabled = false;
        fixture.Material.DisableKeyword(ShadowKeyword);
    }

    private static void CheckHoAmbientOcclusion(Fixture fixture)
    {
        fixture.Additional.enabled = false;
        fixture.Material.SetFloat("_MainLightStrength", 0f);
        fixture.Material.SetFloat("_IndirectStrength", 1f);
        fixture.SetAmbientProbe();
        Shader.SetGlobalTexture("_HoAOTexture", fixture.CreateScalarTexture(0.25f));
        Shader.SetGlobalFloat("_HoAOAvailable", 0f);
        float indirect = fixture.Draw("Ho AO unavailable");
        Require(indirect > 0.15f, "The fixture must receive unoccluded ambient light.");

        Shader.SetGlobalFloat("_HoAOAvailable", 1f);
        RequireSame(fixture.Draw("Ho AO matched ambient"), indirect * 0.25f, "Ho AO attenuates indirect light.");
        fixture.Material.SetTexture("_RealtimeAOMask", fixture.CreateScalarTexture(0f));
        RequireSame(fixture.Draw("Ho AO black mask"), indirect, "A black realtime mask excludes Ho AO.");
        fixture.Material.SetTexture("_RealtimeAOMask", fixture.CreateScalarTexture(0.5f));
        fixture.Material.SetFloat("_RealtimeAOStrength", 0.5f);
        RequireSame(fixture.Draw("Ho AO weighted mask"), indirect * 0.8125f, "Mask and strength multiply the realtime influence once.");
        fixture.Material.SetFloat("_RealtimeAOStrength", 0f);
        fixture.Material.SetFloat("_RealtimeAOLevel", 1f);
        RequireSame(fixture.Draw("Ho AO disabled before remap"), indirect, "Zero strength is neutral even with a nonzero level.");
        fixture.Material.SetFloat("_RealtimeAOStrength", 1f);
        fixture.Material.SetTexture("_RealtimeAOMask", null);
        fixture.Material.SetFloat("_RealtimeAOLevel", 0f);
        fixture.Material.SetFloat("_RealtimeAOContrast", 2f);
        RequireSame(fixture.Draw("Ho AO center contrast"), 0f, "Realtime contrast is a gain about 0.5, not a power.");
        fixture.Material.SetFloat("_RealtimeAOContrast", 0f);
        fixture.Material.SetFloat("_RealtimeAOLevel", -0.1f);
        RequireSame(fixture.Draw("Ho AO identity contrast fallback"), indirect * 0.35f, "Nonpositive contrast is identity and negative level reduces occlusion.");
        Shader.SetGlobalFloat("_HoAOAvailable", 0f);
        fixture.Material.SetFloat("_RealtimeAOLevel", 1f);
        RequireSame(fixture.Draw("Ho AO unavailable with remap"), indirect, "Unavailable Ho AO is neutral before remapping.");
        fixture.Material.SetFloat("_RealtimeAOContrast", 1f);fixture.Material.SetFloat("_RealtimeAOLevel", 0f);
        Shader.SetGlobalFloat("_HoAOAvailable", 1f);
        fixture.Material.SetTexture("_RealtimeAOMask", fixture.CreateSplitMask());
        fixture.Material.SetTextureScale("_BaseMap", Vector2.zero);
        fixture.Material.SetTextureOffset("_BaseMap", new Vector2(0.25f, 0f));
        RequireSame(fixture.Draw("Ho AO base UV black region"), indirect, "Realtime mask follows BaseMap transformed UV.");
        fixture.Material.SetTextureOffset("_BaseMap", new Vector2(0.75f, 0f));
        RequireSame(fixture.Draw("Ho AO base UV white region"), indirect * 0.25f, "BaseMap offset selects the other realtime mask region.");
        fixture.Material.SetTextureScale("_BaseMap", Vector2.one);fixture.Material.SetTextureOffset("_BaseMap", Vector2.zero);
        fixture.Material.SetTexture("_RealtimeAOMask", null);
        fixture.Material.SetTexture("_OcclusionMap", fixture.CreateScalarTexture(0.5f));
        RequireSame(fixture.Draw("Ho AO with authored AO"), indirect * 0.25f, "The two AO sources combine by minimum.");
        Shader.SetGlobalFloat("_HoAOAvailable", 0f);
        RequireSame(fixture.Draw("authored AO without Ho"), indirect * 0.5f, "Unpublished Ho AO leaves material AO intact.");

        fixture.Material.SetFloat("_IndirectStrength", 0f);
        fixture.Material.SetFloat("_MainLightStrength", 1f);
        float direct = fixture.Draw("direct without Ho AO");
        Require(direct > 0.25f, "The main light must still illuminate the fixture.");
        Shader.SetGlobalFloat("_HoAOAvailable", 1f);
        RequireSame(fixture.Draw("direct with Ho AO"), direct, "Ho AO must not attenuate direct light.");
    }

    private static Matrix4x4 WorldToSlice()
    {
        return Matrix4x4.TRS(new Vector3(0.5f, 0.5f, 0.5f), Quaternion.identity, Vector3.one * 0.25f);
    }

    private static Vector4 PackedTile(float extra)
    {
        return new Vector4((float)TileOrigin / AtlasSize, (float)TileOrigin / AtlasSize,
            (float)TileSize / AtlasSize, extra);
    }

    private static void PublishCharacterAtlas(Texture2D atlas)
    {
        // Group and part 1 select published slice 0. All other table rows stay unassigned.
        SetVectorRow("_HoCSGroupSlices", 64, 0, new Vector4(0f, 1f, 0f, 0f));
        SetVectorRow("_HoCSPartMasks", 16 * 64, 0, new Vector4(0f, 1f, 0f, 0f));
        SetMatrixRow("_HoCSWorldToShadow", 16, WorldToSlice());
        SetMatrixRow("_HoCSWorldToBounds", 16, Matrix4x4.identity);
        SetVectorRow("_HoCSTileRects", 16, 0, new Vector4(0f, 0f, 1f, 1f));
        SetVectorRow("_HoCSParameters", 16, 0, new Vector4(0f, 1f, 1f, 0.125f));
        SetVectorRow("_HoCSDepthParameters", 16, 0, Vector4.one);
        Shader.SetGlobalVector("_HoCSAtlasSize", new Vector4(1f / AtlasSize, 1f / AtlasSize, AtlasSize, AtlasSize));
        Shader.SetGlobalVector("_HoCSPcssParams", Vector4.zero);
        Shader.SetGlobalVector("_HoCSPcssParams2", new Vector4(0f, 0f, 1f, 0f));
        Shader.SetGlobalTexture("_HoCSAtlas", atlas);
        Shader.SetGlobalInt("_HoCSCount", 1);
        Shader.SetGlobalFloat("_HoCSActive", 1f);
    }

    private static void PublishSpotAtlas(Texture2D atlas)
    {
        Matrix4x4 worldToSlice = WorldToSlice();
        for (int row = 0; row < 4; row++)
            SetVectorRow("_HoShadowCastWorldToShadowRow" + row, 128, 0, worldToSlice.GetRow(row));
        SetVectorRow("_HoShadowCastLightData0", 48, 0, new Vector4(1f, 0f, 1f, 1f));
        SetVectorRow("_HoShadowCastLightData1", 48, 0, new Vector4(0f, 0f, -2f, 8f));
        SetVectorRow("_HoShadowCastLightData2", 48, 0, new Vector4(0f, 0f, 1f, 0f));
        SetVectorRow("_HoShadowCastLightAttenuation", 48, 0, new Vector4(0f, 1f, 0f, 1f));
        SetVectorRow("_HoShadowCastLightColor", 48, 0, Vector4.zero);
        SetVectorRow("_HoShadowCastSliceData", 128, 0, PackedTile(0f));
        PublishSpotMap(0);
        Shader.SetGlobalVector("_HoShadowCastAtlasSize", new Vector4(AtlasSize, AtlasSize, 1f / AtlasSize, 1f / AtlasSize));
        Shader.SetGlobalVector("_HoShadowCastPcssParams", Vector4.zero);
        Shader.SetGlobalVector("_HoShadowCastPcssParams2", Vector4.zero);
        Shader.SetGlobalTexture("_HoShadowCastAtlas", atlas);
        Shader.SetGlobalInt("_HoShadowCastLightCount", 1);
        Shader.SetGlobalInt("_HoShadowCastSliceCount", 1);
        Shader.SetGlobalFloat("_HoShadowCastActive", 1f);
    }

    private static void PublishSpotMap(int index)
    {
        SetVectorRow("_HoShadowCastAdditionalLightMap", 256, index, new Vector4(1f, 0f, 0f, 0f));
    }

    private static void PublishSecondDirectionalAtlas(Texture2D atlas)
    {
        Matrix4x4 worldToSlice = WorldToSlice();
        for (int row = 0; row < 4; row++)
            SetVectorRow("_HoShadowCastSecondDirectionalWorldToShadowRow" + row, 16, 0, worldToSlice.GetRow(row));
        SetVectorRow("_HoShadowCastSecondDirectionalLightData", 4, 0, new Vector4(0f, 1f, 1f, 0f));
        SetVectorRow("_HoShadowCastSecondDirectionalSliceData", 16, 0, PackedTile(100f));
        var sourceMap = new Vector4[256];
        sourceMap[0].y = 1f;
        sourceMap[1].x = 1f;
        Shader.SetGlobalVectorArray("_HoShadowCastAdditionalLightMap", sourceMap);
        Shader.SetGlobalVector("_HoShadowCastSecondDirectionalParams", new Vector4(1f, 1f, 1f, 0f));
        Shader.SetGlobalVector("_HoShadowCastSecondDirectionalCameraPosition", new Vector4(0f, 0f, -4f, 0f));
        Shader.SetGlobalVector("_HoShadowCastSecondDirectionalPcssParams", Vector4.zero);
        Shader.SetGlobalVector("_HoShadowCastSecondDirectionalAtlasSize", new Vector4(AtlasSize, AtlasSize, 1f / AtlasSize, 1f / AtlasSize));
        Shader.SetGlobalTexture("_HoShadowCastSecondDirectionalAtlas", atlas);
    }

    private static void SetVectorRow(string property, int count, int index, Vector4 value)
    {
        var values = new Vector4[count];
        values[index] = value;
        Shader.SetGlobalVectorArray(property, values);
    }

    private static void SetMatrixRow(string property, int count, Matrix4x4 value)
    {
        var values = new Matrix4x4[count];
        values[0] = value;
        Shader.SetGlobalMatrixArray(property, values);
    }

    private static void RequireSame(float actual, float expected, string check)
    {
        Require(Mathf.Abs(actual - expected) <= Tolerance, $"{check} Expected {expected}, received {actual}.");
    }

    private static void Require(bool condition, string check)
    {
        if (!condition)
            throw new InvalidOperationException(check);
    }

    private sealed class Fixture : IDisposable
    {
        public readonly Material Material;
        public readonly MeshRenderer Renderer;
        public readonly Light Additional;
        public readonly Texture2D Atlas;
        public readonly Texture2D ShadowCastAtlas;

        private readonly List<Object> owned = new();
        private readonly RenderPipelineAsset previousDefault = GraphicsSettings.defaultRenderPipeline;
        private readonly RenderPipelineAsset previousQuality = QualitySettings.renderPipeline;
        private readonly RenderingMode mode;
        private readonly Report report;
        private readonly Camera camera;
        private readonly RenderTexture target;
        private readonly Texture2D readback;

        public Fixture(Shader shader, RenderingMode mode, Report report)
        {
            this.mode = mode;
            this.report = report;
            var renderer = Own(ScriptableObject.CreateInstance<UniversalRendererData>());
            renderer.renderingMode = mode;
            var pipeline = Own(UniversalRenderPipelineAsset.Create(renderer));
            using var pipelineProperties = new SerializedObject(pipeline);
            pipelineProperties.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            pipelineProperties.ApplyModifiedPropertiesWithoutUndo();
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            RenderSettings.fog = false;

            Material = Own(new Material(shader));
            Material.SetFloat("_SpecularStrength", 0f);
            Material.SetFloat("_IndirectStrength", 0f);
            Material.SetColor("_ShadowTint", Color.black);
            Material.SetFloat("_Cull", (float)CullMode.Off);
            Renderer = Own(GameObject.CreatePrimitive(PrimitiveType.Quad)).GetComponent<MeshRenderer>();
            Renderer.sharedMaterial = Material;
            Renderer.SetShaderUserValue(Receiver);

            var sun = Own(new GameObject("Shadow Fixture Sun")).AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.None;
            sun.intensity = 1f;
            RenderSettings.sun = sun;

            Additional = Own(new GameObject("Shadow Fixture Spot")).AddComponent<Light>();
            Additional.type = LightType.Spot;
            Additional.transform.position = new Vector3(0f, 0f, -2f);
            Additional.spotAngle = 90f;
            Additional.range = 8f;
            Additional.intensity = 2f;
            Additional.shadows = LightShadows.None;
            Additional.enabled = false;

            camera = Own(new GameObject("Shadow Fixture Camera")).AddComponent<Camera>();
            camera.transform.position = new Vector3(0f, 0f, -4f);
            camera.orthographic = true;
            camera.orthographicSize = 0.5f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.clear;
            camera.allowHDR = true;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = false;

            target = Own(new RenderTexture(ImageSize, ImageSize, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear));
            Require(target.Create(), "Could not allocate the linear HDR target.");
            readback = Own(new Texture2D(ImageSize, ImageSize, TextureFormat.RGBAFloat, false, true));
            float blockerDepth = SystemInfo.usesReversedZBuffer ? 0.75f : 0.25f;
            var atlasDepth = new float[AtlasSize * AtlasSize];
            Array.Fill(atlasDepth, blockerDepth);
            Atlas = CreateDepthAtlas(atlasDepth);

            // Only the nonzero-offset tile contains a blocker. The slice-local center is outside
            // its packed rectangle, and treating local UV as atlas UV samples a lit neighbor.
            Array.Fill(atlasDepth, 1f - blockerDepth);
            for (int y = TileOrigin; y < TileOrigin + TileSize; y++)
            for (int x = TileOrigin; x < TileOrigin + TileSize; x++)
                atlasDepth[y * AtlasSize + x] = blockerDepth;
            ShadowCastAtlas = CreateDepthAtlas(atlasDepth);
        }

        private Texture2D CreateDepthAtlas(float[] depth)
        {
            var texture = Own(new Texture2D(AtlasSize, AtlasSize, TextureFormat.RFloat, false, true));
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixelData(depth, 0);
            texture.Apply(false);
            return texture;
        }

        public Texture2D CreateSplitMask()
        {
            var texture = Own(new Texture2D(2, 1, TextureFormat.RGBAFloat, false, true));
            texture.filterMode = FilterMode.Point;texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels(new[] {Color.black, Color.white});texture.Apply(false);return texture;
        }

        public float Draw(string name)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "The camera render request must be supported.");
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0f, 0f, ImageSize, ImageSize), 0, 0, false);
                Color pixel = readback.GetPixel(ImageSize / 2, ImageSize / 2);
                Require(Mathf.Abs(pixel.a - 1f) <= Tolerance, "The Skin quad must cover the probe pixel: " + name);
                report.samples.Add(new Sample { renderer = mode.ToString(), name = name, rgba = pixel });
                return (pixel.r + pixel.g + pixel.b) / 3f;
            }
            finally
            {
                RenderTexture.active = previous;
            }
        }

        public Light AddSecondDirectional()
        {
            var directional = Own(new GameObject("Shadow Fixture Additional Directional")).AddComponent<Light>();
            directional.type = LightType.Directional;
            directional.intensity = 0.5f;
            directional.shadows = LightShadows.None;
            return directional;
        }

        public Texture2D CreateScalarTexture(float value)
        {
            var texture = Own(new Texture2D(1, 1, TextureFormat.RFloat, false, true));
            texture.SetPixelData(new[] { value }, 0);
            texture.Apply(false);
            return texture;
        }

        public void SetAmbientProbe()
        {
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(new Color(0.4f, 0.4f, 0.4f, 1f));
            Renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
            var block = new MaterialPropertyBlock();
            block.CopySHCoefficientArraysFrom(new[] { ambient });
            Renderer.SetPropertyBlock(block);
        }

        private T Own<T>(T value) where T : Object
        {
            owned.Add(value);
            return value;
        }

        public void Dispose()
        {
            Shader.SetGlobalFloat("_HoCSActive", 0f);
            Shader.SetGlobalFloat("_HoShadowCastActive", 0f);
            Shader.SetGlobalVector("_HoShadowCastSecondDirectionalParams", Vector4.zero);
            Shader.SetGlobalFloat("_HoAOAvailable", 0f);
            GraphicsSettings.defaultRenderPipeline = previousDefault;
            QualitySettings.renderPipeline = previousQuality;
            for (int i = owned.Count - 1; i >= 0; i--)
                Object.DestroyImmediate(owned[i]);
        }
    }

    [Serializable]
    private sealed class Sample
    {
        public string renderer;
        public string name;
        public Color rgba;
    }

    [Serializable]
    private sealed class Report
    {
        public string unity;
        public string api;
        public string device;
        public string shaderDependencyHash;
        public bool passed;
        public string error;
        public List<Sample> samples = new();
    }
}

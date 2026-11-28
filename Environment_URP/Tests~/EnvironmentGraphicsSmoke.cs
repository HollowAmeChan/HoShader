using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.EnvironmentURP.Editor;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;
using Object = UnityEngine.Object;

public static class EnvironmentGraphicsSmoke
{
    const int Size = 160;
    const int Center = (Size / 2) * Size + Size / 2;
    const string ShaderName = "Ho/Environment/URP/Lit";
    static readonly Color Blue = new(0, 0, 1, 1);
    static readonly Color Green = new(0, 1, 0, 1);

    public static void Run() => Run(false);

    public static void RunPlanarCompatibility() => Run(true);

    static void Run(bool planarOnly)
    {
        Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "A graphics device is required.");
        var options = System.Environment.GetCommandLineArgs();
        int evidenceArgument = Array.IndexOf(options, "-environmentEvidence");
        Require(evidenceArgument >= 0 && evidenceArgument + 1 < options.Length, "Pass -environmentEvidence <directory>.");
        string evidence = options[evidenceArgument + 1];
        Directory.CreateDirectory(evidence);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderPipelineAsset oldDefault = GraphicsSettings.defaultRenderPipeline;
        RenderPipelineAsset oldQuality = QualitySettings.renderPipeline;
        bool oldAsyncCompilation = ShaderUtil.allowAsyncCompilation;
        var shader = Shader.Find(ShaderName);
        Require(shader != null && shader.isSupported, ShaderName + " installed and supported.");
        bool checkPlanar = planarOnly || Array.IndexOf(options, "-environmentCheckPlanar") >= 0;
        var legacyPlanar = checkPlanar ? Shader.Find(EnvironmentMaterialUtility.LegacyPlanarReflectionShaderName) : null;

        try
        {
            ShaderUtil.allowAsyncCompilation = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.ambientIntensity = 0;
            RenderSettings.reflectionIntensity = 0;
            if (checkPlanar)
                CheckLegacyPlanarInterface(shader, legacyPlanar);
            foreach (var mode in new[] { RenderingMode.Forward, RenderingMode.ForwardPlus })
            {
                using var fixture = new Fixture(shader, mode, evidence);
                CheckPasses(fixture.Material);
                if (planarOnly)
                {
                    CheckMaterialBuffers(fixture);
                    CheckRealtimeDiffuseAO(fixture);
                    CheckPlanarReception(fixture, legacyPlanar);
                    continue;
                }
                if (Array.IndexOf(options, "-environmentSkipOutline") < 0)
                    CheckOutline(fixture);
                CheckGeometry(fixture);
                if (Array.IndexOf(options, "-environmentCheckOutlineAov") >= 0)
                    CheckOutlineAov(fixture);
                if (Array.IndexOf(options, "-environmentCheckMaterialBuffers") >= 0)
                    CheckMaterialBuffers(fixture);
                CheckLightIsolation(fixture);
                CheckDiffuseLightLimit(fixture);
                CheckRealtimeDiffuseAO(fixture);
                if (checkPlanar)
                    CheckPlanarReception(fixture, legacyPlanar);
            }
            Require(!ShaderUtil.ShaderHasError(shader), "Environment shader compiler reports errors.");
            Debug.Log($"ENVIRONMENT_GRAPHICS_OK {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
        }
        finally
        {
            ShaderUtil.allowAsyncCompilation = oldAsyncCompilation;
            GraphicsSettings.defaultRenderPipeline = oldDefault;
            QualitySettings.renderPipeline = oldQuality;
        }
    }

    static void CheckPasses(Material material)
    {
        var modes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < material.shader.GetPassCountInSubshader(0); ++i)
            modes.Add(material.shader.FindPassTagValue(0, i, new ShaderTagId("LightMode")).name);
        foreach (string tag in new[] { "UniversalForward", "ShadowCaster", "DepthOnly", "Meta" })
            Require(modes.Contains(tag) || (tag == "UniversalForward" && modes.Contains("UniversalForwardOnly")), "Pass " + tag + " among " + string.Join(", ", modes));
        Require(modes.Contains("DepthNormals") || modes.Contains("DepthNormalsOnly"), "Depth normal pass");
        Require(modes.Contains("SRPDefaultUnlit"), "Outline color pass");
        Debug.Log("ENVIRONMENT_PASS_MODES " + string.Join(", ", modes));
    }

    static void CheckOutline(Fixture fixture)
    {
        Material material = fixture.Material;
        material.SetColor("_BaseColor", Blue);
        material.SetColor("_OutlineColor", Green);
        material.SetFloat("_OutlineWidth", 4);
        using var scope = new SceneObjects();
        scope.Primitive("outline sphere", PrimitiveType.Sphere, material);
        Light key = scope.Light("white direction", LightType.Directional, Color.white, 1);
        RenderSettings.sun = key;
        fixture.Camera.orthographic = true;
        fixture.Camera.orthographicSize = 1;
        fixture.Camera.aspect = 1;
        fixture.Camera.transform.position = new Vector3(0, 0, -4);

        Color[] SetOutline(bool enabled, string name)
        {
            material.SetFloat("_OutlineEnabled", enabled ? 1 : 0);
            return fixture.Render(material, name);
        }

        _ = SetOutline(false, null);
        Color[] off = SetOutline(false, "outline-off");
        Color[] on = SetOutline(true, "outline-on");
        Require(IsBlue(off[Center]) && IsBlue(on[Center]), $"Outline preserves center, got {off[Center]}/{on[Center]}.");
        Require(!off.Any(IsGreen), "Outline disabled does not add green.");
        material.SetTexture("_OutlineWidthMask", Texture2D.whiteTexture);
        Color[] explicitWhite = SetOutline(true, null);
        Require(explicitWhite.Select((sample, i) => Difference(sample, on[i])).Max() < 0.002f,
            "The default outline mask must have the same result as a white mask.");
        int outerPixels = off.Where((pixel, i) => !IsBlue(pixel) && IsGreen(on[i])).Count();
        Require(outerPixels > 300, "Green outline must extend outside the unexpanded mesh, got " + outerPixels);
        foreach (int direction in new[] { -1, 1, -Size, Size })
        {
            int width = 0;
            for (int distance = 1; distance < Size / 2 - 1; ++distance)
            {
                int index = Center + direction * distance;
                if (!IsBlue(off[index]) && IsGreen(on[index])) ++width;
            }
            Require(width >= 3 && width <= 5, $"4px outline width, got {width} on axis {direction}.");
        }

        material.SetTexture("_OutlineWidthMask", Texture2D.blackTexture);
        Color[] widthMasked = SetOutline(true, "outline-black-width-mask");
        Require(IsBlue(widthMasked[Center]) && !widthMasked.Any(IsGreen), "Black width mask removes the outline.");
        material.SetTexture("_OutlineWidthMask", Texture2D.whiteTexture);

        material.SetFloat("_AlphaClip", 1);
        material.SetFloat("_Cutoff", 0.5f);
        var clip = scope.AlphaTexture();
        material.SetTexture("_BaseMap", clip);
        Color[] cutout = SetOutline(true, "outline-cutout");
        Require(cutout.Any(IsBlue) && cutout.Any(IsGreen), "Cutout keeps a visible half and outline.");
        Require(cutout.Count(IsBlue) < on.Count(IsBlue) * 0.85f, "Cutout removes part of the opaque body.");
        material.SetColor("_BaseColor", new Color(0, 0, 1, 0));
        Color[] clipped = SetOutline(true, "outline-clipped");
        Require(!clipped.Any(IsBlue) && !clipped.Any(IsGreen), "Zero alpha clips body and outline.");
        material.SetTexture("_BaseMap", Texture2D.whiteTexture);
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_AlphaClip", 0);
        material.SetFloat("_OutlineEnabled", 0);
        Debug.Log($"ENVIRONMENT_OUTLINE_OK {fixture.Mode} outerPixels={outerPixels} cutoutPixels={cutout.Count(IsBlue)}");
    }

    static void CheckGeometry(Fixture fixture)
    {
        Material material = fixture.Material;
        using var scope = new SceneObjects();
        scope.Primitive("geometry sphere", PrimitiveType.Sphere, material);
        material.SetColor("_OutlineColor", Green);
        material.SetFloat("_OutlineWidth", 12);

        var tags = new List<string> { "DepthNormalsOnly" };
        bool hasGeometry = Enumerable.Range(0, material.shader.GetPassCountInSubshader(0)).Any(i =>
            material.shader.FindPassTagValue(0, i, new ShaderTagId("LightMode")).name == "HoGeometryBuffer");
        if (hasGeometry)
            tags.Add("HoGeometryBuffer");
        if (Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg == "-environmentRequireHoPasses"))
            Require(hasGeometry, "HoGeometryBuffer pass required for Ho pipeline.");

        foreach (string tag in tags)
        {
            material.SetFloat("_OutlineEnabled", 0);
            Color[] off = fixture.ReadGeometry(tag);
            material.SetFloat("_OutlineEnabled", 1);
            Color[] on = fixture.ReadGeometry(tag);
            Require(Difference(off[Center], Color.black) > 0.05f, $"Visible physical geometry in {tag}: {off[Center]}.");
            float diff = off.Select((sample, index) =>
                Mathf.Max(Difference(sample, on[index]), Mathf.Abs(sample.a - on[index].a))).Max();
            Require(diff < 0.002f, $"Enabling outline leaves physical {tag} unchanged: {diff}.");
            material.SetFloat("_AlphaClip", 1);
            material.SetColor("_BaseColor", new Color(1, 1, 1, 0));
            Color[] clipped = fixture.ReadGeometry(tag);
            Require(clipped.All(pixel => pixel.maxColorComponent < 0.01f), "Cutout leaves no geometry in " + tag);
            material.SetFloat("_AlphaClip", 0);
            material.SetColor("_BaseColor", Color.white);
            Debug.Log($"ENVIRONMENT_GEOMETRY_OK {fixture.Mode} mode={tag} maxDiff={diff:F6}");
        }
        material.SetFloat("_OutlineEnabled", 0);
    }
    static void CheckOutlineAov(Fixture fixture)
    {
        const string tag = "HoGeometryBufferOutlineNormalDepth";
        using var scope = new SceneObjects();
        Material material = fixture.Material;
        MeshRenderer renderer = scope.Primitive("outline AOV sphere", PrimitiveType.Sphere, material);
        renderer.SetShaderUserValue(0x1234u);
        material.SetFloat("_OutlineWidth", 6);
        material.SetColor("_OutlineColor", Green);
        material.SetFloat("_OutlineEnabled", 0);
        Color[] off = fixture.ReadGeometry(tag);
        Require(off.All(pixel => pixel.a < 0.01f), "Disabled outline writes no AOV depth.");

        material.SetFloat("_OutlineEnabled", 1);
        Color[] physical = fixture.ReadGeometry("HoGeometryBuffer");
        Color[] outline = fixture.ReadGeometry(tag);
        int outer = outline.Where((pixel, i) => pixel.a > 0.1f && physical[i].a < 0.01f).Count();
        Require(outer > 500, $"Outline AOV covers {outer} pixels beyond physical geometry.");
        Color[] ownership = fixture.ReadGeometry(tag, attachmentIndex: 1);
        Color owner = ownership[Center];
        Require(Difference(owner, new Color(0x12 / 255f, 0x34 / 255f, 1, 1)) < 0.002f && owner.a > 0.99f,
            "Outline AOV owner bytes, weight and opacity: " + owner);

        material.SetFloat("_AlphaClip", 1);
        material.SetColor("_BaseColor", new Color(1, 1, 1, 0));
        Color[] clipped = fixture.ReadGeometry(tag);
        Require(clipped.All(pixel => pixel.a < 0.01f), "Alpha-clipped outline writes no AOV depth.");
        material.SetFloat("_AlphaClip", 0);
        material.SetFloat("_OutlineEnabled", 0);
        material.SetColor("_BaseColor", Color.white);
        Debug.Log($"ENVIRONMENT_OUTLINE_AOV_OK {fixture.Mode} outerPixels={outer} owner={owner}");
    }
    static void CheckMaterialBuffers(Fixture fixture)
    {
        const string objectTag = "HoObjectBuffer";
        const string surfaceTag = "HoSurfaceBuffer";
        const string msaaKeyword = "_HO_OBJECT_BUFFER_MSAA";
        const string selectionKeyword = "_HO_OBJECT_BUFFER_SELECTION";
        const uint ownerId = 0x1234u;
        Material material = fixture.Material;
        using var scope = new SceneObjects();
        MeshRenderer renderer = scope.Primitive("material buffers quad", PrimitiveType.Quad, material);
        var ownerColor = new Color(0x12 / 255f, 0x34 / 255f, 0, 0);
        renderer.SetShaderUserValue(ownerId);
        material.SetFloat("_Metallic", 0.25f);
        material.SetFloat("_Smoothness", 0.75f);
        material.SetFloat("_Reflectance", 0.06f);
        material.SetColor("_EmissionColor", new Color(2, 0, 0, 1));

        Color surfaceMaterial = fixture.ReadGeometry(surfaceTag, attachmentIndex: 2)[Center];
        Color reflection = fixture.ReadGeometry(surfaceTag, attachmentIndex: 3)[Center];
        Color surfaceOwner = fixture.ReadGeometry(surfaceTag, attachmentIndex: 5)[Center];
        Color emission = fixture.ReadGeometry(surfaceTag, attachmentIndex: 6)[Center];
        Require(Difference(surfaceMaterial, new Color(0.25f, 0.25f, 0, 1)) < 0.005f, "SurfaceBuffer roughness/metallic: " + surfaceMaterial);
        Require(Difference(reflection, new Color(0.06f, 0, 0, 0)) < 0.005f, "SurfaceBuffer F0 and no composite PLR weight: " + reflection);
        Require(Difference(surfaceOwner, ownerColor) < 0.002f, "SurfaceBuffer owner: " + surfaceOwner);
        Require(Difference(emission, new Color(2, 0, 0, 1)) < 0.01f && emission.a > 0.99f, "SurfaceBuffer emission validity: " + emission);

        bool oldMsaa = Shader.IsKeywordEnabled(msaaKeyword);
        bool oldSelection = Shader.IsKeywordEnabled(selectionKeyword);
        void SetKeyword(string keyword, bool enabled)
        {
            if (enabled) Shader.EnableKeyword(keyword);
            else Shader.DisableKeyword(keyword);
        }

        try
        {
            foreach (bool msaa in new[] { false, true })
            foreach (bool selection in new[] { false, true })
            {
                SetKeyword(msaaKeyword, msaa);
                SetKeyword(selectionKeyword, selection);
                Color id = fixture.ReadGeometry(objectTag)[Center];
                if (msaa)
                    Require(Mathf.Abs(id.r - ownerId / 65535f) < 0.002f, "ObjectBuffer sample ID: " + id);
                else
                    Require(Difference(id, ownerColor) < 0.002f, "ObjectBuffer owner bytes: " + id);
            }

            SetKeyword(msaaKeyword, false);
            SetKeyword(selectionKeyword, false);
            renderer.SetShaderUserValue(0);
            Color unregistered = fixture.ReadGeometry(objectTag)[Center];
            Require(unregistered.maxColorComponent < 0.01f, "ObjectBuffer unregistered pixel has no owner.");

            renderer.SetShaderUserValue(ownerId);
            material.SetFloat("_AlphaClip", 1);
            material.SetColor("_BaseColor", new Color(1, 1, 1, 0));
            Require(fixture.ReadGeometry(objectTag)[Center].maxColorComponent < 0.01f, "Cutout removes ObjectBuffer coverage.");
            Require(fixture.ReadGeometry(surfaceTag, attachmentIndex: 6)[Center].a < 0.01f, "Cutout removes SurfaceBuffer validity.");
        }
        finally
        {
            SetKeyword(msaaKeyword, oldMsaa);
            SetKeyword(selectionKeyword, oldSelection);
            material.SetFloat("_AlphaClip", 0);
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_EmissionColor", Color.black);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Smoothness", 0.5f);
            material.SetFloat("_Reflectance", 0.04f);
        }
        Debug.Log($"ENVIRONMENT_MATERIAL_BUFFERS_OK {fixture.Mode} surface={surfaceMaterial} reflection={reflection} owner={surfaceOwner} emission={emission}");
    }
    static void CheckLightIsolation(Fixture fixture)
    {
        using var scope = new SceneObjects();
        Material receiver = fixture.Material;
        receiver.SetColor("_BaseColor", Color.white);
        Renderer plane = scope.Primitive("shadow receiver", PrimitiveType.Quad, receiver);
        plane.transform.localScale = new Vector3(4, 4, 1);
        plane.shadowCastingMode = ShadowCastingMode.Off;
        Light red = scope.Light("red point occluded", LightType.Point, Color.red, 8);
        red.transform.position = new Vector3(-2, 0, -2);
        red.range = 8;
        red.shadows = LightShadows.Hard;
        red.shadowStrength = 1;
        red.shadowBias = 0.02f;
        red.shadowNormalBias = 0;
        Light blue = scope.Light("blue point unoccluded", LightType.Point, Color.blue, 8);
        blue.transform.position = new Vector3(2, 0, -2);
        blue.range = 8;
        blue.shadows = LightShadows.Hard;
        RenderSettings.sun = null;

        using var casterScope = new ScopedMaterial(receiver.shader, out Material caster);
        caster.SetFloat("_OutlineWidth", 12);
        caster.SetColor("_OutlineColor", Green);
        Renderer blocker = scope.Primitive("red-light blocker", PrimitiveType.Cube, caster);
        blocker.transform.position = new Vector3(-1, 0, -1);
        blocker.transform.localScale = new Vector3(0.65f, 0.65f, 0.2f);
        blocker.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        blocker.enabled = false;
        _ = fixture.Render(receiver, null);
        Color open = fixture.Render(receiver, "isolation-open")[Center];
        Require(open.r > 0.05f && open.b > 0.05f, "Two visible lamp contributions: " + open);

        receiver.SetFloat("_UseShadow", 1);
        receiver.SetColor("_ShadowColor", Color.black);
        receiver.SetColor("_Shadow2ndColor", Color.clear);
        receiver.SetFloat("_ShadowReceive", 1);
        blocker.enabled = true;
        EnvironmentShaderGUI.SyncMaterial(caster);
        Color[] solid = fixture.Render(receiver, "isolation-shadow");
        Color blocked = solid[Center];
        Require(blocked.r < open.r * 0.35f, $"Red light must be shadowed {open} -> {blocked}.");
        Require(Mathf.Abs(blocked.b - open.b) <= Mathf.Max(0.02f, open.b * 0.08f),
            $"Blue light must remain unchanged {open} -> {blocked}.");

        receiver.SetFloat("_HoRPShadowMode", 2);
        Require(Shader.GetGlobalFloat("_HoShadowCastActive") == 0, "Native fallback needs no Ho shadow producer.");
        Color[] fallback = fixture.Render(receiver, "isolation-ho-without-atlas");
        float fallbackDifference = solid.Select((sample, index) => Difference(sample, fallback[index])).Max();
        Require(fallbackDifference < 0.002f, "Full reception with no atlas keeps native shadow: " + fallbackDifference);
        receiver.SetFloat("_HoRPShadowMode", 1);
        receiver.SetFloat("_AdditionalLightShadowStrength", 0);
        Color strengthZero = fixture.Render(receiver, "isolation-shadow-strength-zero")[Center];
        Require(Difference(open, strengthZero) < 0.002f,
            $"Reducing additional shadow strength restores only the occluded light {open}/{strengthZero}.");
        receiver.SetFloat("_AdditionalLightShadowStrength", 1);
        caster.SetFloat("_OutlineEnabled", 1);
        EnvironmentShaderGUI.SyncMaterial(caster);
        Color[] outline = fixture.Render(receiver, "isolation-outline");
        float shadowDifference = solid.Select((sample, index) => Difference(sample, outline[index])).Max();
        Require(shadowDifference < 0.002f, "Outline must not expand the shadow footprint: " + shadowDifference);

        caster.SetFloat("_AlphaClip", 1);
        caster.SetFloat("_Cutoff", 0.5f);
        caster.SetColor("_BaseColor", new Color(1, 1, 1, 0));
        EnvironmentShaderGUI.SyncMaterial(caster);
        Color clipped = fixture.Render(receiver, "isolation-caster-clipped")[Center];
        Require(Difference(open, clipped) <= Mathf.Max(0.02f, open.maxColorComponent * 0.08f),
            $"Cutout holes must let red light through {open} / {clipped}.");
        Debug.Log($"ENVIRONMENT_ADDITIONAL_LIGHT_SHADOW_OK {fixture.Mode} open={open} blocked={blocked} clipped={clipped} outlineMaxDiff={shadowDifference:F6} hoFallbackMaxDiff={fallbackDifference:F6} zeroStrength={strengthZero}");
    }

    static void CheckDiffuseLightLimit(Fixture fixture)
    {
        using var scope = new SceneObjects();
        using var materialScope = new ScopedMaterial(fixture.Material.shader, out Material material);
        var albedo = new Color(0.5f, 0.75f, 0.25f, 1);
        const float limit = 0.7f;
        material.SetColor("_BaseColor", albedo);
        material.SetFloat("_EnvironmentReflections", 0);
        material.SetFloat("_SpecularHighlights", 0);
        material.SetFloat("_Smoothness", 0.75f);
        Renderer quad = scope.Primitive("HDR diffuse receiver", PrimitiveType.Quad, material);
        quad.transform.localScale = new Vector3(4, 4, 1);
        quad.shadowCastingMode = ShadowCastingMode.Off;
        Light key = scope.Light("HDR directional", LightType.Directional, Color.white, 2);
        Light left = scope.Light("HDR left point", LightType.Point, Color.white, 16);
        Light right = scope.Light("HDR right point", LightType.Point, Color.white, 12);
        left.transform.position = new Vector3(-0.25f, 0, -1);
        right.transform.position = new Vector3(0.25f, 0, -1);
        left.range = right.range = 8;
        RenderSettings.sun = key;

        int forwardPass = material.FindPass("ForwardLit");
        Require(forwardPass >= 0, "Diffuse limit fixture uses the ForwardLit pass.");
        Color Sample()
        {
            EnvironmentShaderGUI.SyncMaterial(material);
            ShaderUtil.CompilePass(material, forwardPass, true);
            return fixture.Render(material, null)[Center];
        }
        _ = Sample();
        Color uncapped = Sample();
        material.SetFloat("_AdditionalLightIntensity", 0);
        Color mainOnly = Sample();
        material.SetFloat("_AdditionalLightIntensity", 1);
        Require(uncapped.maxColorComponent > mainOnly.maxColorComponent + 2, "Bright punctual lights contribute before limiting.");

        material.SetFloat("_DiffuseLightLimit", limit);
        Color capped = Sample();
        Require(material.IsKeywordEnabled("_ENVIRONMENT_DIFFUSE_LIMIT"), "The material enables the diffuse limit variant.");
        Require(Difference(capped, albedo * limit) < 0.01f, $"Diffuse ceiling is albedo times limit {capped}, native {uncapped}.");
        material.SetFloat("_DiffuseLightLimit", 1024);
        Color looseLimit = Sample();
        Require(Difference(looseLimit, uncapped) < 0.03f, $"A high ceiling preserves uncapped lighting {uncapped}/{looseLimit}.");

        material.SetFloat("_DiffuseLightLimit", 0);
        material.SetFloat("_SpecularHighlights", 1);
        Color uncappedSpecular = Sample() - uncapped;
        material.SetFloat("_DiffuseLightLimit", limit);
        Color cappedSpecular = Sample() - capped;
        Require(uncappedSpecular.maxColorComponent > 0.1f && Difference(uncappedSpecular, cappedSpecular) < 0.03f,
            $"The ceiling preserves direct specular {uncappedSpecular}/{cappedSpecular}.");

        material.SetFloat("_SpecularHighlights", 0);
        var emission = new Color(0, 2, 0, 1);
        material.SetColor("_EmissionColor", emission);
        Color cappedEmission = Sample() - capped;
        Require(Difference(cappedEmission, emission) < 0.01f, $"The ceiling preserves HDR emission {cappedEmission}.");
        material.SetColor("_EmissionColor", Color.black);

        material.SetFloat("_Surface", 1);
        material.SetFloat("_Blend", 1);
        albedo.a = 0.25f;
        material.SetColor("_BaseColor", albedo);
        Color premult = Sample();
        Require(Difference(premult, capped * albedo.a) < 0.01f,
            $"The premultiplied diffuse ceiling applies alpha once {capped}/{premult}.");
        Debug.Log($"ENVIRONMENT_DIFFUSE_LIGHT_LIMIT_OK {fixture.Mode} main={mainOnly} native={uncapped} highCeiling={looseLimit} capped={capped} specular={cappedSpecular} emission={cappedEmission} premult={premult}");
    }

    static void CheckRealtimeDiffuseAO(Fixture fixture)
    {
        using var scope = new SceneObjects();
        using var materialScope = new ScopedMaterial(fixture.Material.shader, out Material material);
        material.SetFloat("_EnvironmentReflections", 0);
        material.SetFloat("_SpecularHighlights", 0);
        material.SetFloat("_DiffuseLightLimit", 0.75f);
        var tint = new Color(0.125f, 0.25f, 0.5f, 1);
        material.SetColor("_RealtimeAOTint", tint);
        material.SetFloat("_RealtimeAOStrength", 0.75f);
        material.SetFloat("_RealtimeAOContrast", 1.7f);
        material.SetFloat("_RealtimeAOLevel", 0.1f);
        MeshRenderer receiver = scope.Primitive("realtime diffuse AO receiver", PrimitiveType.Quad, material);
        RenderSettings.sun = scope.Light("realtime diffuse AO light", LightType.Directional, Color.white, 2);

        const float aoVisibility = 0.375f;
        var texture = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true);
        try
        {
            texture.SetPixel(0, 0, new Color(aoVisibility, 0, 0, 1));
            texture.Apply(false);
            var block = new MaterialPropertyBlock();
            block.SetTexture("_HoAOTexture", texture);
            Color Sample(bool available)
            {
                block.SetFloat("_HoAOAvailable", available ? 1 : 0);
                receiver.SetPropertyBlock(block);
                EnvironmentShaderGUI.SyncMaterial(material);
                ShaderUtil.CompilePass(material, material.FindPass("ForwardLit"), true);
                return fixture.Render(material, null)[Center];
            }

            _ = Sample(false);
            Color baseline = Sample(false);
            Color native = Sample(true);
            Require(baseline.r > 0.6f && Difference(native, baseline) < 0.002f,
                $"Default realtime AO leaves direct light unchanged {baseline}/{native}.");

            material.SetFloat("_RealtimeAODiffuse", 1);
            Color diffuseAO = Sample(true);
            Require(material.IsKeywordEnabled("_ENVIRONMENT_DIFFUSE_AO"), "Diffuse AO enables its forward variant.");
            float remappedVisibility = Mathf.Clamp01((aoVisibility - 0.5f) * 1.7f + 0.5f - 0.1f);
            Color shaderTint = QualitySettings.activeColorSpace == ColorSpace.Linear ? tint.linear : tint;
            Color attenuation = Color.Lerp(Color.white, shaderTint, (1 - remappedVisibility) * 0.75f);
            Require(Difference(diffuseAO, baseline * attenuation) < 0.005f,
                $"Realtime AO darkens the capped diffuse once using tint and remapping {baseline}/{diffuseAO}.");
            Require(Difference(Sample(false), baseline) < 0.002f, "No Ho AO producer leaves diffuse unchanged.");

            var emission = new Color(0, 1, 0, 1);
            material.SetColor("_EmissionColor", emission);
            Color emitted = Sample(true);
            Require(Difference(emitted, diffuseAO + emission) < 0.005f,
                $"Diffuse AO leaves emission unchanged {diffuseAO}/{emitted}.");
            material.SetFloat("_DiffuseLightLimit", 0);
            Color uncapped = Sample(true);
            Require(uncapped.r > diffuseAO.r * 1.5f, $"Diffuse AO also applies without the ceiling {diffuseAO}/{uncapped}.");
            Debug.Log($"ENVIRONMENT_REALTIME_DIFFUSE_AO_OK {fixture.Mode} native={native} diffuse={diffuseAO} emission={emitted} uncapped={uncapped}");
        }
        finally
        {
            Object.DestroyImmediate(texture);
        }
    }

    static readonly string[] LegacyPlanarProperties =
    {
        "_UsePlanarReflection", "_PlanarReflectionStrength", "_PlanarReflectionMinSmoothness", "_PlanarReflectionTint",
        "_PlanarReflectionEdgeFade", "_PlanarReflectionFadeStart", "_PlanarReflectionFadeEnd", "_PlanarReflectionFlipY"
    };

    static void CheckLegacyPlanarInterface(Shader ordinary, Shader legacy)
    {
        Require(legacy != null && legacy.isSupported, "Legacy planar compatibility shader is installed.");
        using var regularScope = new ScopedMaterial(ordinary, out Material regularMaterial);
        using var legacyScope = new ScopedMaterial(legacy, out Material legacyMaterial);
        Require(!EnvironmentMaterialUtility.IsLegacyPlanarReflectionMaterial(regularMaterial) &&
            EnvironmentMaterialUtility.IsLegacyPlanarReflectionMaterial(legacyMaterial) &&
            legacyMaterial.GetTag("HoEnvironmentSurface", false) == "1", "Legacy and family tags identify only the intended shaders.");

        var expectedProperties = Enumerable.Range(0, ordinary.GetPropertyCount()).Select(ordinary.GetPropertyName)
            .Concat(LegacyPlanarProperties).ToHashSet();
        var actualProperties = Enumerable.Range(0, legacy.GetPropertyCount()).Select(legacy.GetPropertyName);
        Require(expectedProperties.SetEquals(actualProperties) && LegacyPlanarProperties.All(name => ordinary.FindPropertyIndex(name) < 0),
            "Only the compatibility shader exposes the legacy planar properties.");
        Require(regularMaterial.passCount == legacyMaterial.passCount, "Shader pass counts match.");
        var lightMode = new ShaderTagId("LightMode");
        for (int pass = 0; pass < regularMaterial.passCount; pass++)
        {
            Require(regularMaterial.GetPassName(pass) == legacyMaterial.GetPassName(pass) &&
                ordinary.FindPassTagValue(0, pass, lightMode) == legacy.FindPassTagValue(0, pass, lightMode),
                "Pass and LightMode match at index " + pass + ".");
        }
        var regularKeywords = ordinary.keywordSpace.keywords.Select(keyword => (keyword.name, keyword.isOverridable)).ToHashSet();
        var legacyKeywords = legacy.keywordSpace.keywords.Select(keyword => (keyword.name, keyword.isOverridable));
        Require(regularKeywords.SetEquals(legacyKeywords), "Both shaders declare the same keyword names and local/global scope.");

        var batcherCode = typeof(ShaderUtil).GetMethod("GetSRPBatcherCompatibilityCode",
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static, null, new[] { typeof(Shader), typeof(int) }, null);
        if (batcherCode != null)
        {
            object ordinaryCode = batcherCode.Invoke(null, new object[] { ordinary, 0 });
            object legacyCode = batcherCode.Invoke(null, new object[] { legacy, 0 });
            Require(Equals(ordinaryCode, legacyCode), $"SRP Batcher compatibility changed {ordinaryCode}/{legacyCode}.");
            Debug.Log($"ENVIRONMENT_PLANAR_SRP_BATCHER ordinary={ordinaryCode} legacy={legacyCode}");
        }

        int forward = ordinary.FindPassTagValue(0, 0, lightMode).name == "UniversalForwardOnly" ? 0 : -1;
        Require(forward == 0 && regularMaterial.GetPassName(forward) == "ForwardLit", "Forward bindings probe targets ForwardLit.");
        var ordinaryPass = ShaderUtil.GetShaderData(ordinary).GetSubshader(0).GetPass(forward);
        var legacyPass = ShaderUtil.GetShaderData(legacy).GetSubshader(0).GetPass(forward);
        foreach (var keywords in new[]
        {
            Array.Empty<string>(),
            new[] { "_CLUSTER_LIGHT_LOOP", "_REFLECTION_PROBE_ATLAS", "_SCREEN_SPACE_OCCLUSION" },
            new[] { "_SURFACE_TYPE_TRANSPARENT", "_ALPHATEST_ON", "_ALPHAPREMULTIPLY_ON" }
        })
        {
            var ordinaryVariant = ordinaryPass.CompileVariant(ShaderType.Fragment, keywords, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            var legacyVariant = legacyPass.CompileVariant(ShaderType.Fragment, keywords, ShaderCompilerPlatform.D3D, BuildTarget.StandaloneWindows64, true);
            Require(ordinaryVariant.Success && legacyVariant.Success, "Both Forward variants compile for " + string.Join(",", keywords));
            var regularTextures = ordinaryVariant.ResourceBindings.Where(binding => binding.Kind.ToString() == "Texture")
                .Select(binding => binding.Name).ToHashSet();
            var legacyTextures = legacyVariant.ResourceBindings.Where(binding => binding.Kind.ToString() == "Texture")
                .Select(binding => binding.Name).ToHashSet();
            const string planarTexture = "_LILPBRPlanarReflectionTexture";
            Require(!regularTextures.Contains(planarTexture) && legacyTextures.Remove(planarTexture) && regularTextures.SetEquals(legacyTextures),
                "Only the legacy Forward binds the planar texture, with the common texture bindings unchanged.");
            var regularSamplers = ordinaryVariant.ResourceBindings.Where(binding => binding.Kind.ToString() == "Sampler").Select(binding => binding.Name).ToHashSet();
            var legacySamplers = legacyVariant.ResourceBindings.Where(binding => binding.Kind.ToString() == "Sampler").Select(binding => binding.Name);
            Require(regularSamplers.SetEquals(legacySamplers), "Shared samplers remain identical.");
            Debug.Log($"ENVIRONMENT_PLANAR_FORWARD_BINDINGS variant={string.Join("+", keywords)} textures={regularTextures.Count}/{legacyTextures.Count + 1} samplers={regularSamplers.Count} fragmentBytes={ordinaryVariant.ShaderData.Length}/{legacyVariant.ShaderData.Length}");
        }
        CheckLegacyMaterialRoundTrip(ordinary, legacy);
    }

    static void CheckLegacyMaterialRoundTrip(Shader ordinary, Shader legacy)
    {
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/EnvironmentLegacyPlanarRoundTrip.mat");
        var material = new Material(legacy);
        Color tint = new(0.25f, 2.125f, 0.5f, 0.75f);
        material.SetColor("_PlanarReflectionTint", tint);
        material.SetFloat("_Surface", 1);
        material.SetFloat("_Blend", 1);
        material.SetFloat("_AlphaClip", 1);
        material.SetFloat("_ZWrite", 0);
        EnvironmentMaterialUtility.SyncMaterial(material);
        foreach (string property in LegacyPlanarProperties.Where(name => name != "_PlanarReflectionTint"))
            material.SetFloat(property, System.Array.IndexOf(LegacyPlanarProperties, property) + 0.25f);
        var values = LegacyPlanarProperties.Where(name => name != "_PlanarReflectionTint")
            .ToDictionary(name => name, material.GetFloat);
        AssetDatabase.CreateAsset(material, path);
        try
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            material.shader = ordinary;
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            material = AssetDatabase.LoadAssetAtPath<Material>(path);
            material.shader = legacy;
            EnvironmentMaterialUtility.SyncMaterial(material);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
            Require(guid == AssetDatabase.AssetPathToGUID(path) &&
                values.All(entry => material.GetFloat(entry.Key) == entry.Value) &&
                material.GetColor("_PlanarReflectionTint") == tint,
                "A saved material and its legacy properties survive a shader asset switch and reimport.");
            Require(material.GetTag("RenderType", false) == "Transparent" && material.renderQueue == 3000 &&
                material.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") && material.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") &&
                material.IsKeywordEnabled("_ALPHATEST_ON") && !material.GetShaderPassEnabled("MotionVectors"),
                "Compatibility GUI synchronizes transparent material state.");
        }
        finally
        {
            AssetDatabase.DeleteAsset(path);
        }
    }

    static void CheckPlanarReception(Fixture fixture, Shader legacy)
    {
        using var scope = new SceneObjects();
        using var legacyScope = new ScopedMaterial(legacy, out Material material);
        using var regularScope = new ScopedMaterial(fixture.Material.shader, out Material ordinary);
        foreach (var receiverMaterial in new[] { material, ordinary })
        {
            receiverMaterial.SetFloat("_Metallic", 1);
            receiverMaterial.SetFloat("_Smoothness", 1);
            receiverMaterial.SetFloat("_EnvironmentReflections", 1);
            receiverMaterial.SetFloat("_EnvironmentReflectionStrength", 1);
            receiverMaterial.SetFloat("_ProbeReflections", 0);
        }
        Require(material.GetFloat("_UsePlanarReflection") == 0, "Compatibility material defaults to MPB-receive off.");
        material.SetFloat("_PlanarReflectionStrength", 1);
        material.SetFloat("_PlanarReflectionMinSmoothness", 1);
        var mirror = scope.Primitive("minimum smoothness planar mirror", PrimitiveType.Quad, material);
        mirror.reflectionProbeUsage = ReflectionProbeUsage.Simple;
        var block = new MaterialPropertyBlock();
        block.SetTexture("_LILPBRPlanarReflectionTexture", Texture2D.whiteTexture);
        void SetPlanarSource(bool valid, bool autoEnable = true)
        {
            block.SetFloat("_UsePlanarReflection", autoEnable ? 1 : 0);
            block.SetVector("_LILPBRPlanarReflectionParams", new Vector4(valid ? 1 : 0, 1, 1, 0));
            mirror.SetPropertyBlock(block);
        }

        Light key = scope.Light("red direct highlight", LightType.Directional, Color.red, 1);
        RenderSettings.sun = key;
        var cube = new Cubemap(16, TextureFormat.RGBAHalf, true);
        var sourcePixels = Enumerable.Repeat(new Color(0, 0.5f, 0.25f, 1), 16 * 16).ToArray();
        for (int i = 0; i < 6; ++i)
            cube.SetPixels(sourcePixels, (CubemapFace)i);
        cube.Apply(true);
        Texture oldCube = RenderSettings.customReflectionTexture;
        float oldIntensity = RenderSettings.reflectionIntensity;
        DefaultReflectionMode oldReflectionMode = RenderSettings.defaultReflectionMode;
        Vector4 oldPlanarParams = Shader.GetGlobalVector("_LILPBRPlanarReflectionParams");
        Texture oldPlanarTexture = Shader.GetGlobalTexture("_LILPBRPlanarReflectionTexture");
        try
        {
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = cube;
            RenderSettings.reflectionIntensity = 1;

            mirror.sharedMaterial = ordinary;
            SetPlanarSource(false, false);
            Color ordinaryOff = fixture.Render(ordinary, "reflection-ordinary-off")[Center];
            Shader.SetGlobalTexture("_LILPBRPlanarReflectionTexture", Texture2D.whiteTexture);
            Shader.SetGlobalVector("_LILPBRPlanarReflectionParams", Vector4.one);
            SetPlanarSource(true);
            Color ordinaryBound = fixture.Render(ordinary, "reflection-ordinary-bound")[Center];
            ordinary.SetFloat("_ProbeReflections", 1);
            Color ordinaryProbe = fixture.Render(ordinary, "reflection-ordinary-probe")[Center];
            Require(Difference(ordinaryBound, ordinaryOff) < 0.005f, "Legacy MPB and globals have no effect on ordinary Environment.");
            Require(ordinaryProbe.g - ordinaryBound.g > 0.1f, "Ordinary Environment retains real custom cubemap reflection.");

            mirror.sharedMaterial = material;
            SetPlanarSource(false);
            Color absent = fixture.Render(material, "reflection-both-disabled")[Center];
            material.SetFloat("_ProbeReflections", 1);
            Color probeOnly = fixture.Render(material, "reflection-probe-only")[Center];
            SetPlanarSource(true);
            Color combined = fixture.Render(material, "reflection-probe-and-planar")[Center];
            material.SetFloat("_DiffuseLightLimit", 0.01f);
            EnvironmentShaderGUI.SyncMaterial(material);
            ShaderUtil.CompilePass(material, material.FindPass("ForwardLit"), true);
            Color capped = fixture.Render(material, "reflection-diffuse-ceiling")[Center];
            material.SetFloat("_DiffuseLightLimit", 0);
            material.SetFloat("_ProbeReflections", 0);
            Color planarOnly = fixture.Render(material, "reflection-planar-only")[Center];
            material.SetFloat("_SpecularHighlights", 0);
            Color noDirectSpecular = fixture.Render(material, "reflection-direct-specular-off")[Center];
            SetPlanarSource(true, false);
            Color disabled = fixture.Render(material, "reflection-planar-disabled")[Center];
            SetPlanarSource(true);
            material.SetFloat("_Smoothness", 0.97f);
            Color rejected = fixture.Render(material, "reflection-planar-below-minimum")[Center];
            material.SetFloat("_Smoothness", 1);
            material.SetFloat("_ProbeReflections", 1);
            material.SetFloat("_EnvironmentReflections", 0);
            Color masterOff = fixture.Render(material, "reflection-master-disabled")[Center];

            Require(probeOnly.g - absent.g > 0.1f, $"A valid cubemap contributes environment lighting {absent}/{probeOnly}.");
            Require(planarOnly.b - absent.b > 0.1f, "A valid planar source reflects at exact minimum smoothness of 1.");
            Require(combined.g - planarOnly.g > 0.1f && combined.b - probeOnly.b > 0.1f,
                $"Probe and planar switches preserve each other's independent contributions {probeOnly}/{planarOnly}/{combined}.");
            Require(Difference(capped, combined) < 0.005f, $"The diffuse ceiling preserves reflection probes and planar specular {combined}/{capped}.");
            Require(Mathf.Abs(noDirectSpecular.b - planarOnly.b) < 0.005f && planarOnly.r - noDirectSpecular.r > 0.01f,
                $"Turning off direct highlights preserves planar reflection {planarOnly}/{noDirectSpecular}.");
            Require(Mathf.Abs(disabled.b - absent.b) < 0.005f && Mathf.Abs(rejected.b - absent.b) < 0.005f,
                $"Planar toggle and roughness gate remove the contribution {absent}/{disabled}/{rejected}.");
            Require(masterOff.g < 0.005f && masterOff.b < 0.005f, $"Master environment switch gates both reflection sources {masterOff}.");
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 1);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", 0.001f);
            material.SetFloat("_ZWrite", 0);
            material.SetColor("_BaseColor", new Color(1, 1, 1, 0.5f));
            material.SetFloat("_EnvironmentReflections", 1);
            material.SetFloat("_ProbeReflections", 0);
            SetPlanarSource(true, false);
            Color transparentOff = fixture.Render(material, "reflection-planar-transparent-off")[Center];
            SetPlanarSource(true);
            Color transparentOn = fixture.Render(material, "reflection-planar-transparent-on")[Center];
            Require(transparentOn.b - transparentOff.b > 0.1f, $"Premultiplied transparent material receives legacy MPB reflection {transparentOff}/{transparentOn}.");
            Debug.Log($"ENVIRONMENT_REFLECTION_RECEIVERS_OK {fixture.Mode} absent={absent} probe={probeOnly} planar={planarOnly} combined={combined} diffuseCapped={capped} directOff={noDirectSpecular} rejected={rejected} masterOff={masterOff}");
        }
        finally
        {
            RenderSettings.customReflectionTexture = oldCube;
            RenderSettings.defaultReflectionMode = oldReflectionMode;
            RenderSettings.reflectionIntensity = oldIntensity;
            Shader.SetGlobalTexture("_LILPBRPlanarReflectionTexture", oldPlanarTexture);
            Shader.SetGlobalVector("_LILPBRPlanarReflectionParams", oldPlanarParams);
            Object.DestroyImmediate(cube);
        }
    }
    static float Difference(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b));

    static bool IsBlue(Color c) => c.b > 0.025f && Mathf.Max(c.r, c.g) < c.b * 0.25f;
    static bool IsGreen(Color c) => c.g > 0.15f && Mathf.Max(c.r, c.b) < c.g * 0.25f;
    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Environment graphics smoke: " + message);
    }

    sealed class Fixture : IDisposable
    {
        readonly RenderTexture target = new(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        readonly Texture2D readback = new(Size, Size, TextureFormat.RGBAFloat, false, true);
        readonly UniversalRendererData renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        readonly UniversalRenderPipelineAsset pipeline;
        readonly EnvironmentPassProbeFeature passProbe = ScriptableObject.CreateInstance<EnvironmentPassProbeFeature>();
        readonly string evidence;
        public readonly Camera Camera;
        public readonly Material Material;
        public readonly RenderingMode Mode;

        public Fixture(Shader shader, RenderingMode mode, string evidence)
        {
            Mode = mode;
            this.evidence = evidence;
            renderer.renderingMode = mode;
            renderer.rendererFeatures.Add(passProbe);
            pipeline = UniversalRenderPipelineAsset.Create(renderer);
            pipeline.renderScale = 1;
            pipeline.msaaSampleCount = 1;
            pipeline.shadowDistance = 25;
            pipeline.shadowCascadeCount = 1;
            var properties = new SerializedObject(pipeline);
            properties.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            properties.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
            properties.FindProperty("m_AdditionalLightShadowsSupported").boolValue = true;
            properties.FindProperty("m_AdditionalLightsShadowmapResolution").intValue = 2048;
            properties.ApplyModifiedPropertiesWithoutUndo();

            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            Material = new Material(shader);
            Camera = new GameObject("environment camera").AddComponent<Camera>();
            Camera.transform.position = new Vector3(0, 0, -4);
            Camera.enabled = false;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            Camera.orthographic = true;
            Camera.orthographicSize = 1;
            Camera.allowHDR = true;
            Camera.allowMSAA = false;
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 25;
        }

        public Color[] Render(Material material, string name)
        {
            EnvironmentShaderGUI.SyncMaterial(material);
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(Camera, request), "URP single camera render request.");
            RenderPipeline.SubmitRenderRequest(Camera, request);
            RenderTexture previous = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                readback.Apply(false);
            }
            finally
            {
                RenderTexture.active = previous;
            }
            Color[] pixels = readback.GetPixels();
            if (name != null)
            {
                var png = new Texture2D(Size, Size, TextureFormat.RGBA32, false, false);
                try
                {
                    png.SetPixels(Array.ConvertAll(pixels, color => color.gamma));
                    png.Apply(false);
                    File.WriteAllBytes(Path.Combine(evidence, Mode + "-" + name + ".png"), png.EncodeToPNG());
                }
                finally
                {
                    Object.DestroyImmediate(png);
                }
            }
            return pixels;
        }

        public Color[] ReadGeometry(string tag, int attachmentIndex = 0)
        {
            using var pass = new EnvironmentPassProbeFeature.CapturePass(tag, Size);
            passProbe.Capture = pass;
            try
            {
                Render(Material, null);
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = pass.ColorTargets[attachmentIndex];
                    readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    readback.Apply(false);
                    return readback.GetPixels();
                }
                finally
                {
                    RenderTexture.active = previous;
                }
            }
            finally
            {
                passProbe.Capture = null;
            }
        }
        public void Dispose()
        {
            Object.DestroyImmediate(Camera.gameObject);
            Object.DestroyImmediate(Material);
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(renderer);
            Object.DestroyImmediate(passProbe);
        }
    }

    sealed class SceneObjects : IDisposable
    {
        readonly List<Object> contents = new();

        public MeshRenderer Primitive(string name, PrimitiveType shape, Material material)
        {
            var obj = GameObject.CreatePrimitive(shape);
            obj.name = name;
            contents.Add(obj);
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        public Light Light(string name, LightType type, Color color, float intensity)
        {
            var obj = new GameObject(name);
            contents.Add(obj);
            var light = obj.AddComponent<Light>();
            light.type = type;
            light.color = color;
            light.intensity = intensity;
            return light;
        }

        public Texture2D AlphaTexture()
        {
            var texture = new Texture2D(8, 1, TextureFormat.RGBA32, false, true)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels(Enumerable.Range(0, 8).Select(i => new Color(1, 1, 1, i % 2)).ToArray());
            texture.Apply(false);
            contents.Add(texture);
            return texture;
        }

        public void Dispose()
        {
            foreach (Object obj in contents) Object.DestroyImmediate(obj);
        }
    }

    sealed class ScopedMaterial : IDisposable
    {
        readonly Material material;

        public ScopedMaterial(Shader shader, out Material created)
        {
            created = material = new Material(shader);
        }

        public void Dispose() => Object.DestroyImmediate(material);
    }
}

public sealed class EnvironmentPassProbeFeature : ScriptableRendererFeature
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
        readonly ShaderTagId mode;
        readonly RTHandle[] colors;
        readonly RTHandle depth;
        public readonly RenderTexture[] ColorTargets;
        readonly RenderTexture depthTarget;

        public CapturePass(string tag, int size)
        {
            mode = new ShaderTagId(tag);
            int targetCount = tag switch
            {
                "HoGeometryBufferOutlineNormalDepth" => 2,
                "HoSurfaceBuffer" => 7,
                "HoObjectBuffer" => ObjectTargetCount(),
                _ => 1
            };
            ColorTargets = new RenderTexture[targetCount];
            colors = new RTHandle[targetCount];
            for (int i = 0; i < targetCount; ++i)
            {
                var target = new RenderTexture(size, size, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
                target.Create();
                ColorTargets[i] = target;
                colors[i] = RTHandles.Alloc(target);
            }
            depthTarget = new RenderTexture(size, size, 24, RenderTextureFormat.Depth);
            depthTarget.Create();
            depth = RTHandles.Alloc(depthTarget);
            renderPassEvent = RenderPassEvent.BeforeRenderingOpaques;
        }

        static int ObjectTargetCount()
        {
            int count = Shader.IsKeywordEnabled("_HO_OBJECT_BUFFER_MSAA") ? 1 : 3;
            return Shader.IsKeywordEnabled("_HO_OBJECT_BUFFER_SELECTION") ? count + 1 : count;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
        {
            var rendering = frameData.Get<UniversalRenderingData>();
            var camera = frameData.Get<UniversalCameraData>();
            var lights = frameData.Get<UniversalLightData>();
            var drawing = RenderingUtils.CreateDrawingSettings(mode, rendering, camera, lights, SortingCriteria.CommonOpaque);
            var filtering = new FilteringSettings(RenderQueueRange.opaque);
            using var builder = graph.AddRasterRenderPass<PassData>("Environment graphics probe: " + mode.name, out var pass);
            pass.Renderers = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filtering));
            builder.UseRendererList(pass.Renderers);
            for (int i = 0; i < colors.Length; ++i)
                builder.SetRenderAttachment(graph.ImportTexture(colors[i]), i, AccessFlags.WriteAll);
            builder.SetRenderAttachmentDepth(graph.ImportTexture(depth), AccessFlags.WriteAll);
            builder.AllowPassCulling(false);
            builder.SetRenderFunc(static (PassData data, RasterGraphContext context) =>
            {
                context.cmd.ClearRenderTarget(RTClearFlags.All, Color.clear, 1, 0);
                context.cmd.DrawRendererList(data.Renderers);
            });
        }

        public void Dispose()
        {
            for (int i = 0; i < colors.Length; ++i)
            {
                RTHandles.Release(colors[i]);
                Object.DestroyImmediate(ColorTargets[i]);
            }
            RTHandles.Release(depth);
            Object.DestroyImmediate(depthTarget);
        }

        sealed class PassData
        {
            public RendererListHandle Renderers;
        }
    }
}

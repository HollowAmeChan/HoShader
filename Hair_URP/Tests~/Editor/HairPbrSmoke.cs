using System;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HairPbrSmoke
{
    private const string Flow = "_HairFlowMap";
    private const string Shift = "_HairShiftMap";
    private const string PrimaryMask = "_HairPrimaryMask";
    private const string Mask = "_HairSecondaryMask";
    private const string Packed = "_HairPackedMap";
    private const string Mode = "_HairInputMode";
    private static readonly Vector2 Second = new Vector2(0.5f, 0);
    private static readonly Vector2 Tiling = new Vector2(0.5f, 1);

    public static void Run()
    {
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        GraphicsSettings.defaultRenderPipeline = UniversalRenderPipelineAsset.Create(renderer);
        QualitySettings.renderPipeline = GraphicsSettings.defaultRenderPipeline;
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader");
        Require(shader != null && shader.isSupported, "import Hair.shader");
        var material = new Material(shader);
        material.SetColor("_BaseColor", Color.black);
        material.SetFloat("_EnvironmentStrength", 0);
        material.SetFloat("_StrandAxis", 0);
        material.SetFloat("_SpecularNormalStrength", 0);
        material.SetFloat("_HairShiftStrength", 0.35f);
        material.SetColor("_PrimaryHighlightColor", Color.red);
        material.SetFloat("_PrimaryHighlightStrength", 0.5f);
        material.SetFloat("_PrimaryHighlightWidth", 0.13f);
        material.SetFloat("_PrimaryHighlightShift", -0.24f);
        material.SetColor("_SecondaryHighlightColor", Color.blue);
        material.SetFloat("_SecondaryHighlightStrength", 0.8f);
        material.SetFloat("_SecondaryHighlightWidth", 0.15f);
        material.SetFloat("_SecondaryHighlightShift", -0.24f);

        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1,-1), new Vector3(-1,1), new Vector3(1,1), new Vector3(1,-1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            tangents = new[] { new Vector4(1,0,0,-1), new Vector4(1,0,0,-1), new Vector4(1,0,0,-1), new Vector4(1,0,0,-1) },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        var hair = new GameObject("Hair PBR fixture");
        hair.AddComponent<MeshFilter>().sharedMesh = mesh;
        hair.AddComponent<MeshRenderer>().sharedMaterial = material;

        var camera = new GameObject("Hair PBR camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 1.25f;
        camera.allowHDR = true;
        var key = new GameObject("Hair PBR light").AddComponent<Light>();
        key.type = LightType.Directional;
        key.intensity = 1;
        key.transform.rotation = Quaternion.LookRotation(-(Quaternion.AngleAxis(-27, Vector3.up) * Vector3.back));
        RenderSettings.sun = key;

        var target = new RenderTexture(65, 65, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var capture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        Color Sample(int x = 32)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "URP render request");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture old = RenderTexture.active;
            RenderTexture.active = target;
            capture.ReadPixels(new Rect(x, 32, 1, 1), 0, 0);
            capture.Apply();
            RenderTexture.active = old;
            return capture.GetPixel(0, 0);
        }

        material.SetFloat(Mode, 0);
        Color independentDefault = Sample();
        material.SetFloat(Mode, 1);
        Color packedDefault = Sample();
        Equivalent(independentDefault, packedDefault, "unbound modes preserve UV-axis fallback");
        Require(independentDefault.r > 0.3f && independentDefault.b > 0.2f, "neutral default lobes " + independentDefault);

        var flow = MakeTexture(new Color32(255, 128, 0, 255), new Color32(128, 255, 0, 255));
        var shift = MakeTexture(new Color32(128, 0, 0, 255), new Color32(255, 0, 0, 255));
        var mask = MakeTexture(new Color32(255, 0, 0, 255), new Color32(0, 0, 0, 255));
        var packed = MakeTexture(new Color32(255, 128, 128, 255), new Color32(128, 255, 255, 0));
        material.SetTexture(Flow, flow);
        material.SetTexture(Shift, shift);
        material.SetTexture(Mask, mask);
        material.SetTexture(Packed, packed);
        foreach (string map in new[] { Flow, Shift, Mask, Packed })
            material.SetTextureScale(map, Tiling);

        // Select the second packed texel while the independent maps still read the first texel.
        material.SetTextureOffset(Packed, Second);
        material.SetFloat(Mode, 0);
        Color separateA = Sample();
        Equivalent(separateA, independentDefault, "explicit U flow equals neutral fallback U");
        material.SetFloat(Mode, 1);
        Color packedB = Sample();
        Require(Mathf.Abs(separateA.b - packedB.b) > 0.2f, "Packed transform and secondary alpha " + packedB);
        material.SetTextureOffset(Packed, Vector2.zero);
        Color packedA = Sample();
        Equivalent(separateA, packedA, "identical packed/independent channels");

        material.SetFloat(Mode, 0);
        Equivalent(separateA, Sample(), "switch back preserves independent maps and transforms");
        material.SetTextureOffset(Flow, Second);
        Color flowOnly = Sample();
        Require(separateA.r - flowOnly.r > 0.2f, "flow transform changes strand direction " + flowOnly);
        material.SetTextureOffset(Flow, Vector2.zero);
        material.SetTextureOffset(Shift, Second);
        Color shiftOnly = Sample();
        Require(separateA.r - shiftOnly.r > 0.2f, "shift transform displaces highlight " + shiftOnly);
        material.SetTextureOffset(Shift, Vector2.zero);
        material.SetTextureOffset(Mask, Second);
        Color maskOnly = Sample();
        Require(maskOnly.b < 0.01f && Mathf.Abs(maskOnly.r - separateA.r) < 0.003f, "secondary mask leaves primary unchanged " + maskOnly);

        material.SetTextureOffset(Flow, Second);
        material.SetTextureOffset(Shift, Second);
        Equivalent(packedB, Sample(), "identical second packed/independent channels");
        material.SetFloat(Mode, 1);
        Equivalent(packedA, Sample(), "switch back preserves packed map and transform");
        material.SetTextureOffset(Flow, Vector2.zero);
        material.SetTextureOffset(Shift, Vector2.zero);
        material.SetTextureOffset(Mask, Vector2.zero);
        // Invert the other channels so using any channel other than R fails.
        var primaryMask = MakeTexture(new Color32(255, 0, 0, 0), new Color32(0, 255, 255, 255));
        Color unmasked = default;
        Color masked = default;
        foreach (int inputMode in new[] { 0, 1 })
        {
            material.SetFloat(Mode, inputMode);
            material.SetTexture(PrimaryMask, Texture2D.whiteTexture);
            Equivalent(independentDefault, Sample(), "explicit white preserves the default primary and secondary lobes");

            material.SetTexture(PrimaryMask, primaryMask);
            unmasked = Sample(20);
            masked = Sample(44);
            Equivalent(independentDefault, unmasked, "R=1 retains both default lobes, mode " + inputMode);
            Require(masked.r < 0.01f && masked.g < 0.01f && masked.b > unmasked.b + 0.2f,
                "R=0 removes red and releases the secondary overlap, mode " + inputMode + ": " + masked);

            material.SetFloat("_PrimaryHighlightStrength", 0);
            Equivalent(masked, Sample(44), "secondary-only matches R=0, mode " + inputMode);
            material.SetFloat("_PrimaryHighlightStrength", 0.5f);

            material.SetTextureScale(PrimaryMask, Tiling);
            Equivalent(unmasked, Sample(44), "primary mask tiling moves the white texel over the same pixel");
            material.SetTextureOffset(PrimaryMask, Second);
            Equivalent(masked, Sample(44), "primary mask offset moves the black texel over the same pixel");
            material.SetTextureScale(PrimaryMask, Vector2.one);
            material.SetTextureOffset(PrimaryMask, Vector2.zero);
        }

        HairMaterialUtility.SetSurfaceMode(material, HairMaterialUtility.SurfaceMode.Transparent);
        material.SetFloat("_Opacity", 0.5f);
        Color transparentUnmasked = Sample(20);
        Color transparentMasked = Sample(44);
        Equivalent(unmasked * 0.5f, transparentUnmasked, "transparent Forward retains unmasked lobes at half opacity");
        Equivalent(masked * 0.5f, transparentMasked, "transparent Forward respects the primary mask at half opacity");
        Debug.Log($"HAIR_PRIMARY_MASK_GPU_OK {SystemInfo.graphicsDeviceType} white={unmasked} black={masked} transparent={transparentUnmasked}/{transparentMasked}");

        if (ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Hair.shader reported errors");
        Debug.Log($"HAIR_PBR_GPU_OK {SystemInfo.graphicsDeviceType} default={independentDefault} A={separateA} B={packedB} flow={flowOnly} shift={shiftOnly} mask={maskOnly}");
    }

    private static Texture2D MakeTexture(Color32 a, Color32 b)
    {
        var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(new[] { a, b });
        texture.Apply();
        return texture;
    }

    private static void Equivalent(Color a, Color b, string what)
    {
        Require(Mathf.Abs(a.r - b.r) < 0.003f && Mathf.Abs(a.g - b.g) < 0.003f && Mathf.Abs(a.b - b.b) < 0.003f,
            what + ": " + a.ToString("F5") + " / " + b.ToString("F5"));
    }

    private static void Require(bool pass, string what)
    {
        if (!pass)
            throw new InvalidOperationException("Hair PBR fixture: " + what);
    }
}

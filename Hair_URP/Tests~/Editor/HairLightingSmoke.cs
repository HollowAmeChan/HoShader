using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HairLightingSmoke
{
    public static void Run()
    {
        const string root = "Packages/com.hoshader.hair-urp/";
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        var shader = AssetDatabase.LoadAssetAtPath<Shader>(root + "Runtime/Shaders/Hair.shader");
        var importer = (ShaderImporter)AssetImporter.GetAtPath(root + "Runtime/Shaders/Hair.shader");
        var soft = LoadRamp(root, "Soft");
        var hard = LoadRamp(root, "Hard");
        var cool = LoadRamp(root, "Cool");
        Require(importer.GetDefaultTexture("_ShadowRamp") == soft, "default Soft ramp");

        var material = new Material(shader);
        material.SetFloat("_EnvironmentStrength", 0);
        material.SetFloat("_PrimaryHighlightStrength", 0);
        material.SetFloat("_SecondaryHighlightStrength", 0);
        var hair = new GameObject("Hair subject");
        var mesh = new Mesh();
        mesh.vertices = new[] { new Vector3(-1,-1,0), new Vector3(-1,1,0), new Vector3(1,1,0), new Vector3(1,-1,0) };
        mesh.normals = Array.ConvertAll(mesh.vertices, _ => Vector3.back);
        mesh.tangents = Array.ConvertAll(mesh.vertices, _ => new Vector4(1,0,0,-1));
        mesh.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        hair.AddComponent<MeshFilter>().sharedMesh = mesh;
        hair.AddComponent<MeshRenderer>().sharedMaterial = material;

        var camera = new GameObject("Hair camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0,0,-4);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 1.25f;
        camera.allowHDR = true;
        var target = new RenderTexture(65, 65, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var capture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        var light = new GameObject("Hair key light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1;
        RenderSettings.sun = light;

        void SetLight(float angle)
        {
            var direction = Quaternion.AngleAxis(angle, Vector3.up) * Vector3.back;
            light.transform.rotation = Quaternion.LookRotation(-direction);
        }
        Color Sample()
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "URP camera request");
            RenderPipeline.SubmitRenderRequest(camera, request);
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            capture.ReadPixels(new Rect(32,32,1,1),0,0);
            capture.Apply();
            RenderTexture.active = previous;
            return capture.GetPixel(0,0);
        }
        SetLight(80f);
        material.SetTexture("_ShadowRamp", soft);
        Color softSample = Sample();
        material.SetTexture("_ShadowRamp", hard);
        Color hardSample = Sample();
        Require(hardSample.r - softSample.r > 0.10f, $"ramp transition {softSample} / {hardSample}");
        SetLight(110f);
        material.SetTexture("_ShadowRamp", cool);
        Color coolSample = Sample();
        Require(coolSample.b - coolSample.r > 0.08f && coolSample.r > 0.05f, $"cool tint {coolSample}");

        material.SetFloat("_ShadowFloor", 0);
        material.SetTexture("_ShadowRamp", Texture2D.blackTexture);
        material.SetFloat("_StrandAxis", 0);
        material.SetFloat("_SpecularNormalStrength", 0);
        material.SetColor("_PrimaryHighlightColor", Color.red);
        material.SetFloat("_PrimaryHighlightStrength", 1);
        material.SetFloat("_PrimaryHighlightWidth", 0.13f);
        SetLight(-27f);
        material.SetFloat("_PrimaryHighlightShift", -0.24f);
        Color primaryPeak = Sample();
        material.SetFloat("_PrimaryHighlightShift", 0.24f);
        Color primaryShifted = Sample();
        Require(primaryPeak.r - primaryShifted.r > 0.4f && primaryPeak.g < 0.01f, $"primary peak {primaryPeak} / {primaryShifted}");
        material.SetFloat("_PrimaryHighlightStrength", 0);
        material.SetColor("_SecondaryHighlightColor", Color.blue);
        material.SetFloat("_SecondaryHighlightStrength", 0.8f);
        material.SetFloat("_SecondaryHighlightShift", -0.24f);
        Color secondaryPeak = Sample();
        material.SetFloat("_PrimaryHighlightShift", -0.24f);
        material.SetFloat("_PrimaryHighlightStrength", 1);
        Color both = Sample();
        Require(secondaryPeak.b > 0.35f && both.b < secondaryPeak.b * 0.2f && both.r > 0.4f,
            $"secondary overlap {secondaryPeak} / {both}");

        Debug.Log($"HAIR_LIGHTING_SMOKE_OK {SystemInfo.graphicsDeviceType} soft={softSample} hard={hardSample} cool={coolSample} peak={primaryPeak} shifted={primaryShifted} secondary={secondaryPeak} both={both}");

        material.SetFloat("_PrimaryHighlightStrength", 0);
        material.SetFloat("_SecondaryHighlightStrength", 0);
        material.SetTexture("_ShadowRamp", soft);
        SetLight(0);
        Color unoccluded = Sample();
        var halfVisibility = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        halfVisibility.SetPixel(0, 0, new Color(0.5f, 0.5f, 0.5f, 1));
        halfVisibility.Apply();
        material.SetTexture("_AOMap", halfVisibility);
        material.SetColor("_AODarkColor", Color.black);
        material.SetFloat("_AODarkStrength", 1);
        material.SetFloat("_AOInput", 1);
        Color baked = Sample();
        material.SetFloat("_AOInput", 2);
        Shader.SetGlobalFloat("_HoAOAvailable", 0);
        Color noRealtime = Sample();
        Shader.SetGlobalFloat("_HoAOAvailable", 1);
        Shader.SetGlobalTexture("_HoAOTexture", halfVisibility);
        material.SetFloat("_AOInput", 3);
        Color mixed = Sample();
        Shader.SetGlobalFloat("_HoAOAvailable", 0);
        Require(Math.Abs(baked.r - unoccluded.r * .5f) < .015f && Math.Abs(mixed.r - unoccluded.r * .25f) < .015f
            && Math.Abs(noRealtime.r - unoccluded.r) < .015f, $"AO off/baked/missing/mixed: {unoccluded}/{baked}/{noRealtime}/{mixed}");

        material.SetFloat("_AOInput", 0);
        material.SetFloat("_MainLightStrength", 0);
        material.SetFloat("_HoRimStrength", 1);
        Color noHoRim = Sample();
        material.SetTexture("_MatCapMap", Texture2D.whiteTexture);
        material.SetColor("_MatCapColor", Color.red);
        material.SetFloat("_MatCapStrength", 0.5f);
        Color matCap = Sample();
        Require(noHoRim.maxColorComponent < .015f && Math.Abs(matCap.r - .5f) < .02f && matCap.g < .015f,
            $"MatCap and stock Ho Rim fallback: {matCap}/{noHoRim}");
        material.SetFloat("_MatCapStrength", 0);
        mesh.normals = Array.ConvertAll(mesh.vertices, _ => Quaternion.AngleAxis(82f, Vector3.up) * Vector3.back);
        material.SetColor("_RimColor", Color.green);
        material.SetFloat("_RimStrength", 1);
        Color rim = Sample();
        Require(rim.g > .8f && rim.r < .015f && rim.b < .015f, $"material Rim {rim}");
        material.SetFloat("_RimStrength", 0);
        mesh.normals = Array.ConvertAll(mesh.vertices, _ => Vector3.back);

        var assetProperties = new SerializedObject(pipeline);
        assetProperties.FindProperty("m_AdditionalLightsRenderingMode").intValue = (int)LightRenderingMode.PerPixel;
        assetProperties.ApplyModifiedPropertiesWithoutUndo();
        var extraLight = new GameObject("Hair additional light").AddComponent<Light>();
        extraLight.type = LightType.Point;
        extraLight.transform.position = new Vector3(0, 0, -1.5f);
        extraLight.color = Color.blue;
        extraLight.intensity = 4;
        extraLight.range = 8;
        material.SetFloat("_AdditionalLightStrength", 1);
        Color additional = Sample();
        material.SetFloat("_AdditionalLightStrength", 0);
        Color additionalSuppressed = Sample();
        Require(additional.b > .1f && additionalSuppressed.maxColorComponent < .015f,
            $"additional lighting {additional}/{additionalSuppressed}");
        Debug.Log($"HAIR_EFFECTS_SMOKE_OK {SystemInfo.graphicsDeviceType} baked={baked} mixed={mixed} matcap={matCap} rim={rim} additional={additional}");
    }

    static Texture2D LoadRamp(string root, string name)
    {
        string path = root + "Runtime/Textures/Shadow" + name + ".png";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        Require(texture != null && texture.width == 256 && texture.height == 1 && texture.mipmapCount == 1, name + " ramp size");
        Require(importer != null && !importer.sRGBTexture && importer.wrapMode == TextureWrapMode.Clamp
            && texture.format == TextureFormat.RGBA32, name + " linear RGBA32 Clamp");
        return texture;
    }

    static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("Hair lighting smoke: " + message);
    }
}

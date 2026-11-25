using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Run in an isolated URP project. Geometry and lighting make each legacy Rim
// factor measurable independently of the underlying surface illumination.
public static class EnvironmentRimParity
{
    private const int Size = 64;
    private const float Tolerance = 0.006f;

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;
        RenderSettings.reflectionIntensity = 0;
        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        rendererData.renderingMode = RenderingMode.ForwardPlus;
        var pipeline = UniversalRenderPipelineAsset.Create(rendererData);
        pipeline.shadowDistance = 25;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        var camera = new GameObject("Rim camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 1;
        camera.farClipPlane = 25;

        var light = new GameObject("Rim key").AddComponent<Light>();
        light.type = LightType.Directional;
        light.shadows = LightShadows.Hard;
        light.intensity = 1;
        light.transform.rotation = Quaternion.LookRotation(Vector3.back);
        RenderSettings.sun = light;

        Shader shader = Shader.Find("HoShader/Environment URP");
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Environment shader unavailable.");
        var material = new Material(shader);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.SetFloat("_EnvironmentReflections", 0);
        material.SetFloat("_EnvironmentDiffuseStrength", 0);
        material.SetColor("_RimColor", Color.white);

        var quad = new GameObject("Rim surface");
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) },
            normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
            triangles = new[] { 0, 2, 1, 0, 3, 2 }
        };
        quad.AddComponent<MeshFilter>().sharedMesh = mesh;
        var meshRenderer = quad.AddComponent<MeshRenderer>();
        meshRenderer.sharedMaterial = material;
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;

        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var pixels = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        float Center()
        {
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var previous = RenderTexture.active;
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            pixels.Apply();
            RenderTexture.active = previous;
            return pixels.GetPixel(Size / 2, Size / 2).r;
        }

        AssertClose(Center(), 0, "default off");
        material.EnableKeyword("_ENVIRONMENT_RIM");
        AssertClose(Center(), 0, "material toggle off");
        material.SetFloat("_UseRim", 1);
        AssertClose(Center(), 0.5f, "neutral edge");

        const float viewDot = -0.325f;
        Vector3 midpointNormal = new Vector3(0, Mathf.Sqrt(1 - viewDot * viewDot), viewDot);
        mesh.normals = new[] { midpointNormal, midpointNormal, midpointNormal, midpointNormal };
        AssertClose(Center(), 0.25f, "width and softness ramp midpoint");
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };

        material.SetFloat("_RimMainStrength", 1);
        AssertClose(Center(), 0.96f, "foliage base tint and dielectric diffuse weighting");
        material.SetFloat("_RimShadowMask", 1);
        var caster = GameObject.CreatePrimitive(PrimitiveType.Cube);
        caster.transform.position = new Vector3(0, 0, 2);
        caster.transform.localScale = new Vector3(5, 5, 0.1f);
        caster.GetComponent<MeshRenderer>().sharedMaterial = new Material(shader);
        caster.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;
        AssertClose(Center(), 0, "resolved main-light shadow");
        material.SetFloat("_RimShadowMask", 0);
        AssertClose(Center(), 0.96f, "ignore main-light shadow");
        caster.SetActive(false);

        material.SetFloat("_RimDirStrength", 1);
        AssertClose(Center(), 0, "view-axis main light has no projected side");
        light.enabled = false;
        RenderSettings.sun = null;
        AssertClose(Center(), 0.96f, "no-main-light neutral fallback");
        material.SetFloat("_RimDirStrength", 0);

        material.SetFloat("_Metallic", 0.664f);
        material.SetFloat("_Reflectance", 0.025f);
        material.SetFloat("_RimMainStrength", 0.615f);
        material.SetFloat("_RimEnableLighting", 0);
        material.SetColor("_RimColor", new Color(1, 1, 1, 0.002f));
        float blade = Mathf.Lerp(0.5f, (1 - 0.025f) * (1 - 0.664f), 0.615f);
        AssertClose(Center(), blade, "blade diffuse weighting and unused tint alpha");

        var mask = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        mask.SetPixel(0, 0, new Color(0.5f, 1, 1, 0.4f));
        mask.Apply();
        material.SetTexture("_RimColorTex", mask);
        AssertClose(Center(), blade * 0.5f * 0.4f, "texture RGB tint and alpha mask");
        material.SetTexture("_RimColorTex", Texture2D.whiteTexture);

        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        AssertClose(Center(), 0, "masked backface");
        material.SetFloat("_RimBackfaceMask", 0);
        AssertClose(Center(), blade, "unmasked foliage backface");

        material.SetFloat("_Surface", 1);
        material.SetFloat("_ZWrite", 0);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetColor("_BaseColor", new Color(1, 1, 1, 0.25f));
        material.renderQueue = (int)RenderQueue.Transparent;
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        AssertClose(Center(), blade * 0.25f, "alpha blending weights Rim once");
        material.SetFloat("_SrcBlend", (float)BlendMode.One);
        material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
        AssertClose(Center(), blade * 0.25f, "premultiplied blending weights Rim once");

        if (ShaderUtil.ShaderHasError(shader))
            throw new InvalidOperationException("Environment Rim shader compiler error.");
        Debug.Log($"ENVIRONMENT_RIM_PARITY_OK blade={blade:F6} {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
    }

    private static void AssertClose(float actual, float expected, string label)
    {
        if (!float.IsFinite(actual) || Mathf.Abs(actual - expected) > Tolerance)
            throw new InvalidOperationException($"Environment Rim {label}: expected {expected:F6}, observed {actual:F6}.");
        Debug.Log($"ENVIRONMENT_RIM_CASE_OK {label}: {actual:F6}");
    }
}

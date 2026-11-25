using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Run in a disposable URP project with Environment_URP installed. To compare the
// two authored stage shaders, copy their original .shader files into the test project
// and pass -environmentRequireStageSkyReferences to the Editor.
public static class EnvironmentSkyParity
{
    private const int ImageSize = 96;
    private const int TextureSize = 16;
    private const float MaximumDifference = 0.004f;
    private static readonly Vector3[] FaceDirections =
    {
        Vector3.forward, Vector3.back, Vector3.right, Vector3.left, Vector3.up, Vector3.down
    };
    private static readonly string[] FaceProperties =
    {
        "_FrontTex", "_BackTex", "_LeftTex", "_RightTex", "_UpTex", "_DownTex"
    };

    public static void Run()
    {
        Require(SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null, "A GPU is required.");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        var oldPipeline = GraphicsSettings.defaultRenderPipeline;
        var oldQuality = QualitySettings.renderPipeline;
        var cameraObject = new GameObject("Sky parity camera");
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.fieldOfView = 78;
        camera.aspect = 1;
        camera.farClipPlane = 200;
        camera.backgroundColor = Color.black;

        var target = new RenderTexture(ImageSize, ImageSize, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var readback = new Texture2D(ImageSize, ImageSize, TextureFormat.RGBAFloat, false, true);
        var cube = CreateCubemap();
        try
        {
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            VerifyCubemap(camera, target, readback, cube);
            VerifySixSided(camera, target, readback);

            var legacyGradient = Shader.Find("Ho/MMD Stage Gradient Sky");
            var legacySphere = Shader.Find("Ho/MMD Stage Sky Sphere");
            bool requireLegacy = Array.IndexOf(System.Environment.GetCommandLineArgs(), "-environmentRequireStageSkyReferences") >= 0;
            Require(!requireLegacy || (legacyGradient != null && legacySphere != null), "Missing original project-authored sky shader.");
            if (legacyGradient != null)
                VerifyGradient(camera, target, readback, legacyGradient);
            if (legacySphere != null)
                VerifySphere(camera, target, readback, cube, legacySphere);

            Debug.Log($"ENVIRONMENT_SKY_PARITY_OK {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
        }
        finally
        {
            RenderSettings.skybox = null;
            GraphicsSettings.defaultRenderPipeline = oldPipeline;
            QualitySettings.renderPipeline = oldQuality;
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(cube);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(renderer);
        }
    }

    private static void VerifyCubemap(Camera camera, RenderTexture target, Texture2D readback, Cubemap cube)
    {
        WithMaterials(FindShader("Skybox/Cubemap"), FindShader("HoShader/Environment Cubemap Sky"), (legacy, current) =>
        {
            foreach (Material material in new[] { legacy, current })
            {
                material.SetTexture("_Tex", cube);
                material.SetColor("_Tint", new Color(0.39f, 0.6f, 0.68f, 1));
                material.SetFloat("_Exposure", 1.65f);
            }
            CompareSkyboxViews(camera, target, readback, legacy, current, "cubemap");
        });
    }

    private static void VerifySixSided(Camera camera, RenderTexture target, Texture2D readback)
    {
        var textures = new Texture2D[FaceProperties.Length];
        try
        {
            for (int face = 0; face < textures.Length; ++face)
            {
                textures[face] = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBAHalf, false, true);
                textures[face].SetPixels(MakePattern(face));
                textures[face].wrapMode = TextureWrapMode.Clamp;
                textures[face].Apply();
            }

            WithMaterials(FindShader("Skybox/6 Sided"), FindShader("HoShader/Environment 6 Sided Sky"), (legacy, current) =>
            {
                Require(legacy.passCount == 6 && current.passCount == 6, "Six face passes are required.");
                foreach (Material material in new[] { legacy, current })
                {
                    for (int face = 0; face < textures.Length; ++face)
                        material.SetTexture(FaceProperties[face], textures[face]);
                    material.SetColor("_Tint", new Color(0.47f, 0.56f, 0.35f, 1));
                    material.SetFloat("_Exposure", 1.28f);
                }
                CompareSkyboxViews(camera, target, readback, legacy, current, "six-sided");
            });
        }
        finally
        {
            foreach (Texture2D texture in textures)
                Object.DestroyImmediate(texture);
        }
    }

    private static void CompareSkyboxViews(Camera camera, RenderTexture target, Texture2D readback, Material legacy, Material current, string name)
    {
        foreach (float rotation in new[] { 0f, 67f })
        {
            legacy.SetFloat("_Rotation", rotation);
            current.SetFloat("_Rotation", rotation);
            float worst = 0;
            foreach (Vector3 direction in FaceDirections)
            {
                Vector3 up = Mathf.Abs(direction.y) > 0.5f ? Vector3.forward : Vector3.up;
                camera.transform.rotation = Quaternion.LookRotation(direction, up);
                worst = Mathf.Max(worst, CompareSkyboxes(camera, target, readback, legacy, current, $"{name} {rotation} {direction}"));
            }
            Debug.Log($"ENVIRONMENT_SKY_PROFILE_OK {name} rotation={rotation} maxDifference={worst:F7}");
        }
    }

    private static void VerifyGradient(Camera camera, RenderTexture target, Texture2D readback, Shader legacyShader)
    {
        WithMaterials(legacyShader, FindShader("HoShader/Environment Gradient Sky"), (legacy, current) =>
        {
            foreach (Material material in new[] { legacy, current })
            {
                material.SetColor("_Top", new Color(0.2f, 0.5f, 0.75f));
                material.SetColor("_Bottom", new Color(0.8f, 0.12f, 0.07f));
                material.SetFloat("_Exposure", 1.75f);
            }
            camera.transform.rotation = Quaternion.Euler(-18, 32, 14);
            float difference = CompareSkyboxes(camera, target, readback, legacy, current, "authored gradient");
            Debug.Log($"ENVIRONMENT_SKY_PROFILE_OK authored-gradient maxDifference={difference:F7}");
        });
    }

    private static void VerifySphere(Camera camera, RenderTexture target, Texture2D readback, Cubemap cube, Shader legacyShader)
    {
        var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        sphere.transform.localScale = Vector3.one * 30;
        var renderer = sphere.GetComponent<MeshRenderer>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.transform.rotation = Quaternion.Euler(-18, 32, 14);
        try
        {
            WithMaterials(legacyShader, FindShader("HoShader/Environment Sky Sphere"), (legacy, current) =>
            {
                foreach (Material material in new[] { legacy, current })
                {
                    material.SetColor("_Top", new Color(0.05f, 0.07f, 0.2f));
                    material.SetColor("_Horizon", new Color(0.39f, 0.2f, 0.12f));
                    material.SetColor("_SunColor", new Color(2.2f, 1.3f, 0.6f));
                    material.SetVector("_SunDirection", new Vector3(0.31f, 0.24f, 1));
                    material.SetFloat("_SunSize", 0.12f);
                    material.SetFloat("_Stars", 0.85f);
                    material.SetTexture("_HdrTex", cube);
                    material.SetFloat("_HdrExposure", 1.49f);
                    material.SetFloat("_HdrRotation", 49f);
                }

                foreach (float hdr in new[] { 0f, 1f })
                {
                    legacy.SetFloat("_UseHdr", hdr);
                    current.SetFloat("_UseHdr", hdr);
                    renderer.sharedMaterial = legacy;
                    Color[] reference = Render(camera, target, readback);
                    renderer.sharedMaterial = current;
                    Color[] actual = Render(camera, target, readback);
                    float difference = ComparePixels(reference, actual, "authored sky sphere");
                    Debug.Log($"ENVIRONMENT_SKY_PROFILE_OK authored-sphere hdr={hdr} maxDifference={difference:F7}");
                }
            });
        }
        finally
        {
            Object.DestroyImmediate(sphere);
        }
    }

    private static float CompareSkyboxes(Camera camera, RenderTexture target, Texture2D readback, Material legacy, Material current, string name)
    {
        RenderSettings.skybox = legacy;
        Color[] reference = Render(camera, target, readback);
        RenderSettings.skybox = current;
        Color[] actual = Render(camera, target, readback);
        return ComparePixels(reference, actual, name);
    }

    private static Color[] Render(Camera camera, RenderTexture target, Texture2D readback)
    {
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
        Require(RenderPipeline.SupportsRenderRequest(camera, request), "URP single camera render request unavailable.");
        RenderPipeline.SubmitRenderRequest(camera, request);
        var previous = RenderTexture.active;
        try
        {
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, ImageSize, ImageSize), 0, 0);
            readback.Apply();
            return readback.GetPixels();
        }
        finally
        {
            RenderTexture.active = previous;
        }
    }

    private static float ComparePixels(Color[] reference, Color[] actual, string name)
    {
        float worst = 0;
        float maximumColor = 0;
        for (int pixel = 0; pixel < reference.Length; ++pixel)
        {
            maximumColor = Mathf.Max(maximumColor, reference[pixel].maxColorComponent);
            float red = Mathf.Abs(reference[pixel].r - actual[pixel].r);
            float green = Mathf.Abs(reference[pixel].g - actual[pixel].g);
            float blue = Mathf.Abs(reference[pixel].b - actual[pixel].b);
            float difference = Mathf.Max(red, Mathf.Max(green, blue));
            if (!float.IsFinite(difference))
                throw new InvalidOperationException($"{name} pixel {pixel} is not finite.");
            worst = Mathf.Max(worst, difference);
        }
        Require(maximumColor > 0.03f, name + " reference did not render a sky.");
        Require(worst <= MaximumDifference, $"{name} maximum RGB difference {worst} exceeds {MaximumDifference}.");
        return worst;
    }

    private static Color[] MakePattern(int face)
    {
        var colors = new Color[TextureSize * TextureSize];
        for (int y = 0; y < TextureSize; ++y)
        for (int x = 0; x < TextureSize; ++x)
        {
            float u = (float)x / (TextureSize - 1);
            float v = (float)y / (TextureSize - 1);
            colors[y * TextureSize + x] = new Color(0.09f + 0.31f * face + 0.12f * u,
                0.24f + 0.16f * v, 0.18f + 0.29f * u * v, 1);
        }
        return colors;
    }

    private static Cubemap CreateCubemap()
    {
        var cube = new Cubemap(TextureSize, TextureFormat.RGBAHalf, false);
        for (int face = 0; face < 6; ++face)
            cube.SetPixels(MakePattern(face), (CubemapFace)face);
        cube.Apply();
        return cube;
    }

    private static Shader FindShader(string name)
    {
        Shader shader = Shader.Find(name);
        Require(shader != null && shader.isSupported, name + " is unavailable.");
        return shader;
    }

    private static void WithMaterials(Shader reference, Shader current, Action<Material, Material> check)
    {
        var legacyMaterial = new Material(reference);
        var currentMaterial = new Material(current);
        try
        {
            check(legacyMaterial, currentMaterial);
            Require(!ShaderUtil.ShaderHasError(current), current.name + " reports a shader compiler error.");
        }
        finally
        {
            RenderSettings.skybox = null;
            Object.DestroyImmediate(legacyMaterial);
            Object.DestroyImmediate(currentMaterial);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

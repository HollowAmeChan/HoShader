using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class HairTangentCorrectionSmoke
{
    private const string EnableCorrection = "_UseHairTangentCorrection";
    private const string CorrectionMap = "_HairTangentCorrectionMap";

    public static void Run()
    {
        using var fixture = new Fixture();
        Material material = fixture.Material;
        Require(material.HasProperty(EnableCorrection) && material.GetFloat(EnableCorrection) == 0,
            "correction defaults off");

        // Linear float textures allow an exact quarter turn. The identity case
        // also checks the actual midpoint code from the 8-bit bake.
        var quarterTurn = fixture.MakeData(new Color(0.5f, 1f, 1f, 1f));
        var flip = fixture.MakeData(new Color(1f, 0.5f, 0f, 1f));
        var turnedAndFlipped = fixture.MakeData(new Color(0.5f, 1f, 0f, 1f));
        var turnedAlphaZero = fixture.MakeData(new Color(0.5f, 1f, 1f, 0f));
        var invalidParity = fixture.MakeData(new Color(0.5f, 1f, 0.5f, 1f));
        var empty = fixture.MakeData(Color.clear);
        var identity = fixture.MakeData(new Color32(255, 128, 255, 255), TextureFormat.RGBA32);

        Color uncorrected = fixture.Sample();
        Require(uncorrected.r > 0.2f && uncorrected.g > 0.2f, "asymmetric MatCap is visible");
        material.SetTexture(CorrectionMap, quarterTurn);
        Unchanged(uncorrected, fixture.Sample(), "disabled with a populated map");
        material.SetTexture(CorrectionMap, null);
        material.SetFloat(EnableCorrection, 1);
        Unchanged(uncorrected, fixture.Sample(), "enabled without assigned map");
        foreach (var (texture, label) in new[] {
            (identity, "8-bit identity"), (empty, "uncovered black"), (invalidParity, "invalid parity")
        })
        {
            material.SetTexture(CorrectionMap, texture);
            Unchanged(uncorrected, fixture.Sample(), label);
        }

        Color rotated = fixture.CheckFrame("90 degree rotation", quarterTurn, Vector3.up, -1);
        material.SetTexture(CorrectionMap, turnedAlphaZero);
        Equivalent(rotated, fixture.Sample(), "valid RGB is independent of alpha");

        var tile = fixture.MakeData(new[] { Color.clear, new Color(0.5f, 1f, 1f, 1f) });
        tile.filterMode = FilterMode.Bilinear;
        material.SetTexture(CorrectionMap, tile);
        Unchanged(uncorrected, fixture.Sample(31), "uncovered texel on the left of the UV0 border");
        Equivalent(rotated, fixture.Sample(33), "rotated texel on the right of the UV0 border");
        fixture.CheckFrame("relative handedness flip", flip, Vector3.right, 1);
        fixture.CheckFrame("rotation and relative flip", turnedAndFlipped, Vector3.up, 1);

        fixture.SetReference(1, false, false);
        fixture.CheckFrame("mirrored reference UV", quarterTurn, Vector3.down, 1);
        fixture.SetReference(-1, true, false);
        fixture.CheckFrame("backface rotation", quarterTurn, Vector3.up, -1);
        fixture.CheckFrame("backface rotation and relative flip", turnedAndFlipped, Vector3.up, 1);
        fixture.SetReference(-1, false, true);
        fixture.CheckFrame("negative object scale", turnedAndFlipped, Vector3.up, 1);
        fixture.SetReference(-1, false, false);
        fixture.CheckInvalidTangentFrame(quarterTurn);

        material.SetTexture("_BumpMap", fixture.MakeData(new Color(0.5f, 0.5f, 1, 1)));
        material.SetFloat(EnableCorrection, 0);
        Color flat = fixture.Sample();
        material.SetTexture(CorrectionMap, turnedAndFlipped);
        material.SetFloat(EnableCorrection, 1);
        Equivalent(flat, fixture.Sample(), "flat mapped normal remains unchanged");

        // Switch from the normal diagnostic to the actual anisotropic lobe.
        material.SetFloat("_MatCapStrength", 0);
        material.SetFloat("_UseSpecular", 1);
        material.SetFloat("_MainLightStrength", 1);
        material.SetColor("_PrimaryHighlightColor", Color.red);
        material.SetFloat("_PrimaryHighlightStrength", 1);
        material.SetFloat("_PrimaryHighlightWidth", 0.13f);
        material.SetFloat("_PrimaryHighlightShift", -0.24f);
        material.SetFloat("_SecondaryHighlightStrength", 0);
        material.SetFloat("_SpecularNormalStrength", 0);
        material.SetFloat("_StrandAxis", 0);
        fixture.SetLight(Quaternion.AngleAxis(-27, Vector3.up) * Vector3.back);
        fixture.CheckFrame("U anisotropy follows rotated T", quarterTurn, Vector3.up, -1);
        material.SetFloat("_StrandAxis", 1);
        fixture.SetLight(Quaternion.AngleAxis(27, Vector3.right) * Vector3.back);
        fixture.CheckFrame("V anisotropy follows relative handedness", flip, Vector3.right, 1);

        Require(!ShaderUtil.ShaderHasError(material.shader), "Hair shader compiled");
        Debug.Log($"HAIR_TANGENT_CORRECTION_GPU_OK {SystemInfo.graphicsDeviceType} original={uncorrected} rotated={rotated} flat={flat}");
    }

    private sealed class Fixture : IDisposable
    {
        private readonly RenderPipelineAsset previousGraphicsPipeline = GraphicsSettings.defaultRenderPipeline;
        private readonly RenderPipelineAsset previousQualityPipeline = QualitySettings.renderPipeline;
        private readonly Light previousSun = RenderSettings.sun;
        private readonly UniversalRendererData rendererData;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly Mesh baseMesh = MakePlane();
        private readonly Mesh explicitMesh = MakePlane();
        private readonly GameObject subject = new("Hair correction fixture");
        private readonly GameObject cameraObject = new("Hair correction camera");
        private readonly GameObject lightObject = new("Hair correction light");
        private readonly RenderTexture target = new(65, 65, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        private readonly Texture2D readback = new(1, 1, TextureFormat.RGBAFloat, false, true);
        private readonly List<Texture2D> textures = new();
        private readonly Camera camera;
        private readonly Light light;
        private readonly MeshFilter filter;
        private bool reversed;

        public Material Material { get; }

        public Fixture()
        {
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader");
            Require(shader != null && shader.isSupported, "import Hair shader");
            Material = new Material(shader);
            Material.SetFloat("_Cull", (float)CullMode.Off);
            Material.SetColor("_BaseColor", Color.black);
            Material.SetFloat("_MainLightStrength", 0);
            Material.SetFloat("_EnvironmentStrength", 0);
            Material.SetFloat("_UseSpecular", 0);
            Material.SetFloat("_UseRim", 0);
            Material.SetFloat("_UseMatCap", 1);
            Material.SetFloat("_MatCapStrength", 1);
            Material.SetTexture("_MatCapMap", MakeMatCap());
            Material.SetTexture("_BumpMap", MakeData(new Color(0.775f, 0.60f, 1f, 1f)));

            filter = subject.AddComponent<MeshFilter>();
            subject.AddComponent<MeshRenderer>().sharedMaterial = Material;
            SetReference(-1, false, false);

            camera = cameraObject.AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -4);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.orthographic = true;
            camera.orthographicSize = 1.25f;
            camera.allowHDR = true;

            light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1;
            light.shadows = LightShadows.None;
            RenderSettings.sun = light;
        }

        public void SetReference(float hand, bool reverseWinding, bool negativeScale)
        {
            reversed = reverseWinding;
            SetFrame(baseMesh, Vector3.right, hand, reverseWinding);
            filter.sharedMesh = baseMesh;
            subject.transform.localScale = negativeScale ? new Vector3(-1, 1, 1) : Vector3.one;
        }

        public void SetLight(Vector3 direction) => light.transform.rotation = Quaternion.LookRotation(-direction);

        public Color CheckFrame(string label, Texture2D correction, Vector3 authoredTangent, float authoredHand)
        {
            filter.sharedMesh = baseMesh;
            Material.SetTexture(CorrectionMap, correction);
            Material.SetFloat(EnableCorrection, 0);
            Color original = Sample();
            Material.SetFloat(EnableCorrection, 1);
            Color corrected = Sample();

            SetFrame(explicitMesh, authoredTangent, authoredHand, reversed);
            filter.sharedMesh = explicitMesh;
            Material.SetFloat(EnableCorrection, 0);
            Color authored = Sample();

            Equivalent(corrected, authored, label);
            Require(Difference(corrected, original) > 0.12f, label + " has a visible contribution");
            filter.sharedMesh = baseMesh;
            Material.SetFloat(EnableCorrection, 1);
            Debug.Log($"HAIR_TANGENT_FRAME_OK {label} original={original} corrected={corrected} authored={authored}");
            return corrected;
        }

        public void CheckInvalidTangentFrame(Texture2D correction)
        {
            Material.SetTexture(CorrectionMap, correction);
            foreach (var (tangent, hand, label) in new[] {
                (Vector3.zero, -1f, "zero tangent"),
                (Vector3.right, 0f, "missing handedness"),
                (Vector3.back, -1f, "tangent parallel to the normal")
            })
            {
                SetFrame(baseMesh, tangent, hand, false);
                Material.SetFloat(EnableCorrection, 0);
                Color fallback = Sample();
                Material.SetFloat(EnableCorrection, 1);
                Unchanged(fallback, Sample(), label);
                Equivalent(new Color(0.5f, 0.5f, 0, 1), fallback, label + " uses the mesh normal");
                Debug.Log($"HAIR_TANGENT_FALLBACK_OK {label} uncorrected={fallback}");
            }

            SetReference(-1, false, false);
        }

        public Color Sample(int x = 32)
        {
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            Require(RenderPipeline.SupportsRenderRequest(camera, request), "URP render request");
            RenderPipeline.SubmitRenderRequest(camera, request);
            RenderTexture old = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(x, 32, 1, 1), 0, 0);
                readback.Apply();
                return readback.GetPixel(0, 0);
            }
            finally
            {
                RenderTexture.active = old;
            }
        }

        public Texture2D MakeData(Color pixel, TextureFormat format = TextureFormat.RGBAFloat) =>
            MakeData(new[] { pixel }, format);

        public Texture2D MakeData(Color[] pixels, TextureFormat format = TextureFormat.RGBAFloat)
        {
            var texture = new Texture2D(pixels.Length, 1, format, false, true);
            texture.SetPixels(pixels);
            texture.Apply();
            textures.Add(texture);
            return texture;
        }

        private Texture2D MakeMatCap()
        {
            const int size = 16;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            for (int y = 0; y < size; ++y)
            for (int x = 0; x < size; ++x)
                texture.SetPixel(x, y, new Color((x + 0.5f) / size, (y + 0.5f) / size, 0, 1));
            texture.Apply();
            textures.Add(texture);
            return texture;
        }

        private static Mesh MakePlane()
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) },
                normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
                uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right }
            };
            return mesh;
        }

        private static void SetFrame(Mesh mesh, Vector3 tangent, float hand, bool reverseWinding)
        {
            var value = new Vector4(tangent.x, tangent.y, tangent.z, hand);
            mesh.tangents = new[] { value, value, value, value };
            mesh.triangles = reverseWinding ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
        }

        public void Dispose()
        {
            RenderSettings.sun = previousSun;
            Object.DestroyImmediate(subject);
            Object.DestroyImmediate(cameraObject);
            Object.DestroyImmediate(lightObject);
            Object.DestroyImmediate(baseMesh);
            Object.DestroyImmediate(explicitMesh);
            Object.DestroyImmediate(Material);
            foreach (Texture2D texture in textures)
                Object.DestroyImmediate(texture);
            Object.DestroyImmediate(readback);
            target.Release();
            Object.DestroyImmediate(target);
            QualitySettings.renderPipeline = previousQualityPipeline;
            GraphicsSettings.defaultRenderPipeline = previousGraphicsPipeline;
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(rendererData);
        }
    }

    private static float Difference(Color a, Color b) =>
        Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));

    private static void Unchanged(Color actual, Color expected, string description) =>
        Require(Difference(actual, expected) == 0f, description + " must preserve RGB exactly");

    private static void Equivalent(Color actual, Color expected, string description) =>
        Require(Difference(actual, expected) < 0.003f, description + ": " + actual.ToString("F5") + " / " + expected.ToString("F5"));

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("Hair tangent correction fixture: " + message);
    }
}

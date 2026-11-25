using System;
using HoShader.EnvironmentURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

public static class EnvironmentMetaSmoke
{
    const int Size = 32;
    static readonly Color Sentinel = new(0.29f, 0.11f, 0.17f, 1);

    public static void Run()
    {
        var originalDefault = GraphicsSettings.defaultRenderPipeline;
        var originalQuality = QualitySettings.renderPipeline;
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;
        Shader shader = Shader.Find("HoShader/Environment URP");
        Require(shader != null && shader.isSupported, "Shader is installed.");

        var material = new Material(shader);
        var texture = new Texture2D(2, 1, TextureFormat.RGBA32, false, true)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 1), new Vector3(1, 1), new Vector3(1, -1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        var camera = new GameObject("Environment Meta camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.orthographic = true;
        camera.orthographicSize = 1.25f;
        camera.aspect = 1;
        var output = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        try
        {
            var albedo = new Color(0.4f, 0.6f, 0.8f, 1);
            var emission = new Color(1.5f, 0.25f, 0, 1);
            material.SetColor("_BaseColor", albedo);
            material.SetColor("_EmissionColor", emission);
            material.SetFloat("_Metallic", 0);
            material.SetFloat("_Reflectance", 0);
            texture.SetPixels(new[] { new Color(1, 1, 1, 0), Color.white });
            texture.Apply(false);
            material.SetTexture("_BaseMap", texture);
            output.Create();

            (Color left, Color right) ReadMeta(bool emits)
            {
                EnvironmentShaderGUI.SyncMaterial(material);
                int pass = material.FindPass("Meta");
                Require(pass >= 0, "Meta pass is available.");
                ShaderUtil.CompilePass(material, pass, true);
                using var commands = new CommandBuffer { name = "Environment bake input probe" };
                commands.SetRenderTarget(output);
                commands.ClearRenderTarget(true, true, Sentinel);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                commands.SetGlobalVector("unity_MetaVertexControl", Vector4.zero);
                commands.SetGlobalVector("unity_MetaFragmentControl", emits ? new Vector4(0, 1, 0, 0) : new Vector4(1, 0, 0, 0));
                commands.SetGlobalFloat("unity_OneOverOutputBoost", 1);
                commands.SetGlobalFloat("unity_MaxOutputValue", 4);
                commands.SetGlobalFloat("unity_UseLinearSpace", 1);
                commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass);
                Graphics.ExecuteCommandBuffer(commands);
                var request = AsyncGPUReadback.Request(output);
                request.WaitForCompletion();
                Require(!request.hasError, "Meta render target readback.");
                var pixels = request.GetData<Color>();
                return (pixels[(Size / 2) * Size + 10], pixels[(Size / 2) * Size + 22]);
            }

            var opaque = ReadMeta(emits: false);
            Require(Matches(opaque.left, albedo) && Matches(opaque.right, albedo), "Opaque albedo " + opaque);
            var opaqueEmission = ReadMeta(emits: true);
            Require(Matches(opaqueEmission.left, emission) && Matches(opaqueEmission.right, emission), "HDR emission " + opaqueEmission);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", 0.5f);
            var cutout = ReadMeta(emits: false);
            var cutoutEmission = ReadMeta(emits: true);
            Require(Matches(cutout.left, Sentinel) && Matches(cutout.right, albedo), "Cutout albedo " + cutout);
            Require(Matches(cutoutEmission.left, Sentinel) && Matches(cutoutEmission.right, emission), "Cutout emission " + cutoutEmission);
            Require(!ShaderUtil.ShaderHasError(shader), "Shader compiler reports errors.");
            Debug.Log($"ENVIRONMENT_META_GPU_OK {SystemInfo.graphicsDeviceType} opaque={opaque} emission={opaqueEmission} cutout={cutout} cutoutEmission={cutoutEmission}");
        }
        finally
        {
            GraphicsSettings.defaultRenderPipeline = originalDefault;
            QualitySettings.renderPipeline = originalQuality;
            output.Release();
            Object.DestroyImmediate(output);
            Object.DestroyImmediate(camera.gameObject);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(pipeline);
            Object.DestroyImmediate(renderer);
        }
    }

    static bool Matches(Color a, Color b) =>
        Mathf.Abs(a.r - b.r) < 0.005f && Mathf.Abs(a.g - b.g) < 0.005f && Mathf.Abs(a.b - b.b) < 0.005f;

    static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Environment Meta: " + message);
    }
}

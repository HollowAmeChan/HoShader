using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

public static class EnvironmentTransparentHoCoverage
{
    private const int Size = 48;

    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("The coverage test requires a GPU.");
        Shader shader = Shader.Find("HoShader/Environment URP");
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Environment shader unavailable.");

        var material = new Material(shader);
        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(1, 1, 0), new Vector3(-1, 1, 0) },
            normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
            uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up },
            triangles = new[] { 0, 2, 1, 0, 3, 2 }
        };
        var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var image = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
        var alphaTexture = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
        alphaTexture.SetPixel(0, 0, new Color(1, 1, 1, 0.25f));
        alphaTexture.Apply();

        try
        {
            material.SetFloat("_Cull", (float)CullMode.Off);
            int geometryPass = material.FindPass("HO_GEOMETRY_BUFFER");
            int depthNormalsPass = material.FindPass("DepthNormals");
            if (geometryPass < 0 || depthNormalsPass < 0)
                throw new InvalidOperationException("Missing expected shader passes.");

            Color RenderPass(int pass)
            {
                ShaderUtil.CompilePass(material, pass, true);
                using var commands = new CommandBuffer { name = "Environment transparent coverage probe" };
                commands.SetRenderTarget(target);
                commands.ClearRenderTarget(true, true, Color.clear);
                Matrix4x4 view = Matrix4x4.Translate(new Vector3(0, 0, -3));
                Matrix4x4 projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-1, 1, -1, 1, 0.1f, 20), true);
                commands.SetViewProjectionMatrices(view, projection);
                commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass);
                Graphics.ExecuteCommandBuffer(commands);
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    image.Apply(false, false);
                    return image.GetPixel(Size / 2, Size / 2);
                }
                finally
                {
                    RenderTexture.active = previous;
                }
            }

            AssertCoverage(RenderPass(geometryPass), true, "opaque control");
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Cutoff", 0.001f);
            material.SetFloat("_SubpassCutoff", 0.5f);
            material.SetTexture("_BaseMap", alphaTexture);
            material.SetColor("_BaseColor", new Color(1, 1, 1, 0.22f));
            AssertCoverage(RenderPass(geometryPass), false, "transparent default exclusion");

            material.SetFloat("_TransparentHoCoverage", 1);
            AssertCoverage(RenderPass(geometryPass), true, "positive opacity without alpha clip keyword");
            material.EnableKeyword("_ALPHATEST_ON");
            AssertCoverage(RenderPass(geometryPass), true, "forward cutoff overrides different standard subpass cutoff");
            AssertCoverage(RenderPass(depthNormalsPass), false, "stock depth normals still use subpass cutoff");

            material.SetFloat("_Cutoff", 0.06f);
            AssertCoverage(RenderPass(geometryPass), false, "combined texture and tint opacity below forward cutoff");
            material.SetFloat("_Cutoff", 0);
            material.SetColor("_BaseColor", new Color(1, 1, 1, 0));
            AssertCoverage(RenderPass(geometryPass), false, "zero opacity even with zero cutoff");
            if (ShaderUtil.ShaderHasError(shader))
                throw new InvalidOperationException("Environment shader compiler error.");
            Debug.Log($"ENVIRONMENT_TRANSPARENT_HO_COVERAGE_OK {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
        }
        finally
        {
            target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(alphaTexture);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
        }
    }

    private static void AssertCoverage(Color pixel, bool expected, string label)
    {
        bool covered = pixel.maxColorComponent > 0.05f;
        if (covered != expected)
            throw new InvalidOperationException($"{label}: expected coverage={expected}, observed {pixel}.");
        Debug.Log($"ENVIRONMENT_TRANSPARENT_HO_COVERAGE_CASE {label}: {pixel}");
    }
}

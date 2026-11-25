using System;
using HoShader.HairURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Mode = HoShader.HairURP.Editor.HairShaderGUI.SurfaceMode;

public static class HairAlphaForwardSmoke
{
    public static void Run()
    {
        var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
        GraphicsSettings.defaultRenderPipeline = UniversalRenderPipelineAsset.Create(rendererData);
        QualitySettings.renderPipeline = GraphicsSettings.defaultRenderPipeline;
        ShaderUtil.allowAsyncCompilation = false;
        Shader.SetGlobalFloat("_HoOITActive", 0);
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader");
        Require(shader != null && shader.isSupported, "Hair.shader");
        var front = FlatHair(shader, Color.red);
        var back = FlatHair(shader, Color.blue);
        HairShaderGUI.SetSurfaceMode(back, Mode.Opaque);
        var coverage = MakeTexture(new Color32(255, 255, 255, 64), new Color32(255, 255, 255, 192));
        front.SetTexture("_BaseMap", coverage);
        front.SetFloat("_Cutoff", 0.5f);
        front.SetFloat("_Opacity", 0.5f);
        front.SetFloat("_UseHoOIT", 1);
        var band = MakeTexture(new Color32(255, 0, 0, 255), new Color32(0, 0, 0, 255));
        front.SetTexture("_CardLineMap", band);
        front.SetTextureScale("_CardLineMap", new Vector2(0.5f, 1));
        front.SetColor("_CardLineColor", new Color(0.2f, 1, 1, 1));
        front.SetFloat("_CardLineStrength", 1);

        var mesh = new Mesh
        {
            vertices = new[] { new Vector3(-1,-1), new Vector3(-1,1), new Vector3(1,1), new Vector3(1,-1) },
            normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back },
            tangents = new[] { new Vector4(1,0,0,-1), new Vector4(1,0,0,-1), new Vector4(1,0,0,-1), new Vector4(1,0,0,-1) },
            uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right },
            triangles = new[] { 0, 1, 2, 0, 2, 3 }
        };
        MakeCard(mesh, back, 1);
        var frontRenderer = MakeCard(mesh, front, 0);
        var camera = new GameObject("Alpha camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0, 0, -4);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographic = true;
        camera.orthographicSize = 1.25f;
        camera.allowHDR = true;

        (Color left, Color right) Sample()
        {
            var target = new RenderTexture(65, 65, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            target.Create();
            using var cmd = new CommandBuffer();
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(true, true, Color.black);
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            ShaderUtil.CompilePass(back, back.FindPass("Forward"), true);
            cmd.DrawMesh(mesh, Matrix4x4.Translate(Vector3.forward), back, 0, back.FindPass("Forward"));
            if (frontRenderer.enabled)
            {
                ShaderUtil.CompilePass(front, front.FindPass("Forward"), true);
                cmd.DrawMesh(mesh, Matrix4x4.identity, front, 0, front.FindPass("Forward"));
            }
            Graphics.ExecuteCommandBuffer(cmd);
            var read = AsyncGPUReadback.Request(target);
            read.WaitForCompletion();
            Require(!read.hasError, "color readback");
            var pixels = read.GetData<Color>();
            var result = (pixels[32*65 + 19], pixels[32*65 + 45]);
            UnityEngine.Object.DestroyImmediate(target);
            return result;
        }

        frontRenderer.enabled = false;
        var background = Sample();
        Match(background.left, 0, 1, "background control left");
        Match(background.right, 0, 1, "background control right");
        frontRenderer.enabled = true;

        HairShaderGUI.SetSurfaceMode(front, Mode.Opaque);
        var opaque = Sample();
        Match(opaque.left, 1, 0, "opaque ignores texture alpha and card line");
        Match(opaque.right, 1, 0, "opaque coverage");
        HairShaderGUI.SetSurfaceMode(front, Mode.Cutout);
        var cutout = Sample();
        Debug.Log($"HAIR_ALPHA_CUTOUT_PROBE mode={front.GetFloat("_SurfaceMode")} clip={front.IsKeywordEnabled("_ALPHATEST_ON")} queue={front.renderQueue} color={cutout}");
        Match(cutout.left, 0, 1, "cutout reveals background below threshold");
        Match(cutout.right, 0.2f, 0, "cutout retains band above threshold");
        HairShaderGUI.SetSurfaceMode(front, Mode.Transparent);
        var transparentBand = Sample();
        Match(transparentBand.left, 0.2f * 32 / 255, 1f - 32f / 255, "transparent band below cutoff");
        Match(transparentBand.right, 0.2f * 96 / 255, 1f - 96f / 255, "transparent band above cutoff");
        front.SetTextureOffset("_CardLineMap", new Vector2(0.5f, 0));
        var transparent = Sample();
        Match(transparent.left, 32f / 255, 1f - 32f / 255, "transparent fallback blend below cutoff");
        Match(transparent.right, 96f / 255, 1f - 96f / 255, "transparent fallback blend above cutoff");

        var depthTarget = new RenderTexture(33, 33, 24, RenderTextureFormat.RFloat, RenderTextureReadWrite.Linear);
        depthTarget.Create();
        int depthPass = front.FindPass("DepthOnly");
        float ReadDepth()
        {
            using var cmd = new CommandBuffer();
            cmd.SetRenderTarget(depthTarget);
            cmd.ClearRenderTarget(true, true, new Color(0.374f, 0, 0, 0));
            cmd.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
            cmd.DrawMesh(mesh, Matrix4x4.identity, front, 0, depthPass);
            Graphics.ExecuteCommandBuffer(cmd);
            var result = AsyncGPUReadback.Request(depthTarget);
            result.WaitForCompletion();
            Require(!result.hasError, "DepthOnly async readback");
            return result.GetData<float>()[16 * 33 + 16];
        }
        float transparentDepth = ReadDepth();
        HairShaderGUI.SetSurfaceMode(front, Mode.Opaque);
        float opaqueDepth = ReadDepth();
        Require(Mathf.Abs(transparentDepth - 0.374f) < 0.0001f, "transparent DepthOnly unchanged " + transparentDepth);
        Require(Mathf.Abs(opaqueDepth - 0.374f) > 0.1f, "opaque DepthOnly writes " + opaqueDepth);
        Require(!ShaderUtil.ShaderHasError(shader), "Hair shaders compiled");
        Debug.Log($"HAIR_ALPHA_GPU_OK cutout={cutout} transparent={transparent} band={transparentBand} depth={transparentDepth}/{opaqueDepth}");
    }

    private static Material FlatHair(Shader shader, Color color)
    {
        var material = new Material(shader);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.SetColor("_BaseColor", Color.black);
        material.SetFloat("_EnvironmentStrength", 0);
        material.SetFloat("_PrimaryHighlightStrength", 0);
        material.SetFloat("_SecondaryHighlightStrength", 0);
        material.SetTexture("_MatCapMap", Texture2D.whiteTexture);
        material.SetColor("_MatCapColor", color);
        material.SetFloat("_MatCapStrength", 1);
        return material;
    }

    private static MeshRenderer MakeCard(Mesh mesh, Material material, float z)
    {
        var obj = new GameObject("Hair alpha card");
        obj.transform.position = new Vector3(0, 0, z);
        obj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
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

    private static void Match(Color actual, float red, float blue, string what)
    {
        Require(Mathf.Abs(actual.r - red) < 0.006f && Mathf.Abs(actual.b - blue) < 0.006f, what + " actual " + actual.ToString("F5"));
    }

    private static void Require(bool pass, string what)
    {
        if (!pass)
            throw new InvalidOperationException("Hair alpha fixture: " + what);
    }
}

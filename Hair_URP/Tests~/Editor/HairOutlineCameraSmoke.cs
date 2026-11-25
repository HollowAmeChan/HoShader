using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class HairOutlineCameraSmoke
{
    static readonly string EvidenceRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/HairOutlineEvidence"));
    static readonly Color Blue = new(0f, 0f, 1f, 1f);
    static readonly Color Green = new(0f, 1f, 0f, 1f);

    public static void Run()
    {
        Directory.CreateDirectory(EvidenceRoot);
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        var pipeline = UniversalRenderPipelineAsset.Create(renderer);
        pipeline.renderScale = 1f;
        pipeline.msaaSampleCount = 1;
        GraphicsSettings.defaultRenderPipeline = pipeline;
        QualitySettings.renderPipeline = pipeline;

        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Packages/com.hoshader.hair-urp/Runtime/Shaders/Hair.shader");
        Require(shader != null && shader.isSupported, "Hair shader supported");
        var material = new Material(shader);
        material.SetColor("_BaseColor", Blue);
        material.SetColor("_OutlineColor", Green);
        material.SetFloat("_EnvironmentStrength", 0f);
        material.SetFloat("_PrimaryHighlightStrength", 0f);
        material.SetFloat("_SecondaryHighlightStrength", 0f);
        Require(material.GetFloat("_OutlineWidth") == 0f, "outline disabled by default");

        var subject = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        subject.name = "solid hair sphere";
        subject.GetComponent<Renderer>().sharedMaterial = material;

        var camera = new GameObject("Hair outline camera").AddComponent<Camera>();
        camera.transform.position = new Vector3(0f,0f,-3f);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.orthographicSize = 1.1f;
        camera.fieldOfView = 42f;
        camera.allowHDR = true;
        camera.allowMSAA = false;

        var light = new GameObject("key light").AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1f;
        light.shadows = LightShadows.None;
        RenderSettings.sun = light;

        foreach (var fixture in new[] {
            (name:"ortho-wide", width:192, height:128, ortho:true, distance:3f),
            (name:"perspective-tall", width:128, height:192, ortho:false, distance:3f),
            (name:"perspective-far", width:192, height:128, ortho:false, distance:6f)
        })
        {
            camera.orthographic = fixture.ortho;
            camera.transform.position = new Vector3(0f,0f,-fixture.distance);
            camera.aspect = (float)fixture.width / fixture.height;
            using var resources = new CaptureResources(fixture.width, fixture.height);
            _ = Render(camera, resources, null);

            material.SetFloat("_OutlineWidth", 0f);
            var off = Render(camera, resources, fixture.name + "-off");
            Require(IsFill(off[resources.Center]) && off.Count(IsOutline) == 0, "Forward body and no outline at width zero " + fixture.name);

            material.SetFloat("_OutlineWidth", 4f);
            var on = Render(camera, resources, fixture.name + "-on");
            Require(IsFill(on[resources.Center]) && on.Count(IsOutline) > 40, "Forward + SRPDefaultUnlit both rasterized " + fixture.name);
            int[] runs = MeasureAxes(off, on, resources);
            Require(runs.All(width => width >= 3 && width <= 5), "4 px outline runs " + string.Join(",", runs) + " " + fixture.name);

            material.SetFloat("_OutlineMaskStrength", 1f);
            material.SetTexture("_OutlineMask", Texture2D.blackTexture);
            var mask = Render(camera, resources, fixture.name + "-mask-red-zero");
            Require(mask.Count(IsOutline) == 0 && IsFill(mask[resources.Center]), "R=0 disables expansion and keeps body " + fixture.name);
            material.SetFloat("_OutlineMaskStrength", 0f);

            material.EnableKeyword("_ALPHATEST_ON");
            var invisible = new Texture2D(1, 1, TextureFormat.RGBA32, false, true);
            invisible.SetPixel(0, 0, new Color(1f,1f,1f,0f));
            invisible.Apply();
            material.SetTexture("_BaseMap", invisible);
            var clipped = Render(camera, resources, fixture.name + "-alpha-clipped");
            Require(clipped.Count(IsFill) == 0 && clipped.Count(IsOutline) == 0, "Alpha clipping shared by Forward and Outline " + fixture.name);
            material.DisableKeyword("_ALPHATEST_ON");
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            UnityEngine.Object.DestroyImmediate(invisible);

            Debug.Log($"HAIR_OUTLINE_CAMERA_CASE {fixture.name} fill={on.Count(IsFill)} outline={on.Count(IsOutline)} axisPx={string.Join(",",runs)} maskedGreen={mask.Count(IsOutline)} clippedBlue={clipped.Count(IsFill)} clippedGreen={clipped.Count(IsOutline)}");
        }

        Require(!ShaderUtil.ShaderHasError(shader), "Shader compiler reported errors");
        Debug.Log($"HAIR_OUTLINE_CAMERA_OK {Application.unityVersion} {SystemInfo.graphicsDeviceType}");
    }

    sealed class CaptureResources : IDisposable
    {
        public readonly RenderTexture Target;
        public readonly Texture2D Readback;
        public readonly int Width, Height, Center;
        public CaptureResources(int width, int height)
        {
            Width = width;
            Height = height;
            Center = (height / 2 * width) + width / 2;
            Target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            Readback = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
        }

        public void Dispose()
        {
            Target.Release();
            UnityEngine.Object.DestroyImmediate(Target);
            UnityEngine.Object.DestroyImmediate(Readback);
        }
    }

    static Color[] Render(Camera camera, CaptureResources resources, string image)
    {
        var request = new UniversalRenderPipeline.SingleCameraRequest { destination = resources.Target };
        Require(RenderPipeline.SupportsRenderRequest(camera, request), "camera render request");
        RenderPipeline.SubmitRenderRequest(camera, request);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = resources.Target;
        resources.Readback.ReadPixels(new Rect(0, 0, resources.Width, resources.Height), 0, 0);
        resources.Readback.Apply();
        RenderTexture.active = previous;
        Color[] pixels = resources.Readback.GetPixels();
        if (image != null)
        {
            var png = new Texture2D(resources.Width, resources.Height, TextureFormat.RGBA32, false, true);
            png.SetPixels(pixels);
            png.Apply();
            File.WriteAllBytes(Path.Combine(EvidenceRoot, image + ".png"), png.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(png);
        }
        return pixels;
    }

    static int[] MeasureAxes(Color[] off, Color[] on, CaptureResources capture)
    {
        var widths = new int[4];
        var steps = new[] { -1, 1, -capture.Width, capture.Width };
        for (int axis = 0; axis < steps.Length; axis++)
        {
            int cursor = capture.Center;
            for (int distance = 0; distance < Math.Min(capture.Width, capture.Height) / 2 - 1; ++distance)
            {
                if (!IsFill(off[cursor]) && IsOutline(on[cursor]))
                    ++widths[axis];
                cursor += steps[axis];
            }
        }
        return widths;
    }

    static bool IsFill(Color sample) => sample.b > 0.01f && sample.g < 0.05f && sample.r < 0.05f;
    static bool IsOutline(Color sample) => sample.g > 0.5f && sample.b < 0.05f && sample.r < 0.05f;
    static void Require(bool condition, string context)
    {
        if (!condition)
            throw new InvalidOperationException(context);
    }
}

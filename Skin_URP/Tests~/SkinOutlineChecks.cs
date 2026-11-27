using System;
using System.Runtime.InteropServices;
using HoShader.SkinStylizedURP.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

// Copy this file and SkinHoBufferReadback.cs to an isolated project's Assets/Editor.
public static class SkinOutlineChecks
{
    private const int Size = 129;
    private const int TestLayer = 31;
    private const uint Owner = 0xABCD;
    private const float SemanticWeight = 0.6f;
    private const float ExpectedSemantic = SemanticWeight * 0.5f;
    private const string OutlineMode = "SRPDefaultUnlit";
    private const string OutlineBufferMode = "HoGeometryBufferOutlineNormalDepth";

    public static void Run()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            throw new InvalidOperationException("Skin outline checks need an active graphics device.");

        Shader shader = Shader.Find("Ho/Skin/URP/Stylized");
        Require(shader != null && shader.isSupported, "Skin shader is available");

        using var fixture = new Fixture(shader);
        fixture.Material.SetFloat("_OutlineEnabled", 1f);
        fixture.Material.SetFloat("_OutlineWidthMode", 0f);
        fixture.Material.SetFloat("_OutlineWidth", 1f);
        Sample narrow = fixture.ReadOutlineBuffer();
        Require(narrow.Count > 0, "1 px outline writes the expected owner and semantic values");

        fixture.Material.SetFloat("_OutlineWidth", 4f);
        Sample wide = fixture.ReadOutlineBuffer();
        Require(wide.Count > narrow.Count && wide.Right > narrow.Right,
            $"4 px shell is larger than 1 px ({wide} versus {narrow})");

        Sample visible = fixture.ReadVisibleOutline();
        Require(visible.Count == wide.Count && visible.Right == wide.Right,
            $"Visible outline and Ho AOV use the same projected shell ({visible} versus {wide})");
        Require(fixture.ReadCameraOutline() > 0, "The standard URP opaque draw displays the shell");

        fixture.Material.SetFloat("_OutlineNormalSource", 2f);
        Sample fallback = fixture.ReadOutlineBuffer();
        Require(fallback.Count == wide.Count && fallback.Right == wide.Right,
            $"Missing GeometryData uses mesh normals and unit width ({fallback} versus {wide})");
        Sample corrected = fixture.ReadCorrectedOutline(new Vector4(0.5f, 0.5f, 1f, 0.25f));
        Require(corrected.Count == narrow.Count && corrected.Right == narrow.Right,
            $"GeometryData RGB keeps the normal and A scales 4 px down to 1 px ({corrected} versus {narrow})");
        Sample sentinel = fixture.ReadCorrectedOutline(new Vector4(1f, 1f, 1f, 0.25f));
        Require(sentinel.Count == corrected.Count && sentinel.Right == corrected.Right,
            "The default white GeometryData direction uses the mesh normal and retains the width weight");
        fixture.Material.SetFloat("_OutlineNormalSource", 0f);

        float metersForFourPixels = 4f * 2f * fixture.Camera.orthographicSize / Size;
        fixture.Material.SetFloat("_OutlineWidthMode", 1f);
        fixture.Material.SetFloat("_OutlineWidthMillimeters", metersForFourPixels * 1000f);
        Sample world = fixture.ReadOutlineBuffer();
        Require(world.Count > narrow.Count && Mathf.Abs(wide.Right - world.Right) <= 1,
            $"Matched pixel and millimetre widths project equally in the reference view ({wide} versus {world})");

        fixture.Material.SetFloat("_OutlineWidthMode", 2f);
        fixture.Material.SetFloat("_OutlineWidth", metersForFourPixels * 1000f);
        fixture.Material.SetFloat("_OutlineFixWidth", 0f);
        Sample objectUnits = fixture.ReadOutlineBuffer();
        Require(objectUnits.Count == world.Count && objectUnits.Right == world.Right,
            $"Object width uses local millimetres ({objectUnits} versus {world})");
        Sample objectVisible = fixture.ReadVisibleOutline();
        Require(objectVisible.Count == objectUnits.Count && objectVisible.Right == objectUnits.Right,
            "Object-unit visible shell and Ho shell share geometry");
        fixture.ScaleMesh(new Vector3(1.5f, 1f, 1f));
        Sample scaledObject = fixture.ReadOutlineBuffer();
        fixture.Material.SetFloat("_OutlineWidthMode", 1f);
        Sample scaledWorld = fixture.ReadOutlineBuffer();
        Require(scaledObject.Right > scaledWorld.Right,
            $"Object width scales with the object transform while meters remain world units ({scaledObject} versus {scaledWorld})");
        fixture.ScaleMesh(Vector3.one);
        fixture.Material.SetFloat("_OutlineWidthMode", 2f);
        fixture.SetVertexColors(new Color(0.25f, 1f, 1f, 1f));
        fixture.Material.SetFloat("_OutlineVertexR2Width", 1f);
        Sample vertexRed = fixture.ReadOutlineBuffer();
        fixture.Material.SetFloat("_OutlineVertexR2Width", 3f);
        Sample objectGd = fixture.ReadCorrectedOutline(new Vector4(0.5f, 0.5f, 1f, 0.25f));
        Require(vertexRed.Count == objectGd.Count && vertexRed.Right == objectGd.Right && objectGd.Right < objectUnits.Right,
            "Object-unit Vertex R and GeometryData A both scale width without changing direction");
        fixture.Material.SetFloat("_OutlineVertexR2Width", 0f);
        fixture.CheckColorMap();
        fixture.Material.SetFloat("_OutlineWidth", 0f);
        fixture.Material.SetFloat("_OutlineZBias", 20f);
        fixture.Material.SetFloat("_OutlineDeleteMesh", 0f);
        Require(fixture.ReadOutlineBuffer().Count > 0, "Zero-width object shell still honors nonzero view bias");
        fixture.Material.SetFloat("_OutlineDeleteMesh", 1f);
        Require(fixture.ReadOutlineBuffer().Count == 0 && fixture.ReadVisibleOutline().Count == 0,
            "Zero-width clipping agrees between the visible and Ho shells");
        fixture.Material.SetFloat("_OutlineZBias", 0f);
        fixture.Material.SetFloat("_OutlineDeleteMesh", 0f);
        fixture.Material.SetFloat("_OutlineWidth", 4f);
        fixture.Material.SetFloat("_OutlineWidthMode", 1f);

        fixture.Camera.orthographicSize *= 2f;
        Sample zoomedWorld = fixture.ReadOutlineBuffer();
        fixture.Material.SetFloat("_OutlineWidthMode", 0f);
        Sample zoomedPixels = fixture.ReadOutlineBuffer();
        Require(zoomedPixels.Right > zoomedWorld.Right && zoomedPixels.Count > zoomedWorld.Count,
            $"Meter width shrinks when the camera zooms out while pixel width is fixed ({zoomedPixels} versus {zoomedWorld})");

        fixture.Material.SetFloat("_OutlineEnabled", 0f);
        Require(fixture.ReadOutlineBuffer().Count == 0, "Disabled outline leaves the AOV clear");
        Require(fixture.ReadVisibleOutline().Count == 0, "Disabled outline leaves the color pass clear");
        Require(fixture.ReadCameraOutline() == 0, "Disabled outline is absent from the ordinary camera draw");
        Require(!ShaderUtil.ShaderHasError(shader), "Skin has no shader errors after outline draws");

        Debug.Log($"SKIN_OUTLINE_GPU_OK {SystemInfo.graphicsDeviceType} px1={narrow} px4={wide} "
            + $"meters4={world} zoomedMeters={zoomedWorld} zoomedPx={zoomedPixels} "
            + $"gdFallback={fallback} gdCorrected={corrected} object={objectUnits} objectScaled={scaledObject} "
            + $"objectVertex={vertexRed} objectGD={objectGd} owner=ABCD semantic={ExpectedSemantic:F2}");
    }

    private static void Require(bool condition, string description)
    {
        if (!condition)
            throw new InvalidOperationException("Skin outline check failed: " + description);
    }

    private readonly struct Sample
    {
        public readonly int Count;
        public readonly int Right;

        public Sample(int count, int right)
        {
            Count = count;
            Right = right;
        }

        public override string ToString() => $"({Count} pixels, right={Right})";
    }

    private sealed class Fixture : IDisposable
    {
        public readonly Material Material;
        public readonly Camera Camera;

        private readonly UniversalRendererData rendererData;
        private readonly SkinBufferValidationFeature feature;
        private readonly UniversalRenderPipelineAsset pipeline;
        private readonly RenderPipelineAsset oldDefaultPipeline;
        private readonly RenderPipelineAsset oldQualityPipeline;
        private readonly GameObject sphere;
        private readonly Mesh mesh;
        private readonly Texture2D semanticMask;
        private readonly RenderTexture depth;
        private readonly RenderTexture destination;
        private readonly RenderTexture colorOrNormalDepth;
        private readonly RenderTexture ownerWeightCoverage;
        private readonly GraphicsBuffer neutralEntries, neutralValues;

        public Fixture(Shader shader)
        {
            oldDefaultPipeline = GraphicsSettings.defaultRenderPipeline;
            oldQualityPipeline = QualitySettings.renderPipeline;
            rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            rendererData.renderingMode = RenderingMode.Forward;
            feature = ScriptableObject.CreateInstance<SkinBufferValidationFeature>();
            rendererData.rendererFeatures.Add(feature);
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;

            Material = new Material(shader);
            Material.SetColor("_OutlineColor", Color.red);
            Material.SetFloat("_OutlineBaseColorWeight", 0f);
            Material.SetFloat("_OutlineMaskStrength", 0f);
            Material.SetFloat("_OutlineDepthBias", 0f);
            Material.SetFloat("_OutlineNormalSource", 0f);
            Material.SetFloat("_HoSemanticWeight", SemanticWeight);
            semanticMask = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            semanticMask.SetPixel(0, 0, new Color(0.5f, 0f, 0f, 1f));
            semanticMask.Apply();
            Material.SetTexture("_HoSemanticMask", semanticMask);

            sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "Skin outline sphere";
            sphere.layer = TestLayer;
            mesh = Object.Instantiate(sphere.GetComponent<MeshFilter>().sharedMesh);
            sphere.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = sphere.GetComponent<MeshRenderer>();
            renderer.SetShaderUserValue(0x00010000u | Owner);
            renderer.sharedMaterial = Material;

            Camera = new GameObject("Skin outline camera").AddComponent<Camera>();
            Camera.enabled = false;
            Camera.transform.position = new Vector3(0f, 0f, -3f);
            Camera.orthographic = true;
            Camera.orthographicSize = 1f;
            Camera.nearClipPlane = 0.1f;
            Camera.cullingMask = 1 << TestLayer;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;

            depth = CreateTarget(24, RenderTextureFormat.Depth);
            destination = CreateTarget(24, RenderTextureFormat.ARGBFloat);
            colorOrNormalDepth = CreateTarget(0, RenderTextureFormat.ARGBFloat);
            ownerWeightCoverage = CreateTarget(0, RenderTextureFormat.ARGBFloat);
            // The Ho ABI binds neutral SRVs when no source is published. D3D12
            // rejects a draw with completely unbound declared SRVs before the
            // shader's _HoGDOutlineAvailable branch can execute.
            neutralEntries = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 16);
            neutralValues = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 1, 16);
            neutralEntries.SetData(new GeometryDataEntry[2]);neutralValues.SetData(new[] {Vector4.zero});
            BindNeutralOutlineData();
        }

        private void BindNeutralOutlineData()
        {
            Shader.SetGlobalBuffer("_HoGDOutlineEntries", neutralEntries);
            Shader.SetGlobalBuffer("_HoGDOutlineValues", neutralValues);
            Shader.SetGlobalFloat("_HoGDOutlineAvailable", 0f);
            Shader.SetGlobalInt("_HoGDOutlineEntryCount", 0);
        }

        public void ScaleMesh(Vector3 scale) => sphere.transform.localScale = scale;
        public void SetVertexColors(Color color)
        {
            var colors = new Color[mesh.vertexCount];
            Array.Fill(colors, color);
            mesh.colors = colors;
        }
        public void CheckColorMap()
        {
            var map = new Texture2D(2, 1, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Point };
            map.SetPixels(new[] { Color.red, Color.blue });map.Apply();
            var oldBaseScale = Material.GetTextureScale("_BaseMap");
            try
            {
                Material.SetColor("_OutlineColor", Color.white);
                Material.SetTexture("_OutlineColorMap", map);
                Material.SetTextureScale("_OutlineColorMap", Vector2.zero);
                Material.SetTextureScale("_BaseMap", new Vector2(7f, 3f));
                foreach (float u in new[] { 0.25f, 0.75f })
                {
                    Material.SetTextureOffset("_OutlineColorMap", new Vector2(u, 0f));
                    Render(OutlineMode, "Outline", colorOrNormalDepth);
                    var colors = Read(colorOrNormalDepth).GetData<Color>();
                    int covered = 0;
                    foreach (var color in colors)
                    {
                        if (color.a < 0.5f) continue;
                        Require(u < 0.5f ? color.r > 0.99f && color.b < 0.01f : color.b > 0.99f && color.r < 0.01f,
                            "Outline color map uses its own ST, independent of BaseMap ST: " + color);
                        covered++;
                    }
                    Require(covered > 0, "Outline color map draw produced covered pixels");
                }
            }
            finally
            {
                Material.SetColor("_OutlineColor", Color.red);Material.SetTexture("_OutlineColorMap", null);
                Material.SetTextureScale("_OutlineColorMap", Vector2.one);Material.SetTextureOffset("_OutlineColorMap", Vector2.zero);
                Material.SetTextureScale("_BaseMap", oldBaseScale);Object.DestroyImmediate(map);
            }
        }

        private static RenderTexture CreateTarget(int depthBits, RenderTextureFormat format)
        {
            var texture = new RenderTexture(Size, Size, depthBits, format, RenderTextureReadWrite.Linear);
            Require(texture.Create(), "Create render target " + format);
            return texture;
        }

        public Sample ReadOutlineBuffer()
        {
            Render(OutlineBufferMode, "HO_OUTLINE_NORMAL_DEPTH", colorOrNormalDepth, ownerWeightCoverage);
            Sample sample = Measure(ownerWeightCoverage, isBuffer: true);
            if (sample.Count > 0)
            {
                var depthRequest = Read(colorOrNormalDepth);
                var normalDepth = depthRequest.GetData<Color>()[Size * (Size / 2) + Size / 2];
                Require(normalDepth.a > 2f && normalDepth.a < 4f, "Outline AOV writes linear eye depth: " + normalDepth);
            }
            return sample;
        }

        public Sample ReadVisibleOutline()
        {
            Render(OutlineMode, "Outline", colorOrNormalDepth);
            return Measure(colorOrNormalDepth, isBuffer: false);
        }

        public int ReadCameraOutline()
        {
            SkinShaderGUI.SyncMaterial(Material);
            RenderPipeline.SubmitRenderRequest(Camera,
                new UniversalRenderPipeline.SingleCameraRequest { destination = destination });
            var pixels = Read(destination).GetData<Color>();
            int red = 0;
            foreach (Color color in pixels)
                if (color.r > 0.9f && color.g < 0.1f && color.b < 0.1f)
                    red++;
            Color center = pixels[Size * (Size / 2) + Size / 2];
            Require(center.r < 0.9f || center.g > 0.1f || center.b > 0.1f,
                "The skin remains visible in front of the shell");
            return red;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GeometryDataEntry
        {
            public uint Offset;
            public uint Count;
            public uint Valid;
            public uint Reserved;
        }

        public Sample ReadCorrectedOutline(Vector4 encoded)
        {
            int vertexCount = sphere.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            using var entries = new GraphicsBuffer(GraphicsBuffer.Target.Structured, 2, 16);
            using var values = new GraphicsBuffer(GraphicsBuffer.Target.Structured, vertexCount, 16);
            entries.SetData(new[] { default, new GeometryDataEntry { Count = (uint)vertexCount, Valid = 1 } });
            var correction = new Vector4[vertexCount];
            Array.Fill(correction, encoded);
            values.SetData(correction);
            Shader.SetGlobalBuffer("_HoGDOutlineEntries", entries);
            Shader.SetGlobalBuffer("_HoGDOutlineValues", values);
            Shader.SetGlobalInt("_HoGDOutlineEntryCount", 2);
            Shader.SetGlobalFloat("_HoGDOutlineAvailable", 1f);
            try
            {
                return ReadOutlineBuffer();
            }
            finally
            {
                BindNeutralOutlineData();
            }
        }

        private void Render(string lightMode, string passName, params RenderTexture[] targets)
        {
            SkinShaderGUI.SyncMaterial(Material);
            int passIndex = Material.FindPass(passName);
            Require(passIndex >= 0, "Skin pass " + passName);
            ShaderUtil.CompilePass(Material, passIndex, true);

            // The shared capture fixture clears its render-graph attachments. This
            // independent clear also covers a pass discarded before recording.
            using (var clear = new CommandBuffer())
            {
                foreach (RenderTexture target in targets)
                {
                    clear.SetRenderTarget(target);
                    clear.ClearRenderTarget(false, true, Color.clear);
                }
                Graphics.ExecuteCommandBuffer(clear);
            }
            using var capture = new SkinBufferValidationFeature.CapturePass(lightMode, depth, targets);
            feature.Capture = capture;
            try
            {
                RenderPipeline.SubmitRenderRequest(Camera,
                    new UniversalRenderPipeline.SingleCameraRequest { destination = destination });
            }
            finally
            {
                feature.Capture = null;
            }
        }

        private static AsyncGPUReadbackRequest Read(RenderTexture target)
        {
            var request = AsyncGPUReadback.Request(target);
            request.WaitForCompletion();
            Require(!request.hasError, "GPU readback " + target.graphicsFormat);
            return request;
        }

        private static Sample Measure(RenderTexture target, bool isBuffer)
        {
            var pixels = Read(target).GetData<Color>();
            int count = 0;
            int right = -1;
            for (int index = 0; index < pixels.Length; index++)
            {
                Color pixel = pixels[index];
                if (pixel.a < 0.5f)
                    continue;

                if (isBuffer)
                {
                    Require(Mathf.Abs(pixel.r - 0xAB / 255f) < 0.002f && Mathf.Abs(pixel.g - 0xCD / 255f) < 0.002f,
                        "AOV preserves the two owner bytes: " + pixel);
                    Require(Mathf.Abs(pixel.b - ExpectedSemantic) < 0.002f && Mathf.Abs(pixel.a - 1f) < 0.002f,
                        "AOV writes authored semantic weight and independent coverage: " + pixel);
                }
                else
                {
                    Require(pixel.r > 0.99f && pixel.g < 0.01f && pixel.b < 0.01f,
                        "Visible outline color matches the assigned tint: " + pixel);
                }
                count++;
                right = Mathf.Max(right, index % Size);
            }
            return new Sample(count, right);
        }

        public void Dispose()
        {
            Shader.SetGlobalFloat("_HoGDOutlineAvailable", 0f);Shader.SetGlobalInt("_HoGDOutlineEntryCount", 0);
            neutralEntries.Dispose();neutralValues.Dispose();
            GraphicsSettings.defaultRenderPipeline = oldDefaultPipeline;
            QualitySettings.renderPipeline = oldQualityPipeline;
            foreach (Object created in new Object[]
            {
                Camera.gameObject, sphere, mesh, Material, semanticMask, depth, destination, colorOrNormalDepth,
                ownerWeightCoverage, pipeline, feature, rendererData
            })
                Object.DestroyImmediate(created);
        }
    }
}

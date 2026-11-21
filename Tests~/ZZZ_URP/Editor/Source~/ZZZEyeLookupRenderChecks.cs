#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZZZPreview
{
    // Transient production-pass fixtures. No Renderer Feature, Viewer modification,
    // replacement shader, native overlay, or external light producer is required.
    public static class ZZZEyeLookupRenderChecks
    {
        const string ShaderAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string ShaderDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string SourceRoot = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandardEye__7755011506878469506__sub00_pass00_CharacterOpaqueEye_";
        const string VertexStem = SourceRoot + "vertex_DX11VertexSM50_00000";
        const string FragmentStem = SourceRoot + "fragment_DX11PixelSM50_00480";
        const string Output = "D:/ZZZ_unpack/work/material-validation/eye-lookup-render-report.json";
        const int Size = 512, Grid = 32, Cell = Size / Grid;
        const float Tolerance = .00005f;
        static readonly Color Clear = new Color(-8f, -8f, -8f, -8f);
        static readonly Color32 DiffuseBytes = new Color32(51, 102, 153, 179);
        static readonly Vector4 Tint = new Vector4(1.25f, .75f, .5f, .8f);
        static readonly Color ShaderTint = new Color(Tint.x, Tint.y, Tint.z, Tint.w).linear;

        [Serializable] sealed class Result
        {
            public string fixture;
            public int debugMode, comparedPixels, nonFinitePixels, maskMismatches, perPixelLookupDisagreementPixels;
            public float maximumAbsoluteError;
            public Color maximumErrorActual, maximumErrorExpected;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion = 1, quantizationCases, distinctLookupCodes, rendererFeatures;
            public string status = "running", createdAtUtc, graphicsApi, productionShaderSha256, failure;
            public string sourceVertexPath = VertexStem + ".dxbc", sourceFragmentPath = FragmentStem + ".dxbc";
            public string nativeVertexDxbcSha256, nativeVertexParameterSha256, nativeFragmentDxbcSha256, nativeFragmentParameterSha256;
            public string scope = "Actual production Forward pass with transient linear RGBA32 16x16 lookup fixtures. Independent CPU oracle truncates each vertex COLOR.r*255, loads (code&15,15-(code>>4)), doubles RGB only, and interpolates decoded vertex values before diffuse multiplication. Covers orthographic/perspective interpolation, not native full lighting or final game compositing.";
            public bool readbackRowsIncreaseWithWorldY;
            public Color serializedFixtureTint = new Color(Tint.x, Tint.y, Tint.z, Tint.w), linearShaderFixtureTint = ShaderTint;
            public float maximumAllowedAbsoluteError = Tolerance;
            public List<Result> results = new List<Result>();
        }
        [Serializable] sealed class NativeEvidence
        {
            public int BlobIndex = 0;
            public string dxbcSha256 = "";
            public NativeParameters subProgramParameters = new NativeParameters();
        }
        [Serializable] sealed class NativeParameters { public NativeTexture[] textures = Array.Empty<NativeTexture>(); }
        [Serializable] sealed class NativeTexture { public string name = ""; public int register = 0; }

        [MenuItem("HoShader/ZZZ/Validate Production Eye Vertex Lookup")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var owned = new List<UnityEngine.Object>();
            try
            {
                PinEvidence(report);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);
                if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Production Character shader must compile.");
                report.productionShaderSha256 = Hash(ShaderDisk);
                var material = Own(owned, new Material(shader));
                foreach (string name in new[] { "_ZZZEyeInputs", "_EyeColorMap", "_ZZZEyeDebug" })
                    if (!material.HasProperty(name)) throw new InvalidOperationException("Production Eye input is missing: " + name);
                material.SetFloat("_ZZZEyeInputs", 1f);
                material.SetFloat("_ZZZStandardInputs", 0f);
                material.SetFloat("_ZZZDebugView", 0f);
                material.SetFloat("_UseVertexColor", 0f);
                material.SetFloat("_UseNormalMap", 0f);
                material.SetFloat("_SurfaceType", 0f);
                material.SetFloat("_Cull", (float)CullMode.Off);
                material.SetFloat("_ZWrite", 1f);
                material.SetFloat("_SrcBlend", (float)BlendMode.One);
                material.SetFloat("_DstBlend", (float)BlendMode.Zero);
                material.SetFloat("_AlphaSrcBlend", (float)BlendMode.One);
                material.SetFloat("_AlphaDstBlend", (float)BlendMode.Zero);
                material.SetVector("_Color", Tint);
                material.SetTextureScale("_MainTex", Vector2.one);
                material.SetTextureOffset("_MainTex", Vector2.zero);
                int pass = material.FindPass("ForwardLitCandidate");
                if (pass < 0) throw new InvalidOperationException("Production Forward pass is missing.");
                var lut = Own(owned, LookupTexture(out Color32[] lutBytes));
                var diffuse = Own(owned, DiffuseTexture());
                material.SetTexture("_EyeColorMap", lut);
                material.SetTexture("_MainTex", diffuse);
                if (lut.format != TextureFormat.RGBA32 || lut.isDataSRGB || lut.width != 16 || lut.height != 16 || lut.mipmapCount != 1)
                    throw new InvalidOperationException("Eye fixture must preserve native linear RGBA32 16-square format.");
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (!pipeline) throw new InvalidOperationException("The pinned URP project is required.");
                foreach (var data in pipeline.rendererDataList) if (data) report.rendererFeatures += data.rendererFeatures.Count;
                if (report.rendererFeatures != 0) throw new InvalidOperationException("Eye material validation requires zero Renderer Features.");
                var cameraObject = Own(owned, new GameObject("ZZZ Eye lookup test camera", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave });
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                camera.transform.position = new Vector3(0f, 0f, -2f);
                camera.orthographic = true; camera.orthographicSize = 1f; camera.aspect = 1f;
                camera.nearClipPlane = .1f; camera.farClipPlane = 10f;
                material.SetFloat("_ZZZEyeDebug", 1f);
                var orientationMesh = Own(owned, Quad(-1f, -.5f, -1f, -.5f, .001f));
                var orientation = Draw(camera, orientationMesh, material, pass);
                bool lower = Covered(orientation[64 * Size + 64]), upper = Covered(orientation[(Size - 65) * Size + 64]);
                if (lower == upper || Covered(orientation[64 * Size + Size - 65]) || Covered(orientation[(Size - 65) * Size + Size - 65]))
                    throw new InvalidOperationException("Position-only corner probe did not establish readback axis orientation.");
                report.readbackRowsIncreaseWithWorldY = lower;
                float[] codes = QuantizationCases();
                report.quantizationCases = codes.Length;
                report.distinctLookupCodes = codes.Select(Quantize).Distinct().Count();
                if (codes.Length != Grid * Grid || report.distinctLookupCodes != 256)
                    throw new InvalidOperationException("Grid must contain all 256 codes plus adjacent quantization boundaries.");
                var gridMesh = Own(owned, GridMesh(codes));
                foreach (int mode in new[] { 1, 2, 3 })
                {
                    // ShaderLab Color properties are converted on upload in a linear
                    // project, even when set with SetVector. Qualify an uncolored
                    // base control before comparing the explicitly recorded tint.
                    bool whiteTint = mode == 3;
                    material.SetVector("_Color", whiteTint ? Vector4.one : Tint);
                    material.SetFloat("_ZZZEyeDebug", mode == 3 ? 2 : mode);
                    var pixels = Draw(camera, gridMesh, material, pass);
                    var result = new Result { fixture = "all-codes-and-adjacent-boundaries-grid" + (whiteTint ? "-white-tint-control" : ""), debugMode = mode == 3 ? 2 : mode };
                    for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
                    {
                        int worldY = lower ? y : Size - 1 - y;
                        int localX = x % Cell, localY = worldY % Cell;
                        if (localX < 4 || localX > 11 || localY < 4 || localY > 11) continue;
                        int cell = (worldY / Cell) * Grid + x / Cell;
                        Color expected = Lookup(codes[cell], lutBytes);
                        if (mode >= 2) expected = MultiplyDiffuse(expected, whiteTint);
                        Compare(result, pixels[y * Size + x], expected);
                    }
                    Finish(result, report);
                }

                foreach (bool perspective in new[] { false, true })
                {
                    material.SetVector("_Color", Tint);
                    camera.orthographic = !perspective; camera.fieldOfView = 60f;
                    var triangle = Own(owned, InterpolationTriangle(camera, perspective, out float[] reds));
                    var vertices = triangle.vertices;
                    var projected = vertices.Select(vertex => Project(camera, vertex)).ToArray();
                    var values = reds.Select(red => Lookup(red, lutBytes)).ToArray();
                    foreach (int mode in new[] { 1, 2 })
                    {
                        material.SetFloat("_ZZZEyeDebug", mode);
                        var pixels = Draw(camera, triangle, material, pass);
                        var result = new Result { fixture = perspective ? "perspective-vertex-lut-interpolation" : "orthographic-vertex-lut-interpolation", debugMode = mode };
                        for (int y = 0; y < Size; y++) for (int x = 0; x < Size; x++)
                        {
                            int worldY = lower ? y : Size - 1 - y;
                            var position = new Vector2(2f * (x + .5f) / Size - 1f, 2f * (worldY + .5f) / Size - 1f);
                            Vector3 barycentric = Barycentric(position, projected[0], projected[1], projected[2]);
                            bool inside = barycentric.x > .02f && barycentric.y > .02f && barycentric.z > .02f;
                            bool outside = barycentric.x < -.02f || barycentric.y < -.02f || barycentric.z < -.02f;
                            Color actual = pixels[y * Size + x];
                            if (outside && Covered(actual)) result.maskMismatches++;
                            if (!inside) continue;
                            var weights = new Vector3(barycentric.x / projected[0].w, barycentric.y / projected[1].w, barycentric.z / projected[2].w);
                            weights /= weights.x + weights.y + weights.z;
                            Color expected = values[0] * weights.x + values[1] * weights.y + values[2] * weights.z;
                            float interpolatedRed = reds[0] * weights.x + reds[1] * weights.y + reds[2] * weights.z;
                            Color perPixelAlternative = Lookup(interpolatedRed, lutBytes);
                            if (MaxError(expected, perPixelAlternative) > .005f) result.perPixelLookupDisagreementPixels++;
                            if (mode == 2) expected = MultiplyDiffuse(expected);
                            Compare(result, actual, expected);
                        }
                        if (result.perPixelLookupDisagreementPixels < 100)
                            throw new InvalidOperationException("Interpolation fixture does not distinguish vertex from per-pixel lookup.");
                        Finish(result, report);
                    }
                }
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Production Eye variants failed compilation.");
                report.status = "passed-eye-lookup-production-render-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--) if (owned[i]) UnityEngine.Object.DestroyImmediate(owned[i]);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_EYE_LOOKUP_RENDER " + report.status + " cases=" + report.quantizationCases);
        }

        static void PinEvidence(Report report)
        {
            var vertex = JsonUtility.FromJson<NativeEvidence>(File.ReadAllText(VertexStem + ".parameters.json"));
            var fragment = JsonUtility.FromJson<NativeEvidence>(File.ReadAllText(FragmentStem + ".parameters.json"));
            report.nativeVertexDxbcSha256 = Hash(VertexStem + ".dxbc");
            report.nativeVertexParameterSha256 = Hash(VertexStem + ".parameters.json");
            report.nativeFragmentDxbcSha256 = Hash(FragmentStem + ".dxbc");
            report.nativeFragmentParameterSha256 = Hash(FragmentStem + ".parameters.json");
            if (vertex.BlobIndex != 0 || fragment.BlobIndex != 480
                || report.nativeVertexDxbcSha256 != "8ee10b98fb593715d31656b69d36f9f20ce145563d4c5de39ee87a83c08135b3"
                || report.nativeVertexParameterSha256 != "0bdba509799c67c92782531f5dd62d96aed322289d506b248d9c5a7b10db0a30"
                || report.nativeFragmentDxbcSha256 != "d46cc965e64327043d47073204c13e5ea74f22965c1fad71cb45846148e21634"
                || report.nativeFragmentParameterSha256 != "58b1aa022c6533932b295db05eac886685c01156e93389be1c5d25df70979ec7"
                || vertex.dxbcSha256 != report.nativeVertexDxbcSha256 || fragment.dxbcSha256 != report.nativeFragmentDxbcSha256
                || !vertex.subProgramParameters.textures.Any(value => value.name == "_EyeColorMap" && value.register == 1)
                || fragment.subProgramParameters.textures.Any(value => value.name == "_EyeColorMap"))
                throw new InvalidDataException("Pinned Eye VS lookup / PS consumer evidence differs.");
        }
        static float[] QuantizationCases()
        {
            var cases = new List<float>(Grid * Grid);
            for (int code = 0; code < 256; code++) cases.Add(code == 255 ? 1f : (code + .25f) / 255f);
            for (int boundary = 1; boundary < 255; boundary++)
            {
                float value = boundary / 255f;
                cases.Add(Adjacent(value, -1)); cases.Add(value); cases.Add(Adjacent(value, 1));
            }
            cases.AddRange(new[] { 0f, Adjacent(0f, 1), Adjacent(.5f, -1), .5f, Adjacent(.5f, 1), 1f });
            return cases.ToArray();
        }
        static float Adjacent(float value, int direction) => BitConverter.ToSingle(BitConverter.GetBytes(BitConverter.ToInt32(BitConverter.GetBytes(value), 0) + direction), 0);
        static int Quantize(float red) => (int)(255f * red);
        static Color Lookup(float red, Color32[] values)
        {
            int code = Quantize(red), x = code & 15, y = 15 - (code >> 4);
            Color32 bytes = values[y * 16 + x];
            return new Color((bytes.r / 255f) * 2f, (bytes.g / 255f) * 2f, (bytes.b / 255f) * 2f, bytes.a / 255f);
        }
        static Color MultiplyDiffuse(Color value, bool whiteTint = false) => new Color(value.r * (DiffuseBytes.r / 255f) * (whiteTint ? 1f : ShaderTint.r),
            value.g * (DiffuseBytes.g / 255f) * (whiteTint ? 1f : ShaderTint.g), value.b * (DiffuseBytes.b / 255f) * (whiteTint ? 1f : ShaderTint.b),
            value.a * (DiffuseBytes.a / 255f)); // Native Eye uses _Color.a for lighting, not texture alpha.
        static Texture2D LookupTexture(out Color32[] values)
        {
            values = new Color32[256];
            for (int y = 0; y < 16; y++) for (int x = 0; x < 16; x++)
                values[y * 16 + x] = new Color32((byte)(x * 17), (byte)(y * 17), (byte)((x * 53 + y * 29) & 255), (byte)(40 + ((x * 11 + y * 19) % 200)));
            var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(values); texture.Apply(false, false); return texture;
        }
        static Texture2D DiffuseTexture()
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            texture.SetPixels32(Enumerable.Repeat(DiffuseBytes, 4).ToArray()); texture.Apply(false, false); return texture;
        }
        static Mesh GridMesh(float[] reds)
        {
            var vertices = new List<Vector3>(); var colors = new List<Color>(); var triangles = new List<int>();
            for (int y = 0; y < Grid; y++) for (int x = 0; x < Grid; x++)
            {
                int first = vertices.Count;
                float left = 2f * x / Grid - 1f, right = 2f * (x + 1) / Grid - 1f;
                float lower = 2f * y / Grid - 1f, upper = 2f * (y + 1) / Grid - 1f;
                vertices.AddRange(new[] { new Vector3(left, lower), new Vector3(right, lower), new Vector3(right, upper), new Vector3(left, upper) });
                colors.AddRange(Enumerable.Repeat(new Color(reds[y * Grid + x], 0f, 0f, 1f), 4));
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            return MeshFrom(vertices.ToArray(), colors.ToArray(), triangles.ToArray());
        }
        static Mesh Quad(float left, float right, float lower, float upper, float red) => MeshFrom(
            new[] { new Vector3(left, lower), new Vector3(right, lower), new Vector3(right, upper), new Vector3(left, upper) },
            Enumerable.Repeat(new Color(red, 0f, 0f, 1f), 4).ToArray(), new[] { 0, 1, 2, 0, 2, 3 });
        static Mesh InterpolationTriangle(Camera camera, bool perspective, out float[] reds)
        {
            var ndc = new[] { new Vector2(-.8f, -.7f), new Vector2(.85f, -.6f), new Vector2(-.2f, .85f) };
            float[] depths = perspective ? new[] { 1.5f, 2f, 3.5f } : new[] { 2f, 2f, 2f };
            var vertices = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                float scale = perspective ? depths[i] * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) : camera.orthographicSize;
                vertices[i] = new Vector3(ndc[i].x * scale, ndc[i].y * scale, depths[i] - 2f);
            }
            reds = new[] { .25f / 255f, 85.25f / 255f, 1f };
            return MeshFrom(vertices, reds.Select(red => new Color(red, 0f, 0f, 1f)).ToArray(), new[] { 0, 1, 2 });
        }
        static Mesh MeshFrom(Vector3[] vertices, Color[] colors, int[] triangles)
        {
            var mesh = new Mesh { vertices = vertices, colors = colors };
            mesh.normals = Enumerable.Repeat(Vector3.forward, vertices.Length).ToArray();
            mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), vertices.Length).ToArray();
            mesh.uv = Enumerable.Repeat(new Vector2(.3f, .7f), vertices.Length).ToArray();
            mesh.triangles = triangles; mesh.RecalculateBounds(); return mesh;
        }
        static Vector4 Project(Camera camera, Vector3 vertex)
        {
            Vector4 clip = camera.projectionMatrix * camera.worldToCameraMatrix * new Vector4(vertex.x, vertex.y, vertex.z, 1f);
            return new Vector4(clip.x / clip.w, clip.y / clip.w, clip.z / clip.w, clip.w);
        }
        static Vector3 Barycentric(Vector2 p, Vector4 a, Vector4 b, Vector4 c)
        {
            float denominator = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            float x = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / denominator;
            float y = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / denominator;
            return new Vector3(x, y, 1f - x - y);
        }
        static Color[] Draw(Camera camera, Mesh mesh, Material material, int pass)
        {
            var previous = RenderTexture.active;
            var savedView = Shader.GetGlobalMatrix("unity_MatrixV");
            var savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
            var commands = new CommandBuffer { name = "ZZZ Eye production VS lookup qualification" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0, 0, Size, Size));
                commands.ClearRenderTarget(true, true, Clear);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); readback.Apply(false, false);
                return readback.GetPixels();
            }
            finally
            {
                Shader.SetGlobalMatrix("unity_MatrixV", savedView);
                Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection);
                RenderTexture.active = previous; commands.Release(); target.Release();
                UnityEngine.Object.DestroyImmediate(readback); UnityEngine.Object.DestroyImmediate(target);
            }
        }
        static void Compare(Result result, Color actual, Color expected)
        {
            result.comparedPixels++;
            if (!Covered(actual)) result.maskMismatches++;
            if (!Finite(actual)) { result.nonFinitePixels++; return; }
            float error = MaxError(actual, expected);
            if (error > result.maximumAbsoluteError)
            {
                result.maximumAbsoluteError = error;
                result.maximumErrorActual = actual;
                result.maximumErrorExpected = expected;
            }
        }
        static void Finish(Result result, Report report)
        {
            result.passed = result.comparedPixels > 100 && result.nonFinitePixels == 0 && result.maskMismatches == 0 && result.maximumAbsoluteError <= Tolerance;
            report.results.Add(result);
            if (!result.passed) throw new InvalidOperationException(result.fixture + "/debug=" + result.debugMode + ": error=" + result.maximumAbsoluteError + ", mask=" + result.maskMismatches + ", nonfinite=" + result.nonFinitePixels);
        }
        static bool Covered(Color value) => value.r > -2f;
        static bool Finite(Color value) => !float.IsNaN(value.r) && !float.IsInfinity(value.r) && !float.IsNaN(value.g) && !float.IsInfinity(value.g)
            && !float.IsNaN(value.b) && !float.IsInfinity(value.b) && !float.IsNaN(value.a) && !float.IsInfinity(value.a);
        static float MaxError(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a));
        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }
        static string Hash(string path)
        {
            using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif

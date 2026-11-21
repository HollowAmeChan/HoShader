#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZZZPreview
{
    // Exercises named production Forward code, not a second validation shader.
    // Constant per-quad UVs avoid texture-boundary/derivative ambiguity in the CPU oracle.
    public static class ZZZLocalMaterialRenderChecks
    {
        const string ShaderAsset = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string ShaderDisk = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string IncludeRoot = "D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string NativeStem = "D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandard__3888839570379262989__sub00_pass02_CharacterToonDeferred_fragment_DX11PixelSM50_03665";
        const string NativeHash = "746cc55f9b3b2d4de72e42d12eaea862d9ba8cc7ea6c6500d1587a76c0ed5a78";
        const string Output = "D:/ZZZ_unpack/work/material-validation/local-material-render-report.json";
        const int Size = 64;
        const float Limit = .00005f;
        static readonly Color Clear = new Color(-8f, -8f, -8f, -8f);
        static readonly Vector2 PrimaryUV = new Vector2(.1875f, .3125f);
        static readonly Vector2 AlternateUV = new Vector2(1.6875f, .8125f);
        static readonly Color Tint = new Color(1.5f, .5f, 2f, .8f);
        static readonly string[] LightKeywords = { "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN", "_SHADOWS_SOFT", "FOG_LINEAR", "FOG_EXP", "FOG_EXP2" };
        static readonly Color[] Shallow = { new Color(.125f, .25f, 2f, 1), new Color(2f, -.25f, .5f, 1), new Color(.75f, 1.5f, .25f, 1), new Color(-.5f, 2f, 1f, 1), new Color(3f, .125f, -.125f, 1) };
        static readonly Color[] Shadow = { new Color(1.25f, -.125f, .5f, 1), new Color(.5f, 2f, -.25f, 1), new Color(.25f, .75f, 2f, 1), new Color(2f, .25f, 1f, 1), new Color(-.5f, .125f, 3f, 1) };
        static readonly float[] Smoothness = { .03f, .06f, .1f, .15f, .2f };

        [Serializable] sealed class Result
        {
            public string name;
            public int comparedPixels, coveredPixels, maskMismatches, nonFinitePixels;
            public float maxAbsoluteError;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, graphicsApi, shaderSha256, baseColorIncludeSha256, lightingIncludeSha256;
            public string nativeDxbcSha256, nativeParameterMapSha256, failure;
            public string scope = "Actual production Forward pass with synthetic local textures and explicit controlled URP light only. Qualifies overlay availability/UV/max/clip and region/ramp integration; does not qualify any native overlay/light producer, full shading, capture build or pixel parity.";
            public string nativeBindings = "PS3665: t2 _CharacterOverlayTex; t3 _MainTex; t4 _LightTex; t5 _OtherDataTex; b4 _UseOverlayTex2240/_OverlayTexScale2244/_Color928; b0 _CharacterSampleTextureBias3184.";
            public int overlayCases, missingInputCases, clippingCases, regionCases, rampCases, windingProbes;
            public float maximumAllowedAbsoluteError = Limit;
            public List<Result> results = new List<Result>();
        }

        [MenuItem("HoShader/ZZZ/Validate Local Material Production Forward")]
        public static void Run()
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var owned = new List<UnityEngine.Object>();
            try
            {
                Require(Hash(NativeStem + ".dxbc") == NativeHash, "Pinned native Standard DXBC changed.");
                report.nativeDxbcSha256 = NativeHash;
                report.nativeParameterMapSha256 = Hash(NativeStem + ".parameters.json");
                Require(report.nativeParameterMapSha256 == "f8962395c4268c15fa2b9c46abfc21bd4142ecbd19171e7425d06a5726b84b4d", "Pinned native Standard parameter map changed.");
                report.shaderSha256 = Hash(ShaderDisk);
                report.baseColorIncludeSha256 = Hash(IncludeRoot + "ZZZBaseColor.hlsl");
                report.lightingIncludeSha256 = Hash(IncludeRoot + "ZZZStandardLighting.hlsl");
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);
                Require(shader && !ShaderUtil.ShaderHasError(shader), "Production Character shader is missing or has compilation errors.");
                var material = Own(owned, Material(shader));
                int pass = material.FindPass("ForwardLitCandidate");
                Require(pass >= 0, "Production ForwardLitCandidate pass is missing.");
                var diffuse = Own(owned, Texture(4, 4, DiffuseTexel));
                var overlay = Own(owned, Texture(4, 4, OverlayTexel));
                var light = Own(owned, Texture(1, 1, (x, y) => new Color(.5f, .5f, .25f, 1f)));
                var packed = Own(owned, Texture(1, 1, (x, y) => new Color(.5f, 0f, .75f, 1f)));
                var auxiliary = Own(owned, Texture(1, 1, (x, y) => new Color(.5f, .5f, .5f, 1f)));
                material.SetTexture("_MainTex", diffuse);
                material.SetTexture("_CharacterOverlayTex", overlay);
                material.SetTexture("_LightTex", light);
                material.SetTexture("_OtherDataTex", packed);
                material.SetTexture("_OtherDataTex2", auxiliary);
                var cameraObject = Own(owned, new GameObject("ZZZ local material fixture camera", typeof(Camera)));
                var camera = cameraObject.GetComponent<Camera>(); camera.enabled = false;
                camera.orthographic = true; camera.orthographicSize = 1f; camera.aspect = 1f;
                camera.nearClipPlane = .1f; camera.farClipPlane = 10f;
                camera.transform.position = new Vector3(0, 0, -2);
                var meshes = new[] { Own(owned, Quad(false)), Own(owned, Quad(true)) };
                material.SetFloat("_ZZZDebugView", 1f);
                var baseline = Draw(camera, meshes[0], material, pass);
                bool[] coverage = baseline.Select(Covered).ToArray();
                Require(coverage.Count(v => v) > Size * Size / 2, "Baseline quad is not visible.");
                bool[] front = new bool[2];
                material.SetFloat("_Cull", (float)CullMode.Back);
                for (int winding = 0; winding < 2; winding++)
                {
                    int pixels = Draw(camera, meshes[winding], material, pass).Count(Covered);
                    Require(pixels == 0 || pixels == coverage.Count(v => v), "Winding probe has partial visibility.");
                    front[winding] = pixels > 0; report.windingProbes++;
                }
                Require(front[0] != front[1], "Opposite index windings must identify one front face.");
                material.SetFloat("_Cull", (float)CullMode.Off);

                // ST is deliberately unrelated to either source UV. Standard must ignore it.
                material.SetTextureScale("_MainTex", new Vector2(.37f, .81f));
                material.SetTextureOffset("_MainTex", new Vector2(.16f, .07f));
                material.SetColor("_Color", Tint);
                float[] boundary = { 0f, Previous(.5f), .5f, Adjacent(.5f), 1f };
                foreach (float request in boundary) foreach (float available in boundary)
                {
                    material.SetFloat("_UseOverlayTex", request); material.SetFloat("_ZZZOverlayAvailable", available);
                    material.SetFloat("_OverlayTexScale", 2f); material.SetFloat("_SymmetryUV", 1f);
                    material.SetFloat("_DoubleSided", 0f); material.SetFloat("_SurfaceType", 0f);
                    material.SetFloat("_ZZZDebugView", 1f); material.SetFloat("_ZZZLightingDebug", 0f);
                    var expected = OverlayOracle(AlternateUV, 2f, request, available);
                    Check(report, "overlay-boundary/request=" + request.ToString("R") + "/available=" + available.ToString("R"),
                        Draw(camera, meshes[0], material, pass), coverage, expected, true);
                    report.overlayCases++;
                    material.SetFloat("_ZZZDebugView", 0f); material.SetFloat("_ZZZLightingDebug", 9f);
                    Check(report, "missing-overlay/request=" + request.ToString("R") + "/available=" + available.ToString("R"),
                        Draw(camera, meshes[0], material, pass), coverage, new Color(request > .5f && available <= .5f ? 1f : 0f, 0, 0, 1), true);
                    report.missingInputCases++;
                }
                material.SetFloat("_ZZZDebugView", 1f); material.SetFloat("_ZZZLightingDebug", 0f);
                material.SetFloat("_UseOverlayTex", 1f); material.SetFloat("_ZZZOverlayAvailable", 1f);
                foreach (float scale in new[] { -2f, .5f, 1f, 2f, 3f })
                for (int winding = 0; winding < 2; winding++)
                {
                    material.SetFloat("_OverlayTexScale", scale); material.SetFloat("_SymmetryUV", 0f); material.SetFloat("_DoubleSided", 1f);
                    var uv = front[winding] ? PrimaryUV : AlternateUV;
                    Check(report, "overlay-raw-uv0/scale=" + scale.ToString("R") + "/front=" + front[winding],
                        Draw(camera, meshes[winding], material, pass), coverage, OverlayOracle(uv, scale, 1f, 1f), true);
                    report.overlayCases++;
                }
                material.SetFloat("_SymmetryUV", 1f); material.SetFloat("_DoubleSided", 0f); material.SetFloat("_OverlayTexScale", 2f);
                var alpha = Point(DiffuseTexel, AlternateUV).a * Tint.a;
                foreach (float cutoff in new[] { alpha, Adjacent(alpha), alpha - .01f })
                {
                    material.SetFloat("_SurfaceType", 1f); material.SetFloat("_Cutoff", cutoff);
                    Check(report, "overlay-preserves-cutout-alpha/cutoff=" + cutoff.ToString("R"), Draw(camera, meshes[0], material, pass), coverage,
                        OverlayOracle(AlternateUV, 2f, 1f, 1f), alpha >= cutoff);
                    report.clippingCases++;
                }
                material.SetFloat("_SurfaceType", 0f); material.SetFloat("_UseOverlayTex", 0f); material.SetFloat("_ZZZOverlayAvailable", 0f);
                material.SetFloat("_SymmetryUV", 0f); material.SetFloat("_DoubleSided", 0f); material.SetFloat("_ZZZDebugView", 0f);
                for (int region = 0; region < 5; region++)
                {
                    string suffix = region == 0 ? "" : (region + 1).ToString();
                    material.SetColor("_ShallowColor" + suffix, Shallow[region]); material.SetColor("_ShadowColor" + suffix, Shadow[region]);
                    material.SetFloat("_AlbedoSmoothness" + suffix, Smoothness[region]);
                }
                int frontIndex = front[0] ? 0 : 1;
                var regionValues = new[] { 0f, .1f, .2f, .3f, .4f, .5f, .6f, .7f, .8f, .9f, 1f };
                foreach (float id in regionValues)
                {
                    packed.SetPixel(0, 0, new Color(id, 0f, .75f, 1f)); packed.Apply(false, false);
                    int region = (int)Mathf.Max(0f, 4f - Mathf.Floor(5f * Mathf.Clamp01(id)));
                    foreach (int debug in new[] { 5, 6 })
                    {
                        material.SetFloat("_ZZZLightingDebug", debug);
                        Check(report, "region-color/id=" + id.ToString("R") + "/mode=" + debug,
                            Draw(camera, meshes[frontIndex], material, pass), coverage, (debug == 5 ? Shallow[region] : Shadow[region]).linear, true);
                        report.regionCases++;
                    }
                }
                foreach (float biasSample in new[] { .05f, .15f, .25f, .35f, .45f })
                for (int region = 0; region < 5; region++)
                {
                    float id = (.9f - .2f * region);
                    packed.SetPixel(0, 0, new Color(id, 0f, .75f, 1f)); packed.Apply(false, false);
                    light.SetPixel(0, 0, new Color(.5f, .5f, biasSample, 1f)); light.Apply(false, false);
                    float q = (Mathf.Clamp01(biasSample) * 2f - 1f) * 2f + 1f;
                    var weights = RampOracle(q, Smoothness[region]);
                    foreach (int debug in new[] { 1, 2, 3, 4 })
                    {
                        material.SetFloat("_ZZZLightingDebug", debug);
                        var expected = debug == 1 ? new Color(q / 6f + .5f, q / 6f + .5f, q / 6f + .5f, 1)
                            : debug == 2 ? new Color(weights[0], weights[1], weights[2], 1)
                            : debug == 3 ? new Color(weights[3], weights[4], weights[5], 1) : new Color(weights[6], weights[6], weights[6], 1);
                        Check(report, "controlled-ramp/region=" + region + "/bias=" + biasSample.ToString("R") + "/mode=" + debug,
                            Draw(camera, meshes[frontIndex], material, pass), coverage, expected, true);
                        report.rampCases++;
                    }
                }
                Require(!ShaderUtil.ShaderHasError(shader), "Production Forward compilation failed during fixture draws.");
                report.status = "passed-local-material-production-render-validation";
            }
            catch (Exception error) { report.status = "failed"; report.failure = error.ToString(); throw; }
            finally
            {
                for (int i = owned.Count - 1; i >= 0; i--) if (owned[i]) UnityEngine.Object.DestroyImmediate(owned[i]);
                Directory.CreateDirectory(Path.GetDirectoryName(Output)); File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_LOCAL_MATERIAL_RENDER " + report.status + " cases=" + report.results.Count);
        }

        static Color OverlayOracle(Vector2 diffuseUV, float scale, float request, float available)
        {
            var source = Point(DiffuseTexel, diffuseUV); var overlay = Point(OverlayTexel, PrimaryUV * scale);
            // Source values are serialized Color properties; Unity uploads their
            // RGB to the linear shader domain. Texture fixtures are already linear.
            Color shaderTint = Tint.linear;
            var result = new Color(source.r * shaderTint.r, source.g * shaderTint.g, source.b * shaderTint.b, 1f);
            if (request > .5f && available > .5f)
            {
                result.r = Mathf.Max(0, result.r + overlay.r - .5f);
                result.g = Mathf.Max(0, result.g + overlay.g - .5f);
                result.b = Mathf.Max(0, result.b + overlay.b - .5f);
            }
            return result;
        }
        static float[] RampOracle(float coordinate, float albedoSmoothness)
        {
            float s = Mathf.Max(.00001f, albedoSmoothness), inv = 1f / s;
            float ax = 3f * coordinate; ax = ax + 3f;
            float ay = coordinate * 3f - 1.5f * s; ay = ay + 1f;
            float az = coordinate * 3f - 4.5f * s; az = az - 1f;
            float denominator = -s * 3f + 2f; ax /= denominator; ay /= denominator; az /= denominator;
            float bx = (coordinate + .333299994f) * inv + .5f;
            float by = (coordinate - .333299994f) * inv + .5f;
            float bz = (coordinate - .333299994f) * inv - .5f;
            return new[] { Mathf.Clamp01(1f - ax), Mathf.Clamp01(Mathf.Min(1f - bx, ax)), Mathf.Clamp01(Mathf.Min(bx, 1f - ay)),
                Mathf.Clamp01(Mathf.Min(1f - by, ay)), Mathf.Clamp01(Mathf.Min(1f - bz, by)), Mathf.Clamp01(Mathf.Min(bz, 1f - az)), Mathf.Clamp01(az) };
        }
        static void Check(Report report, string name, Color[] pixels, bool[] coverage, Color expected, bool visible)
        {
            var result = new Result { name = name };
            for (int i = 0; i < pixels.Length; i++)
            {
                bool covered = Covered(pixels[i]); if (covered) result.coveredPixels++;
                if (covered != (coverage[i] && visible)) result.maskMismatches++;
                if (!Finite(pixels[i])) result.nonFinitePixels++;
                if (!coverage[i] || !visible) continue;
                result.comparedPixels++;
                for (int c = 0; c < 4; c++) result.maxAbsoluteError = Mathf.Max(result.maxAbsoluteError, Mathf.Abs(pixels[i][c] - expected[c]));
            }
            result.passed = result.maskMismatches == 0 && result.nonFinitePixels == 0 && result.maxAbsoluteError <= Limit
                && (!visible || result.comparedPixels > 0);
            report.results.Add(result);
            Require(result.passed, name + ": mask=" + result.maskMismatches + ", error=" + result.maxAbsoluteError + ", nonfinite=" + result.nonFinitePixels);
        }
        static Material Material(Shader shader)
        {
            var value = new Material(shader);
            value.SetFloat("_ZZZStandardInputs", 1); value.SetFloat("_BumpScale", 0); value.SetFloat("_UseNormalMap", 0);
            value.SetFloat("_ZZZEyeInputs", 0); value.SetFloat("_ZZZFaceEyeInputs", 0); value.SetFloat("_UseVertexColor", 0);
            value.SetFloat("_UseOverlayTex", 0); value.SetFloat("_ZZZOverlayAvailable", 0); value.SetFloat("_ZZZGlobalMipBias", 0);
            value.SetFloat("_SurfaceType", 0); value.SetFloat("_Cull", (float)CullMode.Off); value.SetFloat("_ZWrite", 1);
            value.SetFloat("_SrcBlend", (float)BlendMode.One); value.SetFloat("_DstBlend", (float)BlendMode.Zero);
            value.SetFloat("_AlphaSrcBlend", (float)BlendMode.One); value.SetFloat("_AlphaDstBlend", (float)BlendMode.Zero);
            value.SetColor("_Color", Color.white); value.DisableKeyword("_MATCAP_ON");
            return value;
        }
        static Mesh Quad(bool reverse)
        {
            var value = new Mesh { name = "ZZZ constant UV overlay/ramp fixture" };
            value.vertices = new[] { new Vector3(-.8f, -.8f, 0), new Vector3(.8f, -.8f, 0), new Vector3(.8f, .8f, 0), new Vector3(-.8f, .8f, 0) };
            value.normals = Enumerable.Repeat(Vector3.forward, 4).ToArray(); value.tangents = Enumerable.Repeat(new Vector4(1, 0, 0, 1), 4).ToArray();
            value.uv = Enumerable.Repeat(PrimaryUV, 4).ToArray(); value.SetUVs(3, Enumerable.Repeat(AlternateUV, 4).ToArray());
            // Blue bit32 zeros the native alpha correction independently of candidate vertex tint.
            value.colors = Enumerable.Repeat(new Color(1f, 1f, 32f / 255f, 1f), 4).ToArray();
            value.triangles = reverse ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }; value.RecalculateBounds();
            return value;
        }
        static Texture2D Texture(int width, int height, Func<int, int, Color> color)
        {
            var value = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 0, mipMapBias = 0 };
            var pixels = new Color[width * height]; for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) pixels[y * width + x] = color(x, y);
            value.SetPixels(pixels); value.Apply(false, false); return value;
        }
        static Color DiffuseTexel(int x, int y) => new Color(.125f + x * .25f, -.25f + y * .5f, .25f + (x + y) * .25f, (x + y) % 2 == 0 ? .25f : .75f);
        static Color OverlayTexel(int x, int y) => new Color(-.75f + x * .75f, -.5f + y * .5f, -.25f + (x + y) * .125f, 1f);
        static Color Point(Func<int, int, Color> texture, Vector2 uv) => texture(Mathf.FloorToInt(Mathf.Repeat(uv.x, 1f) * 4f), Mathf.FloorToInt(Mathf.Repeat(uv.y, 1f) * 4f));
        static Color[] Draw(Camera camera, Mesh mesh, Material material, int pass)
        {
            var savedTarget = RenderTexture.active;
            var savedView = Shader.GetGlobalMatrix("unity_MatrixV"); var savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            var lightPosition = Shader.GetGlobalVector("_MainLightPosition"); var lightColor = Shader.GetGlobalVector("_MainLightColor");
            bool[] keywords = LightKeywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
            var commands = new CommandBuffer { name = "ZZZ local material production Forward fixture" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0, 0, Size, Size)); commands.ClearRenderTarget(true, true, Clear);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                foreach (string keyword in LightKeywords) commands.DisableShaderKeyword(keyword);
                commands.SetGlobalVector("_MainLightPosition", new Vector4(0, 0, 1, 0)); commands.SetGlobalVector("_MainLightColor", Vector4.one);
                commands.DrawMesh(mesh, Matrix4x4.identity, material, 0, pass);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); readback.Apply(false, false); return readback.GetPixels();
            }
            finally
            {
                Shader.SetGlobalVector("_MainLightPosition", lightPosition); Shader.SetGlobalVector("_MainLightColor", lightColor);
                for (int i = 0; i < LightKeywords.Length; i++) if (keywords[i]) Shader.EnableKeyword(LightKeywords[i]); else Shader.DisableKeyword(LightKeywords[i]);
                Shader.SetGlobalMatrix("unity_MatrixV", savedView); Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection);
                RenderTexture.active = savedTarget; commands.Release(); target.Release(); UnityEngine.Object.DestroyImmediate(target); UnityEngine.Object.DestroyImmediate(readback);
            }
        }
        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }
        static bool Covered(Color value) => value.r > -2f;
        static bool Finite(Color value) => !float.IsNaN(value.r) && !float.IsInfinity(value.r) && !float.IsNaN(value.g) && !float.IsInfinity(value.g) && !float.IsNaN(value.b) && !float.IsInfinity(value.b) && !float.IsNaN(value.a) && !float.IsInfinity(value.a);
        static float Adjacent(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) + 1);
        static float Previous(float value) => BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value) - 1);
        static void Require(bool condition, string detail) { if (!condition) throw new InvalidOperationException(detail); }
        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif

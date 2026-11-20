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
    // Directly executes named production passes. No scene, Renderer Feature, replacement
    // shader, or Viewer setting is created. All fixtures are transient editor objects.
    public static class ZZZStandardPassRenderChecks
    {
        const string Output = "D:/ZZZ_unpack/work/material-validation/standard-surface-pass-report.json";
        const string ShaderPath = "Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const int Size = 96;
        const float NormalTolerance = .00002f;
        static readonly Color Unwritten = new Color(-8f, -8f, -8f, -8f);
        static readonly string[] Passes = { "ForwardLitCandidate", "DepthNormals", "DepthOnly", "ShadowCaster" };
        static readonly string[] ControlledKeywords = { "_GBUFFER_NORMALS_OCT", "_CASTING_PUNCTUAL_LIGHT_SHADOW" };
        static readonly Vector3 LowerNormalSample = new Vector3(.27f, .68f, .25f);
        static readonly Vector3 UpperNormalSample = new Vector3(.74f, .41f, .75f);

        [Serializable] sealed class Result
        {
            public string fixture, pass;
            public bool frontFace, passed;
            public int comparedPixels, coveredPixels, expectedCoveredPixels, maskMismatches, nonFinitePixels;
            public float maximumExpectedNormalError, maximumForwardDepthNormalError;
        }
        [Serializable] sealed class Report
        {
            public string status = "running", createdAtUtc, graphicsApi, shaderSha256, failure;
            public string scope = "Fixed synthetic inputs through actual production pass indices. Forward debug 3 and raw DepthNormals are compared to a separate scalar normal reference; four-pass cutout depth writes are read with an opaque witness behind the subject. This is pass consistency, not original-game lighting parity.";
            public int normalFixtures, cutoutPassFixtures, windingProbes, depthOrderingControls;
            public bool usesReversedZ;
            public float subjectNdcZ, witnessNdcZ;
            public float normalAbsoluteErrorLimit = NormalTolerance;
            public List<Result> results = new List<Result>();
        }
        sealed class CutoutCase
        {
            public string name;
            public bool opaque, doubleSided, symmetry, vertexAlpha, colorReject, lastMip;
        }

        [MenuItem("HoShader/ZZZ/Validate Standard Production Pass Outputs")]
        public static void Run() => Run(AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath));

        public static void Run(Shader shader)
        {
            var report = new Report { createdAtUtc = DateTime.UtcNow.ToString("O"), graphicsApi = SystemInfo.graphicsDeviceType.ToString() };
            var owned = new List<UnityEngine.Object>();
            try
            {
                if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("The production shader must compile before pass validation.");
                report.shaderSha256 = Hash("D:/Unity_Fork/HoShader/ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader");
                var subject = Own(owned, CreateMaterial(shader));
                var witness = Own(owned, CreateMaterial(shader));
                var white = Own(owned, CreateSolidTexture());
                var light = Own(owned, CreateNormalTexture());
                var alpha = Own(owned, CreateAlphaTexture());
                subject.SetTexture("_MainTex", white);
                subject.SetTexture("_LightTex", light);
                witness.SetTexture("_MainTex", white);
                witness.SetTexture("_LightTex", light);
                witness.SetFloat("_ZZZDebugView", 1f);
                var cameraObject = Own(owned, new GameObject("ZZZ pass validation camera", typeof(Camera)) { hideFlags = HideFlags.HideAndDontSave });
                var camera = cameraObject.GetComponent<Camera>();
                camera.enabled = false;
                cameraObject.transform.position = new Vector3(0f, 0f, -2f);
                camera.orthographic = true;
                camera.orthographicSize = 1f;
                camera.aspect = 1f;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 10f;
                var viewProjection = GL.GetGPUProjectionMatrix(camera.projectionMatrix, true) * camera.worldToCameraMatrix;
                var subjectClip = viewProjection * new Vector4(0f, 0f, 0f, 1f);
                var witnessClip = viewProjection * new Vector4(0f, 0f, .25f, 1f);
                report.usesReversedZ = SystemInfo.usesReversedZBuffer;
                report.subjectNdcZ = subjectClip.z / subjectClip.w;
                report.witnessNdcZ = witnessClip.z / witnessClip.w;
                var meshes = new[] { Own(owned, CreateQuad(false)), Own(owned, CreateQuad(true)) };
                var rearWitnessMesh = Own(owned, CreateQuad(false, .25f));
                var frontWitnessMesh = Own(owned, CreateQuad(false, -.25f));
                var indices = Passes.ToDictionary(name => name, name => subject.FindPass(name));
                if (indices.Values.Any(index => index < 0)) throw new InvalidOperationException("A required named production pass is missing.");
                subject.SetFloat("_ZZZDebugView", 1f);
                var fullPixels = Draw(camera, meshes[0], subject, indices[Passes[0]], null, null, -1, Unwritten);
                var fullMask = fullPixels.Select(Covered).ToArray();
                if (fullMask.Count(value => value) < Size * Size / 2) throw new InvalidOperationException("The fixture with culling disabled did not cover the expected viewport area.");
                var faces = new bool[2];
                for (int winding = 0; winding < 2; winding++)
                {
                    subject.SetFloat("_Cull", (float)CullMode.Back);
                    var pixels = Draw(camera, meshes[winding], subject, indices[Passes[0]], null, null, -1, Unwritten);
                    int count = pixels.Count(Covered);
                    faces[winding] = count == fullMask.Count(value => value);
                    if (!faces[winding] && count != 0) throw new InvalidOperationException("The back-cull probe returned partial coverage.");
                    report.windingProbes++;
                }
                if (faces[0] == faces[1]) throw new InvalidOperationException("Opposite index windings must identify one front-facing and one back-facing fixture.");
                subject.SetFloat("_Cull", (float)CullMode.Off);
                // Deliberately nonidentity: Standard must ignore this ST in all four passes.
                subject.SetTextureScale("_MainTex", new Vector2(.37f, .81f));
                subject.SetTextureOffset("_MainTex", new Vector2(.16f, .07f));
                for (int winding = 0; winding < 2; winding++)
                for (int selection = 0; selection < 3; selection++)
                {
                    subject.SetFloat("_DoubleSided", selection == 1 ? 1f : 0f);
                    subject.SetFloat("_SymmetryUV", selection == 2 ? 1f : 0f);
                    subject.SetFloat("_ZZZDebugView", 3f);
                    bool alternateData = !faces[winding] && selection == 1;
                    Vector3 expected = ReferenceNormal(alternateData ? UpperNormalSample : LowerNormalSample, faces[winding]);
                    var forward = Draw(camera, meshes[winding], subject, indices[Passes[0]], null, null, -1, Unwritten);
                    var depth = Draw(camera, meshes[winding], subject, indices[Passes[1]], null, null, -1, Unwritten);
                    var result = new Result { fixture = "normal-selection-" + selection, pass = "Forward/debug3 + DepthNormals/raw", frontFace = faces[winding] };
                    for (int pixel = 0; pixel < fullMask.Length; pixel++)
                    {
                        if (!Finite(forward[pixel]) || !Finite(depth[pixel])) result.nonFinitePixels++;
                        if (Covered(forward[pixel]) != fullMask[pixel] || Covered(depth[pixel]) != fullMask[pixel]) result.maskMismatches++;
                        if (!fullMask[pixel]) continue;
                        result.comparedPixels++;
                        var f = new Vector3(forward[pixel].r * 2f - 1f, forward[pixel].g * 2f - 1f, forward[pixel].b * 2f - 1f);
                        var d = new Vector3(depth[pixel].r, depth[pixel].g, depth[pixel].b);
                        result.maximumExpectedNormalError = Mathf.Max(result.maximumExpectedNormalError, MaxAbs(f - expected), MaxAbs(d - expected));
                        result.maximumForwardDepthNormalError = Mathf.Max(result.maximumForwardDepthNormalError, MaxAbs(f - d));
                    }
                    result.coveredPixels = result.expectedCoveredPixels = result.comparedPixels;
                    result.passed = result.comparedPixels > 0 && result.maskMismatches == 0 && result.nonFinitePixels == 0
                        && result.maximumExpectedNormalError <= NormalTolerance && result.maximumForwardDepthNormalError <= NormalTolerance;
                    report.results.Add(result);
                    report.normalFixtures++;
                    Assert(result);
                }

                var cutouts = new[]
                {
                    new CutoutCase { name = "opaque-depth-control", opaque = true },
                    new CutoutCase { name = "uv0-alpha" },
                    new CutoutCase { name = "backface-uv3-alpha", doubleSided = true },
                    new CutoutCase { name = "encoded-diffuse-uv3-alpha", symmetry = true },
                    new CutoutCase { name = "vertex-alpha", vertexAlpha = true },
                    new CutoutCase { name = "tint-alpha-reject", colorReject = true },
                    new CutoutCase { name = "mip-bias-last-alpha", lastMip = true }
                };
                var witnessReference = Draw(camera, null, null, -1, rearWitnessMesh, witness, indices[Passes[0]], Color.black);
                var witnessMask = witnessReference.Select(pixel => pixel.r > .9f && pixel.g > .9f && pixel.b > .9f).ToArray();
                if (!witnessMask.SequenceEqual(fullMask)) throw new InvalidOperationException("The unoccluded witness must match fixture coverage.");
                subject.SetFloat("_SurfaceType", 0f);
                subject.SetFloat("_ZZZDebugView", 3f);
                foreach (string pass in Passes)
                for (int location = 0; location < 2; location++)
                {
                    bool rear = location == 0;
                    var pixels = Draw(camera, meshes[0], subject, indices[pass], rear ? rearWitnessMesh : frontWitnessMesh,
                        witness, indices[Passes[0]], Color.black);
                    var result = new Result { fixture = rear ? "rear-witness-occluded" : "front-witness-visible", pass = pass, frontFace = faces[0] };
                    for (int pixel = 0; pixel < pixels.Length; pixel++)
                    {
                        if (!Finite(pixels[pixel])) result.nonFinitePixels++;
                        if (!fullMask[pixel]) continue;
                        result.comparedPixels++;
                        bool blocked = !WhiteWitness(pixels[pixel]);
                        if (blocked) result.coveredPixels++;
                        if (rear) result.expectedCoveredPixels++;
                        if (blocked != rear) result.maskMismatches++;
                    }
                    result.passed = result.comparedPixels > 0 && result.maskMismatches == 0 && result.nonFinitePixels == 0;
                    report.results.Add(result);
                    report.depthOrderingControls++;
                    Assert(result);
                }
                foreach (var fixture in cutouts)
                for (int winding = 0; winding < 2; winding++)
                {
                    subject.SetTexture("_MainTex", fixture.vertexAlpha || fixture.colorReject ? white : alpha);
                    subject.SetFloat("_SurfaceType", fixture.opaque ? 0f : 1f);
                    subject.SetFloat("_DoubleSided", fixture.doubleSided ? 1f : 0f);
                    subject.SetFloat("_SymmetryUV", fixture.symmetry ? 1f : 0f);
                    subject.SetFloat("_UseVertexColor", fixture.vertexAlpha ? 1f : 0f);
                    subject.SetFloat("_VertexColorStrength", 1f);
                    subject.SetFloat("_ZZZGlobalMipBias", fixture.lastMip ? 8f : 0f);
                    subject.SetColor("_Color", new Color(1f, 1f, 1f, fixture.colorReject ? .25f : .8f));
                    subject.SetFloat("_Cutoff", .5f);
                    subject.SetFloat("_ZZZDebugView", 3f);
                    bool alternateDiffuse = (!faces[winding] && fixture.doubleSided) || fixture.symmetry;
                    bool[] firstMask = null;
                    foreach (string pass in Passes)
                    {
                        var pixels = Draw(camera, meshes[winding], subject, indices[pass], rearWitnessMesh, witness, indices[Passes[0]], Color.black);
                        // A white rear witness replaces every pixel whose depth is unwritten.
                        // The subject's diagnostic values cannot be white in all RGB channels;
                        // depth-only/color-masked passes leave the black clear color instead.
                        var mask = pixels.Select((pixel, index) => witnessMask[index] && !WhiteWitness(pixel)).ToArray();
                        var result = new Result { fixture = fixture.name, pass = pass, frontFace = faces[winding] };
                        for (int pixel = 0; pixel < pixels.Length; pixel++)
                        {
                            if (!Finite(pixels[pixel])) result.nonFinitePixels++;
                            if (firstMask != null && mask[pixel] != firstMask[pixel]) result.maskMismatches++;
                            int x = pixel % Size, y = pixel / Size;
                            float worldX = 2f * (x + .5f) / Size - 1f, worldY = 2f * (y + .5f) / Size - 1f;
                            if (!witnessMask[pixel] || Mathf.Abs(worldX) > .65f || Mathf.Abs(worldY) > .65f) continue;
                            float u = (worldX + .8f) / 1.6f;
                            float sampleAlpha = fixture.vertexAlpha || fixture.colorReject ? 1f
                                : fixture.lastMip ? .1f : ((u < .5f) != alternateDiffuse ? 1f : .1f);
                            float opacity = sampleAlpha * (fixture.colorReject ? .25f : .8f) * (fixture.vertexAlpha ? 1f - .8f * u : 1f);
                            // Exclude the discontinuity only from the independent CPU oracle;
                            // the four GPU masks must still agree at every covered pixel.
                            if (!fixture.opaque && (Mathf.Abs(u - .5f) < .02f || Mathf.Abs(opacity - .5f) < .02f)) continue;
                            bool expected = fixture.opaque || opacity >= .5f;
                            result.comparedPixels++;
                            if (expected) result.expectedCoveredPixels++;
                            if (mask[pixel]) result.coveredPixels++;
                            if (mask[pixel] != expected) result.maskMismatches++;
                        }
                        result.passed = result.comparedPixels > 0 && result.maskMismatches == 0 && result.nonFinitePixels == 0;
                        report.results.Add(result);
                        report.cutoutPassFixtures++;
                        Assert(result);
                        if (firstMask == null) firstMask = mask;
                    }
                }
                if (ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("Production pass compilation failed during fixture draws.");
                report.status = "passed-standard-production-pass-validation";
            }
            catch (Exception error)
            {
                report.status = "failed";
                report.failure = error.ToString();
                throw;
            }
            finally
            {
                for (int index = owned.Count - 1; index >= 0; index--) if (owned[index]) UnityEngine.Object.DestroyImmediate(owned[index]);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));
                File.WriteAllText(Output, JsonUtility.ToJson(report, true));
            }
            Debug.Log("ZZZ_STANDARD_PRODUCTION_PASSES " + report.status + " normal=" + report.normalFixtures + " cutout=" + report.cutoutPassFixtures);
        }

        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }
        static void Assert(Result result)
        {
            if (!result.passed) throw new InvalidOperationException(result.fixture + "/" + result.pass + "/front=" + result.frontFace
                + ": mask mismatches=" + result.maskMismatches + ", normal error=" + result.maximumExpectedNormalError
                + ", Forward/DepthNormals error=" + result.maximumForwardDepthNormalError + ", nonfinite=" + result.nonFinitePixels);
        }
        static Material CreateMaterial(Shader shader)
        {
            var material = new Material(shader);
            material.SetFloat("_ZZZStandardInputs", 1f);
            material.SetFloat("_BumpScale", 1f);
            material.SetFloat("_UseNormalMap", 0f);
            material.SetFloat("_UseVertexColor", 0f);
            material.SetFloat("_ZZZGlobalMipBias", 0f);
            material.SetFloat("_DoubleSided", 0f);
            material.SetFloat("_SymmetryUV", 0f);
            material.SetFloat("_SurfaceType", 0f);
            material.SetFloat("_Cull", (float)CullMode.Off);
            material.SetFloat("_ZWrite", 1f);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.Zero);
            material.SetColor("_Color", Color.white);
            material.DisableKeyword("_MATCAP_ON");
            return material;
        }
        static Mesh CreateQuad(bool reverse, float z = 0f)
        {
            var mesh = new Mesh { name = "ZZZ known UV0/UV3 pass fixture" };
            mesh.vertices = new[] { new Vector3(-.8f, -.8f, z), new Vector3(.8f, -.8f, z), new Vector3(.8f, .8f, z), new Vector3(-.8f, .8f, z) };
            mesh.normals = Enumerable.Repeat(Vector3.forward, 4).ToArray();
            mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 4).ToArray();
            mesh.uv = new[] { new Vector2(0f, .25f), new Vector2(1f, .25f), new Vector2(1f, .25f), new Vector2(0f, .25f) };
            mesh.SetUVs(3, new[] { new Vector2(1f, .75f), new Vector2(2f, .75f), new Vector2(2f, .75f), new Vector2(1f, .75f) });
            mesh.colors = new[] { Color.white, new Color(1f, 1f, 1f, .2f), new Color(1f, 1f, 1f, .2f), Color.white };
            mesh.triangles = reverse ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }
        static Texture2D CreateSolidTexture()
        {
            var texture = NewTexture(2, 2, false);
            texture.SetPixels(Enumerable.Repeat(Color.white, 4).ToArray());
            texture.Apply(false, false);
            return texture;
        }
        static Texture2D CreateNormalTexture()
        {
            var texture = NewTexture(2, 2, false);
            var lower = new Color(LowerNormalSample.x, LowerNormalSample.y, LowerNormalSample.z, 1f);
            var upper = new Color(UpperNormalSample.x, UpperNormalSample.y, UpperNormalSample.z, 1f);
            texture.SetPixels(new[] { lower, lower, upper, upper });
            texture.Apply(false, false);
            return texture;
        }
        static Texture2D CreateAlphaTexture()
        {
            var texture = NewTexture(4, 4, true);
            var pixels = new Color[16];
            for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) pixels[y * 4 + x] = new Color(1f, 1f, 1f, (x < 2) != (y >= 2) ? 1f : .1f);
            texture.SetPixels(pixels, 0);
            texture.SetPixels(Enumerable.Repeat(Color.white, 4).ToArray(), 1);
            texture.SetPixels(new[] { new Color(1f, 1f, 1f, .1f) }, 2);
            texture.Apply(false, false);
            return texture;
        }
        static Texture2D NewTexture(int width, int height, bool mips) => new Texture2D(width, height, TextureFormat.RGBAFloat, mips, true)
        { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat, anisoLevel = 0, mipMapBias = 0f };
        static Vector3 ReferenceNormal(Vector3 sample, bool front)
        {
            float x = Mathf.Clamp01(sample.x) * 2f - 1.00399995f;
            float y = Mathf.Clamp01(sample.y) * 2f - 1.00399995f;
            float z = Mathf.Sqrt(1f - Mathf.Min(1f, x * x + y * y)) * (front ? 1f : -1f);
            float inverseLength = 1f / Mathf.Sqrt(x * x + y * y + z * z);
            return new Vector3(x * inverseLength, y * inverseLength, z * inverseLength);
        }
        static Color[] Draw(Camera camera, Mesh subjectMesh, Material subject, int subjectPass,
            Mesh witnessMesh, Material witness, int witnessPass, Color clear)
        {
            var previousTarget = RenderTexture.active;
            var savedView = Shader.GetGlobalMatrix("unity_MatrixV");
            var savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            var savedBias = Shader.GetGlobalVector("_ShadowBias");
            var savedDirection = Shader.GetGlobalVector("_LightDirection");
            var keywordStates = ControlledKeywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true);
            var commands = new CommandBuffer { name = "ZZZ fixed production pass output check" };
            try
            {
                target.Create();
                commands.SetRenderTarget(target);
                commands.SetViewport(new Rect(0, 0, Size, Size));
                commands.ClearRenderTarget(true, true, clear);
                // This API accepts the camera projection and converts it for the graphics
                // backend. Passing GL.GetGPUProjectionMatrix here applies D3D depth reversal twice.
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix);
                foreach (string keyword in ControlledKeywords) commands.DisableShaderKeyword(keyword);
                commands.SetGlobalVector("_ShadowBias", Vector4.zero);
                commands.SetGlobalVector("_LightDirection", new Vector4(0f, 0f, -1f, 0f));
                if (subjectMesh) commands.DrawMesh(subjectMesh, Matrix4x4.identity, subject, 0, subjectPass);
                if (witnessMesh)
                {
                    commands.DrawMesh(witnessMesh, Matrix4x4.identity, witness, 0, witnessPass);
                }
                commands.SetGlobalVector("_ShadowBias", savedBias);
                commands.SetGlobalVector("_LightDirection", savedDirection);
                for (int index = 0; index < ControlledKeywords.Length; index++)
                    if (keywordStates[index]) commands.EnableShaderKeyword(ControlledKeywords[index]); else commands.DisableShaderKeyword(ControlledKeywords[index]);
                Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target;
                readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                readback.Apply(false, false);
                return readback.GetPixels();
            }
            finally
            {
                // Restore explicitly even if command execution or readback failed halfway.
                Shader.SetGlobalVector("_ShadowBias", savedBias);
                Shader.SetGlobalVector("_LightDirection", savedDirection);
                for (int index = 0; index < ControlledKeywords.Length; index++)
                    if (keywordStates[index]) Shader.EnableKeyword(ControlledKeywords[index]); else Shader.DisableKeyword(ControlledKeywords[index]);
                Shader.SetGlobalMatrix("unity_MatrixV", savedView);
                Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection);
                RenderTexture.active = previousTarget;
                commands.Release();
                target.Release();
                UnityEngine.Object.DestroyImmediate(target);
                UnityEngine.Object.DestroyImmediate(readback);
            }
        }
        static bool Covered(Color value) => value.r > -2f;
        static bool WhiteWitness(Color value) => value.r > .9f && value.g > .9f && value.b > .9f;
        static bool Finite(Color value) => Finite(value.r) && Finite(value.g) && Finite(value.b) && Finite(value.a);
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static float MaxAbs(Vector3 value) => Mathf.Max(Mathf.Abs(value.x), Mathf.Abs(value.y), Mathf.Abs(value.z));
        static string Hash(string path)
        {
            using (var source = File.OpenRead(path)) using (var hash = SHA256.Create()) return BitConverter.ToString(hash.ComputeHash(source)).Replace("-", "").ToLowerInvariant();
        }
    }
}
#endif

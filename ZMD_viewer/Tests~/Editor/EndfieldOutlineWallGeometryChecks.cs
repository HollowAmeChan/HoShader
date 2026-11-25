using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Root-owned resident pure-kernel probe. No scene, asset mutation or Editor exit.</summary>
    public static class EndfieldOutlineWallGeometryChecks
    {
        const string DirectoryPath = "TestResults/ArdeliaFurSource/OpaqueOutlinePrefix/Wall88";
        const string ContractPath = DirectoryPath + "/wall88-depth-source-contract.json";
        const string ModulePath = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineWallGeometry.hlsl";
        const string ShaderName = "Hidden/HoShader/Endfield/Tests/OutlineWallGeometry";
        const string ContractSHA = "9964cb5948c60abc473f67c250c9aa26610cf36e865175cd4adca319d73f043a";
        const string VertexSHA = "0bc5f2d341ef5019247efce481bdb94da87bb65da736e204a1d41016a33a4f7a";
        const float RelativeTolerance = 4e-6f, OffsetTolerance = 2e-7f, ClipTolerance = 1.6e-5f;

        public static void RunProduction()
        {
            var rows = new JArray();
            var report = new JObject
            {
                ["schema"] = "endfield-outline-wall88-production-cutpoints-v1", ["passed"] = false,
                ["scope"] = "Production EndfieldOutlineWallPosition and EndfieldOutlineWallProject in a vertex shader, 1028 original POSITION values plus five selected-source JSON spot controls. SV_VertexID points transport relative position, radial offset and pre-jitter clip without interpolation to three native RGBAFloat MRTs. Expectations are bounded CPU original-instruction fixtures using actual88 CB inputs; this is not an original GPU oracle, unchanged wholeVS replay, raster/depth/stencil/coverage, current producer binding, source-to-preview mapping or original-frame acceptance. Captured raster jitter is deliberately omitted; projection compares independently evaluated source168..171 before jitter, never sourceClip minus jitter.",
                ["graphicsApi"] = SystemInfo.graphicsDeviceType.ToString(), ["unityVersion"] = Application.unityVersion,
                ["draws"] = 0, ["points"] = 0, ["rawFloatReadbacks"] = 0, ["rows"] = rows,
                ["relativeMaximumError"] = 0, ["radialOffsetMaximumError"] = 0, ["preJitterClipMaximumError"] = 0,
                ["relativeTolerance"] = RelativeTolerance, ["radialOffsetTolerance"] = OffsetTolerance, ["preJitterClipTolerance"] = ClipTolerance,
            };
            Material material = null; ComputeBuffer input = null; RenderTexture[] targets = null; CommandBuffer command = null;
            bool oldAsync = ShaderUtil.allowAsyncCompilation, oldSrgb = GL.sRGBWrite; RenderTexture oldActive = RenderTexture.active;
            var checkedFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Need(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11
                    && SystemInfo.supportedRenderTargetCount >= 3 && SystemInfo.supportsAsyncGPUReadback, "Require original D3D11/little-endian three-MRT float readback host.");
                var contractBytes = File.ReadAllBytes(ContractPath); Need(EqualHash(Hash(contractBytes), ContractSHA), "Frozen Wall88 pre-jitter source contract changed."); JObject contract = JObject.Parse(System.Text.Encoding.UTF8.GetString(contractBytes));
                report["contract"] = FileProof(ContractPath);
                Need(contract.Value<string>("schema") == "endfield-ardelia-wall88-depth-source-contract-v1" && contract.Value<bool>("passed"), "Passing independent Wall88 source contract required.");
                Check(contract["extractor"]); Check(contract["sourceVS"]["source"]); Check(contract["sourcePS"]["source"]);
                Need(S(contract["sourceVS"], "runtimeHash") == "0b2c21d04a1299b5" && EqualHash(S(contract["sourceVS"]["source"], "sha256"), VertexSHA)
                    && FNV(File.ReadAllBytes(S(contract["sourceVS"]["source"], "path"))) == "0b2c21d04a1299b5", "Original selected VS SHA/FNV differs.");
                Need(S(contract["sourcePS"], "runtimeHash") == "50d5e538409d32dc", "Original Wall88 PS identity differs.");
                var oracle = (JObject)contract["boundedOriginalVSOracle"];
                Need(oracle.Value<int>("vertexCount") == 1028 && ((JArray)oracle["fixtures"]).Count == 5, "Expected1028 original vertices and five source JSON spot fixtures.");
                var positions = Floats(contract["inputPositions"], 1028 * 3);
                var relative = Floats(oracle["relativePosition"], 1028 * 3); var offset = Floats(oracle["radialOffsets"], 1028 * 3);
                Need(oracle["preJitterClips"] != null, "Source audit must export independent168..171 preJitterClips; source-current-clip cannot be unjittered by subtraction.");
                var clip = Floats(oracle["preJitterClips"], 1028 * 4);
                var windows = ((JArray)contract["physicalConstantWindows"]).OfType<JObject>().ToArray();
                Need(windows.Length == 6, "Require six actual Wall88 CB windows.");
                var actual = new Dictionary<string, byte[]>();
                foreach (var window in windows)
                {
                    Check(window["pool"]); Check(window["copiedWindow"]);
                    byte[] copy = File.ReadAllBytes(S(window["copiedWindow"], "path"));
                    Need(copy.Length == window.Value<int>("lengthBytes") && EqualHash(Hash(copy), S(window, "windowSHA256")), "Frozen physical CB window hash/extent differs.");
                    using (var stream = File.OpenRead(S(window["pool"], "path")))
                    {
                        long first = window.Value<long>("offsetBytes"); Need(first >= 0 && first + copy.Length <= stream.Length, "Physical CB window exceeds pool.");
                        stream.Position = first; var raw = new byte[copy.Length]; int done = 0;
                        while (done < raw.Length) { int count = stream.Read(raw, done, raw.Length - done); Need(count > 0, "Truncated CB pool."); done += count; }
                        Need(raw.SequenceEqual(copy), "Copied CB window differs from original physical pool bytes.");
                    }
                    actual.Add(S(window, "stage") + window.Value<int>("slot"), copy);
                }
                Matrix4x4 objectToSource = Columns(actual["VS3"], 0), projection = Columns(actual["VS1"], 32 * 16);
                Vector4 camera = Vec(actual["VS1"], 44 * 16); float vertexOffset = BitConverter.ToSingle(actual["VS4"], 52), instanceGate = BitConverter.ToSingle(actual["VS0"], 16);
                Need(MatrixError(objectToSource, Rows((JArray)contract["sourceObjectToWorld"])) == 0 && MatrixError(projection, Rows((JArray)contract["sourceRelativeVP"])) == 0
                    && camera.x == (float)contract["sourceCameraOrigin"][0] && camera.y == (float)contract["sourceCameraOrigin"][1] && camera.z == (float)contract["sourceCameraOrigin"][2]
                    && vertexOffset == 0 && instanceGate == 0, "Raw source matrix/camera/static-branch gates differ from the contract.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(ModulePath); Need(package != null, "Production WallGeometry package missing.");
                report["productionModule"] = FileProof(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldOutlineWallGeometry.hlsl"));
                report["productionStageGeometry"] = FileProof(Path.Combine(package.resolvedPath, "Runtime/Shaders/EndfieldStageGeometry.hlsl"));
                var shader = Shader.Find(ShaderName); Need(shader != null && shader.isSupported, "Root must stage the production Wall cutpoint probe shader first.");
                ShaderUtil.allowAsyncCompilation = false; GL.sRGBWrite = false;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave }; Need(material.passCount == 1, "Expected one direct production vertex cutpoint pass.");
                ShaderUtil.CompilePass(material, 0, true); CheckShader(shader); command = new CommandBuffer { name = "Original Wall88 geometry cutpoints" };
                material.SetMatrix("_ProbeObjectToSource", objectToSource); material.SetMatrix("_ProbeProjection", projection);
                material.SetVector("_ProbeSourceCamera", camera); material.SetFloat("_ProbeVertexCameraOffset", vertexOffset); material.SetFloat("_ProbeInstanceCameraGate", instanceGate);
                Draw("all-source-positions", positions, relative, offset, clip, Enumerable.Range(0, 1028).ToArray());
                var spots = ((JArray)oracle["fixtures"]).OfType<JObject>().ToArray();
                Need(spots.Select(x => x.Value<int>("vertex")).SequenceEqual(new[] { 0, 1, 2, 514, 1027 }), "Selected-source spot vertex identities differ.");
                foreach (var spot in spots)
                {
                    int vertex = spot.Value<int>("vertex"); Need(vertex >= 0 && vertex < 1028 && spot["preJitterClip"] != null, "Missing selected-source pre-jitter JSON spot fixture.");
                    Need(ReadVector(spot["positionOS"], 3).SequenceEqual(positions.Skip(vertex * 3).Take(3))
                        && ReadVector(spot["sourceOffsetRelativePosition"], 3).SequenceEqual(relative.Skip(vertex * 3).Take(3))
                        && ReadVector(spot["sourceRadialOffset"], 3).SequenceEqual(offset.Skip(vertex * 3).Take(3))
                        && ReadVector(spot["preJitterClip"], 4).SequenceEqual(clip.Skip(vertex * 4).Take(4)), "JSON spot does not match the independently frozen binary cutpoints.");
                }
                Draw("five-source-json-spot-controls", spots.SelectMany(x => ReadVector(x["positionOS"], 3)).ToArray(),
                    spots.SelectMany(x => ReadVector(x["sourceOffsetRelativePosition"], 3)).ToArray(), spots.SelectMany(x => ReadVector(x["sourceRadialOffset"], 3)).ToArray(),
                    spots.SelectMany(x => ReadVector(x["preJitterClip"], 4)).ToArray(), spots.Select(x => x.Value<int>("vertex")).ToArray());
                Need((int)report["draws"] == 2 && (int)report["points"] == 1033 && (int)report["rawFloatReadbacks"] == 6 && rows.Count == 1033, "Incomplete source vertex/spot/MRT inventory.");
                report["passed"] = true; Debug.Log("ZMD_OUTLINE_WALL_GEOMETRY_PASS sourceVertices=1028 spots=5 draws=2");

                void Draw(string label, float[] pos, float[] expectedRelative, float[] expectedOffset, float[] expectedClip, int[] vertexIds)
                {
                    int count = vertexIds.Length; Need(count <= SystemInfo.maxTextureSize, "Point transport exceeds target size.");
                    input?.Release(); input = null; input = new ComputeBuffer(count, 12); var vertices = new Vector3[count];
                    for (int i = 0; i < count; i++) vertices[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
                    input.SetData(vertices); material.SetBuffer("_ProbePositions", input); material.SetFloat("_ProbeCount", count);
                    ReleaseTargets(); targets = Enumerable.Range(0, 3).Select(_ => new RenderTexture(count, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { hideFlags = HideFlags.HideAndDontSave, antiAliasing = 1, useMipMap = false, autoGenerateMips = false }).ToArray();
                    foreach (var target in targets) Need(target.Create() && target.graphicsFormat == GraphicsFormat.R32G32B32A32_SFloat, "Require native RGBAFloat three-MRT transport.");
                    command.Clear(); command.SetRenderTarget(targets.Select(x => new RenderTargetIdentifier(x)).ToArray(), new RenderTargetIdentifier(BuiltinRenderTextureType.None));
                    command.SetViewport(new Rect(0, 0, count, 1)); command.ClearRenderTarget(false, true, Color.magenta);
                    command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Points, count, 1); Graphics.ExecuteCommandBuffer(command);
                    report["draws"] = (int)report["draws"] + 1; report["points"] = (int)report["points"] + count; CheckShader(shader);
                    var values = new float[3][];
                    for (int target = 0; target < 3; target++)
                    {
                        var request = AsyncGPUReadback.Request(targets[target], 0); request.WaitForCompletion();
                        Need(!request.hasError && request.GetData<byte>().Length == count * 16, "Native raw Float32 MRT readback failed.");
                        values[target] = request.GetData<float>().ToArray(); Need(values[target].All(float.IsFinite), "Nonfinite production cutpoint.");
                        report["rawFloatReadbacks"] = (int)report["rawFloatReadbacks"] + 1;
                        var bytes = new byte[values[target].Length * 4]; Buffer.BlockCopy(values[target], 0, bytes, 0, bytes.Length);
                        File.WriteAllBytes(DirectoryPath + "/wall-production-" + label + "-mrt" + target + ".raw", bytes);
                    }
                    for (int i = 0; i < count; i++)
                    {
                        float r = Error(values[0], i * 4, expectedRelative, i * 3, 3), o = Error(values[1], i * 4, expectedOffset, i * 3, 3), p = Error(values[2], i * 4, expectedClip, i * 4, 4);
                        var row = new JObject { ["batch"] = label, ["sourceVertex"] = vertexIds[i], ["relativeMaxError"] = r, ["radialOffsetMaxError"] = o, ["preJitterClipMaxError"] = p,
                            ["actualRelative"] = new JArray(values[0].Skip(i * 4).Take(4)), ["actualRadialOffset"] = new JArray(values[1].Skip(i * 4).Take(4)), ["actualPreJitterClip"] = new JArray(values[2].Skip(i * 4).Take(4)) };
                        rows.Add(row); report["relativeMaximumError"] = Mathf.Max((float)report["relativeMaximumError"], r);
                        report["radialOffsetMaximumError"] = Mathf.Max((float)report["radialOffsetMaximumError"], o); report["preJitterClipMaximumError"] = Mathf.Max((float)report["preJitterClipMaximumError"], p);
                        Need(values[0][i * 4 + 3] == 0 && values[1][i * 4 + 3] == 0 && r <= RelativeTolerance && o <= OffsetTolerance && p <= ClipTolerance, "CPU original-instruction/production cutpoint mismatch: " + label + " vertex=" + vertexIds[i] + " errors=" + r + "/" + o + "/" + p);
                    }
                }
                void Check(JToken proof)
                {
                    string path = S(proof, "path"); byte[] bytes = File.ReadAllBytes(path); Need(bytes.LongLength == proof.Value<long>("bytes"), "Fixture physical length differs: " + path);
                    if (!checkedFiles.TryGetValue(path, out string hash)) { hash = Hash(bytes); checkedFiles.Add(path, hash); }
                    Need(EqualHash(hash, S(proof, "sha256")), "Frozen fixture bytes/SHA changed: " + path);
                }
                float[] Floats(JToken proof, int count)
                {
                    Check(proof); byte[] bytes = File.ReadAllBytes(S(proof, "path")); Need(bytes.Length == count * 4, "Float fixture count differs.");
                    var values = new float[count]; Buffer.BlockCopy(bytes, 0, values, 0, bytes.Length); Need(values.All(float.IsFinite), "Nonfinite CPU fixture."); return values;
                }
            }
            catch (Exception error) { report["error"] = error.ToString(); throw; }
            finally
            {
                ShaderUtil.allowAsyncCompilation = oldAsync; GL.sRGBWrite = oldSrgb; RenderTexture.active = oldActive;
                command?.Release(); input?.Release(); ReleaseTargets(); if (material != null) Object.DestroyImmediate(material);
                Directory.CreateDirectory(DirectoryPath); File.WriteAllText(DirectoryPath + "/wall-production-kernel-gpu.json", report.ToString(Formatting.Indented) + "\n");
            }
            void ReleaseTargets() { if (targets != null) foreach (var target in targets) if (target != null) { target.Release(); Object.DestroyImmediate(target); } targets = null; }
        }
        static string S(JToken token, string field) { string value = token?[field]?.Value<string>(); Need(!string.IsNullOrWhiteSpace(value), "Missing proof/string: " + field); return value; }
        static float[] ReadVector(JToken token, int count) { var values = token?.Values<float>().ToArray(); Need(values?.Length == count && values.All(float.IsFinite), "Invalid JSON vector fixture."); return values; }
        static Matrix4x4 Rows(JArray values) { Need(values?.Count == 4, "Expected four matrix rows."); var m = new Matrix4x4(); for (int r = 0; r < 4; r++) { float[] v = ReadVector(values[r], 4); for (int c = 0; c < 4; c++) m[r, c] = v[c]; } return m; }
        static Matrix4x4 Columns(byte[] bytes, int offset) { var m = new Matrix4x4(); for (int c = 0; c < 4; c++) m.SetColumn(c, Vec(bytes, offset + c * 16)); return m; }
        static Vector4 Vec(byte[] b, int o) { return new Vector4(BitConverter.ToSingle(b, o), BitConverter.ToSingle(b, o + 4), BitConverter.ToSingle(b, o + 8), BitConverter.ToSingle(b, o + 12)); }
        static float MatrixError(Matrix4x4 a, Matrix4x4 b) { float error = 0; for (int i = 0; i < 16; i++) error = Mathf.Max(error, Mathf.Abs(a[i] - b[i])); return error; }
        static float Error(float[] a, int ai, float[] b, int bi, int count) { float error = 0; for (int i = 0; i < count; i++) error = Mathf.Max(error, Mathf.Abs(a[ai + i] - b[bi + i])); return error; }
        static JObject FileProof(string path) { byte[] bytes = File.ReadAllBytes(path); return new JObject { ["path"] = Path.GetFullPath(path), ["bytes"] = bytes.LongLength, ["sha256"] = Hash(bytes) }; }
        static string FNV(byte[] bytes) { ulong value = 0; foreach (byte b in bytes) value = unchecked(value * 0x100000001b3UL) ^ b; return value.ToString("x16"); }
        static bool EqualHash(string a, string b) { return a?.Length == 64 && b?.Length == 64 && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
        static string Hash(byte[] bytes) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant(); }
        static void CheckShader(Shader shader) { foreach (var message in ShaderUtil.GetShaderMessages(shader)) Need(message.severity.ToString() != "Error", message.message); }
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}

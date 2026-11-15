using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using HoShader.ZMDURP;
using Object = UnityEngine.Object;
using Resolve = HoShader.ZMDURP.EndfieldNativeRoleShadowResolve;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldNativeRoleShadowResolveChecks
    {
        const float Tolerance = 5e-6f;
        const string PackageShader = "Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeRoleShadowResolve.shader";
        const string OriginalPixel = "1F30E122A6D9C3257FDC2CC3BDC2B72EF60F7D1926138F89DBD6962C7FA24C52";
#pragma warning disable 0649
        [Serializable] class FileId { public string path, sha256; public int bytes; }
        [Serializable] sealed class Install { public FileId prepared, installed; }
        [Serializable] sealed class Constant : FileId { public int slot; }
        [Serializable] sealed class TextureInput : FileId { public int slot, width, height, rowPitch; public string format; }
        [Serializable] sealed class Case
        {
            public string label; public int width, height; public bool hasExpectedConstantG; public float expectedConstantG;
            public Constant[] constants; public TextureInput[] textures; public FileId originalRaw, originalReport, originalInput, originalNativeRaw, originalNativeReport, originalNativeInput;
        }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary; public float maximumAbsoluteRGError; public bool originalGameFrame, originalLiveSamplerStateKnown;
            public FileId originalPixel, studyManifest, studyExecution, studyRootAudit, sourceMapping, nativeRG8Fixture, nativeRG8Execution, transportCompute;
            public Install[] installedSources; public FileId[] frozenEvidence; public Case[] cases;
        }
        [Serializable] sealed class Acceptance { public bool passed; }
        [Serializable] sealed class PixelProof { public string sha256; }
        [Serializable] sealed class NativeTarget { public string format; public int width, height, bytesPerPixel, components, rowPitch, storageBytes; }
        [Serializable] sealed class Replay { public bool passed, originalPixelShaderUnchanged; public PixelProof pixelShader; public NativeTarget[] renderTargets; }
#pragma warning restore 0649
        [Serializable] sealed class Comparison
        {
            public string label, encoding, stencil, actualRaw, actualSha256, expectedRaw, expectedSha256;
            public int pixels, comparedComponents, failedComponents, nonfiniteComponents, encodedFailures, diagnosticCpuDerivedDifferentComponents;
            public float maximumAbsoluteRGError; public bool passed, derivedUnorm8FromOriginalFloat, originalHardwareNativeRG8;
        }
        [Serializable] sealed class Negative
        {
            public string name, phase, exception; public bool rejected, noCommands, disposed; public int recordCount, commandBytesBefore, commandBytesAfter, recordsBefore, recordsAfter;
        }
        [Serializable] sealed class Result
        {
            public string schema = "endfield-role-shadow-unity-checks-v3", startedUtc, completedUtc, unity, api, device, manifest, manifestSha256, error;
            public bool passed, sourceEvidenceVerified, shaderNoErrors, originalGameFrame;
            public string boundary = "Fourteen unchanged original DXBC raw-G math outputs compared to the production Unity raster include. Native RG8 checks compare exact bytes from the unchanged original DXBC rendered directly into R8G8_UNorm with identical controlled inputs. CPU-derived target encoding is diagnostic only. Five synthetic stencil controls validate authored Ref4/ReadMask7/Equal, not original stencil pixels. No live owner/atlas/caster integration or whole-frame acceptance.";
            public float maximumAllowedAbsoluteRGError = Tolerance;
            public int uploadedTextures, exactUploadReadbacks, persistedUploadReadbacks, packedR10UploadDispatches, unchangedFinalInputs, rawMathCases, nativeUnorm8Cases, stencilCases, validRecords, invalidApiCases;
            public bool negativeR10UploadExact, transportComputeNoErrors;
            public List<Comparison> comparisons = new List<Comparison>(); public List<Negative> negatives = new List<Negative>();
            public List<string> shaderMessages = new List<string>();
        }
        static Result result; static string output; static Material stencilWriter; static Shader shader; static ComputeShader transport;

        [MenuItem("HoShader/Endfield/Validate original raw role-shadow resolve")]
        public static void Run()
        {
            string temporaryAssets = null; bool oldAsync = ShaderUtil.allowAsyncCompilation;
            result = new Result { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion,
                api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName, originalGameFrame = false };
            try
            {
                var args = Environment.GetCommandLineArgs(); result.manifest = Path.GetFullPath(Argument(args, "-endfieldRoleResolveManifest"));
                output = Path.GetFullPath(Argument(args, "-endfieldRoleResolveOutput"));
                Require(!Directory.Exists(output) && !File.Exists(output), "Preserve prior output evidence."); Directory.CreateDirectory(output);
                byte[] manifestRaw = File.ReadAllBytes(result.manifest); result.manifestSha256 = Hash(manifestRaw); Save("fixture-manifest.json", manifestRaw);
                var manifest = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(manifestRaw)); VerifyManifest(manifest); result.sourceEvidenceVerified = true;
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Original role resolve is a D3D11 contract.");
                ShaderUtil.allowAsyncCompilation = false;
                shader = AssetDatabase.LoadAssetAtPath<Shader>(PackageShader); Require(shader != null && shader.name == "Hidden/HoShader/Endfield/NativeRoleShadowResolve", "Load the installed production shader.");
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldRoleShadowControls"); Directory.CreateDirectory(temporaryAssets);
                string helper = temporaryAssets + "/StencilWriter.shader"; File.WriteAllText(helper, StencilWriterSource);
                AssetDatabase.ImportAsset(helper, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var writerShader = AssetDatabase.LoadAssetAtPath<Shader>(helper); Require(writerShader != null, "Import controlled stencil writer.");
                string transportAsset = temporaryAssets + "/OriginalPackedUpload.compute"; File.WriteAllBytes(transportAsset, ReadHashed(manifest.transportCompute));
                AssetDatabase.ImportAsset(transportAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                transport = AssetDatabase.LoadAssetAtPath<ComputeShader>(transportAsset); Require(transport != null && SystemInfo.supportsComputeShaders, "Load verified typed R10 upload helper."); CheckCompute(transport);
                stencilWriter = new Material(writerShader) { hideFlags = HideFlags.HideAndDontSave };
                foreach (var item in manifest.cases) Observe(item, result.rawMathCases == 0);
                CheckShader(shader); CheckShader(writerShader); CheckCompute(transport); result.shaderNoErrors = result.transportComputeNoErrors = true;
                result.passed = result.sourceEvidenceVerified && result.shaderNoErrors && result.rawMathCases == 14 && result.nativeUnorm8Cases == 14
                    && result.stencilCases == 5 && result.validRecords == 33 && result.uploadedTextures == 56 && result.exactUploadReadbacks == 56
                    && result.persistedUploadReadbacks == 56 && result.packedR10UploadDispatches == 29 && result.negativeR10UploadExact && result.transportComputeNoErrors
                    && result.unchangedFinalInputs == 56 && result.invalidApiCases == 14 && result.comparisons.Count == 33 && result.comparisons.All(c => c.passed)
                    && result.negatives.Count == 14 && result.negatives.All(n => n.rejected && n.noCommands && n.commandBytesBefore == 0 && n.commandBytesAfter == 0 && n.recordsBefore == n.recordsAfter);
                foreach (var installed in manifest.installedSources) { ReadHashed(installed.prepared); ReadHashed(installed.installed); }
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                if (stencilWriter != null) Object.DestroyImmediate(stencilWriter); stencilWriter = null; shader = null; transport = null;
                if (temporaryAssets != null) AssetDatabase.DeleteAsset(temporaryAssets); ShaderUtil.allowAsyncCompilation = oldAsync;
                result.completedUtc = DateTime.UtcNow.ToString("O");
                if (output != null && Directory.Exists(output)) File.WriteAllText(Path.Combine(output, "native-role-shadow-checks.json"), JsonUtility.ToJson(result, true));
                Debug.Log(JsonUtility.ToJson(result, true)); if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }

        static void VerifyManifest(Manifest m)
        {
            Require(m != null && m.schema == "endfield-role-shadow-unity-controls-v3" && !m.originalGameFrame && !m.originalLiveSamplerStateKnown && m.maximumAbsoluteRGError == Tolerance,
                "Require the frozen controlled original-DXBC contract.");
            Require(m.cases?.Length == 14 && m.cases.Select(c => c.label).Distinct().Count() == 14, "Keep fourteen original oracle cases.");
            Require(m.originalPixel.sha256 == OriginalPixel, "Original pixel identity changed."); ReadHashed(m.originalPixel);
            ReadHashed(m.studyManifest); ReadHashed(m.sourceMapping); ReadHashed(m.nativeRG8Fixture); ReadHashed(m.transportCompute);
            Require(JsonUtility.FromJson<Acceptance>(Encoding.UTF8.GetString(ReadHashed(m.nativeRG8Execution))).passed, "Require actual original PS native RG8 oracles.");
            Require(JsonUtility.FromJson<Acceptance>(Encoding.UTF8.GetString(ReadHashed(m.studyExecution))).passed, "The native original-v-port study must already pass.");
            Require(JsonUtility.FromJson<Acceptance>(Encoding.UTF8.GetString(ReadHashed(m.studyRootAudit))).passed, "Require independent physical raw audit.");
            foreach (var installed in m.installedSources) Require(ReadHashed(installed.prepared).SequenceEqual(ReadHashed(installed.installed)), "Installed source differs from candidate.");
            foreach (var file in m.frozenEvidence) ReadHashed(file);
            foreach (var item in m.cases)
            {
                Require(item.width == 17 && item.height == 13 && item.constants.Select(c => c.slot).OrderBy(x => x).SequenceEqual(new[] { 0, 1, 3 })
                    && item.textures.Select(t => t.slot).OrderBy(x => x).SequenceEqual(new[] { 0, 2, 5, 6 }), "Exact fixture dimensions/slots changed.");
                var replay = JsonUtility.FromJson<Replay>(Encoding.UTF8.GetString(ReadHashed(item.originalReport)));
                Require(replay.passed && replay.originalPixelShaderUnchanged && replay.pixelShader.sha256 == OriginalPixel, "Oracle must be the unchanged original PS.");
                ReadHashed(item.originalInput); byte[] expected = ReadHashed(item.originalRaw); Require(expected.Length == item.width * item.height * 16, "Original RGBA32F payload extent changed.");
                ReadHashed(item.originalNativeInput); byte[] native = ReadHashed(item.originalNativeRaw); Require(native.Length == item.width * item.height * 2, "Original native RG8 payload extent changed.");
                var nativeReplay = JsonUtility.FromJson<Replay>(Encoding.UTF8.GetString(ReadHashed(item.originalNativeReport)));
                Require(nativeReplay.passed && nativeReplay.originalPixelShaderUnchanged && nativeReplay.pixelShader.sha256 == OriginalPixel && nativeReplay.renderTargets?.Length == 1,
                    "Native RG8 oracle must be a separate unchanged original PS hardware draw.");
                var nativeTarget = nativeReplay.renderTargets[0];
                Require(nativeTarget.format == "R8G8_UNorm" && nativeTarget.width == item.width && nativeTarget.height == item.height && nativeTarget.bytesPerPixel == 2
                    && nativeTarget.components == 2 && nativeTarget.rowPitch == item.width * 2 && nativeTarget.storageBytes == native.Length, "Native oracle target format or storage changed.");
                foreach (var cb in item.constants) ReadHashed(cb); foreach (var texture in item.textures) ReadHashed(texture);
            }
        }

        static void Observe(Case item, bool controls)
        {
            var textures = new Dictionary<int, Texture>(); Resolve producer = null; RenderTexture rawTarget = null, encodedTarget = null, stencil = null;
            try
            {
                foreach (var input in item.textures) textures.Add(input.slot, Upload(input, item.label));
                byte[][] constants = item.constants.OrderBy(c => c.slot).Select(c => ReadHashed(c)).ToArray();
                rawTarget = Target(item.width, item.height, GraphicsFormat.R32G32_SFloat);
                encodedTarget = Target(item.width, item.height, GraphicsFormat.R8G8_UNorm); stencil = DepthStencil(item.width, item.height);
                if (controls) RejectInvalidApis(item, constants, textures, rawTarget, encodedTarget, stencil);
                producer = NewProducer(constants, textures);
                using (var commands = new CommandBuffer { name = "Original opaque raw role math " + item.label })
                {
                    commands.SetRenderTarget(rawTarget); commands.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN));
                    producer.RecordUnclassifiedForControls(commands, rawTarget); Graphics.ExecuteCommandBuffer(commands);
                }
                byte[] original = ReadHashed(item.originalRaw), originalNative = ReadHashed(item.originalNativeRaw);
                Compare(item, original, originalNative, rawTarget, "RawFloat32", "unclassified-control"); result.rawMathCases++; result.validRecords++;
                using (var commands = new CommandBuffer { name = "Native RG8 role receivers " + item.label })
                {
                    InitializeStencil(commands, encodedTarget, stencil, 4, false);
                    producer.Record(commands, encodedTarget, stencil); Graphics.ExecuteCommandBuffer(commands);
                }
                Compare(item, original, originalNative, encodedTarget, "NativeUNorm8", "ref4"); result.nativeUnorm8Cases++; result.validRecords++;
                if (controls)
                {
                    foreach (string mode in new[] { "ref0", "ref4", "ref12-readmask7", "ref5-reject", "pattern" })
                    {
                        int value = mode == "ref4" ? 4 : mode == "ref12-readmask7" ? 12 : mode == "ref5-reject" ? 5 : 0;
                        using (var commands = new CommandBuffer { name = "Controlled original receiver stencil " + mode })
                        {
                            InitializeStencil(commands, rawTarget, stencil, value, mode == "pattern");
                            producer.Validate(rawTarget, stencil, Resolve.OutputEncoding.RawFloat32Control);
                            producer.Record(commands, rawTarget, stencil, Resolve.OutputEncoding.RawFloat32Control); Graphics.ExecuteCommandBuffer(commands);
                        }
                        Compare(item, original, originalNative, rawTarget, "RawFloat32", mode); result.stencilCases++; result.validRecords++;
                    }
                }
                Require(producer.ControlledRawRecords == 1 && producer.NativeReceiverRecords == (controls ? 6 : 1) && producer.RecordCount == (controls ? 7 : 2), "Producer recorded unexpected work.");
                foreach (var input in item.textures)
                {
                    byte[] final = Readback(textures[input.slot]); Require(final.SequenceEqual(ReadHashed(input)), "Producer modified caller input pixels.");
                    Save(item.label + "-input-t" + input.slot + "-final.raw", final); result.unchangedFinalInputs++;
                }
            }
            finally
            {
                producer?.Dispose(); Release(rawTarget); Release(encodedTarget); Release(stencil); foreach (var texture in textures.Values) Release(texture);
            }
        }

        static Resolve NewProducer(byte[][] constants, Dictionary<int, Texture> textures) => new Resolve(shader, constants, textures[0], textures[2], textures[5], textures[6]);
        static void InitializeStencil(CommandBuffer commands, RenderTexture color, RenderTexture depth, int value, bool pattern)
        {
            commands.SetRenderTarget(new RenderTargetIdentifier(color), new RenderTargetIdentifier(depth)); commands.SetViewport(new Rect(0, 0, color.width, color.height));
            commands.ClearRenderTarget(true, false, Color.clear, 1, (uint)value);
            if (pattern) commands.DrawProcedural(Matrix4x4.identity, stencilWriter, 0, MeshTopology.Triangles, 3, 1);
        }
        static void Compare(Case item, byte[] originalRaw, byte[] originalNativeRaw, RenderTexture actual, string encoding, string stencil)
        {
            byte[] raw = Readback(actual); string name = item.label + "-" + encoding + "-" + stencil + ".raw";
            var row = new Comparison { label = item.label, encoding = encoding, stencil = stencil, pixels = item.width * item.height,
                actualRaw = Save(name, raw), actualSha256 = Hash(raw),
                expectedRaw = encoding == "NativeUNorm8" ? item.originalNativeRaw.path : item.originalRaw.path,
                expectedSha256 = encoding == "NativeUNorm8" ? item.originalNativeRaw.sha256 : item.originalRaw.sha256,
                derivedUnorm8FromOriginalFloat = false, originalHardwareNativeRG8 = encoding == "NativeUNorm8" };
            result.comparisons.Add(row);
            for (int y = 0; y < item.height; y++) for (int x = 0; x < item.width; x++)
            {
                int pixel = y * item.width + x; float expectedR = BitConverter.ToSingle(originalRaw, pixel * 16), expectedG = BitConverter.ToSingle(originalRaw, pixel * 16 + 4);
                Require(expectedR == 1 && float.IsFinite(expectedG), "Original oracle R/G invalid.");
                bool receives = stencil == "unclassified-control" || stencil == "ref4" || stencil == "ref12-readmask7" || stencil == "pattern" && (x + 3 * y) % 5 == 0;
                if (!receives) expectedG = 1;
                if (encoding == "NativeUNorm8")
                {
                    Require(originalNativeRaw[pixel * 2] == 255 && receives, "Native oracle R1 or receiver contract changed.");
                    if (raw[pixel * 2] != originalNativeRaw[pixel * 2]) row.encodedFailures++;
                    if (raw[pixel * 2 + 1] != originalNativeRaw[pixel * 2 + 1]) row.encodedFailures++;
                    if (originalNativeRaw[pixel * 2 + 1] != EncodeUNorm8(expectedG)) row.diagnosticCpuDerivedDifferentComponents++;
                    row.comparedComponents += 2;
                }
                else
                {
                    float r = BitConverter.ToSingle(raw, pixel * 8), g = BitConverter.ToSingle(raw, pixel * 8 + 4);
                    if (!float.IsFinite(r)) row.nonfiniteComponents++; if (!float.IsFinite(g)) row.nonfiniteComponents++;
                    float error = Mathf.Max(Mathf.Abs(r - expectedR), Mathf.Abs(g - expectedG)); row.maximumAbsoluteRGError = Mathf.Max(row.maximumAbsoluteRGError, error);
                    if (r != 1 || !float.IsFinite(r) || Mathf.Abs(r - expectedR) > Tolerance) row.failedComponents++;
                    if (!float.IsFinite(g) || Mathf.Abs(g - expectedG) > Tolerance) row.failedComponents++;
                    if (item.hasExpectedConstantG && receives && g != item.expectedConstantG) row.failedComponents++;
                    row.comparedComponents += 2;
                }
            }
            row.passed = row.failedComponents == 0 && row.nonfiniteComponents == 0 && row.encodedFailures == 0;
            Require(row.passed, "Production Unity raster differs from the frozen original oracle: " + name);
        }
        static byte EncodeUNorm8(float value) => (byte)Math.Round(Math.Max(0, Math.Min(1, (double)value)) * 255, MidpointRounding.ToEven);

        static void RejectInvalidApis(Case item, byte[][] constants, Dictionary<int, Texture> textures, RenderTexture raw, RenderTexture encoded, RenderTexture stencil)
        {
            Action<string, Action> rejectConstructor = (name, action) =>
            {
                var row = new Negative { name = name, phase = "constructor" };
                using (var commands = new CommandBuffer { name = "Constructor has no command sink " + name })
                {
                    row.commandBytesBefore = commands.sizeInBytes;
                    try { action(); } catch (Exception error) when (error is ArgumentException || error is InvalidOperationException) { row.rejected = true; row.exception = error.GetType().Name; }
                    row.commandBytesAfter = commands.sizeInBytes;
                    row.noCommands = row.commandBytesBefore == 0 && row.commandBytesAfter == 0;
                }
                result.negatives.Add(row); result.invalidApiCases++; Require(row.rejected && row.noCommands, "Invalid constructor accepted or touched commands: " + name);
            };
            FilterMode depthFilter = textures[0].filterMode, atlasFilter = textures[2].filterMode;
            try { textures[0].filterMode = FilterMode.Trilinear; rejectConstructor("wrong-depth-sampler", () => { using (var p = NewProducer(constants, textures)) { } }); }
            finally { textures[0].filterMode = depthFilter; }
            try { textures[2].filterMode = FilterMode.Point; rejectConstructor("wrong-atlas-sampler", () => { using (var p = NewProducer(constants, textures)) { } }); }
            finally { textures[2].filterMode = atlasFilter; }
            rejectConstructor("missing-original-normal", () => { using (var p = new Resolve(shader, constants, textures[0], textures[2], textures[5], null)) { } });
            rejectConstructor("wrong-packed-owner-format", () => { using (var p = new Resolve(shader, constants, textures[0], textures[2], textures[0], textures[6])) { } });
            var badConstants = constants.Select(c => (byte[])c.Clone()).ToArray(); Buffer.BlockCopy(BitConverter.GetBytes(.5f), 0, badConstants[2], 35 * 16 + 8, 4);
            rejectConstructor("non-menu-scene-branch", () => { using (var p = NewProducer(badConstants, textures)) { } });
            badConstants = constants.Select(c => (byte[])c.Clone()).ToArray(); badConstants[0] = new byte[16];
            rejectConstructor("truncated-original-cb", () => { using (var p = NewProducer(badConstants, textures)) { } });
            using (var producer = NewProducer(constants, textures))
            {
                Action<string, Action<CommandBuffer>> rejectRecord = (name, action) =>
                {
                    var row = new Negative { name = name, phase = "record" };
                    using (var commands = new CommandBuffer { name = "Reject role resolve " + name })
                    {
                        row.commandBytesBefore = commands.sizeInBytes; row.recordsBefore = producer.RecordCount;
                        try { action(commands); } catch (Exception error) when (error is ArgumentException || error is InvalidOperationException) { row.rejected = true; row.exception = error.GetType().Name; }
                        row.commandBytesAfter = commands.sizeInBytes; row.recordsAfter = producer.RecordCount;
                        row.noCommands = row.commandBytesBefore == 0 && row.commandBytesAfter == 0 && row.recordsAfter == row.recordsBefore; row.recordCount = producer.RecordCount;
                    }
                    result.negatives.Add(row); result.invalidApiCases++; Require(row.rejected && row.noCommands, "Invalid Record emitted work: " + name);
                };
                try { textures[0].filterMode = FilterMode.Trilinear; rejectRecord("sampler-changed-after-construction", c => producer.RecordUnclassifiedForControls(c, raw)); }
                finally { textures[0].filterMode = depthFilter; }
                rejectRecord("missing-receiver-stencil", c => producer.Record(c, encoded, null));
                rejectRecord("wrong-output-encoding", c => producer.Record(c, raw, stencil));
                rejectRecord("unknown-output-encoding", c => producer.Record(c, encoded, stencil, (Resolve.OutputEncoding)99));
                var tooLarge = Target(item.width + 1, item.height, GraphicsFormat.R32G32_SFloat);
                try { rejectRecord("output-larger-than-allocation", c => producer.RecordUnclassifiedForControls(c, tooLarge)); }
                finally { Release(tooLarge); }
                var expired = Target(item.width, item.height, GraphicsFormat.R32G32_SFloat); Release(expired);
                rejectRecord("destroyed-output", c => producer.RecordUnclassifiedForControls(c, expired));
                producer.Dispose(); rejectRecord("disposed-producer", c => producer.RecordUnclassifiedForControls(c, raw));
                result.negatives.Last().disposed = producer.IsDisposed;
            }
            byte[] temporaryNormalRaw = new byte[textures[6].width * textures[6].height * 4];
            var temporaryNormal = PackedR10(textures[6].width, textures[6].height, temporaryNormalRaw, out byte[] temporaryNormalReadback);
            Require(temporaryNormalReadback.SequenceEqual(temporaryNormalRaw), "Negative temporary normal must use exact verified R10 transport.");
            Save("negative-temporary-normal-upload.raw", temporaryNormalReadback); result.negativeR10UploadExact = true;
            var badInputs = new Dictionary<int, Texture>(textures) { [6] = temporaryNormal };
            using (var producer = NewProducer(constants, badInputs))
            using (var commands = new CommandBuffer { name = "Reject destroyed original oct normal" })
            {
                Object.DestroyImmediate(temporaryNormal); var row = new Negative { name = "original-normal-destroyed-after-construction", phase = "record" };
                row.commandBytesBefore = commands.sizeInBytes; row.recordsBefore = producer.RecordCount;
                try { producer.RecordUnclassifiedForControls(commands, raw); }
                catch (Exception error) when (error is ArgumentException || error is InvalidOperationException) { row.rejected = true; row.exception = error.GetType().Name; }
                row.commandBytesAfter = commands.sizeInBytes; row.recordsAfter = producer.RecordCount;
                row.noCommands = row.commandBytesBefore == 0 && row.commandBytesAfter == 0 && row.recordsBefore == 0 && row.recordsAfter == 0; row.recordCount = producer.RecordCount;
                producer.Dispose(); row.disposed = producer.IsDisposed;
                result.negatives.Add(row); result.invalidApiCases++; Require(row.rejected && row.noCommands && row.disposed, "Destroyed original normal recorded work or blocked disposal.");
            }
        }

        static Texture Upload(TextureInput input, string label)
        {
            byte[] raw = ReadHashed(input); GraphicsFormat format = Format(input.format);
            Require(input.rowPitch == input.width * (int)GraphicsFormatUtility.GetBlockSize(format) && raw.Length == input.rowPitch * input.height, "Exact tight input extent required.");
            Texture texture = null; byte[] uploaded;
            try
            {
                if (format == GraphicsFormat.A2B10G10R10_UNormPack32) texture = PackedR10(input.width, input.height, raw, out uploaded);
                else
                {
                    var plain = new Texture2D(input.width, input.height, format, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave }; texture = plain;
                    plain.LoadRawTextureData(raw); plain.Apply(false, false); uploaded = Readback(plain);
                }
                texture.filterMode = input.slot == 2 ? FilterMode.Trilinear : FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp; texture.anisoLevel = 0; texture.mipMapBias = 0;
                Require(texture.graphicsFormat == format && texture.mipmapCount == 1 && uploaded.SequenceEqual(raw), "Texture upload changed native bits or row order.");
                Save(label + "-input-t" + input.slot + "-upload.raw", uploaded); result.persistedUploadReadbacks++;
                result.uploadedTextures++; result.exactUploadReadbacks++; return texture;
            }
            catch { Release(texture); throw; }
        }
        static RenderTexture PackedR10(int width, int height, byte[] raw, out byte[] uploaded)
        {
            const GraphicsFormat format = GraphicsFormat.A2B10G10R10_UNormPack32;
            Require(raw.Length == width * height * 4 && SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore), "Exact original R10 typed UAV words required.");
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1,
                volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = true, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var target = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                Require(target.Create() && target.IsCreated() && target.graphicsFormat == format && !target.sRGB && target.enableRandomWrite && target.antiAliasing == 1 && target.mipmapCount == 1,
                    "Exact original R10 RT storage unavailable; do not substitute RGBA32F.");
                target.filterMode = FilterMode.Point; target.wrapMode = TextureWrapMode.Clamp; target.anisoLevel = 0; target.mipMapBias = 0;
                var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
                using (var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Structured))
                using (var commands = new CommandBuffer { name = "Verified original R10 word upload" })
                {
                    buffer.SetData(words); int kernel = transport.FindKernel("UploadR10");
                    commands.SetComputeIntParams(transport, "_Size", width, height); commands.SetComputeBufferParam(transport, kernel, "_Words", buffer);
                    commands.SetComputeTextureParam(transport, kernel, "_R10Target", target); commands.DispatchCompute(transport, kernel, (width + 7) / 8, (height + 7) / 8, 1);
                    Graphics.ExecuteCommandBuffer(commands); result.packedR10UploadDispatches++;
                    // The exact readback completes before either upload buffer is released.
                    uploaded = Readback(target); Require(uploaded.SequenceEqual(raw), "Typed R10 transport changed a source packed word.");
                }
                return target;
            }
            catch { Release(target); throw; }
        }
        static GraphicsFormat Format(string format) => format == "R32_Float" ? GraphicsFormat.R32_SFloat : format == "R16_UNorm" ? GraphicsFormat.R16_UNorm
            : format == "R10G10B10A2_UNorm" ? GraphicsFormat.A2B10G10R10_UNormPack32 : throw new InvalidDataException("Unsupported native input format.");
        static RenderTexture Target(int width, int height, GraphicsFormat format)
        {
            var target = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1,
                dimension = TextureDimension.Tex2D, volumeDepth = 1, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false }) { hideFlags = HideFlags.HideAndDontSave };
            try { Require(target.Create() && target.graphicsFormat == format && !target.sRGB, "Exact RG output creation failed."); return target; }
            catch { Release(target); throw; }
        }
        static RenderTexture DepthStencil(int width, int height)
        {
            var target = new RenderTexture(new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = GraphicsFormat.D32_SFloat_S8_UInt,
                msaaSamples = 1, dimension = TextureDimension.Tex2D, volumeDepth = 1, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false }) { hideFlags = HideFlags.HideAndDontSave };
            try { Require(target.Create() && target.depthStencilFormat == GraphicsFormat.D32_SFloat_S8_UInt, "Exact original D32S8 target creation failed."); return target; }
            catch { Release(target); throw; }
        }
        static byte[] Readback(Texture texture)
        {
            var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion();
            Require(request.done && !request.hasError && request.width == texture.width && request.height == texture.height && request.layerCount == 1 && request.depth == 1,
                "Raw texture readback failed or changed dimensions.");
            byte[] raw = request.GetData<byte>(0).ToArray(); int bytes = texture.width * texture.height * (int)GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat);
            Require(raw.Length == bytes && request.layerDataSize == bytes, "Readback changed storage extent or padding."); return raw;
        }
        static void CheckCompute(ComputeShader source)
        {
            var messages = ShaderUtil.GetComputeShaderMessages(source); foreach (var message in messages) result.shaderMessages.Add("R10Upload:" + message.severity + ":" + message.message);
            Require(!messages.Any(m => m.severity.ToString() == "Error"), "R10 transport compiler error.");
        }
        static void CheckShader(Shader source)
        {
            var messages = ShaderUtil.GetShaderMessages(source); foreach (var message in messages) result.shaderMessages.Add(message.severity + ":" + message.message);
            Require(!messages.Any(m => m.severity.ToString() == "Error"), "Shader compiler error.");
        }
        static string Argument(string[] args, string name) { int at = Array.IndexOf(args, name); Require(at >= 0 && at + 1 < args.Length, "Missing " + name); return args[at + 1]; }
        static byte[] ReadHashed(FileId id)
        {
            Require(id != null && Path.IsPathRooted(id.path ?? "") && id.sha256?.Length == 64, "Missing absolute pinned file identity.");
            byte[] raw = File.ReadAllBytes(id.path); Require(raw.Length == id.bytes && Hash(raw) == id.sha256, "Pinned evidence drift: " + id.path); return raw;
        }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static string Save(string name, byte[] raw)
        {
            Require(name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, "Unsafe output filename.");
            string path = Path.Combine(output, name); Require(!File.Exists(path), "Preserve prior output: " + path); File.WriteAllBytes(path, raw); return path;
        }
        static void Release(Texture texture) { if (texture == null) return; if (texture is RenderTexture rt) rt.Release(); Object.DestroyImmediate(texture); }
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }

        const string StencilWriterSource = @"Shader ""Hidden/HoShader/Endfield/ControlledRoleStencil""
{
 SubShader { Pass {
  Cull Off ZWrite Off ZTest Always ColorMask 0
  Stencil { Ref 4 ReadMask 255 WriteMask 7 Comp Always Pass Replace Fail Keep ZFail Keep }
  HLSLPROGRAM
  #pragma target 4.5
  #pragma only_renderers d3d11
  #pragma vertex VS
  #pragma fragment PS
  float4 VS(uint id:SV_VertexID):SV_Position {float2 uv=float2((id<<1u)&2u,id&2u);return float4(uv*float2(2,-2)+float2(-1,1),0,1);}
  float2 PS(float4 position:SV_Position):SV_Target0 {uint2 p=uint2(position.xy);clip((p.x+3u*p.y)%5u==0u?1.0:-1.0);return 0;}
  ENDHLSL
 } }
 Fallback Off
}";
    }
}

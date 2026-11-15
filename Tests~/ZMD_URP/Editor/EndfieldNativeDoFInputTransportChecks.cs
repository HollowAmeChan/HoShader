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
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Research only: native depth/R10 transport, paired sampling and unchanged native107/108.</summary>
    public static class EndfieldNativeDoFInputTransportChecks
    {
#pragma warning disable 0649
        [Serializable] class FileId { public string path, sha256; public int bytes; }
        [Serializable] sealed class Constant : FileId { public int slot; public string name; }
        [Serializable] sealed class TextureFile : FileId { public int width, height, rowPitch, slot; public string format, name, samplerState; }
        [Serializable] sealed class Output { public int slot, width, height; public string format, name; public FileId expectedRaw; }
        [Serializable] sealed class Dispatch { public int x, y, z; }
        [Serializable] sealed class Fixture { public string name, kernel, coverage; public int @event; public Constant[] constants; public TextureFile[] textures; public Output[] outputs; public Dispatch dispatch; }
        [Serializable] sealed class Module { public int index; public string asset; public FileId source, meta; }
        [Serializable] sealed class Profile { public string name, samplerPolicy; public int width, height, samplingWidth, samplingHeight; public FileId depthR32, motionR10, expectedDepthRgba; public Fixture stage107, stage108; }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary; public FileId preparedChecker, productionChecker, transportCompute, depthUploadShader, priorGraphManifest, priorGraphActualReport, priorGraphActualAudit;
            public FileId depthMarkersR32, expectedDepthMarkersRgba, motionMarkersR10; public Module[] modules; public Profile[] profiles;
        }
        [Serializable] sealed class PriorResult { public bool passed; }
#pragma warning restore 0649
        [Serializable] sealed class Comparison
        {
            public string name = "", referenceRaw = "", actualRaw = "", xorRaw = "", referenceSha256 = "", actualSha256 = "";
            public int bytes, mismatchedBytes; public bool passed;
        }
        [Serializable] sealed class Binding
        {
            public string route = "", name = "", format = "", depthStencilFormat = "", filter = "", aspect = "";
            public int @event, slot, instanceId, width, height;
        }
        [Serializable] sealed class Observation
        {
            public string name = "", samplerPolicy = "", error = ""; public bool passed;
            public int width, height, samplingWidth, samplingHeight;
            public int nativeDepthInstance, normalizedDepthInstance, nativeMotionInstance, normalizedMotionInstance;
            public int native107Instance, normalized107Instance;
            public List<Comparison> comparisons = new List<Comparison>(); public List<Binding> bindings = new List<Binding>();
        }
        [Serializable] sealed class Report
        {
            public string schema = "endfield-native-dof-inputtransport-checks-v3", startedUtc = "", completedUtc = "", unity = "", api = "", device = "", colorSpace = "", manifest = "", manifestSha256 = "", output = "", error = "";
            public string boundary = "Controlled true D32S8 depth-aspect and original-layout R10G10B10A2 textures, GPU normalization to RGBA32F, independent Point/Linear sampling and same frozen native107/108 paired dispatches. Native107 additionally retains its original-DXBC expected raw. Motion inputs are new integer-code controls, so108 pair parity does not claim a new original-DXBC oracle. Original live samplers, real producer motion, temporal history, camera adaptation and scene parity remain separate.";
            public bool passed, calibrationPassed, fiveComputesUnchanged, priorGraphAccepted;
            public int depthPopulationDraws, inputUploadDispatches, normalizationDispatches, samplingDispatches, samplingTexels, formalDispatches, completedProfiles;
            public List<Comparison> calibrations = new List<Comparison>(); public List<Observation> profiles = new List<Observation>(); public List<string> compilerMessages = new List<string>();
        }
        const GraphicsFormat Full = GraphicsFormat.R32G32B32A32_SFloat, Scalar = GraphicsFormat.R16_SFloat, R11 = GraphicsFormat.B10G11R11_UFloatPack32,
            R10 = GraphicsFormat.A2B10G10R10_UNormPack32, Depth = GraphicsFormat.D32_SFloat_S8_UInt;
        static Report report; static string destination; static ComputeShader transport; static Material depthMaterial;

        public static void Run()
        {
            report = new Report { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString() };
            string temporaryAssets = null; bool oldAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                string[] args = Environment.GetCommandLineArgs(); report.manifest = Path.GetFullPath(Argument(args, "-endfieldNativeDoFInputManifest"));
                destination = Path.GetFullPath(Argument(args, "-endfieldNativeDoFInputOutput")); Need(!Directory.Exists(destination) && !File.Exists(destination), "Preserve earlier results."); Directory.CreateDirectory(destination); report.output = destination;
                Need(BitConverter.IsLittleEndian && SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback && QualitySettings.activeColorSpace == ColorSpace.Linear, "Require actual little-endian Linear D3D11 compute/readback.");
                byte[] raw = File.ReadAllBytes(report.manifest); report.manifestSha256 = Hash(raw); Save("manifest.json", raw); var m = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(raw)); Verify(m);
                ShaderUtil.allowAsyncCompilation = false;
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeDoFInputTransport"); Directory.CreateDirectory(temporaryAssets);
                string computeAsset = temporaryAssets + "/Transport.compute", shaderAsset = temporaryAssets + "/DepthUpload.shader";
                File.WriteAllBytes(computeAsset, Read(m.transportCompute)); File.WriteAllBytes(shaderAsset, Read(m.depthUploadShader));
                AssetDatabase.ImportAsset(computeAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(shaderAsset, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                transport = AssetDatabase.LoadAssetAtPath<ComputeShader>(computeAsset); var depthShader = AssetDatabase.LoadAssetAtPath<Shader>(shaderAsset);
                Need(transport != null && depthShader != null && depthShader.isSupported, "Helper shaders unavailable."); CheckCompute(transport); CheckShader(depthShader); depthMaterial = new Material(depthShader) { hideFlags = HideFlags.HideAndDontSave };
                var firstModule = m.modules.Single(x => x.index == 0); var native = AssetDatabase.LoadAssetAtPath<ComputeShader>(firstModule.asset); Need(native != null, "Frozen package107/108 compute missing.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(native));
                Need(package != null && package.name == "com.hoshader.zmd-urp" && string.Equals(Path.GetFullPath(Path.Combine(package.resolvedPath, "Runtime/Shaders", Path.GetFileName(firstModule.source.path))), Path.GetFullPath(firstModule.source.path), StringComparison.OrdinalIgnoreCase), "Must execute pinned actual package compute."); CheckCompute(native);
                Calibrate(m); CheckShader(depthShader); CheckCompute(transport);
                report.calibrationPassed = report.calibrations.Count == 4 && report.calibrations.All(x => x.passed); Need(report.calibrationPassed, "Do not run formal pairs before native-format marker calibration.");
                foreach (var profile in m.profiles) Observe(profile, native);
                CheckCompute(transport); CheckCompute(native); CheckShader(depthShader);
                report.fiveComputesUnchanged = m.modules.All(x => Read(x.source).Length == x.source.bytes && Read(x.meta).Length == x.meta.bytes);
                report.passed = report.calibrationPassed && report.priorGraphAccepted && report.fiveComputesUnchanged && report.completedProfiles == 6 && report.profiles.Count == 6 && report.profiles.All(x => x.passed)
                    && report.formalDispatches == 24 && report.samplingDispatches == 12 && report.samplingTexels == 786432 && report.depthPopulationDraws == 7 && report.normalizationDispatches == 20 && report.inputUploadDispatches == 19 && report.compilerMessages.Count == 0;
            }
            catch (Exception error) { report.error = error.ToString(); report.passed = false; Debug.LogException(error); }
            finally
            {
                if (depthMaterial != null) Object.DestroyImmediate(depthMaterial); depthMaterial = null; transport = null;
                if (temporaryAssets != null) AssetDatabase.DeleteAsset(temporaryAssets); ShaderUtil.allowAsyncCompilation = oldAsync; report.completedUtc = DateTime.UtcNow.ToString("O");
                string json = JsonUtility.ToJson(report, true); if (!string.IsNullOrEmpty(report.output)) File.WriteAllText(Path.Combine(report.output, "native-dof-inputtransport-checks.json"), json); Debug.Log(json); if (Application.isBatchMode) EditorApplication.Exit(report.passed ? 0 : 1);
            }
        }

        static void Verify(Manifest m)
        {
            Need(m != null && m.schema == "endfield-native-dof-inputtransport-controls-v3" && m.profiles?.Length == 6 && m.modules?.Length == 5, "Unknown exact input-transport controls.");
            Need(Read(m.preparedChecker).SequenceEqual(Read(m.productionChecker)), "Actual checker differs from prepared bytes."); Read(m.transportCompute); Read(m.depthUploadShader); Read(m.priorGraphManifest); Read(m.priorGraphActualReport); Read(m.priorGraphActualAudit);
            Need(m.priorGraphActualReport.sha256 == "86E4BB490749DE38EA5598930E5F6C53AC4242CFBD66B953DA88BB8BCC94B1A2" && m.priorGraphActualAudit.sha256 == "216832D090537D228FD213191FEF6781BF142C2A51E2806D8EB59238A0B5CA14", "Retain actual production Graph acceptance.");
            report.priorGraphAccepted = JsonUtility.FromJson<PriorResult>(Encoding.UTF8.GetString(Read(m.priorGraphActualReport))).passed && JsonUtility.FromJson<PriorResult>(Encoding.UTF8.GetString(Read(m.priorGraphActualAudit))).passed;
            foreach (var module in m.modules) { Read(module.source); Read(module.meta); }
            foreach (var p in m.profiles)
            {
                Need(p.width > 0 && p.height > 0 && p.width % 64 == 0 && p.height % 64 == 0 && p.stage107.@event == 107 && p.stage108.@event == 108 && p.stage107.coverage == p.name && p.stage108.coverage == p.name && p.samplerPolicy == (p.name.EndsWith("-s0PointClamp", StringComparison.Ordinal) ? "PointClamp" : "LinearClamp"), "Explicit fixed controlled profile changed.");
                Need(p.samplingWidth == checked(2 * p.width) && p.samplingHeight == checked(2 * p.height), "Independent sampling must cover the declared 2W by 2H extent.");
                Need(p.stage107.textures?.Length == 2 && p.stage107.outputs?.Length == 1 && p.stage108.textures?.Length == 5 && p.stage108.outputs?.Length == 2, "Original107/108 resource counts changed.");
                foreach (var t in p.stage107.textures) VerifyTexture(t, p.width, p.height, "R32G32B32A32_Float", 16);
                VerifyOutput(p.stage107.outputs.Single(), p.width, p.height, "R16_Float", 2);
                foreach (var t in p.stage108.textures)
                {
                    bool half = t.slot == 2 || t.slot == 4;
                    string format = t.slot == 1 ? "R32G32B32A32_Float" : t.slot == 3 || t.slot == 4 ? "R16_Float" : "R11G11B10_Float";
                    VerifyTexture(t, half ? p.width / 2 : p.width, half ? p.height / 2 : p.height, format, t.slot == 1 ? 16 : t.slot == 3 || t.slot == 4 ? 2 : 4);
                }
                foreach (var o in p.stage108.outputs) VerifyOutput(o, p.width / 2, p.height / 2, o.slot == 0 ? "R16_Float" : "R11G11B10_Float", o.slot == 0 ? 2 : 4);
                Need(p.stage107.dispatch.x == p.width / 8 && p.stage107.dispatch.y == p.height / 8 && p.stage107.dispatch.z == 1 && p.stage108.dispatch.x == p.width / 16 && p.stage108.dispatch.y == p.height / 16 && p.stage108.dispatch.z == 1, "Original107/108 dispatch and resource extents disagree.");
                byte[] depth = Read(p.depthR32), expectedDepth = Read(p.expectedDepthRgba), originalDepth = Read(p.stage107.textures.Single(t => t.slot == 0));
                Need(depth.Length == checked(p.width * p.height * 4) && Read(p.motionR10).Length == depth.Length && expectedDepth.Length == checked(p.width * p.height * 16), "Invalid native-format raw fixture extent.");
                Need(Read(p.stage107.textures.Single(t => t.slot == 1)).SequenceEqual(originalDepth), "Keep the original explicit water-depth alias.");
                byte[] zero = BitConverter.GetBytes(0.0f), one = BitConverter.GetBytes(1.0f);
                for (int i = 0; i < p.width * p.height; i++) for (int c = 0; c < 4; c++)
                    Need(depth[i * 4 + c] == originalDepth[i * 16 + c] && expectedDepth[i * 16 + c] == depth[i * 4 + c] && expectedDepth[i * 16 + 4 + c] == zero[c] && expectedDepth[i * 16 + 8 + c] == zero[c] && expectedDepth[i * 16 + 12 + c] == one[c], "Depth first-channel bits or normalization expectation changed.");
                foreach (var stage in new[] { p.stage107, p.stage108 }) { foreach (var c in stage.constants) Read(c); foreach (var t in stage.textures) Read(t); foreach (var o in stage.outputs) Read(o.expectedRaw); }
                Need(p.stage107.constants.Single(c => c.slot == 0).bytes == 48 && p.stage107.constants.Single(c => c.slot == 1).bytes == 48 && p.stage108.constants.Single(c => c.slot == 0).bytes == 16 && p.stage108.constants.Single(c => c.slot == 1).bytes == 80, "Do not infer native constant prefixes.");
            }
        }

        static void VerifyTexture(TextureFile t, int width, int height, string format, int stride)
        {
            Need(t.width == width && t.height == height && t.format == format && t.rowPitch == checked(width * stride) && t.bytes == checked(width * height * stride) && Read(t).Length == t.bytes, "Original107/108 tight source extent changed.");
        }
        static void VerifyOutput(Output o, int width, int height, string format, int stride)
        {
            Need(o.width == width && o.height == height && o.format == format && o.expectedRaw.bytes == checked(width * height * stride) && Read(o.expectedRaw).Length == o.expectedRaw.bytes, "Original107/108 output extent changed.");
        }

        static void Calibrate(Manifest m)
        {
            var owned = new List<Texture>(); var buffers = new List<ComputeBuffer>();
            try
            {
                var source = Plain(13, 9, GraphicsFormat.R32_SFloat, Read(m.depthMarkersR32), FilterMode.Point); owned.Add(source);
                report.calibrations.Add(Compare("marker-depth-source-r32", Read(m.depthMarkersR32), Readback(source)));
                var nativeDepth = DepthTarget(13, 9, FilterMode.Point); owned.Add(nativeDepth); PopulateDepth(source, nativeDepth);
                var normalizedDepth = Target(13, 9, Full, FilterMode.Point); owned.Add(normalizedDepth); Normalize(nativeDepth, normalizedDepth, true);
                report.calibrations.Add(Compare("marker-depth-d32s8-to-rgba32", Read(m.expectedDepthMarkersRgba), Readback(normalizedDepth)));
                byte[] markerRaw = Read(m.motionMarkersR10); var motion = Packed(8, 1, R10, markerRaw, FilterMode.Point, buffers); owned.Add(motion);
                report.calibrations.Add(Compare("marker-motion-dxgi-r10-word-layout", markerRaw, Readback(motion)));
                var normalizedMotion = Target(8, 1, Full, FilterMode.Point); owned.Add(normalizedMotion); Normalize(motion, normalizedMotion, false);
                byte[] actual = Readback(normalizedMotion); var endpoints = new byte[5 * 16];
                for (int pixel = 0; pixel < 5; pixel++) for (int channel = 0; channel < 4; channel++) Buffer.BlockCopy(BitConverter.GetBytes(pixel == channel + 1 ? 1.0f : 0.0f), 0, endpoints, (pixel * 4 + channel) * 4, 4);
                report.calibrations.Add(Compare("marker-motion-rgba-channel-endpoints", endpoints, actual.Take(endpoints.Length).ToArray())); Save("marker-motion-normalized-all.raw", actual);
            }
            finally { foreach (var b in buffers) b.Dispose(); foreach (var t in owned) Release(t); }
        }

        static void Observe(Profile p, ComputeShader sourceProgram)
        {
            var row = new Observation { name = p.name, samplerPolicy = p.samplerPolicy, width = p.width, height = p.height, samplingWidth = p.samplingWidth, samplingHeight = p.samplingHeight }; report.profiles.Add(row);
            var owned = new List<Texture>(); var buffers = new List<ComputeBuffer>(); ComputeShader program = null;
            try
            {
                FilterMode filter = p.samplerPolicy == "PointClamp" ? FilterMode.Point : FilterMode.Trilinear;
                byte[] depthRaw = Read(p.depthR32), motionRaw = Read(p.motionR10);
                var depthSource = Plain(p.width, p.height, GraphicsFormat.R32_SFloat, depthRaw, filter); owned.Add(depthSource);
                row.comparisons.Add(Compare(p.name + "-depth-source-upload", depthRaw, Readback(depthSource)));
                var depthNative = DepthTarget(p.width, p.height, filter); owned.Add(depthNative); PopulateDepth(depthSource, depthNative);
                var depthNormalized = Target(p.width, p.height, Full, filter); owned.Add(depthNormalized); Normalize(depthNative, depthNormalized, true);
                row.comparisons.Add(Compare(p.name + "-depth-exact-normalization", Read(p.expectedDepthRgba), Readback(depthNormalized)));
                var motionNative = Packed(p.width, p.height, R10, motionRaw, filter, buffers); owned.Add(motionNative);
                row.comparisons.Add(Compare(p.name + "-motion-native-upload", motionRaw, Readback(motionNative)));
                var motionNormalized = Target(p.width, p.height, Full, filter); owned.Add(motionNormalized); Normalize(motionNative, motionNormalized, false);
                Save(p.name + "-normalized-motion.raw", Readback(motionNormalized));
                row.nativeDepthInstance = depthNative.GetInstanceID(); row.normalizedDepthInstance = depthNormalized.GetInstanceID(); row.nativeMotionInstance = motionNative.GetInstanceID(); row.normalizedMotionInstance = motionNormalized.GetInstanceID();
                SamplePair(p, row, depthNative, depthNormalized, true, owned); SamplePair(p, row, motionNative, motionNormalized, false, owned);
                var shared = new Dictionary<int, Texture>();
                foreach (var spec in p.stage108.textures.Where(x => x.slot == 0 || x.slot == 2 || x.slot == 4))
                {
                    Texture t = spec.format == "R11G11B10_Float" ? Packed(spec.width, spec.height, R11, Read(spec), spec.samplerState == "PointClamp" ? FilterMode.Point : FilterMode.Trilinear, buffers)
                        : Plain(spec.width, spec.height, Scalar, Read(spec), spec.samplerState == "PointClamp" ? FilterMode.Point : FilterMode.Trilinear);
                    owned.Add(t); shared.Add(spec.slot, t); row.comparisons.Add(Compare(p.name + "-shared-upload-slot" + spec.slot, Read(spec), Readback(t)));
                }
                var native107 = Target(p.width, p.height, Scalar, filter); owned.Add(native107); var normalized107 = Target(p.width, p.height, Scalar, filter); owned.Add(normalized107);
                row.native107Instance = native107.GetInstanceID(); row.normalized107Instance = normalized107.GetInstanceID();
                var native108 = new[] { Target(p.width / 2, p.height / 2, Scalar, filter), Target(p.width / 2, p.height / 2, R11, FilterMode.Trilinear) };
                var normalized108 = new[] { Target(p.width / 2, p.height / 2, Scalar, filter), Target(p.width / 2, p.height / 2, R11, FilterMode.Trilinear) }; owned.AddRange(native108); owned.AddRange(normalized108);
                program = Object.Instantiate(sourceProgram); program.hideFlags = HideFlags.HideAndDontSave;
                var cb107 = p.stage107.constants.OrderBy(x => x.slot).Select(x => ConstantBuffer(Read(x), buffers)).ToArray();
                var cb108 = p.stage108.constants.OrderBy(x => x.slot).Select(x => ConstantBuffer(Read(x), buffers)).ToArray();
                using (var commands = new CommandBuffer { name = "Frozen native107/108 direct versus GPU-normalized inputs" })
                {
                    Record(commands, program, p.stage107, new Texture[] { depthNative, depthNative }, new[] { native107 }, cb107, true, "native", row);
                    Record(commands, program, p.stage107, new Texture[] { depthNormalized, depthNormalized }, new[] { normalized107 }, cb107, false, "normalized", row);
                    Record(commands, program, p.stage108, new Texture[] { shared[0], motionNative, shared[2], native107, shared[4] }, native108, cb108, false, "native", row);
                    Record(commands, program, p.stage108, new Texture[] { shared[0], motionNormalized, shared[2], normalized107, shared[4] }, normalized108, cb108, false, "normalized", row);
                    Graphics.ExecuteCommandBuffer(commands);
                }
                byte[] a107 = Readback(native107), b107 = Readback(normalized107), original107 = Read(p.stage107.outputs.Single().expectedRaw);
                row.comparisons.Add(Compare(p.name + "-107-native-normalized", a107, b107)); row.comparisons.Add(Compare(p.name + "-107-native-original-dxbc", original107, a107)); row.comparisons.Add(Compare(p.name + "-107-normalized-original-dxbc", original107, b107));
                for (int slot = 0; slot < 2; slot++) row.comparisons.Add(Compare(p.name + "-108-native-normalized-u" + slot, Readback(native108[slot]), Readback(normalized108[slot])));
                row.comparisons.Add(Compare(p.name + "-motion-native-final", motionRaw, Readback(motionNative)));
                var finalDepth = Target(p.width, p.height, Full, filter); owned.Add(finalDepth); Normalize(depthNative, finalDepth, true); row.comparisons.Add(Compare(p.name + "-depth-native-final", Read(p.expectedDepthRgba), Readback(finalDepth)));
                row.passed = row.comparisons.Count == 15 && row.comparisons.All(x => x.passed); report.completedProfiles++;
            }
            catch (Exception error) { row.error = error.ToString(); row.passed = false; }
            finally { foreach (var b in buffers) b.Dispose(); foreach (var t in owned) Release(t); if (program != null) Object.DestroyImmediate(program); }
        }

        static void Record(CommandBuffer commands, ComputeShader program, Fixture f, Texture[] inputs, RenderTexture[] outputs, ComputeBuffer[] constants, bool depthAspect, string route, Observation row)
        {
            int kernel = program.FindKernel(f.kernel); program.GetKernelThreadGroupSizes(kernel, out uint x, out uint y, out uint z); Need(x == 8 && y == 8 && z == 1, "Frozen native group changed.");
            for (int slot = 0; slot < 2; slot++) commands.SetComputeConstantBufferParam(program, Shader.PropertyToID("CB" + slot + "UBO"), constants[slot], 0, f.constants.Single(c => c.slot == slot).bytes);
            foreach (var spec in f.textures)
            {
                Texture input = inputs[spec.slot]; Bind(commands, program, kernel, spec.name, input, depthAspect);
                row.bindings.Add(new Binding { route = route, @event = f.@event, slot = spec.slot, name = spec.name, instanceId = input.GetInstanceID(), width = input.width, height = input.height, format = input.graphicsFormat.ToString(), depthStencilFormat = input is RenderTexture rt ? rt.depthStencilFormat.ToString() : "None", filter = input.filterMode.ToString(), aspect = depthAspect ? "Depth" : "Color" });
            }
            foreach (var spec in f.outputs) { commands.SetRenderTarget(outputs[spec.slot]); commands.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN)); commands.SetComputeTextureParam(program, kernel, Shader.PropertyToID(spec.name), outputs[spec.slot]); }
            commands.DispatchCompute(program, kernel, f.dispatch.x, f.dispatch.y, f.dispatch.z); report.formalDispatches++;
        }

        static void SamplePair(Profile p, Observation row, Texture native, RenderTexture normalized, bool depth, List<Texture> owned)
        {
            int sampleWidth = checked(2 * p.width), sampleHeight = checked(2 * p.height);
            var a = Target(sampleWidth, sampleHeight, Full, FilterMode.Point); var b = Target(sampleWidth, sampleHeight, Full, FilterMode.Point); owned.Add(a); owned.Add(b); int kernel = transport.FindKernel(depth ? "SampleDepthPair" : "SampleMotionPair");
            using (var commands = new CommandBuffer())
            {
                commands.SetComputeIntParams(transport, "_Size", p.width, p.height); commands.SetComputeIntParams(transport, "_SampleSize", sampleWidth, sampleHeight); Bind(commands, transport, kernel, "_Native", native, depth); Bind(commands, transport, kernel, "_Normalized", normalized, false);
                commands.SetComputeTextureParam(transport, kernel, "_NativeSample", a); commands.SetComputeTextureParam(transport, kernel, "_NormalizedSample", b); commands.DispatchCompute(transport, kernel, sampleWidth / 8, sampleHeight / 8, 1); Graphics.ExecuteCommandBuffer(commands); report.samplingDispatches++; report.samplingTexels += checked(sampleWidth * sampleHeight);
            }
            row.comparisons.Add(Compare(p.name + (depth ? "-depth-independent-sampling" : "-motion-independent-sampling"), Readback(a), Readback(b)));
        }

        static void Normalize(Texture source, RenderTexture target, bool depth)
        {
            int kernel = transport.FindKernel(depth ? "NormalizeDepth" : "NormalizeMotion");
            using (var commands = new CommandBuffer())
            {
                commands.SetComputeIntParams(transport, "_Size", target.width, target.height); Bind(commands, transport, kernel, depth ? "_DepthNative" : "_MotionNative", source, depth);
                commands.SetComputeTextureParam(transport, kernel, "_NormalizedTarget", target); commands.DispatchCompute(transport, kernel, (target.width + 7) / 8, (target.height + 7) / 8, 1); Graphics.ExecuteCommandBuffer(commands); report.normalizationDispatches++;
            }
        }
        static void PopulateDepth(Texture source, RenderTexture target)
        {
            using (var commands = new CommandBuffer())
            {
                commands.SetGlobalTexture("_SourceDepth", source); commands.SetRenderTarget(target); commands.ClearRenderTarget(RTClearFlags.All, Color.clear, 0.0f, 0); commands.SetViewport(new Rect(0, 0, target.width, target.height));
                commands.DrawProcedural(Matrix4x4.identity, depthMaterial, 0, MeshTopology.Triangles, 3, 1); Graphics.ExecuteCommandBuffer(commands); report.depthPopulationDraws++;
            }
        }
        static void Bind(CommandBuffer commands, ComputeShader program, int kernel, string name, Texture texture, bool depth)
        {
            if (depth) commands.SetComputeTextureParam(program, kernel, Shader.PropertyToID(name), texture, 0, RenderTextureSubElement.Depth);
            else commands.SetComputeTextureParam(program, kernel, Shader.PropertyToID(name), texture);
        }
        static RenderTexture Packed(int width, int height, GraphicsFormat format, byte[] raw, FilterMode filter, List<ComputeBuffer> buffers)
        {
            Need(raw.Length == width * height * 4 && (format == R10 || format == R11), "Only explicit original packed words accepted."); var target = Target(width, height, format, filter);
            try
            {
                var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length); var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Structured); buffers.Add(buffer); buffer.SetData(words); int kernel = transport.FindKernel(format == R10 ? "UploadR10" : "UploadR11");
                using (var commands = new CommandBuffer()) { commands.SetComputeIntParams(transport, "_Size", width, height); commands.SetComputeBufferParam(transport, kernel, "_Words", buffer); commands.SetComputeTextureParam(transport, kernel, format == R10 ? "_R10Target" : "_R11Target", target); commands.DispatchCompute(transport, kernel, (width + 7) / 8, (height + 7) / 8, 1); Graphics.ExecuteCommandBuffer(commands); report.inputUploadDispatches++; }
                return target;
            }
            catch { Release(target); throw; }
        }
        static Texture2D Plain(int width, int height, GraphicsFormat format, byte[] raw, FilterMode filter)
        {
            Need(raw.Length == width * height * (int)GraphicsFormatUtility.GetBlockSize(format), "Explicit tight plain texture bytes required."); var texture = new Texture2D(width, height, format, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave };
            try { texture.LoadRawTextureData(raw); texture.Apply(false, false); Policy(texture, filter); Need(texture.graphicsFormat == format && texture.mipmapCount == 1, "Plain source format substitution forbidden."); return texture; }
            catch { Release(texture); throw; }
        }
        static RenderTexture Target(int width, int height, GraphicsFormat format, FilterMode filter)
        {
            Need(SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.LoadStore), "Exact typed UAV unsupported: " + format);
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = format, depthBufferBits = 0, msaaSamples = 1, volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = true, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var texture = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave };
            try { Need(texture.Create() && texture.IsCreated() && texture.graphicsFormat == format && !texture.sRGB && texture.enableRandomWrite && texture.antiAliasing == 1 && texture.mipmapCount == 1, "Exact target creation failed."); Policy(texture, filter); return texture; }
            catch { Release(texture); throw; }
        }
        static RenderTexture DepthTarget(int width, int height, FilterMode filter)
        {
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = GraphicsFormat.None, depthStencilFormat = Depth, msaaSamples = 1, volumeDepth = 1, dimension = TextureDimension.Tex2D, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var texture = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave };
            try { Need(texture.Create() && texture.IsCreated() && texture.depthStencilFormat == Depth && texture.antiAliasing == 1 && texture.mipmapCount == 1 && !texture.sRGB, "Exact D32S8 attachment unavailable."); Policy(texture, filter); return texture; }
            catch { Release(texture); throw; }
        }
        static void Policy(Texture texture, FilterMode filter) { texture.filterMode = filter; texture.wrapMode = TextureWrapMode.Clamp; texture.anisoLevel = 0; texture.mipMapBias = 0; }
        static ComputeBuffer ConstantBuffer(byte[] raw, List<ComputeBuffer> owned) { Need(raw.Length % 16 == 0, "Original CB size invalid."); var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length); var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Constant); owned.Add(buffer); buffer.SetData(words); return buffer; }
        static byte[] Readback(Texture texture)
        {
            var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion(); Need(request.done && !request.hasError && request.width == texture.width && request.height == texture.height && request.depth == 1 && request.layerCount == 1, "Raw GPU readback failed.");
            byte[] raw = request.GetData<byte>(0).ToArray(); Need(raw.Length == texture.width * texture.height * (int)GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat) && raw.Length == request.layerDataSize, "Raw storage/readback extent changed."); return raw;
        }
        static Comparison Compare(string name, byte[] reference, byte[] actual)
        {
            Need(reference.Length == actual.Length, "Comparison extent mismatch."); var xor = new byte[actual.Length]; int differences = 0; for (int k = 0; k < xor.Length; k++) { xor[k] = (byte)(reference[k] ^ actual[k]); if (xor[k] != 0) differences++; }
            return new Comparison { name = name, bytes = actual.Length, mismatchedBytes = differences, passed = differences == 0, referenceRaw = Save(name + "-reference.raw", reference), actualRaw = Save(name + "-actual.raw", actual), xorRaw = Save(name + "-xor.raw", xor), referenceSha256 = Hash(reference), actualSha256 = Hash(actual) };
        }
        static void CheckCompute(ComputeShader compute) { foreach (var m in ShaderUtil.GetComputeShaderMessages(compute)) report.compilerMessages.Add(m.severity + ":" + m.file + ":" + m.line + ":" + m.message); Need(report.compilerMessages.Count == 0, "Refuse helper/native compiler messages."); }
        static void CheckShader(Shader shader) { foreach (var m in ShaderUtil.GetShaderMessages(shader)) report.compilerMessages.Add(m.severity + ":" + m.file + ":" + m.line + ":" + m.message); Need(report.compilerMessages.Count == 0, "Refuse depth shader compiler messages."); }
        static byte[] Read(FileId file) { Need(file != null && Path.IsPathRooted(file.path ?? "") && file.sha256?.Length == 64, "Explicit absolute identity required."); byte[] raw = File.ReadAllBytes(file.path); Need(raw.Length == file.bytes && Hash(raw) == file.sha256, "Pinned evidence changed: " + file.path); return raw; }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static string Save(string name, byte[] raw) { Need(name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0, "Unsafe diagnostic name."); string path = Path.Combine(destination, name); Need(!File.Exists(path), "Preserve earlier diagnostics."); File.WriteAllBytes(path, raw); return path; }
        static string Argument(string[] args, string flag) { int at = Array.IndexOf(args, flag); Need(at >= 0 && at + 1 < args.Length, "Missing " + flag); return args[at + 1]; }
        static void Release(Texture texture) { if (texture == null) return; if (texture is RenderTexture rt) rt.Release(); Object.DestroyImmediate(texture); }
        static void Need(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }
    }
}

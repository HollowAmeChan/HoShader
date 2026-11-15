using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Isolated, explicitly non-original precision clone; production source is never edited.</summary>
    public static class EndfieldNativeBloomPrecisionChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string ManifestSha = "61CC1208BA565799DD4F2A05D79443606393E5C9AB90B9CA36D7F134A4212CAE";
        const string OriginalSha = "9FCA13C52E51E35DA8A52533228E82B78D151C2C0EE3A5C3F689EA8D2933C3E4";
        const string ComputeSha = "65670B94E6C75EBA98659FDFFBD8E5159F04F784BC47C59609E955A6644B5F42";
        const string OracleExe = "BA71EC2A7A73793DB8BE94C58CC8853980818DC11B0BE04026421E5D3E03AF9E";
        const string OracleDll = "F9153B2FF697B049B38BF9BDB0EED41644566513113AA7A3AE9653D25EA7FF14";
        const string R11 = "R11G11B10_Float", FP32 = "R32G32B32A32_Float";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;

#pragma warning disable 0649
        [Serializable] class FileId { public string path, sha256; }
        [Serializable] sealed class ConstantFile : FileId { public int slot, bytes; }
        [Serializable] sealed class TextureFile : FileId { public int slot, width, height, rowPitch, bytes; public string format; }
        [Serializable] sealed class OracleCase { public string name, format; public FileId originalInput, originalReport, expectedRaw, expectedDecoded; }
        [Serializable] sealed class Manifest
        {
            public string schema, kernel, boundary; public FileId chainManifest, firstNumericalFailure, preparationScript, productionCompute, productionGraph, originalDXBC, recoveredHlsl, runner, runnerAssembly;
            public int width, height, dispatchX, dispatchY, dispatchZ; public bool allPriorStagesPackedExact, input0ActualPackedExact, input1ActualPackedExact;
            public ConstantFile[] constants; public TextureFile[] textures; public OracleCase[] cases;
        }
        [Serializable] sealed class OriginalReport
        {
            public bool passed, executionSucceeded, originalComputeShaderUnchanged, shaderBytesModified;
            public FileId shader; public string inputSha256; public int dispatchCount;
        }
        [Serializable] sealed class PriorStage { public string actualRaw, actualSha256; public bool passed, rawExactlyEqual; }
        [Serializable] sealed class PriorReport { public bool passed, calibrationPassed; public int formalDispatches, formalDraws; public PriorStage[] stages; }
#pragma warning restore 0649

        [Serializable] sealed class Transport
        {
            public string name, format, inputSha256, actualRaw, actualSha256; public int width, height, mismatchedBytes, checkedComponents, failures; public bool passed;
        }
        [Serializable] sealed class Observation
        {
            public string name, variant, format, expectedSha256, actualRaw, actualSha256, xorRaw, differenceRaw, firstDifferencesCsv;
            public bool passed, rawExactlyEqual; public int width, height, components, mismatchedRawBytes, mismatchedRawTexels, changedComponents, failedComponents, nonfiniteComponents;
            public double maximumAbsoluteError;
        }
        [Serializable] sealed class Result
        {
            public string schema = "endfield-native-bloom-precision-probe-v1", startedUtc, completedUtc, unity, api, device, colorSpace, error, output;
            public string manifest, manifestSha256, baselineSourceSha256, preciseCloneSourceSha256, preciseClonePath, originalStoreStatement, preciseStoreStatement;
            public string boundary = "Diagnostic baseline and one-variable precise temporary clone on actual byte-identical R11 inputs. The clone is not original DXBC. No production changes, tolerance relaxation, original game pixels or full-chain acceptance.";
            public float absoluteTolerance = AbsoluteTolerance, relativeTolerance = RelativeTolerance;
            public bool passed, calibrationPassed, originalEvidenceVerified, productionSourceUnchanged, baselineReproduced, preciseR11BitExact, preciseFP32BitExact;
            public int formalDispatches, calibrationDispatches, uploadDispatches;
            public List<Transport> calibration = new List<Transport>(), uploads = new List<Transport>();
            public List<Observation> cases = new List<Observation>(); public List<string> compilerMessages = new List<string>();
        }
        static Result result; static string output;

        [MenuItem("HoShader/Endfield/Diagnose original Bloom upsample precision")]
        public static void Run()
        {
            result = new Result { startedUtc = DateTime.UtcNow.ToString("O"), unity = Application.unityVersion, api = SystemInfo.graphicsDeviceType.ToString(), device = SystemInfo.graphicsDeviceName, colorSpace = QualitySettings.activeColorSpace.ToString() };
            output = null; string temporaryAssets = null; bool oldAsync = ShaderUtil.allowAsyncCompilation;
            ComputeShader baseline = null; ComputeBuffer constants = null; RenderTexture low = null, high = null;
            try
            {
                var args = Environment.GetCommandLineArgs(); result.manifest = Path.GetFullPath(Argument(args,"-endfieldNativeBloomPrecisionManifest"));
                string destination = Path.GetFullPath(Argument(args,"-endfieldNativeBloomPrecisionOutput")); Require(!Directory.Exists(destination) && !File.Exists(destination),"Use a fresh precision-probe output.");
                Directory.CreateDirectory(destination); output = destination; result.output = output;
                Require(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11 && QualitySettings.activeColorSpace == ColorSpace.Linear && SystemInfo.supportsComputeShaders && SystemInfo.supportsAsyncGPUReadback,"Require real Linear D3D11 compute/readback.");
                byte[] manifestRaw = File.ReadAllBytes(result.manifest); result.manifestSha256 = Hash(manifestRaw); Require(result.manifestSha256 == ManifestSha,"Fixed stage15 isolation manifest changed."); Save("stage15-isolation.json",manifestRaw);
                var manifest = JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(manifestRaw)); Validate(manifest); result.originalEvidenceVerified = true;
                var asset = AssetDatabase.LoadAssetAtPath<ComputeShader>(Package+"/Runtime/Shaders/EndfieldNativeBloom.compute"); Require(asset != null,"Actual package Bloom shader unavailable.");
                var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(asset)); Require(package != null && SamePath(Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldNativeBloom.compute"),manifest.productionCompute.path),"Expected the actual package compute source.");
                byte[] sourceRaw = Read(manifest.productionCompute); result.baselineSourceSha256 = Hash(sourceRaw); Require(result.baselineSourceSha256 == ComputeSha,"Production baseline changed before the diagnostic."); Save("production-baseline.compute.txt",sourceRaw);
                string source = Encoding.UTF8.GetString(sourceRaw), clone = PreciseClone(source); byte[] cloneRaw = Encoding.UTF8.GetBytes(clone); result.preciseCloneSourceSha256 = Hash(cloneRaw); Save("precise-output-only.compute.txt",cloneRaw);
                ShaderUtil.allowAsyncCompilation = false; baseline = Object.Instantiate(asset); baseline.hideFlags = HideFlags.HideAndDontSave; CheckCompute(baseline);
                temporaryAssets = AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeBloomPrecision"); Directory.CreateDirectory(temporaryAssets);
                string clonePath = temporaryAssets+"/PreciseOutputOnly.compute", markerPath = temporaryAssets+"/Transport.compute";
                File.WriteAllBytes(clonePath,cloneRaw); File.WriteAllText(markerPath,TransportSource); result.preciseClonePath = clonePath;
                AssetDatabase.ImportAsset(clonePath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate); AssetDatabase.ImportAsset(markerPath,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                var precise = AssetDatabase.LoadAssetAtPath<ComputeShader>(clonePath); var transport = AssetDatabase.LoadAssetAtPath<ComputeShader>(markerPath); Require(precise != null && transport != null,"Temporary diagnostic import failed."); CheckCompute(precise); CheckCompute(transport);
                Calibrate(transport,R11); Calibrate(transport,FP32); result.calibrationPassed = result.calibration.Count == 2 && result.calibration.All(x => x.passed); Require(result.calibrationPassed,"Fixed row/storage markers failed.");
                low = Upload(transport,manifest.textures.Single(t => t.slot == 0),"actual-low"); high = Upload(transport,manifest.textures.Single(t => t.slot == 1),"actual-high");
                var cbRaw = Read(manifest.constants[0]); var words = new uint[cbRaw.Length/4]; Buffer.BlockCopy(cbRaw,0,words,0,cbRaw.Length); constants = new ComputeBuffer(words.Length,4,ComputeBufferType.Constant); constants.SetData(words);
                foreach (var variant in new[] {"production-baseline","output-only-precise-clone"})
                {
                    var compute = variant == "production-baseline" ? baseline : precise; int kernel = compute.FindKernel("KUpsampleHighQuality");
                    compute.GetKernelThreadGroupSizes(kernel,out uint x,out uint y,out uint z); Require(x == 8 && y == 8 && z == 1,"Upsample group size changed.");
                    foreach (var expected in manifest.cases)
                    {
                        RenderTexture target = null;
                        try
                        {
                            target = Target(640,400,expected.format);
                            using (var command = new CommandBuffer { name = "Isolated original upsample precision probe" })
                            {
                                command.SetRenderTarget(target); command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                                command.SetComputeConstantBufferParam(compute,"CB0UBO",constants,0,48); command.SetComputeTextureParam(compute,kernel,"_InputLowTexture",low); command.SetComputeTextureParam(compute,kernel,"_InputHighTexture",high); command.SetComputeTextureParam(compute,kernel,"_OutputTexture",target);
                                command.DispatchCompute(compute,kernel,81,51,1); Graphics.ExecuteCommandBuffer(command); result.formalDispatches++;
                            }
                            var row = Compare(variant,expected,Readback(target)); result.cases.Add(row);
                        }
                        finally { if (target != null) { target.Release(); Object.DestroyImmediate(target); } }
                    }
                }
                var prior = JsonUtility.FromJson<PriorReport>(Encoding.UTF8.GetString(Read(manifest.firstNumericalFailure)));
                var baseR11 = result.cases.Single(c => c.variant == "production-baseline" && c.format == R11);
                result.baselineReproduced = baseR11.actualSha256 == prior.stages[15].actualSha256 && baseR11.mismatchedRawTexels == 299 && baseR11.mismatchedRawBytes == 598;
                result.preciseR11BitExact = result.cases.Single(c => c.variant == "output-only-precise-clone" && c.format == R11).rawExactlyEqual;
                result.preciseFP32BitExact = result.cases.Single(c => c.variant == "output-only-precise-clone" && c.format == FP32).rawExactlyEqual;
                result.productionSourceUnchanged = Hash(Read(manifest.productionCompute)) == ComputeSha;
                result.passed = result.calibrationPassed && result.originalEvidenceVerified && result.productionSourceUnchanged && result.baselineReproduced && result.preciseR11BitExact && result.preciseFP32BitExact
                    && result.formalDispatches == 4 && result.uploadDispatches == 2 && result.uploads.Count == 2 && result.uploads.All(t => t.passed);
            }
            catch (Exception error) { result.error = error.ToString(); result.passed = false; Debug.LogException(error); }
            finally
            {
                constants?.Dispose(); if (baseline != null) Object.DestroyImmediate(baseline); Release(low); Release(high); ShaderUtil.allowAsyncCompilation = oldAsync;
                try { if (temporaryAssets != null && Directory.Exists(temporaryAssets)) Require(AssetDatabase.DeleteAsset(temporaryAssets),"Temporary probe cleanup failed."); }
                catch (Exception error) { result.passed = false; result.error = (result.error ?? "")+"\nCleanup: "+error; }
                result.completedUtc = DateTime.UtcNow.ToString("O"); if (output != null) File.WriteAllText(Path.Combine(output,"native-bloom-precision-probe.json"),JsonUtility.ToJson(result,true));
                Debug.Log("ENDFIELD_BLOOM_PRECISION_PROBE "+(result.passed ? "PASS " : "FAIL ")+output); if (Application.isBatchMode) EditorApplication.Exit(result.passed ? 0 : 1);
            }
        }

        static void Validate(Manifest manifest)
        {
            Require(manifest != null && manifest.schema == "endfield-native-bloom-stage15-isolation-v1" && manifest.width == 640 && manifest.height == 400 && manifest.dispatchX == 81 && manifest.dispatchY == 51 && manifest.dispatchZ == 1 && manifest.kernel == "KUpsampleHighQuality"
                && manifest.allPriorStagesPackedExact && manifest.input0ActualPackedExact && manifest.input1ActualPackedExact,"Require the fixed independently isolated actual-input stage15.");
            foreach (var id in new[] {manifest.chainManifest,manifest.firstNumericalFailure,manifest.preparationScript,manifest.productionCompute,manifest.productionGraph,manifest.originalDXBC,manifest.recoveredHlsl,manifest.runner,manifest.runnerAssembly}) Read(id);
            Require(manifest.originalDXBC.sha256 == OriginalSha && manifest.runner.sha256 == OracleExe && manifest.runnerAssembly.sha256 == OracleDll,"Original program/runner dual identity changed.");
            Require(manifest.constants?.Length == 1 && manifest.constants[0].slot == 0 && manifest.constants[0].bytes == 48 && Read(manifest.constants[0]).Length == 48,"Require unchanged captured48B CB0.");
            Require(manifest.textures?.Length == 2,"Require actual low/high R11 inputs.");
            foreach (var t in manifest.textures) Require(t.format == R11 && t.rowPitch == t.width*4 && t.bytes == t.width*t.height*4 && Read(t).Length == t.bytes
                && (t.slot == 0 && t.width == 320 && t.height == 200 || t.slot == 1 && t.width == 640 && t.height == 400),"Actual R11 input extent/format changed.");
            Require(manifest.textures.Select(t => t.slot).Distinct().Count() == 2 && manifest.cases?.Length == 2 && manifest.cases.Count(c => c.format == R11) == 1 && manifest.cases.Count(c => c.format == FP32) == 1,"Diagnostic output controls differ.");
            foreach (var c in manifest.cases)
            {
                Read(c.originalInput); var report = JsonUtility.FromJson<OriginalReport>(Encoding.UTF8.GetString(Read(c.originalReport)));
                Require(report.passed && report.executionSucceeded && report.originalComputeShaderUnchanged && !report.shaderBytesModified && report.dispatchCount == 1 && report.shader.sha256 == OriginalSha && report.inputSha256 == c.originalInput.sha256,"Expected must execute unchanged original DXBC.");
                Require(Read(c.expectedRaw).Length == 640*400*(c.format == R11 ? 4 : 16),"Original expected storage extent differs."); Read(c.expectedDecoded);
            }
            var prior = JsonUtility.FromJson<PriorReport>(Encoding.UTF8.GetString(Read(manifest.firstNumericalFailure)));
            Require(!prior.passed && prior.formalDispatches == 17 && prior.formalDraws == 2 && prior.calibrationPassed && prior.stages?.Length == 17 && prior.stages.Take(15).All(s => s.passed && s.rawExactlyEqual),"First numerical failure was not preserved.");
            foreach (var t in manifest.textures) Require(t.sha256 == prior.stages[t.slot == 0 ? 14 : 1].actualSha256,"Input is not the proven actual prior GPU payload.");
        }
        static string PreciseClone(string source)
        {
            int start = source.IndexOf("#elif defined(ENDFIELD_NATIVE_BLOOM_UPSAMPLE)",StringComparison.Ordinal); Require(start >= 0,"Cannot uniquely scope the upsample source.");
            string scope = source.Substring(start); var matches = Regex.Matches(scope,@"(?m)^    (_OutputTexture\[[^\r\n]+?\]) = ([^\r\n]+);$"); Require(matches.Count == 1,"Expected exactly one scoped upsample store.");
            var m = matches[0]; string replacement = "    precise float4 _EndfieldStage15PreciseOutput = "+m.Groups[2].Value+";\n    "+m.Groups[1].Value+" = _EndfieldStage15PreciseOutput;";
            int at = start+m.Index; string clone = source.Substring(0,at)+replacement+source.Substring(at+m.Length);
            Require(clone.Replace(replacement,m.Value) == source,"Precision clone must invert character-for-character to production source.");
            result.originalStoreStatement = m.Value; result.preciseStoreStatement = replacement; return clone;
        }
        static void Calibrate(ComputeShader transport, string format)
        {
            RenderTexture target = null;
            try
            {
                target = Target(17,13,format); int kernel = transport.FindKernel("Mark"); transport.SetTexture(kernel,"_Marker",target); transport.Dispatch(kernel,3,2,1); result.calibrationDispatches++;
                byte[] raw = Readback(target); var actual = Decode(raw,format); var row = new Transport { name = "marker-"+format,format = format,width = 17,height = 13,actualRaw = Save("marker-"+format+".raw",raw),actualSha256 = Hash(raw),checkedComponents = actual.Length };
                int components = format == R11 ? 3 : 4;
                for (int y = 0; y < 13; y++) for (int x = 0; x < 17; x++) for (int c = 0; c < components; c++)
                { float expected = c == 0 ? (x+1)*.03125f : c == 1 ? (y+1)*.0625f : c == 2 ? ((x+3*y)%7)*.125f : 1; if (actual[(y*17+x)*components+c] != expected) row.failures++; }
                row.passed = row.failures == 0; result.calibration.Add(row);
            }
            finally { Release(target); }
        }
        static RenderTexture Upload(ComputeShader transport, TextureFile input, string name)
        {
            var row = new Transport { name = name,format = input.format,width = input.width,height = input.height,inputSha256 = input.sha256 }; result.uploads.Add(row);
            RenderTexture texture = null; ComputeBuffer buffer = null;
            try
            {
                byte[] raw = Read(input); texture = Target(input.width,input.height,R11); var words = new uint[raw.Length/4]; Buffer.BlockCopy(raw,0,words,0,raw.Length); buffer = new ComputeBuffer(words.Length,4,ComputeBufferType.Structured); buffer.SetData(words);
                int kernel = transport.FindKernel("Upload"); transport.SetInts("_Size",input.width,input.height); transport.SetBuffer(kernel,"_Raw",buffer); transport.SetTexture(kernel,"_Upload",texture);
                transport.Dispatch(kernel,(input.width+7)/8,(input.height+7)/8,1); result.uploadDispatches++;
                byte[] actual = Readback(texture); row.actualRaw = Save(name+"-upload.r11g11b10",actual); row.actualSha256 = Hash(actual);
                Require(actual.Length == raw.Length,"R11 upload extent differs."); for (int i = 0; i < raw.Length; i++) if (raw[i] != actual[i]) row.mismatchedBytes++;
                row.passed = row.mismatchedBytes == 0; Require(row.passed,"Raw R11 upload must be byte-identical; no FP32 substitution."); return texture;
            }
            catch { Release(texture); throw; }
            finally { buffer?.Dispose(); }
        }
        static Observation Compare(string variant, OracleCase expected, byte[] actualRaw)
        {
            byte[] expectedRaw = Read(expected.expectedRaw); Require(actualRaw.Length == expectedRaw.Length,"Probe readback extent differs."); int bpp = expected.format == R11 ? 4 : 16;
            var row = new Observation { name = variant+"-"+expected.format,variant = variant,format = expected.format,width = 640,height = 400,components = expected.format == R11 ? 3 : 4,expectedSha256 = expected.expectedRaw.sha256,
                actualRaw = Save(variant+"-"+expected.format+".raw",actualRaw),actualSha256 = Hash(actualRaw) };
            var xor = new byte[actualRaw.Length]; for (int i = 0; i < rawLength(actualRaw,bpp); i++) { bool changed = false; for (int c = 0; c < bpp; c++) { int at = i*bpp+c; xor[at] = (byte)(actualRaw[at]^expectedRaw[at]); if (xor[at] != 0) { row.mismatchedRawBytes++; changed = true; } } if (changed) row.mismatchedRawTexels++; }
            var a = Decode(actualRaw,expected.format); var e = Decode(expectedRaw,expected.format); var difference = new float[a.Length]; var csv = new StringBuilder("x,y,channel,actual,expected,absoluteError\n"); int recorded = 0;
            for (int i = 0; i < a.Length; i++)
            {
                bool finite = float.IsFinite(a[i]) && float.IsFinite(e[i]); double error = finite ? Math.Abs((double)a[i]-e[i]) : double.MaxValue; difference[i] = a[i]-e[i];
                bool changed = BitConverter.SingleToInt32Bits(a[i]) != BitConverter.SingleToInt32Bits(e[i]); if (changed) row.changedComponents++; if (!finite) row.nonfiniteComponents++;
                if (!finite || error > AbsoluteTolerance+RelativeTolerance*Math.Abs((double)e[i])) row.failedComponents++; row.maximumAbsoluteError = Math.Max(row.maximumAbsoluteError,error);
                if (changed && recorded < 256) { int pixel = i/row.components; csv.Append(pixel%640).Append(',').Append(pixel/640).Append(',').Append(i%row.components).Append(',').Append(Number(a[i])).Append(',').Append(Number(e[i])).Append(',').Append(Number(error)).Append('\n'); recorded++; }
            }
            row.rawExactlyEqual = row.mismatchedRawBytes == 0; row.passed = row.rawExactlyEqual && row.nonfiniteComponents == 0;
            row.xorRaw = Save(row.name+".xor.raw",xor); var differenceRaw = new byte[difference.Length*4]; Buffer.BlockCopy(difference,0,differenceRaw,0,differenceRaw.Length); row.differenceRaw = Save(row.name+".difference.raw",differenceRaw); row.firstDifferencesCsv = Save(row.name+".first256.csv",Encoding.UTF8.GetBytes(csv.ToString()));
            return row;
        }
        static int rawLength(byte[] raw, int bpp) => raw.Length/bpp;
        static RenderTexture Target(int width, int height, string format)
        {
            var actual = format == R11 ? GraphicsFormat.B10G11R11_UFloatPack32 : GraphicsFormat.R32G32B32A32_SFloat;
            var texture = new RenderTexture(new RenderTextureDescriptor(width,height) { graphicsFormat = actual,depthBufferBits = 0,msaaSamples = 1,enableRandomWrite = true,useMipMap = false,autoGenerateMips = false }) {
                hideFlags = HideFlags.HideAndDontSave,filterMode = FilterMode.Bilinear,wrapMode = TextureWrapMode.Clamp,anisoLevel = 0 };
            try { Require(texture.Create() && texture.graphicsFormat == actual && !texture.sRGB,"Exact UAV storage unavailable."); return texture; } catch { Release(texture); throw; }
        }
        static byte[] Readback(RenderTexture texture) { var request = AsyncGPUReadback.Request(texture,0); request.WaitForCompletion(); Require(request.done && !request.hasError && request.width == texture.width && request.height == texture.height && request.depth == 1 && request.layerCount == 1,"Actual GPU readback failed."); return request.GetData<byte>().ToArray(); }
        static float[] Decode(byte[] raw, string format)
        {
            if (format == FP32) { var f = new float[raw.Length/4]; Buffer.BlockCopy(raw,0,f,0,raw.Length); return f; }
            var values = new float[raw.Length/4*3]; for (int i = 0; i < raw.Length/4; i++) { uint p = BitConverter.ToUInt32(raw,i*4); values[i*3] = Unsigned(p&2047,6); values[i*3+1] = Unsigned((p>>11)&2047,6); values[i*3+2] = Unsigned((p>>22)&1023,5); } return values;
        }
        static float Unsigned(uint bits, int mantissa) { uint e = bits>>mantissa,m = bits&((1u<<mantissa)-1); return e == 0 ? (float)(m*Math.Pow(2,-14-mantissa)) : e == 31 ? m == 0 ? float.PositiveInfinity : float.NaN : (float)((1+(double)m/(1u<<mantissa))*Math.Pow(2,(int)e-15)); }
        static void Release(RenderTexture texture) { if (texture != null) { texture.Release(); Object.DestroyImmediate(texture); } }
        static void CheckCompute(ComputeShader compute) { var messages = ShaderUtil.GetComputeShaderMessages(compute); foreach (var m in messages) result.compilerMessages.Add(m.severity+":"+m.message); Require(!messages.Any(m => m.severity.ToString() == "Error"),"Compute compilation failed."); }
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a),Path.GetFullPath(b),StringComparison.OrdinalIgnoreCase);
        static string Argument(string[] args, string flag) { int i = Array.IndexOf(args,flag); Require(i >= 0 && i+1 < args.Length,"Missing "+flag); return args[i+1]; }
        static byte[] Read(FileId id) { Require(id != null && Path.IsPathRooted(id.path ?? "") && id.sha256?.Length == 64,"Absolute path/SHA identity required."); byte[] bytes = File.ReadAllBytes(id.path); Require(Hash(bytes) == id.sha256,"Pinned probe evidence changed: "+id.path); return bytes; }
        static string Save(string name, byte[] bytes) { string path = Path.Combine(output,name); Require(name == Path.GetFileName(name) && !File.Exists(path),"Preserve fresh diagnostics."); File.WriteAllBytes(path,bytes); return path; }
        static string Hash(byte[] bytes) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-",""); }
        static string Number(double value) => value.ToString("R",CultureInfo.InvariantCulture);
        static void Require(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }

        const string TransportSource = @"// Independent marker and exact packed upload only; no Bloom arithmetic.
#pragma kernel Mark
#pragma kernel Upload
#pragma only_renderers d3d11
RWTexture2D<float4> _Marker;
[numthreads(8,8,1)]void Mark(uint3 id:SV_DispatchThreadID){if(id.x<17 && id.y<13)_Marker[id.xy]=float4((id.x+1)*0.03125,(id.y+1)*0.0625,((id.x+3*id.y)%7)*0.125,1);}
StructuredBuffer<uint> _Raw; RWTexture2D<float3> _Upload; int2 _Size;
float Unpack(uint bits,uint mantissa){uint m=bits&((1u<<mantissa)-1u),e=bits>>mantissa;if(e==0)return float(m)*asfloat((127u-14u-mantissa)<<23u);if(e==31)return asfloat(0x7f800000u|(m<<(23u-mantissa)));return asfloat(((e+112u)<<23u)|(m<<(23u-mantissa)));}
[numthreads(8,8,1)]void Upload(uint3 id:SV_DispatchThreadID){if(id.x>=uint(_Size.x)||id.y>=uint(_Size.y))return;uint v=_Raw[id.y*uint(_Size.x)+id.x];_Upload[id.xy]=float3(Unpack(v&2047u,6),Unpack((v>>11)&2047u,6),Unpack((v>>22)&1023u,5));}
";
    }
}

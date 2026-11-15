using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using HoShader.ZMDURP;
using Graph = HoShader.ZMDURP.EndfieldNativeDepthOfFieldGraph;

namespace HoShader.ZMD.Tests
{
    /// <summary>Six controlled chains with actual107-117 GPU RenderTexture propagation,112/114 in-place UAV alias, and108/117 external scene reuse.</summary>
    public static class EndfieldNativeDepthOfFieldGraphChecks
    {
        const string Package = "Packages/com.hoshader.zmd-urp";
        const string Scalar = "R16_Float", Packed = "R11G11B10_Float", Half = "R16G16B16A16_Float", Full = "R32G32B32A32_Float";
        const string OracleDll = "CA50A6BD7E5E43D6622BA1FEEB64D6D519F099B22311E66328AC618D97B28F93";
        const float AbsoluteTolerance = 2e-5f, RelativeTolerance = 2e-5f;
        static readonly string[] Kernels = { "CircleDoFComputeCoC", "CircleDoFDownsample", "CircleDoFTileCoC", "CircleDoFBlurTileCoC", "CircleDoFOneComponentVerticalFilter", "CircleDoFOneComponentHorizontalFilter", "CircleDoFOneComponentDialteAlphaVertical", "CircleDoFOneComponentDialteAlphaHorizontal", "CircleDoFOneComponentVerticalFilterFar", "CircleDoFOneComponentHorizontalFilterFar", "CircleDoFComposition" };
        static readonly string[] Programs = { "FF27843F6F5676E665C981CC8EF6168A0B467C8A105E0EB027DA8994E4755F24", "237E38DF5F7E480C8642FB7013F4AD1C918E432BF0D71E6A97EB1ABE004077B5", "BAF9EF67DDD83545B4A03780FD65AA0B21A220B94A0110501EE7F16C62D915CA", "7D3BC1225C09D7CC97F530D39DF5C10993383C5B2D32A9BB752BAFF7D4F05241", "4A1E186FB98DB7DA258CE98511DCADAEB8053F962057F17DD1FC78BE4A5B94EF", "539725143D2EDA6EB3E26F71F6F4A6C603D4F168A81C8C42BFAB58A7E0D3539E", "B682A89D60496BECBD0CD3DC711E71B2185B15F8A7E65192510115378C2A0441", "2DF5333F31A4D080416CAF61824B6D11512CAD458ED5D39EAE32197D918E28CD", "3B20DF070FD27D838A3058F21A5552585E46A65E55D56742A321BA6FD84D9E6B", "75CBAC3307B0C35C67DEA0CF12B97A6CB57122763CFB675452A94C7F12D99C2B", "7A183A18115C1DD7FF629467BBACA7D08D2748EE0D6ED235617B96AAB9A0CEB4" };

#pragma warning disable 0649
        [Serializable] class FileId { public string path, sha256; public int bytes; }
        [Serializable] sealed class Modification { public int byteOffset; public string reason; public uint[] originalBits, controlledBits; }
        [Serializable] sealed class Constant : FileId { public string name; public int slot; public FileId capturedSource; public Modification[] modifications; }
        [Serializable] sealed class TextureFile : FileId { public string name, format, samplerState, capturedResourceFormat, route; public int slot, width, height, rowPitch; public bool controlledFormatStandin; }
        [Serializable] sealed class Output { public int slot, width, height; public string name, format, initialization; public FileId expectedRaw, expectedDecoded; public TextureFile rawPayload; }
        [Serializable] sealed class Sampler { public int slot; public string state, ownerTexture; }
        [Serializable] sealed class Dispatch { public int x, y, z; }
        [Serializable] sealed class Fixture
        {
            public string name, kernel, coverage, boundary; public int @event, module; public TextureFile seed; public int[] threadGroup;
            public FileId shader, originalInput, originalReport; public Constant[] constants; public TextureFile[] textures;
            public Output[] outputs; public Sampler[] samplers; public Dispatch dispatch;
        }
        [Serializable] sealed class Module { public int index; public string asset; public FileId source, meta; }
        [Serializable] sealed class Manifest
        {
            public string schema, boundary, rowOrder; public bool originalGameFrame, originalLiveSamplerStateKnown, rawMustMatch;
            public float absoluteTolerance, relativeTolerance; public FileId preparedChecker, productionChecker, captureBindingAudit, preparedGraph, productionGraph, preparedGraphMeta, productionGraphMeta, fullChainManifest, fullChainActualReport, fullChainActualAudit, copyCalibration;
            public FileId[] canonicalManifests, priorActualUnityReports, priorActualUnityAudits, frozenEvidence;
            public Module[] modules; public Fixture[] cases; public string[] coverages;
        }
        [Serializable] sealed class Input
        {
            public string schema, label, output, provenance; public FileId shader; public Constant[] constants;
            public TextureFile[] textures; public Output[] outputs; public Sampler[] samplers; public Dispatch dispatch;
        }
        [Serializable] sealed class Resource { public string format; public int width, height, mipLevels, arraySize, samples; }
        [Serializable] sealed class ActualConstant : FileId { public int slot, byteWidth; }
        [Serializable] sealed class ActualTexture : FileId { public int slot, uploadRowPitch; public Resource resource; }
        [Serializable] sealed class ActualUav { public int slot; public string initialization; public Resource resource; }
        [Serializable] sealed class ActualSampler { public int slot; public string state, filter, addressU, addressV, addressW; public bool originalLiveStateKnown; }
        [Serializable] sealed class OriginalOutput
        {
            public int slot, width, height, components, rawBytes, nonfiniteComponents;
            public string format, rawPath, rawSha256, decodedPath, decodedSha256;
        }
        [Serializable] sealed class Reflection { public string bindingSource; public int threadsX, threadsY, threadsZ; }
        [Serializable] sealed class OriginalReport
        {
            public string schema, executionIdentity, input, inputSha256, error, driverType; public FileId shader; public Dispatch dispatch; public Reflection reflection;
            public bool passed, executionSucceeded, originalComputeShaderUnchanged, shaderBytesModified, capturedGameTexturePayloads, originalLiveSamplerStateKnown, allOutputsFinite, gpuCreated;
            public int dispatchCount, seededUavCount; public bool seededUavPredispatchReadbacksPassed; public OriginalOutput[] outputs; public ActualConstant[] actualConstantBuffers; public ActualTexture[] actualSrvTextures;
            public ActualUav[] actualUavOutputs; public ActualSampler[] actualSamplers;
        }
        [Serializable] sealed class Build { public string schema; public int gpuCalibrationsPassed, oldStrictValidationCasesPassed, seededStrictValidationCasesPassed, indexableTempCasesPassed; public bool seededPredispatchRawReadbackRequired, originalV1SchemaRawIdentical; public FileId[] isolatedBuildFiles, protectedPriorFilesUnchanged; }
        [Serializable] sealed class Checkpoint { public bool passed; public int originalCases, originalOutputs, rawOutputBytes, decodedComponents, candidateRawExactCases, canonicalProducerOutputEdgesChecked, canonicalOriginal108SceneInputsChecked; }
        [Serializable] sealed class Unity114Checkpoint { public bool passed; public int rawOutputs, rawOutputBytes, decodedComponents, componentCsvRows, verifiedSeedPredispatchFiles, seedCalibrationFiniteHalfPatterns, formalDispatches, verifiedSeedUploads; }
        [Serializable] sealed class Alias { public int slot; public string originalSymbol, unitySymbol, ownerTexture; }
        [Serializable] sealed class Generation { public int @event; public string kernel; public FileId exactSource, originalDxbc, candidateSource, candidateDxbc; public Alias[] samplerTransport; public bool arithmeticRoundtripUnchanged; }

        [Serializable] sealed class R16Calibration
        {
            public bool passed, originalComputeShaderExecuted, originalAndExecutedCalibrationShexIdentical;
            public string schema, bindingSource; public int decoderPatternsChecked, decoderMismatches, texelsChecked;
            public int explicitStorageMismatches, conversionDiagnosticMismatches, copiedHalfMismatches, uploadFloatMismatches;
        }
#pragma warning restore 0649

        [Serializable] sealed class BindingObservation
        {
            public string name, sha256, format, filterMode, wrapMode; public int slot, bytes, width, height, mipCount, anisoLevel;
            public bool uploadRawExactlyEqual, sourceGpuRawExactlyEqual, producerReferenceIdentical; public string route, sourceGpuRaw, sourceGpuRawSha256; public int instanceId, producerInstanceId, producerEvent, producerSlot;
        }
        [Serializable] sealed class Comparison
        {
            public int slot, width, height, components, mismatchedRawBytes, mismatchedRawTexels, failedComponents, nonfiniteComponents, readbackWidth, readbackHeight, readbackLayerDataSize;
            public int targetInstanceId, readbackSourceInstanceId; public bool readbackViaGpuSnapshot; public string name, format, expectedRawSha256, actualRaw, actualRawSha256, actualDecoded, actualDecodedSha256, xorRaw, componentCsv;
            public bool passed, rawExactlyEqual, readbackDone, readbackError, negativeControlsPassed;
            public double maximumAbsoluteError;
        }
        [Serializable] sealed class Observation
        {
            public string name, kernel, error; public int @event, dispatchX, dispatchY, dispatchZ;
            public bool passed, originalEvidenceVerified, seedSameRenderTexture, seedGpuRawExactlyEqual, seedRgbPreservedRawExactly, sceneSameExternalTexture; public int seedInstanceId, seedProducerInstanceId, alphaChangedTexels; public string seedBeforeDispatchRaw, seedBeforeDispatchSha256;
            public List<BindingObservation> constants = new List<BindingObservation>(), textures = new List<BindingObservation>();
            public List<Comparison> outputs = new List<Comparison>();
        }
        [Serializable] sealed class Calibration
        {
            public string format, raw, sha256; public int failures, width = 13, height = 9; public bool passed;
        }

        [Serializable] sealed class Result
        {
            public string schema="endfield-native-dof-graph107117-checks-v1", startedUtc, completedUtc, unity, api, device, colorSpace, manifest, manifestSha256, output, error;
            public string rowOrder="x-fast-y0-first-no-transform";
            public string boundary="Six explicitly controlled production Graph.Record107-117 continuous Unity GPU chains, each recorded once and executed as one CommandBuffer. Diagnostic observer only appends exact GPU copies; runtime Graph owns14 textures and performs no image upload or readback. Downstream binds actual producer RenderTexture objects;114 mutates the same112 UAV;117 reuses108 external scene. No CPU output re-upload. External depth/motion stand-ins and synthetic history remain controls, not captured game pixels or original live sampler descriptors; scene/game-frame acceptance remains separate.";
            public bool passed, calibrationPassed, originalEvidenceVerified, packageComputesUnchanged, continuousGpuPropagation, productionGraphUnchanged, copyCalibrationPassed, invalidRecordsEmitNoCommands = true;
            public float absoluteTolerance=AbsoluteTolerance, relativeTolerance=RelativeTolerance;
            public int graphRecordCalls, graphDisposals, ownedGraphTexturesVerified, diagnosticSnapshotCopies, negativeRecordCases, finalExternalReadbacks, copyCalibrationComponents; public string copyCalibrationSourceRaw, copyCalibrationFirstTargetRaw, copyCalibrationSecondTargetRaw, copyCalibrationSha256;
            public int formalDispatches, calibrationDispatches, packedUploadDispatches, verifiedUploads, verifiedBindings, propagatedSrvBindings, reusedExternalSceneBindings, sameUavSeedAliases, completedChains, outputs, rawOutputBytes, decodedComponents;
            public List<Calibration> calibrations=new List<Calibration>(); public List<Observation> cases=new List<Observation>();
            public List<string> compilerMessages=new List<string>(); public List<FileId> packageComputes=new List<FileId>();
        }
        static Result result; static string output; static ComputeShader transport;
        [MenuItem("HoShader/Endfield/Validate production native DoF Graph.Record107117")]
        public static void Run()
        {
            result=new Result { startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,api=SystemInfo.graphicsDeviceType.ToString(),device=SystemInfo.graphicsDeviceName,colorSpace=QualitySettings.activeColorSpace.ToString() };
            output=null; string temporaryAssets=null; bool oldAsync=ShaderUtil.allowAsyncCompilation;
            try
            {
                string[] args=Environment.GetCommandLineArgs(); result.manifest=Path.GetFullPath(Argument(args,"-endfieldNativeDoFGraphManifest"));
                string destination=Path.GetFullPath(Argument(args,"-endfieldNativeDoFGraphOutput")); Require(!Directory.Exists(destination)&&!File.Exists(destination),"Preserve previous outputs.");
                Directory.CreateDirectory(destination); output=destination;result.output=output;
                Require(BitConverter.IsLittleEndian&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require actual little-endian D3D11.");
                Require(QualitySettings.activeColorSpace==ColorSpace.Linear&&SystemInfo.supportsComputeShaders&&SystemInfo.supportsAsyncGPUReadback,"Require Linear compute/raw readback.");
                byte[] bytes=File.ReadAllBytes(result.manifest);result.manifestSha256=Hash(bytes);Save("fixture-manifest.json",bytes);
                var manifest=JsonUtility.FromJson<Manifest>(Encoding.UTF8.GetString(bytes));VerifyManifest(manifest);result.originalEvidenceVerified=true;
                ShaderUtil.allowAsyncCompilation=false;var computes=new ComputeShader[5];
                foreach(var module in manifest.modules)
                {
                    var compute=AssetDatabase.LoadAssetAtPath<ComputeShader>(module.asset);Require(compute!=null,"Frozen package compute missing.");
                    var info=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(AssetDatabase.GetAssetPath(compute));
                    Require(info!=null&&info.name=="com.hoshader.zmd-urp"&&SamePath(Path.Combine(info.resolvedPath,"Runtime/Shaders",Path.GetFileName(module.source.path)),module.source.path),"Must load pinned actual package assets.");
                    ReadHashed(module.source);ReadHashed(module.meta);CheckCompute(compute);computes[module.index]=compute;result.packageComputes.Add(module.source);
                }
                temporaryAssets=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeDoFGraphControls");Directory.CreateDirectory(temporaryAssets);
                string helper=temporaryAssets+"/Transport.compute";File.WriteAllText(helper,TransportSource);AssetDatabase.ImportAsset(helper,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
                transport=AssetDatabase.LoadAssetAtPath<ComputeShader>(helper);Require(transport!=null,"Transport import failed.");CheckCompute(transport);DecoderSelfCheck();Calibrate();
                result.calibrationPassed=result.calibrations.Count==4&&result.calibrations.All(c=>c.passed);Require(result.calibrationPassed,"Refuse formal comparisons without exact format markers.");
                CalibrateCopy(manifest.copyCalibration); Require(result.copyCalibrationPassed,"GPU diagnostic copy calibration failed.");
                foreach(string coverage in manifest.coverages) ObserveGraphChain(manifest.cases.Where(c=>c.coverage==coverage).OrderBy(c=>c.@event).ToArray(),computes);
                result.packageComputesUnchanged=manifest.modules.All(m=>Hash(File.ReadAllBytes(m.source.path))==m.source.sha256&&Hash(File.ReadAllBytes(m.meta.path))==m.meta.sha256);
                result.productionGraphUnchanged=Hash(File.ReadAllBytes(manifest.productionGraph.path))==manifest.productionGraph.sha256&&Hash(File.ReadAllBytes(manifest.productionGraphMeta.path))==manifest.productionGraphMeta.sha256;
                result.continuousGpuPropagation=result.propagatedSrvBindings==120&&result.sameUavSeedAliases==6&&result.reusedExternalSceneBindings==6;
                result.passed=result.calibrationPassed&&result.originalEvidenceVerified&&result.packageComputesUnchanged&&result.continuousGpuPropagation
                    &&result.formalDispatches==66&&result.verifiedUploads==36&&result.packedUploadDispatches==12&&result.verifiedBindings==162&&result.calibrationDispatches==4
                    &&result.graphRecordCalls==6&&result.graphDisposals==6&&result.ownedGraphTexturesVerified==84&&result.diagnosticSnapshotCopies==168&&result.negativeRecordCases==24&&result.invalidRecordsEmitNoCommands&&result.finalExternalReadbacks==36&&result.copyCalibrationPassed&&result.copyCalibrationComponents==66820&&result.productionGraphUnchanged
                    &&result.completedChains==6&&result.cases.Count==66&&result.cases.All(c=>c.passed)&&result.outputs==90&&result.rawOutputBytes==2119680&&result.decodedComponents==1207296;
            }
            catch(Exception error){result.error=error.ToString();result.passed=false;Debug.LogException(error);}
            finally
            {
                transport=null;if(temporaryAssets!=null)AssetDatabase.DeleteAsset(temporaryAssets);ShaderUtil.allowAsyncCompilation=oldAsync;result.completedUtc=DateTime.UtcNow.ToString("O");
                if(output!=null)File.WriteAllText(Path.Combine(output,"native-dof-graph-checks.json"),JsonUtility.ToJson(result,true));Debug.Log(JsonUtility.ToJson(result,true));if(Application.isBatchMode)EditorApplication.Exit(result.passed?0:1);
            }
        }
        static void VerifyManifest(Manifest m)
        {
            Require(m!=null&&m.schema=="endfield-native-dof-graph107117-unity-controls-v1"&&!m.originalGameFrame&&!m.originalLiveSamplerStateKnown&&m.rawMustMatch
                &&m.absoluteTolerance==AbsoluteTolerance&&m.relativeTolerance==RelativeTolerance&&m.rowOrder=="x-fast-y0-first-no-transform","Continuous checkpoint contract changed.");
            foreach(var id in new[]{m.preparedGraph,m.productionGraph,m.preparedGraphMeta,m.productionGraphMeta,m.fullChainManifest,m.fullChainActualReport,m.fullChainActualAudit,m.copyCalibration})ReadHashed(id);
            Require(SameBytes(m.preparedGraph,m.productionGraph)&&SameBytes(m.preparedGraphMeta,m.productionGraphMeta),"Actual runtime graph differs from prepared source/meta.");
            Require(m.fullChainManifest.sha256=="79F54BB7E5C7301E9069E5F4F4A1EF63120CA03E815F02C72FDEFCBE1E2B0480"&&m.fullChainActualReport.sha256=="0ECFA535642D70E33F8CF886A76C7F66D13CC74BFC1FA775E75C3D2606C9AB77"&&m.fullChainActualAudit.sha256=="423024CE47242112CEAEBCC4CFC4037DB3783E7EBE02BD2FBF0AE3DBAC6574F9","Frozen actual continuous checker evidence changed.");
            Require(JsonUtility.FromJson<PriorCheckpoint>(Encoding.UTF8.GetString(ReadHashed(m.fullChainActualReport))).passed&&JsonUtility.FromJson<PriorCheckpoint>(Encoding.UTF8.GetString(ReadHashed(m.fullChainActualAudit))).passed,"Prior continuous GPU acceptance is required.");
            Require(m.modules?.Length==5&&m.modules.Select(v=>v.index).OrderBy(v=>v).SequenceEqual(new[]{0,1,2,3,4})&&m.canonicalManifests?.Length==5
                &&m.priorActualUnityReports?.Length==5&&m.priorActualUnityAudits?.Length==5,"Require five prior accepted module checkpoints.");
            foreach(var id in m.canonicalManifests.Concat(m.priorActualUnityReports).Concat(m.priorActualUnityAudits).Concat(m.frozenEvidence))ReadHashed(id);
            ReadHashed(m.captureBindingAudit);ReadHashed(m.productionChecker);ReadHashed(m.preparedChecker);Require(SameBytes(m.productionChecker,m.preparedChecker),"Actual checker differs from prepared source.");
            for(int n=0;n<5;n++)
            {
                Require(m.modules[n].index==n&&m.modules[n].source.sha256==ModuleShaders[n],"Actual package source identity changed.");
                ReadHashed(m.modules[n].source);ReadHashed(m.modules[n].meta);
                Require(m.canonicalManifests[n].sha256==CanonicalManifests[n]&&m.priorActualUnityReports[n].sha256==ActualReports[n]&&m.priorActualUnityAudits[n].sha256==ActualAudits[n],"Prior canonical/actual evidence pin changed.");
                var actual=JsonUtility.FromJson<PriorCheckpoint>(Encoding.UTF8.GetString(ReadHashed(m.priorActualUnityReports[n])));
                var audit=JsonUtility.FromJson<PriorCheckpoint>(Encoding.UTF8.GetString(ReadHashed(m.priorActualUnityAudits[n])));Require(actual.passed&&audit.passed,"Prior actual module checkpoint not accepted.");
            }
            Require(m.coverages?.Length==6&&m.coverages.Distinct().Count()==6&&m.cases?.Length==66&&m.cases.Select(c=>c.name).Distinct().Count()==66,"Require exactly six11-stage controlled chains.");
            Require(m.cases.Sum(f=>f.outputs.Length)==90&&m.cases.Sum(f=>f.outputs.Sum(o=>o.expectedRaw.bytes))==2119680&&m.cases.Sum(f=>f.outputs.Sum(o=>o.expectedDecoded.bytes/4))==1207296,"Expected raw/component cardinality changed.");
            foreach(string coverage in m.coverages)
            {
                var chain=m.cases.Where(c=>c.coverage==coverage).OrderBy(c=>c.@event).ToArray();Require(chain.Select(c=>c.@event).SequenceEqual(Enumerable.Range(107,11)),"Missing/reordered stage.");
                foreach(var f in chain)
                {
                    Require(Safe(f.name)&&f.module==ModuleIndex(f.@event)&&f.kernel==Kernels[f.@event-107]&&f.shader.sha256==Programs[f.@event-107],"Kernel/module/original program changed.");
                    foreach(var input in f.textures)
                    {
                        string route=ExpectedRoute(f.@event,input.slot);Require(input.route==route,"Unrecognized texture route; no extra external inputs allowed.");
                        if(route.StartsWith("P:",StringComparison.Ordinal))
                        {
                            string[] words=route.Split(':');int e=int.Parse(words[1],CultureInfo.InvariantCulture),slot=int.Parse(words[2],CultureInfo.InvariantCulture);
                            Require(e<f.@event,"No future producer allowed.");var producer=chain.Single(c=>c.@event==e).outputs.Single(o=>o.slot==slot);
                            Require(Same(input,producer.expectedRaw)&&input.bytes==producer.expectedRaw.bytes&&input.format==producer.format&&input.width==producer.width&&input.height==producer.height&&!input.controlledFormatStandin,"Canonical producer pixels/format/extent changed.");
                        }
                        else if(route=="R:scene") Require(Same(input,chain.Single(c=>c.@event==108).textures.Single(t=>t.slot==0)),"117 scene differs from original108 input.");
                    }
                    foreach(var s in f.samplers)Require(f.textures.Single(t=>t.name==s.ownerTexture).samplerState==s.state,"Texture-owned sampler identity changed.");
                    if(f.@event==114)
                    {
                        var p=chain.Single(c=>c.@event==112).outputs.Single(o=>o.slot==0);Require(f.seed!=null&&Same(f.seed,p.expectedRaw)&&f.seed.format==Half&&f.outputs.Single().initialization=="RawPayload"&&Same(f.outputs.Single().rawPayload,p.expectedRaw),"114 must use same-frame112 seed.");
                    }
                    VerifyOriginal(f);
                }
                Require(chain.Sum(c=>c.textures.Length)==27,"SRV binding cardinality changed.");
            }
        }
        [Serializable] sealed class PriorCheckpoint { public bool passed = false; }
        static bool SameBytes(FileId a,FileId b)=>ReadHashed(a).SequenceEqual(ReadHashed(b));
        static int ModuleIndex(int e)=>e<=110?0:e==111?1:e<=113?2:e==114?3:4;
        static string Key(int e,int slot)=>e.ToString(CultureInfo.InvariantCulture)+":"+slot.ToString(CultureInfo.InvariantCulture);

        sealed class Snapshot { public TextureFile input; public Graph.Binding binding; public RenderTexture texture; public BindingObservation observation; }
        static Graph.Inputs CloneInputs(Graph.Inputs x)=>new Graph.Inputs{depth=x.depth,waterDepth=x.waterDepth,scene=x.scene,motion=x.motion,previousDownScene=x.previousDownScene,previousDownCoC=x.previousDownCoC};
        static void RejectInvalidRecords(Graph graph,Graph.Inputs inputs)
        {
            var invalid=new[]{CloneInputs(inputs),CloneInputs(inputs),CloneInputs(inputs),CloneInputs(inputs)};
            invalid[0].scene=null;invalid[1].previousDownScene=null;invalid[2].scene=graph.Output;invalid[3].scene=inputs.previousDownScene;
            foreach(var wrong in invalid)using(var command=new CommandBuffer{name="Reject invalid DoF inputs before recording"})
            {
                int before=command.sizeInBytes;bool rejected=false,callback=false;
                try{graph.Record(command,wrong,(c,e)=>callback=true);}catch(ArgumentException){rejected=true;}
                bool clean=rejected&&!callback&&command.sizeInBytes==before&&graph.RecordCount==0&&graph.LastBindingCount==0&&graph.LastDispatchCount==0;
                result.invalidRecordsEmitNoCommands&=clean;Require(clean,"Invalid source/history/dimensions/alias must emit no GPU command.");result.negativeRecordCases++;
            }
        }
        static void CalibrateCopy(FileId fixture)
        {
            byte[] raw=ReadHashed(fixture);Require(raw.Length==257*65*8,"Retain all finite-half copy calibration payload.");Texture2D source=null;RenderTexture first=null,second=null;
            try
            {
                source=new Texture2D(257,65,Format(Half),TextureCreationFlags.None){hideFlags=HideFlags.HideAndDontSave};source.LoadRawTextureData(raw);source.Apply(false,false);
                first=Target(257,65,Half);second=Target(257,65,Half);
                using(var commands=new CommandBuffer{name="Exact finite-half diagnostic GPU copy calibration"}){commands.CopyTexture(source,first);commands.CopyTexture(first,second);Graphics.ExecuteCommandBuffer(commands);}
                byte[] a=Readback(source,null),b=Readback(first,null),c=Readback(second,null);
                result.copyCalibrationSourceRaw=Save("copy-calibration-source.raw",a);result.copyCalibrationFirstTargetRaw=Save("copy-calibration-first-target.raw",b);result.copyCalibrationSecondTargetRaw=Save("copy-calibration-second-target.raw",c);result.copyCalibrationSha256=Hash(raw);
                result.copyCalibrationComponents=raw.Length/2;var patterns=new HashSet<ushort>();for(int n=0;n<raw.Length;n+=2)patterns.Add(BitConverter.ToUInt16(raw,n));
                result.copyCalibrationPassed=raw.SequenceEqual(a)&&raw.SequenceEqual(b)&&raw.SequenceEqual(c)&&patterns.Count==63488&&Decode(raw,Half).All(float.IsFinite);
            }
            finally{Release(source);Release(first);Release(second);}
        }
        static Graph.ExternalRole Role(string route)
        {
            switch(route.Substring(2))
            {case "depth":return Graph.ExternalRole.Depth;case "waterDepth":return Graph.ExternalRole.WaterDepth;case "scene":return Graph.ExternalRole.Scene;case "motion":return Graph.ExternalRole.Motion;case "priorSceneSynthetic":return Graph.ExternalRole.PreviousDownScene;case "priorCoCSynthetic":return Graph.ExternalRole.PreviousDownCoC;default:throw new InvalidDataException("Unknown explicit external role.");}
        }
        static void ObserveGraphChain(Fixture[] chain,ComputeShader[] computes)
        {
            var rows=chain.ToDictionary(f=>f.@event,f=>new Observation{name=f.name,kernel=f.kernel,@event=f.@event,dispatchX=f.dispatch.x,dispatchY=f.dispatch.y,dispatchZ=f.dispatch.z,originalEvidenceVerified=true});foreach(var f in chain)result.cases.Add(rows[f.@event]);
            var externals=new Dictionary<Graph.ExternalRole,Texture>();var externalFiles=new Dictionary<Graph.ExternalRole,TextureFile>();var snapshots=new Dictionary<string,Snapshot>();var readbacks=new Dictionary<string,byte[]>();var ownedSnapshots=new List<RenderTexture>();Graph graph=null;RenderTexture output112Snapshot=null;bool complete=false;
            try
            {
                foreach(var f in chain)foreach(var t in f.textures.Where(t=>t.route.StartsWith("E:",StringComparison.Ordinal)))
                {var role=Role(t.route);Require(!externals.ContainsKey(role),"Upload each explicit external role only once.");externals.Add(role,Upload(t,ReadHashed(t)));externalFiles.Add(role,t);}
                var inputs=new Graph.Inputs{depth=externals[Graph.ExternalRole.Depth],waterDepth=externals[Graph.ExternalRole.WaterDepth],scene=externals[Graph.ExternalRole.Scene],motion=externals[Graph.ExternalRole.Motion],previousDownScene=externals[Graph.ExternalRole.PreviousDownScene],previousDownCoC=externals[Graph.ExternalRole.PreviousDownCoC]};
                var stages=chain.Select(f=>new Graph.Stage{observedEvent=f.@event,width=f.outputs[0].width,height=f.outputs[0].height,dispatchX=f.dispatch.x,dispatchY=f.dispatch.y,dispatchZ=f.dispatch.z,constant0=ReadHashed(f.constants.Single(c=>c.slot==0)),constant1=f.constants.Any(c=>c.slot==1)?ReadHashed(f.constants.Single(c=>c.slot==1)):null}).ToArray();
                var policy=chain[0].coverage.EndsWith("-s0PointClamp",StringComparison.Ordinal)?Graph.SamplerPolicy.PointClamp:Graph.SamplerPolicy.LinearClamp;
                graph=new Graph(computes,stages,policy);Require(graph.OwnedTextureCount==14&&object.ReferenceEquals(graph.GetOutput(112),graph.GetOutput(114)),"Production graph must own14 unique targets and same112/114 UAV.");result.ownedGraphTexturesVerified+=14;
                var targetIds=chain.SelectMany(f=>f.outputs.Select(o=>graph.GetOutput(f.@event,o.slot).GetInstanceID())).ToArray();Require(targetIds.Distinct().Count()==14&&externals.Values.Select(t=>t.GetInstanceID()).Distinct().Count()==6&&targetIds.All(id=>externals.Values.All(t=>t.GetInstanceID()!=id)),"Graph/output/external ownership is not unique.");
                RejectInvalidRecords(graph,inputs);
                using(var commands=new CommandBuffer{name="Production native11-stage DoF graph with read-only GPU diagnostic snapshots"})
                {
                    graph.Record(commands,inputs,(command,e)=>
                    {
                        var fixture=chain.Single(f=>f.@event==e);var row=rows[e];
                        foreach(var binding in graph.LastBindings.Take(graph.LastBindingCount).Where(b=>b.ObservedEvent==e))
                        {
                            var t=fixture.textures.Single(v=>v.slot==binding.Slot);Require(t.route==ExpectedRoute(e,t.slot),"Frozen route changed.");Texture producer=null;
                            if(t.route.StartsWith("P:",StringComparison.Ordinal))
                            {
                                string[] words=t.route.Split(':');int pe=int.Parse(words[1],CultureInfo.InvariantCulture),ps=int.Parse(words[2],CultureInfo.InvariantCulture);producer=graph.GetOutput(pe,ps);
                                Require(binding.ProducerEvent==pe&&binding.ProducerSlot==ps&&binding.Role==Graph.ExternalRole.None&&object.ReferenceEquals(binding.Texture,producer),"Production Record did not bind actual producer output object.");result.propagatedSrvBindings++;
                            }
                            else
                            {
                                var role=Role(t.route);Require(binding.ProducerEvent==0&&binding.Role==role&&object.ReferenceEquals(binding.Texture,externals[role]),"Production Record replaced an external input.");
                                if(t.route=="R:scene"){producer=inputs.scene;row.sceneSameExternalTexture=object.ReferenceEquals(binding.Texture,inputs.scene);Require(row.sceneSameExternalTexture,"117 must reuse original108 scene object.");result.reusedExternalSceneBindings++;}
                            }
                            Texture texture=binding.Texture;Require(texture.width==t.width&&texture.height==t.height&&texture.graphicsFormat==Format(t.format),"Actual graph source changed format/extent.");
                            var copy=Target(t.width,t.height,t.format);ownedSnapshots.Add(copy);command.CopyTexture(texture,copy);result.diagnosticSnapshotCopies++;
                            var observation=new BindingObservation{name=t.name,slot=t.slot,route=t.route,sha256=t.sha256,bytes=t.bytes,width=texture.width,height=texture.height,format=texture.graphicsFormat.ToString(),mipCount=texture.mipmapCount,filterMode=texture.filterMode.ToString(),wrapMode=texture.wrapMode.ToString(),anisoLevel=texture.anisoLevel,
                                uploadRawExactlyEqual=t.route.StartsWith("E:",StringComparison.Ordinal),instanceId=texture.GetInstanceID(),producerInstanceId=producer==null?0:producer.GetInstanceID(),producerEvent=binding.ProducerEvent,producerSlot=binding.ProducerSlot,producerReferenceIdentical=producer!=null&&object.ReferenceEquals(texture,producer)};
                            row.textures.Add(observation);snapshots.Add(Key(e,t.slot),new Snapshot{input=t,binding=binding,texture=copy,observation=observation});
                        }
                        Require(row.textures.Count==fixture.textures.Length,"Production Record closed binding count differs.");
                        if(e==112){output112Snapshot=Target(fixture.outputs[0].width,fixture.outputs[0].height,Half);ownedSnapshots.Add(output112Snapshot);command.CopyTexture(graph.GetOutput(112),output112Snapshot);result.diagnosticSnapshotCopies++;}
                    });
                    Require(graph.RecordCount==1&&graph.LastDispatchCount==11&&graph.LastBindingCount==27,"Production Record dispatch/binding count differs.");result.graphRecordCalls++;result.formalDispatches+=graph.LastDispatchCount;
                    Graphics.ExecuteCommandBuffer(commands);
                }
                foreach(var f in chain)
                {
                    var row=rows[f.@event];
                    foreach(var t in f.textures)
                    {
                        var snapshot=snapshots[Key(f.@event,t.slot)];byte[] raw=Readback(snapshot.texture,null);var observation=snapshot.observation;
                        observation.sourceGpuRaw=Save(f.name+"-t"+t.slot+"-bound.raw",raw);observation.sourceGpuRawSha256=Hash(raw);observation.sourceGpuRawExactlyEqual=raw.SequenceEqual(ReadHashed(t));Require(observation.sourceGpuRawExactlyEqual,"Actual graph GPU binding pixels differ from canonical input.");readbacks.Add(Key(f.@event,t.slot),raw);result.verifiedBindings++;
                    }
                    foreach(var cb in f.constants)row.constants.Add(new BindingObservation{name=cb.name,slot=cb.slot,sha256=cb.sha256,bytes=cb.bytes});
                    foreach(var item in f.outputs)
                    {
                        var actual=graph.GetOutput(f.@event,item.slot);var source=f.@event==112?output112Snapshot:actual;var comparison=Compare(f.name,item,source);comparison.targetInstanceId=actual.GetInstanceID();comparison.readbackSourceInstanceId=source.GetInstanceID();comparison.readbackViaGpuSnapshot=f.@event==112;
                        row.outputs.Add(comparison);Require(comparison.passed,"Production Graph.Record output raw differs from original DXBC.");result.outputs++;result.rawOutputBytes+=item.expectedRaw.bytes;result.decodedComponents+=item.expectedDecoded.bytes/4;
                    }
                    if(f.@event==114)
                    {
                        byte[] before=readbacks[Key(113,0)],after=File.ReadAllBytes(row.outputs.Single().actualRaw);row.seedBeforeDispatchRaw=rows[113].textures.Single().sourceGpuRaw;row.seedBeforeDispatchSha256=Hash(before);row.seedGpuRawExactlyEqual=before.SequenceEqual(ReadHashed(f.seed));
                        row.seedSameRenderTexture=object.ReferenceEquals(graph.GetOutput(112),graph.GetOutput(114));row.seedInstanceId=graph.GetOutput(114).GetInstanceID();row.seedProducerInstanceId=graph.GetOutput(112).GetInstanceID();row.seedRgbPreservedRawExactly=true;
                        for(int pixel=0;pixel<after.Length/8;pixel++){for(int b=0;b<6;b++)if(after[pixel*8+b]!=before[pixel*8+b])row.seedRgbPreservedRawExactly=false;if(after[pixel*8+6]!=before[pixel*8+6]||after[pixel*8+7]!=before[pixel*8+7])row.alphaChangedTexels++;}
                        Require(row.seedGpuRawExactlyEqual&&row.seedSameRenderTexture&&row.seedRgbPreservedRawExactly,"Production114 must preserve actual112 same-UAV RGB.");result.sameUavSeedAliases++;
                    }
                    row.passed=row.outputs.Count==f.outputs.Length&&row.outputs.All(c=>c.passed)&&row.textures.All(t=>t.sourceGpuRawExactlyEqual);
                }
                foreach(var role in externals.Keys)
                {
                    byte[] raw=Readback(externals[role],null);Require(raw.SequenceEqual(ReadHashed(externalFiles[role])),"Production graph modified caller-owned source pixels.");Save(chain[0].coverage+"-external-final-"+role+".raw",raw);result.finalExternalReadbacks++;
                }
                complete=chain.All(f=>rows[f.@event].passed);if(complete)result.completedChains++;
            }
            catch(Exception error){foreach(var row in rows.Values.Where(r=>!r.passed)){row.error=error.ToString();row.passed=false;}Debug.LogException(error);}
            finally
            {
                if(graph!=null){graph.Dispose();if(graph.IsDisposed&&graph.OwnedTextureCount==0&&graph.Output==null)result.graphDisposals++;}
                foreach(var texture in ownedSnapshots)Release(texture);foreach(var texture in externals.Values)Release(texture);
                foreach(var f in chain)File.WriteAllText(Path.Combine(output,f.name+"-comparison.json"),JsonUtility.ToJson(rows[f.@event],true));
            }
        }
        static readonly string[] ModuleShaders = { "C43200DA7EB8D5EFB5FD2E65987224AB7066850002D843158A53B24D6D2849C8", "4ABB6A4F23C15204E27BBE31E734C45F3BA57F215DCA9371D7FC5B5866DC8460", "69A1835B36BA56E12603D41DC852F2B60473B4EDF5362B1615D06E6E131EB26E", "C26153BE8BD329552470C03F77E4865BBC642D7AD40335F5FFF068C4EAE82E56", "55C17FAE36090E9932998606B12E7A599450698B898CE3C1A6A56B9DAFE4B5CD" };
        static readonly string[] CanonicalManifests = { "DBBBEDF9C8942AA4CD4011B2AD607FAA2B3F56264F31D8E600A69DE2093B6136", "CA473E70D715E3A0E90458A76BD56549C6D2CAA594896618BCBDE139DF6BC1D5", "2A6BD2AF20B56478422993DE16D01B999709276827166860528AA9DA9F1205CB", "E997FA556017123947651C3526D30F189923ABCE613B13EFD3EEDD0CD5D48BB0", "9028BA03CB78CE05E1581FD189F3A706E638C09E8E99E9273CD51BF25D7FAF10" };
        static readonly string[] ActualReports = { "6223489D740E8B2D1CFCD5A51BBC9599C28DBCD6A59AF538B402A64A8AE53EFC", "59B655B4599B6BD49145481210ABB6DF32A690B1F178FB5B7C895CEFE34BC46E", "93499BAA541B4F5A9303C9970401CD4DB8E6B2993C2EA40FBC0F24C03A75972B", "C8D380EAD627069BA2A6B4A998B13E586BC7D564400F16068742FDE40D97386F", "A6D743B48D6ED84C3B535242B672821133F27B9D38677240DF00BE03B139A0ED" };
        static readonly string[] ActualAudits = { "B46C31A09AD98ED4AFF41EBB46C276FF17CADEA2E8D7CF350A7D784A3C4C5EFD", "405ADDF6F774202F88353C66528FDC401CA34796AE6AA0727ECA3FBD835388D1", "4985FADDE36B31C477944C8F89CF36AF729F7227D551FCE2B954CB88E1B75A45", "A69F7FB682F266EE0F63805E8E9313A43EF7717A54345C82FC2417320FECC7BF", "3EB44BB47541D0B6040AC634FCF015A5419979296F33886808010639243A7D21" };
        static string ExpectedRoute(int e,int slot) => (e,slot) switch
        {
            (107,0) => "E:depth",
            (107,1) => "E:waterDepth",
            (108,0) => "E:scene",
            (108,1) => "E:motion",
            (108,2) => "E:priorSceneSynthetic",
            (108,3) => "P:107:0",
            (108,4) => "E:priorCoCSynthetic",
            (109,0) => "P:108:0",
            (110,0) => "P:109:0",
            (111,0) => "P:108:0",
            (111,1) => "P:110:0",
            (111,2) => "P:108:1",
            (112,0) => "P:110:0",
            (112,1) => "P:111:0",
            (112,2) => "P:111:1",
            (112,3) => "P:111:2",
            (113,0) => "P:112:0",
            (114,0) => "P:113:0",
            (115,0) => "P:108:0",
            (115,1) => "P:108:1",
            (116,0) => "P:108:0",
            (116,1) => "P:115:0",
            (116,2) => "P:115:1",
            (117,0) => "R:scene",
            (117,1) => "P:107:0",
            (117,2) => "P:114:0",
            (117,3) => "P:116:0",
            _ => throw new InvalidDataException("Unrecognized event/SRV binding.")
        };
        static void VerifyOriginal(Fixture f)
        {
            int index = Array.IndexOf(Kernels, f.kernel); Require(index >= 0 && f.@event == index + 107 && f.shader.sha256 == Programs[index], "Wrong original DoF program.");
            Require(f.threadGroup != null && f.threadGroup.SequenceEqual(new[] { 8, 8, 1 }) && f.dispatch.x > 0 && f.dispatch.y > 0 && f.dispatch.z == 1, "Invalid fixed-group dispatch.");
            ReadHashed(f.shader); var input = JsonUtility.FromJson<Input>(Encoding.UTF8.GetString(ReadHashed(f.originalInput)));
            var r = JsonUtility.FromJson<OriginalReport>(Encoding.UTF8.GetString(ReadHashed(f.originalReport)));
            Require(input.schema == (f.@event==114 ? "endfield-native-compute-input-seeded-v2" : "endfield-native-compute-input-v1") && Same(input.shader, f.shader) && SameDispatch(input.dispatch, f.dispatch), "Original input identity mismatch.");
            Require(r.executionIdentity == "CallerIdentifiedOriginalDXBCWithSHA256" && r.schema == (f.@event==114 ? "endfield-native-compute-replay-seeded-v2" : "endfield-native-compute-replay-v1") && r.passed && r.executionSucceeded && r.originalComputeShaderUnchanged && !r.shaderBytesModified
                && !r.capturedGameTexturePayloads && !r.originalLiveSamplerStateKnown && r.allOutputsFinite && r.gpuCreated && r.driverType == "Hardware"
                && r.dispatchCount == 1 && Same(r.shader, f.shader) && SamePath(r.input, f.originalInput.path) && r.inputSha256 == f.originalInput.sha256
                && SameDispatch(r.dispatch, f.dispatch) && r.reflection.bindingSource == "SHEXDeclarationsViaD3DDisassemble"
                && r.reflection.threadsX == 8 && r.reflection.threadsY == 8 && r.reflection.threadsZ == 1, "Original oracle report is not unchanged-DXBC hardware evidence.");
            if(f.@event==114)Require(r.seededUavCount==1&&r.seededUavPredispatchReadbacksPassed&&Same(input.outputs.Single().rawPayload,f.seed),"Original114 must retain verified RawPayload seed evidence.");
            Require(input.constants.Length == f.constants.Length && r.actualConstantBuffers.Length == f.constants.Length
                && input.textures.Length == f.textures.Length && r.actualSrvTextures.Length == f.textures.Length
                && input.outputs.Length == f.outputs.Length && r.outputs.Length == f.outputs.Length && r.actualUavOutputs.Length == f.outputs.Length
                && input.samplers.Length == f.samplers.Length && r.actualSamplers.Length == f.samplers.Length, "Original closed binding counts changed.");
            foreach (var cb in f.constants)
            {
                var original = input.constants.Single(v => v.slot == cb.slot); var actual = r.actualConstantBuffers.Single(v => v.slot == cb.slot);
                byte[] raw = ReadHashed(cb), captured = ReadHashed(cb.capturedSource), expected = captured.Take(raw.Length).ToArray();
                Require(Same(original, cb) && actual.sha256 == cb.sha256 && actual.bytes == raw.Length && actual.byteWidth == raw.Length
                    && cb.name == "CB" + cb.slot + "UBO" && raw.Length > 0 && raw.Length % 16 == 0, "Original raw CB/physical slot mismatch.");
                foreach (var modification in cb.modifications)
                {
                    Require(modification.byteOffset >= 0 && modification.byteOffset + 16 <= expected.Length && modification.controlledBits.Length == 4 && modification.originalBits.Length == 4, "Invalid explicit CB adaptation.");
                    for (int k = 0; k < 4; k++)
                    {
                        Require(BitConverter.ToUInt32(expected, modification.byteOffset + k * 4) == modification.originalBits[k], "Captured CB before-bits changed.");
                        Buffer.BlockCopy(BitConverter.GetBytes(modification.controlledBits[k]), 0, expected, modification.byteOffset + k * 4, 4);
                    }
                }
                Require(expected.SequenceEqual(raw), "Controlled CB differs outside the declared adaptations.");
            }
            foreach (var t in f.textures)
            {
                var i = input.textures.Single(v => v.slot == t.slot); var a = r.actualSrvTextures.Single(v => v.slot == t.slot);
                Require(Same(i, t) && i.format == t.format && i.width == t.width && i.height == t.height && i.rowPitch == t.rowPitch
                    && a.sha256 == t.sha256 && a.uploadRowPitch == t.rowPitch && a.bytes == t.bytes && SameResource(a.resource, t.width, t.height, t.format), "Original SRV pixels/format/extent changed.");
                ReadHashed(t);
            }
            foreach (var s in f.samplers)
            {
                var i = input.samplers.Single(v => v.slot == s.slot); var a = r.actualSamplers.Single(v => v.slot == s.slot);
                Require(i.state == s.state && a.state == s.state && !a.originalLiveStateKnown && a.addressU == "Clamp" && a.addressV == "Clamp" && a.addressW == "Clamp"
                    && a.filter == (s.state == "PointClamp" ? "MinMagMipPoint" : s.state == "LinearClamp" ? "MinMagMipLinear" : "unsupported"), "Original controlled sampler descriptor changed.");
                Require(f.textures.Single(t => t.name == s.ownerTexture).samplerState == s.state, "Unity texture-owned sampler transport does not match the oracle policy.");
            }
            foreach (var o in f.outputs)
            {
                var i = input.outputs.Single(v => v.slot == o.slot); var a = r.actualUavOutputs.Single(v => v.slot == o.slot); var e = r.outputs.Single(v => v.slot == o.slot);
                Require(i.format == o.format && i.width == o.width && i.height == o.height && i.initialization == o.initialization
                    && a.initialization == o.initialization && SameResource(a.resource, o.width, o.height, o.format)
                    && e.width == o.width && e.height == o.height && e.format == o.format && e.components == Components(o.format) && e.nonfiniteComponents == 0
                    && SamePath(e.rawPath, o.expectedRaw.path) && e.rawSha256 == o.expectedRaw.sha256
                    && SamePath(e.decodedPath, o.expectedDecoded.path) && e.decodedSha256 == o.expectedDecoded.sha256
                    && o.width == f.dispatch.x * 8 && o.height == f.dispatch.y * 8, "Original output/dispatch storage contract changed.");
                byte[] raw = ReadHashed(o.expectedRaw), diagnostic = ReadHashed(o.expectedDecoded);
                Require(raw.Length == o.width * o.height * Bpp(o.format) && diagnostic.SequenceEqual(FloatBytes(Decode(raw, o.format))), "Original decoded diagnostics disagree with raw storage bits.");
                if (f.coverage.StartsWith("localized-near-island", StringComparison.Ordinal))
                {
                    float[] storage = Decode(raw, o.format);
                    Require(storage.Distinct().Count() >= 3 && storage.All(float.IsFinite),
                        "Localized original controls must retain finite nonuniform spatial values; signed half coefficients and HDR values are allowed.");
                }
            }
        }

        static Comparison Compare(string fixture, Output expected, RenderTexture target)
        {
            var row = new Comparison { name = expected.name, slot = expected.slot, width = expected.width, height = expected.height, format = expected.format, components = Components(expected.format), expectedRawSha256 = expected.expectedRaw.sha256 };
            byte[] a = Readback(target, row), e = ReadHashed(expected.expectedRaw); Require(a.Length == e.Length, "Output raw extent changed.");
            string stem = fixture + "-u" + expected.slot; row.actualRaw = Save(stem + "-actual.raw", a); row.actualRawSha256 = Hash(a);
            var xor = new byte[a.Length]; for (int k = 0; k < a.Length; k++) { xor[k] = (byte)(a[k] ^ e[k]); if (xor[k] != 0) row.mismatchedRawBytes++; }
            for (int pixel = 0; pixel < expected.width * expected.height; pixel++) if (Enumerable.Range(0, Bpp(expected.format)).Any(k => xor[pixel * Bpp(expected.format) + k] != 0)) row.mismatchedRawTexels++;
            row.xorRaw = Save(stem + "-xor.raw", xor); row.rawExactlyEqual = row.mismatchedRawBytes == 0;
            float[] actual = Decode(a, expected.format), original = Decode(e, expected.format);
            byte[] decoded = FloatBytes(actual); row.actualDecoded = Save(stem + "-decoded-f32.raw", decoded); row.actualDecodedSha256 = Hash(decoded);
            var csv = new StringBuilder("x,y,channel,expected,actual,absoluteError,allowance,pass\n");
            for (int k = 0; k < actual.Length; k++)
            {
                bool finite = float.IsFinite(actual[k]) && float.IsFinite(original[k]); if (!finite) row.nonfiniteComponents++;
                double error = finite ? Math.Abs((double)actual[k] - original[k]) : double.MaxValue;
                double allowance = AbsoluteTolerance + RelativeTolerance * Math.Abs((double)original[k]); bool within = Within(actual[k], original[k]);
                if (!within) row.failedComponents++; row.maximumAbsoluteError = Math.Max(row.maximumAbsoluteError, error);
                csv.Append(k / row.components % row.width).Append(',').Append(k / row.components / row.width).Append(',').Append(k % row.components).Append(',')
                    .Append(Number(original[k])).Append(',').Append(Number(actual[k])).Append(',').Append(Number(error)).Append(',').Append(Number(allowance)).Append(',').Append(within ? "true\n" : "false\n");
            }
            row.componentCsv = Save(stem + "-components.csv", Encoding.UTF8.GetBytes(csv.ToString()));
            var changed = (byte[])e.Clone(); changed[0] ^= 1;
            row.negativeControlsPassed = !Within(float.NaN, original[0]) && !Within(original[0] + Math.Max(.001f, Math.Abs(original[0]) * .01f), original[0]) && !changed.SequenceEqual(e);
            row.passed = row.negativeControlsPassed && row.nonfiniteComponents == 0 && row.failedComponents == 0
                && row.rawExactlyEqual;
            return row;
        }

        static Texture Upload(TextureFile input, byte[] raw)
        {
            Require(raw.Length == input.width * input.height * Bpp(input.format) && input.rowPitch == input.width * Bpp(input.format), "Only explicit tight raw uploads are accepted.");
            Texture texture = null;
            try
            {
                if (input.format == Packed)
                {
                    var target = Target(input.width, input.height, input.format); texture = target;
                    var words = new uint[raw.Length / 4]; Buffer.BlockCopy(raw, 0, words, 0, raw.Length);
                    using (var buffer = new ComputeBuffer(words.Length, 4, ComputeBufferType.Structured))
                    {
                        buffer.SetData(words); int kernel = transport.FindKernel("UploadPackedR11"); transport.SetInts("_UploadSize", input.width, input.height);
                        transport.SetBuffer(kernel, "_PackedInput", buffer); transport.SetTexture(kernel, "_PackedUpload", target);
                        transport.Dispatch(kernel, (input.width + 7) / 8, (input.height + 7) / 8, 1); result.packedUploadDispatches++;
                    }
                }
                else
                {
                    var format = Format(input.format); Require(SystemInfo.IsFormatSupported(format, GraphicsFormatUsage.Sample), "Exact SRV format is unavailable.");
                    var native = new Texture2D(input.width, input.height, format, TextureCreationFlags.None) { hideFlags = HideFlags.HideAndDontSave }; texture = native;
                    native.LoadRawTextureData(raw); native.Apply(false, false);
                }
                texture.filterMode = input.samplerState == "PointClamp" ? FilterMode.Point : input.samplerState == "LinearClamp" ? FilterMode.Trilinear : throw new InvalidDataException("Unsupported explicit sampler policy.");
                texture.wrapMode = TextureWrapMode.Clamp; texture.anisoLevel = 0; texture.mipMapBias = 0;
                Require(texture.graphicsFormat == Format(input.format) && texture.mipmapCount == 1, "Texture format/mip substitution is forbidden.");
                byte[] readback = Readback(texture, null); Save("upload-" + result.verifiedUploads + "-" + input.sha256 + ".raw", readback);
                Require(raw.SequenceEqual(readback), "SRV upload changed storage bits/orientation; approximate decoded substitutes are forbidden."); result.verifiedUploads++;
                return texture;
            }
            catch { Release(texture); throw; }
        }

        static void Calibrate()
        {
            int kernel = transport.FindKernel("Calibrate");
            foreach (string format in new[] { Scalar, Packed, Half, Full })
            {
                var row = new Calibration { format = format }; result.calibrations.Add(row); RenderTexture target = null;
                try
                {
                    target = Target(13, 9, format); Initialize(target, "NaN"); transport.SetTexture(kernel, "_CalibrationOutput", target);
                    transport.Dispatch(kernel, 2, 2, 1); result.calibrationDispatches++;
                    byte[] raw = Readback(target, null); row.raw = Save("calibration-" + format + ".raw", raw); row.sha256 = Hash(raw);
                    float[] decoded = Decode(raw, format); int channels = Components(format);
                    for (int y = 0; y < 9; y++) for (int x = 0; x < 13; x++) for (int c = 0; c < channels; c++)
                    {
                        float expected = c == 0 ? x + 2 * y + 1 : c == 1 ? y + 1 : c == 2 ? x + 1 : 1;
                        if (BitConverter.SingleToInt32Bits(decoded[(y * 13 + x) * channels + c]) != BitConverter.SingleToInt32Bits(expected)) row.failures++;
                    }
                    row.passed = row.failures == 0;
                }
                finally { Release(target); }
            }
        }

        static RenderTexture Target(int width, int height, string format)
        {
            var graphics = Format(format); Require(SystemInfo.IsFormatSupported(graphics, GraphicsFormatUsage.LoadStore), "Exact UAV format unsupported.");
            var descriptor = new RenderTextureDescriptor(width, height) { graphicsFormat = graphics, depthBufferBits = 0, msaaSamples = 1,
                volumeDepth = 1, dimension = TextureDimension.Tex2D, enableRandomWrite = true, useMipMap = false, autoGenerateMips = false, mipCount = 1, sRGB = false };
            var texture = new RenderTexture(descriptor) { hideFlags = HideFlags.HideAndDontSave };
            try { Require(texture.Create() && texture.graphicsFormat == graphics && !texture.sRGB && texture.enableRandomWrite && texture.antiAliasing == 1, "Exact UAV creation failed."); return texture; }
            catch { Release(texture); throw; }
        }
        static void Initialize(RenderTexture target, string initialization)
        {
            Require(initialization == "NaN" || initialization == "Zero", "Explicit output initialization is mandatory.");
            using (var commands = new CommandBuffer { name = "Initialize controlled DoF UAV" })
            { commands.SetRenderTarget(target); commands.ClearRenderTarget(false, true, initialization == "Zero" ? Color.clear : new Color(float.NaN, float.NaN, float.NaN, float.NaN)); Graphics.ExecuteCommandBuffer(commands); }
        }
        static byte[] Readback(Texture texture, Comparison row)
        {
            var request = AsyncGPUReadback.Request(texture, 0); request.WaitForCompletion();
            if (row != null) { row.readbackDone = request.done; row.readbackError = request.hasError; row.readbackWidth = request.width; row.readbackHeight = request.height; row.readbackLayerDataSize = request.layerDataSize; }
            Require(request.done && !request.hasError && request.width == texture.width && request.height == texture.height && request.depth == 1 && request.layerCount == 1, "Raw async readback failed or changed dimensions.");
            byte[] raw = request.GetData<byte>(0).ToArray(); int size = texture.width * texture.height * (int)GraphicsFormatUtility.GetBlockSize(texture.graphicsFormat);
            Require(raw.Length == size && request.layerDataSize == size, "Raw readback changed extent/padding."); return raw;
        }
        static float[] Decode(byte[] raw, string format)
        {
            if (format == Full) { var values = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, values, 0, raw.Length); return values; }
            var decoded = new float[raw.Length / Bpp(format) * Components(format)];
            if (format == Scalar || format == Half)
            {
                for (int k = 0; k < decoded.Length; k++) { uint h = BitConverter.ToUInt16(raw, k * 2); decoded[k] = Float((h & 0x8000u) << 16 | HalfMagnitudeBits(h & 32767u, 10)); }
            }
            else for (int k = 0; k < raw.Length / 4; k++)
            {
                uint word = BitConverter.ToUInt32(raw, k * 4); decoded[k * 3] = Float(HalfMagnitudeBits(word & 2047, 6));
                decoded[k * 3 + 1] = Float(HalfMagnitudeBits((word >> 11) & 2047, 6)); decoded[k * 3 + 2] = Float(HalfMagnitudeBits((word >> 22) & 1023, 5));
            }
            return decoded;
        }
        static uint HalfMagnitudeBits(uint bits, int mantissaBits)
        {
            uint fraction = bits & ((1u << mantissaBits) - 1), exponent = bits >> mantissaBits;
            if (exponent == 31) return 0x7f800000u | (fraction << (23 - mantissaBits));
            if (exponent != 0) return ((exponent + 112) << 23) | (fraction << (23 - mantissaBits));
            if (fraction == 0) return 0; int unbiased = -14;
            while ((fraction & (1u << mantissaBits)) == 0) { fraction <<= 1; unbiased--; }
            return ((uint)(unbiased + 127) << 23) | ((fraction & ((1u << mantissaBits) - 1)) << (23 - mantissaBits));
        }
        static void DecoderSelfCheck()
        {
            Require(BitConverter.SingleToInt32Bits(Decode(new byte[] { 0, 128 }, Scalar)[0]) == int.MinValue && Decode(new byte[] { 1, 0 }, Scalar)[0] == (float)Math.Pow(2, -24)
                && Decode(new byte[] { 0, 60 }, Scalar)[0] == 1 && float.IsPositiveInfinity(Decode(new byte[] { 0, 124 }, Scalar)[0]) && float.IsNaN(Decode(new byte[] { 1, 124 }, Scalar)[0]), "Signed-zero/subnormal/normal/NaN half decoder check failed.");
        }
        static GraphicsFormat Format(string value) => value == Scalar ? GraphicsFormat.R16_SFloat : value == Packed ? GraphicsFormat.B10G11R11_UFloatPack32 : value == Half ? GraphicsFormat.R16G16B16A16_SFloat : value == Full ? GraphicsFormat.R32G32B32A32_SFloat : throw new InvalidDataException("Unsupported explicit format.");
        static int Bpp(string value) => value == Scalar ? 2 : value == Packed ? 4 : value == Half ? 8 : value == Full ? 16 : throw new InvalidDataException("Unsupported raw format.");
        static int Components(string value) => value == Scalar ? 1 : value == Packed ? 3 : 4;
        static float Float(uint bits) => BitConverter.Int32BitsToSingle(unchecked((int)bits));
        static bool Within(float a, float e) => float.IsFinite(a) && float.IsFinite(e) && Math.Abs((double)a - e) <= AbsoluteTolerance + RelativeTolerance * Math.Abs((double)e);
        static bool SameResource(Resource a, int width, int height, string format) => a != null && a.width == width && a.height == height && a.format == format && a.mipLevels == 1 && a.arraySize == 1 && a.samples == 1;
        static bool Same(FileId a, FileId b) => a != null && b != null && SamePath(a.path, b.path) && a.sha256 == b.sha256;
        static bool SamePath(string a, string b) => !string.IsNullOrWhiteSpace(a) && !string.IsNullOrWhiteSpace(b) && string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase);
        static bool SameDispatch(Dispatch a, Dispatch b) => a != null && b != null && a.x == b.x && a.y == b.y && a.z == b.z;
        static byte[] FloatBytes(float[] values) { var raw = new byte[values.Length * 4]; Buffer.BlockCopy(values, 0, raw, 0, raw.Length); return raw; }
        static void Release(Texture texture) { if (texture == null) return; if (texture is RenderTexture target) target.Release(); Object.DestroyImmediate(texture); }
        static void CheckCompute(ComputeShader shader) { var messages = ShaderUtil.GetComputeShaderMessages(shader); foreach (var m in messages) result.compilerMessages.Add(m.severity + ":" + m.file + ":" + m.line + ":" + m.message); Require(!messages.Any(m => m.severity.ToString() == "Error"), "Compute compilation failed."); }
        static string Argument(string[] args, string flag) { int at = Array.IndexOf(args, flag); Require(at >= 0 && at + 1 < args.Length, "Missing " + flag); return args[at + 1]; }
        static byte[] ReadHashed(FileId id) { Require(id != null && Path.IsPathRooted(id.path ?? "") && id.sha256?.Length == 64, "Missing absolute file/SHA256 identity."); byte[] raw = File.ReadAllBytes(id.path); Require(Hash(raw) == id.sha256 && (id.bytes == 0 || id.bytes == raw.Length), "Pinned input file changed: " + id.path); return raw; }
        static string Hash(byte[] raw) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-", ""); }
        static bool Safe(string name) => !string.IsNullOrWhiteSpace(name) && name == Path.GetFileName(name) && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        static string Save(string name, byte[] raw) { Require(Safe(name), "Unsafe diagnostic filename."); string path = Path.Combine(output, name); Require(!File.Exists(path), "Preserve diagnostic: " + path); File.WriteAllBytes(path, raw); return path; }
        static string Number(double value) => value.ToString("R", CultureInfo.InvariantCulture);
        static void Require(bool condition, string message) { if (!condition) throw new InvalidDataException(message); }

        const string TransportSource = @"// Independent transport only; no original DoF arithmetic.
#pragma kernel Calibrate
#pragma kernel UploadPackedR11
#pragma only_renderers d3d11
RWTexture2D<float4> _CalibrationOutput;
[numthreads(8,8,1)]
void Calibrate(uint3 id:SV_DispatchThreadID)
{
    if(id.x>=13 || id.y>=9) return;
    _CalibrationOutput[id.xy]=float4(id.x+2*id.y+1,id.y+1,id.x+1,1);
}
StructuredBuffer<uint> _PackedInput;
RWTexture2D<float3> _PackedUpload;
int2 _UploadSize;
float DecodePacked(uint value,uint mantissaBits)
{
    uint m=value&((1u<<mantissaBits)-1u),e=value>>mantissaBits;
    if(e==0u) return float(m)*asfloat((127u-14u-mantissaBits)<<23u);
    if(e==31u) return asfloat(0x7f800000u|(m<<(23u-mantissaBits)));
    return asfloat(((e+112u)<<23u)|(m<<(23u-mantissaBits)));
}
[numthreads(8,8,1)]
void UploadPackedR11(uint3 id:SV_DispatchThreadID)
{
    if(id.x>=uint(_UploadSize.x)||id.y>=uint(_UploadSize.y)) return;
    uint value=_PackedInput[id.y*uint(_UploadSize.x)+id.x];
    _PackedUpload[id.xy]=float3(DecodePacked(value&2047u,6u),DecodePacked((value>>11u)&2047u,6u),DecodePacked((value>>22u)&1023u,5u));
}";
    }
}

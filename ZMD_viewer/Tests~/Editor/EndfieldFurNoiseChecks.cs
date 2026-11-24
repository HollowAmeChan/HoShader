using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // Original-token GPU observations are the oracle. No CPU trigonometry.
    public static class EndfieldFurNoiseChecks
    {
        const string SourceHash = "871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9";
        const string SliceHash = "2b778fdfc1b59d91f5f586fbf618e78ad7491fad38f1dea86179e147af873ecd";
        const string InstructionHash = "987327a1c5ac429b7f1b85dc11006932a3205f8f89e2fb33d929f26397b41df2";
        const float Tolerance = 2e-6f;
        [Serializable] sealed class Observation
        {
            public string job, vertexSHA256, constantSHA256, fixtureCategory, layerFloat32Bits;
            public float layer, noise, direction;
            public float[] flow, rgba;
        }
        [Serializable] sealed class Audit
        {
            public string schema;
            public bool complete, passed, originalWholeShaderUnchanged;
            public int expectedCases, completedCases;
            public Observation[] observations;
        }
        [Serializable] sealed class Preparation
        {
            public string schema, sourcePS, sourcePS_SHA256, sliceShader, sliceSHA256, originalSliceSHA256;
            public bool prepared, originalWholeShaderUnchanged, copiedInstructionBytesIdentical;
            public int originalInstructionCount, originalSliceBytes, sourceByteStart, sourceByteEndExclusive;
            public Observation[] cases;
            public LayerProvenance sourceLayerProvenance;
        }
        [Serializable] sealed class Payload
        { public string path, sha256, scalarType; public int bytes, count, components; }
        [Serializable] sealed class Layer
        { public float value; public string float32Bits; public int vertexCount; }
        [Serializable] sealed class LayerProvenance
        {
            public HashedFile meshManifest;
            public string meshName, meshPathId, rendererPath;
            public int vertexCount, uvChannel, component;
            public Payload payload;
            public Layer[] layers;
        }
        [Serializable] sealed class Job { public string Output; }
        [Serializable] sealed class HashedFile { public string path, sha256; }
        [Serializable] sealed class Constant
        { public int Slot, bytes; public string Stage, sha256; }
        [Serializable] sealed class Target
        { public string path, sha256, format; public int width, height, nonfiniteComponents; }
        [Serializable] sealed class Replay
        {
            public string schema, inputSha256, adapter;
            public bool passed, varyingSignatureValidated;
            public int drawCount;
            public HashedFile pixelShader, vertexShader;
            public Constant[] constants;
            public Target[] renderTargets;
        }
        [Serializable] sealed class Row
        {
            public string name, jobSHA256, replayReportSHA256, oracleRawSHA256, fixtureCategory, layerFloat32Bits;
            public float layer, noise, direction, maxError, tolerance = Tolerance;
            public Vector4 actual, expected;
            public bool passed;
        }
        [Serializable] sealed class Report
        {
            public bool passed, shaderErrorsCheckedAfterEveryDraw = true;
            public bool originalWholeShaderUnchanged = false;
            public string graphicsApi, graphicsDevice, nativeAdapter, sourcePS = SourceHash;
            public string sourceInstructionSliceSHA256 = InstructionHash, controlledSliceSHA256 = SliceHash;
            public string fixtureSchema, fixtureInputSHA256, preparationSHA256;
            public string sourceMeshManifestSHA256, sourceUV1PayloadSHA256;
            public float maxError;
            public int drawCount, checkedPixels, expectedCases, sourceLayerCount, sourceLayerDraws, syntheticStressDraws;
            public string scope = "Production FurNoise functions versus same-device D3D11 observations of eight byte-identical source DXBC instructions, with controlled input/output MOVs and signatures. Uniform synthetic PS inputs; no CPU sin oracle. Not unchanged whole original PS, source varying producer, sampler, coverage, lighting, scene or final-frame parity.";
            public List<Row> rows = new List<Row>();
        }
        [Serializable] sealed class TTFixture
        { public float baseTT, noiseSampleR, cameraLightGate, noiseStrength, layer, normalLight, expectedTT, expectedNoL; }
        [Serializable] sealed class GateFixture
        { public float[] lightDirection, cameraBackward; public float expectedGate; }
        [Serializable] sealed class TTDocument
        { public string schema, sourcePS, sourcePS_SHA256; public bool passed; public TTFixture[] ttFixtures; public GateFixture[] gateFixtures; }
        [Serializable] sealed class TTRow
        { public string name; public Vector4 actual, expected; public float maxError; public bool passed; }
        [Serializable] sealed class TTReport
        {
            public bool passed;
            public string graphicsApi, fixtureSHA256;
            public int ttDraws, gateDraws;
            public float maxError;
            public string scope = "Production TT coefficient, final MAD/clamp and horizontal camera/light gate versus original-instruction CPU float32 arithmetic fixtures. Injected t14.R; no CPU sin. Not full Forward lighting, captured texture sampling or final-image parity.";
            public List<TTRow> rows = new List<TTRow>();
        }

        public static void RunBatch()
        {
            try { Run(); EndfieldFurNoiseForwardChecks.Run(); EndfieldFurMaterialProbe.Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }

        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Use the original Viewer D3D11 device.");
            Need(string.Equals(Path.GetFullPath(Application.dataPath).TrimEnd('/', '\\'),
                Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/', '\\'),
                StringComparison.OrdinalIgnoreCase), "Do not run FurNoise acceptance in a copied project.");
            string root = Environment.GetEnvironmentVariable("ENDFIELD_FUR_NOISE_FIXTURES");
            if (string.IsNullOrWhiteSpace(root)) root = "TestResults/FurNoiseNativeSlice";
            string auditPath = Path.Combine(root, "result-audit.json"), preparePath = Path.Combine(root, "prepare-report.json");
            var audit = JsonUtility.FromJson<Audit>(File.ReadAllText(auditPath));
            var preparation = JsonUtility.FromJson<Preparation>(File.ReadAllText(preparePath));
            Need(audit != null && audit.complete && audit.passed && !audit.originalWholeShaderUnchanged
                && audit.schema == "endfield-fur-noise-slice-result-audit-v1"
                && audit.expectedCases > 0 && audit.completedCases == audit.expectedCases
                && audit.observations?.Length == audit.expectedCases,
                "Require all audited native source-token observations.");
            Need(preparation != null && preparation.prepared && !preparation.originalWholeShaderUnchanged
                && preparation.schema == "endfield-fur-noise-native-token-slice-v1"
                && preparation.copiedInstructionBytesIdentical && preparation.originalInstructionCount == 8
                && preparation.originalSliceBytes == 248 && preparation.sourceByteStart == 19484
                && preparation.sourceByteEndExclusive == 19732 && preparation.cases?.Length == audit.expectedCases
                && preparation.originalSliceSHA256 == InstructionHash && preparation.sliceSHA256 == SliceHash
                && preparation.sourcePS_SHA256 == SourceHash && Hash(preparation.sourcePS) == SourceHash
                && Hash(preparation.sliceShader) == SliceHash, "The prepared source slice or original source identity changed.");
            LayerProvenance provenance = preparation.sourceLayerProvenance;
            Need(provenance != null && provenance.uvChannel == 1 && provenance.component == 0
                && provenance.vertexCount > 0 && provenance.layers?.Length == 20
                && provenance.meshManifest != null && EqualHash(Hash(provenance.meshManifest.path), provenance.meshManifest.sha256)
                && provenance.payload != null && provenance.payload.count == provenance.vertexCount
                && provenance.payload.components >= 1 && provenance.payload.bytes == provenance.payload.count * provenance.payload.components * 4
                && EqualHash(Hash(provenance.payload.path), provenance.payload.sha256),
                "Require hash-locked source Ardelia UV1 provenance, not reconstructed i/19 layer constants.");
            byte[] uv1 = File.ReadAllBytes(provenance.payload.path);
            Need(uv1.Length == provenance.payload.bytes, "Source UV1 byte count changed.");
            var layerCounts = new Dictionary<string, int>();
            for (int vertex = 0; vertex < provenance.vertexCount; vertex++)
            {
                string bits = Bits(BitConverter.ToSingle(uv1, vertex * provenance.payload.components * 4));
                layerCounts[bits] = layerCounts.TryGetValue(bits, out int count) ? count + 1 : 1;
            }
            Need(layerCounts.Count == provenance.layers.Length, "Source layer count differs from UV1 payload.");
            foreach (Layer layer in provenance.layers)
                Need(Bits(layer.value) == layer.float32Bits && layerCounts.TryGetValue(layer.float32Bits, out int count)
                    && count == layer.vertexCount, "Source layer bit pattern or vertex count changed.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/FurNoise");
            Need(shader != null && shader.isSupported, "Stage the FurNoise checks shader and production module.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            var target = new RenderTexture(4, 4, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear)
            { hideFlags = HideFlags.HideAndDontSave };
            var readback = new Texture2D(4, 4, TextureFormat.RGBAFloat, false, true)
            { hideFlags = HideFlags.HideAndDontSave };
            var command = new CommandBuffer { name = "Production FurNoise versus original-token GPU observations" };
            RenderTexture previousTarget = RenderTexture.active;
            bool previousSrgb = GL.sRGBWrite, previousAsync = ShaderUtil.allowAsyncCompilation;
            var report = new Report { graphicsApi = SystemInfo.graphicsDeviceType.ToString(),
                graphicsDevice = SystemInfo.graphicsDeviceName, fixtureSchema = audit.schema,
                fixtureInputSHA256 = Hash(auditPath), preparationSHA256 = Hash(preparePath), expectedCases = audit.expectedCases,
                sourceLayerCount = provenance.layers.Length, sourceMeshManifestSHA256 = provenance.meshManifest.sha256,
                sourceUV1PayloadSHA256 = provenance.payload.sha256 };
            var sourceLayersDrawn = new HashSet<string>();
            try
            {
                GL.sRGBWrite = false; ShaderUtil.allowAsyncCompilation = false;
                ShaderUtil.CompilePass(material, 0, true); CheckShader(); target.Create();
                for (int index = 0; index < audit.observations.Length; index++)
                {
                    Observation f = audit.observations[index], prepared = preparation.cases[index];
                    Need(f.job == prepared.job && f.vertexSHA256 == prepared.vertexSHA256
                        && f.constantSHA256 == prepared.constantSHA256 && f.layer == prepared.layer
                        && f.fixtureCategory == prepared.fixtureCategory && f.layerFloat32Bits == prepared.layerFloat32Bits
                        && Bits(f.layer) == f.layerFloat32Bits
                        && f.noise == prepared.noise && f.direction == prepared.direction
                        && f.flow?.Length == 2 && f.rgba?.Length == 4
                        && f.flow[0] == prepared.flow[0] && f.flow[1] == prepared.flow[1], "Audit case differs from frozen preparation.");
                    if (f.fixtureCategory == "source-ardelia-uv1")
                    {
                        Need(layerCounts.ContainsKey(f.layerFloat32Bits), "A source-layer fixture does not occur in the real UV1 payload.");
                        sourceLayersDrawn.Add(f.layerFloat32Bits); report.sourceLayerDraws++;
                    }
                    else
                    {
                        Need(f.fixtureCategory == "synthetic-stress", "Unknown FurNoise fixture category.");
                        report.syntheticStressDraws++;
                    }
                    var job = JsonUtility.FromJson<Job>(File.ReadAllText(f.job));
                    string replayPath = Path.Combine(job.Output, "replay-report.json");
                    var replay = JsonUtility.FromJson<Replay>(File.ReadAllText(replayPath));
                    Need(replay != null && replay.schema == "endfield-native-dxbc-replay-v1" && replay.passed
                        && replay.varyingSignatureValidated && replay.drawCount == 1
                        && EqualHash(replay.inputSha256, Hash(f.job))
                        && EqualHash(replay.pixelShader.sha256, SliceHash) && Hash(replay.pixelShader.path) == SliceHash
                        && EqualHash(replay.vertexShader.sha256, f.vertexSHA256)
                        && EqualHash(Hash(replay.vertexShader.path), f.vertexSHA256)
                        && replay.constants?.Length == 1 && replay.constants[0].Slot == 6
                        && replay.constants[0].Stage == "PS" && replay.constants[0].bytes == 528
                        && EqualHash(replay.constants[0].sha256, f.constantSHA256)
                        && replay.renderTargets?.Length == 1, "The native execution no longer matches its frozen input.");
                    Need(replay.adapter == report.graphicsDevice, "The oracle and production must use the same GPU adapter.");
                    report.nativeAdapter = replay.adapter;
                    Target oracle = replay.renderTargets[0]; byte[] raw = File.ReadAllBytes(oracle.path);
                    Need(oracle.width == 4 && oracle.height == 4 && oracle.format == "R32G32B32A32_Float"
                        && oracle.nonfiniteComponents == 0 && raw.Length == 256
                        && EqualHash(Hash(oracle.path), oracle.sha256), "Native RGBAFloat target changed.");
                    for (int pixel = 0; pixel < 16; pixel++)
                        for (int channel = 0; channel < 4; channel++)
                            Need(BitConverter.ToSingle(raw, pixel * 16 + channel * 4) == f.rgba[channel], "Observation differs from native raw readback.");
                    material.SetVector("_ProbeFlowLayerDirection", new Vector4(f.flow[0], f.flow[1], f.layer, f.direction));
                    material.SetFloat("_ProbeNoiseStrength", f.noise);
                    command.Clear(); command.SetRenderTarget(target); command.SetViewport(new Rect(0, 0, 4, 4));
                    command.ClearRenderTarget(false, true, new Color(float.NaN, float.NaN, float.NaN, float.NaN));
                    command.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3, 1);
                    Graphics.ExecuteCommandBuffer(command); CheckShader();
                    RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, 4, 4), 0, 0); readback.Apply(false, false);
                    Color[] pixels = readback.GetPixels(); float maxError = 0;
                    foreach (Color pixel in pixels)
                        for (int channel = 0; channel < 4; channel++)
                        {
                            Need(float.IsFinite(pixel[channel]), "Nonfinite FurNoise output: " + f.job);
                            maxError = Mathf.Max(maxError, Mathf.Abs(pixel[channel] - f.rgba[channel]));
                        }
                    report.rows.Add(new Row { name = Path.GetFileNameWithoutExtension(f.job), layer = f.layer,
                        noise = f.noise, direction = f.direction, actual = pixels[10],
                        expected = new Vector4(f.rgba[0], f.rgba[1], f.rgba[2], f.rgba[3]),
                        maxError = maxError, passed = maxError <= Tolerance, jobSHA256 = Hash(f.job),
                        fixtureCategory = f.fixtureCategory, layerFloat32Bits = f.layerFloat32Bits,
                        replayReportSHA256 = Hash(replayPath), oracleRawSHA256 = Hash(oracle.path) });
                    report.maxError = Mathf.Max(report.maxError, maxError); report.drawCount++; report.checkedPixels += pixels.Length;
                }
                report.passed = report.rows.Count == report.expectedCases && report.rows.TrueForAll(row => row.passed)
                    && sourceLayersDrawn.Count == report.sourceLayerCount && report.syntheticStressDraws > 0;
                File.WriteAllText(Path.Combine(root, "fur-noise-production-gpu.json"), JsonUtility.ToJson(report, true));
                Debug.Log($"ZMD_FUR_NOISE passed={report.passed} draws={report.drawCount} pixels={report.checkedPixels} maxError={report.maxError:R}");
                Need(report.passed, "Production FurNoise differs from original-token GPU observations; inspect fur-noise-production-gpu.json.");
                RunTT();
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = previousAsync; GL.sRGBWrite = previousSrgb;
                RenderTexture.active = previousTarget; command.Release(); target.Release();
                Object.DestroyImmediate(target); Object.DestroyImmediate(readback); Object.DestroyImmediate(material);
            }
            void CheckShader()
            {
                foreach (var message in ShaderUtil.GetShaderMessages(shader))
                    Need(message.severity.ToString() != "Error", "FurNoise shader error: " + message.message);
            }
            void RunTT()
            {
                string path = Path.Combine(root,"fur-noise-tt-fixtures.json");
                var source = JsonUtility.FromJson<TTDocument>(File.ReadAllText(path));
                Need(source != null && source.passed && source.schema == "endfield-fur-noise-tt-source-v1"
                    && source.sourcePS_SHA256 == SourceHash && Hash(source.sourcePS) == SourceHash
                    && source.ttFixtures?.Length == 648 && source.gateFixtures?.Length == 16,
                    "Require original-instruction TT/gate fixtures.");
                var ttReport = new TTReport { graphicsApi=SystemInfo.graphicsDeviceType.ToString(),fixtureSHA256=Hash(path) };
                material.SetFloat("_ProbeMode",1);
                foreach(var f in source.ttFixtures)
                {
                    material.SetVector("_ProbeTT",new Vector4(f.baseTT,f.noiseSampleR,f.cameraLightGate,f.noiseStrength));
                    material.SetVector("_ProbeLayerNL",new Vector4(f.layer,f.normalLight,0,0));
                    DrawTT("tt-"+ttReport.ttDraws,new Vector4(f.expectedTT,f.expectedNoL,0,1));
                    ttReport.ttDraws++;
                }
                material.SetFloat("_ProbeMode",2);
                foreach(var f in source.gateFixtures)
                {
                    material.SetVector("_ProbeLight",new Vector4(f.lightDirection[0],f.lightDirection[1],f.lightDirection[2],0));
                    material.SetVector("_ProbeCamera",new Vector4(f.cameraBackward[0],f.cameraBackward[1],f.cameraBackward[2],0));
                    DrawTT("gate-"+ttReport.gateDraws,new Vector4(f.expectedGate,0,0,1));
                    ttReport.gateDraws++;
                }
                ttReport.passed=ttReport.rows.TrueForAll(row=>row.passed);
                File.WriteAllText(Path.Combine(root,"fur-noise-tt-production-gpu.json"),JsonUtility.ToJson(ttReport,true));
                Debug.Log($"ZMD_FUR_NOISE_TT passed={ttReport.passed} ttDraws={ttReport.ttDraws} gateDraws={ttReport.gateDraws} maxError={ttReport.maxError:R}");
                Need(ttReport.passed,"Production TT/gate differs from original instructions.");
                void DrawTT(string name,Vector4 expected)
                {
                    command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,4,4));
                    command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                    command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                    Graphics.ExecuteCommandBuffer(command);CheckShader();
                    RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,4,4),0,0);readback.Apply(false,false);
                    Color[] pixels=readback.GetPixels();float error=0;
                    foreach(Color pixel in pixels)for(int c=0;c<4;c++)
                    { Need(float.IsFinite(pixel[c]),"Nonfinite "+name);error=Mathf.Max(error,Mathf.Abs(pixel[c]-expected[c])); }
                    ttReport.maxError=Mathf.Max(ttReport.maxError,error);
                    ttReport.rows.Add(new TTRow{name=name,actual=pixels[10],expected=expected,maxError=error,passed=error<=Tolerance});
                }
            }
        }
        static string Hash(string path)
        {
            using (var sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-", "").ToLowerInvariant();
        }
        static bool EqualHash(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        static string Bits(float value) => BitConverter.ToUInt32(BitConverter.GetBytes(value), 0).ToString("x8");
        static void Need(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }
}

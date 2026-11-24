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
    /// <summary>Real Runtime Main versus original source cutpoints. Caller owns the
    /// sole Unity process. No scene open/save/exit or source-frame fabrication.</summary>
    public static class EndfieldOutlineProductionMainChecks
    {
        const string PS = "a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const float Tolerance = 3e-6f;
        [Serializable] sealed class Evidence { public string path, sha256; }
        [Serializable] sealed class Program { public string runtimeHash; public Evidence source; }
        [Serializable] sealed class Document
        {
            public string schema; public bool passed; public Program pixelProgram;
            public Evidence candidateHLSL, frozenLightingHLSL, frozenPrelightHLSL;
            public int fixtureCount, expectedOutputsPerFixture, totalExpectedDraws;
            public Fixture[] fixtures;
        }
        [Serializable] sealed class Scene
        {
            public float[] directionalDirection, directionalColor, directionalCustomData1, directionalCustomData2;
            public float[] environmentGlobalParams0, exposureWithMiscParams;
            public float directionalShadowStrength;
        }
        [Serializable] sealed class Expected
        {
            public float[] nativeDiffuse, nativeShadow, selectedDirection, selectedColor, shadowTint;
            public float selectedIntensity, environmentIntensity, roleG, castShadow, viewGate, rampU;
            public float[] gates, diffuseColor, radiance, diffuse, premultiplied, composed;
            public float alphaFactor, luminance, excess;
        }
        [Serializable] sealed class Fixture
        {
            public string name, inputScope, sourcePacketName;
            public float[] cpFlat, cameraBackward, forcedSceneControl, paletteRadial, prelight, decodedRD, decodedInterpolatedLUT;
            public float sourceAlphaFlag, rawRole; public Scene scene; public Expected expected;
        }
        [Serializable] sealed class Row
        { public string name, phase, inputScope; public Vector4 expected, actual; public float maxAbsError; }
        [Serializable] sealed class Report
        {
            public string schema="endfield-outline-main-production-gpu-v1";
            public string scope="Real Runtime EndfieldOutlineAkeEvaluateMain using Akekuri native523/ref453 CustomTint/CP8rgb0 Main arithmetic using captured CP0-16/scene packets and explicitly injected already-decoded RD/LUT, raw Role, radial and prelight cutpoints. Expected values execute independent original PS instruction text. Records .96 material energy, selectors/environment, role/scene strength, one RD query, view/direct/fallback/lift gates, resolved diffuse/radiance, alpha factor, precomposition luminance and source MAD ordering. Frame readiness flags are explicitly injected test cutpoints, never a claim of produced geometry. No original texels, samplers, Role4/Spot9 producers, AutoIV, punctual, global fog, full PS or final frame are invented or validated. Counterfactual operand controls are labeled separately.";
            public string unity, graphicsApi, fixtureSchema, fixtureSHA256, candidateSHA256, productionKernelSHA256, error;
            public bool passed, sourceGeometryProduced, originalTextureSamplingVerified, originalPSFullyReplayed;
            public bool AutoIVReady, globalFogReady, wholeOutlineReady, ArdeliaImplemented;
            public int fixtures, gpuDraws, expectedDraws; public float tolerance=Tolerance, maximumError;
            public List<Row> rows=new List<Row>();
        }
        static readonly string[] Phases={
            "native .96 diffuse and strengthened Role", "native .96 LUT and strengthened scene cast",
            "selected main direction and intensity", "selected main color and environment intensity",
            "CustomTint shadow tint and source view gate", "direct/fallback/lift gates and single RD U",
            "resolved diffuse color and alpha factor", "radiance and source RD V",
            "lit diffuse and premultiplied luminance", "premultiplied diffuse and saturation excess",
            "source MainComposition MAD order and selected-branch readiness"};

        public static void Run()
        {
            var report=new Report {unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            string input=Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_MAIN_FIXTURES");
            if(string.IsNullOrWhiteSpace(input)) input="TestResults/AkekuriFurNative/outline-main-cutpoints-original-v2.json";
            const string output="TestResults/AkekuriFurNative/outline-main-production-gpu.json";
            bool oldAsync=ShaderUtil.allowAsyncCompilation; var oldActive=RenderTexture.active;
            Material material=null; RenderTexture target=null; Texture2D readback=null; CommandBuffer command=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the sole original Viewer on D3D11.");
                Need(File.Exists(input),"Generate source Main fixtures with outline_main_cutpoints_oracle_v2.py.");
                var data=JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-outline-main-cutpoints-original-v2"
                    &&data.pixelProgram?.source?.sha256==PS,"Original Main fixture identity changed.");
                Need(data.fixtureCount==56&&data.fixtures?.Length==data.fixtureCount
                    &&data.expectedOutputsPerFixture==11&&data.totalExpectedDraws==618,"Original Main fixture set is incomplete.");
                report.fixtureSchema=data.schema; report.fixtureSHA256=SHA(input);
                report.fixtures=data.fixtureCount; report.expectedDraws=data.fixtureCount*11+8;
                ShaderUtil.allowAsyncCompilation=false;
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineMainProduction");
                Need(shader!=null&&shader.isSupported,"Stage the Production Main shader; it includes the Runtime module directly.");
                string directory=Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader));
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineLighting.hlsl");
                string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineLighting.hlsl");
                Need(kernel!=null&&File.Exists(kernel),"Runtime Outline Main module unavailable.");
                report.productionKernelSHA256=SHA(kernel);
                report.candidateSHA256=data.candidateHLSL.sha256;
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                ShaderUtil.CompilePass(material,0,true); CheckShader(shader);
                target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
                    {hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};
                readback=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
                command=new CommandBuffer{name="Original Outline full Main cutpoints v2"};
                Need(target.Create(),"Could not create Main float diagnostic target.");
                foreach(var fixture in data.fixtures)
                {
                    Configure(fixture); material.SetFloat("_NegativeMode",0);
                    var expected=fixture.expected;
                    var values=new[]{
                        V(expected.nativeDiffuse,expected.roleG),V(expected.nativeShadow,expected.castShadow),
                        V(expected.selectedDirection,expected.selectedIntensity),V(expected.selectedColor,expected.environmentIntensity),
                        V(expected.shadowTint,expected.viewGate),V(expected.gates,expected.rampU),
                        V(expected.diffuseColor,expected.alphaFactor),V(expected.radiance,.5f),
                        V(expected.diffuse,expected.luminance),V(expected.premultiplied,expected.excess),V(expected.composed,1f)};
                    for(int phase=0;phase<values.Length;phase++)
                    {
                        material.SetFloat("_ProbeMode",phase);
                        Check(fixture.name,Phases[phase],fixture.inputScope,Draw(),values[phase]);
                    }
                }
                Configure(data.fixtures[0]); material.SetFloat("_ProbeMode",10);
                string[] missing={"carrier", "palette-radial", "raw-interpolated-normal", "normalized-bias-normal", "view", "raw-role", "raw-scene", "original-AutoIV"};
                for(int negative=1;negative<=missing.Length;negative++)
                {
                    material.SetFloat("_NegativeMode",negative);
                    Check("missing-"+missing[negative-1],"strict Runtime source-input boundary","API contract",Draw(),Vector4.zero);
                }
                Need(report.gpuDraws==report.expectedDraws,"Not all Main cutpoints executed.");
                report.passed=true;
                Debug.Log("ZMD_OUTLINE_MAIN_PRODUCTION_PASS draws="+report.gpuDraws+" max="+report.maximumError.ToString("R"));

                void Set(string name,float[] value)=>material.SetVector(name,V(value));
                void Configure(Fixture f)
                {
                    Need(f.cpFlat?.Length==68&&f.scene!=null&&f.expected!=null,"Captured CP0-16/scene packet is incomplete.");
                    for(int i=0;i<17;i++)material.SetVector("_CP"+i,new Vector4(f.cpFlat[i*4],f.cpFlat[i*4+1],f.cpFlat[i*4+2],f.cpFlat[i*4+3]));
                    Set("_DirectionalDirection",f.scene.directionalDirection);Set("_DirectionalColor",f.scene.directionalColor);
                    Set("_Custom1",f.scene.directionalCustomData1);Set("_Custom2",f.scene.directionalCustomData2);
                    Set("_Environment0",f.scene.environmentGlobalParams0);Set("_Exposure",f.scene.exposureWithMiscParams);
                    Set("_Radial",f.paletteRadial);Set("_CameraBackward",f.cameraBackward);Set("_Prelight",f.prelight);
                    Set("_DecodedRD",f.decodedRD);Set("_DecodedLUT",f.decodedInterpolatedLUT);
                    material.SetFloat("_ShadowStrength",f.scene.directionalShadowStrength);material.SetFloat("_RawRole",f.rawRole);
                    material.SetFloat("_RawScene",f.forcedSceneControl[2]);material.SetFloat("_AlphaFlag",f.sourceAlphaFlag);
                }
                Vector4 Draw()
                {
                    command.Clear();command.SetRenderTarget(target);command.ClearRenderTarget(false,true,Color.clear);
                    command.SetViewport(new Rect(0,0,1,1));command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                    Graphics.ExecuteCommandBuffer(command);report.gpuDraws++;CheckShader(shader);
                    RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,1,1),0,0);readback.Apply(false,false);
                    Color c=readback.GetPixel(0,0);return new Vector4(c.r,c.g,c.b,c.a);
                }
                void Check(string name,string phase,string scope,Vector4 actual,Vector4 expected)
                {
                    float error=0;for(int lane=0;lane<4;lane++)
                    {Need(float.IsFinite(actual[lane]),"Non-finite Main "+name+" "+phase);error=Mathf.Max(error,Mathf.Abs(actual[lane]-expected[lane]));}
                    report.maximumError=Mathf.Max(report.maximumError,error);
                    report.rows.Add(new Row{name=name,phase=phase,inputScope=scope,actual=actual,expected=expected,maxAbsError=error});
                    Need(error<=Tolerance,name+" "+phase+" differs from original source: "+error.ToString("R"));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Dispose();RenderTexture.active=oldActive;ShaderUtil.allowAsyncCompilation=oldAsync;
                if(target!=null){target.Release();Object.DestroyImmediate(target);}
                if(readback!=null)Object.DestroyImmediate(readback);if(material!=null)Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(report,true)+"\n");
            }
        }
        static Vector4 V(float[] value,float? w=null)
        {Need(value!=null&&(value.Length==3||value.Length==4),"Raw float3/float4 fixture required.");return new Vector4(value[0],value[1],value[2],w??(value.Length==4?value[3]:0));}
        static string SHA(string path)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShader(Shader shader)
        {foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Minimal Default/Ramp caller plan at explicit arithmetic
    /// cutpoints. No scene open/save/exit, full dispatcher or source producer.</summary>
    public static class EndfieldOutlinePunctualContributionChecks
    {
        const string PS="a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const float Tolerance=3e-6f;
        [Serializable]sealed class Evidence{public string path,sha256;}
        [Serializable]sealed class Program{public string runtimeHash;public Evidence source;}
        [Serializable]sealed class Fixture
        {
            public string name;public int nprType;
            public float[] lightColor,npr,resolvedMainDiffuse,nativeDiffuse,nativeShadow,priorColor;
            public float[] expectedAdjustedColor,expectedContribution,expectedAccumulated,expectedRoundedMultiplyThenAdd;
            public float attenuation,visibility,castShadow,rawNormalLight,alphaFactor,expectedGate;
        }
        [Serializable]sealed class Document
        {
            public string schema;public bool passed;public Program pixelProgram;public Evidence candidateHLSL,productionLowLevel;
            public int fixtureCount,totalExpectedDraws,expectedOutputsPerFixture,CPUSeparateRoundingDifferenceCount;
            public Fixture[] fixtures;
        }
        [Serializable]sealed class Row
        {public string name,phase;public Vector4 actual,expected;public float maxAbsError;}
        [Serializable]sealed class Report
        {
            public string schema="endfield-outline-punctual-contribution-candidate-gpu-v1";
            public string scope="Tests-only minimal Akekuri Default0/Ramp1 caller change: actual Runtime lowlevel contribution functions receive premultiply=1, then caller applies original final1163 MAD(contribution,alpha,priorColor). Expected complete raw contributions and accumulated colors execute independent original PS instruction strings. Fractional alpha/nonzero previous colors and isolated final MAD/separate-rounding controls are explicit cutpoints. No production caller edit, scene geometry/light/visibility/cluster/texture producer, whole dispatcher or original final-frame claim. GPU MAD precision is checked within tolerance; CPU separate-rounding differences do not by themselves prove a current-device visual regression.";
            public string unity,graphicsApi,fixtureSchema,fixtureSHA256,candidateSHA256,productionLowLevelSHA256,productionCallerSHA256,error;
            public bool passed,productionCallerTested,productionCallerEdited,wholeOutlineReady;
            public int fixtures,gpuDraws,expectedDraws,CPUSeparateRoundingDifferenceCount,GPUSeparateRoundingDifferenceCount;
            public float tolerance=Tolerance,maximumError;
            public List<Row> rows=new List<Row>();
        }
        static readonly string[] Phases={"source complete raw contribution and gate","source final alpha/color MAD",
            "source adjusted light color","isolated original final MAD","separate-rounding counterfactual"};

        public static void Run()=>RunKernel(false);
        public static void RunProduction()=>RunKernel(true);
        static void RunKernel(bool production)
        {
            var report=new Report{unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString(),productionCallerTested=production};
            if(production)report.scope+=" Production mode calls actual Runtime EndfieldOutlineAkeApplyPunctual for the accumulated-color phase, with explicit injected Frame readiness flags and main/material/normal-light cutpoints; raw/adjusted diagnostic phases still separately exercise actual lowlevel APIs. These flags are not scene producer evidence.";
            string input=Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_PUNCTUAL_CONTRIBUTION_FIXTURES");
            if(string.IsNullOrWhiteSpace(input))input="TestResults/AkekuriFurNative/outline-punctual-contribution-original-fixtures.json";
            string output="TestResults/AkekuriFurNative/outline-punctual-contribution-"+(production?"production":"candidate")+"-gpu.json";
            bool oldAsync=ShaderUtil.allowAsyncCompilation;var oldActive=RenderTexture.active;
            Material material=null;RenderTexture target=null;Texture2D readback=null;CommandBuffer command=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use sole original Viewer on D3D11.");
                Need(File.Exists(input),"Generate original contribution fixtures first.");
                var data=JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-outline-punctual-contribution-original-fixtures-v1"
                    &&data.pixelProgram?.source?.sha256==PS,"Original contribution fixture identity changed.");
                Need(data.fixtureCount==60&&data.fixtures?.Length==60&&data.expectedOutputsPerFixture==5
                    &&data.totalExpectedDraws==300&&data.CPUSeparateRoundingDifferenceCount>0,"Original contribution fixture set incomplete.");
                report.fixtureSchema=data.schema;report.fixtureSHA256=SHA(input);report.fixtures=data.fixtureCount;
                report.expectedDraws=data.totalExpectedDraws;report.CPUSeparateRoundingDifferenceCount=data.CPUSeparateRoundingDifferenceCount;
                ShaderUtil.allowAsyncCompilation=false;
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlinePunctualContribution");
                Need(shader!=null&&shader.isSupported,"Stage contribution shader and candidate HLSL together.");
                string candidate=Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)),"EndfieldOutlinePunctualContributionCandidate.hlsl");
                Need(File.Exists(candidate)&&SHA(candidate)==data.candidateHLSL.sha256,"Candidate identity changed.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctualDiffuse.hlsl");
                string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldPunctualDiffuse.hlsl");
                Need(kernel!=null&&File.Exists(kernel)&&SHA(kernel)==data.productionLowLevel.sha256,"Actual Runtime lowlevel changed after fixture audit.");
                report.candidateSHA256=SHA(candidate);report.productionLowLevelSHA256=SHA(kernel);
                if(production)
                {
                    string caller=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineLighting.hlsl");
                    Need(File.Exists(caller),"Runtime Outline punctual caller unavailable.");report.productionCallerSHA256=SHA(caller);
                }
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                if(production)material.EnableKeyword("ENDFIELD_OUTLINE_PUNCTUAL_PRODUCTION");
                ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
                    {hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};
                readback=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
                command=new CommandBuffer{name="Original Outline Default/Ramp contribution and final MAD"};Need(target.Create(),"Cannot create contribution float target.");
                foreach(var f in data.fixtures)
                {
                    Set("_LightColor",f.lightColor);Set("_Npr",f.npr);Set("_MainDiffuse",f.resolvedMainDiffuse);
                    Set("_NativeDiffuse",f.nativeDiffuse);Set("_NativeShadow",f.nativeShadow);Set("_Prior",f.priorColor);
                    Set("_OriginalRawContribution",f.expectedContribution);
                    material.SetFloat("_NprType",f.nprType);material.SetFloat("_Attenuation",f.attenuation);
                    material.SetFloat("_Visibility",f.visibility);material.SetFloat("_CastShadow",f.castShadow);
                    material.SetFloat("_NoL",f.rawNormalLight);material.SetFloat("_AlphaFactor",f.alphaFactor);
                    var expected=new[]{V(f.expectedContribution,f.expectedGate),V(f.expectedAccumulated,1),V(f.expectedAdjustedColor,0),
                        V(f.expectedAccumulated,1),V(f.expectedRoundedMultiplyThenAdd,1)};
                    Vector4 sourceMAD=Vector4.zero;
                    for(int phase=0;phase<expected.Length;phase++)
                    {
                        material.SetFloat("_Mode",phase);Vector4 actual=Draw();Check(f.name,Phases[phase],actual,expected[phase]);
                        if(phase==3)sourceMAD=actual;
                        if(phase==4&&(sourceMAD.x!=actual.x||sourceMAD.y!=actual.y||sourceMAD.z!=actual.z))report.GPUSeparateRoundingDifferenceCount++;
                    }
                }
                Need(report.gpuDraws==report.expectedDraws,"Contribution draw set incomplete.");report.passed=true;
                Debug.Log("ZMD_OUTLINE_PUNCTUAL_CONTRIBUTION_"+(production?"PRODUCTION":"CANDIDATE")+"_PASS draws="+report.gpuDraws+" max="+report.maximumError.ToString("R")
                    +" isolatedDifferent="+report.GPUSeparateRoundingDifferenceCount);

                void Set(string name,float[] value)=>material.SetVector(name,V(value));
                Vector4 Draw()
                {
                    command.Clear();command.SetRenderTarget(target);command.ClearRenderTarget(false,true,Color.clear);
                    command.SetViewport(new Rect(0,0,1,1));command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                    Graphics.ExecuteCommandBuffer(command);report.gpuDraws++;CheckShader(shader);
                    RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,1,1),0,0);readback.Apply(false,false);
                    Color c=readback.GetPixel(0,0);return new Vector4(c.r,c.g,c.b,c.a);
                }
                void Check(string name,string phase,Vector4 actual,Vector4 expected)
                {
                    float error=0;for(int lane=0;lane<4;lane++)
                    {Need(float.IsFinite(actual[lane]),"Non-finite contribution "+name+" "+phase);error=Mathf.Max(error,Mathf.Abs(actual[lane]-expected[lane]));}
                    report.maximumError=Mathf.Max(report.maximumError,error);
                    report.rows.Add(new Row{name=name,phase=phase,actual=actual,expected=expected,maxAbsError=error});
                    Need(error<=Tolerance,name+" "+phase+" differs from original instructions: "+error.ToString("R"));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Dispose();RenderTexture.active=oldActive;ShaderUtil.allowAsyncCompilation=oldAsync;
                if(target!=null){target.Release();Object.DestroyImmediate(target);}if(readback!=null)Object.DestroyImmediate(readback);
                if(material!=null)Object.DestroyImmediate(material);Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(report,true)+"\n");
            }
        }
        static Vector4 V(float[] value,float? w=null)
        {Need(value!=null&&(value.Length==3||value.Length==4),"Raw float3/4 required.");return new Vector4(value[0],value[1],value[2],w??(value.Length==4?value[3]:0));}
        static string SHA(string path)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShader(Shader shader)
        {foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}

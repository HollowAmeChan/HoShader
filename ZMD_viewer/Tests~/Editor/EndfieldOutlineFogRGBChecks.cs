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
    /// <summary>Pure no-volume fog T/S diagnostics. No scene open/save/exit.</summary>
    public static class EndfieldOutlineFogRGBChecks
    {
        const string PS="a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const float Tolerance=3e-6f;
        [Serializable]sealed class Evidence{public string path,sha256;}
        [Serializable]sealed class Program{public string runtimeHash;public Evidence source;}
        [Serializable]sealed class Expected
        {
            public float[] transmissionRGB,scatteringRGB,finalRGB,analyticTransmissionRGB,heightScatteringRGB,sourceTowardCamera;
            public float heightTransmission,sourceDistance;
        }
        [Serializable]sealed class Fixture
        {
            public string name,scope,sourcePacketName;
            public float[] fogFlat,sourceCamera,sourceBackward,sourceRelativeCarrier,sourceExposedRGB;
            public float sourceOrthographic,cp12w;public Expected expected;
        }
        [Serializable]sealed class Document
        {
            public string schema;public bool passed;public Program pixelProgram;public Evidence candidateHLSL;
            public int fixtureCount,expectedOutputsPerFixture,totalExpectedDraws;public Fixture[] fixtures;
        }
        [Serializable]sealed class Row
        {public string name,phase,inputScope;public Vector4 expected,actual;public float maxAbsError;}
        [Serializable]sealed class Report
        {
            public string schema="endfield-outline-fog-rgb-candidate-gpu-v1";
            public string scope="Tests-only Akekuri native523/ref453 original global fog no-volume branch. Expected values execute original source instructions for camera-relative view, analytic extinction, height transmission/scattering, phase and final RGB MAD. Real three-capture packets and labeled nonzero counterfactual controls share explicit injected carrier/exposed-RGB arithmetic cutpoints. T/S are the shared intermediates of the existing Overlay alpha math; Overlay alpha itself is not used as RGB. No source geometry, volume3D, whole PS, final-frame or universal fog-parity claim.";
            public string unity,graphicsApi,fixtureSchema,fixtureSHA256,candidateSHA256,productionKernelSHA256,error;
            public bool passed,productionKernelTested,sourceCarrierProduced,volumeFogImplemented,wholeOutlineReady;
            public int fixtures,gpuDraws,expectedDraws;public float tolerance=Tolerance,maximumError;
            public List<Row> rows=new List<Row>();
        }
        static readonly string[] Phases={"RGB transmission and readiness","RGB scattering and height transmission",
            "source exposed RGB MAD and distance","analytic RGB transmission","height RGB scattering","normalized source view"};

        public static void Run()=>RunKernel(false);
        public static void RunProduction()=>RunKernel(true);
        static void RunKernel(bool production)
        {
            var report=new Report{unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString(),productionKernelTested=production};
            string input=Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_FOG_FIXTURES");
            if(string.IsNullOrWhiteSpace(input))input="TestResults/AkekuriFurNative/outline-fog-rgb-original-fixtures.json";
            string output="TestResults/AkekuriFurNative/outline-fog-rgb-"+(production?"production":"candidate")+"-gpu.json";
            bool oldAsync=ShaderUtil.allowAsyncCompilation;var oldActive=RenderTexture.active;
            Material material=null;RenderTexture target=null;Texture2D readback=null;CommandBuffer command=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use sole original Viewer D3D11.");
                Need(File.Exists(input),"Generate original fog fixtures with outline_fog_rgb_oracle.py.");
                var data=JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-outline-fog-rgb-original-fixtures-v1"
                    &&data.pixelProgram?.source?.sha256==PS,"Original fog fixture identity changed.");
                Need(data.fixtureCount==19&&data.fixtures?.Length==19&&data.expectedOutputsPerFixture==6
                    &&data.totalExpectedDraws==117,"Original fog fixture set incomplete.");
                report.fixtureSchema=data.schema;report.fixtureSHA256=SHA(input);report.fixtures=data.fixtureCount;report.expectedDraws=data.totalExpectedDraws;
                ShaderUtil.allowAsyncCompilation=false;
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineFogRGBNoVolume");
                Need(shader!=null&&shader.isSupported,"Stage Fog RGB shader and candidate HLSL together.");
                string candidate=Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)),"EndfieldOutlineFogRGBNoVolumeCandidate.hlsl");
                Need(File.Exists(candidate)&&SHA(candidate)==data.candidateHLSL.sha256,"Staged fog candidate differs from audited source.");
                report.candidateSHA256=SHA(candidate);
                if(production)
                {
                    var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineFogNoVolume.hlsl");
                    string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineFogNoVolume.hlsl");
                    Need(kernel!=null&&File.Exists(kernel),"Production source fog pure kernel is unavailable.");
                    report.productionKernelSHA256=SHA(kernel);
                }
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                if(production)material.EnableKeyword("ENDFIELD_OUTLINE_FOG_PRODUCTION");
                ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
                    {hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};
                readback=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
                command=new CommandBuffer{name="Original Outline no-volume fog RGB T/S"};Need(target.Create(),"Cannot create fog float target.");
                foreach(var fixture in data.fixtures)
                {
                    Configure(fixture);material.SetFloat("_InputsReady",1);
                    var e=fixture.expected;
                    var values=new[]{V(e.transmissionRGB,1),V(e.scatteringRGB,e.heightTransmission),
                        V(e.finalRGB,e.sourceDistance),V(e.analyticTransmissionRGB,0),V(e.heightScatteringRGB,0),V(e.sourceTowardCamera,1)};
                    for(int phase=0;phase<values.Length;phase++)
                    {material.SetFloat("_ProbeMode",phase);Check(fixture.name,Phases[phase],fixture.scope,Draw(),values[phase]);}
                }
                Configure(data.fixtures[0]);material.SetFloat("_ProbeMode",0);material.SetFloat("_InputsReady",0);
                Check("missing-source-fog","strict readiness","API contract",Draw(),Vector4.zero);
                material.SetFloat("_InputsReady",1);
                var volume=FogVectors(data.fixtures[0].fogFlat);volume[12].z=1;material.SetVectorArray("_Fog",volume);
                Check("volume-needs-separate-producer","strict readiness","API contract",Draw(),Vector4.zero);
                material.SetFloat("_InputsReady",0);material.SetFloat("_CP12W",1);
                Check("CP12w-disables-global-fog","explicit source bypass","API contract",Draw(),Vector4.one);
                Need(report.gpuDraws==report.expectedDraws,"Some fog cutpoints did not execute.");report.passed=true;
                Debug.Log("ZMD_OUTLINE_FOG_RGB_"+(production?"PRODUCTION":"CANDIDATE")+"_PASS draws="+report.gpuDraws+" max="+report.maximumError.ToString("R"));

                void Configure(Fixture f)
                {
                    material.SetVectorArray("_Fog",FogVectors(f.fogFlat));
                    material.SetVector("_SourceRelativeCarrier",V(f.sourceRelativeCarrier));material.SetVector("_SourceCamera",V(f.sourceCamera));
                    material.SetVector("_SourceBackward",V(f.sourceBackward));material.SetVector("_ExposedRGB",V(f.sourceExposedRGB));
                    material.SetFloat("_Orthographic",f.sourceOrthographic);material.SetFloat("_CP12W",f.cp12w);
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
                    {Need(float.IsFinite(actual[lane]),"Non-finite fog "+name+" "+phase);error=Mathf.Max(error,Mathf.Abs(actual[lane]-expected[lane]));}
                    report.maximumError=Mathf.Max(report.maximumError,error);
                    report.rows.Add(new Row{name=name,phase=phase,inputScope=scope,actual=actual,expected=expected,maxAbsError=error});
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
        static Vector4[] FogVectors(float[] values)
        {Need(values?.Length==68,"Exact 17-row source fog packet required.");var result=new Vector4[17];for(int n=0;n<17;n++)result[n]=new Vector4(values[n*4],values[n*4+1],values[n*4+2],values[n*4+3]);return result;}
        static Vector4 V(float[] value,float? w=null)
        {Need(value!=null&&(value.Length==3||value.Length==4),"Raw float3/4 required.");return new Vector4(value[0],value[1],value[2],w??(value.Length==4?value[3]:0));}
        static string SHA(string path)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShader(Shader shader)
        {foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}

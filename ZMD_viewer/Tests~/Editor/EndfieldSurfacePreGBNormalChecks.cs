using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Five selected original non-Hair PreGB normal arithmetic routes.
    /// No scene load/save/exit, source carrier or attachment writer.</summary>
    public static class EndfieldSurfacePreGBNormalChecks
    {
        const float FloatTolerance=3e-6f,PackedTolerance=1f/1023f+1e-7f;
        static readonly string[] Sources={
            "207e55c4830c804557a1e732cea6f8e5573c0c231ef0f55964f56771f4d09a5f",
            "4d081d6dc8f5bd141d69ecb4a9c0b33ac48c6fddc1e544bca1af7a7a35370c13",
            "907e0a39de60c6fc742ef86c230eb59ef2034b9a92909ce529df469a1986e1bc",
            "cf35bcfab626ca6ba74fdb95f36f0947b8a5df93eed4adf2f94cedf9951feca0",
            "344b3ef13a70808303a402a2c3c71809efc378e74acb094f4edc73f90c7cff26"};
        [Serializable]sealed class Evidence{public string path,sha256;}
        [Serializable]sealed class Program{public string runtimeHash;public Evidence source;}
        [Serializable]sealed class Route{public Program sourcePS;public int normalMode;public string metadataABits;}
        [Serializable]sealed class Expected
        {public float[] tangentNormal,rawCombined,signedMapped,normalizedMaterial,encodedMetadata,quantizedR10G10B10A2;public float sourceFacingFactor;}
        [Serializable]sealed class Fixture
        {
            public string name,sourcePixelSHA256,metadataABits;public bool frontFace,sourceDomainValid;
            public float[] rawNormal,rawTangent,N,sharedBaseUV;public float bumpScale,backFaceNormalFlip,nativeSampleBias,metadataA;
            public int normalMode,expectedDraws;public Expected expected;
        }
        [Serializable]sealed class Document
        {
            public string schema;public bool passed;public int fixtureCount,totalExpectedDraws;
            public Evidence sourceModeManifest,candidateHLSL,reusedNativeNormalCore;public Route[] originalRoutes;public Fixture[] fixtures;
        }
        [Serializable]sealed class Row
        {public string name,phase,targetFormat,sourcePixelSHA256;public int normalMode;public Vector4 expected,actual;public float maxAbsError;}
        [Serializable]sealed class Report
        {
            public string schema="endfield-surface-pregb-normal-arithmetic-gpu-v1";
            public string scope="Selected Ardelia Eye/Face geometric and Body/Cloth R*A PreGB original-instruction cutpoints. Geometric fixtures test signed first normalization, second normalization, XZY oct and source metadata literals without a map or tangent prerequisite. Mapped fixtures additionally test R*A/G decode, Z before XY scale and raw nonunit/nonorthogonal TBN combination. A physical A2B10G10R10_UNormPack32 target uses direct four-byte AsyncGPUReadback and explicit bit decoding to test quantization transport with one ten-bit code-value tolerance. Constant linear RGBAFloat inputs exercise SampleBias/RA channel consumption but do not establish original BC5/BC7 texels, sRGB/filter/mip precision, actual source geometry, clip, material-type eligibility, source state selection or current-camera normal attachment. No Hair730 or complete frame parity is claimed.";
            public string unity,graphicsApi,fixtureSchema,fixtureSHA256,sourceModeManifestSHA256,candidateSHA256,reusedNativeNormalCoreSHA256,productionKernelSHA256,error;
            public bool passed,productionKernelTested,sourceCarrierProduced,sourceSamplerPixelsProven,materialNormalAttachmentProduced,wholeFrameValidated;
            public int fixtures,gpuDraws,expectedDraws,geometricFixtures,mappedFixtures;
            public float floatTolerance=FloatTolerance,packedTolerance=PackedTolerance,maxFloatError,maxPackedError;
            public List<Row> rows=new List<Row>();
        }
        static readonly string[] Phases={"RA tangent decode, Z before XY scale","raw interpolated TBN combination",
            "first normalization and authored facing factor","second material-normal normalization","source XZY oct and o3 metadata","physical R10G10B10A2 transport"};

        public static void Run()=>RunKernel(false);
        public static void RunProduction()=>RunKernel(true);
        static void RunKernel(bool production)
        {
            var report=new Report{unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString(),productionKernelTested=production};
            if(production)report.scope+=" Production mode directly includes the Runtime EndfieldSurfacePreGBNormal module, not the test candidate.";
            string input=Environment.GetEnvironmentVariable("ENDFIELD_SURFACE_PREGB_NORMAL_FIXTURES");
            if(string.IsNullOrWhiteSpace(input))input="TestResults/ArdeliaFurSource/surface-pregb-normal-original-fixtures.json";
            string output="TestResults/ArdeliaFurSource/surface-pregb-normal-"+(production?"production":"candidate")+"-gpu.json";
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSRGB=GL.sRGBWrite;var oldActive=RenderTexture.active;
            Material material=null;RenderTexture floatTarget=null,packedTarget=null;Texture2D readback=null,normal=null;CommandBuffer command=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use sole original Viewer D3D11.");
                Need(File.Exists(input),"Generate original surface PreGB normal fixtures first.");
                var data=JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-surface-pregb-normal-original-fixtures-v1"
                    &&data.fixtureCount==105&&data.fixtures?.Length==105&&data.totalExpectedDraws==570&&data.originalRoutes?.Length==5,
                    "The bounded105 original source fixture set is incomplete.");
                for(int i=0;i<Sources.Length;i++)Need(data.originalRoutes[i]?.sourcePS?.source?.sha256==Sources[i],"Selected source PS identity changed.");
                report.fixtureSchema=data.schema;report.fixtureSHA256=SHA(input);report.sourceModeManifestSHA256=data.sourceModeManifest.sha256;
                report.fixtures=data.fixtureCount;report.expectedDraws=data.totalExpectedDraws;
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/SurfacePreGBNormal");
                Need(shader!=null&&shader.isSupported,"Stage surface PreGB test shader and candidate HLSL together.");
                string candidate=Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)),"EndfieldSurfacePreGBNormalCandidate.hlsl");
                Need(File.Exists(candidate)&&SHA(candidate)==data.candidateHLSL.sha256,"Candidate identity changed.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeNormalCore.hlsl");
                string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldNativeNormalCore.hlsl");
                Need(kernel!=null&&File.Exists(kernel)&&SHA(kernel)==data.reusedNativeNormalCore.sha256,"Reused actual RA/geometric native core changed.");
                report.candidateSHA256=SHA(candidate);report.reusedNativeNormalCoreSHA256=SHA(kernel);
                if(production)
                {
                    string productionKernel=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldSurfacePreGBNormal.hlsl");
                    Need(File.Exists(productionKernel),"Production surface PreGB kernel is unavailable.");report.productionKernelSHA256=SHA(productionKernel);
                }
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                if(production)material.EnableKeyword("ENDFIELD_SURFACE_PREGB_NORMAL_PRODUCTION");
                ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                floatTarget=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};
                packedTarget=new RenderTexture(new RenderTextureDescriptor(1,1)
                    {graphicsFormat=GraphicsFormat.A2B10G10R10_UNormPack32,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,sRGB=false}){hideFlags=HideFlags.HideAndDontSave};
                Need(floatTarget.Create()&&packedTarget.Create(),"Could not create normal float/packed targets.");
                Need(packedTarget.graphicsFormat==GraphicsFormat.A2B10G10R10_UNormPack32,"Packed target format changed.");
                readback=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
                normal=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
                material.SetTexture("_ProbeN",normal);command=new CommandBuffer{name="Original surface PreGB RA / geometric / facing / oct"};
                foreach(var f in data.fixtures)
                {
                    Need(f.sourceDomainValid&&f.expected!=null&&(f.normalMode==2||f.normalMode==3),"Undefined/unqualified source normal fixture.");
                    Need(Array.IndexOf(Sources,f.sourcePixelSHA256)>=0,"Fixture source program is outside the five selected PSs.");
                    bool mapped=f.normalMode==3;Need(f.expectedDraws==(mapped?6:4),"Fixture cutpoint count changed.");
                    if(mapped)report.mappedFixtures++;else report.geometricFixtures++;
                    material.SetVector("_ProbeRawNormal",V(f.rawNormal));material.SetVector("_ProbeRawTangent",V(f.rawTangent));
                    material.SetVector("_ProbeUV",new Vector4(f.sharedBaseUV[0],f.sharedBaseUV[1],0,0));
                    material.SetFloat("_ProbeScale",f.bumpScale);material.SetFloat("_ProbeFrontFace",f.frontFace?1:0);
                    material.SetFloat("_ProbeBackFlip",f.backFaceNormalFlip);material.SetFloat("_ProbeBias",f.nativeSampleBias);
                    material.SetFloat("_ProbeNormalMode",f.normalMode);material.SetFloat("_ProbeMetadataA",f.metadataA);
                    normal.SetPixel(0,0,new Color(f.N[0],f.N[1],f.N[2],f.N[3]));normal.Apply(false,false);
                    var e=f.expected;
                    for(int phase=mapped?0:2;phase<6;phase++)
                    {
                        Vector4 expected=phase==0?V(e.tangentNormal,1):phase==1?V(e.rawCombined,1):phase==2?V(e.signedMapped,e.sourceFacingFactor):
                            phase==3?V(e.normalizedMaterial,1):phase==4?V(e.encodedMetadata):V(e.quantizedR10G10B10A2);
                        bool packed=phase==5;material.SetFloat("_ProbePhase",packed?4:phase);
                        Vector4 actual=Draw(packed?packedTarget:floatTarget);Check(f,phase,packed,actual,expected);
                    }
                }
                Need(report.gpuDraws==570&&report.geometricFixtures==30&&report.mappedFixtures==75,"Some source normal cutpoints were not executed.");
                report.passed=true;
                Debug.Log("ZMD_SURFACE_PREGB_NORMAL_"+(production?"PRODUCTION":"CANDIDATE")+"_PASS draws="+report.gpuDraws+" floatMax="+report.maxFloatError.ToString("R")+" packedMax="+report.maxPackedError.ToString("R"));
                Vector4 Draw(RenderTexture target)
                {
                    command.Clear();command.SetRenderTarget(target);command.ClearRenderTarget(false,true,Color.clear);command.SetViewport(new Rect(0,0,1,1));
                    command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);report.gpuDraws++;CheckShader(shader);
                    var request=AsyncGPUReadback.Request(target,0);request.WaitForCompletion();Need(!request.hasError,"Raw native normal target readback failed.");
                    int bytes=request.GetData<byte>().Length;
                    if(target==packedTarget)
                    {
                        Need(bytes==4,"R10G10B10A2 must be exactly four native bytes per pixel.");uint value=request.GetData<uint>()[0];
                        return new Vector4((value&1023u)/1023f,((value>>10)&1023u)/1023f,((value>>20)&1023u)/1023f,(value>>30)/3f);
                    }
                    Need(bytes==16,"RGBAFloat must be exactly sixteen native bytes per pixel.");var rgba=request.GetData<float>();
                    return new Vector4(rgba[0],rgba[1],rgba[2],rgba[3]);
                }
                void Check(Fixture fixture,int phase,bool packed,Vector4 actual,Vector4 expected)
                {
                    float error=0;for(int lane=0;lane<4;lane++){Need(float.IsFinite(actual[lane]),"Non-finite normal "+fixture.name);error=Mathf.Max(error,Mathf.Abs(actual[lane]-expected[lane]));}
                    if(packed)report.maxPackedError=Mathf.Max(report.maxPackedError,error);else report.maxFloatError=Mathf.Max(report.maxFloatError,error);
                    report.rows.Add(new Row{name=fixture.name,phase=Phases[phase],normalMode=fixture.normalMode,sourcePixelSHA256=fixture.sourcePixelSHA256,
                        targetFormat=packed?packedTarget.graphicsFormat.ToString():floatTarget.graphicsFormat.ToString(),expected=expected,actual=actual,maxAbsError=error});
                    Need(error<=(packed?PackedTolerance:FloatTolerance),fixture.name+" "+Phases[phase]+" differs from original source: "+error.ToString("R"));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Dispose();RenderTexture.active=oldActive;ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSRGB;
                if(floatTarget!=null){floatTarget.Release();Object.DestroyImmediate(floatTarget);}if(packedTarget!=null){packedTarget.Release();Object.DestroyImmediate(packedTarget);}
                if(readback!=null)Object.DestroyImmediate(readback);if(normal!=null)Object.DestroyImmediate(normal);if(material!=null)Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(report,true)+"\n");
            }
        }
        static Vector4 V(float[] value,float? w=null)
        {Need(value!=null&&(value.Length==3||value.Length==4),"Raw float3/4 required.");return new Vector4(value[0],value[1],value[2],w??(value.Length==4?value[3]:0));}
        static string SHA(string path)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShader(Shader shader){foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}

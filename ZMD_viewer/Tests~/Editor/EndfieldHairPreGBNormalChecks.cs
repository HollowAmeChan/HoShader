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
    /// <summary>Selected source Hair PreGB normal arithmetic and format
    /// cutpoints. No scene open/save/exit, source carrier or attachment writer.</summary>
    public static class EndfieldHairPreGBNormalChecks
    {
        const string PS="418e85975308d76a328bac37488ce2ef4c7985818a8eeb9ed8c04637c9eaa0c6";
        const float FloatTolerance=3e-6f;
        // A bounded one-code-value tolerance separates source arithmetic from
        // ten-bit round-boundary changes. Exact observed errors remain recorded.
        const float PackedTolerance=1f/1023f+1e-7f;
        [Serializable]sealed class Evidence{public string path,sha256;}
        [Serializable]sealed class Program{public string runtimeHash;public Evidence source;}
        [Serializable]sealed class Expected
        {
            public float[] tangentNormal,rawCombined,signedMapped,normalizedMaterial,encodedMetadata,quantizedR10G10B10A2;
            public float sourceFacingFactor;
        }
        [Serializable]sealed class Fixture
        {
            public string name;public bool frontFace,sourceDomainValid;
            public float[] rawNormal,rawTangent,HN,sharedBaseUV;
            public float bumpScale,backFaceNormalFlip,nativeSampleBias;public Expected expected;
        }
        [Serializable]sealed class Document
        {
            public string schema;public bool passed;public Program pixelProgram;public Evidence candidateHLSL,reusedHairCore;
            public int selectedNativeEntry,selectedReflectionEntry,fixtureCount,expectedDrawsPerFixture,totalExpectedDraws;
            public Fixture[] fixtures;
        }
        [Serializable]sealed class Row
        {public string name,phase,targetFormat;public Vector4 expected,actual;public float maxAbsError;}
        [Serializable]sealed class Report
        {
            public string schema="endfield-hair-pregb-normal-candidate-gpu-v1";
            public string scope="Tests-only Ardelia Hair PreGB native730/ref696 source arithmetic at explicitly injected decoded HN RGBA and raw interpolated N/T cutpoints. Five RGBAFloat outputs test RG tangent decode, raw TBN combination, first normalization/facing, second normalization, XZY oct and o3 BA0,1 against independently interpreted original PS instructions. A sixth physical A2B10G10R10_UNormPack32 target uses direct four-byte AsyncGPUReadback and explicit bit decoding to check format transport with at most one ten-bit code-value tolerance, reporting actual errors. Constant linear RGBAFloat HN samples exercise SampleBias/RG swizzle but do not establish original BC7 texels, mip/filter precision or source Brow clip. No skinning/carrier, current-camera normal attachment, geometry, full PS or frame parity is claimed.";
            public string unity,graphicsApi,fixtureSchema,fixtureSHA256,candidateSHA256,reusedHairCoreSHA256,productionKernelSHA256,error;
            public bool passed,productionKernelTested,sourceCarrierProduced,sourceSamplerPixelsProven,materialNormalAttachmentProduced,wholeOpaqueOutlineReady;
            public int fixtures,gpuDraws,expectedDraws;
            public float floatTolerance=FloatTolerance,packedTolerance=PackedTolerance,maxFloatError,maxPackedError;
            public List<Row> rows=new List<Row>();
        }
        static readonly string[] Phases={"HN RG tangent decode, Z before XY scale","raw nonunit interpolated TBN combination",
            "first normalization and authored facing factor","second material-normal normalization",
            "source XZY oct and o3 BA0,1","physical R10G10B10A2 transport"};

        public static void Run()=>RunKernel(false);
        public static void RunProduction()=>RunKernel(true);
        static void RunKernel(bool production)
        {
            var report=new Report{unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString(),productionKernelTested=production};
            if(production)report.scope+=" Production mode directly includes the real Runtime EndfieldHairPreGBNormal module; it does not substitute the candidate implementation or publish scene-frame validity.";
            string input=Environment.GetEnvironmentVariable("ENDFIELD_HAIR_PREGB_NORMAL_FIXTURES");
            if(string.IsNullOrWhiteSpace(input))input="TestResults/ArdeliaFurSource/hair-pregb-normal-original-fixtures.json";
            string output="TestResults/ArdeliaFurSource/hair-pregb-normal-"+(production?"production":"candidate")+"-gpu.json";
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSRGB=GL.sRGBWrite;var oldActive=RenderTexture.active;
            Material material=null;RenderTexture floatTarget=null,packedTarget=null;Texture2D readback=null,hn=null;CommandBuffer command=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use sole original Viewer D3D11.");
                Need(File.Exists(input),"Generate original Hair PreGB normal fixtures first.");
                var data=JsonUtility.FromJson<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-hair-pregb-normal-original-fixtures-v1"
                    &&data.pixelProgram?.source?.sha256==PS&&data.selectedNativeEntry==730&&data.selectedReflectionEntry==696,
                    "Selected original Hair PreGB program identity changed.");
                Need(data.fixtureCount==31&&data.fixtures?.Length==31&&data.expectedDrawsPerFixture==6&&data.totalExpectedDraws==186,
                    "The bounded31 source-domain fixture set is incomplete.");
                report.fixtureSchema=data.schema;report.fixtureSHA256=SHA(input);report.fixtures=data.fixtureCount;report.expectedDraws=data.totalExpectedDraws;
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/HairPreGBNormal");
                Need(shader!=null&&shader.isSupported,"Stage Hair PreGB test shader and candidate HLSL together.");
                string candidate=Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)),"EndfieldHairPreGBNormalCandidate.hlsl");
                Need(File.Exists(candidate)&&SHA(candidate)==data.candidateHLSL.sha256,"Candidate identity changed.");
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldHairCore.hlsl");
                string kernel=package==null?null:Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldHairCore.hlsl");
                Need(kernel!=null&&File.Exists(kernel)&&SHA(kernel)==data.reusedHairCore.sha256,"Reused actual Hair RG core changed.");
                report.candidateSHA256=SHA(candidate);report.reusedHairCoreSHA256=SHA(kernel);
                if(production)
                {
                    string productionKernel=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldHairPreGBNormal.hlsl");
                    Need(File.Exists(productionKernel),"Production Hair PreGB kernel is unavailable.");report.productionKernelSHA256=SHA(productionKernel);
                }
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                if(production)material.EnableKeyword("ENDFIELD_HAIR_PREGB_NORMAL_PRODUCTION");
                ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                floatTarget=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
                    {hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};
                packedTarget=new RenderTexture(new RenderTextureDescriptor(1,1)
                    {graphicsFormat=GraphicsFormat.A2B10G10R10_UNormPack32,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,sRGB=false})
                    {hideFlags=HideFlags.HideAndDontSave};
                Need(floatTarget.Create()&&packedTarget.Create(),"Could not create float/physical packed normal targets.");
                Need(packedTarget.graphicsFormat==GraphicsFormat.A2B10G10R10_UNormPack32,"Packed target format changed.");
                readback=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
                hn=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true)
                    {hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
                material.SetTexture("_ProbeHN",hn);command=new CommandBuffer{name="Original Hair PreGB HN RG / raw TBN / facing / oct"};
                foreach(var f in data.fixtures)
                {
                    Need(f.sourceDomainValid&&f.expected!=null,"Do not fabricate an undefined source normal domain.");
                    material.SetVector("_ProbeRawNormal",V(f.rawNormal));material.SetVector("_ProbeRawTangent",V(f.rawTangent));
                    material.SetVector("_ProbeUV",new Vector4(f.sharedBaseUV[0],f.sharedBaseUV[1],0,0));
                    material.SetFloat("_ProbeScale",f.bumpScale);material.SetFloat("_ProbeFrontFace",f.frontFace?1:0);
                    material.SetFloat("_ProbeBackFlip",f.backFaceNormalFlip);material.SetFloat("_ProbeBias",f.nativeSampleBias);
                    hn.SetPixel(0,0,new Color(f.HN[0],f.HN[1],f.HN[2],f.HN[3]));hn.Apply(false,false);
                    var e=f.expected;var expected=new[]{V(e.tangentNormal,1),V(e.rawCombined,1),V(e.signedMapped,e.sourceFacingFactor),
                        V(e.normalizedMaterial,1),V(e.encodedMetadata),V(e.quantizedR10G10B10A2)};
                    for(int phase=0;phase<6;phase++)
                    {
                        bool packed=phase==5;material.SetFloat("_ProbeMode",packed?4:phase);
                        Vector4 actual=Draw(packed?packedTarget:floatTarget);
                        Check(f.name,Phases[phase],packed,actual,expected[phase]);
                    }
                }
                Need(report.gpuDraws==report.expectedDraws,"Some normal cutpoints were not executed.");report.passed=true;
                Debug.Log("ZMD_HAIR_PREGB_NORMAL_"+(production?"PRODUCTION":"CANDIDATE")+"_PASS draws="+report.gpuDraws+" floatMax="+report.maxFloatError.ToString("R")+" packedMax="+report.maxPackedError.ToString("R"));

                Vector4 Draw(RenderTexture target)
                {
                    command.Clear();command.SetRenderTarget(target);command.ClearRenderTarget(false,true,Color.clear);
                    command.SetViewport(new Rect(0,0,1,1));command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                    Graphics.ExecuteCommandBuffer(command);report.gpuDraws++;CheckShader(shader);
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
                void Check(string name,string phase,bool packed,Vector4 actual,Vector4 expected)
                {
                    float error=0;for(int lane=0;lane<4;lane++)
                    {Need(float.IsFinite(actual[lane]),"Non-finite source-domain normal "+name+" "+phase);error=Mathf.Max(error,Mathf.Abs(actual[lane]-expected[lane]));}
                    if(packed)report.maxPackedError=Mathf.Max(report.maxPackedError,error);else report.maxFloatError=Mathf.Max(report.maxFloatError,error);
                    report.rows.Add(new Row{name=name,phase=phase,targetFormat=packed?packedTarget.graphicsFormat.ToString():floatTarget.graphicsFormat.ToString(),actual=actual,expected=expected,maxAbsError=error});
                    Need(error<=(packed?PackedTolerance:FloatTolerance),name+" "+phase+" differs from original source: "+error.ToString("R"));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Dispose();RenderTexture.active=oldActive;ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSRGB;
                if(floatTarget!=null){floatTarget.Release();Object.DestroyImmediate(floatTarget);}if(packedTarget!=null){packedTarget.Release();Object.DestroyImmediate(packedTarget);}
                if(readback!=null)Object.DestroyImmediate(readback);if(hn!=null)Object.DestroyImmediate(hn);if(material!=null)Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,JsonUtility.ToJson(report,true)+"\n");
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

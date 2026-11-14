using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Complete-image comparison of the native LUT consumer against original Uber304.</summary>
    public static class EndfieldNativePostConsumerChecks
    {
        [Serializable] sealed class TextureInput { public string path,sha256,format; public int width,height,bytes; }
        [Serializable] sealed class Fixture
        {
            public string name,candidate,originalInput,originalInputSha256,originalReport,originalReportSha256,expected,expectedSha256;
            public int width,height; public int[] flips; public bool orientationControl;
            public TextureInput source,lut;
            public float[] screenSize,exposure,lutParams,vignette1,vignette2,vignetteColor,split0,split1,split2;
        }
        [Serializable] sealed class Fixtures
        {
            public string schema,experiments,experimentsSha256,originalPixelShaderSha256;
            public float absoluteTolerance,relativeTolerance;
            public bool bloomDisabled,exposureIsControlled,environmentWinnerObserved,originalGameFrame;
            public Fixture[] rows;
        }
        [Serializable] sealed class Observation
        {
            public string name,candidate,expectedSha256,sourceSha256,lutSha256,outputExr,outputExrSha256;
            public bool passed; public long comparedComponents,nonfiniteComponents,failedComponents;
            public float maximumAbsoluteError,maximumAlphaError; public int firstFailedPixel=-1;
        }
        [Serializable] sealed class Result
        {
            public string schema="endfield-native-post-consumer-checks-v1",startedUtc,completedUtc,device,api,colorSpace,fixtures,fixturesSha256,error;
            public bool passed,readbackRowsTopDown,bloomDisabled=true,environmentWinnerObserved=false,originalGameFrame=false;
            public string outputDomain="Encoded sRGB including original dither; non-sRGB float render target; no second encoding.";
            public string shaderPath,shaderSha256,corePath,coreSha256;
            public int formalDraws,transportDraws,negativeDraws; public float doubleEncodingError;
            public List<Observation> rows=new List<Observation>();
        }
        const float AbsoluteTolerance=2e-5f,RelativeTolerance=2e-5f;
        static string output;
        static Result result;
        static Material material,transport;
        static readonly string[] Properties={"ScreenSize","Exposure","LutParams","Vignette1","Vignette2","VignetteColor","Split0","Split1","Split2"};

        [MenuItem("HoShader/Endfield/Validate original native post consumer")]
        public static void Run()
        {
            result=new Result{startedUtc=DateTime.UtcNow.ToString("O"),device=SystemInfo.graphicsDeviceName,
                api=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString()};
            try
            {
                Require(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Original comparison requires D3D11.");
                string[] args=Environment.GetCommandLineArgs(); int at=Array.IndexOf(args,"-endfieldNativePostManifest");
                Require(at>=0&&at+1<args.Length,"Missing -endfieldNativePostManifest.");
                result.fixtures=Path.GetFullPath(args[at+1]);result.fixturesSha256=Hash(result.fixtures);
                var fixtures=JsonUtility.FromJson<Fixtures>(File.ReadAllText(result.fixtures));
                Require(fixtures.schema=="endfield-original-post-consumer-fixtures-v1"&&fixtures.rows?.Length>=4,"Unexpected fixture contract.");
                Require(fixtures.absoluteTolerance==AbsoluteTolerance&&fixtures.relativeTolerance==RelativeTolerance,"Changed fixed tolerance.");
                Require(fixtures.bloomDisabled&&fixtures.exposureIsControlled&&!fixtures.environmentWinnerObserved&&!fixtures.originalGameFrame,"Unsupported post authority claim.");
                Require(Hash(fixtures.experiments)==fixtures.experimentsSha256,"Original experiments changed.");
                output=Path.GetFullPath("TestResults/NativePostConsumerChecks/"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
                Require(!Directory.Exists(output),"Output directory exists.");Directory.CreateDirectory(output);
                ShaderUtil.allowAsyncCompilation=false;
                Shader shader=Shader.Find("Hidden/HoShader/Endfield/NativePost");Require(shader!=null,"Native post consumer shader missing.");
                string asset=AssetDatabase.GetAssetPath(shader);
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(asset);
                Require(package!=null,"Native post shader must come from the package.");
                result.shaderPath=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldNativePost.shader");result.shaderSha256=Hash(result.shaderPath);
                result.corePath=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldNativePostCore.hlsl");result.coreSha256=Hash(result.corePath);
                material=new Material(shader);ShaderUtil.CompilePass(material,0,true);
                Require(!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity==ShaderCompilerMessageSeverity.Error),"Native post compile error.");
                CreateTransport();CalibrateReadback();
                foreach(var row in fixtures.rows)Observe(row);
                Require(result.doubleEncodingError>.03f,"GPU second-encoding negative was not rejected.");
                result.passed=result.rows.Count==fixtures.rows.Length&&result.rows.All(r=>r.passed);
                Require(result.passed,"Native post consumer differs from unchanged original program.");
            }
            catch(Exception error){result.error=error.ToString();result.passed=false;Debug.LogException(error);}
            finally
            {
                if(material!=null)Object.DestroyImmediate(material);if(transport!=null)Object.DestroyImmediate(transport);
                result.completedUtc=DateTime.UtcNow.ToString("O");
                if(output!=null)File.WriteAllText(Path.Combine(output,"native-post-consumer-checks.json"),JsonUtility.ToJson(result,true));
                Debug.Log("ENDFIELD_NATIVE_POST_CONSUMER "+(result.passed?"PASS ":"FAIL ")+output);
                if(Application.isBatchMode)EditorApplication.Exit(result.passed?0:1);
            }
        }
        static void Observe(Fixture fixture)
        {
            Require(Hash(fixture.originalInput)==fixture.originalInputSha256&&Hash(fixture.originalReport)==fixture.originalReportSha256,"Original input/report changed.");
            Require(Hash(fixture.expected)==fixture.expectedSha256,"Original output changed.");
            var row=new Observation{name=fixture.name,candidate=fixture.candidate,expectedSha256=fixture.expectedSha256,
                sourceSha256=fixture.source.sha256,lutSha256=fixture.lut.sha256};result.rows.Add(row);
            Texture2D source=null,lut=null;
            try
            {
                source=Load(fixture.source,TextureFormat.RGBAFloat);lut=Load(fixture.lut,TextureFormat.RGBAHalf);
                material.SetTexture("_InputTexture",source);material.SetTexture("_LogLut2D",lut);
                var vectors=new[]{fixture.screenSize,fixture.exposure,fixture.lutParams,fixture.vignette1,fixture.vignette2,fixture.vignetteColor,fixture.split0,fixture.split1,fixture.split2};
                for(int i=0;i<Properties.Length;i++){Require(vectors[i]?.Length==4,"Missing raw vector.");material.SetVector("_NativePost"+Properties[i],new Vector4(vectors[i][0],vectors[i][1],vectors[i][2],vectors[i][3]));}
                Require(fixture.flips?.Length==2,"Missing explicit source vertex flips.");
                material.SetVector("_NativePostVertexFlip",new Vector4(fixture.flips[0],fixture.flips[1],0,0));
                byte[] expectedBytes=File.ReadAllBytes(fixture.expected);var expected=new float[expectedBytes.Length/4];Buffer.BlockCopy(expectedBytes,0,expected,0,expectedBytes.Length);
                Require(expected.Length==fixture.width*fixture.height*4,"Wrong expected extent.");
                var actual=Draw(material,0,fixture.width,fixture.height,out byte[] exr);result.formalDraws++;
                row.outputExr=Path.Combine(output,fixture.name+".exr");File.WriteAllBytes(row.outputExr,exr);row.outputExrSha256=Hash(row.outputExr);
                row.comparedComponents=expected.Length;
                for(int y=0;y<fixture.height;y++)for(int x=0;x<fixture.width;x++)for(int c=0;c<4;c++)
                {
                    int index=(y*fixture.width+x)*4+c;
                    int actualIndex=((result.readbackRowsTopDown?y:fixture.height-1-y)*fixture.width+x)*4+c;
                    float a=actual[actualIndex],e=expected[index],error=Mathf.Abs(a-e);
                    if(!float.IsFinite(a)||!float.IsFinite(e)){row.nonfiniteComponents++;error=float.PositiveInfinity;}
                    row.maximumAbsoluteError=Mathf.Max(row.maximumAbsoluteError,error);if(c==3)row.maximumAlphaError=Mathf.Max(row.maximumAlphaError,error);
                    if(error>AbsoluteTolerance+RelativeTolerance*Mathf.Abs(e)){row.failedComponents++;if(row.firstFailedPixel<0)row.firstFailedPixel=index/4;}
                }
                row.passed=row.nonfiniteComponents==0&&row.failedComponents==0;
                if(result.negativeDraws==0&&fixture.orientationControl)
                {
                    var actualTexture=new Texture2D(fixture.width,fixture.height,TextureFormat.RGBAFloat,false,true);
                    try
                    {
                        // Draw() returns raw GPU-readback rows. Normalize them through
                        // the independently measured coordinate marker, not oracle fit.
                        var topDown=new float[actual.Length];int stride=fixture.width*4;
                        for(int y=0;y<fixture.height;y++)Array.Copy(actual,(result.readbackRowsTopDown?y:fixture.height-1-y)*stride,topDown,y*stride,stride);
                        var bytes=new byte[topDown.Length*4];Buffer.BlockCopy(topDown,0,bytes,0,bytes.Length);actualTexture.LoadRawTextureData(bytes);actualTexture.Apply(false,false);
                        transport.SetTexture("_InputTexture",actualTexture);
                        var negative=Draw(transport,1,fixture.width,fixture.height,out byte[] negativeExr);result.negativeDraws++;
                        File.WriteAllBytes(Path.Combine(output,"negative-double-encoding.exr"),negativeExr);
                        for(int y=0;y<fixture.height;y++)for(int x=0;x<fixture.width;x++)for(int c=0;c<3;c++)
                        {
                            int index=(y*fixture.width+x)*4+c,ni=((result.readbackRowsTopDown?y:fixture.height-1-y)*fixture.width+x)*4+c;
                            result.doubleEncodingError=Mathf.Max(result.doubleEncodingError,Mathf.Abs(negative[ni]-expected[index]));
                        }
                    }
                    finally{Object.DestroyImmediate(actualTexture);}
                }
                Debug.Log("POST_CONSUMER_ROW "+row.name+" pass="+row.passed+" max="+row.maximumAbsoluteError+" failed="+row.failedComponents);
            }
            finally{if(source!=null)Object.DestroyImmediate(source);if(lut!=null)Object.DestroyImmediate(lut);}
        }
        static Texture2D Load(TextureInput input,TextureFormat format)
        {
            Require(Hash(input.path)==input.sha256,"Original texture changed.");byte[] bytes=File.ReadAllBytes(input.path);
            Require(bytes.Length==input.bytes&&bytes.Length==input.width*input.height*(format==TextureFormat.RGBAFloat?16:8),"Texture extent changed.");
            var texture=new Texture2D(input.width,input.height,format,false,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            texture.LoadRawTextureData(bytes);texture.Apply(false,false);return texture;
        }
        static float[] Draw(Material mat,int pass,int width,int height,out byte[] exr)
        {
            var target=new RenderTexture(width,height,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=1};target.Create();
            var read=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);var previous=RenderTexture.active;
            try
            {
                using(var command=new CommandBuffer())
                {command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,width,height));command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));command.DrawProcedural(Matrix4x4.identity,mat,pass,MeshTopology.Triangles,3);Graphics.ExecuteCommandBuffer(command);}
                RenderTexture.active=target;read.ReadPixels(new Rect(0,0,width,height),0,0);read.Apply(false,false);
                exr=read.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat);byte[] bytes=read.GetRawTextureData<byte>().ToArray();
                var data=new float[bytes.Length/4];Buffer.BlockCopy(bytes,0,data,0,bytes.Length);return data;
            }
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(read);}
        }
        static void CalibrateReadback()
        {
            const int w=17,h=13;var values=Draw(transport,0,w,h,out byte[] markerExr);result.transportDraws++;
            File.WriteAllBytes(Path.Combine(output,"transport-sv-position.exr"),markerExr);
            result.readbackRowsTopDown=Mathf.Abs(values[1]-.5f)<.001f;
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {int at=(y*w+x)*4;Require(Mathf.Abs(values[at]-(x+.5f))<.001f&&Mathf.Abs(values[at+1]-((result.readbackRowsTopDown?y:h-1-y)+.5f))<.001f,"Independent SV_Position readback calibration failed.");}
        }
        static void CreateTransport()
        {
            const string path="Assets/EndfieldNativePostChecks/Transport.shader";
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path,@"Shader ""Hidden/EndfieldTests/PostTransport"" { SubShader { Cull Off ZWrite Off ZTest Always
HLSLINCLUDE
#include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl""
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativePostCore.hlsl""
TEXTURE2D(_InputTexture);
struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
V vert(uint id:SV_VertexID){V o;float2 uv=float2((id<<1u)&2u,id&2u);o.p=float4(uv*float2(2,-2)+float2(-1,1),.5,1);o.uv=uv;return o;}
float4 marker(V i):SV_Target{return float4(i.p.xy,1,1);}
float4 twice(V i):SV_Target{float4 c=SAMPLE_TEXTURE2D_LOD(_InputTexture,sampler_LinearClamp,i.uv,0);return float4(EndfieldNativePostEncode(c.rgb),c.a);}
ENDHLSL
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex vert
#pragma fragment marker
ENDHLSL }
Pass { HLSLPROGRAM
#pragma target 4.5
#pragma vertex vert
#pragma fragment twice
ENDHLSL }
} }");
            AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceSynchronousImport);
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(path);Require(shader!=null,"Transport probe missing.");transport=new Material(shader);
            ShaderUtil.CompilePass(transport,0,true);ShaderUtil.CompilePass(transport,1,true);
        }
        static string Hash(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","");}
        static void Require(bool state,string message){if(!state)throw new InvalidDataException(message);}
    }
}

#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>RunKernelProduction needs the new owner Runtime module only.
    /// RunProduction additionally requires the actual fourth PreGB MRT caller.
    /// Neither entry opens/saves a scene or exits the resident editor.</summary>
    public static class EndfieldNativePreGBOwnerChecks
    {
        const string Output="TestResults/ArdeliaFurSource/RoleReceiver";
        const string Fixtures=Output+"/native-owner-original-fixtures.json";
        const string Module="../../../ZMD_URP/Runtime/Shaders/EndfieldNativePreGBOwner.hlsl";
        const string Probe="Hidden/HoShader/Endfield/Tests/NativePreGBOwnerChecks";
        static readonly GraphicsFormat R10=GraphicsFormat.A2B10G10R10_UNormPack32;
        static readonly int Packed=Shader.PropertyToID("_EndfieldNativePreGBOwnerPacked"),ProbePacked=Shader.PropertyToID("_ProbeOwnerBits");
        [Serializable] sealed class Proof{public string path,sha256;public long bytes;}
        [Serializable] sealed class Program{public string runtimeHash;public Proof source;}
        [Serializable] sealed class Window{public Proof pool;public long offsetBytes;public int lengthBytes;public string windowSHA256;}
        [Serializable] sealed class Fixture
        {public string name,kind,sourcePS,expectedRawHex;public int @event;public uint word;public float[] expectedRGBA,expectedLoadedRGBA;public int[] expectedCodes;}
        [Serializable] sealed class Input{public string schema;public bool passed;public Proof producer,sourceAudit;public Program[] sourcePrograms;public Window[] physicalOwnerWindows;public Fixture[] fixtures;}
        [Serializable] sealed class Row
        {
            public string name,sourcePS,rawHex;public int @event;public uint word,actualWord;public bool actualFourthMRT,passed;
            public Vector4 actualUnquantizedRGBA,actualLoadedRGBA,actualLoadedCodes;
            public float encodedMaxError,loadedMaxError;public string[] unchangedFirstThreeRaw;
        }
        [Serializable] sealed class DescriptorRow{public string name,error;public bool expectedAccepted,accepted;}
        [Serializable] sealed class Report
        {
            public string schema="endfield-native-pregb-owner-production-v1";
            public string scope="Actual Runtime owner encoder versus original instruction fixtures:52 source contexts (ten physical owner258 draws and seven all-channel words on each of six original PSs). Native Float32 arithmetic target, native R10 raw4byte store and independent PS Texture2D.Load/code reassembly are observed. Optional integration uses the real Character EndfieldNativePreGBNormal pass with four native MRTs and a controlled geometric no-map Face quad; original ten material/mesh/clip/stencil scene input publication remains separate. Owner-only changes must leave first three native MRTs byte-identical. Existing production native-role texture validator rejects incompatible descriptors. No source game owner texels, source whole shader/raster/frame or RenderGraph publication claim. Never loads/saves/installs a scene or exits.";
            public string error,graphicsApi,fixtureSHA256,moduleSHA256;public bool passed,actualFourthMRTRequested,r10SampleQuery,r10LinearQuery;
            public int draws,kernelCases,actualFourthMRTCases,nativeReadbacks;public float maximumEncodedError,maximumLoadedError;
            public List<Row> rows=new List<Row>();public List<DescriptorRow> descriptors=new List<DescriptorRow>();
        }
        sealed class FieldsOnly:DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type,MemberSerialization memberSerialization)
                =>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Select(field=>base.CreateProperty(field,MemberSerialization.Fields)).ToList();
        }
        public static void RunKernelProduction()=>Run(false);
        public static void RunProduction()=>Run(true);

        static void Run(bool integration)
        {
            var report=new Report{actualFourthMRTRequested=integration,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            bool oldAsync=ShaderUtil.allowAsyncCompilation;int oldPacked=Shader.GetGlobalInteger(Packed),oldProbe=Shader.GetGlobalInteger(ProbePacked);
            Vector4 oldState=Shader.GetGlobalVector("_EndfieldOutlineMaterialNormalState");Matrix4x4 oldVP=Shader.GetGlobalMatrix("_EndfieldOutlineMaterialNormalRasterVP");
            Texture oldTexture=Shader.GetGlobalTexture("_ProbeOwnerTexture");
            var textures=new List<RenderTexture>();Material probe=null,actual=null;Mesh quad=null;CommandBuffer command=null;
            var checkedFiles=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.supportedRenderTargetCount>=4&&SystemInfo.supportsAsyncGPUReadback,"Use sole original D3D11 project with four MRT outputs and async readback.");
                Need(BitConverter.IsLittleEndian&&SystemInfo.IsFormatSupported(R10,GraphicsFormatUsage.Render),"Require native low-R10 render format; do not swap to A2R10/RGBA8/sRGB.");
                report.r10SampleQuery=SystemInfo.IsFormatSupported(R10,GraphicsFormatUsage.Sample);report.r10LinearQuery=SystemInfo.IsFormatSupported(R10,GraphicsFormatUsage.Linear);
                byte[] bytes=File.ReadAllBytes(Fixtures);report.fixtureSHA256=Hash(bytes);var input=JsonConvert.DeserializeObject<Input>(System.Text.Encoding.UTF8.GetString(bytes));
                Need(input?.schema=="endfield-native-pregb-owner-original-v1"&&input.passed&&input.fixtures?.Length==52&&input.sourcePrograms?.Length==6&&input.physicalOwnerWindows?.Length==10,"Regenerate independent original owner fixtures.");
                CheckProof(input.producer);CheckProof(input.sourceAudit);foreach(var program in input.sourcePrograms){CheckProof(program.source);Need(FNV(File.ReadAllBytes(program.source.path))==program.runtimeHash,"Original selected owner PS FNV changed.");}
                foreach(var window in input.physicalOwnerWindows)
                {
                    CheckProof(window.pool);var cb=new byte[window.lengthBytes];using(var stream=File.OpenRead(window.pool.path)){stream.Seek(window.offsetBytes,SeekOrigin.Begin);int done=0;while(done<cb.Length){int read=stream.Read(cb,done,cb.Length-done);Need(read>0,"Source owner CB truncated.");done+=read;}}
                    Need(Hash(cb)==window.windowSHA256&&BitConverter.ToUInt32(cb,88)==258,"Physical owner258 field/window changed.");
                }
                Need(File.Exists(Module),"Runtime owner module must be implemented before GPU execution.");report.moduleSHA256=Hash(File.ReadAllBytes(Module));
                ShaderUtil.allowAsyncCompilation=false;var shader=Shader.Find(Probe);Need(shader!=null,"Stage the owner encode/load probe shader.");
                probe=new Material(shader){hideFlags=HideFlags.HideAndDontSave};ShaderUtil.CompilePass(probe,0,true);ShaderUtil.CompilePass(probe,1,true);Check(shader);
                var floatTarget=Make(GraphicsFormat.R32G32B32A32_SFloat);var ownerTarget=Make(R10);
                var loadTargets=new[]{Make(GraphicsFormat.R32G32B32A32_SFloat),Make(GraphicsFormat.R32G32B32A32_SFloat)};
                command=new CommandBuffer{name="Original owner encode/store/load and actual fourth MRT"};
                CheckDescriptors(ownerTarget,floatTarget);
                foreach(var fixture in input.fixtures)
                {
                    ValidateFixture(fixture);
                    DrawEncode(floatTarget,fixture.word);Vector4 rawFloat=Float4(Read(floatTarget));
                    DrawEncode(ownerTarget,fixture.word);byte[] raw=Read(ownerTarget);var loaded=Load(ownerTarget);
                    var row=new Row{name=fixture.name,@event=fixture.@event,sourcePS=fixture.sourcePS,word=fixture.word,actualWord=Word(raw),rawHex=Hex(raw),
                        actualUnquantizedRGBA=rawFloat,actualLoadedRGBA=loaded[0],actualLoadedCodes=loaded[1],encodedMaxError=Error(rawFloat,V4(fixture.expectedRGBA)),loadedMaxError=Error(loaded[0],V4(fixture.expectedLoadedRGBA))};
                    report.rows.Add(row);Need(row.encodedMaxError==0,"Production literal owner encode differs from original float32: "+row.name);
                    ValidateTyped(row,fixture);row.passed=true;report.kernelCases++;
                    report.maximumEncodedError=Mathf.Max(report.maximumEncodedError,row.encodedMaxError);report.maximumLoadedError=Mathf.Max(report.maximumLoadedError,row.loadedMaxError);
                }
                if(integration)
                {
                    var character=Shader.Find("HoShader/Endfield/URP/Character");Need(character!=null,"Character shader absent.");actual=new Material(character){hideFlags=HideFlags.HideAndDontSave};
                    Set("_MaterialType",2);Set("_Surface",0);Set("_Cull",0);Set("_UseBumpMap",0);Set("_UseSpecBumpMap",0);Set("_BackFaceNormalFlip",1);
                    Set("_NativePreGBNormalMode",2);Set("_NativePreGBClipMode",0);Set("_NativePreGBStencilRef",4);Set("_NativePreGBStencilReadMask",255);Set("_NativePreGBStencilWriteMask",255);Set("_NativePreGBStencilComp",(int)CompareFunction.Always);
                    int pass=actual.FindPass("EndfieldNativePreGBNormal");Need(pass>=0,"Actual PreGB pass missing.");ShaderUtil.CompilePass(actual,pass,true);Check(character);
                    quad=new Mesh{hideFlags=HideFlags.HideAndDontSave};quad.vertices=new[]{new Vector3(-1,-1,.5f),new Vector3(-1,1,.5f),new Vector3(1,1,.5f),new Vector3(1,-1,.5f)};
                    quad.normals=Enumerable.Repeat(Vector3.up,4).ToArray();quad.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();quad.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};quad.triangles=new[]{0,1,2,0,2,3};
                    var mrt=new[]{Make(R10),Make(GraphicsFormat.R8_UNorm),Make(GraphicsFormat.R32_SFloat),ownerTarget};
                    var depth=Make(GraphicsFormat.D32_SFloat_S8_UInt,true);byte[][] firstThree=null;
                    var integrated=input.fixtures.Where(x=>x.kind=="actual-source-owner").Concat(input.fixtures.GroupBy(x=>x.word).Select(x=>x.First())).ToArray();
                    Need(integrated.Length==17,"The ten physical owner bindings plus seven codeword integration controls changed.");
                    foreach(var fixture in integrated)
                    {
                        command.Clear();command.SetRenderTarget(mrt.Select(x=>new RenderTargetIdentifier(x)).ToArray(),depth.depthBuffer);
                        // Synthetic identity clip domain follows the existing
                        // PreGB pass micro contract, independently of scene far0.
                        command.ClearRenderTarget(RTClearFlags.All,Color.clear,1,0);command.SetViewport(new Rect(0,0,1,1));
                        command.SetGlobalVector("_EndfieldOutlineMaterialNormalState",new Vector4(1,1,1,0));command.SetGlobalMatrix("_EndfieldOutlineMaterialNormalRasterVP",Matrix4x4.identity);
                        command.SetGlobalInteger(Packed,unchecked((int)fixture.word));command.DrawMesh(quad,Matrix4x4.identity,actual,0,pass);Graphics.ExecuteCommandBuffer(command);report.draws++;Check(character);
                        byte[][] output=mrt.Select(Read).ToArray();Need(output[1].Length==1&&output[1][0]==255&&output[2].Length==4&&BitConverter.ToSingle(output[2],0)==.5f,"Actual controlled native normal/coverage/depth did not draw.");
                        if(firstThree==null)firstThree=output.Take(3).Select(x=>(byte[])x.Clone()).ToArray();
                        for(int i=0;i<3;i++)Need(output[i].SequenceEqual(firstThree[i]),"Owner codeword changed an existing PreGB MRT.");
                        var loaded=Load(ownerTarget);var row=new Row{name="actual-fourth-MRT-"+fixture.name,@event=fixture.@event,sourcePS=fixture.sourcePS,word=fixture.word,actualWord=Word(output[3]),rawHex=Hex(output[3]),actualFourthMRT=true,
                            actualLoadedRGBA=loaded[0],actualLoadedCodes=loaded[1],loadedMaxError=Error(loaded[0],V4(fixture.expectedLoadedRGBA)),unchangedFirstThreeRaw=output.Take(3).Select(Hash).ToArray()};
                        report.rows.Add(row);ValidateTyped(row,fixture);row.passed=true;report.actualFourthMRTCases++;
                    }
                    void Set(string name,float value){Need(actual.HasProperty(name),"Native controlled material property absent: "+name);actual.SetFloat(name,value);}
                }
                Need(report.kernelCases==52&&report.actualFourthMRTCases==(integration?17:0),"Incomplete owner source fixture sequence.");
                report.passed=true;Debug.Log("ZMD_NATIVE_PREGB_OWNER_PASS kernel="+report.kernelCases+" fourthMRT="+report.actualFourthMRTCases+" draws="+report.draws);

                RenderTexture Make(GraphicsFormat format,bool ds=false)
                {
                    var desc=new RenderTextureDescriptor(1,1){graphicsFormat=ds?GraphicsFormat.None:format,depthStencilFormat=ds?format:GraphicsFormat.None,msaaSamples=1,dimension=TextureDimension.Tex2D,mipCount=1,useMipMap=false,sRGB=false};
                    var target=new RenderTexture(desc){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};textures.Add(target);Need(target.Create(),"Native target allocation failed: "+format);
                    Need(ds?target.depthStencilFormat==format:target.graphicsFormat==format,"Native target format was substituted: "+format);return target;
                }
                void DrawEncode(RenderTexture target,uint word)
                {
                    command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));command.SetGlobalInteger(ProbePacked,unchecked((int)word));command.DrawProcedural(Matrix4x4.identity,probe,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);report.draws++;Check(shader);
                }
                Vector4[] Load(RenderTexture texture)
                {
                    command.Clear();command.SetRenderTarget(loadTargets.Select(x=>new RenderTargetIdentifier(x)).ToArray(),new RenderTargetIdentifier(BuiltinRenderTextureType.None));command.SetViewport(new Rect(0,0,1,1));command.SetGlobalTexture("_ProbeOwnerTexture",texture);command.DrawProcedural(Matrix4x4.identity,probe,1,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);report.draws++;Check(shader);return loadTargets.Select(x=>Float4(Read(x))).ToArray();
                }
                byte[] Read(RenderTexture texture)
                {var request=AsyncGPUReadback.Request(texture,0);request.WaitForCompletion();Need(request.done&&!request.hasError,"Native owner attachment readback failed.");report.nativeReadbacks++;return request.GetData<byte>().ToArray();}
                void CheckDescriptors(RenderTexture owner,RenderTexture floating)
                {
                    var method=typeof(EndfieldNativeRoleShadowResolve).GetMethod("RequireTexture",BindingFlags.NonPublic|BindingFlags.Static);Need(method!=null,"Existing native-role texture validator not found.");
                    Test("native-R10",owner,1,true);Test("missing",null,1,false);Test("float-substitution",floating,1,false);Test("wrong-grid",owner,2,false);
                    void Test(string name,Texture value,int width,bool expected)
                    {
                        var row=new DescriptorRow{name=name,expectedAccepted=expected};report.descriptors.Add(row);
                        try{method.Invoke(null,new object[]{value,width,1,R10,"owner descriptor control"});row.accepted=true;}
                        catch(TargetInvocationException e)when(e.InnerException is ArgumentException){row.error=e.InnerException.Message;}
                        Need(row.accepted==expected,"Existing production descriptor contract changed: "+name);
                    }
                }
                void CheckProof(Proof value)
                {
                    Need(value!=null&&!string.IsNullOrWhiteSpace(value.path)&&File.Exists(value.path),"Missing source owner proof.");
                    // Windows frame-buffer aliases can report FileInfo.Length0.
                    // Validate the actual bytes read through that link instead.
                    if(checkedFiles.Add(Path.GetFullPath(value.path)))
                    {
                        var bytes=File.ReadAllBytes(value.path);
                        Need(bytes.LongLength==value.bytes&&Hash(bytes)==value.sha256,"Source owner proof bytes/SHA changed: "+value.path);
                    }
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;command?.Release();Shader.SetGlobalInteger(Packed,oldPacked);Shader.SetGlobalInteger(ProbePacked,oldProbe);Shader.SetGlobalTexture("_ProbeOwnerTexture",oldTexture);
                Shader.SetGlobalVector("_EndfieldOutlineMaterialNormalState",oldState);Shader.SetGlobalMatrix("_EndfieldOutlineMaterialNormalRasterVP",oldVP);
                if(probe!=null)Object.DestroyImmediate(probe);if(actual!=null)Object.DestroyImmediate(actual);if(quad!=null)Object.DestroyImmediate(quad);foreach(var target in textures){target.Release();Object.DestroyImmediate(target);}
                Directory.CreateDirectory(Output);File.WriteAllText(Output+(integration?"/native-owner-fourth-mrt-gpu.json":"/native-owner-kernel-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnly()}));
            }
        }
        static void ValidateFixture(Fixture f){Need(f.expectedRGBA?.Length==4&&f.expectedLoadedRGBA?.Length==4&&f.expectedCodes?.Length==4&&f.expectedRawHex?.Length==8,"Malformed original encoder fixture.");Need(Word(ParseHex(f.expectedRawHex))==f.word,"Source expected typed word differs from its source uint.");}
        static void ValidateTyped(Row row,Fixture fixture)
        {
            Need(row.actualWord==fixture.word&&row.rawHex==fixture.expectedRawHex,"Native typed R10 bytes differ from source: "+row.name);
            Need(row.loadedMaxError<=1.2e-7f,"Independent native UNorm Load differs from source codes: "+row.name);
            for(int i=0;i<4;i++)Need(row.actualLoadedCodes[i]==fixture.expectedCodes[i],"Independent PS code reassembly changed channel layout: "+row.name);
        }
        static Vector4 V4(float[] a)=>new Vector4(a[0],a[1],a[2],a[3]);
        static Vector4 Float4(byte[] bytes){Need(bytes.Length==16,"Native Float32 target readback stride changed.");var v=new Vector4(BitConverter.ToSingle(bytes,0),BitConverter.ToSingle(bytes,4),BitConverter.ToSingle(bytes,8),BitConverter.ToSingle(bytes,12));Need(float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)&&float.IsFinite(v.w),"Nonfinite native float owner output.");return v;}
        static uint Word(byte[] bytes){Need(bytes.Length==4,"Native R10 readback must have four bytes.");return BitConverter.ToUInt32(bytes,0);}
        static byte[] ParseHex(string text)=>Enumerable.Range(0,text.Length/2).Select(i=>Convert.ToByte(text.Substring(i*2,2),16)).ToArray();
        static string Hex(byte[] bytes)=>BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();
        static string Hash(byte[] bytes){using(var sha=SHA256.Create())return Hex(sha.ComputeHash(bytes));}
        static string FNV(byte[] bytes){ulong hash=0;unchecked{foreach(byte b in bytes)hash=(hash*1099511628211UL)^b;}return hash.ToString("x16");}
        static float Error(Vector4 a,Vector4 b){float max=0;for(int i=0;i<4;i++)max=Mathf.Max(max,Mathf.Abs(a[i]-b[i]));return max;}
        static void Check(Shader shader){var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").Select(x=>x.file+":"+x.line+": "+x.message).ToArray();Need(errors.Length==0,string.Join("\n",errors));}
        static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
    }
}

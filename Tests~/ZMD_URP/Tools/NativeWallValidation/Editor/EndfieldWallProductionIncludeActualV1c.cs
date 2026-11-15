using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchWallProductionIncludeV1c
{
    public static class EndfieldWallProductionIncludeActualV1c
    {
        [Serializable] public sealed class FileId { public string path,sha256;public long bytes; }
        [Serializable] public sealed class Configuration
        {
            public string schema,project,output,wallShaderAsset,seedShaderAsset,uploadShaderAsset,helperAsset,meshAsset;
            public bool invertCulling;public int width,height;public string[] productionIncludeAssets;public FileId[] productionIncludes;
            public FileId[] locked,installed,constants,initialColors,expected;
            public FileId initialDepth,initialStencil,mainTexture,noiseTexture;
        }
        [Serializable] public sealed class Comparison { public string name;public long differentWords; }
        [Serializable] public sealed class Receipt
        {
            public string schema="endfield-wall-production-include-unity-same-input-actual-v1",qualification="STRICT_PRODUCTION_INCLUDE_CURRENT_WALL_ONLY_NOT_LIVE_STATE_OR_FULL_SCENE_ACCEPTANCE",failure;
            public bool passed,inputColorsExact,inputDepthStencilExact,seedSourceGpuRoundtripExact,seedDebugDepthWordsExact,sourceTextureCpuRoundtripExact,wholeSceneAccepted=false;
            public bool productionIncludeInputsExact,productionIncludeInputsExactAfterDraw;public string[] productionIncludeDependencies;public int executedWallDraws;public string[] compilerMessages;public List<Comparison> comparisons=new List<Comparison>();
        }
        static readonly string[] Names={"EndfieldWallVertexObjectCB","EndfieldWallVertexViewCB","EndfieldWallVertexGlobalCB","EndfieldWallVertexDrawCB","EndfieldWallVertexMaterialCB","EndfieldWallViewCB","EndfieldWallGlobalCB","EndfieldWallDrawCB","EndfieldWallMaterialCB"};
        static readonly List<Object> owned=new List<Object>();static readonly List<ComputeBuffer> buffers=new List<ComputeBuffer>();
        static Configuration config;static Receipt receipt;static ComputeShader helper;
        public static void RunBatch()
        {
            receipt=new Receipt();int exit=1;
            try
            {
                Need(Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode,"Isolated Edit-mode batch required.");
                string cp=Arg("-endfieldWallProductionIncludeConfig");byte[] cb=File.ReadAllBytes(cp);Need(Hash(cb)==Arg("-endfieldWallProductionIncludeConfigSha"),"Pinned configuration changed.");config=JsonUtility.FromJson<Configuration>(System.Text.Encoding.UTF8.GetString(cb));
                Need(config.schema=="endfield-wall-production-include-unity-same-input-config-v1"&&config.width==2560&&config.height==1600&&config.constants.Length==9&&config.expected.Length==3,"Complete strict wall control required.");
                Need(Path.GetFullPath(config.project)==Path.GetFullPath(Path.GetDirectoryName(Application.dataPath)),"Wrong isolated project.");foreach(var f in config.locked.Concat(config.installed))Read(f);
                Need(!Directory.Exists(config.output),"Fresh output required.");Directory.CreateDirectory(config.output);
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.usesReversedZBuffer&&QualitySettings.activeColorSpace==ColorSpace.Linear,"D3D11 reversed-Z/Linear required.");
                Need(config.productionIncludes!=null&&config.productionIncludes.Length==4&&config.productionIncludeAssets!=null&&config.productionIncludeAssets.Length==4,"Exact four-source production include tree required.");foreach(var file in config.productionIncludes)Read(file);receipt.productionIncludeInputsExact=true;AssetDatabase.ImportAsset(config.wallShaderAsset,ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);receipt.productionIncludeDependencies=AssetDatabase.GetDependencies(config.wallShaderAsset,true);var wall=Load(config.wallShaderAsset);var seed=Load(config.seedShaderAsset);var upload=Load(config.uploadShaderAsset);helper=AssetDatabase.LoadAssetAtPath<ComputeShader>(config.helperAsset);Need(helper!=null,"Accepted depth/stencil helper required.");
                receipt.compilerMessages=ShaderUtil.GetShaderMessages(wall).Concat(ShaderUtil.GetShaderMessages(seed)).Concat(ShaderUtil.GetShaderMessages(upload)).Select(x=>x.message).ToArray();Need(receipt.compilerMessages.Length==0,"Shader compiler messages fail the gate.");
                var mesh=AssetDatabase.LoadAssetAtPath<Mesh>(config.meshAsset);Need(mesh!=null&&mesh.vertexCount==1028&&mesh.GetIndexCount(0)==5400,"Original GeoSphere001 1028v5400i required.");
                var hdr=ColorTarget(GraphicsFormat.B10G11R11_UFloatPack32);var motion=ColorTarget(GraphicsFormat.A2B10G10R10_UNormPack32);var depth=Keep(new RenderTexture(new RenderTextureDescriptor(2560,1600){graphicsFormat=GraphicsFormat.None,depthStencilFormat=GraphicsFormat.D32_SFloat_S8_UInt,stencilFormat=GraphicsFormat.R8_UInt,msaaSamples=1,enableRandomWrite=false,useMipMap=false,autoGenerateMips=false}){hideFlags=HideFlags.HideAndDontSave});Need(depth.Create()&&depth.depthStencilFormat==GraphicsFormat.D32_SFloat_S8_UInt,"Native D32S8 required.");
                var targets=new[]{hdr,motion};var uploadMaterial=Keep(new Material(upload){hideFlags=HideFlags.HideAndDontSave});for(int i=0;i<2;i++){byte[] raw=Read(config.initialColors[i]);var packed=Buffer(Words(raw),ComputeBufferType.Structured);var uploadReadback=AsyncGPUReadback.Request(packed);uploadReadback.WaitForCompletion();Need(uploadReadback.done&&!uploadReadback.hasError&&uploadReadback.GetData<byte>().ToArray().SequenceEqual(raw),"Exact packed source GPU buffer upload differs.");uploadMaterial.SetBuffer("_PackedWords",packed);uploadMaterial.SetInteger("_PackedKind",i);using(var cmd=new CommandBuffer{name="Strict original packed-word fixture color seed"}){cmd.SetRenderTarget(targets[i]);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(false);cmd.DrawProcedural(Matrix4x4.identity,uploadMaterial,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(cmd);}byte[] got=ReadTexture(targets[i]);Save(i==0?"initial-hdr-r11.raw":"initial-motion-r10.raw",got);Need(got.SequenceEqual(raw),"Initial native physical color store is not all-word exact; wall draw forbidden.");}receipt.inputColorsExact=true;
                byte[] initialDepth=Read(config.initialDepth),initialStencil=Read(config.initialStencil);var depthWords=Words(initialDepth);var stencilWords=Words(initialStencil);Need(depthWords.Length==2560*1600&&stencilWords.Length==depthWords.Length&&stencilWords.All(x=>x<=255),"Exact native DS source extent required.");
                var db=Buffer(depthWords,ComputeBufferType.Structured);var sb=Buffer(stencilWords,ComputeBufferType.Structured);foreach(var pair in new[]{Tuple.Create(db,initialDepth),Tuple.Create(sb,initialStencil)}){var request=AsyncGPUReadback.Request(pair.Item1);request.WaitForCompletion();Need(request.done&&!request.hasError&&request.GetData<byte>().ToArray().SequenceEqual(pair.Item2),"Exact seed source GPU buffer upload differs; wall forbidden.");}receipt.seedSourceGpuRoundtripExact=true;var seedDebug=ColorTarget(GraphicsFormat.R32_UInt);var seedMaterial=Keep(new Material(seed){hideFlags=HideFlags.HideAndDontSave});seedMaterial.SetBuffer("_SeedDepthWords",db);seedMaterial.SetBuffer("_SeedStencilWords",sb);seedMaterial.SetInteger("_SeedWidth",2560);
                foreach(uint stencil in stencilWords.Distinct())using(var cmd=new CommandBuffer{name="Strict exact initial DS seed"}){seedMaterial.SetInteger("_SeedStencil",checked((int)stencil));cmd.SetRenderTarget(seedDebug,depth);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(false);cmd.DrawProcedural(Matrix4x4.identity,seedMaterial,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(cmd);}
                byte[] seedDebugWords=ReadTexture(seedDebug);Save("initial-seed-debug-depth-uint.raw",seedDebugWords);Need(seedDebugWords.SequenceEqual(initialDepth),"Seed pixel shader source uint output differs; wall forbidden.");receipt.seedDebugDepthWordsExact=true;var before=ReadNative(depth);Save("initial-depth32.raw",before[0]);Save("initial-stencil32.raw",before[1]);Need(before[0].SequenceEqual(initialDepth)&&before[1].SequenceEqual(initialStencil),"Initial DS seed not bit exact; wall draw is forbidden.");receipt.inputDepthStencilExact=true;for(int i=0;i<2;i++)Need(ReadTexture(targets[i]).SequenceEqual(Read(config.initialColors[i])),"Depth/stencil seeding changed a native initial color target.");
                var material=Keep(new Material(wall){hideFlags=HideFlags.HideAndDontSave});for(int i=0;i<9;i++){byte[] raw=Read(config.constants[i]);var buffer=Buffer(Words(raw),ComputeBufferType.Constant);material.SetConstantBuffer(Shader.PropertyToID(Names[i]),buffer,0,raw.Length);}
                material.SetTexture("_MainTex",Upload(config.mainTexture,2048,2048,GraphicsFormat.RGBA_BC7_SRGB,12,FilterMode.Bilinear,TextureWrapMode.Repeat,1));material.SetTexture("_InkWashDistortNoiseTex",Upload(config.noiseTexture,4,4,GraphicsFormat.R8G8B8A8_SRGB,1,FilterMode.Bilinear,TextureWrapMode.Repeat,0));receipt.sourceTextureCpuRoundtripExact=true;
                using(var cmd=new CommandBuffer{name="Strict original wall same-input precise VS current PS"}){cmd.SetRenderTarget(new[]{new RenderTargetIdentifier(hdr),new RenderTargetIdentifier(motion)},depth);cmd.SetViewport(new Rect(0,0,2560,1600));cmd.SetInvertCulling(config.invertCulling);cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,0);cmd.SetInvertCulling(false);Graphics.ExecuteCommandBuffer(cmd);}receipt.executedWallDraws=1;foreach(var file in config.productionIncludes)Read(file);receipt.productionIncludeInputsExactAfterDraw=true;
                var ds=ReadNative(depth);var actual=new[]{ReadTexture(hdr),ds[0],ds[1]};var names=new[]{"after-wall86-mrt0.raw","after-wall86-depth32.raw","after-wall86-stencil32.raw"};for(int i=0;i<3;i++){Save(names[i],actual[i]);receipt.comparisons.Add(new Comparison{name=names[i],differentWords=Diff(actual[i],Read(config.expected[i]))});}
                receipt.passed=receipt.comparisons.All(x=>x.differentWords==0);Need(receipt.passed,"Strict original-native HDR/D32/S8 differs; keep the failure open.");exit=0;
            }
            catch(Exception e){receipt.failure=e.ToString();Debug.LogError(e);}
            finally
            {
                if(config!=null&&Directory.Exists(config.output))File.WriteAllText(Path.Combine(config.output,"actual-receipt.json"),JsonUtility.ToJson(receipt,true));foreach(var b in buffers)b.Dispose();buffers.Clear();for(int i=owned.Count-1;i>=0;i--){if(owned[i]is RenderTexture rt)rt.Release();Object.DestroyImmediate(owned[i]);}owned.Clear();EditorApplication.Exit(exit);
            }
        }
        static Shader Load(string path){var s=AssetDatabase.LoadAssetAtPath<Shader>(path);Need(s!=null&&s.isSupported,"Supported pinned shader missing: "+path);return s;}
        static T Keep<T>(T obj)where T:Object{owned.Add(obj);return obj;}
        static ComputeBuffer Buffer(uint[] words,ComputeBufferType type){var b=new ComputeBuffer(words.Length,4,type);buffers.Add(b);b.SetData(words);return b;}
        static uint[] Words(byte[] raw){Need(raw.Length%4==0,"Whole uint32 words required.");var result=new uint[raw.Length/4];System.Buffer.BlockCopy(raw,0,result,0,raw.Length);return result;}
        static byte[] Read(FileId f){byte[] raw=File.ReadAllBytes(f.path);Need(raw.LongLength==f.bytes&&Hash(raw)==f.sha256,"Pinned file changed: "+f.path);return raw;}
        static string Hash(byte[] raw){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(raw)).Replace("-","");}
        static long Diff(byte[] a,byte[] b){Need(a.Length==b.Length,"Physical raw extents differ.");long n=0;for(int i=0;i<a.Length;i+=4)if(BitConverter.ToUInt32(a,i)!=BitConverter.ToUInt32(b,i))n++;return n;}
        static Texture2D Upload(FileId f,int w,int h,GraphicsFormat format,int mips,FilterMode filter,TextureWrapMode wrap,int aniso){byte[] raw=Read(f);var t=Keep(new Texture2D(w,h,format,mips==1?TextureCreationFlags.None:TextureCreationFlags.MipChain){hideFlags=HideFlags.HideAndDontSave,filterMode=filter,wrapMode=wrap,anisoLevel=aniso,mipMapBias=0});t.LoadRawTextureData(raw);t.Apply(false,false);Need(t.graphicsFormat==format&&t.mipmapCount==mips&&t.GetRawTextureData<byte>().ToArray().SequenceEqual(raw),"Exact texture/mip CPU roundtrip required.");return t;}
        static RenderTexture ColorTarget(GraphicsFormat format){var t=Keep(new RenderTexture(new RenderTextureDescriptor(2560,1600){graphicsFormat=format,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,useMipMap=false,autoGenerateMips=false}){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0});Need(t.Create()&&t.graphicsFormat==format&&!t.sRGB,"Exact native color target required.");return t;}
        static byte[] ReadTexture(RenderTexture t){var request=AsyncGPUReadback.Request(t,0);request.WaitForCompletion();Need(request.done&&!request.hasError,"Actual same-format readback failed.");return request.GetData<byte>().ToArray();}
        static byte[][] ReadNative(RenderTexture t){int pixels=2560*1600,k=helper.FindKernel("DumpNative");using(var b=new ComputeBuffer(pixels*2,4,ComputeBufferType.Structured)){using(var cmd=new CommandBuffer()){cmd.SetComputeIntParams(helper,"_Size",2560,1600);cmd.SetComputeTextureParam(helper,k,Shader.PropertyToID("_NativeDepth"),t,0,RenderTextureSubElement.Depth);cmd.SetComputeTextureParam(helper,k,Shader.PropertyToID("_NativeStencil"),t,0,RenderTextureSubElement.Stencil);cmd.SetComputeBufferParam(helper,k,"_NativeWords",b);cmd.DispatchCompute(helper,k,320,200,1);Graphics.ExecuteCommandBuffer(cmd);}var words=new uint[pixels*2];b.GetData(words);var d=new byte[pixels*4];var s=new byte[pixels*4];for(int i=0;i<pixels;i++){System.Buffer.BlockCopy(BitConverter.GetBytes(words[2*i]),0,d,i*4,4);System.Buffer.BlockCopy(BitConverter.GetBytes(words[2*i+1]),0,s,i*4,4);}return new[]{d,s};}}
        static void Save(string name,byte[] raw)=>File.WriteAllBytes(Path.Combine(config.output,name),raw);
        static string Arg(string key){var a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,key);Need(i>=0&&i+1<a.Length,"Missing "+key);return a[i+1];}
        static void Need(bool condition,string why){if(!condition)throw new InvalidDataException(why);}
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedGpuStagesV2;
using HoShader.ZMDURP.ResearchAnimatedPunctualV1;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using Emitter=HoShader.ZMDURP.ResearchAnimatedPunctualV1.EndfieldNativePunctualCasterPacketEmitterV1;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedGpuStageEditorV2
{
    public static class EndfieldNativePunctualStageFactoryV2
    {
        [Serializable] public sealed class Alpha{public int[] punctualEvents;public int width,height,mips;public bool srgb;public Emitter.FileId sourceRaw;}
        [Serializable] public sealed class Configuration{public string schema,roleShaderAssetRoot,bridgeShaderAssetPath;public Emitter.FileId manifest,sourceBinding;public Alpha[] alphaTextures;public bool explicitInvertCulling;}
        sealed class OwnedPort:INativePunctualStagePortV2
        {
            readonly EndfieldNativePunctualStagePortV2 inner;readonly Texture2D[] textures;bool disposed;
            public OwnedPort(EndfieldNativePunctualStagePortV2 source,IEnumerable<Texture2D> owned){inner=source;textures=owned.ToArray();}
            public bool IsGpuUsePending=>inner.IsGpuUsePending;public RenderTexture NativeDepthAtlasForReadback=>inner.NativeDepthAtlasForReadback;
            public NativePunctualCpuPacketV2 Freeze(NativeImmutableFrameV1 f)=>inner.Freeze(f);
            public RenderTexture UploadAndRecord(UnityEngine.Rendering.CommandBuffer c,NativePunctualCpuPacketV2 p)=>inner.UploadAndRecord(c,p);
            public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 s)=>inner.AcknowledgeGpuCompletion(s);
            public void Dispose(){if(disposed)return;inner.Dispose();foreach(var t in textures)if(t!=null)Object.DestroyImmediate(t);disposed=true;}
        }
        public static INativePunctualStagePortV2 CreateFromConfig(string path,string expectedSha256)
        {
            byte[] raw=File.ReadAllBytes(path);if(NativeGpuFrameStampV1.Hash(raw)!=expectedSha256)throw new InvalidDataException("Pinned actual punctual port configuration changed.");var cfg=JsonUtility.FromJson<Configuration>(System.Text.Encoding.UTF8.GetString(raw));
            if(cfg?.schema!="endfield-animated-punctual-stage-port-config-v1"||!cfg.explicitInvertCulling||cfg.alphaTextures?.Length!=1||cfg.roleShaderAssetRoot!="Assets/ResearchUnityRoleCasterChainV3_20261115")throw new InvalidDataException("Explicit unchanged roleV3, both original punctual groups and source alpha control required.");
            var manifest=JsonUtility.FromJson<Emitter.Manifest>(System.Text.Encoding.UTF8.GetString(Emitter.Read(cfg.manifest)));Emitter.ValidateManifest(manifest);var binding=JsonUtility.FromJson<NativeBindingContractV2>(System.Text.Encoding.UTF8.GetString(Emitter.Read(cfg.sourceBinding)));var emitter=new Emitter(manifest,binding);var owned=new List<Texture2D>();EndfieldNativePunctualCasterAtlasV1 producer=null;
            try
            {
                var textures=new Dictionary<int,Texture[]>();foreach(var spec in cfg.alphaTextures)
                {
                    if(!spec.punctualEvents.SequenceEqual(new[]{32,41})||spec.width!=1024||spec.height!=1024||spec.mips!=11||!spec.srgb)throw new InvalidDataException("Exact original cloth03 alpha for punctual32/41 required.");var bytes=Emitter.Read(spec.sourceRaw);var t=new Texture2D(spec.width,spec.height,GraphicsFormat.RGBA_BC7_SRGB,TextureCreationFlags.MipChain){name="Original punctual cloth03 alpha",hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat,anisoLevel=0,mipMapBias=0};owned.Add(t);t.LoadRawTextureData(bytes);t.Apply(false,false);if(t.mipmapCount!=spec.mips||!t.GetRawTextureData<byte>().ToArray().SequenceEqual(bytes))throw new InvalidDataException("Punctual original alpha storage roundtrip failed.");foreach(int ev in spec.punctualEvents)textures.Add(ev,new Texture[]{t});
                }
                Shader ShaderFor(int ev){var s=AssetDatabase.LoadAssetAtPath<Shader>(cfg.roleShaderAssetRoot+"/Shaders/NativeRoleCaster"+ev+".shader");if(s==null||!s.isSupported||ShaderUtil.ShaderHasError(s))throw new InvalidDataException("Original punctual paired role shader unavailable.");return s;}
                var bridge=AssetDatabase.LoadAssetAtPath<Shader>(cfg.bridgeShaderAssetPath);if(bridge==null||!bridge.isSupported||ShaderUtil.ShaderHasError(bridge))throw new InvalidDataException("Original role GPU Load bridge unavailable.");producer=new EndfieldNativePunctualCasterAtlasV1(cfg.manifest,ShaderFor,ev=>textures.TryGetValue(ev,out var tx)?tx:Array.Empty<Texture>(),bridge,cfg.explicitInvertCulling);return new OwnedPort(new EndfieldNativePunctualStagePortV2(emitter,producer),owned);
            }
            catch{producer?.Dispose();foreach(var t in owned)if(t!=null)Object.DestroyImmediate(t);throw;}
        }
    }
}

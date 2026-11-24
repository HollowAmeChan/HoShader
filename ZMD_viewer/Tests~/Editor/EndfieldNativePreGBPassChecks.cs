#pragma warning disable CS0649 // Deserialized fixture DTOs.
using Newtonsoft.Json.Serialization;
using Newtonsoft.Json;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
 public static class EndfieldNativePreGBPassChecks
 {
  [Serializable]sealed class Row{public string name;public float coverage,rawDepth;public uint packedNormal;}
  [Serializable]sealed class Report
  {
   public string schema="endfield-native-pregb-raster-kernel-v1";
   public string scope="Actual native PreGB material pass with independent R10/R8/R32 MRT and D32S8. Source Eye52 protects bit16 against Hair36 GE/read16/write239; Off36 permits Hair; unknown nearer normal writes coverage0; source Brow repeat/clip and explicit null/ShaderLab-white default, with actual runtime input snapshot check. Source material-normal modes/types and actual Base alpha mip-bias clip controls. Synthetic identity-projection mesh/linear HN and RGBAFloat mips, not original source texels, source camera/clear or scene output.";
   public bool passed;public string error;public List<Row> rows=new List<Row>();
  }
  public static void Run()
  {
   var report=new Report();var mats=new List<Material>();var meshes=new List<Mesh>();
   RenderTexture normal=null,coverage=null,raw=null,depth=null,copiedDepth=null;CommandBuffer cmd=null;Texture2D hn=null,brow=null,alphaMips=null;
   bool old=ShaderUtil.allowAsyncCompilation;Vector4 oldActorBias=Shader.GetGlobalVector("_EndfieldActorSurfaceSampling");
   Vector4 oldOwnedState=Shader.GetGlobalVector("_EndfieldOutlineMaterialNormalState");
   Matrix4x4 oldOwnedVP=Shader.GetGlobalMatrix("_EndfieldOutlineMaterialNormalRasterVP");
   try
   {
    Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Original Viewer D3D11 only.");ShaderUtil.allowAsyncCompilation=false;
    var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null,"Character shader missing.");
    hn=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);hn.SetPixel(0,0,new Color(.7f,.6f,.05f,.95f));hn.Apply();
    brow=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);brow.SetPixel(0,0,Color.white);brow.Apply();
    var eye=Mat(0,0,52,255,255,CompareFunction.Always);
    var eyeOff=Mat(0,0,36,255,255,CompareFunction.Always);
    var hair=Mat(1,2,36,16,239,CompareFunction.GreaterEqual);
    var unsupported=Mat(0,0,36,255,255,CompareFunction.Always);
    ShaderUtil.CompilePass(hair,hair.FindPass("EndfieldNativePreGBNormal"),true);Check(shader);
    normal=RT(GraphicsFormat.A2B10G10R10_UNormPack32);coverage=RT(GraphicsFormat.R8_UNorm);raw=RT(GraphicsFormat.R32_SFloat);
    depth=new RenderTexture(new RenderTextureDescriptor(4,4){graphicsFormat=GraphicsFormat.None,depthStencilFormat=GraphicsFormat.D32_SFloat_S8_UInt,msaaSamples=1,volumeDepth=1,dimension=TextureDimension.Tex2D});Need(depth.Create(),"D32S8 allocation failed.");
    copiedDepth=new RenderTexture(depth.descriptor);Need(copiedDepth.Create(),"Independent D32S8 clone allocation failed.");
    var eyeMesh=Mesh(.8f);var hairMesh=Mesh(.4f);var frontMesh=Mesh(.2f);cmd=new CommandBuffer{name="Native PreGB independent stencil and normal MRT"};
    Draw("audited-hair",new[]{(hairMesh,hair)},1,Depth(.4f),true);
    Draw("eye36-before-protected-control",new[]{(eyeMesh,eyeOff),(hairMesh,hair)},1,Depth(.4f),true);
    Draw("eye52-protects-over-nearer-hair",new[]{(eyeMesh,eye),(hairMesh,hair)},0,Depth(.8f),false);
    Draw("native-D32S8-copy-preserves-Iris-bit16",new[]{(eyeMesh,eye),(hairMesh,hair)},0,Depth(.8f),false,3,-1,true);

    Draw("eye36-off-allows-nearer-hair",new[]{(eyeMesh,eyeOff),(hairMesh,hair)},1,Depth(.4f),true);
    Draw("unsupported-nearer-clears-validity",new[]{(hairMesh,hair),(frontMesh,unsupported)},0,Depth(.2f),false);
    brow.SetPixel(0,0,Color.black);brow.Apply();
    Draw("brow-clip-rejects-hair",new[]{(eyeMesh,eyeOff),(hairMesh,hair)},0,Depth(.8f),false);
    brow.SetPixel(0,0,new Color(.5f,0,0,0));brow.Apply();
    Draw("brow-threshold-equality-survives",new[]{(hairMesh,hair)},1,Depth(.4f),true);
    hair.SetTexture("_HairBrowMask",null);
    Draw("source-null-brow-shader-white-default",new[]{(hairMesh,hair)},1,Depth(.4f),true);
    var snapshotObject=new GameObject("Transient native PreGB input check"){hideFlags=HideFlags.HideAndDontSave};
    try
    {
     var renderer=snapshotObject.AddComponent<SkinnedMeshRenderer>();renderer.sharedMesh=hairMesh;renderer.sharedMaterials=new[]{hair};
     var binding=new HoShader.ZMDURP.Universal.EndfieldNativePreGB.Binding{renderer=renderer,material=hair,materialSlot=0,normalMode=1,clipMode=2,stencilRef=36,stencilReadMask=16,stencilWriteMask=239,stencilCompare=CompareFunction.GreaterEqual,cull=0};
     var drawType=typeof(HoShader.ZMDURP.Universal.EndfieldNativePreGB).GetNestedType("Draw",System.Reflection.BindingFlags.NonPublic);
     var snapshot=Activator.CreateInstance(drawType,System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic,null,new object[]{binding},null);
     Need((bool)drawType.GetMethod("MatchesMaterial",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic).Invoke(snapshot,null),"Source null/default-white Brow was rejected by runtime input snapshot.");
     Debug.Log("ZMD_NATIVE_PREGB_DEFAULT_BROW_INPUT_PASS managedNull="+(hair.GetTexture("_HairBrowMask")==null));
    }
    finally{Object.DestroyImmediate(snapshotObject);}
    hair.SetTexture("_HairBrowMask",brow);
    // Production material-normal routing: all source BA classes stay distinct.
    var eyeNormal=Mat(2,0,52,255,255,CompareFunction.Always);eyeNormal.SetFloat("_MaterialType",4);eyeNormal.SetFloat("_UseBumpMap",0);
    var faceNormal=Mat(2,0,36,255,255,CompareFunction.Always);faceNormal.SetFloat("_MaterialType",2);faceNormal.SetFloat("_UseBumpMap",0);
    var skinNormal=Mat(3,0,36,255,255,CompareFunction.Always);skinNormal.SetFloat("_MaterialType",0);
    var clothNormal=Mat(3,0,36,255,255,CompareFunction.Always);clothNormal.SetFloat("_MaterialType",1);
    Draw("geometric-eye-source-A2",new[]{(hairMesh,eyeNormal)},1,Depth(.4f),true,2);
    Draw("geometric-face-source-A1",new[]{(hairMesh,faceNormal)},1,Depth(.4f),true,1);
    Draw("mapped-skin-source-A1",new[]{(hairMesh,skinNormal)},1,Depth(.4f),true,1);
    Draw("mapped-cloth-source-A0",new[]{(hairMesh,clothNormal)},1,Depth(.4f),true,0);
    // UV derivatives select mip1 without source bias; -1 selects mip0. This
    // control fails if clipMode1 calls the ordinary URP-biased EndfieldClip.
    alphaMips=new Texture2D(8,8,TextureFormat.RGBAFloat,true,true){filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Repeat};
    for(int mip=0;mip<alphaMips.mipmapCount;mip++)alphaMips.SetPixels(Enumerable.Repeat(new Color(1,1,1,mip==0?.25f:.75f),Math.Max(1,8>>mip)*Math.Max(1,8>>mip)).ToArray(),mip);
    alphaMips.Apply(false,false);
    var alphaClip=Mat(0,1,36,255,255,CompareFunction.Always);alphaClip.SetTexture("_BaseMap",alphaMips);alphaClip.SetColor("_BaseColor",Color.white);alphaClip.SetFloat("_AlphaClip",1);alphaClip.SetFloat("_Cutoff",.5f);
    Draw("native-base-alpha-bias-minus1-rejects",new[]{(hairMesh,alphaClip)},0,0,false,3,-1);
    Draw("native-base-alpha-bias-zero-survives",new[]{(hairMesh,alphaClip)},0,Depth(.4f),false,3,0);
    report.passed=true;Debug.Log("ZMD_NATIVE_PREGB_RASTER_PASS draws="+report.rows.Count);
    float Depth(float z){Vector4 p=GL.GetGPUProjectionMatrix(Matrix4x4.identity,false)*new Vector4(0,0,z,1);return p.z/p.w;}
    Material Mat(int mode,int clip,int stencil,int read,int write,CompareFunction comp)
    {
     var m=new Material(shader){hideFlags=HideFlags.HideAndDontSave};m.SetFloat("_MaterialType",3);m.SetFloat("_Surface",0);m.SetFloat("_Cull",0);
     m.SetFloat("_NativePreGBNormalMode",mode);m.SetFloat("_NativePreGBClipMode",clip);m.SetFloat("_NativePreGBStencilRef",stencil);
     m.SetFloat("_NativePreGBStencilReadMask",read);m.SetFloat("_NativePreGBStencilWriteMask",write);m.SetFloat("_NativePreGBStencilComp",(float)comp);
     m.SetTexture("_BumpMap",hn);m.SetTexture("_HairBrowMask",brow);m.SetFloat("_HairBrowMaskThreshold",.5f);m.SetFloat("_BumpScale",1);m.SetFloat("_BackFaceNormalFlip",1);m.SetFloat("_UseBumpMap",1);m.SetFloat("_UseSpecBumpMap",mode==1?1:0);
     mats.Add(m);return m;
    }
    Mesh Mesh(float z)
    {
     var m=new Mesh{hideFlags=HideFlags.HideAndDontSave};m.vertices=new[]{new Vector3(-1,-1,z),new Vector3(-1,1,z),new Vector3(1,1,z),new Vector3(1,-1,z)};
     m.normals=Enumerable.Repeat(Vector3.forward,4).ToArray();m.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();
     m.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};m.triangles=new[]{0,1,2,0,2,3};meshes.Add(m);return m;
    }
    void Draw(string name,(Mesh mesh,Material material)[] sequence,float expectedCoverage,float expectedDepth,bool expectNormal,uint expectedA=3,float nativeBias=-1,bool cloneStencil=false)
    {
     cmd.Clear();cmd.SetRenderTarget(new RenderTargetIdentifier[]{normal,coverage,raw},depth.depthBuffer);
     // Identity projection is a synthetic clip-depth domain; use far1 for its
     // direct ShaderLab LEqual probe. Real producer source clear0 is a separate
     // current-camera reversed-Z scene check.
     cmd.ClearRenderTarget(RTClearFlags.All,Color.clear,1,0);cmd.SetViewport(new Rect(0,0,4,4));cmd.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
     cmd.SetGlobalVector("_EndfieldActorSurfaceSampling",new Vector4(1,nativeBias,0,0));
     cmd.SetGlobalVector("_EndfieldOutlineMaterialNormalState",new Vector4(1,1,1,0));
     cmd.SetGlobalMatrix("_EndfieldOutlineMaterialNormalRasterVP",GL.GetGPUProjectionMatrix(Matrix4x4.identity,false));
     for(int i=0;i<sequence.Length;i++)
     {
      if(cloneStencil&&i==sequence.Length-1){cmd.CopyTexture(depth,copiedDepth);cmd.SetRenderTarget(new RenderTargetIdentifier[]{normal,coverage,raw},copiedDepth.depthBuffer);}
      var item=sequence[i];cmd.DrawMesh(item.mesh,Matrix4x4.identity,item.material,0,item.material.FindPass("EndfieldNativePreGBNormal"));
     }
     Graphics.ExecuteCommandBuffer(cmd);Check(shader);
     var nr=AsyncGPUReadback.Request(normal);var cv=AsyncGPUReadback.Request(coverage);var dr=AsyncGPUReadback.Request(raw);
     nr.WaitForCompletion();cv.WaitForCompletion();dr.WaitForCompletion();Need(!nr.hasError&&!cv.hasError&&!dr.hasError,"Native MRT readback failed.");
     uint packed=nr.GetData<uint>()[10];float valid=cv.GetData<byte>()[10]/255f;float actualDepth=dr.GetData<float>()[10];
     report.rows.Add(new Row{name=name,coverage=valid,rawDepth=actualDepth,packedNormal=packed});
     Need(valid==expectedCoverage&&Mathf.Abs(actualDepth-expectedDepth)<1e-6f,"Native source depth/stencil/coverage mismatch: "+name);
     Need(expectNormal?((packed>>30)==expectedA&&((packed>>20)&1023u)==0&&(packed&1048575u)!=0):packed==0,"Unknown/audited normal data mismatch: "+name);
    }
   }
   catch(Exception e){report.error=e.ToString();throw;}
   finally
   {
    ShaderUtil.allowAsyncCompilation=old;Shader.SetGlobalVector("_EndfieldActorSurfaceSampling",oldActorBias);
    Shader.SetGlobalVector("_EndfieldOutlineMaterialNormalState",oldOwnedState);Shader.SetGlobalMatrix("_EndfieldOutlineMaterialNormalRasterVP",oldOwnedVP);
    cmd?.Release();foreach(var m in mats)Object.DestroyImmediate(m);foreach(var m in meshes)Object.DestroyImmediate(m);
    foreach(var rt in new[]{normal,coverage,raw,depth,copiedDepth})if(rt!=null){rt.Release();Object.DestroyImmediate(rt);}if(hn!=null)Object.DestroyImmediate(hn);if(brow!=null)Object.DestroyImmediate(brow);if(alphaMips!=null)Object.DestroyImmediate(alphaMips);
    Directory.CreateDirectory("TestResults/ArdeliaFurSource");File.WriteAllText("TestResults/ArdeliaFurSource/native-pregb-raster-gpu.json",SerializeReport(report));
   }
  }
  static RenderTexture RT(GraphicsFormat f){var rt=new RenderTexture(new RenderTextureDescriptor(4,4){graphicsFormat=f,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,volumeDepth=1,dimension=TextureDimension.Tex2D});Need(rt.Create(),"MRT allocation failed.");return rt;}
  static void Check(Shader shader){var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));}
  static void Need(bool value,string reason){if(!value)throw new Exception(reason);}
        sealed class FieldsOnlyResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type type)
                => type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();
        }
        static string SerializeReport(object value)=>JsonConvert.SerializeObject(value,Formatting.Indented,
            new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()});

 }
}

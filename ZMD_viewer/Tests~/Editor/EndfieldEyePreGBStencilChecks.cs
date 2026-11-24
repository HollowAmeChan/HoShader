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
 public static class EndfieldEyePreGBStencilChecks
 {
  [Serializable]sealed class Row{public string pass;public int eyeNative,sourceRef,readMask;public float expected,actual;}
  [Serializable]sealed class Report
  {
   public string scope="Actual Character Receiver/OverlayReceiver Eye stencil passes on D32S8. Source Eye On52 / Off36 bits are read with the actual Outline16 / Overlay20 masks, independently of Iris shading; ordinary surface retains4. No source pixels, GBuffer normal or original-frame claim.";
   public bool passed;public string error;public List<Row> rows=new List<Row>();
  }
  public static void Run()
  {
   var report=new Report();bool oldAsync=ShaderUtil.allowAsyncCompilation;var oldActive=RenderTexture.active;
   Material receiver=null,read=null;Mesh mesh=null;RenderTexture target=null;Texture2D image=null;CommandBuffer cmd=null;
   try
   {
    Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"D3D11 required.");ShaderUtil.allowAsyncCompilation=false;
    receiver=new Material(Shader.Find("HoShader/Endfield/URP/Character")){hideFlags=HideFlags.HideAndDontSave};
    read=new Material(Shader.Find("Hidden/HoShader/Endfield/Tests/EyePreGBStencil")){hideFlags=HideFlags.HideAndDontSave};
    receiver.SetFloat("_MaterialType",4);receiver.SetFloat("_Cull",0);receiver.SetFloat("_AlphaClip",0);
    foreach(string pass in new[]{"EndfieldCharacterReceiverIris","EndfieldOverlayReceiverIrisDepth","EndfieldCharacterReceiver"})
    {Need(receiver.FindPass(pass)>=0,"Missing "+pass);ShaderUtil.CompilePass(receiver,receiver.FindPass(pass),true);}
    for(int i=0;i<3;i++)ShaderUtil.CompilePass(read,i,true);Check(receiver.shader);Check(read.shader);
    mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
    mesh.vertices=new[]{new Vector3(-1,-1,.5f),new Vector3(-1,1,.5f),new Vector3(1,1,.5f),new Vector3(1,-1,.5f)};
    mesh.normals=Enumerable.Repeat(Vector3.forward,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();
    mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};
    var descriptor=new RenderTextureDescriptor(4,4){graphicsFormat=GraphicsFormat.R32G32B32A32_SFloat,depthStencilFormat=GraphicsFormat.D32_SFloat_S8_UInt,msaaSamples=1,volumeDepth=1,dimension=TextureDimension.Tex2D};
    target=new RenderTexture(descriptor){hideFlags=HideFlags.HideAndDontSave};Need(target.Create(),"D32S8 target failed.");
    image=new Texture2D(4,4,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};cmd=new CommandBuffer{name="Source Eye Draw Over Hair stencil"};
    foreach(string pass in new[]{"EndfieldCharacterReceiverIris","EndfieldOverlayReceiverIrisDepth"})
     foreach(int iris in new[]{0,1})foreach(int sourceRef in new[]{36,52})for(int mask=0;mask<3;mask++)Draw(pass,iris,sourceRef,mask,mask==2||sourceRef==52?1:0);
    for(int mask=0;mask<3;mask++)Draw("EndfieldCharacterReceiver",0,52,mask,mask==2?1:0);
    Need(report.rows.Count==27,"Incomplete source Eye stencil probes.");report.passed=true;Debug.Log("ZMD_EYE_PREGB_STENCIL_PASS draws="+report.rows.Count);
    void Draw(string pass,int iris,int sourceRef,int mask,float expected)
    {
     receiver.SetFloat("_EyeNative",iris);receiver.SetFloat("_PreZStencilRefOption",sourceRef);
     cmd.Clear();cmd.SetRenderTarget(target);cmd.ClearRenderTarget(RTClearFlags.All,Color.clear,1,0);cmd.SetViewport(new Rect(0,0,4,4));
     cmd.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);cmd.SetGlobalVector("_WorldSpaceCameraPos",new Vector4(0,0,-2,1));
     cmd.DrawMesh(mesh,Matrix4x4.identity,receiver,0,receiver.FindPass(pass));cmd.ClearRenderTarget(RTClearFlags.Color,Color.clear);
     cmd.DrawProcedural(Matrix4x4.identity,read,mask,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(cmd);
     RenderTexture.active=target;image.ReadPixels(new Rect(0,0,4,4),0,0);image.Apply(false,false);float actual=image.GetPixel(2,2).r;
     report.rows.Add(new Row{pass=pass,eyeNative=iris,sourceRef=sourceRef,readMask=new[]{20,16,4}[mask],expected=expected,actual=actual});
     Need(actual==expected,"Eye stencil mismatch "+pass+" iris="+iris+" source="+sourceRef+" mask="+mask+" actual="+actual);
    }
   }
   catch(Exception e){report.error=e.ToString();throw;}
   finally
   {
    ShaderUtil.allowAsyncCompilation=oldAsync;RenderTexture.active=oldActive;cmd?.Release();if(target!=null){target.Release();Object.DestroyImmediate(target);}
    if(receiver!=null)Object.DestroyImmediate(receiver);if(read!=null)Object.DestroyImmediate(read);if(mesh!=null)Object.DestroyImmediate(mesh);if(image!=null)Object.DestroyImmediate(image);
    Directory.CreateDirectory("TestResults/AkekuriFurNative");File.WriteAllText("TestResults/AkekuriFurNative/eye-pregb-stencil-gpu.json",JsonUtility.ToJson(report,true));
   }
  }
  static void Check(Shader s){var errors=ShaderUtil.GetShaderMessages(s).Where(e=>e.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(e=>e.message)));}
  static void Need(bool b,string m){if(!b)throw new Exception(m);}
 }
}

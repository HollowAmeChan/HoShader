using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
 public static class EndfieldFurNormalOcclusionForwardChecks
 {
  [Serializable]sealed class Fixture{public string category;public float[] sampleRGBA;public float bumpScale,furAO,layer,expectedAO,expectedNormalZBeforeScale;}
  [Serializable]sealed class Document{public string schema;public bool passed;public int fixtureCount;public Fixture[] fixtures;}
  [Serializable]sealed class Row{public string name;public float expected,actual,maxError;}
  [Serializable]sealed class Report
  {
   public string schema="endfield-fur-normal-occlusion-forward-gpu-v1";
   public string scope="Actual Character ForwardLit AO debug output, using mapped source-encoding Fur/no Packed branch, single constant decoded RGBAFloat normal, raw UV1 layer and independently interpreted original PS769 expected values. Checks BumpScale independence, source floor and pre-scale Z and source AO/layer operands. Native-light flag control does not establish native final RGB. No-map/Packed cases preserve the previous scalar contract, not an original no-map AO oracle. No original BC7 sampling/raster/source skinning, active terrain/snow, whole lighting or image parity claim.";
   public bool passed;public string error,fixtureSHA256;public int draws,pixelChecks;public float maxError;public List<Row> rows=new List<Row>();
  }
  public static void Run()
  {
   var report=new Report();Material material=null;Mesh mesh=null;Texture2D normal=null,white=null,packed=null;RenderTexture target=null;CommandBuffer cmd=null;
   bool oldAsync=ShaderUtil.allowAsyncCompilation;Vector4 oldCamera=Shader.GetGlobalVector("_WorldSpaceCameraPos"),oldBias=Shader.GetGlobalVector("_EndfieldActorSurfaceSampling");
   try
   {
    Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Original Viewer D3D11 only.");ShaderUtil.allowAsyncCompilation=false;
    string path="TestResults/ArdeliaFurSource/fur-normal-occlusion-source-audit.json";byte[] raw=File.ReadAllBytes(path);var data=JsonUtility.FromJson<Document>(System.Text.Encoding.UTF8.GetString(raw));
    using(var sha=SHA256.Create())report.fixtureSHA256=BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","").ToLowerInvariant();
    Need(data.schema=="endfield-fur-normal-occlusion-source-v1"&&data.passed&&data.fixtureCount==216&&data.fixtures.Length==216,"Original Fur AO fixture contract changed.");
    var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null,"Character shader missing.");material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
    material.EnableKeyword("_CHARACTER_FUR");material.DisableKeyword("_CHARACTER_FUR_DYE");material.DisableKeyword("_CHARACTER_VFX_SPECIAL");
    normal=Tex(new Color(.5f,.5f,0,1));white=Tex(Color.white);packed=Tex(new Color(.2f,.3f,.37f,.5f));
    material.SetTexture("_BumpMap",normal);material.SetTexture("_BaseMap",white);material.SetTexture("_FurMap",white);material.SetTexture("_FurDirMap",white);material.SetTexture("_PackedMap",packed);
    material.SetColor("_BaseColor",Color.white);material.SetFloat("_MaterialType",1);material.SetFloat("_Surface",1);material.SetFloat("_NormalEncoding",1);material.SetFloat("_UseBumpMap",1);material.SetFloat("_UseSpecBumpMap",0);
    material.SetFloat("_UsePackedMap",0);material.SetFloat("_OcclusionStrength",1);material.SetFloat("_NativeIllumination",0);material.SetFloat("_DebugMode",7);
    material.SetFloat("_Cull",0);material.SetFloat("_ZTest",8);material.SetFloat("_ZWrite",0);material.SetFloat("_SrcBlend",1);material.SetFloat("_DstBlend",0);
    material.SetFloat("_AlphaClip",0);material.SetFloat("_FurLengthIntensity",0);material.SetFloat("_FurEdgeFade",0);material.SetFloat("_FurCutoffStart",0);material.SetFloat("_FurCutoffEnd",0);material.SetFloat("_FurSharpen",0);material.SetFloat("_FurNoise",0);material.SetFloat("_FurFlowBaseStrength",0);material.SetFloat("_BackFaceNormalFlip",1);
    ShaderUtil.CompilePass(material,material.FindPass("ForwardLit"),true);Check(shader);
    mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};mesh.vertices=new[]{new Vector3(-1,-1,.5f),new Vector3(-1,1,.5f),new Vector3(1,1,.5f),new Vector3(1,-1,.5f)};
    mesh.normals=Enumerable.Repeat(Vector3.forward,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};
    target=new RenderTexture(4,4,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);Need(target.Create(),"Forward AO target unavailable.");cmd=new CommandBuffer{name="Actual Fur source AO ForwardLit"};
    foreach(var f in data.fixtures)
    {
     normal.SetPixel(0,0,new Color(f.sampleRGBA[0],f.sampleRGBA[1],f.sampleRGBA[2],f.sampleRGBA[3]));normal.Apply(false,false);
     material.SetFloat("_BumpScale",f.bumpScale);material.SetFloat("_FurAO",f.furAO);SetLayer(f.layer);Draw(f.category+" scale="+f.bumpScale+" AO="+f.furAO+" layer="+f.layer,f.expectedAO);
    }
    // The no-map branch and its independent Packed.B modulation stay intact.
    material.SetFloat("_UseBumpMap",0);material.SetFloat("_UsePackedMap",1);material.SetFloat("_FurAO",.636f);
    foreach(float layer in new[]{0f,.5f,1f}){SetLayer(layer);Draw("no-map existing Packed.B scalar layer "+layer,.37f*Mathf.Lerp(.636f,1,layer));}
    // Native light publication does not own this surface normal/AO producer.
    material.SetFloat("_UseBumpMap",1);material.SetFloat("_UsePackedMap",0);material.SetFloat("_NativeIllumination",1);
    foreach(int index in new[]{9,99,189})
    {
     var f=data.fixtures[index];normal.SetPixel(0,0,new Color(f.sampleRGBA[0],f.sampleRGBA[1],f.sampleRGBA[2],f.sampleRGBA[3]));normal.Apply(false,false);material.SetFloat("_BumpScale",f.bumpScale);material.SetFloat("_FurAO",f.furAO);SetLayer(f.layer);Draw("native light flag / "+f.category,f.expectedAO);
    }
    report.passed=true;Debug.Log("ZMD_FUR_NORMAL_OCCLUSION_FORWARD_PASS draws="+report.draws+" max="+report.maxError.ToString("R"));
    void SetLayer(float layer){mesh.uv2=Enumerable.Repeat(new Vector2(layer,0),4).ToArray();}
    void Draw(string name,float expected)
    {
     cmd.Clear();cmd.SetRenderTarget(target);cmd.ClearRenderTarget(false,true,Color.clear);cmd.SetViewport(new Rect(0,0,4,4));cmd.SetViewProjectionMatrices(Matrix4x4.identity,Matrix4x4.identity);
     cmd.SetGlobalVector("_WorldSpaceCameraPos",new Vector4(0,0,4,1));cmd.SetGlobalVector("_EndfieldActorSurfaceSampling",new Vector4(1,-1,0,0));cmd.DrawMesh(mesh,Matrix4x4.identity,material,0,material.FindPass("ForwardLit"));Graphics.ExecuteCommandBuffer(cmd);Check(shader);
     var request=AsyncGPUReadback.Request(target,0);request.WaitForCompletion();Need(!request.hasError&&request.GetData<byte>().Length==4*4*16,"Native RGBAFloat readback failed.");var pixels=request.GetData<float>();var row=new Row{name=name,expected=expected,actual=pixels[0]};
     for(int p=0;p<16;p++)for(int c=0;c<4;c++){float e=c==3?1:expected,v=pixels[p*4+c];Need(float.IsFinite(v),"Nonfinite actual Forward AO.");if(c<3&&expected>0&&expected<1e-12f)Need(v>0&&Mathf.Abs((v-expected)/expected)<3e-6f,"Tiny source AO was flushed or rounded to zero: "+name);
      row.maxError=Mathf.Max(row.maxError,Mathf.Abs(v-e));report.pixelChecks++;}
     report.rows.Add(row);report.draws++;report.maxError=Mathf.Max(report.maxError,row.maxError);Need(row.maxError<=3e-6f,"Actual Forward AO mismatch: "+name+" max="+row.maxError.ToString("R"));
    }
   }
   catch(Exception e){report.error=e.ToString();throw;}
   finally
   {
    ShaderUtil.allowAsyncCompilation=oldAsync;Shader.SetGlobalVector("_WorldSpaceCameraPos",oldCamera);Shader.SetGlobalVector("_EndfieldActorSurfaceSampling",oldBias);cmd?.Release();if(target!=null){target.Release();Object.DestroyImmediate(target);}foreach(var x in new Object[]{mesh,material,normal,white,packed})if(x!=null)Object.DestroyImmediate(x);
    Directory.CreateDirectory("TestResults/ArdeliaFurSource");File.WriteAllText("TestResults/ArdeliaFurSource/fur-normal-occlusion-forward-gpu.json",JsonUtility.ToJson(report,true));
   }
  }
  static Texture2D Tex(Color c){var t=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};t.SetPixel(0,0,c);t.Apply();return t;}
  static void Need(bool b,string reason){if(!b)throw new InvalidDataException(reason);}
  static void Check(Shader s){var errors=ShaderUtil.GetShaderMessages(s).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));}
 }
}

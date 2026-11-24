using System;using System.Collections.Generic;using System.IO;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.Experimental.Rendering;using UnityEngine.Rendering;using Object=UnityEngine.Object;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
 public static class EndfieldR10SamplingChecks
 {
  [Serializable]sealed class Row{public string requested,actual,compatibleSample,compatibleRender;public bool reportedRender,reportedSample,created;public int rawBytes;public string rawHex;public Vector4 value,load,pointSample;public float loadError,pointError;}
  [Serializable]sealed class Report{public string schema="endfield-r10-native-load-probe-v1";public string scope="Actual render-target native-byte readback followed by separate Texture2D.Load and point SampleLevel into RGBAFloat. No scene or original game pixels.";public string error,defaultARGB2101010;public bool passed;public List<Row> rows=new List<Row>();}
  public static void Run()
  {
   var r=new Report();Material m=null;CommandBuffer cmd=null;RenderTexture source=null,dest=null;bool old=ShaderUtil.allowAsyncCompilation;
   try
   {
    if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new Exception("D3D11 only");ShaderUtil.allowAsyncCompilation=false;
    var shader=Shader.Find("Hidden/HoShader/Endfield/R10SamplingChecks");m=new Material(shader){hideFlags=HideFlags.HideAndDontSave};ShaderUtil.CompilePass(m,0,true);ShaderUtil.CompilePass(m,1,true);
    var compiled=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();if(compiled.Length>0)throw new Exception(string.Join("\n",compiled.Select(x=>x.message)));
    var standard=GraphicsFormatUtility.GetGraphicsFormat(RenderTextureFormat.ARGB2101010,RenderTextureReadWrite.Linear);r.defaultARGB2101010=standard.ToString();
    dest=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);if(!dest.Create())throw new Exception("Float target");cmd=new CommandBuffer();
    foreach(var f in new[]{GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2R10G10B10_UNormPack32,standard,GraphicsFormat.R8G8B8A8_UNorm}.Distinct())
    {
     var row=new Row{requested=f.ToString(),reportedRender=SystemInfo.IsFormatSupported(f,GraphicsFormatUsage.Render),reportedSample=SystemInfo.IsFormatSupported(f,GraphicsFormatUsage.Sample),compatibleSample=SystemInfo.GetCompatibleFormat(f,GraphicsFormatUsage.Sample).ToString(),compatibleRender=SystemInfo.GetCompatibleFormat(f,GraphicsFormatUsage.Render).ToString(),value=new Vector4(.19f,.47f,.83f,.7f)};r.rows.Add(row);
     if(!row.reportedRender)continue;
     source=new RenderTexture(new RenderTextureDescriptor(1,1){graphicsFormat=f,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,sRGB=false});row.created=source.Create();row.actual=source.graphicsFormat.ToString();if(!row.created){Object.DestroyImmediate(source);source=null;continue;}
     m.SetVector("_Value",row.value);cmd.Clear();cmd.SetRenderTarget(source);cmd.SetViewport(new Rect(0,0,1,1));cmd.DrawProcedural(Matrix4x4.identity,m,0,MeshTopology.Triangles,3);Graphics.ExecuteCommandBuffer(cmd);
     var raw=AsyncGPUReadback.Request(source,0);raw.WaitForCompletion();if(raw.hasError)throw new Exception("Raw read failed");var bytes=raw.GetData<byte>();row.rawBytes=bytes.Length;row.rawHex=BitConverter.ToString(bytes.ToArray());
     m.SetTexture("_Input",source);row.load=Read(0);row.pointSample=Read(1);
     // Separate consumer must see logical RGBA values in their channel order.
     for(int lane=0;lane<4;lane++){float max=lane==3&&f!=GraphicsFormat.R8G8B8A8_UNorm?3:lane==3?255:f==GraphicsFormat.R8G8B8A8_UNorm?255:1023;float expected=Mathf.Round(row.value[lane]*max)/max;row.loadError=Mathf.Max(row.loadError,Mathf.Abs(row.load[lane]-expected));row.pointError=Mathf.Max(row.pointError,Mathf.Abs(row.pointSample[lane]-expected));}
     Object.DestroyImmediate(source);source=null;
    }
    var native=r.rows.Single(x=>x.requested==GraphicsFormat.A2B10G10R10_UNormPack32.ToString());r.passed=native.created&&native.rawBytes==4&&native.loadError<.00098f&&native.pointError<.00098f;if(!r.passed)throw new Exception("Native R10 Load/sample probe failed");Debug.Log("ZMD_R10_SAMPLING_PASS "+JsonUtility.ToJson(r));
    Vector4 Read(float mode)
    {
     m.SetFloat("_ReadMode",mode);cmd.Clear();cmd.SetRenderTarget(dest);cmd.SetViewport(new Rect(0,0,1,1));cmd.DrawProcedural(Matrix4x4.identity,m,1,MeshTopology.Triangles,3);Graphics.ExecuteCommandBuffer(cmd);var q=AsyncGPUReadback.Request(dest,0);q.WaitForCompletion();if(q.hasError||q.GetData<byte>().Length!=16)throw new Exception("Float consumer readback failed");var a=q.GetData<float>();return new Vector4(a[0],a[1],a[2],a[3]);
    }
   }
   catch(Exception e){r.error=e.ToString();throw;}
   finally{ShaderUtil.allowAsyncCompilation=old;cmd?.Release();foreach(var x in new Object[]{m,source,dest})if(x!=null)Object.DestroyImmediate(x);Directory.CreateDirectory("TestResults/ArdeliaFurSource/NativePreGB");File.WriteAllText("TestResults/ArdeliaFurSource/NativePreGB/r10-load-gpu.json",JsonUtility.ToJson(r,true));}
  }
 }
}

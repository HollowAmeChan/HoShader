using System;using System.Collections.Generic;using System.IO;using System.Linq;using UnityEditor;using UnityEngine;using UnityEngine.Rendering;using Object=UnityEngine.Object;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
 public static class EndfieldFurNormalOcclusionSceneChecks
 {
  const string Output="TestResults/ArdeliaFurSource/NormalOcclusion";const int W=960,H=720;
  [Serializable]sealed class Row{public string name;public int changedPixels;public float maxHDR,maxAlpha;}
  [Serializable]sealed class Report{public string schema="endfield-fur-normal-occlusion-scene-v1";public string scope="Already loaded sole original Viewer/Ardelia. Original BC7 sRGB normal/source bias/time, existing native lights and shadow membership remain active. AO debug compares original normal with constant-flat normal then no-map scalar1; only this Fur02 material changes. Original beauty versus FurAO0 proves a real shading consumer and exact restoration. No source-frame/pixel, original BC7 hardware precision, weather or animation parity claim.";public bool passed;public string error,graphicsApi,targetFormat;public int renders;public Vector4 actualNativeIlluminationState;public List<Row> rows=new List<Row>();}
  public static void RunLoaded(EndfieldViewerController viewer)
  {
   var r=new Report();Material material=null;Camera camera=null;Texture2D flat=null;string materialJson=null;bool dirty=false;Vector3 oldPos=default;Quaternion oldRotation=default;float oldFov=0;
   try
   {
    Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.supportsAsyncGPUReadback,"Use sole original Viewer D3D11 with native async readback.");r.graphicsApi=SystemInfo.graphicsDeviceType.ToString();
    Need(viewer?.Character?.definition?.characterId=="chr_0025_ardelia","Use the already loaded Ardelia in the sole Viewer scene.");Need(viewer.Character.controls!=null&&viewer.Character.controls.previewCamera!=null,"Loaded actor preview camera missing.");Directory.CreateDirectory(Output);camera=viewer.Character.controls.previewCamera;oldPos=camera.transform.position;oldRotation=camera.transform.rotation;oldFov=camera.fieldOfView;
    var fur=viewer.Character.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_fur_01_lod0");Need(fur.sharedMaterials.Length>1&&fur.sharedMesh!=null,"Source Fur02 mesh/slot missing.");material=fur.sharedMaterials[1];Need(material!=null&&material.name=="M_actor_ardelia_fur_02"&&material.IsKeywordEnabled("_CHARACTER_FUR")&&material.GetFloat("_UseBumpMap")==1&&material.GetFloat("_UsePackedMap")==0&&material.GetFloat("_FurAO")==1&&material.GetFloat("_NativeIllumination")==1&&material.GetFloat("_DebugMode")==0,"Source mapped/no-Packed/native-beauty Fur02 contract changed.");
    materialJson=EditorJsonUtility.ToJson(material);dirty=EditorUtility.IsDirty(material);var originalN=material.GetTexture("_BumpMap");Need(originalN!=null,"Original normal map missing.");float debug=material.GetFloat("_DebugMode");
    var baked=new Mesh();Bounds bounds;try{fur.BakeMesh(baked);var vertices=baked.vertices;var indices=fur.sharedMesh.GetIndices(0).Distinct().ToArray();Need(indices.Length>0&&indices.All(i=>i>=0&&i<vertices.Length),"Fur source framing index range is empty or invalid.");var points=indices.Select(i=>fur.transform.TransformPoint(vertices[i])).ToArray();bounds=new Bounds(points[0],Vector3.zero);foreach(var point in points)bounds.Encapsulate(point);}finally{Object.DestroyImmediate(baked);}
    Vector3 front=Vector3.ProjectOnPlane(oldPos-viewer.Character.root.transform.position,Vector3.up);Need(!camera.orthographic&&front.sqrMagnitude>1e-8f,"Source preview camera cannot define this perspective frontal close-up.");front.Normalize();camera.fieldOfView=30;float distance=Mathf.Max(.45f,(bounds.extents.magnitude+.08f)/Mathf.Tan(15*Mathf.Deg2Rad)/Mathf.Min(1,W/(float)H));camera.transform.SetPositionAndRotation(bounds.center+front*distance,Quaternion.LookRotation(-front,Vector3.up));
    Render(null);var block=new MaterialPropertyBlock();fur.GetPropertyBlock(block,1);if(block.isEmpty)fur.GetPropertyBlock(block);r.actualNativeIlluminationState=block.GetVector("_EndfieldIlluminationState");Need(r.actualNativeIlluminationState.x==1&&r.actualNativeIlluminationState.y==2&&r.actualNativeIlluminationState.z==1,"Actual Fur02 native profile/directional/palette publication is not active.");
    var beauty=Render("beauty.png");var warm=Render(null);var baseline=Compare("warmed beauty repeat",beauty,warm);Need(baseline.maxHDR==0&&baseline.maxAlpha==0,"Fur AO beauty baseline is not stable.");
    material.SetFloat("_FurAO",0);var noRoot=Render("fur-ao-zero.png");Need(Compare("original FurAO1 versus source FurAO0",beauty,noRoot).changedPixels>100,"Source Fur AO has no real native-light contribution.");material.SetFloat("_FurAO",1);
    material.SetFloat("_DebugMode",7);var actualAO=Render("source-material-ao.png");
    flat=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};flat.SetPixel(0,0,new Color(.5f,.5f,0,1));flat.Apply();material.SetTexture("_BumpMap",flat);var flatAO=Render("flat-normal-material-ao.png");Need(Compare("AO debug source normal versus flat-Z1",actualAO,flatAO).changedPixels>100,"Actual BC7 normal contributes no source AO pixels.");
    material.SetFloat("_UseBumpMap",0);var noMap=Render(null);var scalar=Compare("flat mapped AO1 versus no-map scalar AO1",flatAO,noMap);Need(scalar.maxHDR==0&&scalar.maxAlpha==0,"Flat mapped branch does not meet its unchanged no-map scalar control.");
    material.SetTexture("_BumpMap",originalN);material.SetFloat("_UseBumpMap",1);var restoredAO=Render(null);var aoRepeat=Compare("source AO debug restored",actualAO,restoredAO);Need(aoRepeat.maxHDR==0&&aoRepeat.maxAlpha==0,"Source AO debug restoration is not exact.");
    material.SetFloat("_DebugMode",debug);var restored=Render(null);var repeat=Compare("source beauty restored",beauty,restored);Need(repeat.maxHDR==0&&repeat.maxAlpha==0,"Source beauty restoration is not exact.");Need(r.renders==9,"The nine-render Fur AO validation sequence changed.");r.passed=true;Debug.Log("ZMD_FUR_NORMAL_OCCLUSION_SCENE_PASS renders="+r.renders);
    Color[] Render(string png)
    {
     var rt=new RenderTexture(W,H,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=1};var oldTarget=camera.targetTexture;
     try
     {
      Need(rt.Create()&&rt.graphicsFormat==UnityEngine.Experimental.Rendering.GraphicsFormat.R32G32B32A32_SFloat,"Scene AO physical RGBAFloat target allocation failed.");r.targetFormat=rt.graphicsFormat.ToString();camera.targetTexture=rt;camera.Render();r.renders++;Check();var q=AsyncGPUReadback.Request(rt,0);q.WaitForCompletion();Need(q.done&&!q.hasError&&q.GetData<byte>().Length==W*H*16,"Native scene HDR readback failed.");var raw=q.GetData<float>();Need(raw.Length==W*H*4,"Scene AO native float stride changed.");var pixels=new Color[W*H];for(int i=0;i<pixels.Length;i++){pixels[i]=new Color(raw[i*4],raw[i*4+1],raw[i*4+2],raw[i*4+3]);Need(Finite(pixels[i]),"Nonfinite native HDR scene pixel.");}
      if(png!=null){var image=new Texture2D(W,H,TextureFormat.RGB24,false,false);try{image.SetPixels(pixels.Select(c=>new Color(Mathf.LinearToGammaSpace(c.r),Mathf.LinearToGammaSpace(c.g),Mathf.LinearToGammaSpace(c.b),1)).ToArray());image.Apply();File.WriteAllBytes(Output+"/"+png,image.EncodeToPNG());}finally{Object.DestroyImmediate(image);}}return pixels;
     }
     finally{camera.targetTexture=oldTarget;rt.Release();Object.DestroyImmediate(rt);}
    }
    Row Compare(string name,Color[] a,Color[] b){Need(a.Length==W*H&&b.Length==a.Length,"Scene comparison grid changed.");var row=new Row{name=name};for(int i=0;i<a.Length;i++){Need(Finite(a[i])&&Finite(b[i]),"Nonfinite source scene AO");float d=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Max(Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b)));row.maxHDR=Mathf.Max(row.maxHDR,d);row.maxAlpha=Mathf.Max(row.maxAlpha,Mathf.Abs(a[i].a-b[i].a));if(d>1e-5f)row.changedPixels++;}r.rows.Add(row);return row;}
   }
   catch(Exception e){r.error=e.ToString();throw;}
   finally
   {
    if(material!=null&&materialJson!=null){EditorJsonUtility.FromJsonOverwrite(materialJson,material);if(dirty)EditorUtility.SetDirty(material);else EditorUtility.ClearDirty(material);}if(camera!=null){camera.fieldOfView=oldFov;camera.transform.SetPositionAndRotation(oldPos,oldRotation);}if(flat!=null)Object.DestroyImmediate(flat);Directory.CreateDirectory(Output);File.WriteAllText(Output+"/scene-gpu.json",JsonUtility.ToJson(r,true));
   }
  }
  static void Need(bool b,string message){if(!b)throw new InvalidDataException(message);}
  static bool Finite(Color c)=>float.IsFinite(c.r)&&float.IsFinite(c.g)&&float.IsFinite(c.b)&&float.IsFinite(c.a);
  static void Check(){var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null,"Character shader missing.");var e=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(e.Length==0,string.Join("\n",e.Select(x=>x.message)));}
 }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP.Universal;
using HoShader.ZMD.Viewer.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
 public static class EndfieldArdeliaNativePreGBChecks
 {
  const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity",Output="TestResults/ArdeliaFurSource/NativePreGB";
  const int W=960,H=720;
  [Serializable]sealed class Row{public string name;public int coveredPixels,coveredHairPixels,changedPackedNormals,flatGeometricOverlap,maxFlatRGCodeDifference;public int[] sourceMetadataAlphaPixels=new int[4];public float hdrMax,alphaMax;}
  [Serializable]sealed class Report
  {
   public string schema="endfield-ardelia-native-pregb-scene-v3";
   public string scope="Sole original Viewer current-camera source-ordered independent native PreGB product. Exact source states/ten index-matched current skinned meshes; supported normal count comes from the verified installer report. Raw R10/R8/R32 readbacks match this render camera/frame. Whole geometric normal/depth buffers must repeat across source/flat/restored controls; flat Forward color may change. Source family metadata histograms are not per-material pixel-coverage proof. No source skinning/environment/background, later50-54/full opaque Outline/frame claim.";
   public bool passed,saved;public string error,status,normalProtocolManifestSHA256;public string restorationScope="Batch-only transient scene. Validation never saves scene/assets or round-trips scene references through JSON; a separate deployment runner persists the audited addition.";public int renders,sourceDraws,mappedDraws,expectedMappedDraws;public List<Row> rows=new List<Row>();
  }
  [Serializable]sealed class NormalProtocol{public string schema;public bool passed;public int drawCount;public NormalProtocolRow[] draws;}
  [Serializable]sealed class NormalProtocolRow{public int sourceEvent,normalMode,packedA2;public float metadataA,metadataB;public string sourceMaterial;}
  sealed class Capture{public Color[] hdr;public uint[] normal,geom;public byte[] coverage;public float[] depth,geomDepth;}
  [Serializable]sealed class Capability{public string format;public bool render,sample,linear;}
  [Serializable]sealed class Capabilities{public string api;public bool reversedZ;public int mrt;public List<Capability> formats=new List<Capability>();}
  public static void RunCapabilitiesBatch()
  {
   var r=new Capabilities{api=SystemInfo.graphicsDeviceType.ToString(),reversedZ=SystemInfo.usesReversedZBuffer,mrt=SystemInfo.supportedRenderTargetCount};
   foreach(var f in new[]{UnityEngine.Experimental.Rendering.GraphicsFormat.A2B10G10R10_UNormPack32,UnityEngine.Experimental.Rendering.GraphicsFormat.R8_UNorm,UnityEngine.Experimental.Rendering.GraphicsFormat.R32_SFloat,UnityEngine.Experimental.Rendering.GraphicsFormat.D32_SFloat_S8_UInt})
    r.formats.Add(new Capability{format=f.ToString(),render=SystemInfo.IsFormatSupported(f,UnityEngine.Experimental.Rendering.GraphicsFormatUsage.Render),sample=SystemInfo.IsFormatSupported(f,UnityEngine.Experimental.Rendering.GraphicsFormatUsage.Sample),linear=SystemInfo.IsFormatSupported(f,UnityEngine.Experimental.Rendering.GraphicsFormatUsage.Linear)});
   Directory.CreateDirectory(Output);File.WriteAllText(Output+"/device-capabilities.json",JsonUtility.ToJson(r,true));Debug.Log("ZMD_NATIVE_PREGB_DEVICE_CAPABILITIES "+JsonUtility.ToJson(r));
  }
  public static void RunMaterialPreflightBatch()
  {
   var result=EndfieldArdeliaNativePreGB.ValidateFormalMaterialInputsBatch();
   Need(result.preflightPassed&&result.sourceDrawCount==10&&result.mappedNormalDrawCount==10,"All-ten source material preflight failed.");
   Directory.CreateDirectory(Output);File.WriteAllText(Output+"/material-preflight.json",JsonUtility.ToJson(result,true));
   Debug.Log("ZMD_ARDELIA_NATIVE_PREGB_MATERIAL_PREFLIGHT_PASS materials="+result.sourceDrawCount);
  }
  static bool checkFurAOScene;
  public static void RunAllWithFurAOBatch()
  {
   checkFurAOScene=true;try{RunAllBatch();}finally{checkFurAOScene=false;}
  }
  public static void RunAllBatch()
  {
   RunCapabilitiesBatch();
   EndfieldR10SamplingChecks.Run();
   RunMaterialPreflightBatch();
   EndfieldHairPreGBNormalChecks.RunProduction();
   EndfieldSurfacePreGBNormalChecks.RunProduction();
   EndfieldNativePreGBPassChecks.Run();
   if(checkFurAOScene)
   {
    var fur=AssetDatabase.LoadAssetAtPath<Material>("Assets/EndfieldLocal/Ardelia/Materials/M_actor_ardelia_fur_02.mat");
    var carrier=AssetDatabase.LoadAssetAtPath<Material>("Assets/EndfieldLocal/Ardelia/Materials/M_actor_ardelia_fur_01.mat");
    Need(fur!=null&&carrier!=null&&fur.GetFloat("_NormalEncoding")==1&&fur.GetFloat("_UseBumpMap")==1&&fur.GetFloat("_UsePackedMap")==0&&fur.GetFloat("_FurAO")==1&&fur.GetFloat("_NativeIllumination")==1&&fur.GetFloat("_DebugMode")==0
      &&fur.GetTexture("_BumpMap")==carrier.GetTexture("_BumpMap"),"Original mapped Fur AO material preflight changed.");
    EndfieldFurNormalOcclusionChecks.RunProduction();EndfieldFurNormalOcclusionForwardChecks.Run();
   }
   RunBatch();
  }
  public static void RunBatch()
  {
   var report=new Report();bool oldAsync=ShaderUtil.allowAsyncCompilation;
   try
   {
    Need(Application.isBatchMode&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Closed original Viewer batch/D3D11 only.");Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
    EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
    var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
    if(viewer.document!=null)viewer.document.enabled=false;
    int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
    Need(index>=0&&viewer.SelectCharacter(index),"Ardelia unavailable.");viewer.SetPaused(true);viewer.ResetCamera();
    var actor=viewer.Character;var camera=actor.controls.previewCamera;
    Vector3 oldPosition=camera.transform.position;
    var hair=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
    var hairMat=hair.sharedMaterials[0];var hn=hairMat.GetTexture("_BumpMap");var brow=hairMat.GetTexture("_HairBrowMask");
    var flat=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};flat.SetPixel(0,0,new Color(.5f,.5f,0,1));flat.Apply();
    var black=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};black.SetPixel(0,0,Color.black);black.Apply();
    EndfieldNativePreGB native=null;
    try
    {
     Vector3 front=Vector3.ProjectOnPlane(oldPosition-actor.root.transform.position,Vector3.up).normalized;
     Vector3 center=hair.bounds.center;camera.fieldOfView=30;camera.transform.SetPositionAndRotation(center+front*1.2f,Quaternion.LookRotation(-front,Vector3.up));
     Render(null,null);Color[] before=Render(null,"before-native-product.png").hdr;
     var preflight=EndfieldArdeliaNativePreGB.Configure(actor,true);Need(preflight.Audit.preflightPassed&&preflight.DrawCount==10&&preflight.Audit.mappedNormalDrawCount>0&&preflight.Audit.mappedNormalDrawCount<=preflight.DrawCount,"Source ten-draw preflight failed.");report.expectedMappedDraws=preflight.Audit.mappedNormalDrawCount;
     if(report.expectedMappedDraws==10)
     {
      byte[] protocolBytes=File.ReadAllBytes("TestResults/ArdeliaFurSource/pregb-normal-mode-source-manifest.json");var protocol=JsonUtility.FromJson<NormalProtocol>(System.Text.Encoding.UTF8.GetString(protocolBytes));
      Need(protocol!=null&&protocol.schema=="endfield-ardelia-pregb-normal-mode-source-v1"&&protocol.passed&&protocol.drawCount==10&&protocol.draws?.Length==10,"Missing authoritative all-ten normal protocol.");
      using(var sha=SHA256.Create())report.normalProtocolManifestSHA256=BitConverter.ToString(sha.ComputeHash(protocolBytes)).Replace("-","").ToLowerInvariant();
      foreach(var row in preflight.Audit.draws)
      {
       var original=protocol.draws.Single(x=>x.sourceEvent==row.sourceEvent);
       Need(row.normalMode==original.normalMode&&row.materialPath.EndsWith("/"+original.sourceMaterial+".mat",StringComparison.Ordinal)&&original.metadataB==0&&Mathf.RoundToInt(original.metadataA*3)==original.packedA2,"Installed normal mapping differs from its source protocol.");
      }
     }
     var configuration=EndfieldArdeliaNativePreGB.Configure(actor);native=configuration.Component;Need(configuration.Audit.mappedNormalDrawCount==report.expectedMappedDraws,"Installer changed mapped normal scope after dry-run.");
     File.WriteAllText(Output+"/installed-inputs.json",JsonUtility.ToJson(configuration.Audit,true));
     foreach(var binding in native.bindings)ShaderUtil.CompilePass(binding.material,binding.material.FindPass("EndfieldNativePreGBNormal"),true);CheckShader();
     var source=Render(native,"native-product-on.png");Need(source.coverage.Count(x=>x==255)>100,"No real mapped Hair pixels were produced: "+native.LastStatus);
     var first=Summarize("actual source HN product",source);CompareHDR(first,before,source.hdr);Need(first.hdrMax==0&&first.alphaMax==0,"New private product changed existing HDR/alpha.");
     foreach(int pixel in Enumerable.Range(0,source.coverage.Length))
     {
      Need(source.coverage[pixel]==0||source.coverage[pixel]==255,"Coverage is not exact R8 zero/one.");
      if(source.coverage[pixel]!=0){Need(((source.normal[pixel]>>20)&1023u)==0,"Source PreGB B metadata changed.");if(report.expectedMappedDraws==1)Need((source.normal[pixel]>>30)==3u,"Hair-only source scope changed A metadata.");}
      else Need(source.normal[pixel]==0,"Unsupported normal must remain explicitly invalid/zero.");
     }
     hairMat.SetTexture("_BumpMap",flat);var flatCapture=Render(native,null);
     var flatRow=Summarize("flat HN actual receiver normal control",flatCapture);
     Need(source.coverage.SequenceEqual(flatCapture.coverage)&&source.depth.SequenceEqual(flatCapture.depth),"Normal-only control changed source raster coverage/depth.");NeedGeometrySame("source/flat HN",source,flatCapture);
     for(int pixel=0;pixel<source.normal.Length;pixel++)
     {
      if(source.coverage[pixel]==0||(source.normal[pixel]>>30)!=3u)continue; // Source-confirmed Hair is the sole A3 family.
      if(source.normal[pixel]!=flatCapture.normal[pixel])flatRow.changedPackedNormals++;
      if((flatCapture.geom[pixel]>>30)!=3u||Mathf.Abs(flatCapture.geomDepth[pixel]-flatCapture.depth[pixel])>1e-6f)continue;
      flatRow.flatGeometricOverlap++;
      for(int shift=0;shift<=10;shift+=10)flatRow.maxFlatRGCodeDifference=Math.Max(flatRow.maxFlatRGCodeDifference,
       Math.Abs((int)((flatCapture.normal[pixel]>>shift)&1023u)-(int)((flatCapture.geom[pixel]>>shift)&1023u)));
     }
     Need(flatRow.changedPackedNormals>0&&flatRow.flatGeometricOverlap>100&&flatRow.maxFlatRGCodeDifference<=1,"Flat HN/actual geometric normal grid control failed.");
     hairMat.SetTexture("_BumpMap",hn);var repeat=Render(native,null);var repeatRow=Summarize("source HN restored raw buffers",repeat);CompareHDR(repeatRow,source.hdr,repeat.hdr);NeedGeometrySame("source/restored HN",source,repeat);
     Need(source.normal.SequenceEqual(repeat.normal)&&source.coverage.SequenceEqual(repeat.coverage)&&source.depth.SequenceEqual(repeat.depth)
       &&repeatRow.hdrMax==0&&repeatRow.alphaMax==0,"Restored native product is not exact.");
     hairMat.SetTexture("_HairBrowMask",black);var clipped=Render(native,null);var clipRow=Summarize("source Brow black rejects mapped Hair",clipped);
     Need(first.coveredHairPixels>100&&clipRow.coveredHairPixels==0,"Native source Brow clip did not reject Hair01; other mapped families may remain valid.");Need(report.expectedMappedDraws!=1||clipRow.coveredPixels==0,"Hair-only product retained unsupported coverage after Brow rejection.");hairMat.SetTexture("_HairBrowMask",brow);
     native.enabled=false;var off=Render(null,null);var offRow=new Row{name="native product disabled HDR isolation"};CompareHDR(offRow,before,off.hdr);report.rows.Add(offRow);
     Need(offRow.hdrMax==0&&offRow.alphaMax==0,"Private native pass leaked into shared rendering.");native.enabled=true;
     var final=Render(native,null);var finalRow=Summarize("all source inputs restored",final);CompareHDR(finalRow,source.hdr,final.hdr);NeedGeometrySame("source/all inputs restored",source,final);
     Need(final.normal.SequenceEqual(source.normal)&&final.coverage.SequenceEqual(source.coverage)&&finalRow.hdrMax==0&&finalRow.alphaMax==0,"Final source restoration changed output.");
     report.sourceDraws=native.LastExecutedDrawCount;report.mappedDraws=native.LastMappedNormalDrawCount;report.status=native.LastStatus;
     Need(report.sourceDraws==10&&report.mappedDraws==report.expectedMappedDraws,"Native source pass count mismatch.");
     if(checkFurAOScene)EndfieldFurNormalOcclusionSceneChecks.RunLoaded(viewer);
     report.passed=true;report.saved=false;
     Debug.Log("ZMD_ARDELIA_NATIVE_PREGB_SCENE_PASS renders="+report.renders+" pixels="+first.coveredPixels+" hnChanged="+flatRow.changedPackedNormals);
    }
    finally{hairMat.SetTexture("_BumpMap",hn);hairMat.SetTexture("_HairBrowMask",brow);Object.DestroyImmediate(flat);Object.DestroyImmediate(black);}
    Capture Render(EndfieldNativePreGB component,string png)
    {
     var capture=new Capture();var replies=new Dictionary<string,EndfieldNativePreGB.Readback>();var callbackErrors=new List<string>();int expectedFrame=Time.frameCount;
     if(component!=null)component.RequestReadback(value=>{lock(replies){if(value==null){callbackErrors.Add("Null native readback");return;}if(!string.IsNullOrEmpty(value.error)){callbackErrors.Add(value.error);return;}if(value.width!=W||value.height!=H||value.camera!=camera.GetInstanceID()||value.frame!=expectedFrame){callbackErrors.Add("Readback camera/frame/grid mismatch");return;}if(string.IsNullOrEmpty(value.label)||replies.ContainsKey(value.label)){callbackErrors.Add("Missing/duplicate readback label");return;}replies.Add(value.label,value);}});
     var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};var image=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);
     var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
     try
     {
      Need(target.Create(),"HDR target allocation failed.");camera.targetTexture=target;camera.Render();report.renders++;CheckShader();AsyncGPUReadback.WaitAllRequests();
      RenderTexture.active=target;image.ReadPixels(new Rect(0,0,W,H),0,0);image.Apply();capture.hdr=image.GetPixels();
      if(component!=null)
      {
       Need(callbackErrors.Count==0,string.Join("; ",callbackErrors));Need(replies.Count==5,"Native raw readback count="+replies.Count+" status="+component.LastStatus);Need(component.LastExecutedCameraInstanceId==camera.GetInstanceID()&&component.LastExecutedFrame==expectedFrame,"Executed producer camera/frame mismatch.");
       capture.normal=U32(replies["native-normal-r10"].data);capture.coverage=replies["native-coverage-r8"].data;
       capture.depth=F32(replies["native-selected-depth-r32"].data);capture.geom=U32(replies["geometric-normal-r10"].data);capture.geomDepth=F32(replies["geometric-depth-r32"].data);
       Need(capture.normal.Length==W*H&&capture.coverage.Length==W*H&&capture.depth.Length==W*H&&capture.geom.Length==W*H&&capture.geomDepth.Length==W*H,"Readback raw byte strides changed.");Need(capture.depth.All(FiniteUnitDepth)&&capture.geomDepth.All(FiniteUnitDepth),"Raw selected/geometric depth is nonfinite or outside [0,1].");
      }
      if(png!=null){var outImage=new Texture2D(W,H,TextureFormat.RGB24,false,false);outImage.SetPixels(capture.hdr.Select(c=>new Color(Mathf.LinearToGammaSpace(c.r),Mathf.LinearToGammaSpace(c.g),Mathf.LinearToGammaSpace(c.b),1)).ToArray());outImage.Apply();File.WriteAllBytes(Output+"/"+png,outImage.EncodeToPNG());Object.DestroyImmediate(outImage);}
      return capture;
     }
     finally{camera.targetTexture=oldTarget;RenderTexture.active=oldActive;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
    }
    Row Summarize(string name,Capture c){var row=new Row{name=name,coveredPixels=c.coverage.Count(x=>x==255)};for(int pixel=0;pixel<c.coverage.Length;pixel++)if(c.coverage[pixel]==255){int alpha=(int)(c.normal[pixel]>>30);row.sourceMetadataAlphaPixels[alpha]++;if(alpha==3)row.coveredHairPixels++;}report.rows.Add(row);return row;}
   }
   catch(Exception e){report.error=e.ToString();Debug.LogException(e);throw;}
   finally{ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);File.WriteAllText(Output+"/scene-gpu.json",JsonUtility.ToJson(report,true));}
  }
  static uint[] U32(byte[] bytes){Need(bytes!=null&&bytes.Length==W*H*4,"R10 raw readback byte length mismatch.");var result=new uint[bytes.Length/4];Buffer.BlockCopy(bytes,0,result,0,bytes.Length);return result;}
  static float[] F32(byte[] bytes){Need(bytes!=null&&bytes.Length==W*H*4,"R32 raw readback byte length mismatch.");var result=new float[bytes.Length/4];Buffer.BlockCopy(bytes,0,result,0,bytes.Length);return result;}
  static bool FiniteUnitDepth(float value)=>!float.IsNaN(value)&&!float.IsInfinity(value)&&value>=0&&value<=1;
  static void NeedGeometrySame(string label,Capture source,Capture candidate){Need(source.geom.SequenceEqual(candidate.geom)&&source.geomDepth.SequenceEqual(candidate.geomDepth),label+" changed the complete geometric normal/depth buffers.");}
  static void CompareHDR(Row row,Color[] a,Color[] b){for(int p=0;p<a.Length;p++){row.hdrMax=Mathf.Max(row.hdrMax,Mathf.Abs(a[p].r-b[p].r),Mathf.Abs(a[p].g-b[p].g),Mathf.Abs(a[p].b-b[p].b));row.alphaMax=Mathf.Max(row.alphaMax,Mathf.Abs(a[p].a-b[p].a));}}
  static void CheckShader(){var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null,"Character shader absent.");var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));}
  static void Need(bool value,string reason){if(!value)throw new Exception(reason);}
 }
}

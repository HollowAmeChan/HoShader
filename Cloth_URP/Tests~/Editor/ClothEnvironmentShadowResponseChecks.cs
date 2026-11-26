using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LWGUI;
using LWGUI.Runtime.LwguiGradient;

public static class ClothEnvironmentShadowResponseChecks
{
 static int checks;
 static void Check(bool value,string message){++checks;if(!value)throw new InvalidOperationException("SHADOW_RESPONSE_FAMILY "+message);}
 public static void Run()
 {
  Check(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"),"private fixture host");
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(renderer);
  GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
  RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;
  var camera=new GameObject("ProbeCamera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-4);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.orthographic=true;camera.orthographicSize=1.25f;camera.allowHDR=true;
  var light=new GameObject("ProbeKey").AddComponent<Light>();light.type=LightType.Directional;light.color=Color.white;light.intensity=1;light.transform.rotation=Quaternion.identity;RenderSettings.sun=light;
  var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};
  var subject=new GameObject("ProbeSubject");subject.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=subject.AddComponent<MeshRenderer>();
  var target=new RenderTexture(65,65,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);var capture=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
  Color Sample(){var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};RenderPipeline.SubmitRenderRequest(camera,request);var previous=RenderTexture.active;RenderTexture.active=target;capture.ReadPixels(new Rect(32,32,1,1),0,0);capture.Apply();RenderTexture.active=previous;return capture.GetPixel(0,0);}
  string folder="Assets/__FamilyShadowProbe_"+DateTime.UtcNow.Ticks;AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));
  var g=new LwguiGradient();for(int c=0;c<4;c++)g.rawCurves[c]=AnimationCurve.Linear(0,0,1,0);var weights=ShadowRampStorage.CreateWeighted(folder+"/weight.asset",g,64);
  Shader.SetGlobalFloat("_HoAOAvailable",0);
  var independent=new LwguiGradient();independent.rawCurves[0]=AnimationCurve.Linear(0,0,1,0);independent.rawCurves[1]=AnimationCurve.Linear(0,0,1,1);independent.rawCurves[2]=AnimationCurve.Linear(0,1,1,1);independent.rawCurves[3]=AnimationCurve.Linear(0,0,1,0);var independentWeights=ShadowRampStorage.CreateWeighted(folder+"/independent.asset",independent,64);
  var fractional=new LwguiGradient();fractional.rawCurves[0]=AnimationCurve.Linear(0,0,1,1);fractional.rawCurves[1]=AnimationCurve.Linear(0,1,1,1);fractional.rawCurves[2]=AnimationCurve.Linear(0,1,1,1);fractional.rawCurves[3]=AnimationCurve.Linear(0,0,1,0);var fractionalWeights=ShadowRampStorage.CreateWeighted(folder+"/fractional.asset",fractional,64);
  foreach(var family in new[]{"Cloth","Environment"})
  {
   string package=family=="Cloth"?"com.hoshader.cloth-urp":"com.hoshader.environment-urp";
   var shader=AssetDatabase.LoadAssetAtPath<Shader>("Packages/"+package+"/Runtime/Shaders/"+family+".shader");Check(shader!=null,family+" shader exists");
   var mat=new Material(shader);mr.sharedMaterial=mat;string ramp="_ShadowRamp";
   void Set(string key,float value){if(mat.HasProperty(key))mat.SetFloat(key,value);}
   void Sync(){if(family=="Cloth")HoShader.ClothURP.Editor.ClothMaterialUtility.SyncMaterial(mat);else HoShader.EnvironmentURP.Editor.EnvironmentMaterialUtility.SyncMaterial(mat);}
   mat.SetColor("_BaseColor",new Color(.8f,.6f,.4f,1));Set("_MainLightStrength",1);Set("_AdditionalLightStrength",0);Set("_EnvironmentStrength",0);Set("_EnvironmentDiffuseStrength",0);Set("_EnvironmentReflectionStrength",0);Set("_EnvironmentDiffuse",0);Set("_EnvironmentReflection",0);Set("_PrimaryHighlightStrength",0);Set("_SecondaryHighlightStrength",0);Set("_SpecularStrength",0);Set("_DirectSpecularStrength",0);Set("_OutlineEnabled",0);Set("_OutlineWidth",0);Set("_AODarkStrength",0);Set("_Cull",0);Set("_UseSpecular",0);Set("_SpecularHighlights",0);Set("_UseEnvironmentLighting",0);Set("_AdditionalLightIntensity",0);Set("_MainLightShadowStrength",0);
   mat.SetTexture(ramp,Texture2D.whiteTexture);Sync();Check(mat.GetFloat("_ShadowResponseMode")==0,family+" color selection mode");Color native=Sample();
   mat.SetTexture(ramp,weights.LookupTexture);Sync();Check(mat.GetFloat("_ShadowResponseMode")==1,family+" weight selection mode");
   mat.SetVector("_ShadowResponseAOParams",new Vector4(0,1,0,1));mat.SetVector("_ShadowResponseMaskParams",new Vector4(0,1,1,1));mat.SetColor("_ShadowResponseColor1",new Color(.2f,.4f,.6f,1));
   Color weighted=Sample();Check(weighted.r>.005f&&weighted.r<native.r*.4f&&weighted.b>weighted.r*.9f,family+" main weight response "+native+" -> "+weighted);
   Set("_ShadowResponseEnabled",0);Color disabled=Sample();Check(Mathf.Abs(disabled.r-native.r)<.025f,family+" disabled imported unshaded main "+disabled+" native "+native);
   mat.SetTexture(ramp,Texture2D.whiteTexture);Sync();Check(mat.GetFloat("_ShadowResponseMode")==0,family+" switching back restores native semantics");
   if(true)
   {
    Set("_ReceiveShadows",0);Set("_UseHoShadowCast",0);Sync();Check(!mat.IsKeywordEnabled((family=="Cloth"?"_CLOTH_HO_SHADOWS":"_ENVIRONMENT_HO_SHADOWS")),family+" native Ho keyword remains off");
    mat.SetTexture(ramp,independentWeights.LookupTexture);Set("_ShadowResponseEnabled",1);mat.SetVector("_ShadowResponseReceive",new Vector4(0,1,0,0));mat.SetColor("_ShadowResponseColor1",Color.white);mat.SetColor("_ShadowResponseColor2",new Color(.1f,.2f,1,1));Sync();Color independentLit=Sample();
    mr.SetShaderUserValue(0x0101u);var atlas=new Texture2D(8,8,TextureFormat.RFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};atlas.SetPixelData(Enumerable.Repeat(SystemInfo.usesReversedZBuffer?.75f:.25f,64).ToArray(),0);atlas.Apply();
    void VectorRow(string key,int length,Vector4 value){var values=new Vector4[length];values[0]=value;Shader.SetGlobalVectorArray(key,values);}
    VectorRow("_HoCSGroupSlices",64,new Vector4(0,1,0,0));VectorRow("_HoCSPartMasks",1024,new Vector4(0,1,0,0));var worldToSlice=Matrix4x4.identity;worldToSlice.m03=.5f;worldToSlice.m13=.5f;worldToSlice.m23=.5f;var matrices=new Matrix4x4[16];matrices[0]=worldToSlice;Shader.SetGlobalMatrixArray("_HoCSWorldToShadow",matrices);matrices[0]=Matrix4x4.identity;Shader.SetGlobalMatrixArray("_HoCSWorldToBounds",matrices);VectorRow("_HoCSTileRects",16,new Vector4(0,0,1,1));VectorRow("_HoCSParameters",16,new Vector4(0,1,1,.125f));VectorRow("_HoCSDepthParameters",16,Vector4.one);Shader.SetGlobalVector("_HoCSAtlasSize",new Vector4(.125f,.125f,8,8));Shader.SetGlobalVector("_HoCSPcssParams",Vector4.zero);Shader.SetGlobalVector("_HoCSPcssParams2",new Vector4(0,0,1,0));Shader.SetGlobalTexture("_HoCSAtlas",atlas);Shader.SetGlobalInt("_HoCSCount",1);Shader.SetGlobalFloat("_HoCSActive",1);Color independentShadow=Sample();
    Check(independentShadow.r<independentLit.r*.15f&&independentShadow.b>independentLit.b*.9f,family+" second lane receives Ho independently "+independentLit+" -> "+independentShadow);
    mat.SetTexture(ramp,fractionalWeights.LookupTexture);mat.SetVector("_ShadowResponseReceive",new Vector4(.373f,0,0,0));mat.SetVector("_ShadowResponseParams",new Vector4(1,0,0,0));mat.SetColor("_ShadowResponseColor1",Color.black);mat.SetColor("_ShadowResponseColor2",Color.clear);mat.SetColor("_ShadowResponseColor3",Color.clear);mat.SetColor("_ShadowResponseBorderColor",Color.black);Set("_ReceiveShadows",1);Set("_MainLightShadowStrength",.373f);Sync();Color fractionalShadow=Sample();
    Check(Mathf.Abs(fractionalShadow.r/independentLit.r-.627f)<.01f,family+" fractional receive applies once to raw cast "+fractionalShadow+" / "+independentLit);
    Set("_ReceiveShadows",0);Set("_MainLightShadowStrength",0);mat.SetVector("_ShadowResponseReceive",new Vector4(0,1,0,0));mat.SetTexture(ramp,independentWeights.LookupTexture);mat.SetColor("_ShadowResponseColor1",Color.white);mat.SetColor("_ShadowResponseColor2",new Color(.1f,.2f,1,1));Sync();
    Set("_UseHoShadowCast",1);Sync();Color nativeKeywordOn=Sample();Check(Mathf.Abs(nativeKeywordOn.r-independentShadow.r)<.01f&&Mathf.Abs(nativeKeywordOn.b-independentShadow.b)<.01f,family+" native keyword does not double imported visibility");Set("_UseHoShadowCast",0);Sync();
    mat.SetVector("_ShadowResponseReceive",Vector4.zero);Color noReception=Sample();Check(Mathf.Abs(noReception.r-independentLit.r)<.025f,family+" receive lanes bypass raw Ho");
    mat.SetTexture(ramp,Texture2D.whiteTexture);Sync();Color nativeHoOff=Sample();Shader.SetGlobalFloat("_HoCSActive",0);Color nativeNoHo=Sample();Check(Mathf.Abs(nativeHoOff.r-nativeNoHo.r)<.01f,family+" native keyword off still ignores Ho");Check(mat.GetFloat("_ReceiveShadows")==0&&mat.GetFloat("_UseHoShadowCast")==0&&!mat.IsKeywordEnabled((family=="Cloth"?"_CLOTH_HO_SHADOWS":"_ENVIRONMENT_HO_SHADOWS")),family+" independent response does not mutate native receive state");UnityEngine.Object.DestroyImmediate(atlas);
   }
   Check(!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"),family+" no compiled shader errors");
   Debug.Log("SHADOW_RESPONSE_FAMILY_SAMPLE "+family+" native="+native+" weights="+weighted+" disabled="+disabled);UnityEngine.Object.DestroyImmediate(mat);
  }
  AssetDatabase.DeleteAsset(folder);File.WriteAllText("D:/Temp/ho-shadow-response-cloth-environment-20261126.json","{\"assertions\":"+checks+",\"passed\":true}");Debug.Log("SHADOW_RESPONSE_FAMILY_OK assertions="+checks+" gpu="+SystemInfo.graphicsDeviceType);
 }
}

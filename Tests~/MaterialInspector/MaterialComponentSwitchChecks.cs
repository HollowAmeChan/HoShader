using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

// Explicit disposable-host regression. Does not save any scene or material.
public static class MaterialComponentSwitchChecks
{
 const int Size=64;
 [Serializable] sealed class Observation {public string name;public float positiveDelta,zeroReferenceDelta;}
 [Serializable] sealed class Report {public bool passed;public string unity,error;public int assertions;public List<Observation> observations=new();}
 static Report report;
 static void Need(bool ok,string message){report.assertions++;if(!ok)throw new InvalidOperationException("COMPONENT_SWITCH: "+message);}
 static float Delta(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b));
 public static void Run()
 {
  if(!File.Exists("HoValidationHost.txt") && !Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Disposable host required");
  string path=Environment.GetEnvironmentVariable("HO_MATERIAL_COMPONENT_REPORT");if(string.IsNullOrEmpty(path)||!Path.IsPathRooted(path)||File.Exists(path))throw new InvalidOperationException("Fresh absolute JSON required");
  if(Path.GetFullPath(path).StartsWith(Path.GetFullPath(Application.dataPath),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Report outside Assets required");
  Directory.CreateDirectory(Path.GetDirectoryName(path));report=new Report{unity=Application.unityVersion};bool previousAsync=ShaderUtil.allowAsyncCompilation;
  try{
   Need(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null,"real graphics device");ShaderUtil.allowAsyncCompilation=false;EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   using var fixture=new Fixture();var errors=new List<Exception>();void Check(Action action){try{action();}catch(Exception e){errors.Add(e);Debug.LogException(e);}}
   foreach(string family in new[]{"Skin","Eye","Environment","Commercial"})Check(()=>fixture.EnvironmentSwitch(family));
   foreach(string family in new[]{"Skin","Eye","Environment","Commercial","Cloth"})Check(()=>fixture.CustomEnvironment(family));
   fixture.ForwardPlus();
   foreach(string family in new[]{"Skin","Eye","Environment","Commercial","Cloth"})Check(()=>fixture.CustomEnvironment(family));
   foreach(string family in new[]{"Skin","Eye","Commercial"})Check(()=>fixture.SpecularSwitch(family));
   Check(fixture.EmissionSwitch);Check(fixture.EmissionAdapter);
   if(errors.Count>0)throw new AggregateException("Independent groups were still checked",errors);report.passed=true;
  }catch(Exception e){report.error=e.ToString();throw;}
  finally{ShaderUtil.allowAsyncCompilation=previousAsync;File.WriteAllText(path,JsonUtility.ToJson(report,true));}
  Debug.Log("MATERIAL_COMPONENT_SWITCHES_OK assertions="+report.assertions+" report="+path);
 }
 sealed class Fixture:IDisposable
 {
  readonly List<Object> objects=new();readonly RenderPipelineAsset oldDefault=GraphicsSettings.defaultRenderPipeline,oldQuality=QualitySettings.renderPipeline;
  readonly string oldTag=Shader.globalRenderPipeline;readonly AmbientMode oldAmbientMode=RenderSettings.ambientMode;
  readonly Color oldAmbient=RenderSettings.ambientLight;readonly SphericalHarmonicsL2 oldProbe=RenderSettings.ambientProbe;
  readonly float oldAmbientIntensity=RenderSettings.ambientIntensity,oldReflection=RenderSettings.reflectionIntensity;
  readonly Material oldSky=RenderSettings.skybox;readonly Light oldSun=RenderSettings.sun;readonly bool oldFog=RenderSettings.fog;
  UniversalRendererData pipelineData;UniversalRenderPipelineAsset pipeline;
  readonly Camera camera;readonly Light key;readonly MeshRenderer renderer;readonly RenderTexture target;readonly Texture2D readback;
  Material material;
  T Own<T>(T value)where T:Object{objects.Add(value);return value;}
  public Fixture(){
   var data=Own(ScriptableObject.CreateInstance<UniversalRendererData>());data.renderingMode=RenderingMode.Forward;
   pipelineData=data;pipeline=Own(UniversalRenderPipelineAsset.Create(data));pipeline.msaaSampleCount=1;GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
   RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;RenderSettings.ambientIntensity=0;RenderSettings.reflectionIntensity=0;RenderSettings.skybox=null;RenderSettings.fog=false;
   var mesh=Own(new Mesh());mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};
   mesh.triangles=new[]{0,1,2,0,2,3};mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();mesh.RecalculateBounds();
   var go=Own(new GameObject("Component regression quad"));go.AddComponent<MeshFilter>().sharedMesh=mesh;renderer=go.AddComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
   camera=Own(new GameObject("Component regression camera")).AddComponent<Camera>();camera.enabled=false;camera.transform.position=new Vector3(0,0,-3);camera.orthographic=true;camera.orthographicSize=1.2f;camera.aspect=1;camera.nearClipPlane=.1f;camera.farClipPlane=15;camera.allowHDR=true;camera.allowMSAA=false;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;
   key=Own(new GameObject("Component regression key")).AddComponent<Light>();key.type=LightType.Directional;key.intensity=1;key.shadows=LightShadows.None;RenderSettings.sun=key;
   target=Own(new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear));Need(target.Create(),"render target created");readback=Own(new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true));
  }
  static string ShaderName(string family)=>family=="Cloth"?"Ho/Cloth/URP/Cloth":family=="Environment"?"Ho/Environment/URP/Lit":family=="Commercial"?"Ho/Skin/URP/Commercial":family=="Eye"?"Ho/Skin/URP/Eye":"Ho/Skin/URP/Stylized";
  public void ForwardPlus(){GraphicsSettings.defaultRenderPipeline=null;QualitySettings.renderPipeline=null;pipelineData.renderingMode=RenderingMode.ForwardPlus;GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";}
  void F(string name,float value){if(material.HasProperty(name))material.SetFloat(name,value);}
  Material Reset(string family){
   var shader=Shader.Find(ShaderName(family));Need(shader&&shader.isSupported,"shader available "+family);material=Own(new Material(shader));renderer.sharedMaterial=material;
   foreach(string flag in new[]{"_UseEnvironmentLighting","_UseSpecular","_UseEmission"})if(material.HasProperty(flag)&&!(flag=="_UseEmission"&&family!="Environment")){
    int p=shader.FindPropertyIndex(flag);Need(shader.GetPropertyDefaultFloatValue(p)==1,"new switch defaults1 "+family+flag);
   }
   foreach(string name in new[]{"_UseShadow","_UseRamp","_UseFaceSdf","_UseEmission","_UseEnvironmentLighting","_UseSpecular","_UseRim","_UseBacklight","_EnableRim","_EnableRimShade","_OutlineEnabled","_RealtimeAOStrength","_OcclusionStrength","_AOStrength","_HoTesionEnabled","_SpecularHighlights"})F(name,0);
   F("_ShadowMode",0);F("_SurfaceMode",0);F("_MainLightStrength",1);F("_IndirectStrength",1);F("_Smoothness",.45f);F("_AdditionalLightIntensity",0);
   material.SetColor("_BaseColor",new Color(.5f,.6f,.7f,1));Probe(new Color(.2f,.4f,.6f));key.enabled=true;Sync(family);return material;
  }
  void Probe(Color value){var sh=new SphericalHarmonicsL2();sh.AddAmbientLight(value);var block=new MaterialPropertyBlock();block.CopySHCoefficientArraysFrom(new[]{sh});renderer.lightProbeUsage=LightProbeUsage.CustomProvided;renderer.SetPropertyBlock(block);}
  void Sync(string family){
   string name=family=="Cloth"?"HoShader.ClothURP.Editor.ClothMaterialUtility":family=="Commercial"?"HoShader.SkinURP.Editor.SkinMaterialUtility":family=="Environment"?"HoShader.EnvironmentURP.Editor.EnvironmentMaterialUtility":family=="Eye"?"HoShader.SkinStylizedURP.Editor.EyeMaterialUtility":"HoShader.SkinStylizedURP.Editor.SkinMaterialUtility";
   var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType(name,false)).First(t=>t!=null);
   type.GetMethod(family=="Commercial"?"ValidateMaterial":"SyncMaterial",BindingFlags.Public|BindingFlags.Static).Invoke(null,new object[]{material});
  }
  Color Pixel(){var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP camera request");RenderPipeline.SubmitRenderRequest(camera,request);var old=RenderTexture.active;try{RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,Size,Size),0,0);readback.Apply(false);return readback.GetPixel(Size/2,Size/2);}finally{RenderTexture.active=old;}}
  void Compare(string name,string flag,Action zero,params string[] retained){
   var saved=retained.ToDictionary(p=>p,p=>material.GetFloat(p));var keywords=material.shaderKeywords.OrderBy(x=>x).ToArray();
   F(flag,0);_=Pixel();Color off=Pixel();F(flag,1);Color on=Pixel();
   foreach(var value in saved)Need(material.GetFloat(value.Key)==value.Value,name+" preserves authored "+value.Key);
   Need(keywords.SequenceEqual(material.shaderKeywords.OrderBy(x=>x)),name+" uniform switch preserves keywords");
   F(flag,0);Need(Delta(Pixel(),off)<.006f,name+" runtime disable stable");F(flag,1);zero();Color reference=Pixel();
   float positive=Delta(on,off),error=Delta(off,reference);report.observations.Add(new Observation{name=name,positiveDelta=positive,zeroReferenceDelta=error});
   Need(positive>.02f,name+" nonempty ON contribution "+on+" vs "+off);Need(error<.008f,name+" OFF equals old zero path "+off+" vs "+reference);
  }
  public void EnvironmentSwitch(string family){
   Reset(family);key.enabled=false;F("_EnvironmentDiffuseStrength",.8f);F("_EnvironmentDiffuse",.8f);F("_EnvironmentReflectionStrength",.6f);F("_EnvironmentReflection",.6f);
   string diffuse=family=="Eye"?"_EnvironmentDiffuse":"_EnvironmentDiffuseStrength";string reflection=family=="Eye"?"_EnvironmentReflection":"_EnvironmentReflectionStrength";
   Compare(family+" environment","_UseEnvironmentLighting",()=>{F(diffuse,0);F(reflection,0);F("_IndirectStrength",0);},diffuse,reflection);
  }
  public void SpecularSwitch(string family){
   Reset(family);Probe(Color.black);material.SetColor("_BaseColor",Color.black);F("_SpecularStrength",.8f);F("_DirectSpecularStrength",.65f);F("_OilWeight",.4f);
   string strength=family=="Skin"?"_DirectSpecularStrength":"_SpecularStrength";
   Compare(family+" direct specular","_UseSpecular",()=>F(strength,0),strength);
   if(family=="Skin")Need(material.GetFloat("_SpecularStrength")==.8f,"Skin direct switch keeps dielectric F0 weight");
  }
  public void CustomEnvironment(string family){
   Reset(family);key.enabled=false;ReflectionProbe.UpdateCachedState();RenderSettings.reflectionIntensity=1;F("_UseEnvironmentLighting",1);F("_EnvironmentDiffuseStrength",0);F("_EnvironmentDiffuse",0);
   F("_EnvironmentReflectionStrength",1);F("_EnvironmentReflection",1);F("_EnvironmentReflections",1);F("_ProbeReflections",1);
   F("_EnvironmentCubeMode",0);_=Pixel();Color scene=Pixel();
   var cube=Own(new Cubemap(16,TextureFormat.RGBAHalf,true));
   var pixels=Enumerable.Repeat(new Color(1,.1f,.03f,1),16*16).ToArray();
   foreach(CubemapFace face in new[]{CubemapFace.PositiveX,CubemapFace.NegativeX,CubemapFace.PositiveY,CubemapFace.NegativeY,CubemapFace.PositiveZ,CubemapFace.NegativeZ})cube.SetPixels(pixels,face);
   cube.Apply(true);material.SetTexture("_EnvironmentCube",cube);material.SetColor("_EnvironmentCubeColor",Color.white);Sync(family);
   Need(material.GetFloat("_HasEnvironmentCube")==1,family+" cubemap assignment synchronized");
   F("_EnvironmentCubeMode",2);Color custom=Pixel();Need(Delta(custom,scene)>.01f,family+" custom override supplies reflection "+custom+" vs "+scene);
   F("_EnvironmentCubeMode",1);Color fallback=Pixel();Need(Delta(fallback,custom)<.02f,family+" no local probes leaves custom fallback unattenuated "+fallback+" vs "+custom);
   var black=Own(new Cubemap(16,TextureFormat.RGBAHalf,true));
   foreach(CubemapFace face in new[]{CubemapFace.PositiveX,CubemapFace.NegativeX,CubemapFace.PositiveY,CubemapFace.NegativeY,CubemapFace.PositiveZ,CubemapFace.NegativeZ})black.SetPixels(new Color[16*16],face);
   black.Apply(true);
   var probeObject=Own(new GameObject("Black local reflection positive control"));var probe=probeObject.AddComponent<ReflectionProbe>();
   probe.mode=ReflectionProbeMode.Custom;probe.customBakedTexture=black;probe.size=Vector3.one*10;probe.blendDistance=1;probe.importance=10;
   var previousProbeUsage=renderer.reflectionProbeUsage;
   try {
    renderer.reflectionProbeUsage=ReflectionProbeUsage.BlendProbesAndSkybox;
    ReflectionProbe.UpdateCachedState();
    var closest=new List<ReflectionProbeBlendInfo>();renderer.GetClosestReflectionProbes(closest);
    Need(closest.Any(p=>p.probe==probe&&p.weight>.9f),family+" native culling registered the local probe positive control");
    _=Pixel();Color blackProbe=Pixel();Need(blackProbe.maxColorComponent<.005f,family+" a valid black local probe is not replaced by a bright fallback "+blackProbe);
    F("_EnvironmentCubeMode",2);Need(Delta(Pixel(),custom)<.01f,family+" override replaces even a valid black local probe");
   } finally {
    probe.enabled=false;Object.DestroyImmediate(probeObject);renderer.reflectionProbeUsage=previousProbeUsage;ReflectionProbe.UpdateCachedState();
   }
   F("_EnvironmentCubeMode",1);
   F("_UseEnvironmentLighting",0);Color disabled=Pixel();Need(disabled.maxColorComponent<.003f,family+" environment master disables custom fallback");
   F("_UseEnvironmentLighting",1);material.SetTexture("_EnvironmentCube",null);Sync(family);Need(material.GetFloat("_HasEnvironmentCube")==0,family+" missing cubemap flag cleared");
   Need(Delta(Pixel(),scene)<.005f,family+" missing custom cubemap returns to scene without black override");
  }
  public void EmissionSwitch(){
   Reset("Environment");key.enabled=false;material.SetColor("_EmissionColor",new Color(1,.4f,.2f,1));material.SetTexture("_EmissionMap",Texture2D.whiteTexture);Sync("Environment");
   Need(material.IsKeywordEnabled("_EMISSION"),"authored HDR color selects emission variant before uniform switch");
   Compare("Environment emission","_UseEmission",()=>material.SetColor("_EmissionColor",Color.black));
   Need(material.IsKeywordEnabled("_EMISSION"),"emission switch does not bake keyword state");
   foreach(string name in new[]{"Meta","HoGeometrySurfaceUnified"}){int pass=material.FindPass(name);Need(pass>=0,"emission consumer exists "+name);ShaderUtil.CompilePass(material,pass,true);}
   Need(!ShaderUtil.ShaderHasError(material.shader),"emission Forward/Meta/HoSurface compile");
  }
  public void EmissionAdapter(){
   var source=Reset("Environment");source.SetColor("_EmissionColor",Color.white);Sync("Environment");
   var shader=Shader.Find("Hidden/HoUrpExtension/RTGI/SecondaryMaterial");Need(shader,"secondary adapter shader installed");
   var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("HoUrpExtension.RTGI.HoRTGISecondaryMaterials",false)).First(t=>t!=null);
   var adapter=Activator.CreateInstance(type,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance,null,new object[]{shader},null);
   var begin=type.GetMethod("BeginFrame",BindingFlags.Instance|BindingFlags.NonPublic);var resolve=type.GetMethod("Resolve",BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(Material)},null);
   try{
    foreach(float enabled in new[]{1f,0f,1f}){source.SetFloat("_UseEmission",enabled);begin.Invoke(adapter,null);var mapped=(Material)resolve.Invoke(adapter,new object[]{source});Need(mapped.GetFloat("_HoRTEmissionMode")==enabled,"Environment secondary emission follows material flag "+enabled);Need(source.IsKeywordEnabled("_EMISSION"),"secondary mapping leaves source keyword unchanged");}
    var oldShader=Shader.Find("Hidden/HoShader/Tests/LegacyEmissionNoFlag");Need(oldShader,"legacy no-flag fixture installed");var old=Own(new Material(oldShader));old.EnableKeyword("_EMISSION");Need(!old.HasProperty("_UseEmission"),"legacy source has no component flag");
    var mappedOld=Own(new Material(shader));var configure=type.GetMethod("ConfigureSurface",BindingFlags.Static|BindingFlags.NonPublic);var family=Enum.ToObject(configure.GetParameters()[2].ParameterType,2);configure.Invoke(null,new object[]{old,mappedOld,family});Need(mappedOld.GetFloat("_HoRTEmissionMode")==1,"legacy no-flag Environment remains emissive");
   }finally{((IDisposable)adapter).Dispose();}
  }
  public void Dispose(){GraphicsSettings.defaultRenderPipeline=oldDefault;QualitySettings.renderPipeline=oldQuality;Shader.globalRenderPipeline=oldTag;RenderSettings.ambientMode=oldAmbientMode;RenderSettings.ambientLight=oldAmbient;RenderSettings.ambientProbe=oldProbe;RenderSettings.ambientIntensity=oldAmbientIntensity;RenderSettings.reflectionIntensity=oldReflection;RenderSettings.skybox=oldSky;RenderSettings.sun=oldSun;RenderSettings.fog=oldFog;for(int i=objects.Count-1;i>=0;i--)if(objects[i])Object.DestroyImmediate(objects[i]);}
 }
}

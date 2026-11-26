using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using LWGUI;
using LWGUI.Runtime.LwguiGradient;
public static class ShadowRampPersistSetup
{
 public static void Run()
 {
  string folder="Assets/__ShadowRampPersistent_"+DateTime.UtcNow.Ticks;AssetDatabase.CreateFolder("Assets",Path.GetFileName(folder));var gradient=new LwguiGradient();for(int c=0;c<4;c++)gradient.rawCurves[c]=AnimationCurve.Linear(0,0,1,0);var owner=ShadowRampStorage.CreateWeighted(folder+"/Weights.asset",gradient,64);
  var rows=new System.Collections.Generic.List<ShadowRampPersistenceChecks.Row>();
  foreach(string family in new[]{"Hair","Skin","Eye"})
  {
   string package=family=="Hair"?"com.hoshader.hair-urp":"com.hoshader.skin-urp-stylized";var shader=AssetDatabase.LoadAssetAtPath<Shader>("Packages/"+package+"/Runtime/Shaders/"+family+".shader");var material=new Material(shader);
   void Set(string p,float v){if(material.HasProperty(p))material.SetFloat(p,v);}
   material.SetColor("_BaseColor",new Color(.8f,.6f,.4f,1));foreach(string p in new[]{"_AdditionalLightStrength","_EnvironmentStrength","_EnvironmentDiffuseStrength","_EnvironmentReflectionStrength","_EnvironmentDiffuse","_EnvironmentReflection","_PrimaryHighlightStrength","_SecondaryHighlightStrength","_SpecularStrength","_DirectSpecularStrength","_OutlineEnabled","_OutlineWidth","_AODarkStrength","_Cull"})Set(p,0);Set("_MainLightStrength",1);Set("_ShadowResponseEnabled",1);material.SetVector("_ShadowResponseAOParams",new Vector4(0,1,0,1));material.SetColor("_ShadowResponseColor1",new Color(.2f,.4f,.6f,1));material.SetColor("_ShadowResponseColor2",new Color(1,1,1,0));material.SetTexture(family=="Skin"?"_RampMap":"_ShadowRamp",owner.LookupTexture);ShadowRampPersistenceChecks.Sync(material,family);string path=folder+"/"+family+".mat";AssetDatabase.CreateAsset(material,path);rows.Add(new ShadowRampPersistenceChecks.Row{family=family,path=path});
  }
  AssetDatabase.SaveAssets();ShadowRampPersistenceChecks.Prepare(new ShadowRampPersistenceChecks.Manifest{folder=folder,rows=rows.ToArray()});
 }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using LWGUI;
using Object=UnityEngine.Object;
public sealed class PackedVectorPackageChecks:EditorWindow
{
 MaterialEditor inspector;int paints;static int checks;
 static void Check(bool value,string message){++checks;if(!value)throw new InvalidOperationException("PACKED_PACKAGE "+message);}
 public static void Run()
 {
  Check(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"),"private host");var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(renderer);int packedCount=0;
  foreach(var package in new[]{"com.hoshader.cloth-urp/Runtime/Shaders/Cloth.shader","com.hoshader.skin-urp-stylized/Runtime/Shaders/Skin.shader","com.hoshader.effect-urp/Runtime/Shaders/EffectToon.shader","com.hoshader.effect-birp/Runtime/Shaders/EffectToon.shader"})
  {
   bool birp=package.Contains("effect-birp");GraphicsSettings.defaultRenderPipeline=birp?null:pipeline;QualitySettings.renderPipeline=birp?null:pipeline;Shader.globalRenderPipeline=birp?"":"UniversalPipeline";
   var shader=AssetDatabase.LoadAssetAtPath<Shader>("Packages/"+package);Check(shader&&!ShaderUtil.ShaderHasError(shader),package+" imports without parse errors");var a=new Material(shader);var b=new Material(shader);var window=CreateInstance<PackedVectorPackageChecks>();window.inspector=(MaterialEditor)Editor.CreateEditor(new Object[]{a,b});window.inspector.customShaderGUI.ValidateMaterial(a);window.inspector.customShaderGUI.ValidateMaterial(b);
   string[] names=Enumerable.Range(0,shader.GetPropertyCount()).Where(i=>shader.GetPropertyAttributes(i).Any(x=>x.StartsWith("PackedVector("))).Select(shader.GetPropertyName).ToArray();foreach(string name in names){a.SetVector(name,new Vector4(9,8,7,6));b.SetVector(name,new Vector4(-9,-8,-7,-6));}
   UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(a,true);UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(b,true);window.position=new Rect(0,0,780,900);window.ShowUtility();window.Paint();var gui=window.inspector.customShaderGUI as LWGUI.LWGUI;Check(gui?.metaDatas!=null,package+" real LWGUI adapter selected");foreach(var data in gui.metaDatas.perShaderData.propStaticDatas.Values)data.isExpanding=true;window.Paint();Check(window.paints>0,package+" mixed Inspector paints");
   foreach(string name in names)
   {
    var data=gui.metaDatas.perShaderData.propStaticDatas[name];var drawers=data.baseDrawers.OfType<PackedVectorDrawer>().ToArray();Check(drawers.Length==1,package+" actual constructor bound "+name);Check(data.parent!=null,package+" packed property belongs to a section "+name);var prop=MaterialEditor.GetMaterialProperties(window.inspector.targets).Single(p=>p.name==name);Check(drawers[0].GetPropertyHeight(prop,name,window.inspector)>=EditorGUIUtility.singleLineHeight,package+" packed property has usable row height "+name);
   }
   string beforeA=EditorJsonUtility.ToJson(a),beforeB=EditorJsonUtility.ToJson(b);int dirtyA=EditorUtility.GetDirtyCount(a),dirtyB=EditorUtility.GetDirtyCount(b);window.Paint();Check(EditorJsonUtility.ToJson(a)==beforeA&&EditorJsonUtility.ToJson(b)==beforeB,package+" passive mixed values retained");Check(EditorUtility.GetDirtyCount(a)==dirtyA&&EditorUtility.GetDirtyCount(b)==dirtyB,package+" passive dirty counts retained");Check(!ShaderUtil.ShaderHasError(shader),package+" final shader diagnostics clear");packedCount+=names.Length;Debug.Log("PACKED_PACKAGE_CASE "+shader.name+" packed="+names.Length);window.Close();DestroyImmediate(window.inspector);DestroyImmediate(a);DestroyImmediate(b);
  }
  Check(packedCount==47,"all 47 production packed annotations checked");File.WriteAllText("D:/Temp/ho-packed-package-checks-20261126.json","{\"assertions\":"+checks+",\"packedProperties\":"+packedCount+",\"passed\":true}");Debug.Log("PACKED_PACKAGE_OK packed="+packedCount+" assertions="+checks);
 }
 void Paint(){for(int i=0;i<3;i++){SendEvent(new Event{type=EventType.Layout});SendEvent(new Event{type=EventType.Repaint});}}
 void OnGUI(){if(inspector)inspector.OnInspectorGUI();if(Event.current.type==EventType.Repaint)paints++;}
}

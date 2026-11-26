using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using LWGUI;
using Object=UnityEngine.Object;
public sealed class PackedVectorChecks:EditorWindow
{
 static int checks;MaterialEditor inspector;PackedVectorDrawer direct;MaterialProperty property;bool focus;int paints;
 static MethodInfo Read=>typeof(PackedVectorDrawer).GetMethod("ReadChannel",BindingFlags.Static|BindingFlags.NonPublic);
 static MethodInfo Write=>typeof(PackedVectorDrawer).GetMethod("WriteChannel",BindingFlags.Static|BindingFlags.NonPublic);
 static void Check(bool value,string message){++checks;if(!value)throw new InvalidOperationException("PACKED_VECTOR "+message);}
 static bool Set(MaterialProperty property,int component,float value,MaterialEditor editor=null)=>(bool)Write.Invoke(null,new object[]{property,component,value,editor});
 static bool Mixed(MaterialProperty property,int component){var args=new object[]{property,component,false};Read.Invoke(null,args);return(bool)args[2];}
 public static void Run()
 {
  Check(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"),"private host");var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/PackedVectorFixture.shader");Check(shader&&!ShaderUtil.ShaderHasError(shader),"fixture shader imports");
  var a=new Material(shader);var b=new Material(shader);var av=new Vector4(3,-2,8,100);var bv=new Vector4(12,9,-4,23);a.SetVector("_Four",av);b.SetVector("_Four",bv);var properties=MaterialEditor.GetMaterialProperties(new Object[]{a,b});var p=properties.Single(x=>x.name=="_Four");var two=properties.Single(x=>x.name=="_Two");
  var window=CreateInstance<PackedVectorChecks>();window.inspector=(MaterialEditor)Editor.CreateEditor(new Object[]{a,b});window.position=new Rect(0,0,760,700);UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(a,true);UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(b,true);window.ShowUtility();window.Paint();Check(window.paints>0,"actual mixed Inspector paints");var gui=window.inspector.customShaderGUI as LWGUI.LWGUI;Check(gui?.metaDatas!=null,"real LWGUI metadata");EditorUtility.ClearDirty(a);EditorUtility.ClearDirty(b);window.Paint();Check(a.GetVector("_Four")==av&&b.GetVector("_Four")==bv,"passive out-of-range values preserved");Check(!EditorUtility.IsDirty(a)&&!EditorUtility.IsDirty(b),"passive drawing clean");Check(Enumerable.Range(0,4).All(c=>Mixed(p,c)),"all differing channels mixed");
  Undo.IncrementCurrentGroup();Check(Set(p,0,-.75f),"single channel edit");Undo.FlushUndoRecordObjects();Check(a.GetVector("_Four")==new Vector4(-.75f,av.y,av.z,av.w)&&b.GetVector("_Four")==new Vector4(-.75f,bv.y,bv.z,bv.w),"multi edit preserves each material sibling components");Check(!Mixed(p,0)&&Mixed(p,1),"mixed state evaluated per channel");Undo.PerformUndo();Check(a.GetVector("_Four")==av&&b.GetVector("_Four")==bv,"Undo restores all targets");
  Undo.IncrementCurrentGroup();Check(Set(two,1,4.5f),"numeric entry beyond recommended range");Check(a.GetVector("_Two")==new Vector4(.02f,4.5f,123,456)&&b.GetVector("_Two")==new Vector4(.02f,4.5f,123,456),"two visible channels retain unused zw");Undo.FlushUndoRecordObjects();Undo.PerformUndo();Check(a.GetVector("_Two")==new Vector4(.02f,.2f,123,456),"two channel Undo");
  EditorUtility.ClearDirty(a);EditorUtility.ClearDirty(b);Check(!Set(p,0,float.NaN)&&!Set(p,0,float.PositiveInfinity),"nonfinite input rejected");Check(!EditorUtility.IsDirty(a)&&!EditorUtility.IsDirty(b)&&a.GetVector("_Four")==av,"invalid input has no write");
  window.direct=new PackedVectorDrawer("GPacked","Hue",-1,1,"Saturation",0,2,"Value",0,2,"Gamma",.01f,3){metaDatas=gui.metaDatas};window.property=p;window.focus=true;window.Focus();window.Paint();window.SendEvent(Event.KeyboardEvent("^a"));foreach(char c in "6.5")window.SendEvent(new Event{type=EventType.KeyDown,character=c});window.SendEvent(Event.KeyboardEvent("return"));window.Paint();Check(Mathf.Abs(a.GetVector("_Four").y-6.5f)<.0001f&&Mathf.Abs(b.GetVector("_Four").y-6.5f)<.0001f,"actual numeric control edits requested channel");Check(a.GetVector("_Four").x==av.x&&a.GetVector("_Four").z==av.z&&b.GetVector("_Four").x==bv.x&&b.GetVector("_Four").w==bv.w,"actual UI edit preserves other channels");
  Check(!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"),"no shader errors");window.Close();DestroyImmediate(window.inspector);DestroyImmediate(a);DestroyImmediate(b);File.WriteAllText("D:/Temp/ho-packed-vector-checks-20261126.json","{\"assertions\":"+checks+",\"passed\":true}");Debug.Log("PACKED_VECTOR_OK assertions="+checks);
 }
 void Paint(){for(int i=0;i<3;i++){SendEvent(new Event{type=EventType.Layout});SendEvent(new Event{type=EventType.Repaint});}}
 void OnGUI(){if(direct!=null){direct.DrawProp(new Rect(10,10,650,100),property,new GUIContent("HSVG"),inspector);if(focus){EditorGUI.FocusTextInControl("PackedVector/_Four/1");focus=false;}}else if(inspector)inspector.OnInspectorGUI();if(Event.current.type==EventType.Repaint)paints++;}
}

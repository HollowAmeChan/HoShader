using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public sealed class ShadowRampPersistenceChecks:EditorWindow
{
 const string ManifestPath="D:/Temp/ho-shadow-persisted-manifest-20261126.json";
 [Serializable]public sealed class Row{public string family,path,textureGuid;public long textureLocalId;public Color expected;}
 [Serializable]public sealed class Manifest{public string folder;public Row[] rows;}
 MaterialEditor inspector;int paints;static int checks;
 static void Check(bool value,string message){++checks;if(!value)throw new InvalidOperationException("SHADOW_RAMP_PERSISTENCE "+message);}
 public static void Sync(Material material,string family){if(family=="Hair")HoShader.HairURP.Editor.HairMaterialUtility.SyncSurfaceMode(material);else if(family=="Skin")HoShader.SkinStylizedURP.Editor.SkinMaterialUtility.SyncMaterial(material);else HoShader.SkinStylizedURP.Editor.EyeMaterialUtility.SyncMaterial(material);}
 public static void Prepare(Manifest manifest){Check(!File.Exists(ManifestPath),"preserve earlier manifest");Run(manifest,false);File.WriteAllText(ManifestPath,JsonUtility.ToJson(manifest,true));}
 public static void RunFallback()=>Run(JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)),true);
 public static void RunRestored()=>Run(JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath)),false,true);
 static void Run(Manifest manifest,bool fallback,bool restored=false)
 {
  Check(Application.dataPath.Replace('\\','/').StartsWith("D:/Temp/"),"private fixture");EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();var pipeline=UniversalRenderPipelineAsset.Create(renderer);GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;Shader.globalRenderPipeline="UniversalPipeline";
  RenderSettings.fog=false;var camera=new GameObject("PersistCamera").AddComponent<Camera>();camera.transform.position=new Vector3(0,0,-4);camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.orthographic=true;camera.orthographicSize=1.25f;camera.allowHDR=true;var light=new GameObject("PersistKey").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1;light.transform.rotation=Quaternion.identity;RenderSettings.sun=light;
  var mesh=new Mesh();mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(-1,1,0),new Vector3(1,1,0),new Vector3(1,-1,0)};mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,-1),4).ToArray();mesh.uv=new[]{Vector2.zero,Vector2.up,Vector2.one,Vector2.right};mesh.triangles=new[]{0,1,2,0,2,3};var subject=new GameObject("PersistSubject");subject.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=subject.AddComponent<MeshRenderer>();var target=new RenderTexture(65,65,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);var capture=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);
  foreach(var row in manifest.rows)
  {
   var material=AssetDatabase.LoadAssetAtPath<Material>(row.path);Check(material!=null,row.family+" material");string ramp=row.family=="Skin"?"_RampMap":"_ShadowRamp";var texture=material.GetTexture(ramp) as Texture2D;Check(texture!=null&&texture.name=="HoShadowResponse.Weights",row.family+" texture remains loadable");AssetDatabase.TryGetGUIDAndLocalFileIdentifier(texture,out string guid,out long local);if(!fallback&&!restored){row.textureGuid=guid;row.textureLocalId=local;}else Check(guid==row.textureGuid&&local==row.textureLocalId,row.family+" GUID/localID preserved");Sync(material,row.family);Check(material.GetFloat("_ShadowResponseMode")==1,row.family+" marker sync independent of GUI");
   mr.sharedMaterial=material;var request=new UniversalRenderPipeline.SingleCameraRequest{destination=target};RenderPipeline.SubmitRenderRequest(camera,request);var previous=RenderTexture.active;RenderTexture.active=target;capture.ReadPixels(new Rect(32,32,1,1),0,0);capture.Apply();RenderTexture.active=previous;Color value=capture.GetPixel(0,0);if(!fallback&&!restored){row.expected=value;Check(value.r>.005f&&value.r<.1f&&value.b>value.r,row.family+" meaningful weight output");}else Check(Mathf.Max(Mathf.Abs(value.r-row.expected.r),Mathf.Abs(value.g-row.expected.g),Mathf.Abs(value.b-row.expected.b))<.002f,row.family+" rendering preserved "+value+" expected "+row.expected);
   var window=CreateInstance<ShadowRampPersistenceChecks>();UnityEditorInternal.InternalEditorUtility.SetIsInspectorExpanded(material,true);window.inspector=(MaterialEditor)Editor.CreateEditor(material);var gui=window.inspector.customShaderGUI;Check(gui!=null&&gui.GetType().Assembly.GetName().Name.EndsWith(fallback?".Fallback":".LWGUI"),row.family+" correct GUI assembly");window.position=new Rect(0,0,750,650);window.ShowUtility();window.SendEvent(new Event{type=EventType.Layout});window.SendEvent(new Event{type=EventType.Repaint});Check(window.paints>0,row.family+" real Inspector paints");window.Close();DestroyImmediate(window.inspector);Check(!ShaderUtil.ShaderHasError(material.shader),row.family+" shader compilation");
  }
  string mode=fallback?"fallback":restored?"restored":"installed";File.WriteAllText("D:/Temp/ho-shadow-persisted-"+mode+"-20261126.json","{\"assertions\":"+checks+",\"passed\":true}");Debug.Log("SHADOW_RAMP_PERSISTENCE_OK mode="+mode+" assertions="+checks);
 }
 void OnGUI(){if(inspector)inspector.OnInspectorGUI();if(Event.current.type==EventType.Repaint)paints++;}
}

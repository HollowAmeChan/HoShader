using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using HoShader.ZMD.Viewer.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // One original project, one scene load. This checks the deployed caller,
    // private-depth schedule and real raster contribution; not source pixels.
    public static class EndfieldAkekuriNativeOutlineChecks
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Output="TestResults/AkekuriFurNative/NativeOutline";
        const int W=960,H=720;
        [Serializable] sealed class Delta{public string name;public int pixels;public float maxRGB,maxAlpha;}
        [Serializable] sealed class Report
        {
            public string schema="endfield-akekuri-native-outline-scene-v1";
            public string scope="Actual sole saved Viewer D3D11 native523 Outline consumer and private-depth scheduling. Real scene contribution, restored HDR/alpha repeats and material-only source switches. Unity skinning/current-camera adapter, decoded source light-list adapter, captured no-volume fog. No source atlas texels, original animation/whole-PS execution, draw98/Floor101 or full-frame parity.";
            public string graphicsApi,error,inputStatus,sceneBefore,sceneAfter;
            public bool passed,saved,wholeSourceFrameMatched,loadedSavedNativeDeployment,migrationFaultsExecuted;
            public int renders,overlayDraws,preDepthDraws,irisDraws,hairDraws,depthBridges,roleCasters,spotCasters;
            public List<Delta> comparisons=new List<Delta>();
        }
        [Serializable] sealed class LoadedReport
        {
            public string schema="endfield-akekuri-outline-loaded-fog-regression-v1";
            public string scope="Two actual loaded-canonical-scene views of the saved native523 LateHair caller after shared fog transport changes. Eight renders: warm, beauty, actual OutlineStrength0, restored per view. Existing native deployment is mandatory; never Configure/OpenScene/Save/Exit. Source-order counters and bound native camera/Role/Spot/fog caller must remain active. Exact HDR/alpha restoration and a visible Outline contribution are required. This is transport/caller regression, not source fog framebuffer/atlas/animation parity or an independent fog-color oracle.";
            public string error,sceneBefore,sceneAfter,graphicsApi,inputStatus;
            public bool passed;public int renders,changedPixels,overlayDraws,preDepthDraws,irisDraws,hairDraws,depthBridges;
            public List<Delta> comparisons=new List<Delta>();
        }

        /// <summary>Saved deployment regression for an existing resident editor.
        /// The historical RunBatch installation/open/save path is unchanged.</summary>
        public static void RunLoadedValidation()
        {
            var report=new LoadedReport{graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            var capture=new Report();bool oldAsync=ShaderUtil.allowAsyncCompilation;
            LoadedViewerState previous=null;Material material=null;float strength=0;bool materialDirty=false;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the sole loaded Viewer on D3D11.");
                Directory.CreateDirectory(Output);report.sceneBefore=SHA(Scene);ShaderUtil.allowAsyncCompilation=false;
                var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Need(viewer!=null,"The canonical Viewer must already be loaded.");
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldAkekuriCapturedOutline.CharacterId);
                Need(index>=0&&viewer.characters[index].IsAvailable,"Saved Akekuri actor unavailable.");
                previous=new LoadedViewerState(viewer,index);
                if(viewer.selectedCharacter!=index)Need(viewer.SelectCharacter(index),"Cannot select saved Akekuri.");
                viewer.SetPaused(true);viewer.SetInterfaceVisible(false);if(viewer.document!=null)viewer.document.enabled=false;
                var actor=viewer.Character;actor.controls.showControls=false;
                var camera=actor.controls.previewCamera;
                var hair=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_karin_hair_01_lod0");
                Need(hair.sharedMaterials.Length>1,"Saved HairT material slot missing.");material=hair.sharedMaterials[1];
                strength=material.GetFloat("_OutlineStrength");materialDirty=EditorUtility.IsDirty(material);
                var overlay=camera.GetComponent<EndfieldCharacterOverlay>();
                Need(overlay!=null&&!overlay.PublishEarlyPreDepth,"The saved LateHair schedule is required; no migration is performed.");
                int storedIndex=new SerializedObject(overlay).FindProperty("lateHairRendererIndex").intValue;
                var ordered=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(EndfieldAkekuriCapturedOutline.OrderedRendererPath);
                var pipeline=UniversalRenderPipeline.asset;
                Need(storedIndex>=0&&ordered!=null&&storedIndex<pipeline.rendererDataList.Length&&pipeline.rendererDataList[storedIndex]==ordered
                    &&ReferenceEquals(pipeline.GetRenderer(storedIndex),camera.GetUniversalAdditionalCameraData().scriptableRenderer),"The loaded camera does not use the saved ordered renderer; this entry never installs it.");
                Need(material.GetFloat("_OutlineNative")==1&&material.GetShaderPassEnabled("EndfieldLateHairOutline")
                    &&!material.GetShaderPassEnabled("CharacterOutline")&&!material.GetShaderPassEnabled("SRPDefaultUnlit")&&strength>0,"Saved native HairT pass routing/enable changed.");
                ShaderUtil.CompilePass(material,material.FindPass("EndfieldLateHairOutline"),true);CheckShader(material.shader);
                Vector3 originalPosition=camera.transform.position;Quaternion originalRotation=camera.transform.rotation;float originalFov=camera.fieldOfView;
                Vector3 front=Vector3.ProjectOnPlane(originalPosition-actor.root.transform.position,Vector3.up);
                Need(front.sqrMagnitude>1e-8f,"Saved camera cannot define a frontal HairT view.");front.Normalize();
                Vector3 side=Vector3.Cross(Vector3.up,front);
                camera.aspect=W/(float)H;
                for(int view=0;view<2;view++)
                {
                    if(view==0){camera.fieldOfView=originalFov;camera.transform.SetPositionAndRotation(originalPosition,originalRotation);}
                    else
                    {
                        var direction=(front+.5f*side+.08f*Vector3.up).normalized;var center=hair.bounds.center+Vector3.up*.08f;
                        camera.fieldOfView=30;camera.transform.SetPositionAndRotation(center+direction*1.3f,Quaternion.LookRotation(-direction,Vector3.up));
                    }
                    string prefix="shared-fog-loaded-view"+view;
                    Render(camera,null,capture);
                    var baseline=Render(camera,prefix+"-native.png",capture);
                    material.SetFloat("_OutlineStrength",0);
                    var absent=Render(camera,prefix+"-outline-off.png",capture);
                    material.SetFloat("_OutlineStrength",strength);
                    var delta=Compare(prefix+" native Outline contribution",baseline,absent,capture);report.changedPixels+=delta.pixels;
                    var repeat=Compare(prefix+" restored HDR and alpha",baseline,Render(camera,null,capture),capture);
                    Need(repeat.maxRGB==0&&repeat.maxAlpha==0,"The shared-fog loaded caller failed an exact HDR/alpha repeat.");
                    report.overlayDraws=overlay.LastExecutedDrawCount;report.preDepthDraws=overlay.LastPreDepthDrawCount;
                    report.irisDraws=overlay.LastIrisStencilDrawCount;report.hairDraws=overlay.LastLateHairDrawCount;report.depthBridges=overlay.LastDepthBridgeDrawCount;
                    Need(report.overlayDraws==3&&report.preDepthDraws==1&&report.irisDraws==1&&report.hairDraws==2&&report.depthBridges==2,"Saved native LateHair/iris/bridge source-order counts changed.");
                    report.inputStatus=ordered.rendererFeatures.OfType<EndfieldCharacterOverlayRendererFeature>().Single().LastOutlineInputStatus;
                    Need(report.inputStatus.StartsWith("Bound current-camera native Outline",StringComparison.Ordinal),"Native camera/Role/Spot/fog transport did not bind: "+report.inputStatus);
                }
                Need(capture.renders==8&&report.changedPixels>0,"The eight-render caller regression had no visible native Outline contribution.");
                report.sceneAfter=SHA(Scene);Need(report.sceneAfter==report.sceneBefore,"Loaded validation changed the saved scene file.");
                report.passed=true;Debug.Log("ZMD_AKEKURI_OUTLINE_LOADED_FOG_PASS renders="+capture.renders+" changed="+report.changedPixels);
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                if(material!=null){material.SetFloat("_OutlineStrength",strength);if(materialDirty)EditorUtility.SetDirty(material);else EditorUtility.ClearDirty(material);}
                previous?.Restore();ShaderUtil.allowAsyncCompilation=oldAsync;
                report.renders=capture.renders;report.comparisons=capture.comparisons;
                if(File.Exists(Scene))report.sceneAfter=SHA(Scene);
                Directory.CreateDirectory(Output);File.WriteAllText(Output+"/scene-shared-fog-loaded-gpu.json",JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new LoadedFieldsOnly()}));
            }
        }

        sealed class LoadedFieldsOnly:DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type,MemberSerialization memberSerialization)
                =>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Select(field=>base.CreateProperty(field,MemberSerialization.Fields)).ToList();
        }
        sealed class LoadedViewerState
        {
            readonly EndfieldViewerController viewer;readonly int selection,motion;readonly float time;readonly bool paused,visible,document,loop;
            readonly LoadedActorState[] actors;
            internal LoadedViewerState(EndfieldViewerController value,int target)
            {
                viewer=value;selection=value.selectedCharacter;motion=value.SelectedMotion;time=value.NormalizedTime;paused=value.Controls!=null&&value.Controls.paused;
                visible=value.interfaceVisible;document=value.document!=null&&value.document.enabled;loop=value.loop;
                actors=value.characters.Select((actor,index)=>actor==null?null:new LoadedActorState(actor,index==target)).Where(x=>x!=null).ToArray();
            }
            internal void Restore()
            {
                if(viewer==null)return;
                if(selection>=0&&selection<viewer.characters.Length&&viewer.characters[selection]?.IsAvailable==true)
                {
                    if(viewer.selectedCharacter!=selection)viewer.SelectCharacter(selection);
                    if(motion>=0&&viewer.SelectedMotion!=motion)viewer.PlayMotion(motion);
                    viewer.Seek(time);viewer.SetPaused(paused);
                }
                viewer.selectedCharacter=selection;viewer.loop=loop;
                foreach(var actor in actors)actor.Restore();
                viewer.SetInterfaceVisible(visible);if(viewer.document!=null)viewer.document.enabled=document;
            }
        }
        sealed class LoadedActorState
        {
            readonly EndfieldViewerCharacter actor;readonly bool active,controlEnabled,show,external,paused,loop,animatorEnabled,restorePlayback;
            readonly int motion;readonly float time,speed;readonly Camera camera;readonly Vector3 position;readonly Quaternion rotation;
            readonly float fov,aspect;readonly RenderTexture target;readonly bool cameraEnabled;
            internal LoadedActorState(EndfieldViewerCharacter value,bool playback)
            {
                actor=value;restorePlayback=playback;active=value.root!=null&&value.root.activeSelf;var controls=value.controls;
                if(controls==null)return;
                controlEnabled=controls.enabled;show=controls.showControls;external=controls.externalInterface;paused=controls.paused;loop=controls.loop;motion=controls.selectedClip;speed=controls.playbackSpeed;
                animatorEnabled=controls.animator!=null&&controls.animator.enabled;
                time=controls.UsesDirectTransformPlayback?controls.DirectNormalizedTime:controls.animator!=null?controls.animator.GetCurrentAnimatorStateInfo(0).normalizedTime:0;
                camera=controls.previewCamera;
                if(camera!=null){position=camera.transform.position;rotation=camera.transform.rotation;fov=camera.fieldOfView;aspect=camera.aspect;target=camera.targetTexture;cameraEnabled=camera.enabled;}
            }
            internal void Restore()
            {
                var controls=actor.controls;
                if(controls!=null)
                {
                    if(restorePlayback){if(controls.selectedClip!=motion)controls.PlayClip(motion);controls.Scrub(time);}
                    controls.enabled=controlEnabled;controls.showControls=show;controls.externalInterface=external;controls.paused=paused;controls.loop=loop;controls.playbackSpeed=speed;
                    if(controls.animator!=null)controls.animator.enabled=animatorEnabled;
                }
                if(actor.root!=null)actor.root.SetActive(active);
                if(camera!=null){camera.targetTexture=target;camera.fieldOfView=fov;camera.aspect=aspect;camera.enabled=cameraEnabled;camera.transform.SetPositionAndRotation(position,rotation);}
            }
        }
        public static void RunBatch()
        {
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            bool oldAsync=ShaderUtil.allowAsyncCompilation;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the sole original project on D3D11.");
                Directory.CreateDirectory(Output);report.sceneBefore=SHA(Scene);
                ShaderUtil.allowAsyncCompilation=false;
                EditorSceneManager.OpenScene(Scene,OpenSceneMode.Single);
                var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Need(viewer!=null,"Saved Viewer is missing.");
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldAkekuriCapturedOutline.CharacterId);
                Need(index>=0&&viewer.SelectCharacter(index),"Akekuri unavailable.");
                viewer.SetPaused(true);viewer.ResetCamera();
                var actor=viewer.Character;var camera=actor.controls.previewCamera;
                var hair=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_karin_hair_01_lod0");
                var material=hair.sharedMaterials[1];
                var originalPosition=camera.transform.position;var originalRotation=camera.transform.rotation;float originalFov=camera.fieldOfView;
                // The first render establishes URP before renderer reconfiguration.
                Render(camera,"loaded-scene-warmup.png",report);
                string capture=Environment.GetEnvironmentVariable("ENDFIELD_AKEKURI_CAPTURE");
                Need(!string.IsNullOrWhiteSpace(capture),"Set the frozen Akekuri capture2 directory.");
                var overlay=camera.GetComponent<EndfieldCharacterOverlay>();
                int storedIndex=overlay==null?-1:new SerializedObject(overlay).FindProperty("lateHairRendererIndex").intValue;
                report.loadedSavedNativeDeployment=storedIndex>=0&&material.GetFloat("_OutlineNative")==1;
                UniversalRendererData ordered;
                if(report.loadedSavedNativeDeployment)
                {
                    ordered=AssetDatabase.LoadAssetAtPath<UniversalRendererData>(EndfieldAkekuriCapturedOutline.OrderedRendererPath);
                    var pipeline=UniversalRenderPipeline.asset;
                    Need(ordered!=null&&storedIndex<pipeline.rendererDataList.Length&&pipeline.rendererDataList[storedIndex]==ordered
                        &&ReferenceEquals(pipeline.GetRenderer(storedIndex),camera.GetUniversalAdditionalCameraData().scriptableRenderer),
                        "Saved camera/ordered renderer registration did not survive reopening.");
                }
                else
                {
                    // Keep the loaded-scene checker independently compilable
                    // through Pipeline. Fresh installation still requires the
                    // actual staged rollback helper; never skip its checks.
                    var faults=AppDomain.CurrentDomain.GetAssemblies()
                        .Select(x=>x.GetType("HoShader.ZMD.Viewer.Tests.Editor.EndfieldAkekuriOutlineRollbackChecks"))
                        .FirstOrDefault(x=>x!=null);
                    Need(faults!=null,"Stage the original Akekuri rollback helper before a fresh installation.");
                    faults.GetMethod("RunCoreFaultsLoadedScene").Invoke(null,null);report.migrationFaultsExecuted=true;
                    var deployment=EndfieldAkekuriCapturedOutline.Configure(actor,capture);
                    Need(deployment.SourceOrderReady&&deployment.NativeOutlineConsumerReady,"Native deployment did not become ready.");
                    ordered=deployment.OrderedRenderer;
                }
                Need(material.GetFloat("_OutlineNative")==1&&material.GetShaderPassEnabled("EndfieldLateHairOutline")
                    &&!material.GetShaderPassEnabled("CharacterOutline")&&!material.GetShaderPassEnabled("SRPDefaultUnlit"),"Native pass routing mismatch.");
                ShaderUtil.CompilePass(material,material.FindPass("EndfieldLateHairOutline"),true);CheckShader(material.shader);
                Need(!overlay.PublishEarlyPreDepth&&new SerializedObject(overlay).FindProperty("lateHairRendererIndex").intValue>=0,"Early and late depth routes overlap.");
                Vector3 front=Vector3.ProjectOnPlane(originalPosition-actor.root.transform.position,Vector3.up).normalized;
                Vector3 side=Vector3.Cross(Vector3.up,front);
                int changed=0,maskChanged=0;
                for(int view=0;view<3;view++)
                {
                    if(view==0){camera.fieldOfView=originalFov;camera.transform.SetPositionAndRotation(originalPosition,originalRotation);}
                    else
                    {
                        Vector3 direction=(front+(view==1?.5f:-.5f)*side+.08f*Vector3.up).normalized;
                        Vector3 center=hair.bounds.center+Vector3.up*.08f;
                        camera.fieldOfView=30;
                        camera.transform.SetPositionAndRotation(center+direction*1.3f,Quaternion.LookRotation(-direction,Vector3.up));
                    }
                    string prefix="view"+view;
                    Render(camera,null,report); // settle per-view history without accepting this draw as a repeat
                    Color[] baseline=Render(camera,prefix+"-native.png",report);
                    // This pass is explicitly submitted by the feature. Use
                    // its actual author enable gate, not tag-selection state.
                    float outlineEnable=material.GetFloat("_OutlineStrength");
                    material.SetFloat("_OutlineStrength",0);
                    Color[] absent=Render(camera,prefix+"-outline-off.png",report);
                    material.SetFloat("_OutlineStrength",outlineEnable);
                    var contribution=Compare(prefix+" actual Outline contribution",baseline,absent,report);changed+=contribution.pixels;
                    var repeat=Compare(prefix+" restored HDR and alpha",baseline,Render(camera,null,report),report);
                    Need(repeat.maxRGB==0&&repeat.maxAlpha==0,"Native restored draw is not deterministic.");
                    float brightness=material.GetFloat("_OutlineColorBrightness"),maskEnable=material.GetFloat("_OutlineMaskEnable");
                    float tintEnable=material.GetFloat("_OutlineTintEnable");Vector4 tint=material.GetVector("_OutlineTintColor");
                    try
                    {
                        material.SetFloat("_OutlineColorBrightness",0);
                        Compare(prefix+" source brightness",baseline,Render(camera,null,report),report);
                        material.SetFloat("_OutlineColorBrightness",brightness);
                        material.SetFloat("_OutlineMaskEnable",0);
                        maskChanged+=Compare(prefix+" source shared-UV RG mask",baseline,Render(camera,prefix+"-mask-off.png",report),report).pixels;
                        material.SetFloat("_OutlineMaskEnable",maskEnable);
                        material.SetFloat("_OutlineTintEnable",1);material.SetVector("_OutlineTintColor",new Vector4(1,.015f,.005f,.1f));
                        var tintDelta=Compare(prefix+" source replacement tint",baseline,Render(camera,null,report),report);
                        Need(tintDelta.maxAlpha==0,"Native tint must not multiply final alpha.");
                    }
                    finally
                    {
                        material.SetFloat("_OutlineColorBrightness",brightness);material.SetFloat("_OutlineMaskEnable",maskEnable);
                        material.SetFloat("_OutlineTintEnable",tintEnable);material.SetVector("_OutlineTintColor",tint);
                    }
                    var restored=Compare(prefix+" controls restored",baseline,Render(camera,null,report),report);
                    Need(restored.maxRGB==0&&restored.maxAlpha==0,"A material control leaked into the saved configuration.");
                    report.overlayDraws=overlay.LastExecutedDrawCount;report.preDepthDraws=overlay.LastPreDepthDrawCount;
                    report.irisDraws=overlay.LastIrisStencilDrawCount;report.hairDraws=overlay.LastLateHairDrawCount;report.depthBridges=overlay.LastDepthBridgeDrawCount;
                    Need(report.overlayDraws==3&&report.preDepthDraws==1&&report.irisDraws==1&&report.hairDraws==2&&report.depthBridges==2,"Source-identified ordered draw/depth counters mismatch.");
                    var rendererData=ordered;
                    var feature=rendererData.rendererFeatures.OfType<EndfieldCharacterOverlayRendererFeature>().Single();
                    report.inputStatus=feature.LastOutlineInputStatus;
                    Need(report.inputStatus.StartsWith("Bound current-camera native Outline",StringComparison.Ordinal),"Native camera/Role/Spot inputs were not bound: "+report.inputStatus);
                    var shadow=camera.GetComponent<EndfieldCharacterShadow>();report.roleCasters=shadow.LastRoleCasterDrawCount;report.spotCasters=shadow.LastPunctualCasterDrawCount;
                }
                Need(changed>0,"The actual native Outline did not contribute any pixels.");
                Need(maskChanged>0,"The captured RG OutlineMask did not affect actual pixels.");
                camera.fieldOfView=originalFov;camera.transform.SetPositionAndRotation(originalPosition,originalRotation);
                // Restore the saved interactive UI after render-only inspection.
                if(viewer.document!=null)viewer.document.enabled=true;
                if(!report.loadedSavedNativeDeployment)
                {
                    EditorUtility.SetDirty(viewer);EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
                    Need(EditorSceneManager.SaveScene(camera.gameObject.scene),"Could not save the one original scene.");
                    AssetDatabase.SaveAssets();report.saved=true;
                }
                report.sceneAfter=SHA(Scene);
                Need(!report.loadedSavedNativeDeployment||report.sceneAfter==report.sceneBefore,"Reopen-only validation changed the saved scene.");
                report.passed=true;
                Debug.Log("ZMD_AKEKURI_NATIVE_OUTLINE_SCENE_PASS renders="+report.renders+" changed="+changed+" mask="+maskChanged);
            }
            catch(Exception error){report.error=error.ToString();Debug.LogException(error);throw;}
            finally{ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);File.WriteAllText(Output+(report.loadedSavedNativeDeployment?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonUtility.ToJson(report,true));}
        }
        static Color[] Render(Camera camera,string file,Report report)
        {
            var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
            var image=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);
            var oldTarget=camera.targetTexture;var oldActive=RenderTexture.active;
            try
            {
                Need(target.Create(),"Cannot allocate original Viewer render target.");camera.targetTexture=target;camera.Render();report.renders++;
                CheckShader(Shader.Find("HoShader/Endfield/URP/Character"));RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,W,H),0,0);image.Apply();var colors=image.GetPixels();
                Need(colors.All(c=>float.IsFinite(c.r)&&float.IsFinite(c.g)&&float.IsFinite(c.b)&&float.IsFinite(c.a)),"Nonfinite native scene output.");
                if(file!=null)
                {
                    var png=new Texture2D(W,H,TextureFormat.RGB24,false,false);
                    png.SetPixels(colors.Select(c=>new Color(Mathf.LinearToGammaSpace(c.r),Mathf.LinearToGammaSpace(c.g),Mathf.LinearToGammaSpace(c.b),1)).ToArray());png.Apply();
                    File.WriteAllBytes(Output+"/"+file,png.EncodeToPNG());Object.DestroyImmediate(png);
                }
                return colors;
            }
            finally{camera.targetTexture=oldTarget;RenderTexture.active=oldActive;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        static Delta Compare(string name,Color[] a,Color[] b,Report report)
        {
            var row=new Delta{name=name};for(int i=0;i<a.Length;i++)
            {
                float d=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));
                row.maxRGB=Mathf.Max(row.maxRGB,d);row.maxAlpha=Mathf.Max(row.maxAlpha,Mathf.Abs(a[i].a-b[i].a));
                if(d>1e-4f)row.pixels++;
            }
            report.comparisons.Add(row);Debug.Log("ZMD_NATIVE_OUTLINE_DELTA "+name+" pixels="+row.pixels+" rgb="+row.maxRGB.ToString("R")+" alpha="+row.maxAlpha.ToString("R"));return row;
        }
        static void CheckShader(Shader shader)
        {Need(shader!=null,"Character shader unavailable.");var errors=ShaderUtil.GetShaderMessages(shader).Where(e=>e.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(e=>e.message)));}
        static string SHA(string path){using var hash=System.Security.Cryptography.SHA256.Create();return BitConverter.ToString(hash.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new Exception(message);}
    }
}

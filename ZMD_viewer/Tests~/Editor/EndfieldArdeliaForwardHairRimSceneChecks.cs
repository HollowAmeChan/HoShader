using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // Sole warm Editor, transient state only. Native Outline stays OFF, so it
    // cannot account for Forward depth/radial deltas. No Configure or save.
    public static class EndfieldArdeliaForwardHairRimSceneChecks
    {
        const int W=768,H=768;
        const string Output="TestResults/ArdeliaFurSource/ForwardHairRim";
        sealed class Delta {public string name;public int pixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-ardelia-forward-hair-rim-scene-v1",error,status;
            public string scope="Actual Character Forward, canonical original Viewer D3D11. Native Outline disabled throughout. Source58/URP depth and negative-shadow-index radial controls; no-Rim and material-opt-out negative controls. Current Unity skinning/noTAA/view adapters, not original frame parity. No asset or scene save.";
            public bool passed,savedMaterial,sourceBuffersUnchanged;public int renders;
            public List<Delta> comparisons=new List<Delta>();
        }
        sealed class Capture {internal Color[] hdr;internal Dictionary<string,byte[]> buffers=new Dictionary<string,byte[]>();}
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedMaterial=saved};bool oldAsync=ShaderUtil.allowAsyncCompilation;
            EndfieldViewerController viewer=null;Camera camera=null;EndfieldNativeRimDepth rim=null;EndfieldNativeOpaqueOutline outline=null;
            EndfieldNativePreGB normal=null;EndfieldPunctualPublisher publisher=null;Material material=null;
            int oldIndex=-1,oldDiagnostic=0;bool oldUI=false,oldOutline=true,oldRim=true,oldPause=true;
            float oldFlag=0,oldTime=0,oldSpeed=1,oldFov=0,oldAspect=0;Vector3 oldPos=default;Quaternion oldRot=default;
            Matrix4x4 oldMap=default;bool[] oldLightStates=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require original D3D11 project.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
                oldIndex=viewer.selectedCharacter;oldUI=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){oldPause=viewer.Controls.paused;oldTime=viewer.NormalizedTime;oldSpeed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
                Need(index>=0&&viewer.SelectCharacter(index),"Ardelia missing.");viewer.SetPaused(true);viewer.ResetCamera();
                var entry=viewer.Character;camera=entry.controls.previewCamera;
                oldPos=camera.transform.position;oldRot=camera.transform.rotation;oldFov=camera.fieldOfView;oldAspect=camera.aspect;
                var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
                material=hair.sharedMaterials.Single(x=>x!=null&&x.name=="M_actor_ardelia_hair_01");oldFlag=material.GetFloat("_NativeHairRimSource");
                if(saved)Need(oldFlag==1,"Saved Hair01 source consumer flag missing.");
                else material.SetFloat("_NativeHairRimSource",1);
                normal=camera.GetComponent<EndfieldNativePreGB>();rim=camera.GetComponent<EndfieldNativeRimDepth>();outline=camera.GetComponent<EndfieldNativeOpaqueOutline>();
                Need(normal!=null&&normal.enabled&&rim!=null&&rim.enabled&&outline!=null,"Saved source producers missing.");
                oldOutline=outline.enabled;oldRim=rim.enabled;oldMap=rim.sourceToWorld;oldDiagnostic=rim.forwardHairRimForDiagnostics;
                outline.enabled=false;publisher=rim.sourceFrame;Need(publisher!=null,"Punctual frame missing.");
                oldLightStates=publisher.lights.Select(x=>x.enabled).ToArray();
                Need(publisher.lights.Any(x=>x.enabled&&x.nprKind==EndfieldPunctualPublisher.NprKind.Rim&&!x.requiresShadow),"No original unshadowed Rim light.");
                Vector3 front=Vector3.ProjectOnPlane(oldPos-entry.root.transform.position,Vector3.up).normalized;
                camera.fieldOfView=30;camera.transform.SetPositionAndRotation(hair.bounds.center+front*1.2f,Quaternion.LookRotation(-front,Vector3.up));
                Render(0,false,null);
                var source=Render(0,true,"forward-source.png");
                Need(rim.LastForwardHairRimStatus.StartsWith("Same-graph"),"Source Forward inputs rejected: "+rim.LastForwardHairRimStatus);
                report.status=rim.LastForwardHairRimStatus;
                var preview=Render(1,true,"forward-preview-depth.png");SameBuffers(source,preview);
                var depthDelta=Compare("Forward source58 versus URP depth; native Outline off",source,preview);
                var noRadial=Render(3,true,null);SameBuffers(source,noRadial);
                var radialDelta=Compare("negative-shadow-index radial eligibility",source,noRadial);
                var repeat=Render(0,true,null);SameBuffers(source,repeat);Zero("source HDR repeat",source,repeat);
                var off=Render(2,false,null);
                Need(Compare("actual Forward source Rim contribution",off,source).pixels>0,"Actual source Forward has no Rim contribution.");
                rim.enabled=false;var missing=Render(0,false,null);Zero("missing source producer rejects without URP fallback",off,missing);
                rim.enabled=true;rim.sourceToWorld=Matrix4x4.Translate(new Vector3(.25f,0,0))*oldMap;
                var wrong=Render(0,false,null);Zero("wrong source map rejects without fallback",off,wrong);rim.sourceToWorld=oldMap;
                var restored=Render(0,true,null);SameBuffers(source,restored);Zero("all source inputs restored",source,restored);
                for(int i=0;i<publisher.lights.Length;i++)if(publisher.lights[i].nprKind==EndfieldPunctualPublisher.NprKind.Rim)publisher.lights[i].enabled=false;
                var noRimSource=Render(0,true,null);var noRimPreview=Render(1,true,null);SameBuffers(noRimSource,noRimPreview);
                Zero("no NPR3 lights: source-versus-URP depth difference vanishes",noRimSource,noRimPreview);
                RestoreLights();material.SetFloat("_NativeHairRimSource",0);
                var legacySource=Render(0,true,null);var legacyPreview=Render(1,true,null);SameBuffers(legacySource,legacyPreview);
                Zero("material opt-out does not consume source Forward inputs",legacySource,legacyPreview);
                // The captured view can make a particular control dormant. Record
                // its actual delta rather than forcing a synthetic visual win.
                report.sourceBuffersUnchanged=true;report.passed=true;
                Debug.Log("ZMD_ARDELIA_FORWARD_HAIR_RIM_SCENE_PASS renders="+report.renders+" depth="+depthDelta.pixels+" radial="+radialDelta.pixels);

                Capture Render(int diagnostic,bool buffers,string png)
                {
                    rim.forwardHairRimForDiagnostics=diagnostic;
                    var capture=new Capture();var errors=new List<string>();int frame=Time.frameCount;
                    if(buffers)
                    {
                        normal.RequestReadback(value=>{if(!string.IsNullOrEmpty(value.error)||value.camera!=camera.GetInstanceID()||value.frame!=frame||value.width!=W||value.height!=H)errors.Add("Normal: "+value.error);else capture.buffers.Add(value.label,value.data);});
                        rim.RequestReadback(value=>{if(!string.IsNullOrEmpty(value.error)||value.camera!=camera.GetInstanceID()||value.frame!=frame||value.width!=W||value.height!=H)errors.Add("Depth: "+value.error);else capture.buffers.Add(value.label,value.bytes);});
                    }
                    var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                    var image=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);var previousTarget=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        Need(!outline.enabled,"Native Outline contaminated Forward control.");
                        var shaderErrors=ShaderUtil.GetShaderMessages(material.shader).Where(x=>x.severity.ToString()=="Error").ToArray();
                        Need(shaderErrors.Length==0,string.Join("\n",shaderErrors.Select(x=>x.message)));AsyncGPUReadback.WaitAllRequests();
                        Need(errors.Count==0,string.Join("\n",errors));Need(capture.buffers.Count==(buffers?8:0),"Incomplete source buffer controls.");
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,W,H),0,0);image.Apply();capture.hdr=image.GetPixels();
                        Need(capture.hdr.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite HDR.");
                        if(png!=null)
                        {
                            var picture=new Texture2D(W,H,TextureFormat.RGB24,false,false);
                            try{picture.SetPixels(capture.hdr.Select(x=>new Color(Mathf.LinearToGammaSpace(x.r),Mathf.LinearToGammaSpace(x.g),Mathf.LinearToGammaSpace(x.b),1)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+png,picture.EncodeToPNG());}
                            finally{Object.DestroyImmediate(picture);}
                        }
                        return capture;
                    }
                    finally{camera.targetTexture=previousTarget;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
                Delta Compare(string name,Capture a,Capture b)
                {
                    var result=new Delta{name=name};
                    for(int i=0;i<a.hdr.Length;i++)
                    {
                        float d=Mathf.Max(Mathf.Abs(a.hdr[i].r-b.hdr[i].r),Mathf.Abs(a.hdr[i].g-b.hdr[i].g),Mathf.Abs(a.hdr[i].b-b.hdr[i].b));
                        if(d>1e-5f)result.pixels++;result.maxRGB=Mathf.Max(result.maxRGB,d);result.maxAlpha=Mathf.Max(result.maxAlpha,Mathf.Abs(a.hdr[i].a-b.hdr[i].a));
                    }
                    report.comparisons.Add(result);return result;
                }
                void Zero(string name,Capture a,Capture b){var d=Compare(name,a,b);Need(d.maxRGB==0&&d.maxAlpha==0,"Nonzero negative/repeat control: "+name);}
            }
            catch(Exception error){report.error=error.ToString();Debug.LogException(error);throw;}
            finally
            {
                RestoreLights();if(material!=null)material.SetFloat("_NativeHairRimSource",oldFlag);
                if(rim!=null){rim.enabled=oldRim;rim.sourceToWorld=oldMap;rim.forwardHairRimForDiagnostics=oldDiagnostic;}
                if(outline!=null)outline.enabled=oldOutline;
                if(camera!=null){camera.transform.SetPositionAndRotation(oldPos,oldRot);camera.fieldOfView=oldFov;camera.aspect=oldAspect;}
                if(viewer!=null){if(oldIndex>=0&&viewer.selectedCharacter!=oldIndex)viewer.SelectCharacter(oldIndex);viewer.SetSpeed(oldSpeed);viewer.Seek(oldTime);viewer.SetPaused(oldPause);if(viewer.document!=null)viewer.document.enabled=oldUI;}
                ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);
                File.WriteAllText(Output+(saved?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
            void RestoreLights(){if(publisher!=null&&oldLightStates!=null)for(int i=0;i<oldLightStates.Length;i++)publisher.lights[i].enabled=oldLightStates[i];}
        }
        static void SameBuffers(Capture a,Capture b)
        {Need(a.buffers.Count==8&&b.buffers.Count==8,"Require eight independent source buffers.");foreach(var p in a.buffers)Need(p.Value.SequenceEqual(b.buffers[p.Key]),"Changed source geometry/product: "+p.Key);}
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}

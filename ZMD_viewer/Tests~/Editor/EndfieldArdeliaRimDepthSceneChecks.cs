using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldArdeliaRimDepthSceneChecks
    {
        const int W=768,H=768;
        const string Output="TestResults/ArdeliaFurSource/StageDepth";
        [Serializable] sealed class Difference {public string name;public int pixels;public float maxRGB,maxAlpha;}
        [Serializable] sealed class Report
        {
            public string schema="endfield-ardelia-source-rim-depth-scene-v1",error,status;
            public string scope="Loaded original Viewer only. Actual source40-49 D32S8 clone, three actor hull draws50-52, existing original Sphere53/Floor54 and point-copy58. Raw cutpoints compare independent original PreGB MRT depth and preserve five original normal/geometry buffers. Current Unity skinning/owned noTAA camera remain adapters; this is not original captured viewport/pixel parity. No save or scene JSON.";
            public bool passed,savedDeployment,previewComparisonChecked;public int renders,hullDraws,stageDraws,hullChangedPixels,stageChangedPixels;
            public bool preGBPointCopyBitExact;
            public int independentPreGBDepthBytesCompared;
            public Dictionary<string,string> sourceRawSHA256=new Dictionary<string,string>();
            public List<Difference> comparisons=new List<Difference>();
        }
        sealed class Capture
        {internal Color[] hdr;internal Dictionary<string,byte[]> buffers=new Dictionary<string,byte[]>();}
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedDeployment=saved};bool oldAsync=ShaderUtil.allowAsyncCompilation;
            EndfieldViewerController viewer=null;Camera camera=null;EndfieldNativeRimDepth rim=null;EndfieldNativeOpaqueOutline outline=null;
            int oldIndex=-1;bool oldUI=false,created=false,oldRimEnabled=false,oldOutlineEnabled=false,oldPaused=true;
            float oldTime=0,oldSpeed=1,oldFOV=0,oldAspect=0;Vector3 oldPosition=default;Quaternion oldRotation=default;
            Matrix4x4 oldMap=default;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require the sole original D3D11 Viewer.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path=="Assets/EndfieldPreview/EndministratorPreview.unity","Load original canonical scene first.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
                oldIndex=viewer.selectedCharacter;oldUI=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){oldPaused=viewer.Controls.paused;oldTime=viewer.NormalizedTime;oldSpeed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
                Need(index>=0&&viewer.SelectCharacter(index),"Ardelia unavailable.");viewer.SetPaused(true);viewer.ResetCamera();
                var entry=viewer.Character;camera=entry.controls.previewCamera;
                oldPosition=camera.transform.position;oldRotation=camera.transform.rotation;oldFOV=camera.fieldOfView;oldAspect=camera.aspect;
                var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
                var normal=camera.GetComponent<EndfieldNativePreGB>();outline=camera.GetComponent<EndfieldNativeOpaqueOutline>();
                Need(normal!=null&&normal.enabled&&outline!=null&&outline.enabled,"Saved native normal/opaque callers missing.");oldOutlineEnabled=outline.enabled;
                Vector3 front=Vector3.ProjectOnPlane(oldPosition-entry.root.transform.position,Vector3.up).normalized;
                camera.fieldOfView=30;camera.transform.SetPositionAndRotation(hair.bounds.center+front*1.2f,Quaternion.LookRotation(-front,Vector3.up));
                rim=camera.GetComponent<EndfieldNativeRimDepth>();created=rim==null;oldRimEnabled=rim!=null&&rim.enabled;
                if(rim!=null)oldMap=rim.sourceToWorld;
                Need(saved?!created:created,saved?"Saved source depth component missing.":"Transient validation requires the unchanged disk scene before source-depth installation.");
                Capture preview=null;
                if(!saved){Render(false,false,null);preview=Render(true,false,"rim-depth-preview-before.png");}
                if(!saved)rim=EndfieldArdeliaNativeRimDepth.Configure(entry);
                oldMap=rim.sourceToWorld;rim.enabled=true;
                Render(false,false,null);
                var source=Render(true,true,saved?"rim-depth-saved-source.png":"rim-depth-source.png");
                Need(rim.LastExecutedHullDrawCount==3&&rim.LastExecutedStageDrawCount==2&&outline.LastExecutedDrawCount==1,
                    "Source sequence/opaque consumer failed: "+rim.LastStatus+" / "+outline.LastStatus);
                report.hullDraws=rim.LastExecutedHullDrawCount;report.stageDraws=rim.LastExecutedStageDrawCount;report.status=outline.LastStatus;
                Need(outline.LastStatus.Contains("source40-54"),"Consumer silently used preview depth.");
                Need(source.buffers["source-pregb-depth-r32"].SequenceEqual(source.buffers["native-selected-depth-r32"]),
                    "Point-copy of the original D32S8 differs from independent PreGB raw-depth MRT.");
                report.preGBPointCopyBitExact=true;report.independentPreGBDepthBytesCompared=W*H*4;
                foreach(var pair in source.buffers)
                    using(var sha=SHA256.Create())report.sourceRawSHA256[pair.Key]=BitConverter.ToString(sha.ComputeHash(pair.Value)).Replace("-","").ToLowerInvariant();
                report.hullChangedPixels=DepthDelta(source.buffers["source-pregb-depth-r32"],source.buffers["source-hull-depth-r32"],"source50-52 hull");
                report.stageChangedPixels=DepthDelta(source.buffers["source-hull-depth-r32"],source.buffers["source-final-depth-r32"],"source53-54 stage");
                Need(report.hullChangedPixels>0&&report.stageChangedPixels>0,"A source geometry phase did not change actual depth.");
                if(preview!=null)
                {
                    SameOriginalBuffers(preview,source,"source depth must not mutate original PreGB/geometry products");
                    var change=Compare("source Rim depth replaces preview depth",preview,source);report.previewComparisonChecked=true;
                    Need(change.pixels>0,"Source-depth replacement did not affect this actual native caller.");
                }
                var repeat=Render(true,true,null);SameOriginalBuffers(source,repeat,"source repeat");
                foreach(string name in new[]{"source-pregb-depth-r32","source-hull-depth-r32","source-final-depth-r32"})
                    Need(source.buffers[name].SequenceEqual(repeat.buffers[name]),"Source cutpoint changed on repeat: "+name);
                Need(Compare("source complete HDR repeat",source,repeat).maxRGB==0,"Source depth/HDR repeat changed.");
                rim.enabled=false;var missing=Render(false,false,null);Need(outline.LastExecutedDrawCount==0,"Disabled source producer used preview fallback.");
                outline.enabled=false;var off=Render(false,false,null);Need(Compare("missing source depth equals explicitly disabled caller",missing,off).maxRGB==0,"Missing source changed other rendering.");
                outline.enabled=true;rim.enabled=true;
                rim.sourceToWorld=Matrix4x4.Translate(new Vector3(.25f,0,0))*oldMap;
                var wrong=Render(false,false,null);Need(outline.LastExecutedDrawCount==0,"Wrong source-map owner was accepted.");
                Need(Compare("wrong source map rejects rather than using preview depth",off,wrong).maxRGB==0,"Wrong source map produced unrelated HDR.");
                rim.sourceToWorld=oldMap;var restored=Render(true,true,null);
                SameOriginalBuffers(source,restored,"source all-input restoration");
                foreach(string name in new[]{"source-pregb-depth-r32","source-hull-depth-r32","source-final-depth-r32"})
                    Need(source.buffers[name].SequenceEqual(restored.buffers[name]),"Source cutpoint did not restore: "+name);
                Need(Compare("all source inputs restored",source,restored).maxRGB==0,"Source restoration changed HDR.");
                report.passed=true;Debug.Log("ZMD_ARDELIA_SOURCE_RIM_DEPTH_SCENE_PASS renders="+report.renders+" hull="+report.hullChangedPixels+" stage="+report.stageChangedPixels);

                Capture Render(bool originalReadback,bool depthReadback,string png)
                {
                    var capture=new Capture();var errors=new List<string>();int frame=Time.frameCount;
                    if(originalReadback)normal.RequestReadback(value=>
                    {
                        if(!string.IsNullOrEmpty(value.error)||value.camera!=camera.GetInstanceID()||value.frame!=frame||value.width!=W||value.height!=H)
                            errors.Add("Original PreGB readback failed: "+value.error);
                        else capture.buffers.Add(value.label,value.data);
                    });
                    if(depthReadback)rim.RequestReadback(value=>
                    {
                        if(!string.IsNullOrEmpty(value.error)||value.camera!=camera.GetInstanceID()||value.frame!=frame||value.width!=W||value.height!=H)
                            errors.Add("Source depth readback failed: "+value.error);
                        else capture.buffers.Add(value.label,value.bytes);
                    });
                    var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                    var image=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);var oldTarget=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target allocation failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        var shader=hair.sharedMaterials[0].shader;var shaderErrors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();
                        Need(shaderErrors.Length==0,string.Join("\n",shaderErrors.Select(x=>x.message)));AsyncGPUReadback.WaitAllRequests();
                        Need(errors.Count==0,string.Join("\n",errors));Need(capture.buffers.Count==(originalReadback?5:0)+(depthReadback?3:0),"Readback incomplete: "+rim?.LastStatus);
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,W,H),0,0);image.Apply();capture.hdr=image.GetPixels();
                        Need(capture.hdr.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)),"Nonfinite native HDR.");
                        if(png!=null)
                        {
                            var picture=new Texture2D(W,H,TextureFormat.RGB24,false,false);
                            try{picture.SetPixels(capture.hdr.Select(x=>new Color(Mathf.LinearToGammaSpace(x.r),Mathf.LinearToGammaSpace(x.g),Mathf.LinearToGammaSpace(x.b),1)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+png,picture.EncodeToPNG());}
                            finally{Object.DestroyImmediate(picture);}
                        }
                        return capture;
                    }
                    finally{camera.targetTexture=oldTarget;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
                Difference Compare(string name,Capture a,Capture b)
                {
                    var delta=new Difference{name=name};
                    for(int i=0;i<a.hdr.Length;i++)
                    {
                        float rgb=Mathf.Max(Mathf.Abs(a.hdr[i].r-b.hdr[i].r),Mathf.Abs(a.hdr[i].g-b.hdr[i].g),Mathf.Abs(a.hdr[i].b-b.hdr[i].b));
                        if(rgb>1e-5f)delta.pixels++;delta.maxRGB=Mathf.Max(delta.maxRGB,rgb);delta.maxAlpha=Mathf.Max(delta.maxAlpha,Mathf.Abs(a.hdr[i].a-b.hdr[i].a));
                    }
                    report.comparisons.Add(delta);return delta;
                }
            }
            catch(Exception error){report.error=error.ToString();Debug.LogException(error);throw;}
            finally
            {
                if(rim!=null){rim.sourceToWorld=oldMap;if(created)Object.DestroyImmediate(rim);else rim.enabled=oldRimEnabled;}
                if(outline!=null)outline.enabled=oldOutlineEnabled;
                if(camera!=null){camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFOV;camera.aspect=oldAspect;}
                if(viewer!=null){if(oldIndex>=0&&viewer.selectedCharacter!=oldIndex)viewer.SelectCharacter(oldIndex);viewer.SetSpeed(oldSpeed);viewer.Seek(oldTime);viewer.SetPaused(oldPaused);if(viewer.document!=null)viewer.document.enabled=oldUI;}
                ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);
                File.WriteAllText(Output+(saved?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,
                    new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
        }
        static int DepthDelta(byte[] a,byte[] b,string name)
        {
            Need(a.Length==W*H*4&&b.Length==a.Length,"Depth byte count changed: "+name);int changed=0;
            for(int i=0;i<a.Length;i+=4)
            {
                float before=BitConverter.ToSingle(a,i),after=BitConverter.ToSingle(b,i);
                Need(float.IsFinite(before)&&float.IsFinite(after)&&before>=0&&before<=1&&after>=0&&after<=1,"Invalid raw source depth: "+name);
                Need(after+1e-7f>=before,"Source continuation moved reversed-Z depth backwards: "+name);
                if(BitConverter.ToUInt32(a,i)!=BitConverter.ToUInt32(b,i))changed++;
            }
            return changed;
        }
        static void SameOriginalBuffers(Capture a,Capture b,string name)
        {
            foreach(string label in new[]{"native-normal-r10","native-coverage-r8","native-selected-depth-r32","geometric-normal-r10","geometric-depth-r32"})
                Need(a.buffers[label].SequenceEqual(b.buffers[label]),name+" changed "+label);
        }
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}

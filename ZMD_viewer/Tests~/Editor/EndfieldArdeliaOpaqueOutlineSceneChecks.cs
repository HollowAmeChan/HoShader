using Newtonsoft.Json.Serialization;
using Newtonsoft.Json;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMD.Viewer.Editor;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Transient original-scene consumer validation. No open/save/exit
    /// or scene JSON roundtrip. Current-preview depth is explicitly an adapter.</summary>
    public static class EndfieldArdeliaOpaqueOutlineSceneChecks
    {
        const int W=768,H=768;
        const string Output="TestResults/ArdeliaFurSource/OpaqueOutline";
        [Serializable] sealed class Row
        {public string name,status;public int changedPixels,executedDraws;public float maxHDR,maxAlpha;}
        [Serializable] sealed class Report
        {
            public string schema="endfield-ardelia-opaque-outline-scene-v1",error;
            public string scope="Original Viewer loaded scene, selected Ardelia Hair01 Outline94 only. Actual production producer/normal lookup/Main/RoleRG/Spot9/NPR3/fog caller. Private copy preserves source actor stencil; current preview depth replaces only its depth. Eight control renders verify real contribution, normal-product dependency, stable repeats and separate Rim perturbation. No source50..58 depth replay or original-frame parity claim. No scene/asset saves.";
            public bool passed;public int renders,rimLights;public List<Row> rows=new List<Row>();
        }
        public static void RunLoaded()=>RunLoadedCore(false);
        public static void RunLoadedSaved()=>RunLoadedCore(true);
        static void RunLoadedCore(bool savedDeployment)
        {
            var report=new Report();bool oldAsync=ShaderUtil.allowAsyncCompilation;
            if(savedDeployment)report.scope+=" Saved-deployment mode reads the existing component/material/fog contract without configuring it.";
            EndfieldViewerController viewer=null;Camera camera=null;EndfieldNativeOpaqueOutline outline=null;
            Material material=null;EndfieldNativePreGB normal=null;EndfieldPunctualPublisher publisher=null;
            EndfieldPunctualPublisher.Entry[] rim=null;Vector3[] rimColors=null;
            int oldIndex=-1;bool oldDocument=false,oldNormal=false,oldOutline=false,created=false;
            float oldNative=0,oldFOV=0;Vector3 oldPosition=default;Quaternion oldRotation=default;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Original Viewer D3D11 required.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path=="Assets/EndfieldPreview/EndministratorPreview.unity","Open original canonical scene first.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer unavailable.");
                oldIndex=viewer.selectedCharacter;oldDocument=viewer.document!=null&&viewer.document.enabled;
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
                Need(index>=0&&viewer.SelectCharacter(index),"Ardelia entry unavailable.");viewer.SetPaused(true);viewer.ResetCamera();
                var entry=viewer.Character;camera=entry.controls.previewCamera;
                oldPosition=camera.transform.position;oldRotation=camera.transform.rotation;oldFOV=camera.fieldOfView;
                var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
                material=hair.sharedMaterials[0];oldNative=material.GetFloat("_OutlineNative");
                outline=camera.GetComponent<EndfieldNativeOpaqueOutline>();created=outline==null;oldOutline=outline!=null&&outline.enabled;
                if(savedDeployment)
                    Need(outline!=null&&outline.enabled&&outline.sourceRenderer==hair&&outline.sourceMaterial==material
                        &&outline.subject==entry.root.transform&&outline.sourceProgram==EndfieldNativeOpaqueOutline.Program
                        &&oldNative==1,"Saved opaque caller/material references did not survive reopening.");
                else outline=EndfieldArdeliaOpaqueOutline.Configure(entry);
                normal=camera.GetComponent<EndfieldNativePreGB>();Need(normal!=null,"Native PreGB missing.");oldNormal=normal.enabled;normal.enabled=true;
                publisher=entry.root.GetComponentInChildren<EndfieldPunctualPublisher>(true);Need(publisher!=null,"Native punctual publisher missing.");
                rim=publisher.lights.Where(x=>x!=null&&x.enabled&&x.nprKind==EndfieldPunctualPublisher.NprKind.Rim).ToArray();
                report.rimLights=rim.Length;Need(rim.Length==2,"Expected the two captured Rim records.");rimColors=rim.Select(x=>x.publishedRGB).ToArray();
                Vector3 front=Vector3.ProjectOnPlane(oldPosition-entry.root.transform.position,Vector3.up).normalized;
                camera.fieldOfView=30;camera.transform.SetPositionAndRotation(hair.bounds.center+front*1.2f,Quaternion.LookRotation(-front,Vector3.up));

                outline.enabled=false;var off=Render("native-disabled.png");
                outline.enabled=true;var on=Render("native-on.png");
                Need(outline.LastExecutedDrawCount==1,"Opaque consumer did not draw: "+outline.LastStatus);
                var visible=Compare("real production opaque outline contribution",off,on);Need(visible.changedPixels>20,"No meaningful opaque outline contribution.");
                var repeat=Render(null);Need(Compare("identical current-camera repeat",on,repeat).maxHDR==0,"Native Outline repeat changed.");
                normal.enabled=false;var noNormal=Render(null);
                Need(outline.LastExecutedDrawCount==0,"Consumer accepted a missing current-camera normal producer.");
                Need(Compare("missing producer rejects only native outline",off,noNormal).maxHDR==0,"Missing producer did not equal explicitly disabled native caller.");
                normal.enabled=true;var restored=Render(null);Need(Compare("normal producer restore",on,restored).maxHDR==0,"Native producer restore changed HDR.");
                foreach(var light in rim)light.publishedRGB=Vector3.zero;
                var noRimOn=Render("native-rim-zero.png");Need(outline.LastExecutedDrawCount==1,"Rim control invalidated Main caller.");
                outline.enabled=false;var noRimOff=Render(null);
                var separate=new Row{name="native outline Rim change after subtracting changed Forward contribution"};
                for(int i=0;i<on.Length;i++)
                {
                    Color delta=(on[i]-off[i])-(noRimOn[i]-noRimOff[i]);
                    float maximum=Mathf.Max(Mathf.Abs(delta.r),Mathf.Abs(delta.g),Mathf.Abs(delta.b));
                    separate.maxHDR=Mathf.Max(separate.maxHDR,maximum);if(maximum>1e-5f)separate.changedPixels++;
                }
                report.rows.Add(separate);Need(separate.changedPixels>0,"Actual opaque Outline Rim controls had no visible contribution in this view.");
                for(int i=0;i<rim.Length;i++)rim[i].publishedRGB=rimColors[i];outline.enabled=true;
                var final=Render(null);Need(Compare("all native material/light inputs restored",on,final).maxHDR==0,"Restored HDR differs.");
                report.passed=true;Debug.Log("ZMD_ARDELIA_OPAQUE_OUTLINE_SCENE_PASS renders="+report.renders+" outline="+visible.changedPixels+" rim="+separate.changedPixels);

                Color[] Render(string png)
                {
                    var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                    var pixels=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);
                    var oldTarget=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target allocation failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        var errors=ShaderUtil.GetShaderMessages(material.shader).Where(x=>x.severity.ToString()=="Error").ToArray();
                        Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));AsyncGPUReadback.WaitAllRequests();
                        RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,W,H),0,0);pixels.Apply();var values=pixels.GetPixels();
                        if(png!=null)
                        {
                            var image=new Texture2D(W,H,TextureFormat.RGB24,false,false);
                            try{image.SetPixels(values.Select(x=>new Color(Mathf.LinearToGammaSpace(x.r),Mathf.LinearToGammaSpace(x.g),Mathf.LinearToGammaSpace(x.b),1)).ToArray());image.Apply();File.WriteAllBytes(Output+"/"+png,image.EncodeToPNG());}
                            finally{Object.DestroyImmediate(image);}
                        }
                        return values;
                    }
                    finally{camera.targetTexture=oldTarget;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(pixels);}
                }
                Row Compare(string name,Color[] a,Color[] b)
                {
                    var row=new Row{name=name,status=outline.LastStatus,executedDraws=outline.LastExecutedDrawCount};
                    for(int i=0;i<a.Length;i++)
                    {
                        float difference=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));
                        row.maxHDR=Mathf.Max(row.maxHDR,difference);row.maxAlpha=Mathf.Max(row.maxAlpha,Mathf.Abs(a[i].a-b[i].a));
                        if(difference>1e-5f)row.changedPixels++;
                    }
                    report.rows.Add(row);return row;
                }
            }
            catch(Exception error){report.error=error.ToString();Debug.LogException(error);throw;}
            finally
            {
                if(rimColors!=null)for(int i=0;i<rim.Length;i++)rim[i].publishedRGB=rimColors[i];
                if(material!=null)material.SetFloat("_OutlineNative",oldNative);
                if(normal!=null)normal.enabled=oldNormal;
                if(outline!=null){if(created)Object.DestroyImmediate(outline);else outline.enabled=oldOutline;}
                if(camera!=null){camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFOV;}
                if(viewer!=null){if(oldIndex>=0&&viewer.selectedCharacter!=oldIndex)viewer.SelectCharacter(oldIndex);if(viewer.document!=null)viewer.document.enabled=oldDocument;}
                ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);File.WriteAllText(Output+(savedDeployment?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),SerializeReport(report));
            }
        }
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
        sealed class FieldsOnlyResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type type)
                => type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();
        }
        static string SerializeReport(object value)=>JsonConvert.SerializeObject(value,Formatting.Indented,
            new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()});

    }
}

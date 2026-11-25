using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldSpecRampSceneChecks
    {
        const string Output="TestResults/RossiSpecRamp";
        const string MaterialPath="Assets/EndfieldLocal/Wulfa/Materials/M_actor_wulfa_cloth_03.mat";
        const int Size=768;
        sealed class Delta {public string name;public int pixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-spec-ramp-iridescent-scene-inputs-v2",error;
            public string scope="Input transport qualification only: actual saved Rossi renderer, original RS and two current-camera views. Requires nonzero actual-query UV selection and independent black/white RS response. Beauty/F0 mode changes are measured separately and may remain zero; passing this report is not beauty acceptance. Current NativeIllumination0 retains its URP light adapter, not captured native IBL/lighting/pose/frame parity. Earlier scene-gpu.json's nonzero-beauty/F0 requirement failed and remains a separate failed report. No scene/asset saves.";
            public bool passed,savedMaterial;public int renders,modeChangedPixels,f0ChangedPixels,blackWhitePixels,queryUVChangedPixels;public List<Delta> comparisons=new List<Delta>();
            public List<string> propertyBlocks=new List<string>();
        }
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedMaterial=saved};EndfieldViewerController viewer=null;Camera camera=null;Material material=null;
            SkinnedMeshRenderer targetRenderer=null;MaterialPropertyBlock originalSlot=null;
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldUI=false,oldPaused=true;int oldIndex=-1;
            float oldTime=0,oldSpeed=1,oldMode=0,oldWeight=1,oldUse=0,oldFov=0,oldAspect=0,oldDebug=0;
            Texture oldRamp=null;Texture2D black=null,white=null;
            Vector3 oldPosition=default;Quaternion oldRotation=default;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require sole original D3D11 Viewer.");
                ShaderUtil.allowAsyncCompilation=false;Directory.CreateDirectory(Output);
                material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
                Need(material!=null&&material.shader.name=="HoShader/Endfield/URP/Character"&&material.GetFloat("_UseSpecRamp")==1&&material.GetTexture("_SpecRampMap")!=null,"Saved source RS material missing.");
                oldMode=material.GetFloat("_SpecRampIridescentMode");oldWeight=material.GetFloat("_ClothRsStrength");oldUse=material.GetFloat("_UseSpecRamp");
                oldDebug=material.GetFloat("_DebugMode");oldRamp=material.GetTexture("_SpecRampMap");
                black=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);black.SetPixel(0,0,Color.black);black.Apply();
                white=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);white.SetPixel(0,0,Color.white);white.Apply();
                if(saved)Need(oldMode==1&&oldWeight==1,"Saved source mode/unit RS weight missing.");
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
                oldIndex=viewer.selectedCharacter;oldUI=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){oldPaused=viewer.Controls.paused;oldTime=viewer.NormalizedTime;oldSpeed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId!=null&&x.definition.characterId.EndsWith("_wulfa",StringComparison.Ordinal));
                Need(index>=0&&viewer.SelectCharacter(index),"Rossi missing from original Viewer.");viewer.SetPaused(true);viewer.ResetCamera();
                var entry=viewer.Character;camera=entry.controls.previewCamera;
                oldPosition=camera.transform.position;oldRotation=camera.transform.rotation;oldFov=camera.fieldOfView;oldAspect=camera.aspect;
                var renderer=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.sharedMaterials.Contains(material));
                targetRenderer=renderer;originalSlot=new MaterialPropertyBlock();renderer.GetPropertyBlock(originalSlot,0);
                Need(renderer.enabled&&renderer.gameObject.activeInHierarchy,"Original RS renderer disabled.");
                var rendererPB=new MaterialPropertyBlock();var slotPB=new MaterialPropertyBlock();renderer.GetPropertyBlock(rendererPB);renderer.GetPropertyBlock(slotPB,0);
                foreach(var name in new[]{"_SpecRampIridescentMode","_ClothRsStrength","_SpecRampStrength","_UseSpecRamp","_MaterialType"})
                {int id=Shader.PropertyToID(name);report.propertyBlocks.Add(name+": material="+material.GetFloat(id)+" renderer="+rendererPB.HasFloat(id)+"/"+rendererPB.GetFloat(id)+" slot="+slotPB.HasFloat(id)+"/"+slotPB.GetFloat(id));}
                var baked=new Mesh();Vector3 center;float distance;
                try
                {
                    renderer.BakeMesh(baked);baked.RecalculateBounds();
                    center=renderer.transform.TransformPoint(baked.bounds.center);
                    distance=Mathf.Max(.35f,renderer.transform.TransformVector(baked.bounds.extents).magnitude*3.5f);
                }
                finally{Object.DestroyImmediate(baked);}
                Vector3 front=Vector3.ProjectOnPlane(oldPosition-entry.root.transform.position,Vector3.up).normalized;
                Need(front.sqrMagnitude>.5f,"Invalid saved front view.");
                for(int view=0;view<2;view++)
                {
                    Vector3 direction=Quaternion.AngleAxis(view==0?0:35,Vector3.up)*front;
                    camera.fieldOfView=30;
                    camera.transform.SetPositionAndRotation(center+direction*distance,Quaternion.LookRotation(-direction,Vector3.up));
                    Set(0,.35f);Render(null);var legacy=Render("legacy-view"+view+".png");
                    Set(0,1);var unit=Render(null);Compare("view"+view+" unit source RS weight",legacy,unit);
                    Set(1,1);var source=Render("source-view"+view+".png");
                    report.modeChangedPixels+=Compare("view"+view+" original iridescent mode",unit,source).pixels;
                    Zero("view"+view+" source repeat",source,Render(null));
                    Set(0,1);Zero("view"+view+" mode0 restore",unit,Render(null));
                    material.SetFloat("_UseSpecRamp",0);var noRamp=Render(null);Set(1,1);
                    Zero("view"+view+" disabled RS mode invariance",noRamp,Render(null));
                    material.SetFloat("_UseSpecRamp",1);Zero("view"+view+" all source inputs restored",source,Render(null));
                    material.SetFloat("_DebugMode",33);Set(0,1);var f0Legacy=Render(null);Set(1,1);
                    report.f0ChangedPixels+=Compare("view"+view+" actual-mesh direct F0 mode selection",f0Legacy,Render("source-f0-view"+view+".png")).pixels;
                    material.SetTexture("_SpecRampMap",black);var blackF0=Render(null);material.SetTexture("_SpecRampMap",white);
                    report.blackWhitePixels+=Compare("view"+view+" actual-mesh RS black/white F0",blackF0,Render(null)).pixels;
                    material.SetTexture("_SpecRampMap",oldRamp);material.SetFloat("_DebugMode",oldDebug);
                    Zero("view"+view+" beauty restored after F0 controls",source,Render(null));
                    material.SetFloat("_DebugMode",35);Set(0,1);var query0=Render(null);Set(1,1);
                    report.queryUVChangedPixels+=Compare("view"+view+" actual query UV selection",query0,Render(null)).pixels;
                    material.SetFloat("_DebugMode",oldDebug);
                }
                Need(report.renders==32&&report.queryUVChangedPixels>0&&report.blackWhitePixels>0,"Source RS input transport is inactive.");report.passed=true;

                void Set(float mode,float weight)
                {
                    material.SetFloat("_SpecRampIridescentMode",mode);material.SetFloat("_ClothRsStrength",weight);
                    slotPB.SetFloat("_SpecRampIridescentMode",mode);slotPB.SetFloat("_ClothRsStrength",weight);renderer.SetPropertyBlock(slotPB,0);
                }
                Color[] Render(string png)
                {
                    var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                    var image=new Texture2D(Size,Size,TextureFormat.RGBAHalf,false,true);var oldTarget=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        foreach(var message in ShaderUtil.GetShaderMessages(material.shader))Need(message.severity.ToString()!="Error",message.message);
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Size,Size),0,0);image.Apply();var pixels=image.GetPixels();
                        Need(pixels.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite HDR.");
                        if(png!=null)
                        {
                            var picture=new Texture2D(Size,Size,TextureFormat.RGB24,false,false);
                            try{picture.SetPixels(pixels.Select(x=>new Color(Mathf.LinearToGammaSpace(x.r),Mathf.LinearToGammaSpace(x.g),Mathf.LinearToGammaSpace(x.b),1)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+png,picture.EncodeToPNG());}
                            finally{Object.DestroyImmediate(picture);}
                        }
                        return pixels;
                    }
                    finally{camera.targetTexture=oldTarget;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
                Delta Compare(string name,Color[] a,Color[] b)
                {
                    var d=new Delta{name=name};for(int i=0;i<a.Length;i++)
                    {float e=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));if(e>1e-5f)d.pixels++;d.maxRGB=Mathf.Max(d.maxRGB,e);d.maxAlpha=Mathf.Max(d.maxAlpha,Mathf.Abs(a[i].a-b[i].a));}
                    report.comparisons.Add(d);return d;
                }
                void Zero(string name,Color[] a,Color[] b){var d=Compare(name,a,b);Need(d.maxRGB==0&&d.maxAlpha==0,"Nonzero restore/negative control: "+name);}
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                if(material!=null){material.SetFloat("_SpecRampIridescentMode",oldMode);material.SetFloat("_ClothRsStrength",oldWeight);material.SetFloat("_UseSpecRamp",oldUse);material.SetFloat("_DebugMode",oldDebug);material.SetTexture("_SpecRampMap",oldRamp);}
                if(targetRenderer!=null&&originalSlot!=null)targetRenderer.SetPropertyBlock(originalSlot,0);
                if(black!=null)Object.DestroyImmediate(black);if(white!=null)Object.DestroyImmediate(white);
                if(camera!=null){camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFov;camera.aspect=oldAspect;}
                if(viewer!=null){if(oldIndex>=0&&viewer.selectedCharacter!=oldIndex)viewer.SelectCharacter(oldIndex);viewer.SetSpeed(oldSpeed);viewer.Seek(oldTime);viewer.SetPaused(oldPaused);if(viewer.document!=null)viewer.document.enabled=oldUI;}
                ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);
                File.WriteAllText(Output+(saved?"/scene-inputs-saved-reopen-gpu.json":"/scene-inputs-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
        }
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}

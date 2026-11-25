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
    public static class EndfieldNativeRimTintSceneChecks
    {
        const int W=768,H=768;const string Output="TestResults/ArdeliaFurSource/RimTint";
        sealed class Delta {public string name;public int pixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-native-rim-tint-scene-v1",error;
            public string scope="Sole original Viewer D3D11, head and Fur views, source Hair01/Fur02 material flag A/B. Outline off to isolate Forward. Real source CP/native Role/source58 and current source textures remain active; native NPR3 lights disabled for a separate zero-difference control. Source metal0 and CP8RGB0; no nonzero HDR delta required for float32 precision changes observed through a half-float final target. Current view/skin/lighting/atlas adapters; no original-frame proof or save.";
            public bool passed,savedMaterial;public int renders;public List<Delta> comparisons=new List<Delta>();
        }
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedMaterial=saved};bool oldAsync=ShaderUtil.allowAsyncCompilation;
            EndfieldViewerController viewer=null;Camera camera=null;EndfieldNativeOpaqueOutline outline=null;EndfieldPunctualPublisher publisher=null;
            Material[] materials=null;float[] oldFlags=null;bool[] lightStates=null;
            int oldIndex=-1;bool oldUI=false,oldOutline=true,oldPaused=true;float oldTime=0,oldSpeed=1,oldFov=0,oldAspect=0;
            Vector3 oldPosition=default;Quaternion oldRotation=default;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require sole original D3D11 Viewer.");Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");oldIndex=viewer.selectedCharacter;oldUI=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){oldPaused=viewer.Controls.paused;oldTime=viewer.NormalizedTime;oldSpeed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
                Need(index>=0&&viewer.SelectCharacter(index),"Ardelia missing.");viewer.SetPaused(true);viewer.ResetCamera();var entry=viewer.Character;camera=entry.controls.previewCamera;
                oldPosition=camera.transform.position;oldRotation=camera.transform.rotation;oldFov=camera.fieldOfView;oldAspect=camera.aspect;
                outline=camera.GetComponent<EndfieldNativeOpaqueOutline>();Need(outline!=null,"Saved native Outline missing.");oldOutline=outline.enabled;outline.enabled=false;
                var role=camera.GetComponent<EndfieldNativeRoleReceiver>();var depth=camera.GetComponent<EndfieldNativeRimDepth>();Need(role!=null&&depth!=null,"Saved Role/source58 missing.");publisher=depth.sourceFrame;Need(publisher!=null,"Source light publisher missing.");lightStates=publisher.lights.Select(x=>x.enabled).ToArray();
                materials=new[]{"M_actor_ardelia_hair_01","M_actor_ardelia_fur_02"}.Select(x=>AssetDatabase.LoadAssetAtPath<Material>("Assets/EndfieldLocal/Ardelia/Materials/"+x+".mat")).ToArray();
                Need(materials.All(x=>x!=null&&x.GetFloat("_NativeIllumination")==1&&x.GetFloat("_DebugMode")==0),"Require both native beauty materials.");oldFlags=materials.Select(x=>x.GetFloat("_NativeRimTintSource")).ToArray();if(saved)Need(oldFlags.All(x=>x==1),"Saved source tint flags missing.");
                var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
                var fur=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.sharedMaterials.Contains(materials[1]));
                Vector3 front=Vector3.ProjectOnPlane(oldPosition-entry.root.transform.position,Vector3.up).normalized;
                for(int view=0;view<2;view++)
                {
                    camera.fieldOfView=30;camera.transform.SetPositionAndRotation((view==0?hair.bounds.center:fur.bounds.center)+front*(view==0?1.2f:1.8f),Quaternion.LookRotation(-front,Vector3.up));
                    Flags(0);Render(null);var legacy=Render(null);
                    Flags(1);var source=Render("source-view"+view+".png");Need(role.LastPublished&&depth.LastForwardHairRimStatus.StartsWith("Same-graph"),"Current native input producers failed: "+role.LastStatus+" / "+depth.LastForwardHairRimStatus);
                    Compare("view"+view+" actual source MAD versus legacy rounded tint",legacy,source);
                    Zero("view"+view+" source HDR repeat",source,Render(null));Flags(0);Zero("view"+view+" legacy restored",legacy,Render(null));
                    foreach(var light in publisher.lights)if(light.nprKind==EndfieldPunctualPublisher.NprKind.Rim)light.enabled=false;
                    var noRimLegacy=Render(null);Flags(1);var noRimSource=Render(null);Zero("view"+view+" no NPR3: source flag has no other current contribution",noRimLegacy,noRimSource);
                    RestoreLights();Zero("view"+view+" all source inputs restored",source,Render(null));
                }
                Need(report.renders==16,"Scene sequence changed.");report.passed=true;

                Color[] Render(string png)
                {
                    var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};var image=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);
                    var oldTarget=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        foreach(var message in ShaderUtil.GetShaderMessages(materials[0].shader))Need(message.severity.ToString()!="Error",message.message);
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,W,H),0,0);image.Apply();var pixels=image.GetPixels();Need(pixels.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite HDR.");
                        if(png!=null){var picture=new Texture2D(W,H,TextureFormat.RGB24,false,false);try{picture.SetPixels(pixels.Select(x=>new Color(Mathf.LinearToGammaSpace(x.r),Mathf.LinearToGammaSpace(x.g),Mathf.LinearToGammaSpace(x.b),1)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+png,picture.EncodeToPNG());}finally{Object.DestroyImmediate(picture);}}
                        return pixels;
                    }
                    finally{camera.targetTexture=oldTarget;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
                Delta Compare(string name,Color[] a,Color[] b)
                {var d=new Delta{name=name};for(int i=0;i<a.Length;i++){float error=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));if(error>1e-5f)d.pixels++;d.maxRGB=Mathf.Max(d.maxRGB,error);d.maxAlpha=Mathf.Max(d.maxAlpha,Mathf.Abs(a[i].a-b[i].a));}report.comparisons.Add(d);return d;}
                void Zero(string name,Color[] a,Color[] b){var d=Compare(name,a,b);Need(d.maxRGB==0&&d.maxAlpha==0,"Nonzero repeat/negative control: "+name);}
                void Flags(float value){foreach(var material in materials)material.SetFloat("_NativeRimTintSource",value);}
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                RestoreLights();if(materials!=null&&oldFlags!=null)for(int i=0;i<materials.Length;i++)materials[i].SetFloat("_NativeRimTintSource",oldFlags[i]);
                if(outline!=null)outline.enabled=oldOutline;if(camera!=null){camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFov;camera.aspect=oldAspect;}
                if(viewer!=null){if(oldIndex>=0&&viewer.selectedCharacter!=oldIndex)viewer.SelectCharacter(oldIndex);viewer.SetSpeed(oldSpeed);viewer.Seek(oldTime);viewer.SetPaused(oldPaused);if(viewer.document!=null)viewer.document.enabled=oldUI;}
                ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);File.WriteAllText(Output+(saved?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
            void RestoreLights(){if(publisher!=null&&lightStates!=null)for(int i=0;i<lightStates.Length;i++)publisher.lights[i].enabled=lightStates[i];}
        }
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}

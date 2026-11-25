using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using HoShader.ZMD.Viewer;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldVfxColorAdjustmentSceneChecks
    {
        const string Output="TestResults/LaevatainVfxColorAdjustment";
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string MaterialPath="Assets/EndfieldLocal/Laevatain/Materials/M_actor_laevat_cloth_03.mat";
        const int Size=768;
        static readonly string[] Names={"_EnableVFXColorAdjustment","_ColorAdjustmentBrightness","_ColorAdjustmentSaturation","_ColorAdjustmentContrast","_ColorAdjustmentRimWidth","_ColorAdjustmentRimIntensity"};
        static readonly float[] Captured={1,1,1,1,.765f,2.49f};
        static readonly Color CapturedRim=new Color(.19533129036426544f,.018207678571343422f,.018207678571343422f,1);
        sealed class Delta {public string name;public int pixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-vfx-color-adjustment-scene-v1",error,sceneBefore,sceneAfter,materialBefore,materialAfter;
            public string scope="Sole canonical D3D11 Viewer, actual Laevatain Cloth03 Forward at two current-camera views. Source-tail rim versus intensity0 and enable0, repeats and full restoration; alpha must stay exact. Transient mode injects captured CB inputs; saved mode reads deployed inputs without setting their baseline. Original skin/animation, camera, upstream lighting, full-PS and captured-frame parity remain separate. No scene/asset saves.";
            public bool passed,savedMaterial;public int renders,changedPixels;
            public List<Delta> comparisons=new List<Delta>();
        }
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedMaterial=saved};EndfieldViewerController viewer=null;Camera camera=null;Material material=null;
            bool async=ShaderUtil.allowAsyncCompilation,ui=false,paused=true,dirty=false;int selected=-1;
            float time=0,speed=1,fov=0,aspect=0;Vector3 position=default;Quaternion rotation=default;
            float[] original=null;Color oldRim=default,oldBlend=default;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require sole original D3D11 Viewer.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path==Scene,"Load canonical saved scene first.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
                report.sceneBefore=SHA(Scene);report.materialBefore=SHA(MaterialPath);
                material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);Need(material!=null&&material.GetFloat("_MaterialType")==1,"Original Cloth03 missing.");
                original=Names.Select(material.GetFloat).ToArray();oldRim=material.GetColor("_ColorAdjustmentRimColor");oldBlend=material.GetColor("_ColorAdjustmentColorBlend");dirty=EditorUtility.IsDirty(material);
                if(saved)
                {
                    for(int i=0;i<Names.Length;i++)Need(original[i]==Captured[i],"Saved source input differs: "+Names[i]);
                    Need(oldRim.Equals(CapturedRim),"Saved source linear rim RGBA differs.");
                    Need(oldBlend.a==0,"Selected source blend alpha must remain zero.");
                }
                else
                {
                    for(int i=0;i<Names.Length;i++)material.SetFloat(Names[i],Captured[i]);
                    material.SetColor("_ColorAdjustmentRimColor",CapturedRim);material.SetColor("_ColorAdjustmentColorBlend",new Color(1,1,1,0));
                }
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
                selected=viewer.selectedCharacter;ui=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){paused=viewer.Controls.paused;time=viewer.NormalizedTime;speed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId=="chr_0016_laevat");
                Need(index>=0&&viewer.SelectCharacter(index),"Laevatain unavailable.");viewer.SetPaused(true);
                var actor=viewer.Character;camera=actor.controls.previewCamera;
                position=camera.transform.position;rotation=camera.transform.rotation;fov=camera.fieldOfView;aspect=camera.aspect;
                var renderer=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_laevat_cloth_03_lod0");
                Need(renderer.sharedMaterials.Length==1&&renderer.sharedMaterials[0]==material&&renderer.enabled,"Cloth03 actual slot differs.");
                var whole=new MaterialPropertyBlock();var slot=new MaterialPropertyBlock();renderer.GetPropertyBlock(whole);renderer.GetPropertyBlock(slot,0);
                foreach(var name in Names.Concat(new[]{"_ColorAdjustmentRimColor","_ColorAdjustmentColorBlend"}))
                    Need(!whole.HasProperty(Shader.PropertyToID(name))&&!slot.HasProperty(Shader.PropertyToID(name)),"Unexpected property-block override: "+name);
                Vector3 center;float distance;var baked=new Mesh();
                try{renderer.BakeMesh(baked);baked.RecalculateBounds();center=renderer.transform.TransformPoint(baked.bounds.center);distance=Mathf.Max(.4f,renderer.transform.TransformVector(baked.bounds.extents).magnitude*3.2f);}
                finally{Object.DestroyImmediate(baked);}
                Vector3 front=Vector3.ProjectOnPlane(position-actor.root.transform.position,Vector3.up).normalized;Need(front.sqrMagnitude>.5f,"Invalid saved front.");
                for(int view=0;view<2;view++)
                {
                    var direction=Quaternion.AngleAxis(view==0?0:40,Vector3.up)*front;camera.fieldOfView=30;camera.aspect=1;
                    camera.transform.SetPositionAndRotation(center+direction*distance,Quaternion.LookRotation(-direction,Vector3.up));
                    Render(null);var baseline=Render((saved?"saved-":"transient-")+"source-view"+view+".png");
                    Zero("view"+view+" source repeat",baseline,Render(null));
                    material.SetFloat("_ColorAdjustmentRimIntensity",0);var noRim=Render((saved?"saved-":"transient-")+"rim-off-view"+view+".png");
                    var contribution=Compare("view"+view+" source rim with blend alpha0",noRim,baseline);Need(contribution.pixels>0&&contribution.maxAlpha==0,"Actual source rim has no visible RGB contribution or changed alpha.");report.changedPixels+=contribution.pixels;
                    material.SetFloat("_EnableVFXColorAdjustment",0);var disabled=Render(null);
                    material.SetFloat("_ColorAdjustmentRimIntensity",Captured[5]);Zero("view"+view+" disabled branch ignores nonzero rim",disabled,Render(null));
                    material.SetFloat("_EnableVFXColorAdjustment",Captured[0]);Zero("view"+view+" complete source restore",baseline,Render(null));
                }
                Need(report.renders==14,"Unexpected render count.");report.passed=true;
                Color[] Render(string png)
                {
                    var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                    var image=new Texture2D(Size,Size,TextureFormat.RGBAHalf,false,true);var previous=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target allocation failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        var errors=ShaderUtil.GetShaderMessages(material.shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Size,Size),0,0);image.Apply();var pixels=image.GetPixels();
                        Need(pixels.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite scene HDR.");
                        if(png!=null){var picture=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);try{picture.SetPixels(pixels.Select(x=>new Color(Mathf.LinearToGammaSpace(Mathf.Max(0,x.r)),Mathf.LinearToGammaSpace(Mathf.Max(0,x.g)),Mathf.LinearToGammaSpace(Mathf.Max(0,x.b)),x.a)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+png,picture.EncodeToPNG());}finally{Object.DestroyImmediate(picture);}}
                        return pixels;
                    }
                    finally{camera.targetTexture=previous;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
                Delta Compare(string name,Color[] a,Color[] b)
                {
                    var d=new Delta{name=name};for(int i=0;i<a.Length;i++){float e=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));if(e>1e-5f)d.pixels++;d.maxRGB=Mathf.Max(d.maxRGB,e);d.maxAlpha=Mathf.Max(d.maxAlpha,Mathf.Abs(a[i].a-b[i].a));}report.comparisons.Add(d);return d;
                }
                void Zero(string name,Color[] a,Color[] b){var delta=Compare(name,a,b);Need(delta.maxRGB==0&&delta.maxAlpha==0,"Nonzero repeat/restore/disabled RGB or alpha: "+name);}
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                if(material!=null&&original!=null){for(int i=0;i<Names.Length;i++)material.SetFloat(Names[i],original[i]);material.SetColor("_ColorAdjustmentRimColor",oldRim);material.SetColor("_ColorAdjustmentColorBlend",oldBlend);if(!dirty)EditorUtility.ClearDirty(material);}
                if(camera!=null){camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;camera.aspect=aspect;}
                if(viewer!=null){if(selected>=0&&viewer.selectedCharacter!=selected)viewer.SelectCharacter(selected);viewer.SetSpeed(speed);viewer.Seek(time);viewer.SetPaused(paused);if(viewer.document!=null)viewer.document.enabled=ui;}
                ShaderUtil.allowAsyncCompilation=async;report.sceneAfter=SHA(Scene);report.materialAfter=SHA(MaterialPath);
                if(report.sceneBefore!=report.sceneAfter||report.materialBefore!=report.materialAfter){report.passed=false;report.error+=" Disk scene/material changed.";}
                Directory.CreateDirectory(Output);File.WriteAllText(Output+(saved?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnly()}));
            }
        }
        sealed class FieldsOnly:DefaultContractResolver{protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static string SHA(string path){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}

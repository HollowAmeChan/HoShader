using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldEmissionColorSceneChecks
    {
        const string Output="TestResults/EmissionColorTransport",Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string SourceAuditSHA="68443415ad6a7048570a516d65850d9118c1301228afbacc4766b29eec39f816";
        const int Size=768;
        sealed class Actor {public string folder,id,material,renderer;}
        static readonly Actor[] Actors={
            new Actor{folder="Akekuri",id="chr_0019_karin",material="M_actor_karin_cloth_01",renderer="S_actor_karin_cloth_01_lod0"},
            new Actor{folder="Pelica",id="chr_0004_pelica",material="M_actor_pelica_cloth_02",renderer="S_actor_pelica_cloth_02_lod0"}};
        sealed class Delta {public string name;public int pixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-emission-color-scene-v1",error,sceneBefore,sceneAfter,sourceAuditSHA256;
            public string scope="Actual source-emission maps and saved Akekuri/Pelica renderers through current Character Forward at two views each. Source CB color versus prior author-as-HDR color, emission0 independence, exact repeats/restoration and unchanged composite alpha. Transient mode injects source color only; saved mode reads deployed baseline without setting it. No scene/asset save, original camera/deformation/light/fullPS/frame claim.";
            public bool passed,savedMaterials;public int renders;
            public Dictionary<string,int> changedPixels=new Dictionary<string,int>();
            public Dictionary<string,string> materialBefore=new Dictionary<string,string>(),materialAfter=new Dictionary<string,string>();
            public List<Delta> comparisons=new List<Delta>();
        }
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedMaterials=saved};EndfieldViewerController viewer=null;
            bool async=ShaderUtil.allowAsyncCompilation,ui=false,paused=true;int selected=-1;float time=0,speed=1;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require sole original D3D11 Viewer.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path==Scene,"Load canonical Viewer first.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;report.sceneBefore=SHA(Scene);
                report.sourceAuditSHA256=SHA(Output+"/source-audit.json");Need(report.sourceAuditSHA256==SourceAuditSHA,"Frozen source audit changed.");
                var source=JObject.Parse(File.ReadAllText(Output+"/source-audit.json"));Need(source.Value<bool>("passed"),"Source audit failed.");
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
                selected=viewer.selectedCharacter;ui=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){paused=viewer.Controls.paused;time=viewer.NormalizedTime;speed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                foreach(var actor in Actors)
                {
                    string path="Assets/EndfieldLocal/"+actor.folder+"/Materials/"+actor.material+".mat";
                    var material=AssetDatabase.LoadAssetAtPath<Material>(path);Need(material!=null,"Saved material missing: "+path);
                    report.materialBefore[actor.folder]=SHA(path);
                    var facts=((JArray)source["activeCases"]).OfType<JObject>().Where(x=>x.Value<string>("material")==actor.material).ToArray();
                    Need(facts.Length==3&&facts.All(x=>x.Value<bool>("passed")),"Require three exact active capture identities.");
                    Color expected=ColorFrom((JArray)facts[0]["expectedCBRGBA"]);
                    Need(facts.All(x=>ColorFrom((JArray)x["expectedCBRGBA"]).Equals(expected)),"Captured CB colors differ.");
                    string key=actor.folder.ToLowerInvariant();Color author=ColorFrom((JArray)source["materials"][key]["authorRGBA"]);
                    float strength=facts[0].Value<float>("capturedBrightness");
                    Color original=material.GetColor("_EmissionColor");float oldStrength=material.GetFloat("_EmissionStrength");bool dirty=EditorUtility.IsDirty(material);
                    Camera camera=null;Vector3 position=default;Quaternion rotation=default;float fov=0,aspect=0;
                    try
                    {
                        Need(oldStrength==strength&&material.GetFloat("_NativeIllumination")==1,"Active source strength/native flag differs.");
                        Need(material.GetTexture("_EmissionMap")!=null,"Original emission map missing.");
                        if(saved)Need(original.Equals(expected),"Saved source emission RGBA differs.");else material.SetColor("_EmissionColor",expected);
                        int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==actor.id);
                        Need(index>=0&&viewer.SelectCharacter(index),"Character unavailable: "+actor.id);viewer.SetPaused(true);
                        var entry=viewer.Character;camera=entry.controls.previewCamera;
                        position=camera.transform.position;rotation=camera.transform.rotation;fov=camera.fieldOfView;aspect=camera.aspect;
                        var renderer=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name==actor.renderer);
                        Need(renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.sharedMaterials.Length==1&&renderer.sharedMaterials[0]==material,"Actual source renderer/material slot differs.");
                        var whole=new MaterialPropertyBlock();var part=new MaterialPropertyBlock();renderer.GetPropertyBlock(whole);renderer.GetPropertyBlock(part,0);
                        foreach(string field in new[]{"_EmissionColor","_EmissionStrength","_EmissionMap"})Need(!whole.HasProperty(Shader.PropertyToID(field))&&!part.HasProperty(Shader.PropertyToID(field)),"Unexpected material-property override: "+field);
                        Vector3 center;float distance;var mesh=new Mesh();
                        try{renderer.BakeMesh(mesh);mesh.RecalculateBounds();center=renderer.transform.TransformPoint(mesh.bounds.center);distance=Mathf.Max(.4f,renderer.transform.TransformVector(mesh.bounds.extents).magnitude*3.2f);}
                        finally{Object.DestroyImmediate(mesh);}
                        var front=Vector3.ProjectOnPlane(position-entry.root.transform.position,Vector3.up).normalized;Need(front.sqrMagnitude>.5f,"Invalid saved front view.");
                        int changed=0;
                        for(int view=0;view<2;view++)
                        {
                            var direction=Quaternion.AngleAxis(view==0?0:40,Vector3.up)*front;camera.fieldOfView=30;camera.aspect=1;
                            camera.transform.SetPositionAndRotation(center+direction*distance,Quaternion.LookRotation(-direction,Vector3.up));
                            Render(null);var baseline=Render("source");Zero("repeat",baseline,Render(null));
                            material.SetColor("_EmissionColor",author);var previous=Render("prior-author-hdr");
                            var delta=Compare("source color contribution",previous,baseline);changed+=delta.pixels;Need(delta.maxAlpha==0,"Emission color changed composite alpha.");
                            material.SetFloat("_EmissionStrength",0);var disabled=Render(null);
                            material.SetColor("_EmissionColor",expected);Zero("emission0 ignores color",disabled,Render(null));
                            material.SetFloat("_EmissionStrength",strength);Zero("source restored",baseline,Render(null));
                            Color[] Render(string png)
                            {
                                var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                                var image=new Texture2D(Size,Size,TextureFormat.RGBAHalf,false,true);var before=camera.targetTexture;var active=RenderTexture.active;
                                try
                                {
                                    Need(target.Create(),"HDR target failed.");camera.targetTexture=target;camera.Render();report.renders++;
                                    var errors=ShaderUtil.GetShaderMessages(material.shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));
                                    RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Size,Size),0,0);image.Apply();var pixels=image.GetPixels();
                                    Need(pixels.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite scene HDR.");
                                    if(png!=null){var picture=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);try{picture.SetPixels(pixels.Select(x=>new Color(Mathf.LinearToGammaSpace(Mathf.Max(0,x.r)),Mathf.LinearToGammaSpace(Mathf.Max(0,x.g)),Mathf.LinearToGammaSpace(Mathf.Max(0,x.b)),x.a)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+(saved?"saved-":"transient-")+actor.folder+"-view"+view+"-"+png+".png",picture.EncodeToPNG());}finally{Object.DestroyImmediate(picture);}}
                                    return pixels;
                                }
                                finally{camera.targetTexture=before;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                            }
                            Delta Compare(string name,Color[] a,Color[] b)
                            {var d=new Delta{name=actor.folder+" view"+view+" "+name};for(int i=0;i<a.Length;i++){float e=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));if(e>1e-5f)d.pixels++;d.maxRGB=Mathf.Max(d.maxRGB,e);d.maxAlpha=Mathf.Max(d.maxAlpha,Mathf.Abs(a[i].a-b[i].a));}report.comparisons.Add(d);return d;}
                            void Zero(string name,Color[] a,Color[] b){var d=Compare(name,a,b);Need(d.maxRGB==0&&d.maxAlpha==0,"Nonzero repeat/restore/disabled RGB or alpha: "+d.name);}
                        }
                        report.changedPixels[actor.folder]=changed;Need(changed>0,"No current-camera source color contribution: "+actor.folder);
                    }
                    finally
                    {
                        material.SetColor("_EmissionColor",original);material.SetFloat("_EmissionStrength",oldStrength);if(!dirty)EditorUtility.ClearDirty(material);
                        if(camera!=null){camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;camera.aspect=aspect;}
                        report.materialAfter[actor.folder]=SHA(path);Need(report.materialBefore[actor.folder]==report.materialAfter[actor.folder],"Scene check changed material bytes.");
                    }
                }
                Need(report.renders==28,"Unexpected bounded scene render count.");report.passed=true;
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                if(viewer!=null){if(selected>=0&&viewer.selectedCharacter!=selected)viewer.SelectCharacter(selected);viewer.SetSpeed(speed);viewer.Seek(time);viewer.SetPaused(paused);if(viewer.document!=null)viewer.document.enabled=ui;}
                ShaderUtil.allowAsyncCompilation=async;report.sceneAfter=SHA(Scene);if(report.sceneBefore!=report.sceneAfter){report.passed=false;report.error+=" Scene disk bytes changed.";}
                Directory.CreateDirectory(Output);File.WriteAllText(Output+(saved?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnly()}));
            }
        }
        static Color ColorFrom(JArray value){Need(value!=null&&value.Count==4,"Expected source RGBA.");return new Color((float)value[0],(float)value[1],(float)value[2],(float)value[3]);}
        sealed class FieldsOnly:DefaultContractResolver{protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static string SHA(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}

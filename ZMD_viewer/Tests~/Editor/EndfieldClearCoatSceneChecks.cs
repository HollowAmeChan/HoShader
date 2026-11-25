using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldClearCoatSceneChecks
    {
        const string Output="TestResults/YvonneClearCoat",Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string MaterialPath="Assets/EndfieldLocal/Yvonne/Materials/M_actor_yvonne_cloth_03.mat";
        const int Size=768;
        sealed class Delta {public string name;public int pixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-clearcoat-scene-v1",error,sceneBefore,sceneAfter,materialBefore,materialAfter;
            public string scope="Actual saved Yvonne Cloth03/BC7 coat mask/current native light profile in the sole Viewer. Two current views, original/black/white mask and roughness response, exact repeats/restores and unchanged composite alpha. Tests activation/input sensitivity of full Forward, not an isolated original-main-lobe or same-frame image comparison. Saved Viewer still uses its July geometry; the audited October source identity is separate. No source material/scene save or reconfiguration.";
            public bool passed,reopenedSavedScene;public int renders,coatMaskPixels,whiteMaskPixels,smoothnessPixels;
            public List<Delta> comparisons=new List<Delta>();
        }
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool reopened)
        {
            var report=new Report{reopenedSavedScene=reopened};EndfieldViewerController viewer=null;Camera camera=null;Material material=null;Texture mask=null;Texture2D black=null,white=null;
            bool async=ShaderUtil.allowAsyncCompilation,ui=false,paused=true,dirty=false;int selected=-1;float time=0,speed=1,fov=0,aspect=0,smoothness=0;
            Vector3 position=default;Quaternion rotation=default;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Require sole original D3D11 Viewer.");
                Need(UnityEngine.SceneManagement.SceneManager.GetActiveScene().path==Scene,"Load canonical Viewer first.");
                if(reopened)Need(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"Explicitly reopen the clean authored scene first.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;report.sceneBefore=SHA(Scene);report.materialBefore=SHA(MaterialPath);
                material=AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);Need(material!=null&&material.IsKeywordEnabled("_CLEARCOAT")&&material.GetFloat("_NativeIllumination")==1,"Saved active native coat missing.");
                mask=material.GetTexture("_ClearCoatMask");smoothness=material.GetFloat("_ClearCoatSmoothness");dirty=EditorUtility.IsDirty(material);
                Need(mask is Texture2D texture&&texture.format==TextureFormat.BC7&&texture.width==512&&texture.height==512&&texture.mipmapCount==10&&smoothness==.85f,"Original coat mask/smoothness contract differs.");
                black=Constant(Color.black);white=Constant(Color.white);
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Viewer missing.");
                selected=viewer.selectedCharacter;ui=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){paused=viewer.Controls.paused;time=viewer.NormalizedTime;speed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId=="chr_0017_yvonne");Need(index>=0&&viewer.SelectCharacter(index),"Yvonne missing.");viewer.SetPaused(true);
                var actor=viewer.Character;camera=actor.controls.previewCamera;
                position=camera.transform.position;rotation=camera.transform.rotation;fov=camera.fieldOfView;aspect=camera.aspect;
                var renderer=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_yvonne_cloth_03_lod0");
                Need(renderer.enabled&&renderer.gameObject.activeInHierarchy&&renderer.sharedMaterials.Length==1&&renderer.sharedMaterials[0]==material,"Original material slot differs.");
                var whole=new MaterialPropertyBlock();var part=new MaterialPropertyBlock();renderer.GetPropertyBlock(whole);renderer.GetPropertyBlock(part,0);
                foreach(string field in new[]{"_ClearCoatMask","_ClearCoatSmoothness"})Need(!whole.HasProperty(Shader.PropertyToID(field))&&!part.HasProperty(Shader.PropertyToID(field)),"Unexpected coat input override: "+field);
                Vector3 center;float distance;var mesh=new Mesh();
                try{renderer.BakeMesh(mesh);mesh.RecalculateBounds();center=renderer.transform.TransformPoint(mesh.bounds.center);distance=Mathf.Max(.4f,renderer.transform.TransformVector(mesh.bounds.extents).magnitude*3.2f);}
                finally{Object.DestroyImmediate(mesh);}
                Vector3 front=Vector3.ProjectOnPlane(position-actor.root.transform.position,Vector3.up).normalized;Need(front.sqrMagnitude>.5f,"Invalid saved front view.");
                for(int view=0;view<2;view++)
                {
                    var direction=Quaternion.AngleAxis(view==0?0:40,Vector3.up)*front;camera.fieldOfView=30;camera.aspect=1;
                    camera.transform.SetPositionAndRotation(center+direction*distance,Quaternion.LookRotation(-direction,Vector3.up));
                    Render(null);var source=Render("source");Zero("source repeat",source,Render(null));
                    material.SetTexture("_ClearCoatMask",black);var noMask=Render("mask-black");report.coatMaskPixels+=Changed("original versus black mask",noMask,source);
                    material.SetTexture("_ClearCoatMask",white);report.whiteMaskPixels+=Changed("white versus black mask",noMask,Render(null));
                    material.SetTexture("_ClearCoatMask",mask);material.SetFloat("_ClearCoatSmoothness",.5f);report.smoothnessPixels+=Changed("source versus changed smoothness",source,Render(null));
                    material.SetFloat("_ClearCoatSmoothness",smoothness);Zero("all source inputs restored",source,Render(null));
                    Color[] Render(string png)
                    {
                        var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                        var image=new Texture2D(Size,Size,TextureFormat.RGBAHalf,false,true);var before=camera.targetTexture;var active=RenderTexture.active;
                        try
                        {
                            Need(target.Create(),"HDR target failed.");camera.targetTexture=target;camera.Render();report.renders++;
                            var errors=ShaderUtil.GetShaderMessages(material.shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));
                            RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Size,Size),0,0);image.Apply();var pixels=image.GetPixels();Need(pixels.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite scene HDR.");
                            if(png!=null){var picture=new Texture2D(Size,Size,TextureFormat.RGBA32,false,true);try{picture.SetPixels(pixels.Select(x=>new Color(Mathf.LinearToGammaSpace(Mathf.Max(0,x.r)),Mathf.LinearToGammaSpace(Mathf.Max(0,x.g)),Mathf.LinearToGammaSpace(Mathf.Max(0,x.b)),x.a)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/scene-view"+view+"-"+png+".png",picture.EncodeToPNG());}finally{Object.DestroyImmediate(picture);}}
                            return pixels;
                        }
                        finally{camera.targetTexture=before;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                    }
                    Delta Compare(string name,Color[] a,Color[] b){var d=new Delta{name="view"+view+" "+name};for(int i=0;i<a.Length;i++){float e=Mathf.Max(Mathf.Abs(a[i].r-b[i].r),Mathf.Abs(a[i].g-b[i].g),Mathf.Abs(a[i].b-b[i].b));if(e>1e-5f)d.pixels++;d.maxRGB=Mathf.Max(d.maxRGB,e);d.maxAlpha=Mathf.Max(d.maxAlpha,Mathf.Abs(a[i].a-b[i].a));}report.comparisons.Add(d);return d;}
                    int Changed(string name,Color[] a,Color[] b){var d=Compare(name,a,b);Need(d.maxAlpha==0,"Coat changed composite alpha.");return d.pixels;}
                    void Zero(string name,Color[] a,Color[] b){var d=Compare(name,a,b);Need(d.maxRGB==0&&d.maxAlpha==0,"Nonzero repeat/restore RGB or alpha: "+d.name);}
                }
                Need(report.renders==14&&report.coatMaskPixels>0&&report.whiteMaskPixels>0&&report.smoothnessPixels>0,"Saved coat input chain has no actual scene contribution.");report.passed=true;
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                if(material!=null){material.SetTexture("_ClearCoatMask",mask);material.SetFloat("_ClearCoatSmoothness",smoothness);if(!dirty)EditorUtility.ClearDirty(material);}
                if(camera!=null){camera.transform.SetPositionAndRotation(position,rotation);camera.fieldOfView=fov;camera.aspect=aspect;}
                if(viewer!=null){if(selected>=0&&viewer.selectedCharacter!=selected)viewer.SelectCharacter(selected);viewer.SetSpeed(speed);viewer.Seek(time);viewer.SetPaused(paused);if(viewer.document!=null)viewer.document.enabled=ui;}
                if(black!=null)Object.DestroyImmediate(black);if(white!=null)Object.DestroyImmediate(white);ShaderUtil.allowAsyncCompilation=async;
                report.sceneAfter=SHA(Scene);report.materialAfter=SHA(MaterialPath);if(report.sceneBefore!=report.sceneAfter||report.materialBefore!=report.materialAfter){report.passed=false;report.error+=" Scene/material disk bytes changed.";}
                Directory.CreateDirectory(Output);File.WriteAllText(Output+(reopened?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnly()}));
            }
        }
        static Texture2D Constant(Color color){var t=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};t.SetPixel(0,0,color);t.Apply();return t;}
        sealed class FieldsOnly:DefaultContractResolver{protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static string SHA(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidOperationException(message);}
    }
}

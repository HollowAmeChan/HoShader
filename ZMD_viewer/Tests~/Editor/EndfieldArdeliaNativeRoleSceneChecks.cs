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
    public static class EndfieldArdeliaNativeRoleSceneChecks
    {
        const int W=768,H=768;
        const string Output="TestResults/ArdeliaFurSource/RoleReceiver";
        sealed class Delta {public string name;public int pixels,maskPixels;public float maxRGB,maxAlpha;}
        sealed class Report
        {
            public string schema="endfield-ardelia-native-role-scene-v1",error,status;
            public string scope="Sole canonical Viewer D3D11, actual native source74 Role mask and Character Forward. Primary controls disable Native Outline; three extra renders check its successful consumption and failed-product/depth-publication rejection. Same ten source PreGB owner258/mapped normal and final50-54 DSV/copy58; legacy role/HairT/Spot/receiver buffers compared. Original Gather16 and count1 sole-role adapter unchanged. Current Unity skin/noTAA/camera/caster/atlas adapters remain, not captured framebuffer equivalence. Transient Configure only unless checking saved deployment; no save.";
            public bool passed,savedDeployment,oldInputsUnchanged;public int renders,owner258Pixels,roleShadowPixels;
            public List<Delta> comparisons=new List<Delta>();
        }
        sealed class Capture
        {
            internal Color[] hdr;
            internal Dictionary<string,byte[]> buffers=new Dictionary<string,byte[]>();
            internal Dictionary<string,string> shadows=new Dictionary<string,string>();
        }
        public static void RunLoaded()=>Run(false);
        public static void RunSavedLoaded()=>Run(true);
        static void Run(bool saved)
        {
            var report=new Report{savedDeployment=saved};bool oldAsync=ShaderUtil.allowAsyncCompilation;
            EndfieldViewerController viewer=null;Camera camera=null;EndfieldNativeRoleReceiver role=null;
            EndfieldNativePreGB normal=null;EndfieldNativeRimDepth rim=null;EndfieldNativeOpaqueOutline outline=null;
            EndfieldCharacterShadow shadow=null;EndfieldCharacterShadowRendererFeature feature=null;
            int oldIndex=-1,oldMode=0;bool oldUI=false,oldPaused=true,created=false,oldOutline=true,oldRole=true;
            float oldTime=0,oldSpeed=1,oldFov=0,oldAspect=0;Vector3 oldPosition=default;Quaternion oldRotation=default;
            uint[] owners=null;Matrix4x4 oldMap=default;Transform oldSubject=null;
            SkinnedMeshRenderer overrideRenderer=null;MaterialPropertyBlock oldBlock=null;
            try
            {
                Need(Application.isBatchMode&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use sole background D3D11 Viewer.");
                Directory.CreateDirectory(Output);ShaderUtil.allowAsyncCompilation=false;
                viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);Need(viewer!=null,"Load canonical Viewer first.");
                oldIndex=viewer.selectedCharacter;oldUI=viewer.document!=null&&viewer.document.enabled;
                if(viewer.Controls!=null){oldPaused=viewer.Controls.paused;oldTime=viewer.NormalizedTime;oldSpeed=viewer.Controls.playbackSpeed;}
                if(viewer.document!=null)viewer.document.enabled=false;
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==EndfieldArdeliaNativePreGB.CharacterId);
                Need(index>=0&&viewer.SelectCharacter(index),"Ardelia unavailable.");viewer.SetPaused(true);viewer.ResetCamera();
                var entry=viewer.Character;camera=entry.controls.previewCamera;
                oldPosition=camera.transform.position;oldRotation=camera.transform.rotation;oldFov=camera.fieldOfView;oldAspect=camera.aspect;
                var hair=entry.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
                normal=camera.GetComponent<EndfieldNativePreGB>();rim=camera.GetComponent<EndfieldNativeRimDepth>();
                outline=camera.GetComponent<EndfieldNativeOpaqueOutline>();shadow=camera.GetComponent<EndfieldCharacterShadow>();
                Need(normal!=null&&normal.enabled&&rim!=null&&rim.enabled&&outline!=null&&shadow!=null&&shadow.enableRoleShadows,"Saved source producers unavailable.");
                owners=normal.bindings.Select(x=>x.packedOwner).ToArray();oldOutline=outline.enabled;outline.enabled=false;
                Vector3 front=Vector3.ProjectOnPlane(oldPosition-entry.root.transform.position,Vector3.up).normalized;
                camera.fieldOfView=30;camera.transform.SetPositionAndRotation(hair.bounds.center+front*1.2f,Quaternion.LookRotation(-front,Vector3.up));
                role=camera.GetComponent<EndfieldNativeRoleReceiver>();created=role==null;
                Need(saved?!created:created,"Require the intended saved/transient native Role deployment.");
                Capture legacy=null;
                Render(false,false,null);
                feature=Resources.FindObjectsOfTypeAll<EndfieldCharacterShadowRendererFeature>().Single(x=>x.LastExecutedCameraInstanceId==camera.GetInstanceID());
                if(!saved){legacy=Render(true,false,null);role=EndfieldArdeliaNativeRoleReceiver.Configure(entry);}
                oldMode=role.inputsForDiagnostics;oldMap=role.sourceToWorld;oldSubject=role.subject;oldRole=role.enabled;
                Render(false,false,null);
                var source=Render(true,true,saved?"role-saved-source.png":"role-source.png");
                Need(role.LastPublished&&shadow.LastRoleMaskValid,"Native Role did not publish: "+role.LastStatus);report.status=role.LastStatus;
                Need(normal.bindings.All(x=>x.packedOwner==258),"Native owner bindings changed.");
                Need(source.buffers["native-normal-r10"].SequenceEqual(source.buffers["source-role-normal-r10"]),"Role did not receive the actual mapped normal attachment.");
                Need(source.buffers["source-final-depth-r32"].SequenceEqual(source.buffers["source-role-depth-r32"]),"Role did not receive final58 raw depth.");
                byte[] owner=source.buffers["source-role-owner-r10"],coverage=source.buffers["native-coverage-r8"],mask=source.buffers["source-role-mask-rg8"];
                Need(owner.Length==W*H*4&&mask.Length==W*H*2,"Unexpected native owner/mask stride.");
                for(int i=0;i<W*H;i++)
                {
                    uint word=BitConverter.ToUInt32(owner,i*4);Need(word==0||word==258,"Unexpected original source owner word.");
                    if(word==258)report.owner258Pixels++;if(coverage[i]==255)Need(word==258,"Mapped normal pixel has no matching source owner258.");
                    if(mask[i*2+1]!=255)report.roleShadowPixels++;
                }
                Need(report.owner258Pixels>100&&report.roleShadowPixels>0,"No actual source owner/shadow raster contribution.");
                if(legacy!=null)
                {
                    SameOldInputs(legacy,source);Need(legacy.shadows["role-mask"]==source.shadows["geometric-role-mask"],"New native Role changed legacy Role resolve.");
                    Compare("source74 versus old geometry receiver; Outline disabled",legacy,source);
                }
                var repeat=Render(true,true,null);SameOldInputs(source,repeat);SameNative(source,repeat);Zero("source complete HDR repeat",source,repeat);
                role.inputsForDiagnostics=1;var geometry=Render(true,true,null);SameOldInputs(source,geometry);
                Compare("source mapped normal versus geometric normal only",source,geometry);
                role.inputsForDiagnostics=2;var earlyDepth=Render(true,true,null);SameOldInputs(source,earlyDepth);
                Compare("source58 versus source40-49 depth only",source,earlyDepth);role.inputsForDiagnostics=0;
                role.enabled=false;var disabled=Render(true,false,null);Need(!role.LastPublished&&!shadow.LastRoleMaskValid,"Disabled native Role published geometric fallback.");SameOldInputs(source,disabled);
                role.enabled=true;normal.bindings[7].packedOwner=0;var wrongOwner=Render(true,false,null);Need(!role.LastPublished,"Wrong owner accepted.");Zero("wrong owner rejects rather than geometric fallback",disabled,wrongOwner);SameOldInputs(source,wrongOwner);normal.bindings[7].packedOwner=258;
                role.sourceToWorld=Matrix4x4.Translate(new Vector3(.25f,0,0))*oldMap;var wrongMap=Render(true,false,null);Need(!role.LastPublished,"Wrong role map accepted.");Zero("wrong map rejects rather than geometric fallback",disabled,wrongMap);SameOldInputs(source,wrongMap);role.sourceToWorld=oldMap;
                role.subject=entry.root.transform.GetChild(0);var wrongSubject=Render(true,false,null);Need(!role.LastPublished,"Wrong subject accepted.");Zero("wrong subject rejects rather than geometric fallback",disabled,wrongSubject);role.subject=oldSubject;
                overrideRenderer=normal.bindings[7].renderer;oldBlock=new MaterialPropertyBlock();overrideRenderer.GetPropertyBlock(oldBlock);
                var wrongBlock=new MaterialPropertyBlock();overrideRenderer.GetPropertyBlock(wrongBlock);wrongBlock.SetInteger("_EndfieldNativePreGBOwnerPacked",0);overrideRenderer.SetPropertyBlock(wrongBlock);
                var wrongOverride=Render(true,false,null,true);Need(!role.LastPublished,"Wrong renderer owner override accepted.");SameOldShadows(source,wrongOverride);overrideRenderer.SetPropertyBlock(oldBlock);oldBlock=null;
                var restored=Render(true,true,null);SameOldInputs(source,restored);SameNative(source,restored);Zero("all native Role inputs restored",source,restored);
                outline.enabled=true;var outlineOn=Render(true,true,null);
                Need(outline.LastExecutedDrawCount==1,"Native Outline did not consume the completed source74 Role product: "+outline.LastStatus);
                Need(Compare("native Outline consumes completed source74 Role mask",source,outlineOn).pixels>0,"Native Outline had no actual contribution.");
                role.enabled=false;var rejectedOutline=Render(true,false,null);
                Need(outline.LastExecutedDrawCount==0,"Native Outline accepted incomplete source74 Role product.");
                outline.enabled=false;var explicitlyOff=Render(true,false,null);
                Zero("incomplete source74 Role rejects Outline without geometric fallback",rejectedOutline,explicitlyOff);
                role.enabled=true;
                report.oldInputsUnchanged=report.passed=true;
                Debug.Log("ZMD_ARDELIA_NATIVE_ROLE_SCENE_PASS renders="+report.renders+" owner="+report.owner258Pixels+" roleG="+report.roleShadowPixels);

                Capture Render(bool buffers,bool native,string png,bool skipPreGB=false)
                {
                    var capture=new Capture();var errors=new List<string>();int frame=Time.frameCount;int expectedShadow=0;
                    if(buffers)
                    {
                        if(!skipPreGB)normal.RequestReadback(value=>{if(!string.IsNullOrEmpty(value.error))errors.Add(value.error);else capture.buffers.Add(value.label,value.data);});
                        if(native)rim.RequestReadback(value=>{if(!string.IsNullOrEmpty(value.error))errors.Add(value.error);else capture.buffers.Add(value.label,value.bytes);});
                        if(feature!=null)feature.RequestDebugReadbacks(camera.GetInstanceID(),value=>
                        {
                            if(!string.IsNullOrEmpty(value.error)||value.cameraInstanceId!=camera.GetInstanceID()||value.frame!=frame)errors.Add("Shadow callback: "+value.error);
                            else{capture.shadows.Add(value.label,Hash(value.data));if(value.label=="role-mask")capture.buffers.Add("debug-role-rgba8",value.data);expectedShadow=value.expectedReadbacks;}
                        });
                        if(native)role.RequestInputReadbacks(value=>
                        {if(!string.IsNullOrEmpty(value.error)||value.camera!=camera.GetInstanceID()||value.frame!=frame||value.width!=W||value.height!=H)errors.Add("Native Role: "+value.error);else capture.buffers.Add(value.label,value.bytes);});
                    }
                    var target=new RenderTexture(W,H,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear){antiAliasing=1};
                    var image=new Texture2D(W,H,TextureFormat.RGBAHalf,false,true);var oldTarget=camera.targetTexture;var active=RenderTexture.active;
                    try
                    {
                        Need(target.Create(),"HDR target allocation failed.");camera.targetTexture=target;camera.Render();report.renders++;
                        var shaderErrors=ShaderUtil.GetShaderMessages(hair.sharedMaterials[0].shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(shaderErrors.Length==0,string.Join("\n",shaderErrors.Select(x=>x.message)));
                        AsyncGPUReadback.WaitAllRequests();Need(errors.Count==0,string.Join("\n",errors));
                        if(buffers)Need(capture.shadows.Count==expectedShadow&&expectedShadow>0,"Shadow readback incomplete.");
                        if(native)
                        {
                            Need(role.LastPublished,"Source74 did not publish: "+role.LastStatus);
                            byte[] rg=capture.buffers["source-role-mask-rg8"],rgba=capture.buffers["debug-role-rgba8"];
                            for(int i=0;i<W*H;i++)Need(rg[2*i]==rgba[4*i]&&rg[2*i+1]==rgba[4*i+1],"Native Role output differs from actual published mask.");
                        }
                        RenderTexture.active=target;image.ReadPixels(new Rect(0,0,W,H),0,0);image.Apply();capture.hdr=image.GetPixels();
                        Need(capture.hdr.All(x=>float.IsFinite(x.r)&&float.IsFinite(x.g)&&float.IsFinite(x.b)&&float.IsFinite(x.a)),"Nonfinite native HDR.");
                        if(png!=null){var picture=new Texture2D(W,H,TextureFormat.RGB24,false,false);try{picture.SetPixels(capture.hdr.Select(x=>new Color(Mathf.LinearToGammaSpace(x.r),Mathf.LinearToGammaSpace(x.g),Mathf.LinearToGammaSpace(x.b),1)).ToArray());picture.Apply();File.WriteAllBytes(Output+"/"+png,picture.EncodeToPNG());}finally{Object.DestroyImmediate(picture);}}
                        return capture;
                    }
                    finally{camera.targetTexture=oldTarget;RenderTexture.active=active;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
                }
                Delta Compare(string name,Capture a,Capture b)
                {
                    var delta=new Delta{name=name};
                    for(int i=0;i<a.hdr.Length;i++){float d=Mathf.Max(Mathf.Abs(a.hdr[i].r-b.hdr[i].r),Mathf.Abs(a.hdr[i].g-b.hdr[i].g),Mathf.Abs(a.hdr[i].b-b.hdr[i].b));if(d>1e-5f)delta.pixels++;delta.maxRGB=Mathf.Max(delta.maxRGB,d);delta.maxAlpha=Mathf.Max(delta.maxAlpha,Mathf.Abs(a.hdr[i].a-b.hdr[i].a));}
                    if(a.buffers.TryGetValue("debug-role-rgba8",out var am)&&b.buffers.TryGetValue("debug-role-rgba8",out var bm))for(int i=0;i<W*H;i++)if(am[4*i]!=bm[4*i]||am[4*i+1]!=bm[4*i+1])delta.maskPixels++;
                    report.comparisons.Add(delta);return delta;
                }
                void Zero(string name,Capture a,Capture b){var d=Compare(name,a,b);Need(d.maxRGB==0&&d.maxAlpha==0&&d.maskPixels==0,"Nonzero reject/repeat control: "+name);}
            }
            catch(Exception error){report.error=error.ToString();Debug.LogException(error);throw;}
            finally
            {
                if(overrideRenderer!=null&&oldBlock!=null)overrideRenderer.SetPropertyBlock(oldBlock);
                if(normal!=null&&owners!=null)for(int i=0;i<owners.Length;i++)normal.bindings[i].packedOwner=owners[i];
                if(role!=null){if(created)Object.DestroyImmediate(role);else{role.enabled=oldRole;role.sourceToWorld=oldMap;role.subject=oldSubject;role.inputsForDiagnostics=oldMode;}}
                if(outline!=null)outline.enabled=oldOutline;
                if(camera!=null){camera.transform.SetPositionAndRotation(oldPosition,oldRotation);camera.fieldOfView=oldFov;camera.aspect=oldAspect;}
                if(viewer!=null){if(oldIndex>=0&&viewer.selectedCharacter!=oldIndex)viewer.SelectCharacter(oldIndex);viewer.SetSpeed(oldSpeed);viewer.Seek(oldTime);viewer.SetPaused(oldPaused);if(viewer.document!=null)viewer.document.enabled=oldUI;}
                ShaderUtil.allowAsyncCompilation=oldAsync;Directory.CreateDirectory(Output);File.WriteAllText(Output+(saved?"/scene-saved-reopen-gpu.json":"/scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()}));
            }
        }
        static void SameOldShadows(Capture a,Capture b)
        {foreach(var p in a.shadows)if(p.Key!="role-mask"&&p.Key!="geometric-role-mask")Need(b.shadows.TryGetValue(p.Key,out var value)&&value==p.Value,"Changed independent shadow input/output "+p.Key);}
        static void SameOldInputs(Capture a,Capture b)
        {SameOldShadows(a,b);foreach(string label in new[]{"native-normal-r10","native-coverage-r8","native-selected-depth-r32","geometric-normal-r10","geometric-depth-r32"})Need(a.buffers[label].SequenceEqual(b.buffers[label]),"Changed old receiver product "+label);}
        static void SameNative(Capture a,Capture b)
        {foreach(string label in new[]{"source-role-normal-r10","source-role-owner-r10","source-role-depth-r32","source-role-mask-rg8","source-final-depth-r32"})Need(a.buffers[label].SequenceEqual(b.buffers[label]),"Changed native repeat/restoration "+label);}
        static string Hash(byte[] raw){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","").ToLowerInvariant();}
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
        static void Need(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}

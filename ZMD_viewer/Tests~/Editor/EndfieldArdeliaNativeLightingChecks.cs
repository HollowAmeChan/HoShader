using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Universal;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Actual-scene consumers of explicitly installed Ardelia inputs; never creates a substitute profile.</summary>
    public static class EndfieldArdeliaNativeLightingChecks
    {
        const string ScenePath="Assets/EndfieldPreview/EndministratorPreview.unity";
        const string Character="chr_0025_ardelia";
        const string Output="TestResults/ArdeliaFurSource";
        const int Width=960,Height=720;
        const float SourceTime=390.3583984375f;
        // Source Forward105 HairT01 and111 Hair02 both use the geometric atlas
        // route. Hair02 also alpha-tests; its name does not make it opaque.
        const int TransparentHairReceivers=2;

        [Serializable] sealed class MaterialRow
        {public string renderer,material;public int slot;public float family,nativeIllumination;public bool selectedByIlluminationPublisher,selectedByPunctualPublisher;}
        [Serializable] sealed class PublicationRow
        {
            public string renderer,level;public Vector4 illuminationState,punctualState,actorSampling,profileSampling,actorTime;
            public bool actorOverrideRequired;public int checkedCpVectors,checkedLightRecords;public float maximumTransportError;
        }
        [Serializable] sealed class LightRow
        {
            public int index;public string sourceId,kind,nprKind;public bool enabled,requiresShadow;public int visibilitySlice;
            public Vector3 sourcePosition,previewPosition,sourceForward,previewForward,publishedRGB;public float range;public Vector4 npr;
        }
        [Serializable] sealed class Comparison
        {
            public string view,control,baselinePng,controlPng;public bool initialization,repeat;
            public int changedPixels,changedPixelsAboveMicro;public float maxHDRDelta,meanAbsoluteHDRDelta,maxAlphaDelta;
        }
        [Serializable] sealed class FrameRow
        {public float phase;public string renderer,level,kind,bone;public float maxMatrixError;public bool enabled;}
        [Serializable] sealed class ViewRow
        {
            public string name;public Vector3 cameraPosition;public Quaternion cameraRotation;public float fieldOfView,aspect;
            public string shadowStatus;public bool roleValid,punctualValid;public int roleCasterDraws,punctualCasterDraws,punctualResolvedLights,hairTReceiverDraws;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-ardelia-native-lighting-scene-v1",utc,unity,graphicsApi,error;
            public string scope="Actual canonical Viewer scene with explicitly installed captured CP0-16, native scene-light constants, eight decoded punctual records, BC6H cubemap, source surface bias and fixed capture2 VFX time. Native-versus-generic control replaces only participating _NativeIllumination=1 materials with transient flag-zero clones and remaps both shadow exclusion lists. CP main-off zeros CP0.y and CP13.w, preserving ambient/tint/secondary terms; cubemap-off removes only the declared cube; punctual-off preserves all eight records/geometry/shadow identities and zeros only their published RGB. It does not disable independent Fog alpha. Shell-only Fur/Dye/Noise/normal/VFX controls retain captured lighting and shadow caster membership. Role13/current-actor Spot10, Role/Spot disable and Fur black/white controls are checked; one original external Spot instance is omitted, so original Spot atlas parity remains partial. First submits are archived; pre-control and post-control warmed HDR repeats must be exact. Captured-sequence enumeration, current Unity skinning/camera and declared shadow inputs are not original tiled cluster, whole-actor or same-frame final pixel parity. Materials outside the selected source-identified set are explicitly listed and are not promoted by this test.";
            public string frameFollowingScope="Existing Unity motion is scrubbed at 0/.25/.73 solely to prove nine source-identified Skin and two Hair input frames follow their assigned bones through the independently specified C=diag(-1,1,-1) basis, including existing index MPBs; this does not validate source animation decoding or pose parity. Three withheld Cloth frames remain disabled under original CP8.rgb=0. Original phase is restored before render comparisons.";
            public bool passed,shaderErrorsCheckedAfterEveryDraw=true,wholeActorNativeLightingClaim=false;
            public int draws,materialCount,nativeMaterialCount,publicationAssertions;
            public string illuminationProfile,sourceEvidence,sceneEvidence,punctualEvidence,orderEvidence,cubemap,cubemapEvidence,publicationStatus,punctualStatus;
            public int cubeWidth,cubeMips;public string cubeFormat;
            public Matrix4x4 sourceToPreview;
            public Vector4[] sourceCharacterParams;
            public Vector4 directionalDirection,directionalColor,directionalCustomData1,directionalCustomData2,exposure,environment;
            public float directionalShadowStrength;public bool nativeForcedSceneShadow,unshadowedRimPreviewAdapter;
            public List<MaterialRow> materials=new List<MaterialRow>();
            public List<PublicationRow> publications=new List<PublicationRow>();
            public List<LightRow> lights=new List<LightRow>();
            public List<ViewRow> views=new List<ViewRow>();
            public List<Comparison> comparisons=new List<Comparison>();
            public List<FrameRow> frames=new List<FrameRow>();
        }

        /// <summary>Standalone check of an already saved configured scene. Does not install or save assets.</summary>
        public static void RunBatch()
        {
            int exit=1;
            try
            {
                EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                var viewer=Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
                Need(viewer!=null,"The original scene has no Viewer controller.");
                int index=Array.FindIndex(viewer.characters,entry=>entry?.definition?.characterId==Character);
                Need(index>=0&&viewer.SelectCharacter(index),"Select the saved configured Ardelia actor.");
                RunConfiguredScene(viewer);exit=0;
            }
            catch(Exception error){Debug.LogException(error);}
            if(Application.isBatchMode)EditorApplication.Exit(exit);
        }

        /// <summary>Checks the current actor after the caller installs/saves its exact inputs. No OpenScene or EditorExit.</summary>
        public static void RunConfiguredScene(EndfieldViewerController viewer)
        {
            var report=new Report{utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            bool oldAsync=ShaderUtil.allowAsyncCompilation;
            Directory.CreateDirectory(Output);
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use only the original Viewer on D3D11.");
                Need(viewer?.Character?.definition?.characterId==Character,"The caller must select configured Ardelia in the current scene.");
                Need(viewer.gameObject.scene.path==ScenePath,"Do not validate a copied scene or project.");
                ShaderUtil.allowAsyncCompilation=false;
                Run(viewer,report);report.passed=true;
                Debug.Log("ZMD_ARDELIA_NATIVE_LIGHTING_PASS draws="+report.draws+" nativeMaterials="+report.nativeMaterialCount);
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;
                File.WriteAllText(Path.Combine(Output,"actual-scene-native-lighting-gpu.json"),JsonUtility.ToJson(report,true));
            }
        }

        static void Run(EndfieldViewerController viewer,Report report)
        {
            var actor=viewer.Character;var camera=actor.controls.previewCamera;
            var cameraState=new CameraState(camera);
            bool paused=actor.controls.paused,showControls=actor.controls.showControls,interfaceVisible=viewer.interfaceVisible;
            bool documentEnabled=viewer.document!=null&&viewer.document.enabled;
            var renderers=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var fur=renderers.Single(renderer=>renderer.name=="S_actor_ardelia_fur_01_lod0");
            var saved=renderers.ToDictionary(renderer=>renderer,renderer=>renderer.sharedMaterials);
            var illumination=actor.root.GetComponent<EndfieldIlluminationPublisher>();
            var punctual=actor.root.GetComponent<EndfieldPunctualPublisher>();
            var surface=actor.root.GetComponent<EndfieldSurfaceInputsPublisher>();
            var shadow=camera.GetComponent<EndfieldCharacterShadow>();
            Need(illumination!=null&&illumination.enabled&&illumination.profile!=null,"Install Ardelia's own captured illumination before this check.");
            Need(punctual!=null&&punctual.enabled&&surface!=null&&surface.enabled,"The captured punctual and independent surface publishers are required.");
            Need(shadow!=null&&shadow.enabled&&shadow.enableRoleShadows&&shadow.enablePunctualShadows,"Install the explicit Ardelia current-actor Role/Spot producer before this check.");
            var originalProfile=illumination.profile;bool punctualEnabled=punctual.enabled;
            var originalLights=punctual.lights;var mutedLights=originalLights.Select(CloneMutedLight).ToArray();
            var excluded=shadow.excludedCasterMaterials;var punctualExcluded=shadow.punctualExcludedCasterMaterials;
            bool roleEnabled=shadow.enableRoleShadows,spotEnabled=shadow.enablePunctualShadows;int roleFilter=shadow.furRoleFilterForDiagnostics;
            var clones=new List<Object>();
            try
            {
                viewer.SetPaused(true);actor.controls.showControls=false;viewer.SetInterfaceVisible(false);if(viewer.document!=null)viewer.document.enabled=false;
                ValidateSourceConfiguration(renderers,saved,fur,illumination,punctual,surface,report);
                CheckFrameFollowing(viewer,renderers,illumination,punctual,surface,report);
                var nativeMaterials=report.materials.Where(row=>row.nativeIllumination>.5f).Select(row=>row.material).ToHashSet();
                var generic=saved.Values.SelectMany(value=>value).Where(material=>material!=null&&material.HasProperty("_NativeIllumination")
                    &&material.GetFloat("_NativeIllumination")>.5f).Distinct().ToDictionary(material=>material,material=>
                    {
                        var clone=new Material(material){name=material.name+" native-light-off control",hideFlags=HideFlags.HideAndDontSave};
                        clone.SetFloat("_NativeIllumination",0);clones.Add(clone);return clone;
                    });
                Need(generic.Count==nativeMaterials.Count,"Native material names must be unique and identify the exact controlled set.");
                var mainOff=Object.Instantiate(originalProfile);mainOff.hideFlags=HideFlags.HideAndDontSave;clones.Add(mainOff);
                Vector4 cp0=mainOff.characterParams[0],cp13=mainOff.characterParams[13];cp0.y=0;cp13.w=0;
                mainOff.characterParams[0]=cp0;mainOff.characterParams[13]=cp13;
                var cubeOff=Object.Instantiate(originalProfile);cubeOff.hideFlags=HideFlags.HideAndDontSave;cubeOff.characterCubemap=null;clones.Add(cubeOff);
                string[] featureNames={"fur-off","dye-off","noise-off","normal-off","vfx-off"};
                Material shell=saved[fur][1];
                var featureControls=featureNames.Select(name=>
                {
                    var clone=new Material(shell){name="Ardelia captured-light "+name,hideFlags=HideFlags.HideAndDontSave};clones.Add(clone);
                    switch(name)
                    {
                        case "fur-off":clone.DisableKeyword("_CHARACTER_FUR");clone.SetFloat("_UseCharacterFur",0);break;
                        case "dye-off":clone.DisableKeyword("_CHARACTER_FUR_DYE");clone.SetFloat("_FurDyeEnable",0);break;
                        case "noise-off":clone.SetFloat("_FurNoise",0);break;
                        case "normal-off":clone.SetFloat("_UseBumpMap",0);break;
                        case "vfx-off":clone.DisableKeyword("_CHARACTER_VFX_SPECIAL");clone.SetFloat("_EnableCharacterVFX",0);break;
                    }
                    return clone;
                }).ToArray();
                foreach(var material in generic.Values.Concat(featureControls).Concat(new[]{shell}))
                {int pass=material.FindPass("ForwardLit");Need(pass>=0,"ForwardLit pass missing.");ShaderUtil.CompilePass(material,pass,true);CheckShaderErrors(material.shader);}

                Apply();ValidatePublications(illumination,punctual,surface,camera,report);
                Bounds bounds=CarrierBounds(fur);
                Vector3 front=Vector3.ProjectOnPlane(camera.transform.position-actor.root.transform.position,Vector3.up).normalized;
                Need(front.sqrMagnitude>.5f,"The configured camera has no usable horizontal front.");Vector3 side=Vector3.Cross(Vector3.up,front).normalized;
                View("native-fullbody-saved-camera");
                Closeup(front+.12f*Vector3.up);View("native-fur-front-closeup");
                Closeup(side+.15f*front+.12f*Vector3.up);View("native-fur-side-closeup");
                Need(report.comparisons.Where(row=>row.repeat).All(row=>row.maxHDRDelta==0&&row.maxAlphaDelta==0),
                    "Captured-light controls did not restore exact warmed HDR output.");
                foreach(string control in new[]{"native-light-off","cp-main-off","cube-off","punctual-off","shadow-role-off","shadow-spot-off","fur-role-black-white"})
                    Need(report.comparisons.Where(row=>row.control==control).Sum(row=>row.changedPixels)>0,
                        "The actual image did not consume "+control+" across any view. Inspect the source gates and producers before claiming native-light closure.");
                Need(report.comparisons.Where(row=>row.control=="fur-off").Sum(row=>row.changedPixels)>100,"Source-lit Fur did not produce visible coverage/lighting changes.");
                Apply();ValidatePublications(illumination,punctual,surface,camera,report);
                Need(shell.GetFloat("_NativeIllumination")==1&&shell.GetFloat("_FurNoise")==1&&shell.GetFloat("_UseBumpMap")==1
                    &&shell.IsKeywordEnabled("_CHARACTER_FUR")&&shell.IsKeywordEnabled("_CHARACTER_FUR_DYE")&&shell.IsKeywordEnabled("_CHARACTER_VFX_SPECIAL"),
                    "A diagnostic control mutated the source-mapped shell material.");

                void Apply(){surface.Apply();illumination.Apply(camera);punctual.Apply(camera);}
                void RestoreSources()
                {
                    foreach(var pair in saved)pair.Key.sharedMaterials=pair.Value;illumination.profile=originalProfile;punctual.lights=originalLights;punctual.enabled=punctualEnabled;
                    shadow.excludedCasterMaterials=excluded;shadow.punctualExcludedCasterMaterials=punctualExcluded;
                    shadow.enableRoleShadows=roleEnabled;shadow.enablePunctualShadows=spotEnabled;shadow.furRoleFilterForDiagnostics=0;Apply();
                }
                void Closeup(Vector3 direction)
                {
                    camera.fieldOfView=30;float distance=Mathf.Max(.45f,(bounds.extents.magnitude+.08f)/Mathf.Tan(15*Mathf.Deg2Rad)
                        /Mathf.Min(1,Mathf.Max(.1f,camera.aspect)));Vector3 position=bounds.center+direction.normalized*distance;
                    camera.transform.SetPositionAndRotation(position,Quaternion.LookRotation(bounds.center-position,Vector3.up));
                }
                void View(string view)
                {
                    RestoreSources();report.views.Add(new ViewRow{name=view,cameraPosition=camera.transform.position,cameraRotation=camera.transform.rotation,
                        fieldOfView=camera.fieldOfView,aspect=camera.aspect});
                    string initial=view+"-initial-submit.png",beauty=view+"-beauty.png",pre=view+"-pre-control-repeat.png";
                    Color[] cold=Render(camera,initial,report),baseline=Render(camera,beauty,report);
                    CheckShadowCounts(true,true);var viewRow=report.views.Last();
                    if(shadow!=null)
                    {
                        viewRow.shadowStatus=shadow.LastStatus;viewRow.roleValid=shadow.LastRoleMaskValid;viewRow.punctualValid=shadow.LastPunctualVisibilityValid;
                        viewRow.roleCasterDraws=shadow.LastRoleCasterDrawCount;viewRow.punctualCasterDraws=shadow.LastPunctualCasterDrawCount;
                        viewRow.punctualResolvedLights=shadow.LastResolvedLights;viewRow.hairTReceiverDraws=shadow.LastHairTReceiverDrawCount;
                    }
                    Compare(cold,baseline,view,"initialization",initial,beauty,true,false,report);
                    Compare(baseline,Render(camera,pre,report),view,"pre-control-repeat",beauty,pre,false,true,report);
                    Need(report.comparisons.Last().maxHDRDelta==0&&report.comparisons.Last().maxAlphaDelta==0,
                        "The source-lit camera must stabilize before material or light controls.");
                    using(new ShadowMapMaterialReferenceScope(shadow,generic))
                    {
                        foreach(var renderer in renderers)renderer.sharedMaterials=saved[renderer].Select(material=>material!=null&&generic.TryGetValue(material,out var replacement)?replacement:material).ToArray();
                        Apply();Read("native-light-off");
                    }
                    RestoreSources();
                    illumination.profile=mainOff;Apply();Read("cp-main-off");RestoreSources();
                    illumination.profile=cubeOff;Apply();Read("cube-off");RestoreSources();
                    punctual.lights=mutedLights;Apply();Need(punctual.LastPublishedCount==8,"RGB-zero control must retain all eight source light records and shadow identities.");Read("punctual-off");RestoreSources();
                    for(int i=0;i<featureNames.Length;i++)
                    {
                        using(new ShadowMapMaterialReferenceScope(shadow,new Dictionary<Material,Material>{{shell,featureControls[i]}}))
                        {fur.sharedMaterials=new[]{saved[fur][0],featureControls[i]};Apply();Read(featureNames[i]);}
                        RestoreSources();
                    }
                    shadow.enableRoleShadows=false;Read("shadow-role-off",false,true);RestoreSources();
                    shadow.enablePunctualShadows=false;Read("shadow-spot-off",true,false);RestoreSources();
                    shadow.furRoleFilterForDiagnostics=2;Color[] black=Read("fur-role-black");
                    shadow.furRoleFilterForDiagnostics=3;Color[] white=Read("fur-role-white");
                    Compare(black,white,view,"fur-role-black-white",view+"-fur-role-black.png",view+"-fur-role-white.png",false,false,report);RestoreSources();
                    string repeat=view+"-beauty-repeat.png";Compare(baseline,Render(camera,repeat,report),view,"beauty-repeat",beauty,repeat,false,true,report);
                    CheckShadowCounts(true,true);
                    Color[] Read(string control,bool role=true,bool spot=true)
                    {string png=view+"-"+control+".png";Color[] values=Render(camera,png,report);CheckShadowCounts(role,spot);Compare(baseline,values,view,control,beauty,png,false,false,report);return values;}
                }
                void CheckShadowCounts(bool role,bool spot)
                {
                    Need(shadow.LastRoleMaskValid==role&&shadow.LastRoleCasterDrawCount==(role?13:0)
                        &&shadow.LastPunctualVisibilityValid&&shadow.LastPunctualCasterDrawCount==(spot?10:0)
                        &&shadow.LastResolvedLights==(spot?1:0)&&shadow.LastHairTReceiverDrawCount==(role?TransparentHairReceivers:0),
                        "Source-identified caster membership/validity changed: Role="+shadow.LastRoleCasterDrawCount+" Spot="+shadow.LastPunctualCasterDrawCount
                        +" lights="+shadow.LastResolvedLights+" HairT="+shadow.LastHairTReceiverDrawCount+" "+shadow.LastStatus);
                }
            }
            finally
            {
                foreach(var pair in saved)pair.Key.sharedMaterials=pair.Value;
                illumination.profile=originalProfile;punctual.lights=originalLights;punctual.enabled=punctualEnabled;
                shadow.excludedCasterMaterials=excluded;shadow.punctualExcludedCasterMaterials=punctualExcluded;
                shadow.enableRoleShadows=roleEnabled;shadow.enablePunctualShadows=spotEnabled;shadow.furRoleFilterForDiagnostics=roleFilter;
                surface.Apply();illumination.Apply(camera);punctual.Apply(camera);
                cameraState.Restore();viewer.SetPaused(paused);actor.controls.showControls=showControls;viewer.SetInterfaceVisible(interfaceVisible);
                if(viewer.document!=null)viewer.document.enabled=documentEnabled;
                foreach(var clone in clones)Object.DestroyImmediate(clone);
            }
        }

        static void CheckFrameFollowing(EndfieldViewerController viewer,SkinnedMeshRenderer[] renderers,EndfieldIlluminationPublisher illumination,
            EndfieldPunctualPublisher punctual,EndfieldSurfaceInputsPublisher surface,Report report)
        {
            var actor=viewer.Character;float originalTime=viewer.NormalizedTime;int originalMotion=viewer.SelectedMotion;
            Matrix4x4 basis=Matrix4x4.Scale(new Vector3(-1,1,-1));
            var skin=actor.root.GetComponentsInChildren<EndfieldSkinReferenceFrame>(true).Where(frame=>frame.isActiveAndEnabled).ToArray();
            var hair=actor.root.GetComponentsInChildren<EndfieldHairReferenceFrame>(true).Where(frame=>frame.isActiveAndEnabled).ToArray();
            string[] verified={"body_01","brow_01","face_01","iris_01","hair_01","hair_02","cloth_02","cloth_03","fur_01"};
            string[] withheld={"cloth_01","cloth_05","cloth_06"};
            string Name(string part)=>"S_actor_ardelia_"+part+"_lod0";
            Need(skin.Length==9&&hair.Length==2&&skin.Select(frame=>frame.GetComponent<SkinnedMeshRenderer>()?.name).OrderBy(name=>name)
                .SequenceEqual(verified.Select(Name).OrderBy(name=>name)),"The current actor must have exactly nine source-identified Skin input frames and two Hair input frames.");
            foreach(var frame in skin)
            {
                Need(frame.referenceFrame!=null&&frame.evidenceKind==EndfieldSkinReferenceFrame.FrameEvidence.SourceIdentified&&!string.IsNullOrWhiteSpace(frame.sourceEvidence)
                    &&frame.targetRenderers?.Length==1&&frame.targetRenderers[0]==frame.GetComponent<SkinnedMeshRenderer>(),"A Skin input frame is not tied to its explicit source-identified renderer/bone.");
                for(int i=0;i<16;i++)Need(frame.nativeToReference[i]==basis[i],"Skin frame basis must remain C=diag(-1,1,-1).");
            }
            foreach(var frame in hair)
            {
                Need(frame.referenceFrame!=null&&!string.IsNullOrWhiteSpace(frame.sourceEvidence)&&frame.targetRenderers?.Length==1
                    &&frame.targetRenderers[0]==frame.GetComponent<SkinnedMeshRenderer>()
                    &&new[]{Name("hair_01"),Name("hair_02")}.Contains(frame.targetRenderers[0].name),"Hair input frame identity/evidence differs from the two installed source renderers.");
                for(int i=0;i<16;i++)Need(frame.nativeToReference[i]==basis[i],"Hair frame basis must remain C=diag(-1,1,-1).");
            }
            var face=skin.Single(frame=>frame.GetComponent<SkinnedMeshRenderer>().name==Name("face_01"));
            Need(illumination.verifiedPaletteOrigin==face.referenceFrame&&illumination.verifiedPaletteOriginLocalOffset==Vector3.zero,
                "The illumination origin must use the same source-identified Face Head_Local transform, with no guessed offset.");
            Need(illumination.profile.characterParams[8].x==0&&illumination.profile.characterParams[8].y==0&&illumination.profile.characterParams[8].z==0,
                "Withheld Cloth frames are permitted only while their sole source frame consumer CP8.rgb is zero.");
            foreach(var renderer in renderers.Where(renderer=>new[]{Name("eyeshadow_01"),Name("hairshadow_01"),Name("vfxpart_01")}.Contains(renderer.name)))
                Need(!illumination.targetRenderers.Contains(renderer)&&!punctual.targetRenderers.Contains(renderer),"Overlay/independent FX renderer entered a source surface light publisher: "+renderer.name);
            try
            {
                foreach(float phase in new[]{0f,.25f,.73f})
                {
                    viewer.Seek(phase);Apply();
                    foreach(var frame in skin)CheckFrame(frame.targetRenderers[0],frame.referenceFrame.localToWorldMatrix*basis,"Skin",frame.referenceFrame.name,phase);
                    foreach(var frame in hair)CheckFrame(frame.targetRenderers[0],frame.referenceFrame.localToWorldMatrix*basis,"Hair",frame.referenceFrame.name,phase);
                    foreach(string part in withheld)
                    {
                        var renderer=renderers.Single(value=>value.name==Name(part));var component=renderer.GetComponent<EndfieldSkinReferenceFrame>();
                        Need(component==null||!component.enabled,"An unverified Cloth reference frame was enabled: "+renderer.name);
                        foreach(var value in Blocks(renderer))
                        {
                            Need(value.block.GetFloat("_SkinNativeReferenceFrameEnabled")==0,"A withheld Cloth frame remained published at "+renderer.name+"/"+value.level);
                            report.frames.Add(new FrameRow{phase=phase,renderer=renderer.name,level=value.level,kind="WithheldCloth",enabled=false});
                        }
                    }
                    Vector4 origin=face.referenceFrame.position;origin.w=0;
                    foreach(var renderer in illumination.targetRenderers)foreach(var value in Blocks(renderer))
                    {
                        Need((value.block.GetVector("_EndfieldIlluminationPaletteOrigin")-origin).sqrMagnitude<1e-10f,
                            "The current Face-derived illumination origin is stale at "+renderer.name+"/"+value.level);
                        if(surface.targetRenderers.Contains(renderer))Need(value.block.GetVector(EndfieldExternalInputs.ActorSurfaceSampling)==new Vector4(1,-1,0,0)
                            &&value.block.GetVector(EndfieldExternalInputs.ActorVfxTime)==new Vector4(1,SourceTime,0,0),"Following frames overwrote independent surface inputs.");
                    }
                }
            }
            finally
            {
                if(viewer.SelectedMotion!=originalMotion&&originalMotion>=0)viewer.PlayMotion(originalMotion);
                viewer.Seek(originalTime);Apply();
            }
            void Apply(){foreach(var frame in skin)frame.Apply();foreach(var frame in hair)frame.Apply();surface.Apply();illumination.Apply(actor.controls.previewCamera);punctual.Apply(actor.controls.previewCamera);}
            void CheckFrame(Renderer renderer,Matrix4x4 expected,string kind,string bone,float phase)
            {
                string prefix=kind=="Skin"?"_SkinNativeReferenceFrame":"_HairNativeReferenceFrame";
                foreach(var value in Blocks(renderer))
                {
                    float error=0;for(int c=0;c<3;c++)
                    {Vector4 delta=value.block.GetVector(prefix+"XYZ"[c])-expected.GetColumn(c);for(int j=0;j<4;j++)error=Mathf.Max(error,Mathf.Abs(delta[j]));}
                    if(kind=="Skin")
                    {Vector4 delta=value.block.GetVector(prefix+"Origin")-expected.GetColumn(3);for(int j=0;j<4;j++)error=Mathf.Max(error,Mathf.Abs(delta[j]));}
                    bool enabled=value.block.GetFloat(prefix+"Enabled")==1;
                    report.frames.Add(new FrameRow{phase=phase,renderer=renderer.name,level=value.level,kind=kind,bone=bone,maxMatrixError=error,enabled=enabled});
                    Need(enabled&&float.IsFinite(error)&&error<=1e-5f,"The animated input frame is stale or uses a guessed basis: "+renderer.name+"/"+kind+"/"+value.level);
                }
            }
            static IEnumerable<(string level,MaterialPropertyBlock block)> Blocks(Renderer renderer)
            {
                var value=new MaterialPropertyBlock();renderer.GetPropertyBlock(value);yield return ("renderer",value);
                for(int i=0;i<renderer.sharedMaterials.Length;i++){value=new MaterialPropertyBlock();renderer.GetPropertyBlock(value,i);if(!value.isEmpty)yield return ("index"+i,value);}
            }
        }

        static EndfieldPunctualPublisher.Entry CloneMutedLight(EndfieldPunctualPublisher.Entry source)=>new EndfieldPunctualPublisher.Entry
        {
            sourceId=source.sourceId,enabled=source.enabled,kind=source.kind,nprKind=source.nprKind,priority=source.priority,publishedRGB=Vector3.zero,
            range=source.range,falloffExponent=source.falloffExponent,specularMultiplier=source.specularMultiplier,npr=source.npr,characterOnly=source.characterOnly,
            tubeLength=source.tubeLength,cosineOuter=source.cosineOuter,inverseCosineGap=source.inverseCosineGap,permitCapturedInfiniteSpotGap=source.permitCapturedInfiniteSpotGap,
            requiresShadow=source.requiresShadow,shadowVisibilitySlice=source.shadowVisibilitySlice,follow=source.follow,authoredSourcePosition=source.authoredSourcePosition,
            authoredSourceForward=source.authoredSourceForward,followedReference=source.followedReference,nativeToReference=source.nativeToReference,
            positionOffset=source.positionOffset,parentRotationOffset=source.parentRotationOffset
        };

        sealed class ShadowMapMaterialReferenceScope:IDisposable
        {
            readonly EndfieldCharacterShadow shadow;readonly Material[] excluded,punctual;
            public ShadowMapMaterialReferenceScope(EndfieldCharacterShadow source,Dictionary<Material,Material> replacements)
            {
                shadow=source;excluded=source.excludedCasterMaterials;punctual=source.punctualExcludedCasterMaterials;
                shadow.excludedCasterMaterials=Remap(excluded);shadow.punctualExcludedCasterMaterials=Remap(punctual);
                Material[] Remap(Material[] values)=>values?.Select(material=>material!=null&&replacements.TryGetValue(material,out var replacement)?replacement:material).ToArray();
            }
            public void Dispose(){shadow.excludedCasterMaterials=excluded;shadow.punctualExcludedCasterMaterials=punctual;}
        }

        static void ValidateSourceConfiguration(SkinnedMeshRenderer[] renderers,Dictionary<SkinnedMeshRenderer,Material[]> saved,SkinnedMeshRenderer fur,
            EndfieldIlluminationPublisher illumination,EndfieldPunctualPublisher punctual,EndfieldSurfaceInputsPublisher surface,Report report)
        {
            var profile=illumination.profile;
            Need(profile.CanPublish(out string reason),reason);
            Need(profile.characterParams.Length==17&&!profile.cameraFollow&&profile.nativeDirectionalInputs&&profile.nativeDirectionalDirection,
                "Require the frozen captured CP0-16 and independently recovered scene direction, not live guessed camera-follow values.");
            Need(profile.characterCubemap!=null&&profile.characterCubemap.width==128&&profile.characterCubemap.mipmapCount==8
                &&profile.characterCubemap.format==TextureFormat.BC6H&&!string.IsNullOrWhiteSpace(profile.cubemapEvidence),"Require the original BC6H 128/8 cubemap and provenance.");
            Need(profile.nativeSurfaceMipBiasEnabled&&profile.nativeSurfaceMipBias==-1,"The captured profile lost its source surface bias.");
            Need(illumination.targetRenderers!=null&&illumination.targetRenderers.Contains(fur)&&punctual.targetRenderers!=null&&punctual.targetRenderers.Contains(fur)
                &&surface.targetRenderers.Contains(fur),"The real Fur renderer must belong to all three explicit producer sets.");
            Need(illumination.verifiedPaletteOrigin!=null&&!illumination.permitGeometricProbeAdapter&&!string.IsNullOrWhiteSpace(illumination.paletteOriginEvidence),
                "Native illumination requires an identified palette origin; no inferred geometric probe adapter.");
            Need(punctual.lights!=null&&punctual.lights.Length==8&&punctual.lights.All(light=>light!=null&&light.enabled),"Require all eight decoded captured local-light records.");
            Need(punctual.orderMode==EndfieldPunctualPublisher.OrderMode.CapturedSequenceAdapter&&!string.IsNullOrWhiteSpace(punctual.sourceEvidence)
                &&!string.IsNullOrWhiteSpace(punctual.orderEvidence),"Declare the frozen captured order and its limits.");
            CheckRigid(punctual.sourceToWorld);report.sourceToPreview=punctual.sourceToWorld;
            var capturedDraw=new Matrix4x4();
            capturedDraw.SetColumn(0,new Vector4(.9993908405303955f,0,.03489949554204941f,0));
            capturedDraw.SetColumn(1,new Vector4(-1.3941447107868044e-8f,1,3.9923082795212395e-7f,0));
            capturedDraw.SetColumn(2,new Vector4(-.03489949554204941f,-3.9947417462826706e-7f,.9993908405303955f,0));
            capturedDraw.SetColumn(3,new Vector4(-300,300,-300,1));
            Matrix4x4 expectedMap=illumination.transform.localToWorldMatrix*Matrix4x4.Scale(new Vector3(-1,1,-1))*capturedDraw.inverse;
            for(int i=0;i<16;i++)Need(Mathf.Abs(punctual.sourceToWorld[i]-expectedMap[i])<2e-4f,"The frozen draw-local source-to-preview map differs at component "+i);
            int[] sourceKinds={3,0,0,0,0,3,0,4};
            for(int i=0;i<8;i++)Need((int)punctual.lights[i].nprKind==sourceKinds[i]&&punctual.lights[i].requiresShadow==(i==5),
                "The original eight-light NPR kind/shadow sequence differs at index "+i);
            Need(surface.nativeMipBiasEnabled&&surface.nativeMipBias==-1&&surface.nativeVfxTimeEnabled&&surface.nativeVfxTime==SourceTime
                &&!string.IsNullOrWhiteSpace(surface.nativeMipBiasEvidence)&&!string.IsNullOrWhiteSpace(surface.nativeVfxTimeEvidence),"Do not lose independent surface bias/time when installing lighting.");
            Material[] furSlots=saved[fur];Need(furSlots.Length==2&&!furSlots[0].IsKeywordEnabled("_CHARACTER_FUR")&&furSlots[1].IsKeywordEnabled("_CHARACTER_FUR")
                &&furSlots[1].IsKeywordEnabled("_CHARACTER_FUR_DYE")&&furSlots[1].IsKeywordEnabled("_CHARACTER_VFX_SPECIAL")
                &&furSlots[1].GetFloat("_FurNoise")==1&&furSlots[1].GetFloat("_UseBumpMap")==1&&furSlots[1].GetFloat("_NormalEncoding")==1
                &&furSlots.All(material=>material.GetFloat("_NativeIllumination")==1),"Both audited Fur slots require native illumination; shell feature variants must remain active.");
            foreach(var renderer in renderers)for(int i=0;i<saved[renderer].Length;i++)
            {
                var material=saved[renderer][i];if(material==null)continue;
                report.materials.Add(new MaterialRow{renderer=renderer.name,material=material.name,slot=i,
                    family=material.HasProperty("_MaterialType")?material.GetFloat("_MaterialType"):-1,
                    nativeIllumination=material.HasProperty("_NativeIllumination")?material.GetFloat("_NativeIllumination"):0,
                    selectedByIlluminationPublisher=illumination.targetRenderers.Contains(renderer),selectedByPunctualPublisher=punctual.targetRenderers.Contains(renderer)});
                if(material.HasProperty("_NativeIllumination")&&material.GetFloat("_NativeIllumination")>.5f)
                    Need(illumination.targetRenderers.Contains(renderer),"A material requests native illumination outside the selected source-identified producer set: "+material.name);
            }
            report.materialCount=report.materials.Select(row=>row.material).Distinct().Count();report.nativeMaterialCount=report.materials.Where(row=>row.nativeIllumination>.5f).Select(row=>row.material).Distinct().Count();
            Need(report.nativeMaterialCount==14&&illumination.targetRenderers.Where(renderer=>renderer!=null).Distinct().Count()==12,
                "Require the explicitly audited twelve surface renderers/fourteen materials; Overlay helpers and the independent VFX part remain outside this set.");
            report.illuminationProfile=AssetDatabase.GetAssetPath(profile);report.sourceEvidence=profile.sourceEvidence;report.sceneEvidence=profile.sceneInputEvidence;
            report.punctualEvidence=punctual.sourceEvidence;report.orderEvidence=punctual.orderEvidence;report.cubemap=AssetDatabase.GetAssetPath(profile.characterCubemap);
            report.cubemapEvidence=profile.cubemapEvidence;report.cubeWidth=profile.characterCubemap.width;report.cubeMips=profile.characterCubemap.mipmapCount;report.cubeFormat=profile.characterCubemap.format.ToString();
            report.sourceCharacterParams=(Vector4[])profile.characterParams.Clone();report.directionalDirection=profile.directionalDirection;report.directionalColor=profile.directionalColor;
            report.directionalCustomData1=profile.directionalCustomData1;report.directionalCustomData2=profile.directionalCustomData2;
            report.exposure=profile.exposureWithMiscParams;report.environment=profile.environmentGlobalParams0;report.directionalShadowStrength=profile.directionalShadowStrength;
            report.nativeForcedSceneShadow=profile.nativeForcedSceneShadow;report.unshadowedRimPreviewAdapter=punctual.disableRimShadowOcclusionForPreview;
            for(int i=0;i<punctual.lights.Length;i++)
            {
                var light=punctual.lights[i];Need(light.follow==EndfieldPunctualPublisher.FollowMode.Static,"This fixture requires frozen source light geometry.");
                report.lights.Add(new LightRow{index=i,sourceId=light.sourceId,kind=light.kind.ToString(),nprKind=light.nprKind.ToString(),enabled=light.enabled,
                    requiresShadow=light.requiresShadow,visibilitySlice=light.shadowVisibilitySlice,sourcePosition=light.authoredSourcePosition,
                    previewPosition=punctual.sourceToWorld.MultiplyPoint3x4(light.authoredSourcePosition),sourceForward=light.authoredSourceForward,
                    previewForward=punctual.sourceToWorld.MultiplyVector(light.authoredSourceForward),publishedRGB=light.publishedRGB,range=light.range,npr=light.npr});
            }
        }

        static void ValidatePublications(EndfieldIlluminationPublisher illumination,EndfieldPunctualPublisher punctual,
            EndfieldSurfaceInputsPublisher surface,Camera camera,Report report)
        {
            var profile=illumination.profile;
            Need(punctual.LastPublishedCount==8,"The current-camera publisher did not publish eight lights: "+punctual.LastPublicationStatus);
            var block=new MaterialPropertyBlock();
            foreach(var renderer in illumination.targetRenderers.Where(value=>value!=null).Distinct())
            {
                renderer.GetPropertyBlock(block);Check(renderer,"renderer",block);
                for(int index=0;index<renderer.sharedMaterials.Length;index++){renderer.GetPropertyBlock(block,index);if(!block.isEmpty)Check(renderer,"index"+index,block);}
            }
            report.publicationStatus=illumination.LastPublicationStatus;report.punctualStatus=punctual.LastPublicationStatus;
            void Check(Renderer renderer,string level,MaterialPropertyBlock value)
            {
                var row=new PublicationRow{renderer=renderer.name,level=level,illuminationState=value.GetVector("_EndfieldIlluminationState"),
                    punctualState=value.GetVector("_EndfieldPunctualState"),actorSampling=value.GetVector(EndfieldExternalInputs.ActorSurfaceSampling),
                    profileSampling=value.GetVector(EndfieldExternalInputs.NativeSurfaceSampling),actorTime=value.GetVector(EndfieldExternalInputs.ActorVfxTime),
                    actorOverrideRequired=surface.targetRenderers.Contains(renderer)};
                Vector4 expectedState=new Vector4(1,profile.nativeDirectionalDirection?2:1,1,profile.allowURPAdditionalLights?1:0);
                Equal(row.illuminationState,expectedState,"illumination state");
                Equal(row.profileSampling,new Vector4(1,-1,0,0),"profile sampling");
                if(row.actorOverrideRequired){Equal(row.actorSampling,new Vector4(1,-1,0,0),"independent actor bias");Equal(row.actorTime,new Vector4(1,SourceTime,0,0),"independent actor time");}
                for(int slot=0;slot<17;slot++){Equal(value.GetVector("_EndfieldCharacterParams"+slot),profile.characterParams[slot],"CP"+slot);row.checkedCpVectors++;}
                Equal(value.GetVector("_EndfieldSceneDirectionalDirection"),profile.directionalDirection,"native direction");
                Equal(value.GetVector("_EndfieldSceneDirectionalColor"),profile.directionalColor,"native color");
                Equal(value.GetVector("_EndfieldSceneDirectionalCustomData1"),profile.directionalCustomData1,"native CustomData1");
                Equal(value.GetVector("_EndfieldSceneDirectionalCustomData2"),profile.directionalCustomData2,"native CustomData2");
                Equal(value.GetVector("_EndfieldSceneEnvironment0"),profile.environmentGlobalParams0,"environment");
                Equal(value.GetVector("_EndfieldSceneExposure"),profile.exposureWithMiscParams,"exposure");
                Need(value.GetFloat("_EndfieldCharacterCubemapValid")==1&&value.GetTexture("_EndfieldCharacterCubemap")==profile.characterCubemap,
                    "The current renderer/index lost the captured cubemap.");report.publicationAssertions++;
                if(punctual.targetRenderers.Contains(renderer))
                {
                    Equal(row.punctualState,new Vector4(1,8,1,punctual.lights.Count(light=>light.requiresShadow)),"punctual state");
                    Vector4[] records=value.GetVectorArray("_EndfieldPunctualRecords"),metadata=value.GetVectorArray("_EndfieldPunctualMetadata");
                    Need(records!=null&&records.Length>=64&&metadata!=null&&metadata.Length>=8,"Missing actual per-renderer light records.");
                    for(int i=0;i<8;i++)
                    {
                        var light=punctual.lights[i];Vector3 position=punctual.sourceToWorld.MultiplyPoint3x4(light.authoredSourcePosition);
                        Equal(records[i*8],new Vector4(light.publishedRGB.x,light.publishedRGB.y,light.publishedRGB.z,(float)light.kind),"light RGB/kind "+i);
                        Equal(records[i*8+1],new Vector4(position.x,position.y,position.z,1/light.range),"source-to-preview position "+i);
                        Equal(records[i*8+4],light.npr,"NPR fields "+i);
                        bool previewWhite=punctual.disableRimShadowOcclusionForPreview&&light.requiresShadow&&light.nprKind==EndfieldPunctualPublisher.NprKind.Rim;
                        Equal(metadata[i],new Vector4(light.requiresShadow&&!previewWhite?1:0,light.shadowVisibilitySlice,(int)light.nprKind,i),"decoded source metadata "+i);
                        row.checkedLightRecords++;
                    }
                }
                report.publications.Add(row);
                void Equal(Vector4 actual,Vector4 expected,string name)
                {
                    float error=0;for(int c=0;c<4;c++)error=Mathf.Max(error,Mathf.Abs(actual[c]-expected[c]));
                    Need(float.IsFinite(error)&&error<=1e-5f,"Current renderer/index transport differs: "+renderer.name+"/"+level+" "+name);
                    row.maximumTransportError=Mathf.Max(row.maximumTransportError,error);report.publicationAssertions++;
                }
            }
        }

        static Color[] Render(Camera camera,string filename,Report report)
        {
            var target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
            var image=new Texture2D(Width,Height,TextureFormat.RGBAHalf,false,true);var old=RenderTexture.active;
            try
            {
                target.Create();RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                CheckShaderErrors(Shader.Find("HoShader/Endfield/URP/Character"));RenderTexture.active=target;
                image.ReadPixels(new Rect(0,0,Width,Height),0,0);image.Apply(false,false);Color[] pixels=image.GetPixels();
                foreach(var pixel in pixels)Need(float.IsFinite(pixel.r)&&float.IsFinite(pixel.g)&&float.IsFinite(pixel.b)&&float.IsFinite(pixel.a),"Nonfinite native-light HDR output in "+filename);
                var png=new Texture2D(Width,Height,TextureFormat.RGB24,false,true);
                try{png.SetPixels(pixels.Select(pixel=>(pixel/(1+Mathf.Max(0,pixel.maxColorComponent))).gamma).ToArray());png.Apply(false,false);File.WriteAllBytes(Path.Combine(Output,filename),png.EncodeToPNG());}
                finally{Object.DestroyImmediate(png);}report.draws++;return pixels;
            }
            finally{RenderTexture.active=old;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(image);}
        }
        static void Compare(Color[] baseline,Color[] control,string view,string name,string baselinePng,string controlPng,bool initialization,bool repeat,Report report)
        {
            var row=new Comparison{view=view,control=name,baselinePng=Path.Combine(Output,baselinePng),controlPng=Path.Combine(Output,controlPng),initialization=initialization,repeat=repeat};double sum=0;
            for(int i=0;i<baseline.Length;i++)
            {
                Color delta=baseline[i]-control[i];float error=Mathf.Max(Mathf.Abs(delta.r),Mathf.Abs(delta.g),Mathf.Abs(delta.b));
                row.maxHDRDelta=Mathf.Max(row.maxHDRDelta,error);row.maxAlphaDelta=Mathf.Max(row.maxAlphaDelta,Mathf.Abs(delta.a));
                if(error>.003f)row.changedPixels++;if(error>1e-6f)row.changedPixelsAboveMicro++;
                sum+=Mathf.Abs(delta.r)+Mathf.Abs(delta.g)+Mathf.Abs(delta.b);
            }
            row.meanAbsoluteHDRDelta=(float)(sum/(baseline.Length*3));report.comparisons.Add(row);
            Debug.Log($"ZMD_ARDELIA_NATIVE_LIGHT_AB {view} {name} pixels={row.changedPixels} maxHDR={row.maxHDRDelta:R} repeat={repeat}");
        }
        static Bounds CarrierBounds(SkinnedMeshRenderer renderer)
        {
            var mesh=new Mesh();try{renderer.BakeMesh(mesh);Vector3[] vertices=mesh.vertices;
                var points=renderer.sharedMesh.GetIndices(0).Distinct().Select(index=>renderer.transform.TransformPoint(vertices[index])).ToArray();
                Need(points.Length>100,"The native-lit Fur carrier has no valid baked geometry.");var bounds=new Bounds(points[0],Vector3.zero);foreach(var point in points)bounds.Encapsulate(point);return bounds;}
            finally{Object.DestroyImmediate(mesh);}
        }
        static void CheckRigid(Matrix4x4 matrix)
        {
            for(int i=0;i<16;i++)Need(float.IsFinite(matrix[i]),"Nonfinite source-to-preview coordinate map.");
            Vector3 x=matrix.GetColumn(0),y=matrix.GetColumn(1),z=matrix.GetColumn(2);
            Need(Mathf.Abs(x.sqrMagnitude-1)<1e-3f&&Mathf.Abs(y.sqrMagnitude-1)<1e-3f&&Mathf.Abs(z.sqrMagnitude-1)<1e-3f
                &&Mathf.Abs(Vector3.Dot(x,y))<1e-3f&&Mathf.Abs(Vector3.Dot(x,z))<1e-3f&&Mathf.Abs(Vector3.Dot(y,z))<1e-3f
                &&Vector3.Dot(Vector3.Cross(x,y),z)>.999f&&Mathf.Abs(matrix.m30)<1e-6f&&Mathf.Abs(matrix.m31)<1e-6f
                &&Mathf.Abs(matrix.m32)<1e-6f&&Mathf.Abs(matrix.m33-1)<1e-6f,"Captured source coordinates need a rigid right-handed preview map.");
        }
        sealed class CameraState
        {
            readonly Camera camera;readonly Vector3 position;readonly Quaternion rotation;readonly float fov,aspect;
            public CameraState(Camera value){camera=value;position=value.transform.position;rotation=value.transform.rotation;fov=value.fieldOfView;aspect=value.aspect;}
            public void Restore(){if(camera!=null){camera.fieldOfView=fov;camera.aspect=aspect;camera.transform.SetPositionAndRotation(position,rotation);}}
        }
        static void CheckShaderErrors(Shader shader)
        {
            Need(shader!=null,"Character shader is unavailable.");string[] errors=ShaderUtil.GetShaderMessages(shader).Where(message=>message.severity.ToString()=="Error")
                .Select(message=>message.file+":"+message.line+": "+message.message).ToArray();Need(errors.Length==0,"Character shader compilation failed: "+string.Join("\n",errors));
        }
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}

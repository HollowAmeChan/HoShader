using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Production ForwardLit regression for distinct shadow stages, captured scene override and back-face factors.</summary>
    public static class EndfieldHairTShadowGpuChecks
    {
        [Serializable] sealed class Check
        {
            public string name,boundary;public bool passed;public float error,tolerance;
            public Color actual,expected;
        }
        [Serializable] sealed class Draw
        {
            public string name;public int width,height,renderRequests,nonfiniteComponents;
            public bool compiledBeforeFirstDraw,nativeHairTInputs,legacyRoleInput,backFace,nativeOpaqueInputs;
            public float materialType,surface,debugMode,directionalStrength,cp1Z,backFaceNormalFlip;
            public Vector4 forcedSceneShadow;
            public Color opaqueMask,hairTInputs,center;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-hairt-shadow-gpu-checks-v2",startedUtc,completedUtc,unity,device,api,colorSpace,error;
            public string boundary="Controlled production ForwardLit fixtures for source HairT shadow-input stages, opaque-mask isolation, captured forced-scene fallback and Hair/HairT front/back factor. Synthetic current-camera masks and explicit MPB inputs; no original atlas producer or game-frame parity is claimed.";
            public bool passed;public int rendererFeatures,forcedSceneDraws,publisherChecks;
            public List<Check> checks=new List<Check>();public List<Draw> draws=new List<Draw>();
        }
        const int Size=65;
        const float Tolerance=2e-6f;
        static Report report;
        static string output,tempAssets;
        static int tick;
        static Camera camera;
        static MeshFilter filter;
        static MeshRenderer surface;
        static Material material;
        static Mesh front,back;
        static List<Object> disposable;
        static RenderPipelineAsset previousDefault,previousQuality;
        static bool previousAsync,settingsCaptured;
        static readonly Color OpaqueA=new Color(.05f,.1f,0,1),OpaqueB=new Color(.95f,.9f,0,1);
        static readonly Color Resolved=new Color(.2f,.8f,0,1);

        public static void Run()
        {
            report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,
                device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString()};
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Run in the isolated batchmode test project.");
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("A real GPU is required.");
                output=Path.GetFullPath("TestResults/HairTShadowGpuChecks/"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));Directory.CreateDirectory(output);
                disposable=new List<Object>();previousDefault=GraphicsSettings.defaultRenderPipeline;previousQuality=QualitySettings.renderPipeline;
                previousAsync=ShaderUtil.allowAsyncCompilation;settingsCaptured=true;ShaderUtil.allowAsyncCompilation=false;
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                tempAssets=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldHairTShadowChecks");Directory.CreateDirectory(tempAssets);AssetDatabase.Refresh();
                var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();renderer.renderingMode=RenderingMode.Forward;
                AssetDatabase.CreateAsset(renderer,tempAssets+"/Renderer.asset");
                var pipeline=UniversalRenderPipelineAsset.Create(renderer);pipeline.supportsHDR=true;pipeline.msaaSampleCount=1;
                AssetDatabase.CreateAsset(pipeline,tempAssets+"/Pipeline.asset");GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
                report.rendererFeatures=renderer.rendererFeatures.Count;
                RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;RenderSettings.reflectionIntensity=0;RenderSettings.fog=false;
                camera=new GameObject("HairT source-shadow contract camera").AddComponent<Camera>();camera.transform.position=Vector3.back*3;
                camera.transform.rotation=Quaternion.identity;camera.orthographic=true;camera.orthographicSize=1;camera.nearClipPlane=.1f;camera.farClipPlane=10;
                camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;camera.cullingMask=1<<30;camera.allowHDR=true;camera.allowMSAA=false;
                var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;data.dithering=false;
                var quad=new GameObject("HairT ForwardLit fixture");quad.layer=30;filter=quad.AddComponent<MeshFilter>();surface=quad.AddComponent<MeshRenderer>();
                front=Quad(false);back=Quad(true);disposable.Add(front);disposable.Add(back);filter.sharedMesh=front;
                material=new Material(Shader.Find("HoShader/Endfield/URP/Character"));disposable.Add(material);surface.sharedMaterial=material;
                material.SetFloat("_MaterialType",3);material.SetFloat("_NativeIllumination",1);material.SetFloat("_HairNative",1);
                material.SetFloat("_SkinNative",0);material.SetFloat("_Cull",0);material.SetFloat("_AlphaClip",0);
                material.SetFloat("_UsePackedMap",1);material.SetFloat("_UseDiffRamp",1);material.SetFloat("_UseBumpMap",1);material.SetFloat("_UseSpecBumpMap",1);
                material.SetFloat("_BumpScale",1);material.SetFloat("_SpecBumpScale",1);material.SetFloat("_Roughness",.5f);
                material.SetFloat("_SpecularStrength",0);material.SetFloat("_RimStrength",0);material.SetFloat("_EmissionStrength",0);
                material.SetFloat("_MatcapStrength",0);material.SetFloat("_IndirectIntensity",0);material.SetFloat("_NativeAlphaPremultiply",0);
                material.SetVector("_BaseColor",Vector4.one);material.SetTexture("_BaseMap",Solid(new Color(.2f,.35f,.6f,1)));
                material.SetTexture("_PackedMap",Solid(new Color(0,.5f,.7f,.5f)));material.SetTexture("_BumpMap",Solid(new Color(.5f,.5f,.5f,.5f)));
                material.SetTexture("_DiffRampMap",Solid(new Color(1,1,1,.6f)));
                material.SetTexture("_SDFMask",Solid(new Color(0,1,0,0)));
                material.SetTexture("_SDFLightmap",Solid(new Color(.5f,.5f,.5f,1)));
                var light=new GameObject("Controlled URP directional adapter").AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.None;
                light.intensity=1;light.transform.rotation=Quaternion.identity;RenderSettings.sun=light;
                tick=-3;EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }

        static void Tick()
        {
            try
            {
                if(++tick<0){EditorApplication.QueuePlayerLoopUpdate();return;}
                RunChecks();Finish(null);
            }
            catch(Exception e){Finish(e);}
        }

        static void RunChecks()
        {
            var fallbackA=Capture("hairt-urp-adapter-opaque-a",0,OpaqueA,null,null,.4f,.25f);
            var fallbackB=Capture("hairt-urp-adapter-opaque-b",0,OpaqueB,null,null,.4f,.25f);
            Compare("HairT URP adapter ignores opaque screen RG",fallbackA,fallbackB,Tolerance,
                "Full production color; no HairT source producer. Only opaque RG is changed, and HairT must not read it.");
            var resolvedA=Capture("hairt-native-resolve-opaque-a",17,OpaqueA,Resolved,null,.4f,.25f);
            var resolvedB=Capture("hairt-native-resolve-opaque-b",17,OpaqueB,Resolved,null,.4f,.25f);
            Compare("HairT direct/fallback/cast gates match independent source stages",resolvedA,Expected(.2,.8,.25),Tolerance,
                "Source _3707=.2, _3703=.8; cast=.2*(1-.25)+.25=.4, direct=.6, fallback=.6*.7*.8=.336. Debug17 scales by .75.");
            Compare("HairT resolved source gates ignore opaque screen RG",resolvedA,resolvedB,Tolerance,
                "Same full-resolution HairT RG; changing opaque screen RG cannot change HairT gates.");
            var alreadyStrengthened=Capture("hairt-no-second-strength",17,OpaqueA,Resolved,null,0,.25f);
            Compare("HairT resolved channels do not receive directional strength twice",alreadyStrengthened,resolvedA,Tolerance,
                "Input RG already contains directional strength; changing the directional-strength CB from .4 to zero must not change either channel.");
            var otherG=Capture("hairt-character-shadow-stage",17,OpaqueA,new Color(.9f,.15f,0,1),null,.4f,.25f);
            Compare("HairT material gates consume strengthened character visibility",otherG,Expected(.9,.15,.25),Tolerance,
                "Character .15 gives direct=.15, fallback=.063; main cast=.925 is a separate channel.");
            var ignoreMain=Capture("hairt-cp1z-does-not-remove-character-shadow",17,OpaqueA,new Color(.2f,.15f,0,1),null,.4f,1);
            Compare("CP1.z changes HairT main scene shadow only",ignoreMain,Expected(.2,.15,1),Tolerance,
                "CP1.z=1 sets main cast to1; character G=.15 must still control direct and fallback gates.");
            var legacy=Capture("hairt-explicit-urp-plus-legacy-role",17,OpaqueA,null,.35f,.4f,.25f);
            Compare("Legacy independent character-shadow endpoint retains its source stage",legacy,Expected(1,.35,.25),Tolerance,
                "No full HairT source resolve: unshadowed URP scene adapter plus caller's strengthened role visibility .35. This is explicitly a partial adapter.");
            var overrideLegacy=Capture("hairt-full-resolve-overrides-legacy-role",17,OpaqueB,Resolved,.05f,.4f,.25f);
            Compare("Full HairT resolve takes precedence over legacy role endpoint",overrideLegacy,resolvedA,Tolerance,
                "Current complete HairT resolve controls both channels, independent of a separately bound legacy role value.");
            var opaqueHair=Capture("opaque-hair-retains-opaque-mask",17,OpaqueA,Resolved,null,.4f,.25f,false,0);
            double opaqueCast=(1+.4*(.05-1))*(1-.25)+.25;
            Compare("Opaque Hair retains its distinct raw-G and strengthened-R route",opaqueHair,Expected(opaqueCast,.1,0),Tolerance,
                "Opaque screen R=.05 is strengthened by .4 then CP1.z=.25; raw G=.1. A bound HairT resolve must not affect opaque Hair.");

            ForcedSceneChecks(resolvedA,opaqueHair);

            foreach(float type in new[]{0f,1f})
            {
                string label=type==0?"opaque-hair":"hairt";
                var normalFront=Capture(label+"-normal-front-flip-quarter",2,OpaqueA,null,null,1,0,false,type,.25f,false);
                var normalBackQuarter=Capture(label+"-normal-back-flip-quarter",2,OpaqueA,null,null,1,0,true,type,.25f,false);
                var normalBackThreeQuarter=Capture(label+"-normal-back-flip-three-quarter",2,OpaqueA,null,null,1,0,true,type,.75f,false);
                Compare(label+" front diffuse normal ignores back-face flip",normalFront,new Color(.5f,.5f,0,1),Tolerance,
                    "UseBumpMap=1, UseSpecBumpMap=0 exposes diffuse normal; front factor is exactly1.");
                Compare(label+" back diffuse normal uses negative half factor",normalBackQuarter,new Color(.5f,.5f,.75f,1),Tolerance,
                    "Original factor=2*.25-1=-.5; source normal -Z becomes +.5Z after normalization, with no renormalization afterward.");
                Compare(label+" back diffuse normal uses positive half factor",normalBackThreeQuarter,new Color(.5f,.5f,.25f,1),Tolerance,
                    "Original factor=2*.75-1=+.5; source normal -Z becomes -.5Z. A fixed -1 flip is rejected by both controls.");
            }
            var command=new CommandBuffer();try{EndfieldExternalInputs.Clear(command);Graphics.ExecuteCommandBuffer(command);}finally{command.Release();}
            Compare("Per-camera Clear invalidates HairT source resolve",new Color(Shader.GetGlobalFloat(EndfieldExternalInputs.HairTShadowInputsValid),0,0,1),
                new Color(0,0,0,1),0,"The new HairT source-valid flag is cleared along with other current-camera resources.");
            PublisherLifecycleChecks();
        }

        static double Strengthen(double visibility,double strength)=>1+strength*(visibility-1);

        static void ForcedSceneChecks(Color resolvedHairT,Color resolvedOpaqueHair)
        {
            int firstDraw=report.draws.Count;
            const float strength=.4f,raw=.3f,cp=.25f;
            double opaqueR=Strengthen(Math.Min(raw,1),strength);
            double opaqueForward=Strengthen(opaqueR,strength);
            double hairTScene=Strengthen(raw,strength);
            var disabled=Capture("forced-scene-default-off",17,OpaqueA,null,null,strength,cp,
                surfaceType:0,opaqueValid:false,forced:false,forcedVisibility:raw);
            Compare("Default-off forced scene retains unshadowed URP fallback",disabled,Expected(1,1,cp),Tolerance,
                "No native mask and no source override: the existing unshadowed directional fixture remains unchanged despite nonunit strength/CP and a stored visibility value.");
            var opaque=Capture("forced-scene-opaque-two-strengths",17,OpaqueA,null,null,strength,cp,
                surfaceType:0,opaqueValid:false,forced:true,forcedVisibility:raw);
            Compare("Opaque forced scene preserves producer then Forward strength stages",opaque,Expected(opaqueForward,1,cp),Tolerance,
                "Raw .3 -> producer .72 -> Forward .888 -> CP .916. Production debug17 green is .687; role G remains neutral, not newly valid.");
            var opaqueClamp=Capture("forced-scene-opaque-clamps-source-visibility",17,OpaqueA,null,null,strength,cp,
                surfaceType:0,opaqueValid:false,forced:true,forcedVisibility:1.6f);
            Compare("Opaque producer min clamps only its source visibility",opaqueClamp,Expected(1,1,cp),Tolerance,
                "Source opaque Resolve uses min(Params2.z,1); raw1.6 produces R1 before the unchanged Forward strength/CP stages.");
            var nativeOpaque=Capture("forced-scene-native-opaque-mask-priority",17,OpaqueA,Resolved,null,strength,cp,
                surfaceType:0,forced:true,forcedVisibility:raw);
            Compare("Valid native opaque RG takes precedence over forced scene",nativeOpaque,resolvedOpaqueHair,Tolerance,
                "The exact same opaque native RG must win over an enabled, numerically different forced fallback. A bound HairT RG does not affect opaque Hair.");
            var hairNoRole=Capture("forced-scene-hairt-no-role-producer",17,OpaqueA,null,null,strength,cp,
                opaqueValid:false,forced:true,forcedVisibility:raw);
            Compare("HairT forced scene strengthens once and preserves neutral missing G",hairNoRole,Expected(hairTScene,1,cp),Tolerance,
                "Raw .3 -> HairT scene .72 -> CP .79; no opaque producer's extra strength and no invented role producer.");
            Compare("Forced scene does not publish missing native resources",new Color(
                Shader.GetGlobalFloat("_EndfieldIlluminationScreenMaskValid"),
                Shader.GetGlobalFloat("_EndfieldHairTShadowInputsValid"),
                Shader.GetGlobalFloat("_EndfieldSecondaryCharacterShadowValid"),1),new Color(0,0,0,1),0,
                "The fallback value is an MPB input; opaque RG, complete HairT RG and partial role validity stay zero when absent.");
            var partialRole=Capture("forced-scene-hairt-retains-partial-role",17,OpaqueA,null,.35f,strength,cp,
                opaqueValid:false,forced:true,forcedVisibility:raw);
            Compare("HairT forced scene retains independent partial role G",partialRole,Expected(hairTScene,.35,cp),Tolerance,
                "Partial role .35 still controls direct/fallback while only scene cast changes; no full HairT source resolve is claimed.");
            var partialOther=Capture("forced-scene-hairt-distinct-role-gates",17,OpaqueA,null,.05f,strength,cp,
                opaqueValid:false,forced:true,forcedVisibility:raw);
            Compare("HairT role change leaves forced scene cast unchanged",partialOther,Expected(hairTScene,.05,cp),Tolerance,
                "G=.05 changes direct/fallback to .05/.021, while cast stays .79; debug17 separates all three channels.");
            var nativeHairT=Capture("forced-scene-native-hairt-resolve-priority",17,OpaqueA,Resolved,.05f,strength,cp,
                forced:true,forcedVisibility:raw);
            Compare("Complete HairT RG wins over forced scene and partial role",nativeHairT,resolvedHairT,Tolerance,
                "Native HairT R=.2/G=.8 must override both raw visibility .3 and partial G=.05; no second directional strength is applied.");
            var opaqueIsolation=Capture("forced-scene-hairt-opaque-rg-isolation",17,OpaqueB,null,.35f,strength,cp,
                forced:true,forcedVisibility:raw);
            Compare("HairT forced fallback ignores a valid opaque RG resource",opaqueIsolation,partialRole,Tolerance,
                "OpaqueB is valid and numerically different, but HairT has its separate source route; the partial role endpoint remains active.");
            var hairUnclamped=Capture("forced-scene-hairt-unclamped-raw-visibility",17,OpaqueA,null,null,strength,cp,
                opaqueValid:false,forced:true,forcedVisibility:1.6f);
            Compare("HairT forced source retains its unclamped raw visibility",hairUnclamped,Expected(Strengthen(1.6,strength),1,cp),Tolerance,
                "Original HairT does not use opaque Resolve's min: raw1.6 -> scene1.24 -> CP1.18. This rejects an accidental shared clamp or double strength.");
            var face=Capture("forced-scene-face-production-variant",17,OpaqueA,null,null,strength,cp,
                surfaceType:0,opaqueValid:false,forced:true,forcedVisibility:raw,family:2);
            Compare("Production Face debug17 consumes captured scene fallback",face,
                new Color(.45f,(float)((opaqueForward*(1-cp)+cp)*.75),.75f,1),Tolerance,
                "Actual MaterialType2/SkinNative variant; AO1/CMM.G1/rampAlpha.6 give direct.6/fallback1. Green observes the same opaque two-strength/CP cast .916.");
            var faceNative=Capture("forced-scene-face-native-rg-priority",17,OpaqueA,null,null,strength,cp,
                surfaceType:0,forced:true,forcedVisibility:raw,family:2);
            double faceCast=Strengthen(.05,strength)*(1-cp)+cp;
            Compare("Production Face retains native RG and raw character G",faceNative,
                new Color(.075f,(float)(faceCast*.75),.075f,1),Tolerance,
                "Actual Face variant with valid opaque R=.05/G=.1; forced fallback cannot replace R and CMM.G1 preserves role G in direct/fallback.");
            report.forcedSceneDraws=report.draws.Count-firstDraw;
        }

        static void PublisherLifecycleChecks()
        {
            int firstCheck=report.checks.Count;
            var profile=ScriptableObject.CreateInstance<EndfieldIlluminationProfile>();disposable.Add(profile);
            profile.characterParams[1]=new Vector4(0,1,.25f,1);
            profile.environmentGlobalParams0=Vector4.one;profile.exposureWithMiscParams=Vector4.one;
            profile.sceneInputEvidence="Controlled synthetic publisher lifecycle fixture; not a captured game profile.";
            var evidence=new List<EndfieldIlluminationProfile.ChannelEvidence>();
            for(int slot=0;slot<17;slot++)foreach(char component in "xyzw")
                evidence.Add(new EndfieldIlluminationProfile.ChannelEvidence{channel="CP"+slot+"."+component,
                    status=EndfieldIlluminationProfile.EvidenceStatus.Adapter,source=profile.sceneInputEvidence});
            profile.evidence=evidence.ToArray();
            var publisherObject=new GameObject("Forced scene publisher lifecycle fixture");
            var publisher=publisherObject.AddComponent<EndfieldIlluminationPublisher>();
            publisher.profile=profile;publisher.targetRenderers=new Renderer[]{surface};publisher.permitGeometricProbeAdapter=true;
            var block=new MaterialPropertyBlock();surface.GetPropertyBlock(block);
            var sentinel=new Vector4(.11f,.22f,.33f,.44f);block.SetVector("_ForcedSceneTestSentinel",sentinel);surface.SetPropertyBlock(block);
            Action<string,Vector4,bool> CheckPublication=(name,expected,valid)=>{
                surface.GetPropertyBlock(block);
                Compare(name,(Color)block.GetVector("_EndfieldForcedSceneShadow"),(Color)expected,0,
                    "Actual EndfieldIlluminationPublisher MPB lifecycle; no new GPU draw or atlas-valid publication is involved.");
                Compare(name+" illumination validity",new Color(block.GetVector("_EndfieldIlluminationState").x,0,0,1),
                    new Color(valid?1:0,0,0,1),0,"Profile fail-closed state must agree with forced-scene publication.");
            };
            try
            {
                if(!profile.CanPublish(out string reason))throw new InvalidOperationException("Lifecycle fixture invalid: "+reason);
                publisher.Apply(camera);CheckPublication("Publisher default flag is off",Vector4.zero,true);
                profile.nativeForcedSceneShadow=true;profile.forcedSceneShadowVisibility=.3f;profile.forcedSceneShadowEvidence=null;
                publisher.Apply(camera);CheckPublication("Missing forced evidence clears publication",Vector4.zero,false);
                profile.forcedSceneShadowEvidence="Controlled raw visibility .3; synthetic fixture.";profile.forcedSceneShadowVisibility=float.NaN;
                publisher.Apply(camera);CheckPublication("NaN forced visibility clears publication",Vector4.zero,false);
                profile.forcedSceneShadowVisibility=float.PositiveInfinity;
                publisher.Apply(camera);CheckPublication("Infinite forced visibility clears publication",Vector4.zero,false);
                profile.forcedSceneShadowVisibility=.3f;publisher.Apply(camera);
                CheckPublication("Valid forced input publishes exact raw value",new Vector4(1,.3f,0,0),true);
                surface.GetPropertyBlock(block);Compare("Publisher preserves unrelated MPB fields",(Color)block.GetVector("_ForcedSceneTestSentinel"),(Color)sentinel,0,
                    "Forced-scene publication uses the normal property-block merge and must preserve unrelated values.");
                profile.nativeForcedSceneShadow=false;publisher.Apply(camera);
                CheckPublication("Clearing profile opt-in removes stale forced value",Vector4.zero,true);
                profile.nativeForcedSceneShadow=true;publisher.Apply(camera);publisher.targetRenderers=Array.Empty<Renderer>();publisher.Apply(camera);
                CheckPublication("Removing target clears stale forced value",Vector4.zero,false);
                publisher.targetRenderers=new Renderer[]{surface};publisher.Apply(camera);publisher.enabled=false;
                CheckPublication("Disabling publisher clears stale forced value",Vector4.zero,false);
            }
            finally{Object.DestroyImmediate(publisherObject);surface.SetPropertyBlock(null);}
            report.publisherChecks=report.checks.Count-firstCheck;
        }

        static Color Expected(double sceneStrengthened,double roleStrengthened,double cp1z)
        {
            double direct=Math.Min(.6,Math.Min(.7,roleStrengthened));
            double fallback=.6*(.7*roleStrengthened);
            double cast=sceneStrengthened*(1-cp1z)+cp1z;
            return new Color((float)(direct*.75),(float)(cast*.75),(float)(fallback*.75),1);
        }

        static Color Capture(string name,float debug,Color opaque,Color? hairT,float? legacyRole,float strength,float cp1z,
            bool reverse=false,float surfaceType=1,float flip=0,bool splitSpecular=true,
            bool opaqueValid=true,bool forced=false,float forcedVisibility=1,float family=3)
        {
            material.SetFloat("_MaterialType",family);material.SetFloat("_SkinNative",family==2?1:0);
            material.SetFloat("_HairNative",family==3?1:0);material.SetFloat("_BumpScale",family==2?0:1);
            filter.sharedMesh=reverse?back:front;material.SetFloat("_Surface",surfaceType);material.SetFloat("_DebugMode",debug);
            material.SetFloat("_BackFaceNormalFlip",flip);material.SetFloat("_UseSpecBumpMap",splitSpecular?1:0);
            EndfieldMaterialUtility.Validate(material,true);
            var block=new MaterialPropertyBlock();block.SetVector("_EndfieldIlluminationState",new Vector4(1,2,0,0));
            var cp=new Vector4[17];cp[0]=new Vector4(1,1,.45f,.9f);cp[1]=new Vector4(0,1,cp1z,1);
            cp[3]=cp[4]=cp[5]=Vector4.one;cp[7]=new Vector4(0,0,1,0);cp[9]=new Vector4(0,1,0,1);
            cp[11]=new Vector4(0,0,-1,0);cp[12]=new Vector4(1,1,0,1);
            for(int i=0;i<17;i++)block.SetVector("_EndfieldCharacterParams"+i,cp[i]);
            block.SetVector("_EndfieldSceneEnvironment0",new Vector4(1,1,1,0));block.SetVector("_EndfieldSceneExposure",new Vector4(1,1,0,0));
            block.SetVector("_EndfieldSceneDirectionalDirection",new Vector4(0,0,1,0));block.SetVector("_EndfieldSceneDirectionalCustomData1",Vector4.one);
            block.SetFloat("_EndfieldSceneDirectionalShadowStrength",strength);block.SetFloat("_EndfieldCharacterCubemapValid",0);
            block.SetVector("_EndfieldForcedSceneShadow",new Vector4(forced?1:0,forcedVisibility,0,0));
            block.SetVector("_EndfieldPunctualState",Vector4.zero);surface.SetPropertyBlock(block);
            var command=new CommandBuffer();
            try
            {
                EndfieldExternalInputs.Clear(command);if(opaqueValid)EndfieldExternalInputs.BindNativeShadowMask(command,Solid(opaque,Size));
                if(hairT.HasValue)EndfieldExternalInputs.BindNativeHairTShadowInputs(command,Solid(hairT.Value,Size));
                if(legacyRole.HasValue)EndfieldExternalInputs.BindNativeSecondarySpecularInputs(command,Solid(new Color(legacyRole.Value,0,0,1)));
                Graphics.ExecuteCommandBuffer(command);
            }
            finally{command.Release();}
            int pass=material.FindPass("ForwardLit");ShaderUtil.CompilePass(material,pass,true);
            var observation=new Draw{name=name,width=Size,height=Size,materialType=family,surface=surfaceType,debugMode=debug,
                directionalStrength=strength,cp1Z=cp1z,backFaceNormalFlip=flip,opaqueMask=opaque,hairTInputs=hairT??Color.clear,
                nativeOpaqueInputs=opaqueValid,forcedSceneShadow=new Vector4(forced?1:0,forcedVisibility,0,0),
                nativeHairTInputs=hairT.HasValue,legacyRoleInput=legacyRole.HasValue,backFace=reverse,compiledBeforeFirstDraw=ShaderUtil.IsPassCompiled(material,pass)};
            report.draws.Add(observation);if(!observation.compiledBeforeFirstDraw)throw new InvalidOperationException("Synchronous ForwardLit preparation failed: "+name);
            var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);target.Create();
            var texture=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);var previous=RenderTexture.active;
            try
            {
                observation.renderRequests++;RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                RenderTexture.active=target;texture.ReadPixels(new Rect(0,0,Size,Size),0,0);texture.Apply();var pixels=texture.GetPixels();
                foreach(var color in pixels)for(int i=0;i<4;i++)if(float.IsNaN(color[i])||float.IsInfinity(color[i]))observation.nonfiniteComponents++;
                observation.center=pixels[(Size/2)*Size+Size/2];File.WriteAllBytes(Path.Combine(output,name+".exr"),texture.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                return observation.center;
            }
            finally{RenderTexture.active=previous;Object.DestroyImmediate(texture);target.Release();Object.DestroyImmediate(target);}
        }

        static Texture2D Solid(Color value,int size=1)
        {
            var texture=new Texture2D(size,size,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            texture.SetPixels(Enumerable.Repeat(value,size*size).ToArray());texture.Apply();disposable.Add(texture);return texture;
        }
        static Mesh Quad(bool reverse)
        {
            var mesh=new Mesh{name=reverse?"Back-facing Hair fixture":"Front-facing Hair fixture"};
            mesh.vertices=new[]{new Vector3(-2,-2,0),new Vector3(2,-2,0),new Vector3(2,2,0),new Vector3(-2,2,0)};
            mesh.uv=Enumerable.Repeat(new Vector2(.5f,.5f),4).ToArray();mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();
            mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();mesh.triangles=reverse?new[]{0,1,2,0,2,3}:new[]{0,2,1,0,3,2};
            mesh.RecalculateBounds();return mesh;
        }
        static void Compare(string name,Color actual,Color expected,float tolerance,string boundary)
        {
            float error=0;for(int i=0;i<4;i++)error=Mathf.Max(error,Mathf.Abs(actual[i]-expected[i]));
            report.checks.Add(new Check{name=name,actual=actual,expected=expected,error=error,tolerance=tolerance,passed=error<=tolerance,boundary=boundary});
            Debug.Log("ZMD_HAIRT_SHADOW "+(error<=tolerance?"PASS ":"FAIL ")+name+" error="+error);
        }
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;report.completedUtc=DateTime.UtcNow.ToString("O");if(error!=null)report.error=error.ToString();
            report.passed=error==null&&report.rendererFeatures==0&&report.checks.Count>=46&&report.forcedSceneDraws==12&&report.publisherChecks==17&&report.checks.All(x=>x.passed)
                &&report.draws.All(x=>x.renderRequests==1&&x.compiledBeforeFirstDraw&&x.nonfiniteComponents==0);
            output=output??Path.GetFullPath("TestResults/HairTShadowGpuChecks/error");Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,"hairt-shadow-gpu-checks.json"),JsonUtility.ToJson(report,true));
            if(settingsCaptured){GraphicsSettings.defaultRenderPipeline=previousDefault;QualitySettings.renderPipeline=previousQuality;ShaderUtil.allowAsyncCompilation=previousAsync;}
            if(disposable!=null)foreach(var item in disposable)if(item!=null)Object.DestroyImmediate(item);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if(!string.IsNullOrEmpty(tempAssets)&&AssetDatabase.IsValidFolder(tempAssets))AssetDatabase.DeleteAsset(tempAssets);
            Debug.Log("ZMD_HAIRT_SHADOW "+(report.passed?"PASS ":"FAIL ")+output+" "+report.error);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }
    }
}

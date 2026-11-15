using System;
using HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2;
using System.IO;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedConfiguredBridgeV2;
using HoShader.ZMDURP.ResearchAnimatedDoFPreviewV2;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2c
{
    /// <summary>Root-owned fresh-scene build plus supported URP request pump.
    /// Samples every actual FrameReady, without a wall-clock sampling interval,
    /// Animator.Update, animation sampling, desktop input or a second camera.</summary>
    [InitializeOnLoad]
    public static class EndfieldNativeAnimatedContinuousDoFPreviewBatchV2c
    {
        const string StateKey="HoShader.ZMD.ResearchContinuousNativeDoFV2c.Batch";
        [Serializable] sealed class State{public bool active,validatedOutputPaths,postApplied;public string configPath,configSha256,phase,candidateSceneSha256,sessionEvidenceDirectory,failure,evidenceRootDirectory,outputScene;public long startedTicks;public int lastPumpedFrame=-1,pumps;}
        [Serializable] sealed class Preparation
        {
            public string schema="endfield-natural-continuous-configured-dof-scene-preparation-v2",qualification="FRESH_SCENE_AND_CAMERA_PREPARATION_ONLY_NOT_RENDERING_ACCEPTANCE",scene,sceneSha256,cameraProvenance,templateScene,templateSceneSha256;
            public bool sourceScenesUnchanged=true,oldControlsDisabled=true,oldSceneBindersDisabled=true,nativeGpuSessionOnPlay=true,manualAnimatorSampling=false,postApplied=true;
            public float[] actualPreviewCameraLocalToWorld,actualPreviewCameraWorldToCamera,actualPreviewProjection,source014649NativeInvView;public float aspect,fov,nearClip,farClip;public int disabledLegacyRenderers,sourceBindings,sourceClips;
        }
        [Serializable] sealed class Terminal{public string schema="endfield-natural-consecutive-native-gpu-preview-batch-v2",qualification="FUNCTIONAL_SAMEPACKET_GPU_PREVIEW_NOT_ORIGINAL_FINAL_SCENE_ACCEPTANCE",scene,sceneSha256,sessionEvidenceDirectory,failure;public bool passed,fullyExitedPlay,sourceScenesUnchanged,wholeSceneAccepted=false,postApplied=true;public int exitCode,pumps;}
        [Serializable] sealed class Gate{public bool passed;}
        static RenderTexture destination;static bool rendering;
        static EndfieldNativeAnimatedContinuousDoFPreviewBatchV2c(){EditorApplication.update+=Tick;AssemblyReloadEvents.beforeAssemblyReload+=Release;EditorApplication.quitting+=Release;}
        public static void BuildSceneOnly(){try{Need(Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode,"Fresh-scene CLI build starts only in isolated Edit-mode batch.");var s=NewState();var c=Config(s);PrepareScene(c,s);EditorApplication.Exit(0);}catch(Exception e){Debug.LogError(e);EditorApplication.Exit(2);}}
        public static void RunBatch()
        {
            State s=null;
            try{Need(Application.isBatchMode&&!EditorApplication.isPlayingOrWillChangePlaymode&&!ReadState().active,"Start one isolated natural preview batch in complete Edit mode.");Need(!Environment.GetCommandLineArgs().Any(x=>x=="-quit"||x=="-nographics"),"Asynchronous natural GPU batch owns exit; omit -quit/-nographics.");s=NewState();Save(s);var c=Config(s);PrepareScene(c,s);s.phase="await-play";s.active=true;Save(s);EditorApplication.isPlaying=true;}
            catch(Exception e){Fail(s,e);}
        }
        // NativePreview-only Editor entry. It shares the exact same scene,
        // camera and provider construction, but does not own Editor exit.
        public static void PrepareManual(string configurationPath,string configurationSha256)
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Prepare a manual Editor preview in Edit mode.");
            var s=new State{configPath=Path.GetFullPath(configurationPath),configSha256=configurationSha256.ToUpperInvariant(),startedTicks=DateTime.UtcNow.Ticks,phase="manual-prepare"};
            PrepareScene(Config(s),s);
        }
        static State NewState()=>new State{configPath=Path.GetFullPath(Arg("-endfieldContinuousPreviewConfig")),configSha256=Arg("-endfieldContinuousPreviewConfigSha").ToUpperInvariant(),startedTicks=DateTime.UtcNow.Ticks,phase="prepare"};
        static void PrepareScene(NativeContinuousPreviewConfigV2 c,State s)
        {
            // Persist only paths from a configuration whose complete input pins
            // have just passed. Failure reporting must not re-enter ReadConfig
            // after an importer or another owner has changed a pinned input.
            s.evidenceRootDirectory=Path.GetFullPath(c.evidenceRootDirectory);s.outputScene=Path.GetFullPath(c.outputScene);s.postApplied=c.postMode!=0;s.validatedOutputPaths=true;Save(s);
            Need(!Directory.Exists(c.evidenceRootDirectory)&&!File.Exists(c.evidenceRootDirectory),"Fresh continuous-preview evidence root required.");Need(!Directory.Exists(Path.GetDirectoryName(c.outputScene))&&!File.Exists(c.outputScene),"Fresh continuous-preview scene folder required.");
            var scene=EditorSceneManager.OpenScene(RelativeAsset(c.templateScene.path),OpenSceneMode.Single);foreach(var legacyObject in Object.FindObjectsByType<GameObject>(FindObjectsSortMode.None))GameObjectUtility.RemoveMonoBehavioursWithMissingScript(legacyObject);var sourceBridge=One(Object.FindObjectsByType<EndfieldNativeAnimatedFrameBridgeV1>(FindObjectsSortMode.None),"existing native Animator bridge template");Need(Object.FindObjectsByType<EndfieldNativeConfiguredFrameBridgeV2>(FindObjectsSortMode.None).Length==0,"Fresh configured provider required.");var bridge=new GameObject("Actual camera configured natural Animator provider V2").AddComponent<EndfieldNativeConfiguredFrameBridgeV2>();foreach(var field in typeof(EndfieldNativeAnimatedFrameBridgeV1).GetFields(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance)){var target=typeof(EndfieldNativeConfiguredFrameBridgeV2).GetField(field.Name);if(target!=null&&target.FieldType==field.FieldType)target.SetValue(bridge,field.GetValue(sourceBridge));}bridge.targetWidth=c.width;bridge.targetHeight=c.height;sourceBridge.enabled=false;sourceBridge.ResetHistory();bridge.enabled=true;Need(bridge.fixedCamera!=null&&bridge.animator!=null&&bridge.actorRoot!=null&&bridge.bindings?.Length==315&&bridge.bindings.All(b=>b.importedBone!=null),"All original native source rest bindings and same camera required.");Need(bridge.animator.runtimeAnimatorController!=null,"Real imported Animator controller required.");
            int clips=bridge.animator.runtimeAnimatorController.animationClips.Length;
            foreach(var x in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))if(x!=null&&(x.GetType().Name=="EndfieldPreviewControls"||x.GetType().Name=="EndfieldSourceOverviewCamera"))x.enabled=false;
            // These old scene paths are preserved in the new copy as references,
            // but only the native samepacket command chain renders this preview.
            foreach(var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)){string n=b.GetType().Name;if(n=="EndfieldNativeWallSceneStudy"||n=="EndfieldNativeFloorBasisRecoveryV2")b.enabled=false;}
            var renderers=Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None);foreach(var r in renderers){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.enabled=false;}foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))l.shadows=LightShadows.None;
            bridge.animator.enabled=true;bridge.animator.speed=1;bridge.animator.applyRootMotion=false;bridge.animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var portableStage=JsonUtility.FromJson<HoShader.ZMDURP.ResearchAnimatedGpuStageEditorV2.EndfieldNativeAnimatedGpuStageActualCheckV2.Configuration>(System.Text.Encoding.UTF8.GetString(Read(c.stageConfiguration)));bridge.sourceBindingPath=portableStage.sourceBinding.path;bridge.sourceBindingSha256=portableStage.sourceBinding.sha256;
            byte[] cameraRaw=Read(c.cameraTransform),global=Read(c.cameraGlobal);Matrix4x4 invView=Matrix(cameraRaw,64);var nativeToPreview=bridge.sourceToPreview*bridge.nativeWorldFromAuthoredSource.inverse;Matrix4x4 nativeCamera=invView*Matrix4x4.Scale(new Vector3(1,1,-1));Matrix4x4 previewCamera=nativeToPreview*nativeCamera;
            var camera=bridge.fixedCamera;camera.transform.SetPositionAndRotation(previewCamera.GetColumn(3),Quaternion.LookRotation(previewCamera.GetColumn(2),previewCamera.GetColumn(1)));camera.orthographic=false;camera.usePhysicalProperties=false;camera.lensShift=Vector2.zero;camera.aspect=1.6f;
            var vp=Matrix(cameraRaw,512);float sy=Mathf.Sqrt(vp[1,0]*vp[1,0]+vp[1,1]*vp[1,1]+vp[1,2]*vp[1,2]);camera.fieldOfView=2*Mathf.Atan(1/sy)*Mathf.Rad2Deg;camera.nearClipPlane=BitConverter.ToSingle(global,52);camera.farClipPlane=BitConverter.ToSingle(global,56);camera.ResetWorldToCameraMatrix();camera.projectionMatrix=Matrix4x4.Perspective(camera.fieldOfView,camera.aspect,camera.nearClipPlane,camera.farClipPlane);camera.nonJitteredProjectionMatrix=camera.projectionMatrix;
            Need(bridge.nativeClipYSign==1&&bridge.projectionRenderIntoTexture,"Retain accepted ordinary-native-clipY/render-into-texture provider branch.");camera.cullingMask=0;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.black;camera.allowHDR=true;camera.allowMSAA=false;Need(camera.TryGetComponent(out UniversalAdditionalCameraData data),"Existing URP camera data required.");data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;data.dithering=false;
            Need(Object.FindObjectsByType<EndfieldNativeAnimatedDoFPreviewV2>(FindObjectsSortMode.None).Length==0,"Fresh scene cannot inherit another native preview session.");var go=new GameObject("Native samepacket material + original wall configured DoF preview V2");var host=go.AddComponent<EndfieldNativeAnimatedDoFPreviewV2>();host.bridge=bridge;host.sessionFactoryType=typeof(EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c).FullName;host.configurationPath=s.configPath;host.configurationSha256=s.configSha256;bridge.ResetHistory();
            Directory.CreateDirectory(Path.GetDirectoryName(c.outputScene));Directory.CreateDirectory(c.evidenceRootDirectory);AssetDatabase.Refresh();Need(EditorSceneManager.SaveScene(scene,c.outputScene),"Save fresh full-body continuous configured DoF scene failed.");AssetDatabase.SaveAssets();s.candidateSceneSha256=Hash(File.ReadAllBytes(c.outputScene));Save(s);VerifyFrozen(c);
            var p=new Preparation{postApplied=c.postMode!=0,scene=c.outputScene,sceneSha256=s.candidateSceneSha256,cameraProvenance=c.cameraProvenance.path,templateScene=c.templateScene.path,templateSceneSha256=c.templateScene.sha256,actualPreviewCameraLocalToWorld=Columns(camera.transform.localToWorldMatrix),actualPreviewCameraWorldToCamera=Columns(camera.worldToCameraMatrix),actualPreviewProjection=Columns(camera.projectionMatrix),source014649NativeInvView=Columns(invView),aspect=camera.aspect,fov=camera.fieldOfView,nearClip=camera.nearClipPlane,farClip=camera.farClipPlane,disabledLegacyRenderers=renderers.Length,sourceBindings=bridge.bindings.Length,sourceClips=clips};Write(Path.Combine(c.evidenceRootDirectory,"scene-preparation-v2.json"),JsonUtility.ToJson(p,true));
        }
        static void Tick()
        {
            var s=ReadState();if(!s.active)return;
            try
            {
                if(s.phase=="failed-await-edit"){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;FinalizeFailure(s);return;}
                var c=Config(s);Need((DateTime.UtcNow.Ticks-s.startedTicks)/(double)TimeSpan.TicksPerSecond<c.timeoutSeconds,"Natural continuous GPU batch deadline exceeded.");
                if(s.phase=="await-edit"){if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling||EditorApplication.isUpdating)return;Finalize(s,c,true);return;}
                if(!EditorApplication.isPlaying||EditorApplication.isPaused||EditorApplication.isCompiling||EditorApplication.isUpdating)return;
                var host=One(Object.FindObjectsByType<EndfieldNativeAnimatedDoFPreviewV2>(FindObjectsSortMode.None),"fresh native configured DoF host");Need(string.IsNullOrEmpty(host.LastFailure),"Actual native preview session failed: "+host.LastFailure);Need(host.Session!=null,"Natural native preview session did not start.");s.sessionEvidenceDirectory=host.Session.EvidenceDirectory;Save(s);
                if(host.Session.EvidenceComplete){host.Session.StopInput();s.phase="await-edit";Save(s);Release();EditorApplication.isPlaying=false;return;}
                var bridge=host.bridge;Need(bridge.animator.isActiveAndEnabled&&bridge.animator.speed>0,"Real Animator must naturally play.");Need(string.IsNullOrEmpty(bridge.LastFailure)||bridge.LastFailure=="WARMUP_NO_GENUINE_PREVIOUS_FRAME","Actual frame provider failed: "+bridge.LastFailure);if(s.lastPumpedFrame==Time.frameCount){EditorApplication.QueuePlayerLoopUpdate();return;}Pump(s,c,bridge.fixedCamera);EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Fail(s,e);}
        }
        static void Pump(State s,NativeContinuousPreviewConfigV2 c,Camera camera)
        {
            Need(!rendering&&camera!=null,"Same-camera render requests occur outside SRP callbacks.");Need(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset,"Supported URP pipeline required.");Need(camera.TryGetComponent(out UniversalAdditionalCameraData data)&&data.renderType==CameraRenderType.Base,"Existing Base camera required.");
            if(destination==null){destination=new RenderTexture(c.width,c.height,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){name="Natural same-camera continuous API pump V1",hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};Need(destination.Create(),"Actual API pump target unavailable.");}var request=new UniversalRenderPipeline.SingleCameraRequest{destination=destination};Need(RenderPipeline.SupportsRenderRequest(camera,request),"URP SingleCameraRequest unavailable.");var target=camera.targetTexture;var active=RenderTexture.active;float aspect=camera.aspect;var projection=camera.projectionMatrix;var nonJittered=camera.nonJitteredProjectionMatrix;var view=camera.worldToCameraMatrix;s.lastPumpedFrame=Time.frameCount;s.pumps++;Save(s);rendering=true;
            try{camera.aspect=1.6f;camera.projectionMatrix=Matrix4x4.Perspective(camera.fieldOfView,camera.aspect,camera.nearClipPlane,camera.farClipPlane);camera.nonJitteredProjectionMatrix=camera.projectionMatrix;RenderPipeline.SubmitRenderRequest(camera,request);}finally{camera.targetTexture=target;RenderTexture.active=active;camera.aspect=aspect;camera.projectionMatrix=projection;camera.nonJitteredProjectionMatrix=nonJittered;camera.worldToCameraMatrix=view;rendering=false;}
        }
        static void Fail(State s,Exception e)
        {Debug.LogError("Continuous native preview batch failed: "+e);if(s==null){EditorApplication.Exit(2);return;}s.failure=string.IsNullOrEmpty(s.failure)?e.ToString():s.failure+"\nAdditional failure: "+e;s.phase="failed-await-edit";s.active=true;Save(s);try{foreach(var host in Object.FindObjectsByType<EndfieldNativeAnimatedDoFPreviewV2>(FindObjectsSortMode.None))host.Session?.StopInput();}catch(Exception cleanup){s.failure+="\nStopInput cleanup: "+cleanup;Save(s);Debug.LogError(cleanup);}Release();if(EditorApplication.isPlayingOrWillChangePlaymode)EditorApplication.isPlaying=false;else{try{FinalizeFailure(s);}catch(Exception fatal){Debug.LogError(fatal);EditorApplication.Exit(2);}}}
        static void FinalizeFailure(State s)
        {
            Need(!EditorApplication.isPlayingOrWillChangePlaymode,"Failure cleanup must finish leaving Play mode.");
            string project=Path.GetFullPath(Path.GetDirectoryName(Application.dataPath))+Path.DirectorySeparatorChar;
            string fallback=Path.Combine(project,"TestResults","NativePreviewBootstrapFailures");
            string output=s.validatedOutputPaths?Path.GetFullPath(s.evidenceRootDirectory):fallback;
            Need(output.StartsWith(project,StringComparison.OrdinalIgnoreCase)&&!output.StartsWith(Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase),"Failure receipt must stay outside Assets in the isolated project.");
            Directory.CreateDirectory(output);
            var r=new Terminal{passed=false,exitCode=2,fullyExitedPlay=true,sourceScenesUnchanged=false,postApplied=s.postApplied,scene=s.outputScene,sceneSha256=s.candidateSceneSha256,sessionEvidenceDirectory=s.sessionEvidenceDirectory,failure=s.failure,pumps=s.pumps};
            Write(Path.Combine(output,"batch-natural-consecutive-live-failure-v2.json"),JsonUtility.ToJson(r,true));
            s.active=false;Save(s);Release();EditorApplication.Exit(2);
        }
        static void Finalize(State s,NativeContinuousPreviewConfigV2 c,bool proposedPass)
        {bool passed=proposedPass;VerifyFrozen(c);Need(Hash(File.ReadAllBytes(c.outputScene))==s.candidateSceneSha256,"Fresh saved preview scene changed during natural Play.");if(passed){string report=Path.Combine(s.sessionEvidenceDirectory,"continuous-native-gpu-functional-receipt-v2.json");Need(File.Exists(report)&&JsonUtility.FromJson<Gate>(File.ReadAllText(report)).passed,"Three actual consecutive completed GPU frames did not pass.");}var r=new Terminal{passed=passed,exitCode=passed?0:2,fullyExitedPlay=!EditorApplication.isPlayingOrWillChangePlaymode,sourceScenesUnchanged=true,postApplied=c.postMode!=0,scene=c.outputScene,sceneSha256=s.candidateSceneSha256,sessionEvidenceDirectory=s.sessionEvidenceDirectory,failure=s.failure,pumps=s.pumps};Write(Path.Combine(c.evidenceRootDirectory,passed?"batch-natural-consecutive-live-receipt-v2.json":"batch-natural-consecutive-live-failure-v2.json"),JsonUtility.ToJson(r,true));s.active=false;Save(s);Release();EditorApplication.Exit(r.exitCode);}
        static void VerifyFrozen(NativeContinuousPreviewConfigV2 c){Read(c.templateScene);foreach(var f in c.frozenInputs)Read(f);}
        static NativeContinuousPreviewConfigV2 Config(State s)=>EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c.ReadConfig(s.configPath,s.configSha256);
        static string RelativeAsset(string absolute){string prefix=Path.GetFullPath(Application.dataPath)+Path.DirectorySeparatorChar;Need(Path.GetFullPath(absolute).StartsWith(prefix,StringComparison.OrdinalIgnoreCase),"Template must be a pinned isolated Assets scene.");return "Assets/"+Path.GetFullPath(absolute).Substring(prefix.Length).Replace('\\','/');}
        static Matrix4x4 Matrix(byte[] raw,int start){var m=new Matrix4x4();for(int i=0;i<16;i++)m[i]=BitConverter.ToSingle(raw,start+4*i);return m;}static float[] Columns(Matrix4x4 m){var a=new float[16];for(int i=0;i<16;i++)a[i]=m[i];return a;}
        static T One<T>(T[] a,string why){Need(a.Length==1,"Expected one "+why+", found "+a.Length);return a[0];}
        static State ReadState(){string s=SessionState.GetString(StateKey,"");return string.IsNullOrEmpty(s)?new State():JsonUtility.FromJson<State>(s)??new State();}static void Save(State s)=>SessionState.SetString(StateKey,JsonUtility.ToJson(s));
        static string Arg(string key){string[] a=Environment.GetCommandLineArgs();int i=Array.IndexOf(a,key);Need(i>=0&&i+1<a.Length,"Missing CLI argument "+key);return a[i+1];}
        static void Release(){if(destination!=null){destination.Release();Object.DestroyImmediate(destination);destination=null;}rendering=false;}
        static byte[] Read(HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId f)=>EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c.Read(f);static string Hash(byte[] b)=>EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c.Hash(b);static void Need(bool p,string why)=>EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c.Need(p,why);static void Write(string p,string t)=>EndfieldNativeAnimatedContinuousDoFSessionFactoryV2c.Write(p,t);
    }
}

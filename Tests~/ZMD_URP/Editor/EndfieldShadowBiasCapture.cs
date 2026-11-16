using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace HoShader.ZMD.Tests
{
    /// <summary>Isolated shadow-source and caster attribution capture, never a native-shadow parity test.</summary>
    public static class EndfieldShadowBiasCapture
    {
        const string ScenePath = "Assets/EndfieldPreview/EndministratorPreview.unity";
        const int Size = 1000;
        [Serializable] sealed class Identity { public string path,sha256; }
        [Serializable] sealed class CameraRecord
        {
            public string label; public Vector3 position; public Quaternion rotation;
            public float near,far,fov,aspect; public bool orthographic;
            public float[] view,projection;
        }
        [Serializable] sealed class RendererRecord
        {
            public string path,castingMode; public bool enabled,receiveShadows,visor,face;
            public string[] materials; public bool[] materialShadowPassEnabled;
            public float[] materialSurface,materialAlphaClip,materialCull;
        }
        [Serializable] sealed class CaseSpec
        {
            public string name,casterMode; public bool savedCamera,legacy,soft;
            public float lightBias,normalBias; public int resolution=2048;
        }
        [Serializable] sealed class CaptureRecord
        {
            public string name,casterMode,biasSource,poseSha256Before,poseSha256After;
            public bool allRenderersRetainedVisibility,poseUnchanged,shadowsKeptEnabled,softSupport,additionalDataPresent,usePipelineSettings,usesPipelineBias;
            public int resolution,cascades,enabledCasters,nonfiniteComponents,magentaPixels,width,height;
            public float shadowDistance,pipelineDepthBias,pipelineNormalBias,lightDepthBias,lightNormalBias;
            public float effectiveDepthBiasSetting,effectiveNormalBiasSetting,sourceCodeKernelRadius;
            public string lightShadows,additionalSoftQuality,pipelineSoftQuality,renderTargetFormat;
            public CameraRecord camera;
            public RendererRecord[] renderers;
            public Vector4 observedGlobalShadowBias;
            public float[] observedGlobalMainWorldToShadow;
            public string observedGlobalMainShadowmapName;
            public string observedGlobalMainShadowmapDepthFormat;
            public int observedGlobalMainShadowmapWidth,observedGlobalMainShadowmapHeight;
            public string globalObservationBoundary = "Observed Shader.GetGlobal* values after a complete camera request; may describe the last shadow draw or another global context. Not asserted to be the final key-light caster constants.";
            public Rect faceViewportRect;
            public float[] minimumRgba,maximumRgba;
            public bool comparedWithPortraitLegacy;
            public float maximumRgbaDifferenceVsPortraitLegacy,meanRgbDifferenceVsPortraitLegacy,faceMeanRgbDifferenceVsPortraitLegacy;
            public int faceComparisonPixels;
            public Identity raw,exr,png,differencePng;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-shadow-bias-caster-diagnostic-v1",startedUtc,completedUtc,unity,device,api,colorSpace,error,output;
            public string boundary="Saved scene pose is never sampled or changed. One saved-camera baseline plus a fixed, explicitly recorded existing portrait preset. All diagnostic cases retain scene shadows and renderer visibility; only temporary bias-source/caster settings change. Finite linear readback does not prove native shadow reconstruction or image fidelity.";
            public string rawBoundary="RGBA32F little-endian rows in Unity ReadPixels bottom-left order; linear camera target readback after the camera pipeline/postprocessing. Render-target format is recorded separately. PNG uses explicit gamma encoding. No exposure/color normalization is applied.";
            public string biasFinding="URP uses per-light bias only when UniversalAdditionalLightData exists and usePipelineSettings=false. An absent component selects pipeline bias, even if Light.shadowBias was assigned. Soft bias multiplier is independently derived from the exact URP source, not inferred from pipeline quality alone.";
            public bool captureComplete,assetFilesUnchanged,allPosesUnchanged;
            public CameraRecord savedSceneCamera;
            public string savedPoseSha256;
            public List<Identity> inputs=new List<Identity>();
            public List<CaptureRecord> captures=new List<CaptureRecord>();
        }
        static Report report;
        static UniversalRenderPipelineAsset originalPipeline,study;
        static RenderPipelineAsset originalQuality;
        static Camera camera,cameraBackup;
        static Light key;
        static UniversalAdditionalLightData createdLightData;
        static Renderer[] renderers;
        static Transform[] poseTransforms;
        static Animator[] animators;
        static bool[] animatorEnabled;
        static Dictionary<Renderer,ShadowCastingMode> castModes;
        static Dictionary<Renderer,bool> visibility;
        static readonly List<CaseSpec> cases=new List<CaseSpec>();
        static readonly Dictionary<string,string> preservedFiles=new Dictionary<string,string>();
        static LightShadows originalShadows;
        static float originalLightBias,originalNormalBias;
        static int caseIndex,ticks;
        static bool previousAsync;
        static Color[] portraitLegacy;
        static string sourceDirectory;
        static bool settingsCaptured,keyCaptured;

        public static void Run()
        {
            try
            {
                if(report!=null)throw new InvalidOperationException("Shadow bias capture already active.");
                report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,
                    device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString()};
                report.output=Path.GetFullPath("TestResults/ShadowBias/"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ",CultureInfo.InvariantCulture));
                if(Directory.Exists(report.output))throw new IOException("Refusing to reuse an evidence directory.");
                Directory.CreateDirectory(report.output);
                preservedFiles.Clear();cases.Clear();portraitLegacy=null;settingsCaptured=false;keyCaptured=false;
                originalPipeline=null;study=null;camera=null;cameraBackup=null;key=null;createdLightData=null;
                renderers=null;poseTransforms=null;animators=null;animatorEnabled=null;castModes=null;visibility=null;
                Preserve(ScenePath);
                EditorSceneManager.OpenScene(ScenePath);
                camera=Camera.main;
                key=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Single(l=>l.type==LightType.Directional&&l.enabled);
                if(camera==null)throw new InvalidOperationException("Saved scene has no main camera.");
                if(key.TryGetComponent<UniversalAdditionalLightData>(out _))
                    throw new InvalidOperationException("Expected the frozen saved key to have no AdditionalLightData. Inspect the changed scene before changing this diagnostic's premise.");
                originalPipeline=GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
                originalQuality=QualitySettings.renderPipeline;
                if(originalPipeline==null)throw new InvalidOperationException("Saved project has no URP asset.");
                Preserve(AssetDatabase.GetAssetPath(originalPipeline));
                foreach(var rendererData in originalPipeline.rendererDataList)if(rendererData!=null)Preserve(AssetDatabase.GetAssetPath(rendererData));
                foreach(string asset in Directory.GetFiles("Assets/EndfieldPreview","*.asset",SearchOption.AllDirectories))Preserve(asset);
                previousAsync=ShaderUtil.allowAsyncCompilation;ShaderUtil.allowAsyncCompilation=false;
                settingsCaptured=true;
                study=Object.Instantiate(originalPipeline);study.name="Temporary shadow bias and caster isolation";
                GraphicsSettings.defaultRenderPipeline=study;QualitySettings.renderPipeline=study;
                originalShadows=key.shadows;originalLightBias=key.shadowBias;originalNormalBias=key.shadowNormalBias;
                keyCaptured=true;
                cameraBackup=new GameObject("Temporary saved-camera snapshot").AddComponent<Camera>();
                cameraBackup.gameObject.hideFlags=HideFlags.HideAndDontSave;cameraBackup.enabled=false;cameraBackup.CopyFrom(camera);
                cameraBackup.transform.SetPositionAndRotation(camera.transform.position,camera.transform.rotation);
                report.savedSceneCamera=CameraState("exact saved scene camera before any configuration");
                renderers=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
                    .OrderBy(x=>PathOf(x.transform),StringComparer.Ordinal).ToArray();
                castModes=renderers.ToDictionary(x=>x,x=>x.shadowCastingMode);visibility=renderers.ToDictionary(x=>x,x=>x.enabled);
                if(!renderers.Any(IsVisor)||renderers.Count(IsFace)!=1)throw new InvalidOperationException("Exact visor/face renderer set not found.");
                foreach(var material in renderers.SelectMany(x=>x.sharedMaterials).Where(x=>x!=null).Distinct())Preserve(AssetDatabase.GetAssetPath(material));
                animators=Object.FindObjectsByType<Animator>(FindObjectsInactive.Include,FindObjectsSortMode.None);
                animatorEnabled=animators.Select(x=>x.enabled).ToArray();foreach(var animator in animators)animator.enabled=false;
                poseTransforms=renderers.OfType<SkinnedMeshRenderer>().SelectMany(x=>x.bones.Concat(new[]{x.transform,x.rootBone}))
                    .Where(x=>x!=null).Distinct().OrderBy(PathOf,StringComparer.Ordinal).ToArray();
                if(poseTransforms.Length==0)throw new InvalidOperationException("Saved scene has no skinned pose.");
                report.savedPoseSha256=PoseHash();report.allPosesUnchanged=true;
                string shader=AssetDatabase.GetAssetPath(Shader.Find("HoShader/Endfield/URP/Character"));
                var package=PackageInfo.FindForAssetPath(shader);
                sourceDirectory=Path.GetDirectoryName(package==null?Path.GetFullPath(shader):Path.Combine(package.resolvedPath,shader.Substring(package.assetPath.Length).TrimStart('/','\\')));
                foreach(string file in Directory.GetFiles(sourceDirectory).Where(x=>x.EndsWith(".hlsl",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".shader",StringComparison.OrdinalIgnoreCase)))Preserve(file);
                var urpPackage=PackageInfo.FindForAssembly(typeof(UniversalRenderPipelineAsset).Assembly);
                foreach(string file in new[]{"Runtime/UniversalRenderPipeline.cs","Runtime/UniversalAdditionalLightData.cs","Runtime/ShadowUtils.cs",
                    "Runtime/Passes/MainLightShadowCasterPass.cs","ShaderLibrary/Shadows.hlsl","ShaderLibrary/ShaderVariablesFunctions.hlsl","Shaders/ShadowCasterPass.hlsl"})
                    Preserve(Path.Combine(urpPackage.resolvedPath,file));
                string own=Directory.GetFiles("Assets","EndfieldShadowBiasCapture.cs",SearchOption.AllDirectories).Single();Preserve(own);
                Preserve(Path.Combine(Path.GetDirectoryName(own),"EndfieldMenuStage.cs"));
                AddCases();caseIndex=0;ticks=0;Configure(cases[0]);
                EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }

        static void AddCases()
        {
            cases.Add(new CaseSpec{name="01-saved-camera-legacy-pipeline",savedCamera=true,legacy=true,casterMode="all-original",lightBias=.035f,normalBias=.15f});
            cases.Add(new CaseSpec{name="02-portrait-legacy-pipeline",legacy=true,casterMode="all-original",lightBias=.035f,normalBias=.15f});
            cases.Add(new CaseSpec{name="03-portrait-explicit-perlight-1-1",casterMode="all-original",lightBias=1,normalBias=1});
            cases.Add(new CaseSpec{name="04-portrait-intended-perlight",casterMode="all-original",lightBias=.035f,normalBias=.15f});
            int id=5;
            foreach(bool intended in new[]{false,true})foreach(string mode in new[]{"visor-no-cast","face-no-cast","only-visor-cast","only-face-cast"})
                cases.Add(new CaseSpec{name=(id++).ToString("D2")+"-portrait-"+(intended?"intended-":"perlight-1-1-")+mode,
                    casterMode=mode,lightBias=intended?.035f:1,normalBias=intended?.15f:1});
            cases.Add(new CaseSpec{name="13-portrait-perlight-1-1-only-visor-geometry-cast",casterMode="only-visor-geometry-cast",lightBias=1,normalBias=1});
            cases.Add(new CaseSpec{name="14-portrait-perlight-1-1-only-visor-shadowcard-cast",casterMode="only-visor-shadowcard-cast",lightBias=1,normalBias=1});
            if(Environment.GetCommandLineArgs().Contains("-endfieldShadowBiasExtended"))
            {
                cases.Add(new CaseSpec{name="15-portrait-soft-high-fixed-world-bias",casterMode="all-original",soft=true,lightBias=1/3.5f,normalBias=1/3.5f});
                cases.Add(new CaseSpec{name="16-portrait-soft-high-1-1",casterMode="all-original",soft=true,lightBias=1,normalBias=1});
                cases.Add(new CaseSpec{name="17-portrait-8192-fixed-world-bias",casterMode="all-original",resolution=8192,lightBias=4,normalBias=4});
                cases.Add(new CaseSpec{name="18-portrait-8192-1-1",casterMode="all-original",resolution=8192,lightBias=1,normalBias=1});
            }
        }

        static void Configure(CaseSpec spec)
        {
            foreach(var renderer in renderers)renderer.shadowCastingMode=castModes[renderer];
            foreach(var renderer in renderers)
            {
                bool off=spec.casterMode=="visor-no-cast"&&IsVisor(renderer)||spec.casterMode=="face-no-cast"&&IsFace(renderer)
                    ||spec.casterMode=="only-visor-cast"&&!IsVisor(renderer)||spec.casterMode=="only-face-cast"&&!IsFace(renderer)
                    ||spec.casterMode=="only-visor-geometry-cast"&&!renderer.name.Contains("cloth_03_lod0")
                    ||spec.casterMode=="only-visor-shadowcard-cast"&&!renderer.name.Contains("cloth_05_lod0");
                if(off)renderer.shadowCastingMode=ShadowCastingMode.Off;
            }
            if(spec.legacy)
            {
                if(createdLightData!=null){Object.DestroyImmediate(createdLightData);createdLightData=null;}
            }
            else
            {
                if(createdLightData==null)createdLightData=key.gameObject.AddComponent<UniversalAdditionalLightData>();
                createdLightData.usePipelineSettings=false;createdLightData.softShadowQuality=SoftShadowQuality.High;
            }
            key.shadowBias=spec.lightBias;key.shadowNormalBias=spec.normalBias;key.shadows=LightShadows.Soft;
            study.shadowDistance=originalPipeline.shadowDistance;study.mainLightShadowmapResolution=spec.resolution;
            var so=new SerializedObject(study);
            so.FindProperty("m_SoftShadowsSupported").boolValue=spec.soft;
            so.FindProperty("m_SoftShadowQuality").intValue=(int)SoftShadowQuality.High;
            so.ApplyModifiedPropertiesWithoutUndo();
            if(spec.savedCamera)
            {
                camera.CopyFrom(cameraBackup);camera.transform.SetPositionAndRotation(cameraBackup.transform.position,cameraBackup.transform.rotation);
            }
            else
            {
                camera.ResetAspect();EndfieldMenuStage.ConfigureSourceCamera(camera,EndfieldMenuStage.CameraPreset.ActiveClosePortrait);camera.aspect=1;
            }
            ticks=0;
        }

        static void Tick()
        {
            try
            {
                if(++ticks<3){EditorApplication.QueuePlayerLoopUpdate();return;}
                Capture(cases[caseIndex]);
                if(++caseIndex>=cases.Count){Finish(null);return;}
                Configure(cases[caseIndex]);EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }

        static void Capture(CaseSpec spec)
        {
            if(PoseHash()!=report.savedPoseSha256)throw new InvalidDataException("Saved skinned pose changed before capture.");
            foreach(var frame in Object.FindObjectsByType<EndfieldSkinReferenceFrame>(FindObjectsSortMode.None))frame.Apply();
            foreach(var frame in Object.FindObjectsByType<EndfieldHairReferenceFrame>(FindObjectsSortMode.None))frame.Apply();
            foreach(var publisher in Object.FindObjectsByType<EndfieldIlluminationPublisher>(FindObjectsSortMode.None))publisher.Apply(camera);
            if(Shader.GetGlobalFloat("_EndfieldIlluminationScreenMaskValid")>.5f)
                throw new InvalidOperationException("External native screen mask is active: URP caster attribution would not be isolated.");
            bool hasData=key.TryGetComponent<UniversalAdditionalLightData>(out var data);
            bool usePipeline=!hasData||data.usePipelineSettings;
            float kernel=spec.soft?(hasData&&data.softShadowQuality==SoftShadowQuality.High?3.5f:
                hasData&&data.softShadowQuality==SoftShadowQuality.Low?1.5f:2.5f):1;
            var item=new CaptureRecord{name=spec.name,casterMode=spec.casterMode,biasSource=usePipeline?"URP asset (no AdditionalLightData or usePipelineSettings=true)":"Explicit AdditionalLightData.usePipelineSettings=false; Light values",
                poseSha256Before=PoseHash(),allRenderersRetainedVisibility=renderers.All(x=>x.enabled==visibility[x]),
                additionalDataPresent=hasData,usePipelineSettings=hasData&&data.usePipelineSettings,usesPipelineBias=usePipeline,
                softSupport=study.supportsSoftShadows,resolution=study.mainLightShadowmapResolution,cascades=study.shadowCascadeCount,
                shadowDistance=study.shadowDistance,pipelineDepthBias=study.shadowDepthBias,pipelineNormalBias=study.shadowNormalBias,
                lightDepthBias=key.shadowBias,lightNormalBias=key.shadowNormalBias,
                effectiveDepthBiasSetting=usePipeline?study.shadowDepthBias:key.shadowBias,
                effectiveNormalBiasSetting=usePipeline?study.shadowNormalBias:key.shadowNormalBias,
                sourceCodeKernelRadius=kernel,additionalSoftQuality=hasData?data.softShadowQuality.ToString():"Absent; GetShadowBias fallback Medium",
                pipelineSoftQuality=new SerializedObject(study).FindProperty("m_SoftShadowQuality").intValue.ToString(CultureInfo.InvariantCulture),
                lightShadows=key.shadows.ToString(),shadowsKeptEnabled=key.shadows!=LightShadows.None&&study.supportsMainLightShadows,
                enabledCasters=renderers.Count(x=>x.enabled&&x.shadowCastingMode!=ShadowCastingMode.Off),camera=CameraState(spec.savedCamera?"exact saved scene camera":"fixed existing ActiveClosePortrait preset"),
                renderers=renderers.Select(RendererState).ToArray()};
            int height=Size,width=spec.savedCamera?Mathf.Max(1,Mathf.RoundToInt(Size*camera.aspect)):Size;
            item.width=width;item.height=height;item.faceViewportRect=ProjectedBounds(renderers.Single(IsFace).bounds);
            var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=4};
            var read=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
            Texture2D png=null,difference=null;var previous=RenderTexture.active;
            try
            {
                if(!rt.Create())throw new InvalidOperationException("Float32 diagnostic render target creation failed.");
                item.renderTargetFormat=rt.graphicsFormat+" MSAA="+rt.antiAliasing;
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
                item.observedGlobalShadowBias=Shader.GetGlobalVector("_ShadowBias");
                item.observedGlobalMainWorldToShadow=Shader.GetGlobalMatrixArray("_MainLightWorldToShadow").SelectMany(Matrix).ToArray();
                var shadowmap=Shader.GetGlobalTexture("_MainLightShadowmapTexture");
                item.observedGlobalMainShadowmapName=shadowmap==null?"<unavailable>":shadowmap.name;
                if(shadowmap!=null){item.observedGlobalMainShadowmapWidth=shadowmap.width;item.observedGlobalMainShadowmapHeight=shadowmap.height;}
                item.observedGlobalMainShadowmapDepthFormat=shadowmap is RenderTexture shadowRt?shadowRt.depthStencilFormat.ToString():"<unavailable or not a RenderTexture>";
                RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,width,height),0,0);read.Apply();
                var pixels=read.GetPixels();item.minimumRgba=Enumerable.Repeat(float.PositiveInfinity,4).ToArray();item.maximumRgba=Enumerable.Repeat(float.NegativeInfinity,4).ToArray();
                foreach(var color in pixels)for(int c=0;c<4;c++)
                {
                    float value=color[c];if(float.IsNaN(value)||float.IsInfinity(value))item.nonfiniteComponents++;
                    item.minimumRgba[c]=Mathf.Min(item.minimumRgba[c],value);item.maximumRgba[c]=Mathf.Max(item.maximumRgba[c],value);
                }
                item.magentaPixels=pixels.Count(x=>x.r>.9f&&x.b>.9f&&x.g<.05f);
                if(item.nonfiniteComponents!=0)throw new InvalidDataException("Nonfinite linear render target readback.");
                if(item.magentaPixels>=100)throw new InvalidDataException("Error-pink diagnostic target; inspect shader compilation before image attribution.");
                string stem=Path.Combine(report.output,spec.name);
                using(var writer=new BinaryWriter(File.Create(stem+".rgba32f")))foreach(var color in pixels)
                {writer.Write(color.r);writer.Write(color.g);writer.Write(color.b);writer.Write(color.a);}
                item.raw=FileIdentity(stem+".rgba32f");
                File.WriteAllBytes(stem+".exr",read.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));item.exr=FileIdentity(stem+".exr");
                png=new Texture2D(width,height,TextureFormat.RGB24,false);png.SetPixels(pixels.Select(x=>x.gamma).ToArray());png.Apply();
                File.WriteAllBytes(stem+".png",png.EncodeToPNG());item.png=FileIdentity(stem+".png");
                if(spec.name.StartsWith("02-",StringComparison.Ordinal))portraitLegacy=(Color[])pixels.Clone();
                else if(!spec.savedCamera&&portraitLegacy!=null)
                {
                    item.comparedWithPortraitLegacy=true;double sum=0,faceSum=0;var delta=new Color[pixels.Length];
                    for(int i=0;i<pixels.Length;i++)
                    {
                        var error=pixels[i]-portraitLegacy[i];error=new Color(Mathf.Abs(error.r),Mathf.Abs(error.g),Mathf.Abs(error.b),Mathf.Abs(error.a));
                        item.maximumRgbaDifferenceVsPortraitLegacy=Mathf.Max(item.maximumRgbaDifferenceVsPortraitLegacy,error.r,error.g,error.b,error.a);
                        sum+=error.r+error.g+error.b;
                        if(item.faceViewportRect.Contains(new Vector2((i%width+.5f)/width,(i/width+.5f)/height)))
                        {faceSum+=error.r+error.g+error.b;item.faceComparisonPixels++;}
                        delta[i]=(error*5).gamma;
                    }
                    item.meanRgbDifferenceVsPortraitLegacy=(float)(sum/(pixels.Length*3));
                    item.faceMeanRgbDifferenceVsPortraitLegacy=item.faceComparisonPixels>0?(float)(faceSum/(item.faceComparisonPixels*3)):0;
                    difference=new Texture2D(width,height,TextureFormat.RGB24,false);difference.SetPixels(delta);difference.Apply();
                    File.WriteAllBytes(stem+"-absolute-difference-x5.png",difference.EncodeToPNG());item.differencePng=FileIdentity(stem+"-absolute-difference-x5.png");
                }
                item.poseSha256After=PoseHash();item.poseUnchanged=item.poseSha256After==report.savedPoseSha256;
                if(!item.poseUnchanged||!item.allRenderersRetainedVisibility||!item.shadowsKeptEnabled)throw new InvalidDataException("An isolation invariant changed.");
                report.captures.Add(item);WriteReport();
                Debug.Log("ENDFIELD_SHADOW_BIAS CAPTURE "+item.name+" effective setting="+item.effectiveDepthBiasSetting+"/"+item.effectiveNormalBiasSetting+" source="+item.biasSource);
            }
            finally
            {
                RenderTexture.active=previous;Object.DestroyImmediate(read);if(png!=null)Object.DestroyImmediate(png);if(difference!=null)Object.DestroyImmediate(difference);
                rt.Release();Object.DestroyImmediate(rt);
            }
        }

        static CameraRecord CameraState(string label)=>new CameraRecord{label=label,position=camera.transform.position,rotation=camera.transform.rotation,
            near=camera.nearClipPlane,far=camera.farClipPlane,fov=camera.fieldOfView,aspect=camera.aspect,orthographic=camera.orthographic,
            view=Matrix(camera.worldToCameraMatrix),projection=Matrix(camera.projectionMatrix)};
        static RendererRecord RendererState(Renderer renderer)=>new RendererRecord{path=PathOf(renderer.transform),castingMode=renderer.shadowCastingMode.ToString(),
            enabled=renderer.enabled,receiveShadows=renderer.receiveShadows,visor=IsVisor(renderer),face=IsFace(renderer),
            materials=renderer.sharedMaterials.Select(x=>x==null?"<null>":AssetDatabase.GetAssetPath(x)).ToArray(),
            materialShadowPassEnabled=renderer.sharedMaterials.Select(x=>x!=null&&x.GetShaderPassEnabled("ShadowCaster")).ToArray(),
            materialSurface=renderer.sharedMaterials.Select(x=>Property(x,"_Surface")).ToArray(),
            materialAlphaClip=renderer.sharedMaterials.Select(x=>Property(x,"_AlphaClip")).ToArray(),
            materialCull=renderer.sharedMaterials.Select(x=>Property(x,"_Cull")).ToArray()};
        static float Property(Material material,string name)=>material!=null&&material.HasProperty(name)?material.GetFloat(name):-999;
        static bool IsVisor(Renderer renderer)=>renderer.name.Contains("cloth_03_lod0")||renderer.name.Contains("cloth_05_lod0");
        static bool IsFace(Renderer renderer)=>renderer.name.Contains("face_01_lod0");
        static string PathOf(Transform transform)=>transform.parent==null?transform.name:PathOf(transform.parent)+"/"+transform.name;
        static float[] Matrix(Matrix4x4 value)=>Enumerable.Range(0,16).Select(i=>value[i]).ToArray();
        static Rect ProjectedBounds(Bounds bounds)
        {
            Vector2 minimum=Vector2.one*float.PositiveInfinity,maximum=Vector2.one*float.NegativeInfinity;
            for(int i=0;i<8;i++)
            {
                var p=camera.WorldToViewportPoint(bounds.center+Vector3.Scale(bounds.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                minimum=Vector2.Min(minimum,p);maximum=Vector2.Max(maximum,p);
            }
            return Rect.MinMaxRect(Mathf.Clamp01(minimum.x),Mathf.Clamp01(minimum.y),Mathf.Clamp01(maximum.x),Mathf.Clamp01(maximum.y));
        }
        static string PoseHash()
        {
            using(var memory=new MemoryStream())
            {
                using(var writer=new BinaryWriter(memory,Encoding.UTF8,true))foreach(var transform in poseTransforms)
                {writer.Write(PathOf(transform));foreach(float value in Matrix(transform.localToWorldMatrix))writer.Write(value);}
                using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(memory.ToArray())).Replace("-","");
            }
        }
        static string Hash(string path){using(var hash=SHA256.Create())using(var file=File.OpenRead(path))return BitConverter.ToString(hash.ComputeHash(file)).Replace("-","");}
        static Identity FileIdentity(string path)=>new Identity{path=Path.GetFullPath(path),sha256=Hash(path)};
        static void Preserve(string path)
        {
            if(string.IsNullOrEmpty(path))return;path=Path.GetFullPath(path);
            if(preservedFiles.ContainsKey(path))return;
            if(!File.Exists(path))throw new FileNotFoundException("Missing evidence input.",path);
            preservedFiles.Add(path,Hash(path));report.inputs.Add(FileIdentity(path));
        }
        static void WriteReport()=>File.WriteAllText(Path.Combine(report.output,"shadow-bias-caster-diagnostic.json"),JsonUtility.ToJson(report,true),new UTF8Encoding(false));
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;
            try
            {
                if(castModes!=null)foreach(var pair in castModes)if(pair.Key!=null)pair.Key.shadowCastingMode=pair.Value;
                if(createdLightData!=null)Object.DestroyImmediate(createdLightData);
                if(key!=null&&keyCaptured){key.shadows=originalShadows;key.shadowBias=originalLightBias;key.shadowNormalBias=originalNormalBias;}
                if(camera!=null&&cameraBackup!=null){camera.CopyFrom(cameraBackup);camera.transform.SetPositionAndRotation(cameraBackup.transform.position,cameraBackup.transform.rotation);}
                if(animators!=null)for(int i=0;i<animators.Length;i++)if(animators[i]!=null)animators[i].enabled=animatorEnabled[i];
                if(originalPipeline!=null){GraphicsSettings.defaultRenderPipeline=originalPipeline;QualitySettings.renderPipeline=originalQuality;}
                if(study!=null)Object.DestroyImmediate(study);if(cameraBackup!=null)Object.DestroyImmediate(cameraBackup.gameObject);
                if(settingsCaptured)ShaderUtil.allowAsyncCompilation=previousAsync;
                if(report!=null)
                {
                    report.completedUtc=DateTime.UtcNow.ToString("O");report.error=error?.ToString()??"";
                    report.assetFilesUnchanged=preservedFiles.All(x=>File.Exists(x.Key)&&Hash(x.Key)==x.Value);
                    report.allPosesUnchanged=report.captures.All(x=>x.poseUnchanged);
                    report.captureComplete=error==null&&report.assetFilesUnchanged&&report.allPosesUnchanged&&report.captures.Count==cases.Count;
                    if(!string.IsNullOrEmpty(report.output))WriteReport();
                }
            }
            catch(Exception cleanup){Debug.LogException(cleanup);error=error??cleanup;}
            if(error!=null)Debug.LogException(error);
            else Debug.Log("ENDFIELD_SHADOW_BIAS CAPTURE COMPLETE; inspect attribution, not a native parity pass. "+report?.output);
            bool complete=report!=null&&report.captureComplete;report=null;
            if(Application.isBatchMode)EditorApplication.Exit(complete?0:1);
        }
    }
}

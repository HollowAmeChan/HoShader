#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Eye = HoShader.ZZZPreview.ZZZEyeForwardRenderChecks;
using Face = HoShader.ZZZPreview.ZZZFaceForwardRenderChecks;
using MatCap = HoShader.ZZZPreview.ZZZMatCapStageRenderChecks;

namespace HoShader.ZZZPreview
{
    public static class ZZZAssetBaseRenderChecks
    {
        const string Root="D:/Unity_Fork/HoShader/",ShaderAsset="Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string Output="D:/ZZZ_unpack/work/material-validation/asset-base-render-report.json";
        const string FaceAsset="Assets/ZZZPreview/Textures/XiaoZhao_Face_D__3732466513175572650.asset";
        const string FaceRaw="Assets/ZZZPreview/External/NativeTextures/XiaoZhao_Face_D__3732466513175572650__CB96702D7300.tex";
        const int Size=192,MapSize=8;
        const float AbsoluteTolerance=.0005f,RelativeTolerance=.00003f;
        static readonly Color Clear=new Color(-8192,-8192,-8192,-8192),Tint=new Color(.72f,.43f,1.18f,.19f);
        static readonly string[] Keywords={"FOG_LINEAR","FOG_EXP","FOG_EXP2","_MAIN_LIGHT_SHADOWS","_MAIN_LIGHT_SHADOWS_CASCADE","_MAIN_LIGHT_SHADOWS_SCREEN","_SHADOWS_SOFT"};
        [Serializable] sealed class Evidence { public string path,sha256; }
        [Serializable] sealed class Result
        {
            public string fixture,family;
            public int debugMode,comparedPixels,coverageMismatches,nonFinitePixels;
            public float maximumAbsoluteError,maximumNormalizedError;
            public Color maximumErrorActual,maximumErrorExpected,firstActual,firstExpected;
            public bool passed,usesEstablishedCompleteInputComparison,provenancePropagationOnly;
        }
        [Serializable] sealed class NativeAsset
        {
            public string path,rawPath,graphicsFormat,rawSha256,assetRawSha256;
            public int width,height,mipCount,payloadBytes,comparedRgbaPixels,comparedFinalPixels,sourceAnisoLevel=5,observedAnisoLevel;
            public bool srgb,payloadMatches,settingsMatch,allNativeQualificationZero;
            public float maximumRgbaError,maximumFinalError;
            public string scope="Actual original BC7 asset payload/settings with independent production 2D RGBA readback at fixed UV/mip0, CPU ordinary Color tint multiplication, and final asset-local Face versus established complete-input route. No PNG resampling or regenerated mips. Does not qualify native lighting/overlay producers, arbitrary sampling or captured pixels.";
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion=1,rendererFeatures,qualifiedNativeMask=0,baseFixtures,overlayFixtures,maskFixtures,finalFixtures,standardFixtures,nativeMaterialMissingFixtures;
            public string status="running",createdAtUtc,unityVersion,graphicsApi,failure;
            public float absoluteTolerance=AbsoluteTolerance,relativeTolerance=RelativeTolerance;
            public string scope="Actual production asset-local MainTex/tint/conditional Overlay consumer. Independent CPU texture/tint/base references and established complete-input differential checks validate once-only Eye LUT/Face nose and Standard asset-to-MatCap routing. Normal fixtures keep native qualification zero. Explicitly labelled propagation-only negative fixtures temporarily supply synthetic broad qualification to prove the replacement source intersects upstream qualification, then restore zero; these are not native-producer evidence. Source availability is a local asset contract, not a native producer claim. No Renderer Feature is installed.";
            public string precision="Controlled constant UV interiors avoid raster branch-boundary ambiguity. Synthetic Point source textures sample independently predicted texels; explicit Overlay and source gradients are distinct. Original BC7 fixed-UV/mip0 values are read through an independent legacy 2D diagnostic, then CPU tinted before comparison. No image threshold is widened.";
            public string sourceContract="SourceMode0 preserves all legacy complete-map routes. Mode1 is Eye/Face asset local; Standard mode1 completes only with explicitly provided off MatCap gate. Mode2 feeds Standard asset base into Stage without synthetic post-overlay maps or auto-OR of group1. Reasons: overlay1/asset2/unsupported4/stageRequired8; actual source missing clears family base1 or Standard32.";
            public List<Evidence> evidence=new List<Evidence>();public List<Result> results=new List<Result>();public NativeAsset originalFace=new NativeAsset();
        }
        sealed class Fixture
        {
            public string family;public Material material;public Mesh mesh;public Camera camera;public int pass;
            public Vector2 uv=new Vector2(.3125f,.6875f),uv3=new Vector2(1.6875f,.1875f);public float overlayScale=1.37f;
            public Color tint=Tint;public bool alternateDiffuse;
        }
        [MenuItem("HoShader/ZZZ/Validate Asset Local Base Forward")]
        public static void Run()
        {
            var r=new Report{createdAtUtc=DateTime.UtcNow.ToString("O"),unityVersion=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};var owned=new List<UnityEngine.Object>();
            try
            {
                PinEvidence(r);Require(QualitySettings.activeColorSpace==ColorSpace.Linear&&SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Asset base fixtures require pinned Linear D3D11.");
                var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;Require(pipeline,"Pinned URP required.");foreach(var data in pipeline.rendererDataList)if(data)r.rendererFeatures+=data.rendererFeatures.Count;Require(r.rendererFeatures==0,"Asset local base must not install Features.");
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);Require(shader&&!ShaderUtil.ShaderHasError(shader),"Production Character shader must compile.");
                var go=Own(owned,new GameObject("ZZZ asset base camera",typeof(Camera)));var camera=go.GetComponent<Camera>();camera.enabled=false;camera.transform.position=new Vector3(0,0,-3.5f);camera.orthographic=true;camera.orthographicSize=1;camera.aspect=1;camera.nearClipPlane=.1f;camera.farClipPlane=15;camera.fieldOfView=60;
                foreach(string family in new[]{"Eye","Face","Standard"})
                {
                    var f=Create(family,shader,camera,owned);ValidateLocalBase(r,f,owned);ValidateMissing(r,f,owned);ValidateCompleteComparison(r,f,owned);
                }
                ValidateStandardRouting(r,shader,camera,owned);
                ValidateOriginalStandardOverlay(r,shader,camera,owned);
                ValidateNativeFace(r,shader,camera,owned);
                Require(!ShaderUtil.ShaderHasError(shader),"Production shader failed during asset-local fixtures.");r.status="passed-asset-local-base-render-validation";
            }
            catch(Exception error){r.status="failed";r.failure=error.ToString();throw;}
            finally{for(int i=owned.Count-1;i>=0;i--)if(owned[i])UnityEngine.Object.DestroyImmediate(owned[i]);Directory.CreateDirectory(Path.GetDirectoryName(Output));File.WriteAllText(Output,JsonUtility.ToJson(r,true));}
            Debug.Log("ZZZ_ASSET_BASE_RENDER "+r.status+" fixtures="+r.results.Count);
        }
        static Fixture Create(string family,Shader shader,Camera camera,List<UnityEngine.Object> owned)
        {
            var m=Own(owned,new Material(shader));var f=new Fixture{family=family,material=m,camera=camera,pass=m.FindPass("ForwardLitCandidate")};Require(f.pass>=0,"Production Forward missing.");
            if(family=="Eye"){var s=Eye.MakeScenario();s.tint=Tint;Eye.Bind(m,s,owned);}
            else if(family=="Face"){var s=Face.MakeScenario();s.tint=Tint;s.head0=Vector4.zero;s.head1=new Vector4(0,0,-1.6f,0);s.head2=new Vector4(.1f,1,.1f,0);Face.Bind(m,s,owned);}
            else{var s=MatCap.MakeScenario(0);s.tint=Tint;s.variant=0;s.provided=31;MatCap.Bind(m,s,owned);m.SetFloat("_ZZZMatCapValueMode",0);}
            foreach(string name in new[]{"_ZZZBaseColorSourceMode","_ZZZBaseColorAssetAvailable","_ZZZBaseColorValueDebug"})Require(m.HasProperty(name),"Asset base property missing: "+name);
            m.SetFloat("_ZZZBaseColorSourceMode",1);m.SetFloat("_ZZZBaseColorAssetAvailable",1);m.SetFloat("_ZZZBaseColorValueDebug",0);m.SetFloat("_UseOverlayTex",0);m.SetFloat("_ZZZOverlayAvailable",0);m.SetFloat("_ZZZStandardPostColorAvailable",0);m.SetFloat("_ZZZMatCapPostOverlayAvailable",0);m.SetFloat("_ZZZGlobalMipBias",0);m.SetFloat("_Cull",0);m.SetFloat("_ZWrite",0);m.SetFloat("_SurfaceType",0);m.SetFloat("_UseVertexColor",0);
            m.SetTexture("_MainTex",Own(owned,Gradient(false)));m.SetTexture("_CharacterOverlayTex",Own(owned,Gradient(true)));
            // Poison inactive synthetic maps and leave both completion flags0:
            // no asset-local result may come from either replacement resource.
            m.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(new Color(8,3,7,.03f))));m.SetTexture("_ZZZMatCapPostOverlayMap",Own(owned,Solid(new Color(4,9,2,.91f))));
            m.SetTextureScale("_MainTex",new Vector2(1.7f,.63f));m.SetTextureOffset("_MainTex",new Vector2(.18f,-.12f));m.SetTextureScale("_LightTex",new Vector2(.59f,1.4f));m.SetTextureOffset("_LightTex",new Vector2(-.13f,.21f));m.SetFloat("_OverlayTexScale",f.overlayScale);
            f.mesh=Own(owned,Quad(f.uv,f.uv3));return f;
        }
        static void SetBaseDebug(Fixture f,int debug)
        {
            f.material.SetFloat("_ZZZBaseColorValueDebug",debug);f.material.SetFloat("_ZZZMatCapValueDebug",0);f.material.SetFloat("_ZZZEyeValueDebug",0);f.material.SetFloat("_ZZZFaceValueDebug",0);f.material.SetFloat("_ZZZStandardValueDebug",0);
        }
        static Color IndependentBase(Fixture f,float useOverlay,bool overlayAvailable)
        {
            Color raw=SampleGradient(f.alternateDiffuse?f.uv3:f.uv,false),t=f.tint.linear;var result=new Color(raw.r*t.r,raw.g*t.g,raw.b*t.b,raw.a);
            if(useOverlay>.5f&&overlayAvailable){Color overlay=SampleGradient(f.uv*f.overlayScale,true);result.r=Mathf.Max(0,result.r+overlay.r-.5f);result.g=Mathf.Max(0,result.g+overlay.g-.5f);result.b=Mathf.Max(0,result.b+overlay.b-.5f);}return result;
        }
        static void ValidateLocalBase(Report r,Fixture f,List<UnityEngine.Object> owned)
        {
            foreach(float colorAlpha in new[]{0f,.19f,1f})
            {
                f.tint.a=colorAlpha;f.material.SetVector("_Color",f.tint);SetBaseDebug(f,2);Check(r,f,"nonwhite-ordinary-Color-alpha"+colorAlpha,2,Draw(f),IndependentBase(f,0,false));r.baseFixtures++;
            }
            foreach(float useOverlay in new[]{Previous(.5f),.5f,Adjacent(.5f),1f})foreach(bool available in new[]{false,true})
            {
                f.material.SetFloat("_UseOverlayTex",useOverlay);f.material.SetFloat("_ZZZOverlayAvailable",available?1:0);SetBaseDebug(f,2);Check(r,f,"overlay-flag"+BitConverter.SingleToInt32Bits(useOverlay)+"-available"+available,2,Draw(f),IndependentBase(f,useOverlay,available));r.overlayFixtures++;
                bool missing=useOverlay>.5f&&!available;SetBaseDebug(f,1);Check(r,f,"overlay-local-status-"+BitConverter.SingleToInt32Bits(useOverlay)+"-"+available,1,Draw(f),new Color(1,missing?1:0,missing?1:0,1),true);r.maskFixtures++;
            }
            f.material.SetFloat("_UseOverlayTex",0);f.material.SetFloat("_ZZZOverlayAvailable",0);f.tint=Tint;f.material.SetVector("_Color",f.tint);
            SetBaseDebug(f,3);Check(r,f,"selected-consumer-once-before-LUT-or-nose",3,Draw(f),IndependentBase(f,0,false));r.baseFixtures++;
            // Flags and data layout can never silently promote producer status.
            SetBaseDebug(f,0);SetFamilyDebug(f,1);Color status=f.family=="Eye"?new Color(0,1023,1,0):f.family=="Face"?new Color(0,511,1,0):new Color(0,63,1,1);Check(r,f,"all-supplied-native-qualified-zero",1,Draw(f),status,true);r.maskFixtures++;SetFamilyDebug(f,0);
        }
        static void ValidateMissing(Report r,Fixture f,List<UnityEngine.Object> owned)
        {
            foreach(string unavailable in new[]{"asset","unsupported","overlay"})
            {
                f.material.SetFloat("_ZZZBaseColorAssetAvailable",unavailable=="asset"?0:1);f.material.SetFloat("_ZZZBaseColorSourceMode",unavailable=="unsupported"?3:1);f.material.SetFloat("_UseOverlayTex",unavailable=="overlay"?1:0);f.material.SetFloat("_ZZZOverlayAvailable",0);
                int reason=unavailable=="asset"?2:unavailable=="unsupported"?4:1;SetBaseDebug(f,1);Check(r,f,"local-missing-"+unavailable,1,Draw(f),new Color(unavailable=="unsupported"?3:1,reason,1,unavailable=="asset"?0:1),true);r.maskFixtures++;
                SetBaseDebug(f,0);SetFamilyDebug(f,1);int bit=f.family=="Standard"?32:1;Color status=f.family=="Eye"?new Color(bit,1023,0,bit):f.family=="Face"?new Color(bit,511,0,bit):new Color(bit,63,0,1);Check(r,f,"family-base-missing-"+unavailable,1,Draw(f),status,true);r.maskFixtures++;SetFamilyDebug(f,0);
            }
            // The default white resource is not evidence of a MainTex binding.
            f.material.SetTexture("_MainTex",null);f.material.SetFloat("_ZZZBaseColorAssetAvailable",0);f.material.SetFloat("_ZZZBaseColorSourceMode",1);f.material.SetFloat("_UseOverlayTex",0);SetBaseDebug(f,1);Check(r,f,"default-white-asset-flag0-unavailable",1,Draw(f),new Color(1,2,1,0),true);r.maskFixtures++;
            f.material.SetTexture("_MainTex",Own(owned,Gradient(false)));f.material.SetFloat("_ZZZBaseColorAssetAvailable",1);SetBaseDebug(f,0);
            if(f.family!="Standard"){f.material.SetFloat("_ZZZBaseColorSourceMode",2);SetBaseDebug(f,1);Check(r,f,"nonstandard-sourceMode2-unsupported",1,Draw(f),new Color(2,4,1,1),true);r.maskFixtures++;f.material.SetFloat("_ZZZBaseColorSourceMode",1);}
        }
        static void ValidateCompleteComparison(Report r,Fixture f,List<UnityEngine.Object> owned)
        {
            foreach(bool overlay in new[]{false,true})
            {
                f.material.SetFloat("_ZZZBaseColorSourceMode",1);f.material.SetFloat("_UseOverlayTex",overlay?1:0);f.material.SetFloat("_ZZZOverlayAvailable",overlay?1:0);SetBaseDebug(f,0);SetFamilyDebug(f,0);Color[] asset=Draw(f);
                Color expected=IndependentBase(f,overlay?1:0,overlay);f.material.SetFloat("_ZZZBaseColorSourceMode",0);f.material.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(expected)));f.material.SetFloat("_ZZZStandardPostColorAvailable",1);f.material.SetFloat("_ZZZMatCapValueMode",0);
                Color[] complete=Draw(f);CheckPixels(r,f,"final-once-"+(overlay?"overlay":"tint")+"-versus-established-completeMap",0,asset,complete,false,true);r.finalFixtures++;
                f.material.SetFloat("_ZZZBaseColorSourceMode",1);f.material.SetFloat("_ZZZStandardPostColorAvailable",0);
            }
            // Mode0 complete-map path must ignore asset source flags entirely.
            f.material.SetFloat("_ZZZBaseColorSourceMode",0);f.material.SetFloat("_ZZZStandardPostColorAvailable",1);f.material.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(new Color(.27f,.61f,.43f,.09f))));f.material.SetFloat("_UseOverlayTex",0);SetBaseDebug(f,0);Color[] first=Draw(f);
            f.material.SetFloat("_ZZZBaseColorAssetAvailable",0);f.material.SetTexture("_MainTex",Own(owned,Solid(new Color(.9f,.11f,.73f,SampleGradient(f.uv,false).a))));Color[] second=Draw(f);CheckPixels(r,f,"sourceMode0-ignores-asset-flag-and-diffuseRGB",0,second,first,false,true);r.finalFixtures++;
        }
        static void ValidateStandardRouting(Report r,Shader shader,Camera camera,List<UnityEngine.Object> owned)
        {
            var f=Create("Standard",shader,camera,owned);f.alternateDiffuse=true;f.material.SetFloat("_SymmetryUV",1);f.material.SetFloat("_ZZZBaseColorSourceMode",2);f.material.SetFloat("_ZZZMatCapValueMode",0);f.material.SetFloat("_ZZZMatCapVariantEnabled",0);f.material.SetFloat("_ZZZMatCapProvidedMask",1);f.material.SetFloat("_UseOverlayTex",1);f.material.SetFloat("_ZZZOverlayAvailable",1);
            SetBaseDebug(f,2);Check(r,f,"standard-UV3-diffuse-rawUV0-scaled-overlay",2,Draw(f),IndependentBase(f,1,true));r.standardFixtures++;
            SetBaseDebug(f,3);Check(r,f,"standard-source2-stageoff-local-base-no-synthetic-map",3,Draw(f),IndependentBase(f,1,true));r.standardFixtures++;
            SetBaseDebug(f,0);f.material.SetFloat("_ZZZMatCapValueDebug",1);Check(r,f,"standard-source2-stageoff-qualified0",1,Draw(f),new Color(1,0,1,0),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapProvidedMask",0);Check(r,f,"source2-does-not-OR-stage-post-bit1",1,Draw(f),new Color(1,1,1,0),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapProvidedMask",31);f.material.SetFloat("_ZZZMatCapVariantEnabled",1);f.material.SetFloat("_ZZZMatCapGlobalEnable",1);f.material.SetFloat("_ZZZOverlayAvailable",0);
            Check(r,f,"real-missing-overlay-clears-stage-post1",1,Draw(f),new Color(3,1,3,0),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapValueDebug",0);f.material.SetFloat("_ZZZStandardValueDebug",1);Check(r,f,"real-missing-overlay-clears-standard32",1,Draw(f),new Color(32,63,0,1),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZStandardValueDebug",0);f.material.SetFloat("_UseOverlayTex",0);f.material.SetFloat("_ZZZBaseColorSourceMode",1);SetBaseDebug(f,1);Check(r,f,"standard-source1-matcap-on-needs-stage",1,Draw(f),new Color(1,8,1,1),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapVariantEnabled",0);f.material.SetFloat("_ZZZMatCapProvidedMask",0);Check(r,f,"standard-source1-off-default-not-evidence",1,Draw(f),new Color(1,8,1,1),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapProvidedMask",1);Check(r,f,"standard-source1-explicit-off-completes",1,Draw(f),new Color(1,0,0,1),true);r.maskFixtures++;
            SetBaseDebug(f,0);f.material.SetFloat("_ZZZStandardValueDebug",1);f.material.SetFloat("_ZZZStandardQualifiedMask",63);f.material.SetFloat("_ZZZMatCapQualifiedMask",0);
            Result unqualifiedOff=Check(r,f,"propagation-only-source1-must-not-inherit-old-qualified32",1,Draw(f),new Color(0,32,1,1),true);unqualifiedOff.provenancePropagationOnly=true;r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapQualifiedMask",1);Result declaredOff=Check(r,f,"propagation-only-source1-explicit-qualified-off-allows32",1,Draw(f),new Color(0,0,1,1),true);declaredOff.provenancePropagationOnly=true;r.maskFixtures++;
            f.material.SetFloat("_ZZZStandardQualifiedMask",0);f.material.SetFloat("_ZZZMatCapQualifiedMask",0);f.material.SetFloat("_ZZZStandardValueDebug",0);
            // Active stage must consume the real base, and source2 alone selects
            // it even while the old independent MatCapValueMode stays0.
            f.material.SetFloat("_ZZZBaseColorSourceMode",2);f.material.SetFloat("_ZZZMatCapVariantEnabled",1);f.material.SetFloat("_ZZZMatCapProvidedMask",31);SetBaseDebug(f,0);f.material.SetFloat("_ZZZMatCapValueDebug",6);Color baseColor=IndependentBase(f,0,false);Check(r,f,"source2-active-Prepare-receives-real-asset-base",6,Draw(f),new Color(baseColor.r,baseColor.g,baseColor.b,1));r.standardFixtures++;
            f.material.SetFloat("_ZZZMatCapValueDebug",1);Check(r,f,"source2-active-stage-required15-unqualified15",1,Draw(f),new Color(15,0,15,0),true);r.maskFixtures++;
            f.material.SetFloat("_ZZZMatCapValueDebug",0);f.material.SetFloat("_ZZZStandardValueDebug",1);f.material.SetFloat("_ZZZStandardQualifiedMask",63);Result unqualifiedStage=Check(r,f,"propagation-only-source2-stage-cannot-inherit-qualified32",1,Draw(f),new Color(0,32,1,1),true);unqualifiedStage.provenancePropagationOnly=true;r.maskFixtures++;
            f.material.SetFloat("_ZZZStandardQualifiedMask",0);f.material.SetFloat("_ZZZStandardValueDebug",0);
            f.material.SetFloat("_ZZZMatCapValueDebug",0);Color[] asset=Draw(f);f.material.SetFloat("_ZZZBaseColorSourceMode",0);f.material.SetFloat("_ZZZMatCapValueMode",1);f.material.SetFloat("_ZZZMatCapPostOverlayAvailable",1);f.material.SetTexture("_ZZZMatCapPostOverlayMap",Own(owned,Solid(baseColor)));Color[] legacyStage=Draw(f);CheckPixels(r,f,"source2-final-vs-established-stage-input",0,asset,legacyStage,false,true);r.standardFixtures++;
        }
        static void ValidateOriginalStandardOverlay(Report r,Shader shader,Camera camera,List<UnityEngine.Object> owned)
        {
            string root="Assets/ZZZPreview/Materials/";
            var assets=AssetDatabase.FindAssets("t:Material",new[]{root.TrimEnd('/')}).Select(AssetDatabase.GUIDToAssetPath).Where(p=>p.Contains("MAT_XiaoZhao_")&&(p.Contains("Body_1__")||p.Contains("Body_2__")||p.Contains("Hair_T__")||p.Contains("Weapon__"))).ToArray();Require(assets.Length==4,"Exactly four installed Standard materials required.");
            foreach(string asset in assets)
            {
                var source=AssetDatabase.LoadAssetAtPath<Material>(asset);Require(source&&source.GetFloat("_UseOverlayTex")==1,"Original Standard requested Overlay must remain1.");var m=Own(owned,new Material(source));var f=new Fixture{family="InstalledStandard",material=m,camera=camera,pass=m.FindPass("ForwardLitCandidate"),mesh=Own(owned,Quad(new Vector2(.3125f,.6875f),new Vector2(1.6875f,.1875f)))};
                m.SetFloat("_ZZZStandardInputs",1);m.SetFloat("_ZZZStandardValueMode",1);m.SetFloat("_ZZZStandardProvidedMask",63);m.SetFloat("_ZZZStandardQualifiedMask",0);m.SetFloat("_ZZZStandardHairInputs",0);m.SetFloat("_ZZZBaseColorSourceMode",2);m.SetFloat("_ZZZBaseColorAssetAvailable",1);m.SetFloat("_ZZZOverlayAvailable",0);m.SetFloat("_ZZZMatCapProvidedMask",31);m.SetFloat("_ZZZMatCapQualifiedMask",0);m.SetFloat("_ZZZMatCapVariantEnabled",1);m.SetFloat("_ZZZMatCapGlobalEnable",1);m.SetFloat("_ZZZBaseColorValueDebug",1);m.SetFloat("_ZZZMatCapValueDebug",0);m.SetFloat("_ZZZStandardValueDebug",0);m.SetFloat("_Cull",0);m.SetFloat("_ZWrite",0);m.SetFloat("_SrcBlend",1);m.SetFloat("_DstBlend",0);m.SetFloat("_AlphaSrcBlend",1);m.SetFloat("_AlphaDstBlend",0);
                Check(r,f,Path.GetFileNameWithoutExtension(asset)+"-original-overlay1-still-missing",1,Draw(f),new Color(2,1,1,1),true);Require(m.GetFloat("_UseOverlayTex")==1&&source.GetFloat("_UseOverlayTex")==1,"Test must not disable the native Overlay request.");r.nativeMaterialMissingFixtures++;
            }
        }
        static void ValidateNativeFace(Report r,Shader shader,Camera camera,List<UnityEngine.Object> owned)
        {
            var texture=AssetDatabase.LoadAssetAtPath<Texture2D>(FaceAsset);Require(texture,"Original Face_D Texture2D asset missing.");string rawPath=Path.Combine(Directory.GetParent(Application.dataPath).FullName,FaceRaw);byte[] raw=File.ReadAllBytes(rawPath),assetRaw=texture.GetRawTextureData<byte>().ToArray();
            var native=new NativeAsset{path=FaceAsset,rawPath=rawPath,graphicsFormat=texture.graphicsFormat.ToString(),width=texture.width,height=texture.height,mipCount=texture.mipmapCount,payloadBytes=raw.Length,observedAnisoLevel=texture.anisoLevel,srgb=GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat),rawSha256=HashBytes(raw),assetRawSha256=HashBytes(assetRaw),payloadMatches=raw.SequenceEqual(assetRaw),settingsMatch=texture.format==TextureFormat.BC7&&texture.width==2048&&texture.height==2048&&texture.mipmapCount==12&&texture.filterMode==FilterMode.Bilinear&&texture.wrapModeU==TextureWrapMode.Repeat&&texture.wrapModeV==TextureWrapMode.Repeat&&texture.anisoLevel==5&&texture.mipMapBias==0};r.originalFace=native;Require(native.payloadMatches&&native.settingsMatch&&native.srgb&&native.rawSha256=="54d21224e37f0268e98a34bc6f904242b8f441c3923bb2b343a510ac44b5d110","Original Face_D payload/settings mismatch.");
            var f=Create("Face",shader,camera,owned);f.material.SetTexture("_MainTex",texture);f.material.SetTextureScale("_MainTex",new Vector2(1.73f,.61f));f.material.SetTextureOffset("_MainTex",new Vector2(.23f,-.18f));
            foreach(Vector2 uv in new[]{new Vector2(.3125f,.6875f),new Vector2(.5625f,.4375f),new Vector2(.8125f,.1875f)})
            {
                f.mesh.uv=Enumerable.Repeat(uv,4).ToArray();f.uv=uv;f.material.SetFloat("_UseOverlayTex",0);f.material.SetFloat("_ZZZBaseColorSourceMode",0);f.material.SetFloat("_ZZZStandardPostColorAvailable",0);f.material.SetVector("_Color",Vector4.one);SetBaseDebug(f,0);f.material.SetFloat("_ZZZFaceValueDebug",2);Color[] original=Draw(f);
                f.material.SetFloat("_ZZZFaceValueDebug",0);f.material.SetFloat("_ZZZBaseColorSourceMode",1);f.material.SetVector("_Color",Tint);SetBaseDebug(f,2);Color[] tinted=Draw(f);Color linear=Tint.linear;var expected=new Color[original.Length];for(int i=0;i<original.Length;i++){Color sample=original[i];expected[i]=Covered(sample)?new Color(sample.r*linear.r,sample.g*linear.g,sample.b*linear.b,sample.a):sample;}
                Result rgba=CheckPixels(r,f,"original-BC7-Face_D-independentRGBA-uv"+uv,2,tinted,expected);native.comparedRgbaPixels+=rgba.comparedPixels;native.maximumRgbaError=Mathf.Max(native.maximumRgbaError,rgba.maximumAbsoluteError);
                Color supplied=expected.First(Covered);f.material.SetFloat("_ZZZBaseColorValueDebug",0);Color[] assetFinal=Draw(f);f.material.SetFloat("_ZZZBaseColorSourceMode",0);f.material.SetFloat("_ZZZStandardPostColorAvailable",1);f.material.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(supplied)));Color[] complete=Draw(f);Result final=CheckPixels(r,f,"original-BC7-Face_D-final-controlled-light-vs-complete-uv"+uv,0,assetFinal,complete,false,true);native.comparedFinalPixels+=final.comparedPixels;native.maximumFinalError=Mathf.Max(native.maximumFinalError,final.maximumAbsoluteError);f.material.SetFloat("_ZZZStandardPostColorAvailable",0);
            }
            native.allNativeQualificationZero=f.material.GetFloat("_ZZZFaceQualifiedMask")==0&&f.material.GetFloat("_ZZZStandardQualifiedMask")==0;Require(native.allNativeQualificationZero,"Original asset completion must not qualify native globals.");
        }
        static void SetFamilyDebug(Fixture f,int value){f.material.SetFloat(f.family=="Eye"?"_ZZZEyeValueDebug":f.family=="Face"?"_ZZZFaceValueDebug":"_ZZZStandardValueDebug",value);}
        static Result Check(Report r,Fixture f,string name,int debug,Color[] actual,Color expected,bool exact=false)=>CheckPixels(r,f,name,debug,actual,Enumerable.Repeat(expected,actual.Length).ToArray(),exact);
        static Result CheckPixels(Report report,Fixture f,string name,int debug,Color[] actual,Color[] expected,bool exact=false,bool established=false)
        {
            var result=new Result{fixture=name,family=f.family,debugMode=debug,usesEstablishedCompleteInputComparison=established};
            for(int y=8;y<Size-8;y+=2)for(int x=8;x<Size-8;x+=2)
            {
                // Quad coverage is deliberately far from its raster edges.
                if(x<Size*.15f||x>Size*.85f||y<Size*.15f||y>Size*.85f)continue;
                Color a=actual[y*Size+x],b=expected[y*Size+x];if(result.comparedPixels==0){result.firstActual=a;result.firstExpected=b;}result.comparedPixels++;if(!Covered(a)||!Covered(b))result.coverageMismatches++;if(!Finite(a)||!Finite(b)){result.nonFinitePixels++;continue;}
                float error=MaxError(a,b),normalized=0;for(int c=0;c<4;c++){float delta=Mathf.Abs(a[c]-b[c]);normalized=Mathf.Max(normalized,exact?(delta==0?0:float.MaxValue):delta/(AbsoluteTolerance+RelativeTolerance*Mathf.Abs(b[c])));}result.maximumNormalizedError=Mathf.Max(result.maximumNormalizedError,normalized);if(error>result.maximumAbsoluteError){result.maximumAbsoluteError=error;result.maximumErrorActual=a;result.maximumErrorExpected=b;}
            }
            result.passed=result.comparedPixels>100&&result.coverageMismatches==0&&result.nonFinitePixels==0&&result.maximumNormalizedError<=1;report.results.Add(result);Require(result.passed,f.family+"/"+name+": error="+result.maximumAbsoluteError+" normalized="+result.maximumNormalizedError+" coverage="+result.coverageMismatches);return result;
        }
        static Color Texel(int x,int y,bool overlay)
        {
            float u=x/(MapSize-1f),v=y/(MapSize-1f);return overlay?new Color(.51f+.37f*v,.53f+.29f*u,.47f+.41f*v,.11f):new Color(.15f+.65f*u,.23f+.51f*v,.31f+.27f*u+.13f*v,.17f+.63f*u);
        }
        static Color SampleGradient(Vector2 uv,bool overlay){int x=(Mathf.FloorToInt(uv.x*MapSize)%MapSize+MapSize)%MapSize,y=(Mathf.FloorToInt(uv.y*MapSize)%MapSize+MapSize)%MapSize;return Texel(x,y,overlay);}
        static Texture2D Gradient(bool overlay){var texture=new Texture2D(MapSize,MapSize,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};var pixels=new Color[MapSize*MapSize];for(int y=0;y<MapSize;y++)for(int x=0;x<MapSize;x++)pixels[y*MapSize+x]=Texel(x,y,overlay);texture.SetPixels(pixels);texture.Apply(false,false);return texture;}
        static Texture2D Solid(Color c){var texture=new Texture2D(2,2,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Repeat};texture.SetPixels(Enumerable.Repeat(c,4).ToArray());texture.Apply(false,false);return texture;}
        static Mesh Quad(Vector2 uv,Vector2 uv3){var mesh=new Mesh{vertices=new[]{new Vector3(-.9f,-.9f,0),new Vector3(.9f,-.9f,0),new Vector3(.9f,.9f,0),new Vector3(-.9f,.9f,0)},normals=Enumerable.Repeat(Vector3.forward,4).ToArray(),tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray(),colors=Enumerable.Repeat(new Color(64.25f/255f,.7f,16f/255f,.17f),4).ToArray(),uv=Enumerable.Repeat(uv,4).ToArray(),triangles=new[]{0,2,1,0,3,2}};mesh.SetUVs(3,Enumerable.Repeat(uv3,4).ToList());mesh.SetUVs(5,Enumerable.Repeat(Vector3.zero,4).ToList());mesh.RecalculateBounds();return mesh;}
        static Color[] Draw(Fixture f)
        {
            RenderTexture previous=RenderTexture.active;Matrix4x4 savedView=Shader.GetGlobalMatrix("unity_MatrixV"),savedProjection=Shader.GetGlobalMatrix("glstate_matrix_projection");string[] names={"_WorldSpaceCameraPos","_MainLightPosition","_MainLightColor","unity_LightData"};var globals=names.Select(Shader.GetGlobalVector).ToArray();var keywords=Keywords.Select(Shader.IsKeywordEnabled).ToArray();var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=1};var pixels=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);var commands=new CommandBuffer{name="ZZZ actual asset base Forward fixture"};
            try{target.Create();commands.SetRenderTarget(target);commands.SetViewport(new Rect(0,0,Size,Size));commands.ClearRenderTarget(true,true,Clear);commands.SetViewProjectionMatrices(f.camera.worldToCameraMatrix,f.camera.projectionMatrix);commands.SetGlobalVector("_WorldSpaceCameraPos",new Vector4(f.camera.transform.position.x,f.camera.transform.position.y,f.camera.transform.position.z,1));commands.SetGlobalVector("_MainLightPosition",new Vector4(0,0,1,0));commands.SetGlobalVector("_MainLightColor",Vector4.one);commands.SetGlobalVector("unity_LightData",new Vector4(0,0,1,0));foreach(string keyword in Keywords)commands.DisableShaderKeyword(keyword);commands.DrawMesh(f.mesh,Matrix4x4.identity,f.material,0,f.pass);Graphics.ExecuteCommandBuffer(commands);RenderTexture.active=target;pixels.ReadPixels(new Rect(0,0,Size,Size),0,0);pixels.Apply(false,false);return pixels.GetPixels();}
            finally{Shader.SetGlobalMatrix("unity_MatrixV",savedView);Shader.SetGlobalMatrix("glstate_matrix_projection",savedProjection);for(int i=0;i<names.Length;i++)Shader.SetGlobalVector(names[i],globals[i]);for(int i=0;i<Keywords.Length;i++)if(keywords[i])Shader.EnableKeyword(Keywords[i]);else Shader.DisableKeyword(Keywords[i]);RenderTexture.active=previous;commands.Release();target.Release();UnityEngine.Object.DestroyImmediate(pixels);UnityEngine.Object.DestroyImmediate(target);}
        }
        static void PinEvidence(Report r){foreach(string path in new[]{Root+"ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader",Root+"ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZBaseColor.hlsl",Root+"ZZZ_URP/Runtime/Shaders/Character/Includes/ZZZBaseColorMaterialBindings.hlsl"})r.evidence.Add(new Evidence{path=path,sha256=HashBytes(File.ReadAllBytes(path))});}
        static float Previous(float v)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(v)-1);static float Adjacent(float v)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(v)+1);
        static bool Covered(Color c)=>c.r>-4096;static bool Finite(Color c){for(int i=0;i<4;i++)if(float.IsNaN(c[i])||float.IsInfinity(c[i]))return false;return true;}static float MaxError(Color a,Color b)=>Mathf.Max(Mathf.Abs(a.r-b.r),Mathf.Abs(a.g-b.g),Mathf.Abs(a.b-b.b),Mathf.Abs(a.a-b.a));
        static string HashBytes(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
        static T Own<T>(List<UnityEngine.Object> owned,T value)where T:UnityEngine.Object{value.hideFlags=HideFlags.HideAndDontSave;owned.Add(value);return value;}
        static void Require(bool value,string message){if(!value)throw new InvalidOperationException(message);}
    }
}
#endif

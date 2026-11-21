#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Experimental.Rendering;
using Stage = HoShader.ZZZPreview.ZZZMatCapStageChecks;

namespace HoShader.ZZZPreview
{
    // Real production Texture2DArray sampling, never a flattened substitute.
    public static class ZZZMatCapStageRenderChecks
    {
        const string Root="D:/Unity_Fork/HoShader/";
        const string ShaderAsset="Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string ShaderDisk=Root+"ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string IncludeRoot=Root+"ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string Output="D:/ZZZ_unpack/work/material-validation/matcap-stage-render-report.json";
        const string TextureRoot="Assets/ZZZPreview/Textures/";
        const string ExternalRoot="Assets/ZZZPreview/External/NativeTextures/";
        const int Size=256,ArraySize=64,ArrayLayers=50;
        const float AbsoluteTolerance=.0005f,RelativeTolerance=.00003f;
        static readonly Color Clear=new Color(-8192,-8192,-8192,-8192);
        static readonly string[] Keywords={"FOG_LINEAR","FOG_EXP","FOG_EXP2","_MAIN_LIGHT_SHADOWS","_MAIN_LIGHT_SHADOWS_CASCADE","_MAIN_LIGHT_SHADOWS_SCREEN","_SHADOWS_SOFT"};
        static readonly string[] PaletteNames={"ShallowTint","ShallowFadeTint","ShadowTint","ShadowFadeTint","FrontTint","SssTint"};
        static readonly Dictionary<string,Texture2DArray> ArrayCache=new Dictionary<string,Texture2DArray>();
        [Serializable] sealed class Evidence { public string path,sha256; }
        [Serializable] sealed class Result
        {
            public string fixture;
            public int debugMode,comparedPixels,coverageMismatches,nonFinitePixels,excludedLodBoundaryPixels;
            public int distinguishesWrongMip0,distinguishesWrongSampler;
            public float maximumAbsoluteError,maximumNormalizedError,minimumPredictedLod=100,maximumPredictedLod=-100;
            public Color maximumErrorActual,maximumErrorExpected;
            public bool perspective,passed;
        }
        [Serializable] sealed class CompressedSource
        {
            public string assetPath,rawPath,rawSha256,assetRawSha256,graphicsFormat;
            public int width,height,mipCount,arrayLayer,payloadBytes,copiedMips;
            public bool srgb,sourcePayloadMatches,arrayMetadataMatches,destinationCpuBytesVerified;
        }
        [Serializable] sealed class CompressedGpuComparison
        {
            public string sourceAsset,arrayGraphicsFormat,sourceGraphicsFormat;
            public string scope="Actual production array debug5 RGBA versus independent original Texture2D MainTex sampling through Face debug2 diagnostic. Constant UV(.5,.5), view-space Z normal, no refraction/time motion, matched Bilinear/Repeat/aniso/mip bias and sRGB make both reads mip0. This verifies the supplied GPU resource path, not the native layer allocator, producer or captured pixels.";
            public int arrayLayer,mip,comparedPixels,coverageMismatches,nonFinitePixels;
            public float maximumAbsoluteError,maximumNormalizedError,maximumRedError,maximumGreenError,maximumBlueError,maximumAlphaError;
            public Color firstArraySample,firstOriginal2DSample;
            public bool matchingSampler,matchingSrgb,nativeQualificationZero,passed;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion=1,rendererFeatures,qualifiedNativeMask=0,stageFixtures,conditionalFixtures,samplerFixtures,lodFixtures,hairFixtures,standardIntegrationFixtures,compressedArrayFixtures;
            public string status="running",createdAtUtc,unityVersion,graphicsApi,failure;
            public bool readbackRowsIncreaseWithWorldY,reversedWindingIsFrontFacing;
            public float absoluteTolerance=AbsoluteTolerance,relativeTolerance=RelativeTolerance;
            public string scope="Actual Character Forward supplied MatCap array stage, real typed Texture2DArray with its own sampler and implicit LOD, independent C# stage contract/instruction oracle. Synthetic rows, maps, masks, times, head bases and layer order never qualify native producers. Native layer allocator, author-slot packing, original sampler lifetime, capture pixels and deferred pipeline remain unqualified; no Renderer Feature is installed.";
            public string precision="D3D11 8-bit viewport snapping and rounded 8-bit bilinear fractions follow previously qualified Forward fixtures. Unequal solid mip colors isolate implicit nearest-mip selection; pixels near LOD rounding boundaries are excluded with counts. No fixed production LOD, borrowed diffuse sampler, widened threshold or flattened texture is used.";
            public string compressedCopy="Installed native BC7 Texture2D assets are checked against original compressed .tex payloads, copied per mip to a compatible sRGB array via Graphics.CopyTexture without resampling or mip regeneration, then sampled by the actual production array consumer. CPU destination bytes are claimed only when directly compared; GPU byte identity is not inferred merely from compatible metadata.";
            public List<Evidence> evidence=new List<Evidence>();
            public List<CompressedSource> compressedSources=new List<CompressedSource>();
            public List<CompressedGpuComparison> compressedGpuComparisons=new List<CompressedGpuComparison>();
            public List<Result> results=new List<Result>();
        }
        internal sealed class Scenario
        {
            public int region;
            public Color diffuse=new Color(.31f,.59f,.83f,.43f),post=new Color(.23f,.57f,.82f,.13f),auxiliary=new Color(.37f,.44f,.2f,1),tint=new Color(1.16f,.73f,.54f,.67f);
            public float mode=1,variant=1,global=1,hair,emission=1,useMask=1,ignoreTime=1,timeA=-.7f,timeB=2.3f;
            public float provided=31,qualified=0,arrayAvailable=1,samplerAvailable=1,postAvailable=1,headProvided=1;
            public Vector4 head0=new Vector4(.3f,-.1f,-.8f,0),head1=new Vector4(-.2f,.4f,-1.4f,0);
            public Vector4[] refract=new Vector4[5],tintRows=new Vector4[5],layer=new Vector4[5],blend=new Vector4[5];
            public bool gradientArray,unequalMips;
            public FilterMode arrayFilter=FilterMode.Bilinear;
            public TextureWrapMode arrayWrap=TextureWrapMode.Clamp;
            public int depth=ArrayLayers;
            public float diffuseMipBias;
        }
        sealed class Triangle
        {
            public Mesh mesh;public Matrix4x4 model;
            public Vector3[] world,normals,additional;
            public Vector2[] uv,uv3;
            public Color[] colors;
        }
        struct Surface { public Vector3 position,normal;public Vector2 uv; }
        sealed class DrawContext
        {
            public Camera camera;public Triangle triangle;public Scenario scenario;public Vector4[] projected;
            public Vector3 Weights(int x,int y,bool rowsUp)
            {
                int worldY=rowsUp?y:Size-1-y;var screen=Barycentric(new Vector2(2f*(x+.5f)/Size-1,2f*(worldY+.5f)/Size-1),projected[0],projected[1],projected[2]);
                var w=new Vector3(screen.x/projected[0].w,screen.y/projected[1].w,screen.z/projected[2].w);return w/(w.x+w.y+w.z);
            }
        }
        [MenuItem("HoShader/ZZZ/Validate Supplied MatCap Array Forward")]
        public static void Run()
        {
            var report=new Report{createdAtUtc=DateTime.UtcNow.ToString("O"),unityVersion=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};var owned=new List<UnityEngine.Object>();ArrayCache.Clear();
            try
            {
                PinEvidence(report);Require(QualitySettings.activeColorSpace==ColorSpace.Linear,"MatCap fixture requires Linear color space.");Require(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"MatCap array fixture requires D3D11.");
                Require(SystemInfo.supports2DArrayTextures,"Texture2DArray unsupported.");var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;Require(pipeline,"Pinned URP required.");foreach(var renderer in pipeline.rendererDataList)if(renderer)report.rendererFeatures+=renderer.rendererFeatures.Count;Require(report.rendererFeatures==0,"No Renderer Features may be installed.");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                foreach(string asset in new[]{"Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZMatCapMaterialBindings.hlsl","Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/Includes/ZZZMatCapStage.hlsl",ShaderAsset})AssetDatabase.ImportAsset(asset,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);Require(shader&&!ShaderUtil.ShaderHasError(shader),"Production shader must compile.");ShaderUtil.ClearCachedData(shader);var material=Own(owned,new Material(shader));int pass=material.FindPass("ForwardLitCandidate");Require(pass>=0,"Production Forward missing.");
                var go=Own(owned,new GameObject("ZZZ MatCap array fixture camera",typeof(Camera)));var camera=go.GetComponent<Camera>();camera.enabled=false;camera.transform.position=new Vector3(0,0,-3.5f);camera.orthographic=true;camera.orthographicSize=1;camera.aspect=1;camera.fieldOfView=60;camera.nearClipPlane=.1f;camera.farClipPlane=15;
                var s=MakeScenario(0);Bind(material,s,owned);SetDebug(material,1);var probes=new[]{Own(owned,Corner(false)),Own(owned,Corner(true))};var pixels=probes.Select(m=>Draw(camera,m,Matrix4x4.identity,material,pass)).ToArray();bool a=pixels[0].Any(Covered),b=pixels[1].Any(Covered);Require(a!=b,"Back winding probe failed.");report.reversedWindingIsFrontFacing=b;var probe=pixels[b?1:0];bool lower=Covered(probe[(Size/8)*Size+Size/8]),upper=Covered(probe[(Size-Size/8-1)*Size+Size/8]);Require(lower!=upper,"Readback Y orientation probe failed.");report.readbackRowsIncreaseWithWorldY=lower;
                foreach(bool perspective in new[]{false,true})
                {
                    camera.orthographic=!perspective;var triangle=MakeTriangle(camera,Matrix4x4.identity,perspective,b,owned);
                    for(int row=0;row<5;row++)foreach(float mode in new[]{0f,1f,2f})
                    {
                        s=MakeScenario(row);s.blend[row].y=mode;Bind(material,s,owned);
                        foreach(int debug in new[]{1,2,3,4,5,6}){SetDebug(material,debug);Check(report,(perspective?"perspective":"ortho")+"-row"+row+"-blend"+mode+"-debug"+debug,debug,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass));report.stageFixtures++;}
                    }
                }
                camera.orthographic=false;var t=MakeTriangle(camera,Matrix4x4.identity,true,b,owned);
                ValidateBoundaries(report,camera,t,material,pass,owned);
                ValidateConditional(report,camera,t,material,pass,owned);
                ValidateSamplersAndLod(report,camera,t,material,pass,owned);
                ValidateHair(report,camera,t,material,pass,owned);
                ValidateStandardIntegration(report,camera,t,material,pass,owned);
                ValidateCompressedArray(report,camera,t,material,pass,owned);
                Require(!ShaderUtil.ShaderHasError(shader),"Production shader failed during MatCap draws.");Require(material.GetFloat("_ZZZMatCapQualifiedMask")==0,"Synthetic array cannot qualify native producers.");report.status="passed-matcap-stage-forward-render-validation";
            }
            catch(Exception error){report.status="failed";report.failure=error.ToString();throw;}
            finally{for(int i=owned.Count-1;i>=0;i--)if(owned[i])UnityEngine.Object.DestroyImmediate(owned[i]);ArrayCache.Clear();Directory.CreateDirectory(Path.GetDirectoryName(Output));File.WriteAllText(Output,JsonUtility.ToJson(report,true));}
            Debug.Log("ZZZ_MATCAP_STAGE_RENDER "+report.status+" fixtures="+report.results.Count);
        }
        internal static Scenario MakeScenario(int region)
        {
            var s=new Scenario{region=region};for(int r=0;r<5;r++)
            {
                s.refract[r]=new Vector4(.63f+r*.07f,.81f-r*.045f,.04f+r*.013f,-.03f+r*.021f);s.tintRows[r]=new Vector4(.61f+r*.11f,1.13f-r*.09f,.47f+r*.085f,0);
                s.layer[r]=new Vector4(r,.71f+r*.13f,.83f-r*.07f,.019f+r*.011f);s.blend[r]=new Vector4(-.031f+r*.008f,r%3,1,.17f+r*.04f);
            }return s;
        }
        static void SetDebug(Material material,int debug)=>material.SetFloat("_ZZZMatCapValueDebug",debug);
        internal static void Bind(Material m,Scenario s,List<UnityEngine.Object> owned,Texture2DArray suppliedArray=null)
        {
            foreach(string property in new[]{"_ZZZMatCapValueMode","_ZZZMatCapValueDebug","_ZZZMatCapProvidedMask","_ZZZMatCapQualifiedMask","_ZZZMatCapPostOverlayMap","_ZZZMatCapPostOverlayAvailable","_ZZZMatCapArray","_ZZZMatCapArrayAvailable","_ZZZMatCapSamplerAvailable","_ZZZMatCapRefractST4","_ZZZMatCapTint4","_ZZZMatCapLayerColorAlphaU4","_ZZZMatCapVBlendRefractDepth4"})Require(m.HasProperty(property),"MatCap binding missing: "+property);
            foreach(string property in new[]{"_ZZZEyeInputs","_ZZZEyeValueMode","_ZZZFaceEyeInputs","_ZZZFaceValueMode","_ZZZStandardQualifiedMask","_ZZZStandardValueDebug","_ZZZDebugView","_ZZZLightingDebug","_UseNormalMap","_UseVertexColor","_UseOverlayTex","_DoubleSided","_SymmetryUV","_SurfaceType"})m.SetFloat(property,0);
            m.DisableKeyword("_MATCAP_ON");m.SetFloat("_ZZZStandardInputs",1);m.SetFloat("_ZZZStandardValueMode",1);m.SetFloat("_ZZZStandardProvidedMask",63);m.SetFloat("_ZZZStandardPostColorAvailable",1);m.SetFloat("_ZZZStandardHairInputs",s.hair);m.SetFloat("_ZZZStandardHairHeadProvided",s.headProvided);m.SetFloat("_ZZZStandardHairHeadQualified",0);m.SetVector("_ZZZStandardHairHead0",s.head0);m.SetVector("_ZZZStandardHairHead1",s.head1);
            m.SetFloat("_ZZZMatCapValueMode",s.mode);m.SetFloat("_ZZZMatCapValueDebug",0);m.SetFloat("_ZZZMatCapProvidedMask",s.provided);m.SetFloat("_ZZZMatCapQualifiedMask",s.qualified);m.SetFloat("_ZZZMatCapPostOverlayAvailable",s.postAvailable);m.SetFloat("_ZZZMatCapArrayAvailable",s.arrayAvailable);m.SetFloat("_ZZZMatCapSamplerAvailable",s.samplerAvailable);
            m.SetFloat("_ZZZMatCapVariantEnabled",s.variant);m.SetFloat("_ZZZMatCapGlobalEnable",s.global);m.SetFloat("_ZZZMatCapIgnoreTimeScale",s.ignoreTime);m.SetFloat("_ZZZMatCapTimeA",s.timeA);m.SetFloat("_ZZZMatCapTimeB",s.timeB);m.SetFloat("_Emission",s.emission);m.SetFloat("_UseMatCapMask",s.useMask);m.SetFloat("_ZZZGlobalMipBias",s.diffuseMipBias);
            m.SetVector("_Color",s.tint);m.SetTexture("_MainTex",Own(owned,Solid(s.diffuse)));m.SetTexture("_ZZZMatCapPostOverlayMap",Own(owned,Solid(s.post)));m.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(s.post)));
            // Native A emission-mask boundary fixtures require exact source
            // texels; point sampling avoids turning a texture filter residual
            // around .2 into a different material branch. The MatCap array keeps
            // its own independently chosen sampler, exercised separately below.
            m.GetTexture("_MainTex").filterMode=FilterMode.Point;m.GetTexture("_MainTex").wrapMode=TextureWrapMode.Repeat;
            m.SetTexture("_LightTex",Own(owned,Solid(new Color(.501999975f,.501999975f,.5f,1))));m.SetFloat("_BumpScale",0);m.SetTexture("_OtherDataTex",Own(owned,Solid(new Color((4-s.region+.5f)/5f,.23f,.61f,1))));m.SetTexture("_OtherDataTex2",Own(owned,Solid(s.auxiliary)));
            Texture2DArray array=suppliedArray;
            if(!array){string key=s.depth+"/"+s.gradientArray+"/"+s.unequalMips+"/"+s.arrayFilter+"/"+s.arrayWrap;if(!ArrayCache.TryGetValue(key,out array)){array=Own(owned,Array(s));ArrayCache.Add(key,array);}}
            m.SetTexture("_ZZZMatCapArray",array);
            m.SetFloat("_Cull",2);m.SetFloat("_ZWrite",0);m.SetFloat("_SrcBlend",1);m.SetFloat("_DstBlend",0);m.SetFloat("_AlphaSrcBlend",1);m.SetFloat("_AlphaDstBlend",0);
            for(int row=0;row<5;row++){m.SetVector("_ZZZMatCapRefractST"+row,s.refract[row]);m.SetVector("_ZZZMatCapTint"+row,s.tintRows[row]);m.SetVector("_ZZZMatCapLayerColorAlphaU"+row,s.layer[row]);m.SetVector("_ZZZMatCapVBlendRefractDepth"+row,s.blend[row]);string suffix=row==0?"":(row+1).ToString();m.SetFloat("_AlbedoSmoothness"+suffix,.13f);m.SetFloat("_HighlightShape"+suffix,0);m.SetFloat("_ShapeSoftness"+suffix,.13f);m.SetFloat("_SpecularRange"+suffix,1);m.SetFloat("_ToonSpecular"+suffix,.02f);m.SetFloat("_ModelSize"+suffix,1);m.SetVector("_ShallowColor"+suffix,Vector4.one);m.SetVector("_ShadowColor"+suffix,new Vector4(.6f,.7f,.8f,1));m.SetVector("_SpecularColor"+suffix,new Vector4(.7f,.8f,.9f,1));m.SetVector("_EmissionColor"+suffix,new Vector4(.11f,.07f,.13f,1));}
            m.SetFloat("_SkinMatId",-1);m.SetFloat("_Metallic",.37f);m.SetFloat("_Glossiness",.7f);m.SetFloat("_SpecIntensity",.23f);m.SetFloat("_ReceiveShadows",.83f);m.SetFloat("_ShadowColorFadeByZ",.7f);m.SetFloat("_Override",0);m.SetVector("_DecolorizationContrast",new Vector4(1,1,0,0));
            m.SetVector("_ZZZStandardActorPositionRadius",new Vector4(.9f,1.8f,-3.8f,5.2f));m.SetVector("_ZZZStandardActorColor7",new Vector4(1.35f,.82f,.61f,.72f));m.SetVector("_ZZZStandardActor8_13_EntityY_PackedW",new Vector4(.84f,.73f,.68f,.23f));m.SetVector("_ZZZStandardAvatarMainColor",new Vector4(.53f,.91f,1.21f,.76f));m.SetVector("_ZZZStandardAmbientGradientShape",new Vector4(.13f,-.19f,.08f,.09f));m.SetVector("_ZZZStandardAmbientGradientColor",new Vector4(.72f,1.12f,.45f,.37f));m.SetVector("_ZZZStandardCharacterAmbientBlackCanvas",new Vector4(.11f,.09f,.16f,0));m.SetVector("_ZZZStandardLightTonemap",new Vector4(.18f,2.2f,0,0));m.SetVector("_ZZZStandardShadowState",new Vector4(1,1,.64f,-.31f));m.SetVector("_ZZZStandardActorAmbientSkin",new Vector4(.13f,.07f,.04f,0));m.SetVector("_ZZZStandardActorAmbientOther",new Vector4(.03f,.12f,.09f,0));
            for(int p=0;p<6;p++){m.SetVector("_ZZZStandardPost"+PaletteNames[p],new Vector4(.42f+p*.12f,.94f-p*.075f,.56f+p*.08f,.13f));m.SetVector("_ZZZStandardSkin"+PaletteNames[p],new Vector4(.91f-p*.07f,.38f+p*.095f,1.04f-p*.06f,.87f));}
            Require(m.GetFloat("_ZZZMatCapQualifiedMask")==0&&m.GetFloat("_ZZZStandardQualifiedMask")==0,"Synthetic source cannot be native-qualified.");
        }
        static Stage.Input OracleInput(Scenario s,Surface f,Camera camera)
        {
            Matrix4x4 v=camera.worldToCameraMatrix;var x=new Stage.Input{diagnostic=Diagnostic(s),post=s.post,controls=new Vector4(s.variant,s.global,s.hair,s.region),auxiliaryEmission=new Vector4(s.auxiliary.r,s.auxiliary.g,s.auxiliary.b,s.emission),normalMask=new Vector4(f.normal.x,f.normal.y,f.normal.z,s.useMask),
                viewX=new Vector4(v[0,0],v[1,0],0,0),viewY=new Vector4(v[0,1],v[1,1],0,0),viewZ=new Vector4(v[0,2],v[1,2],0,0),rawTime=new Vector4(f.uv.x,f.uv.y,s.ignoreTime,s.timeA),hairViewTimeB=new Vector4(camera.transform.position.x-f.position.x,camera.transform.position.y-f.position.y,camera.transform.position.z-f.position.z,s.timeB),head0=s.head0,head1=s.head1,flags=new Vector4(s.provided,s.qualified,1,0),sample=Vector4.one};
            if(!(s.mode>.5f&&s.mode<1.5f))x.flags.x=0;if(s.postAvailable<=.5f)x.flags.x=(int)x.flags.x&~1;if(s.hair>.5f&&s.headProvided<=.5f)x.flags.x=(int)x.flags.x&~16;
            x.refract0=s.refract[0];x.refract1=s.refract[1];x.refract2=s.refract[2];x.refract3=s.refract[3];x.refract4=s.refract[4];x.tint0=s.tintRows[0];x.tint1=s.tintRows[1];x.tint2=s.tintRows[2];x.tint3=s.tintRows[3];x.tint4=s.tintRows[4];x.layer0=s.layer[0];x.layer1=s.layer[1];x.layer2=s.layer[2];x.layer3=s.layer[3];x.layer4=s.layer[4];x.blend0=s.blend[0];x.blend1=s.blend[1];x.blend2=s.blend[2];x.blend3=s.blend[3];x.blend4=s.blend[4];return x;
        }
        static Stage.Output Reference(Scenario s,Surface f,Camera camera,Color sample,out bool shouldSample)
        {
            var x=OracleInput(s,f,camera);float layer=s.layer[s.region].x;bool validResource=s.arrayAvailable>.5f&&s.samplerAvailable>.5f&&layer>=0&&layer<s.depth;
            x.flags.z=validResource?1:0;x.sample=sample;var value=Stage.Reference(x);shouldSample=value.preparedMasksReady.w!=0&&value.preparedRequirements.w!=0&&value.preparedStatus.z==0&&((int)value.preparedRequirements.x&~(int)x.flags.x)==0&&validResource;
            // The production wrapper supplies Finish with didSample, not merely
            // an extant array. Missing view/time prevents the resource read and
            // therefore also clears sample8 at Finish, preserving both causes.
            x.flags.z=shouldSample||(validResource&&value.preparedStatus.z!=0)?1:0;return Stage.Reference(x);
        }
        static Surface SurfaceAt(Triangle triangle,Vector3 weights)
        {
            Vector3 normal=Mix(triangle.normals,weights);normal/=normal.magnitude;return new Surface{position=Mix(triangle.world,weights),normal=normal,uv=Mix(triangle.uv,weights)};
        }
        static Color Expected(Stage.Output output,Color sample,int debug)
        {
            if(debug==1)return output.finalStatus;if(debug==2)return output.colorEffective;if(debug==3)return output.uvLayerMask;if(debug==4)return output.emissionFlags;if(debug==5)return sample;
            return new Color(output.preparedColorLayer.x,output.preparedColorLayer.y,output.preparedColorLayer.z,output.preparedMasksReady.w);
        }
        static Result Check(Report report,string name,int debug,Camera camera,Triangle triangle,Scenario s,Color[] pixels,bool exact=false,bool samplerWitness=false,bool lodWitness=false)
        {
            var r=new Result{fixture=name,debugMode=debug,perspective=!camera.orthographic};var projected=triangle.world.Select(p=>Project(camera,p)).ToArray();var context=new DrawContext{camera=camera,triangle=triangle,scenario=s,projected=projected};
            for(int y=4;y<Size-4;y+=4)for(int x=4;x<Size-4;x+=4)
            {
                int worldY=report.readbackRowsIncreaseWithWorldY?y:Size-1-y;var screen=Barycentric(new Vector2(2f*(x+.5f)/Size-1,2f*(worldY+.5f)/Size-1),projected[0],projected[1],projected[2]);bool inside=screen.x>.06f&&screen.y>.06f&&screen.z>.06f,outside=screen.x<-.06f||screen.y<-.06f||screen.z<-.06f;Color actual=pixels[y*Size+x];if(outside&&Covered(actual))r.coverageMismatches++;if(!inside)continue;
                Surface surface=SurfaceAt(triangle,context.Weights(x,y,report.readbackRowsIncreaseWithWorldY));bool sampleWanted;var planned=Reference(s,surface,camera,Color.clear,out sampleWanted);Color sample=Color.clear;float lod=0;
                if(sampleWanted)
                {
                    lod=PredictedLod(context,x,y,report.readbackRowsIncreaseWithWorldY);if(s.unequalMips&&Mathf.Abs(lod-Mathf.Floor(lod)-.5f)<.08f){r.excludedLodBoundaryPixels++;continue;}
                    sample=SampleArray(s,new Vector2(planned.preparedUvBlend.x,planned.preparedUvBlend.y),(int)planned.preparedColorLayer.w,lod);
                    r.minimumPredictedLod=Mathf.Min(r.minimumPredictedLod,lod);r.maximumPredictedLod=Mathf.Max(r.maximumPredictedLod,lod);
                }
                var reference=Reference(s,surface,camera,sample,out sampleWanted);Color expected=Expected(reference,sample,debug);Compare(r,actual,expected,exact||debug==1);
                if(lodWitness&&sampleWanted){Color wrong=SampleArray(s,new Vector2(planned.preparedUvBlend.x,planned.preparedUvBlend.y),(int)planned.preparedColorLayer.w,0);if(MaxError(sample,wrong)>.01f)r.distinguishesWrongMip0++;}
                if(samplerWitness&&sampleWanted){var wrongScenario=MakeScenario(s.region);wrongScenario.gradientArray=true;wrongScenario.arrayFilter=FilterMode.Point;wrongScenario.arrayWrap=TextureWrapMode.Repeat;Color wrong=SampleArray(wrongScenario,new Vector2(planned.preparedUvBlend.x,planned.preparedUvBlend.y),(int)planned.preparedColorLayer.w,lod);if(MaxError(sample,wrong)>.01f)r.distinguishesWrongSampler++;}
            }
            r.passed=r.comparedPixels>100&&r.coverageMismatches==0&&r.nonFinitePixels==0&&r.maximumNormalizedError<=1;report.results.Add(r);Require(r.passed,name+": error="+r.maximumAbsoluteError+", normalized="+r.maximumNormalizedError+", coverage="+r.coverageMismatches+", nonfinite="+r.nonFinitePixels);return r;
        }
        static float PredictedLod(DrawContext c,int x,int y,bool rowsUp)
        {
            // Neighbor values predict implicit texture gradients independently;
            // solid mip colors make the within-mip spatial filter irrelevant.
            Func<int,int,Vector2> uv=(px,py)=>{var f=SurfaceAt(c.triangle,c.Weights(px,py,rowsUp));bool requested;var o=Reference(c.scenario,f,c.camera,Color.clear,out requested);return new Vector2(o.preparedUvBlend.x,o.preparedUvBlend.y);};
            int qx=x&~1,qy=y&~1;Vector2 center=uv(qx,qy),dx=(uv(qx+1,qy)-center)*ArraySize,dy=(uv(qx,qy+1)-center)*ArraySize;
            return Mathf.Clamp(Mathf.Log(Mathf.Max(dx.magnitude,dy.magnitude,.0000001f),2),0,6);
        }
        static Color Texel(Scenario s,int layer,int mip,int x,int y)
        {
            float k=layer*.017f;if(s.unequalMips)return new Color(.11f+k+.09f*mip,.23f+k*.31f+.047f*mip,.37f+k*.17f+.033f*mip,.31f+.07f*mip);
            int size=Mathf.Max(1,ArraySize>>mip);float u=(x+.5f)/size,v=(y+.5f)/size;
            return new Color(.13f+k+(s.gradientArray?.37f*u:0),.29f+k*.31f+(s.gradientArray?.43f*v:0),.47f+k*.17f+(s.gradientArray?.21f*u+.13f*v:0),.61f-layer*.004f);
        }
        static Texture2DArray Array(Scenario s)
        {
            var array=new Texture2DArray(ArraySize,ArraySize,s.depth,TextureFormat.RGBAFloat,true,true){filterMode=s.arrayFilter,wrapMode=s.arrayWrap,anisoLevel=0,mipMapBias=0};
            for(int layer=0;layer<s.depth;layer++)for(int mip=0;mip<array.mipmapCount;mip++){int size=Mathf.Max(1,ArraySize>>mip);var pixels=new Color[size*size];for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=Texel(s,layer,mip,x,y);array.SetPixels(pixels,layer,mip);}array.Apply(false,false);return array;
        }
        static Color SampleArray(Scenario s,Vector2 uv,int layer,float lod)
        {
            int mip=Mathf.Clamp(Mathf.FloorToInt(lod+.5f),0,6),size=Mathf.Max(1,ArraySize>>mip);
            Func<int,int> wrap=i=>s.arrayWrap==TextureWrapMode.Repeat?(i%size+size)%size:Mathf.Clamp(i,0,size-1);
            if(s.arrayFilter==FilterMode.Point)return Texel(s,layer,mip,wrap(Mathf.FloorToInt(uv.x*size)),wrap(Mathf.FloorToInt(uv.y*size)));
            float px=uv.x*size-.5f,py=uv.y*size-.5f;int ix=Mathf.FloorToInt(px),iy=Mathf.FloorToInt(py);float fx=Mathf.Round((px-ix)*256)/256,fy=Mathf.Round((py-iy)*256)/256;
            Color a=Color.LerpUnclamped(Texel(s,layer,mip,wrap(ix),wrap(iy)),Texel(s,layer,mip,wrap(ix+1),wrap(iy)),fx),b=Color.LerpUnclamped(Texel(s,layer,mip,wrap(ix),wrap(iy+1)),Texel(s,layer,mip,wrap(ix+1),wrap(iy+1)),fx);return Color.LerpUnclamped(a,b,fy);
        }
        static void ValidateBoundaries(Report r,Camera c,Triangle t,Material m,int pass,List<UnityEngine.Object> owned)
        {
            foreach(float blend in Boundary(.5f).Concat(Boundary(1.5f)))foreach(float mask in new[]{Previous(.2f),.2f,Adjacent(.2f)})
            {var s=MakeScenario(2);s.blend[2].y=blend;s.auxiliary.b=mask;Bind(m,s,owned);SetDebug(m,2);Check(r,"blend-boundary"+BitConverter.SingleToInt32Bits(blend)+"-mask"+BitConverter.SingleToInt32Bits(mask),2,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.stageFixtures++;}
            foreach(float flag in Boundary(.5f))foreach(bool time in new[]{false,true})
            {var s=MakeScenario(1);if(time)s.ignoreTime=flag;else{s.blend[1].z=flag;s.useMask=flag;s.emission=flag;}Bind(m,s,owned);foreach(int debug in new[]{2,3,4}){SetDebug(m,debug);Check(r,(time?"time":"refraction-mask-emission")+"-flag"+BitConverter.SingleToInt32Bits(flag)+"-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.stageFixtures++;}}
        }
        static void ValidateConditional(Report r,Camera c,Triangle t,Material m,int pass,List<UnityEngine.Object> owned)
        {
            foreach(int mask in new[]{0,30,29,27,23,15,31})
            {var s=MakeScenario(0);s.hair=1;s.provided=mask;Bind(m,s,owned);foreach(int debug in new[]{1,2}){SetDebug(m,debug);Check(r,"provided"+mask+"-qualified0-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}}
            foreach(string local in new[]{"post","array","sampler","head","depth"})
            {var s=MakeScenario(1);s.hair=1;if(local=="post")s.postAvailable=0;if(local=="array")s.arrayAvailable=0;if(local=="sampler")s.samplerAvailable=0;if(local=="head")s.headProvided=0;if(local=="depth"){s.depth=3;s.layer[1].x=4;}Bind(m,s,owned);foreach(int debug in new[]{1,2,5}){SetDebug(m,debug);Check(r,"localmissing-"+local+"-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}}
            foreach(float layer in new[]{49f,50f,100f,.25f})
            {var s=MakeScenario(0);s.layer[0].x=layer;if(layer>=50){s.provided=3;s.arrayAvailable=0;s.samplerAvailable=0;}Bind(m,s,owned);foreach(int debug in new[]{1,2,4,5}){SetDebug(m,debug);Check(r,"layer-gate"+layer+"-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}}
            foreach(float global in Boundary(.5f))
            {var s=MakeScenario(0);s.global=global;if(global<.5f){s.provided=1;s.arrayAvailable=0;s.samplerAvailable=0;}Bind(m,s,owned);SetDebug(m,1);Check(r,"global-boundary"+BitConverter.SingleToInt32Bits(global),1,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}
            foreach(bool hair in new[]{false,true})
            {var s=MakeScenario(0);s.variant=0;s.hair=hair?1:0;s.provided=hair?17:1;s.arrayAvailable=0;s.samplerAvailable=0;Bind(m,s,owned);foreach(int debug in new[]{1,2,4,5}){SetDebug(m,debug);Check(r,"variant-off-explicit-state-"+(hair?"hair":"standard")+"-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}}
            {var s=MakeScenario(0);s.mode=2;Bind(m,s,owned);SetDebug(m,1);Check(r,"unsupported-mode2-unavailable",1,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}
            {
                var s=MakeScenario(0);Vector3[] savedNormals=t.normals,savedMeshNormals=t.mesh.normals;t.normals=Enumerable.Repeat(Vector3.zero,3).ToArray();t.mesh.normals=t.normals;Bind(m,s,owned);
                foreach(int debug in new[]{1,2,5}){SetDebug(m,debug);Check(r,"zero-normal-domain-keeps-invalid32-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.conditionalFixtures++;}
                t.normals=savedNormals;t.mesh.normals=savedMeshNormals;
            }
        }
        static void ValidateSamplersAndLod(Report r,Camera c,Triangle t,Material m,int pass,List<UnityEngine.Object> owned)
        {
            var s=MakeScenario(0);s.gradientArray=true;s.timeA=0;s.layer[0].w=0;s.blend[0]=new Vector4(0,0,1,.2f);s.refract[0]=new Vector4(1.4f,.8f,.37f,-.23f);Bind(m,s,owned);var main=m.GetTexture("_MainTex");main.filterMode=FilterMode.Point;main.wrapMode=TextureWrapMode.Repeat;
            SetDebug(m,5);var result=Check(r,"actual-array-own-bilinear-clamp-not-diffuse-point-repeat",5,c,t,s,Draw(c,t.mesh,t.model,m,pass),false,true);Require(result.distinguishesWrongSampler>100,"Sampler fixture does not distinguish borrowed diffuse sampler.");r.samplerFixtures++;
            s=MakeScenario(0);s.unequalMips=true;s.timeA=0;s.layer[0].w=0;s.blend[0]=new Vector4(0,0,1,0);s.refract[0]=new Vector4(48,64,.13f,-.17f);s.diffuseMipBias=2;
            // A separate affine orthographic draw makes the derivative constant
            // across 2x2 quads. Put the independently predicted LOD at an integer,
            // far from nearest-mip boundaries instead of accepting either mip.
            bool wasOrtho=c.orthographic;c.orthographic=true;var affine=MakeTriangle(c,Matrix4x4.identity,false,r.reversedWindingIsFrontFacing,owned);
            var context=new DrawContext{camera=c,triangle=affine,scenario=s,projected=affine.world.Select(p=>Project(c,p)).ToArray()};float predicted=PredictedLod(context,Size/2,Size/2,r.readbackRowsIncreaseWithWorldY);float scale=Mathf.Pow(2,3-predicted);s.refract[0].x*=scale;s.refract[0].y*=scale;
            Bind(m,s,owned);SetDebug(m,5);result=Check(r,"actual-affine-implicit-lod3-unequal-mips-ignores-diffuse-bias",5,c,affine,s,Draw(c,affine.mesh,affine.model,m,pass),false,false,true);Require(result.distinguishesWrongMip0>100&&result.minimumPredictedLod>2.8f&&result.maximumPredictedLod<3.2f,"LOD fixture must independently predict a stable nonzero mip bucket.");r.lodFixtures++;c.orthographic=wasOrtho;
        }
        static void ValidateHair(Report r,Camera c,Triangle t,Material m,int pass,List<UnityEngine.Object> owned)
        {
            foreach(float alpha in new[]{0f,.37f,1f})foreach(float time in new[]{0f,.5f,1f})
            {var s=MakeScenario(3);s.hair=1;s.auxiliary.r=alpha;s.ignoreTime=time;Bind(m,s,owned);foreach(int debug in new[]{2,3,4}){SetDebug(m,debug);Check(r,"hair-refraction-A"+alpha+"-timeflag"+time+"-debug"+debug,debug,c,t,s,Draw(c,t.mesh,t.model,m,pass));r.hairFixtures++;}}
        }
        static void ValidateStandardIntegration(Report r,Camera c,Triangle t,Material m,int pass,List<UnityEngine.Object> owned)
        {
            // Uniform UV and normal make independent stage RGB constant over
            // this draw; inject that same RGB into the established mode0 route.
            var copy=Own(owned,UnityEngine.Object.Instantiate(t.mesh));copy.uv=Enumerable.Repeat(new Vector2(.31f,.67f),3).ToArray();copy.normals=Enumerable.Repeat(Vector3.forward,3).ToArray();
            for(int row=0;row<5;row++)
            {
                var s=MakeScenario(row);s.blend[row].z=0;s.layer[row].w=0;s.blend[row].x=0;Bind(m,s,owned);SetDebug(m,0);var stagePixels=Draw(c,copy,t.model,m,pass);
                var f=new Surface{position=Vector3.zero,normal=Vector3.forward,uv=new Vector2(.31f,.67f)};bool request;var p=Reference(s,f,c,Color.clear,out request);Color sample=SampleArray(s,new Vector2(p.preparedUvBlend.x,p.preparedUvBlend.y),row,0);var final=Reference(s,f,c,sample,out request);
                m.SetFloat("_ZZZMatCapValueMode",0);m.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(new Color(final.colorEffective.x,final.colorEffective.y,final.colorEffective.z,1))));var completePixels=Draw(c,copy,t.model,m,pass);var result=new Result{fixture="stage-to-standard-row"+row,debugMode=0,perspective=!c.orthographic};
                for(int i=0;i<stagePixels.Length;i++)if(Covered(stagePixels[i]))Compare(result,stagePixels[i],completePixels[i],false);result.passed=result.comparedPixels>100&&result.coverageMismatches==0&&result.nonFinitePixels==0&&result.maximumNormalizedError<=1;r.results.Add(result);Require(result.passed,"Stage RGB did not feed the existing complete Standard path.");r.standardIntegrationFixtures++;
                if(row==0)
                {
                    Bind(m,s,owned);SetDebug(m,0);m.SetFloat("_SurfaceType",1);m.SetFloat("_Cutoff",1);m.SetFloat("_UseVertexColor",1);m.SetFloat("_VertexColorStrength",1);
                    var hostile=Draw(c,copy,t.model,m,pass);var guarded=new Result{fixture="stage-standard-ignores-candidate-cutoff-vertex-tint-alpha",debugMode=0,perspective=!c.orthographic};
                    for(int i=0;i<stagePixels.Length;i++)if(Covered(stagePixels[i]))Compare(guarded,hostile[i],stagePixels[i],false);guarded.passed=guarded.comparedPixels>100&&guarded.coverageMismatches==0&&guarded.nonFinitePixels==0&&guarded.maximumNormalizedError<=1;r.results.Add(guarded);Require(guarded.passed,"Supplied stage/Standard must ignore candidate alpha clip and vertex tint.");r.standardIntegrationFixtures++;
                }
            }
        }
        static void ValidateCompressedArray(Report report,Camera camera,Triangle t,Material material,int pass,List<UnityEngine.Object> owned)
        {
            string[] names={"Eff_MatCap_021__5075943231653877846","Eff_MatCap_022__-5876784973782858201","Eff_MatCap_006__2100934680594587838"};string[] rawNames={"Eff_MatCap_021__5075943231653877846__E5DC9DC6E477.tex","Eff_MatCap_022__-5876784973782858201__F934D6A67585.tex","Eff_MatCap_006__2100934680594587838__27ADF7378E4C.tex"};
            var textures=names.Select(name=>AssetDatabase.LoadAssetAtPath<Texture2D>(TextureRoot+name+".asset")).ToArray();Require(textures.All(value=>value),"Original native BC7 assets missing.");var first=textures[0];Require(first.format==TextureFormat.BC7&&first.width==256&&first.height==256&&first.mipmapCount==9,"Pinned BC7 metadata differs.");Require(GraphicsFormatUtility.IsSRGBFormat(first.graphicsFormat),"Pinned MatCap source must retain sRGB.");
            var array=Own(owned,new Texture2DArray(256,256,3,TextureFormat.BC7,9,false){filterMode=first.filterMode,wrapModeU=first.wrapModeU,wrapModeV=first.wrapModeV,anisoLevel=first.anisoLevel,mipMapBias=first.mipMapBias});
            for(int layer=0;layer<3;layer++)
            {
                var texture=textures[layer];string rawPath=Path.Combine(Application.dataPath.Substring(0,Application.dataPath.Length-6),ExternalRoot+rawNames[layer]);byte[] payload=File.ReadAllBytes(rawPath),assetRaw=texture.GetRawTextureData<byte>().ToArray();
                var evidence=new CompressedSource{assetPath=TextureRoot+names[layer]+".asset",rawPath=rawPath,rawSha256=HashBytes(payload),assetRawSha256=HashBytes(assetRaw),graphicsFormat=texture.graphicsFormat.ToString(),width=texture.width,height=texture.height,mipCount=texture.mipmapCount,arrayLayer=layer,payloadBytes=payload.Length,srgb=GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat),sourcePayloadMatches=payload.SequenceEqual(assetRaw)};
                evidence.arrayMetadataMatches=texture.graphicsFormat==array.graphicsFormat&&texture.width==array.width&&texture.height==array.height&&texture.mipmapCount==array.mipmapCount;Require(evidence.sourcePayloadMatches&&evidence.arrayMetadataMatches&&evidence.srgb,"Native compressed payload/array metadata mismatch.");
                bool copiedCpu=true;for(int mip=0;mip<9;mip++){Graphics.CopyTexture(texture,0,mip,array,layer,mip);evidence.copiedMips++;byte[] expected=texture.GetPixelData<byte>(mip).ToArray(),actual=array.GetPixelData<byte>(mip,layer).ToArray();copiedCpu&=expected.SequenceEqual(actual);}evidence.destinationCpuBytesVerified=copiedCpu;report.compressedSources.Add(evidence);
            }
            for(int layer=0;layer<3;layer++)
            {
                var s=MakeScenario(0);s.depth=3;s.layer[0].x=layer;Bind(material,s,owned,array);SetDebug(material,1);var status=Draw(camera,t.mesh,t.model,material,pass);int statusPixels=0;foreach(Color pixel in status)if(Covered(pixel)){Require(pixel.r==15&&pixel.g==0&&pixel.b==15&&pixel.a==0,"Native-backed supplied array did not report complete/unqualified stage.");statusPixels++;}Require(statusPixels>100,"Native-backed array fixture has no coverage.");
                SetDebug(material,5);var samples=Draw(camera,t.mesh,t.model,material,pass);int finite=0;foreach(Color pixel in samples)if(Covered(pixel)){Require(Finite(pixel),"Native BC7 array sample is nonfinite.");finite++;}Require(finite>100,"Native BC7 sample coverage missing.");report.compressedArrayFixtures++;
            }
            // This is an independent read from each original Texture2D, not a
            // second array sample or a decoded PNG. The already existing Face
            // pre-nose diagnostic returns raw MainTex RGBA before any lighting,
            // LUT, premultiplication or candidate tint/clip operation.
            var constantMesh=Own(owned,UnityEngine.Object.Instantiate(t.mesh));
            constantMesh.uv=Enumerable.Repeat(new Vector2(.5f,.5f),3).ToArray();
            constantMesh.normals=Enumerable.Repeat(Vector3.forward,3).ToArray();
            for(int layer=0;layer<3;layer++)
            {
                var texture=textures[layer];var s=MakeScenario(0);s.depth=3;s.tint=Color.white;s.layer[0]=new Vector4(layer,1,1,0);s.blend[0]=Vector4.zero;s.timeA=s.timeB=0;
                Bind(material,s,owned,array);material.SetTexture("_MainTex",texture);material.SetFloat("_ZZZGlobalMipBias",0);material.SetTextureScale("_MainTex",Vector2.one);material.SetTextureOffset("_MainTex",Vector2.zero);
                SetDebug(material,5);Color[] arrayPixels=Draw(camera,constantMesh,t.model,material,pass);
                material.SetFloat("_ZZZFaceEyeInputs",1);material.SetFloat("_ZZZEyeInputs",0);material.SetFloat("_ZZZFaceValueMode",1);material.SetFloat("_ZZZFaceValueDebug",2);
                material.SetFloat("_ZZZFaceProvidedMask",0);material.SetFloat("_ZZZFaceQualifiedMask",0);material.SetFloat("_ZZZFaceSurfaceAvailable",0);material.SetFloat("_ZZZStandardPostColorAvailable",0);material.SetFloat("_ZZZMatCapValueMode",0);
                material.SetVector("_Color",Vector4.one);material.SetFloat("_UseOverlayTex",0);material.SetFloat("_UseVertexColor",0);material.SetFloat("_SurfaceType",0);
                Color[] originalPixels=Draw(camera,constantMesh,t.model,material,pass);
                var comparison=new CompressedGpuComparison{sourceAsset=TextureRoot+names[layer]+".asset",arrayLayer=layer,mip=0,arrayGraphicsFormat=array.graphicsFormat.ToString(),sourceGraphicsFormat=texture.graphicsFormat.ToString(),
                    matchingSampler=array.filterMode==texture.filterMode&&array.wrapModeU==texture.wrapModeU&&array.wrapModeV==texture.wrapModeV&&array.anisoLevel==texture.anisoLevel&&array.mipMapBias==texture.mipMapBias,
                    matchingSrgb=GraphicsFormatUtility.IsSRGBFormat(array.graphicsFormat)&&GraphicsFormatUtility.IsSRGBFormat(texture.graphicsFormat),nativeQualificationZero=material.GetFloat("_ZZZMatCapQualifiedMask")==0&&material.GetFloat("_ZZZFaceQualifiedMask")==0&&material.GetFloat("_ZZZStandardQualifiedMask")==0};
                for(int pixel=0;pixel<arrayPixels.Length;pixel++)
                {
                    Color a=arrayPixels[pixel],b=originalPixels[pixel];bool arrayCovered=Covered(a),originalCovered=Covered(b);
                    if(arrayCovered!=originalCovered)comparison.coverageMismatches++;if(!arrayCovered||!originalCovered)continue;
                    if(comparison.comparedPixels==0){comparison.firstArraySample=a;comparison.firstOriginal2DSample=b;}comparison.comparedPixels++;
                    if(!Finite(a)||!Finite(b)){comparison.nonFinitePixels++;continue;}
                    float normalized=0;for(int channel=0;channel<4;channel++){float error=Mathf.Abs(a[channel]-b[channel]);comparison.maximumAbsoluteError=Mathf.Max(comparison.maximumAbsoluteError,error);normalized=Mathf.Max(normalized,error/(AbsoluteTolerance+RelativeTolerance*Mathf.Abs(b[channel])));
                        if(channel==0)comparison.maximumRedError=Mathf.Max(comparison.maximumRedError,error);if(channel==1)comparison.maximumGreenError=Mathf.Max(comparison.maximumGreenError,error);if(channel==2)comparison.maximumBlueError=Mathf.Max(comparison.maximumBlueError,error);if(channel==3)comparison.maximumAlphaError=Mathf.Max(comparison.maximumAlphaError,error);}
                    comparison.maximumNormalizedError=Mathf.Max(comparison.maximumNormalizedError,normalized);
                }
                comparison.passed=comparison.comparedPixels>100&&comparison.coverageMismatches==0&&comparison.nonFinitePixels==0&&comparison.maximumNormalizedError<=1&&comparison.matchingSampler&&comparison.matchingSrgb&&comparison.nativeQualificationZero;
                report.compressedGpuComparisons.Add(comparison);Require(comparison.passed,"BC7 original Texture2D versus supplied array RGBA mismatch at layer"+layer+": "+comparison.maximumAbsoluteError);
            }
        }
        static void Compare(Result r,Color actual,Color expected,bool exact)
        {
            r.comparedPixels++;if(!Covered(actual))r.coverageMismatches++;if(!Finite(actual)||!Finite(expected)){r.nonFinitePixels++;return;}float error=MaxError(actual,expected),normalized=0;for(int c=0;c<4;c++){float delta=Mathf.Abs(actual[c]-expected[c]);normalized=Mathf.Max(normalized,exact?(delta==0?0:float.MaxValue):delta/(AbsoluteTolerance+RelativeTolerance*Mathf.Abs(expected[c])));}r.maximumNormalizedError=Mathf.Max(r.maximumNormalizedError,normalized);if(error>r.maximumAbsoluteError){r.maximumAbsoluteError=error;r.maximumErrorActual=actual;r.maximumErrorExpected=expected;}
        }
        static Color Diagnostic(Scenario s){Color tint=s.tint.linear;return new Color(s.diffuse.r*tint.r,s.diffuse.g*tint.g,s.diffuse.b*tint.b,0);}
        static float Previous(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value)-1);
        static float Adjacent(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value)+1);
        static float[] Boundary(float value)=>new[]{Previous(value),value,Adjacent(value)};
        static string HashBytes(byte[] data){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
        static void PinEvidence(Report r)
        {
            foreach(string path in new[]{ShaderDisk,IncludeRoot+"ZZZMatCap.hlsl",IncludeRoot+"ZZZMatCapStage.hlsl",IncludeRoot+"ZZZMatCapMaterialBindings.hlsl",Root+"Tests~/ZZZ_URP/Editor/Source~/ZZZMatCapChecks.cs",Root+"Tests~/ZZZ_URP/Editor/Source~/ZZZMatCapStageChecks.cs"})r.evidence.Add(new Evidence{path=path,sha256=Hash(path)});
        }
        static Triangle MakeTriangle(Camera camera, Matrix4x4 model, bool perspective, bool reverse, List<UnityEngine.Object> owned)
        {
            var ndc = new[] { new Vector2(-.82f, -.72f), new Vector2(.84f, -.55f), new Vector2(-.18f, .86f) };
            float[] depths = perspective ? new[] { 1.5f, 2.7f, 4.8f } : new[] { 3.2f, 3.2f, 3.2f };
            var t = new Triangle
            {
                model = model, world = new Vector3[3], normals = new Vector3[3],
                uv = new[] { new Vector2(.12f, .18f), new Vector2(.86f, .29f), new Vector2(.37f, .89f) },
                uv3 = new[] { new Vector2(.19f, .84f), new Vector2(.72f, .16f), new Vector2(.43f, .63f) },
                colors = new[] { new Color(15.25f / 255f, .21f, 15f / 255f, .14f), new Color(128.25f / 255f, .76f, 16f / 255f, .92f), new Color(240.25f / 255f, .43f, 64f / 255f, .48f) },
                additional = new[] { new Vector3(.03f, .21f, .43f), new Vector3(.61f, .07f, .16f), new Vector3(.13f, .53f, .04f) }
            };
            var objectVertices = new Vector3[3]; var objectNormals = new[] { new Vector3(.11f, -.24f, .96f).normalized, new Vector3(-.31f, .18f, .93f).normalized, new Vector3(.24f, .47f, .85f).normalized };
            for (int v = 0; v < 3; v++)
            {
                float size = perspective ? depths[v] * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * .5f) : camera.orthographicSize;
                t.world[v] = new Vector3(ndc[v].x * size, ndc[v].y * size, camera.transform.position.z + depths[v]);
                objectVertices[v] = model.inverse.MultiplyPoint3x4(t.world[v]);
                t.normals[v] = model.inverse.transpose.MultiplyVector(objectNormals[v]).normalized;
            }
            var mesh = Own(owned, new Mesh { vertices = objectVertices, normals = objectNormals, colors = t.colors });
            mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 3).ToArray(); mesh.uv = t.uv;
            mesh.SetUVs(3, t.uv3.ToList()); mesh.SetUVs(5, t.additional.ToList()); mesh.triangles = reverse ? new[] { 0, 2, 1 } : new[] { 0, 1, 2 }; mesh.RecalculateBounds(); t.mesh = mesh;
            return t;
        }

        static Mesh Corner(bool reverse)
        {
            var mesh = new Mesh { vertices = new[] { new Vector3(-1f, -1f), new Vector3(-.5f, -1f), new Vector3(-.5f, -.5f), new Vector3(-1f, -.5f) } };
            mesh.normals = Enumerable.Repeat(Vector3.forward, 4).ToArray(); mesh.tangents = Enumerable.Repeat(new Vector4(1f, 0f, 0f, 1f), 4).ToArray(); mesh.colors = Enumerable.Repeat(new Color(.1f, .2f, 0f, .5f), 4).ToArray();
            mesh.uv = Enumerable.Repeat(new Vector2(.3f, .6f), 4).ToArray(); mesh.SetUVs(3, Enumerable.Repeat(new Vector2(.2f, .8f), 4).ToList()); mesh.SetUVs(5, Enumerable.Repeat(Vector3.zero, 4).ToList());
            mesh.triangles = reverse ? new[] { 0, 2, 1, 0, 3, 2 } : new[] { 0, 1, 2, 0, 2, 3 }; mesh.RecalculateBounds(); return mesh;
        }

        static Texture2D Solid(Color value)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; texture.SetPixels(Enumerable.Repeat(value, 4).ToArray()); texture.Apply(false, false); return texture;
        }

        static Color[] Draw(Camera camera, Mesh mesh, Matrix4x4 model, Material material, int pass, Color? clear = null)
        {
            RenderTexture previous = RenderTexture.active;
            Matrix4x4 savedView = Shader.GetGlobalMatrix("unity_MatrixV"), savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            string[] names = { "_WorldSpaceCameraPos", "_MainLightPosition", "_MainLightColor", "unity_LightData" }; var savedGlobals = names.Select(Shader.GetGlobalVector).ToArray(); var savedKeywords = Keywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true); var commands = new CommandBuffer { name = "ZZZ MatCap production supplied Forward validation" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0f, 0f, Size, Size)); commands.ClearRenderTarget(true, true, clear ?? Clear);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix); commands.SetGlobalVector("_WorldSpaceCameraPos", V4(camera.transform.position, 1f));
                commands.SetGlobalVector("_MainLightPosition", new Vector4(0f, 0f, 1f, 0f)); commands.SetGlobalVector("_MainLightColor", Vector4.one); commands.SetGlobalVector("unity_LightData", new Vector4(0f, 0f, 1f, 0f));
                foreach (string keyword in Keywords) commands.DisableShaderKeyword(keyword);
                commands.DrawMesh(mesh, model, material, 0, pass); Graphics.ExecuteCommandBuffer(commands);
                RenderTexture.active = target; readback.ReadPixels(new Rect(0, 0, Size, Size), 0, 0); readback.Apply(false, false); return readback.GetPixels();
            }
            finally
            {
                Shader.SetGlobalMatrix("unity_MatrixV", savedView); Shader.SetGlobalMatrix("glstate_matrix_projection", savedProjection);
                for (int i = 0; i < names.Length; i++) Shader.SetGlobalVector(names[i], savedGlobals[i]);
                for (int i = 0; i < Keywords.Length; i++) if (savedKeywords[i]) Shader.EnableKeyword(Keywords[i]); else Shader.DisableKeyword(Keywords[i]);
                RenderTexture.active = previous; commands.Release(); target.Release(); UnityEngine.Object.DestroyImmediate(readback); UnityEngine.Object.DestroyImmediate(target);
            }
        }

        static Vector4 Project(Camera camera, Vector3 point)
        {
            Vector4 clip = camera.projectionMatrix * camera.worldToCameraMatrix * V4(point, 1f);
            float x = clip.x / clip.w, y = clip.y / clip.w;
            // D3D11 triangle setup snaps viewport positions to 8-bit subpixels.
            // Interpolate against those raster positions, retaining original W
            // for perspective correction, not ideal projected CPU vertices.
            x = (Mathf.Round((x * .5f + .5f) * Size * 256f) / (Size * 256f) - .5f) * 2f;
            y = (Mathf.Round((y * .5f + .5f) * Size * 256f) / (Size * 256f) - .5f) * 2f;
            return new Vector4(x, y, clip.z / clip.w, clip.w);
        }

        static Vector3 Barycentric(Vector2 p, Vector4 a, Vector4 b, Vector4 c) { float d = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y); float x = ((b.y - c.y) * (p.x - c.x) + (c.x - b.x) * (p.y - c.y)) / d, y = ((c.y - a.y) * (p.x - c.x) + (a.x - c.x) * (p.y - c.y)) / d; return new Vector3(x, y, 1f - x - y); }

        static Vector3 Mix(Vector3[] values, Vector3 w) => values[0] * w.x + values[1] * w.y + values[2] * w.z;

        static Vector2 Mix(Vector2[] values, Vector3 w) => values[0] * w.x + values[1] * w.y + values[2] * w.z;

        static Vector3 XYZ(Vector4 value) => new Vector3(value.x, value.y, value.z);

        static Vector4 V4(Vector3 value, float w = 0f) => new Vector4(value.x, value.y, value.z, w);

        static bool Covered(Color value) => value.r > -4096f;

        static bool Finite(Color v) => !float.IsNaN(v.r) && !float.IsInfinity(v.r) && !float.IsNaN(v.g) && !float.IsInfinity(v.g) && !float.IsNaN(v.b) && !float.IsInfinity(v.b) && !float.IsNaN(v.a) && !float.IsInfinity(v.a);

        static float MaxError(Color a, Color b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a));

        static T Own<T>(List<UnityEngine.Object> owned, T value) where T : UnityEngine.Object { value.hideFlags = HideFlags.HideAndDontSave; owned.Add(value); return value; }


        static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }


        static string Hash(string path) { using (var stream = File.OpenRead(path)) using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant(); }
    }
}
#endif

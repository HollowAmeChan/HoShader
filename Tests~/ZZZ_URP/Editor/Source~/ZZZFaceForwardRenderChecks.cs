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
using Oracle = HoShader.ZZZPreview.ZZZFaceCompositionChecks;

namespace HoShader.ZZZPreview
{
    // Actual production Forward rasterization against an independent CPU
    // composition oracle; no native pass state or producer is qualified here.
    public static class ZZZFaceForwardRenderChecks
    {
        const string Root="D:/Unity_Fork/HoShader/";
        const string ShaderAsset="Packages/com.hoshader.zzz-urp/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string ShaderDisk=Root+"ZZZ_URP/Runtime/Shaders/Character/ZZZCharacter.shader";
        const string IncludeRoot=Root+"ZZZ_URP/Runtime/Shaders/Character/Includes/";
        const string Output="D:/ZZZ_unpack/work/material-validation/face-forward-render-report.json";
        const string NativeRoot="D:/ZZZ_unpack/work/render-prep/native-shaders-d3d11-v5/shaders/miHoYo_Character_NapAvatarStandardFace__8174284373312262851__sub00_pass02_FaceToonDeferred_";
        const int Size=256,MapSize=8;
        const float AbsoluteTolerance=.0005f,RelativeTolerance=.00003f;
        static readonly Color Clear=new Color(-8192,-8192,-8192,-8192);
        static readonly string[] Keywords={"FOG_LINEAR","FOG_EXP","FOG_EXP2","_MAIN_LIGHT_SHADOWS","_MAIN_LIGHT_SHADOWS_CASCADE","_MAIN_LIGHT_SHADOWS_SCREEN","_SHADOWS_SOFT"};
        static readonly string[] PaletteNames={"ShallowTint","ShallowFadeTint","ShadowTint","ShadowFadeTint","FrontTint","SssTint"};
        [Serializable] sealed class Evidence{public string path,sha256;}
        [Serializable] sealed class Result
        {
            public string fixture;
            public int debugMode,comparedPixels,coverageMismatches,nonFinitePixels,excludedDecodeBoundaryPixels,maximumErrorPixelX,maximumErrorPixelY;
            public int skinPixels,postPixels,region0Pixels,region1Pixels,region2Pixels;
            public int distinguishesPsRegionDecode,distinguishesWrongSkin,distinguishesWrongIndirect,distinguishesDroppedAdditional,distinguishesWrongOutline;
            public bool perspective,passed;
            public bool usesObservedBoundaryVaryings;
            public float requestedVertexAlpha,minimumObservedVertexAlpha=float.MaxValue,maximumObservedVertexAlpha=float.MinValue;
            public float maximumAbsoluteError,maximumNormalizedError;
            public Color maximumErrorActual,maximumErrorExpected;
        }
        [Serializable] sealed class Report
        {
            public int schemaVersion=1,rendererFeatures,qualifiedNativeMask=0,rasterFixtures,maskFixtures,domainFixtures,alphaFixtures,hostileCandidateFixtures;
            public int constantFrontSssPixels;
            public float constantFrontSssMinimumBlue,constantFrontSssMaximumRed,constantFrontSssMaximumGreen;
            public string status="running",createdAtUtc,unityVersion,graphicsApi,failure;
            public bool readbackRowsIncreaseWithWorldY,reversedWindingIsFrontFacing;
            public string scope="Actual Face supplied-value production Forward Target0 against independent scalar aggregate composition. Covers native VS bit16/region/COLOR.a routing and perspective interpolation, three local material regions, shared strict skin classification, HDR outline/nose stages, per-vertex additional light, actor byte96/112 selection, local availability, domains, constant output alpha1 and auxiliary scalar. Native deferred pass blending/depth/stencil scheduling, Target2 motion/flags, sample-frequency MSAA and all native producers remain unqualified.";
            public string renderState="Every fixture uses explicit One/Zero RGB and alpha, back culling and ZWrite0 to inspect Forward outputs. This is a controlled fixture state and does not qualify native Face blend, depth or stencil state.";
            public string precision="D3D11 viewport positions snap to 8-bit subpixels; perspective interpolation uses original clip W. CPU bilinear filtering models rounded 8-bit fractions. Hardware bucket-boundary residual remains covered by fixed .0005 absolute plus .00003 relative tolerance; filtering is not claimed bit exact. Most fixtures predict varyings independently. Strict vertex-alpha boundary fixtures separately read production debug5 continuous region/alpha, verify their closeness to the CPU interpolation model, then independently recompute strict skin/region flags and complete scalar color from those observed floats. GPU discrete flags remain exact; adjacent source alpha floats may round to overlapping raster values and are not claimed distinguishable. Compute strict-boundary qualification is separate.";
            public string alphaContract="Diffuse alpha controls nose factor; vertex alpha controls shared skin selection; material Color.a controls light interpolation. Target0 alpha stays1. No premultiplication, generic vertex tint/alpha clip, MatCap, URP lighting or URP fog participates.";
            public float absoluteTolerance=AbsoluteTolerance,relativeTolerance=RelativeTolerance;
            public Color serializedTint,linearTint;
            public Vector4[] uploadedHdrOutlines;
            public List<Evidence> sources=new List<Evidence>();
            public List<Result> results=new List<Result>();
        }
        internal sealed class Scenario
        {
            public Color diffuse=new Color(.31f,.59f,.83f,.43f),post=new Color(.74f,.36f,1.21f,.07f),tint=new Color(1.16f,.73f,.54f,.67f);
            public Color[] shallow={new Color(.56f,.78f,.46f,1),new Color(.91f,.34f,.62f,1),new Color(.29f,.66f,.93f,1)};
            public Color[] shadow={new Color(.27f,.37f,.68f,1),new Color(.71f,.22f,.45f,1),new Color(.18f,.76f,.36f,1)};
            public Vector4[] outline={new Vector4(1.43f,.23f,.61f,.17f),new Vector4(.31f,1.57f,.28f,.63f),new Vector4(1.21f,.47f,1.73f,.88f)};
            public Vector4 smoothness=new Vector4(.031f,.097f,.173f,0),nose=new Vector4(.92f,.62f,0,0),decolorization=new Vector4(.87f,1.06f,0,0),overrideColor=new Vector4(1.23f,.41f,.79f,.58f);
            public float fade=.74f,receive=.83f,overrideAmount=.11f,stencil;
            public Vector4 actorPositionRadius=new Vector4(.83f,.9f,.24f,4.8f),actorColor7=new Vector4(1.18f,.73f,1.42f,.71f),actorOther=new Vector4(.84f,.36f,.67f,.19f);
            public Vector4 avatar=new Vector4(.53f,.92f,.68f,.76f),gradientShape=new Vector4(.21f,-.17f,.13f,.08f),gradientColor=new Vector4(.68f,.91f,1.13f,.29f);
            public Vector4 ambientBlack=new Vector4(.08f,.13f,.04f,0),ambientSkin=new Vector4(.41f,.05f,.22f,0),ambientOther=new Vector4(.03f,.39f,.11f,0);
            public Vector4 tonemap=new Vector4(.23f,2.1f,0,0),shadowState=new Vector4(1,1,.63f,-.28f),middle=Vector4.zero;
            public Vector4 head0=new Vector4(1,.08f,-.11f,0),head1=new Vector4(.1f,1,.07f,0),head2=new Vector4(.03f,.14f,1,0);
            public Vector4[] postPalette=new Vector4[6],skinPalette=new Vector4[6];
        }
        sealed class Triangle
        {
            public Mesh mesh;public Matrix4x4 model;
            public Vector3[] world,normals,additional;
            public Vector2[] uv,uv3;
            public Color[] colors;
        }
        struct Surface
        {
            public Vector3 position,normal,additional,noseView,weights;
            public Vector2 uv;
            public Vector4 routing,lightmap;
            public float receiver,regionCode,vertexAlpha;
            public bool stable;
        }
        [MenuItem("HoShader/ZZZ/Validate Production Face Supplied Forward")]
        public static void Run()
        {
            var report=new Report{createdAtUtc=DateTime.UtcNow.ToString("O"),unityVersion=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            var owned=new List<UnityEngine.Object>();
            try
            {
                PinEvidence(report);
                Require(QualitySettings.activeColorSpace==ColorSpace.Linear,"Face fixture requires Linear Color uploads.");
                Require(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Pinned Face raster validation requires Direct3D11.");
                var pipeline=GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;Require(pipeline,"Pinned URP project required.");
                foreach(var renderer in pipeline.rendererDataList)if(renderer)report.rendererFeatures+=renderer.rendererFeatures.Count;
                Require(report.rendererFeatures==0,"Face fixture requires zero Renderer Features.");
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(ShaderAsset);Require(shader&&!ShaderUtil.ShaderHasError(shader),"Production Character shader must compile.");
                var material=Own(owned,new Material(shader));int pass=material.FindPass("ForwardLitCandidate");Require(pass>=0,"Production Forward pass missing.");
                var cameraObject=Own(owned,new GameObject("ZZZ Face supplied Forward fixture camera",typeof(Camera)));
                var camera=cameraObject.GetComponent<Camera>();camera.enabled=false;camera.transform.position=new Vector3(0,0,-3.5f);
                camera.orthographic=true;camera.orthographicSize=1;camera.aspect=1;camera.fieldOfView=60;camera.nearClipPlane=.1f;camera.farClipPlane=15;
                var initial=MakeScenario();Bind(material,initial,owned);report.serializedTint=initial.tint;report.linearTint=initial.tint.linear;report.uploadedHdrOutlines=initial.outline;
                material.SetFloat("_ZZZFaceValueDebug",1);
                var probes=new[]{Own(owned,Corner(false)),Own(owned,Corner(true))};
                var probePixels=probes.Select(mesh=>Draw(camera,mesh,Matrix4x4.identity,material,pass)).ToArray();
                bool front0=probePixels[0].Any(Covered),front1=probePixels[1].Any(Covered);Require(front0!=front1,"Back culling must establish one front winding.");
                report.reversedWindingIsFrontFacing=front1;var coveredProbe=probePixels[front1?1:0];
                bool lower=Covered(coveredProbe[(Size/8)*Size+Size/8]),upper=Covered(coveredProbe[(Size-Size/8-1)*Size+Size/8]);
                Require(lower!=upper&&!Covered(coveredProbe[(Size/8)*Size+Size-Size/8-1]),"Corner coverage must establish readback Y orientation.");report.readbackRowsIncreaseWithWorldY=lower;
                foreach(bool perspective in new[]{false,true})foreach(bool transformed in new[]{false,true})foreach(bool positiveAngle in new[]{false,true})
                {
                    camera.orthographic=!perspective;
                    Matrix4x4 model=transformed?Matrix4x4.TRS(new Vector3(.13f,-.21f,.17f),Quaternion.Euler(27,-34,19),new Vector3(1.37f,.71f,1.62f)):Matrix4x4.identity;
                    var triangle=MakeTriangle(camera,model,perspective,front1,owned);var scenario=MakeScenario();scenario.actorPositionRadius.z=positiveAngle?-1.7f:.24f;Bind(material,scenario,owned);
                    string fixture=(perspective?"perspective":"orthographic")+(transformed?"-rotated-nonuniform":"-identity")+(positiveAngle?"-negativeZ":"-positiveZ");
                    foreach(int debug in new[]{1,2,3,4,5,6,7,8,9,0})
                    {
                        material.SetFloat("_ZZZFaceValueDebug",debug);bool witness=!transformed&&!positiveAngle&&debug==0;
                        var result=Check(report,fixture+"-debug"+debug,debug,camera,triangle,scenario,Draw(camera,triangle.mesh,model,material,pass),surface=>Expected(scenario,surface,camera,debug),debug==1,witness);
                        if(witness)Require(result.distinguishesPsRegionDecode>100&&result.distinguishesWrongSkin>100&&result.distinguishesWrongIndirect>100&&result.distinguishesDroppedAdditional>100,"Face witness must distinguish PS region/skin/indirect/additional errors.");
                        report.rasterFixtures++;
                    }
                }
                camera.orthographic=false;var stateTriangle=MakeTriangle(camera,Matrix4x4.identity,true,front1,owned);
                ValidateMissingAndDomain(report,camera,stateTriangle,material,pass,owned);
                ValidateSkinAlphaAndHead(report,camera,stateTriangle,material,pass,owned);
                ValidateHostileCandidate(report,camera,stateTriangle,material,pass,owned);
                ValidatePaletteConstant(report,camera,material,pass,front1,owned);
                Require(!ShaderUtil.ShaderHasError(shader),"Production shader compilation failed during Face fixtures.");
                Require(material.GetFloat("_ZZZFaceQualifiedMask")==0,"Synthetic fixtures must not qualify native producers.");
                report.status="passed-face-supplied-forward-render-validation";
            }
            catch(Exception error){report.status="failed";report.failure=error.ToString();throw;}
            finally{for(int i=owned.Count-1;i>=0;i--)if(owned[i])UnityEngine.Object.DestroyImmediate(owned[i]);Directory.CreateDirectory(Path.GetDirectoryName(Output));File.WriteAllText(Output,JsonUtility.ToJson(report,true));}
            Debug.Log("ZZZ_FACE_FORWARD_RENDER "+report.status+" fixtures="+report.results.Count);
        }
        internal static Scenario MakeScenario()
        {
            var s=new Scenario();for(int p=0;p<6;p++){s.postPalette[p]=new Vector4(.43f+p*.11f,.97f-p*.08f,.51f+p*.075f,.73f);s.skinPalette[p]=new Vector4(1.21f-p*.09f,.29f+p*.13f,.87f-p*.075f,.41f);}return s;
        }
        internal static void Bind(Material material,Scenario s,List<UnityEngine.Object> owned)
        {
            foreach(string name in new[]{"_ZZZFaceValueMode","_ZZZFaceProvidedMask","_ZZZFaceQualifiedMask","_ZZZFaceSurfaceAvailable","_ZZZFaceHeadRow0","_ZZZFaceHeadRow1","_ZZZFaceHeadRow2","_ZZZFaceMiddlePosition","_ZZZFaceStencilReceiver","_OutlineColor3","_NoseLineHoriDisp","_NoseLineLkDnDisp"})Require(material.HasProperty(name),"Face production binding missing: "+name);
            material.DisableKeyword("_MATCAP_ON");
            foreach(string name in new[]{"_ZZZStandardInputs","_ZZZStandardValueMode","_ZZZStandardProvidedMask","_ZZZStandardQualifiedMask","_ZZZEyeInputs","_ZZZEyeValueMode","_ZZZEyeDebug","_ZZZDebugView","_ZZZLightingDebug","_ZZZFaceValueDebug","_UseVertexColor","_UseNormalMap","_UseOverlayTex","_DoubleSided","_SymmetryUV","_ZZZGlobalMipBias","_SurfaceType"})material.SetFloat(name,0);
            material.SetFloat("_ZZZFaceEyeInputs",1);material.SetFloat("_ZZZFaceValueMode",1);material.SetFloat("_ZZZFaceProvidedMask",511);material.SetFloat("_ZZZFaceQualifiedMask",0);material.SetFloat("_ZZZFaceSurfaceAvailable",1);material.SetFloat("_ZZZStandardPostColorAvailable",1);
            material.SetFloat("_Cull",2);material.SetFloat("_ZWrite",0);material.SetFloat("_SrcBlend",1);material.SetFloat("_DstBlend",0);material.SetFloat("_AlphaSrcBlend",1);material.SetFloat("_AlphaDstBlend",0);
            material.SetVector("_Color",s.tint);material.SetVector("_OverrideColor",s.overrideColor);
            for(int r=0;r<3;r++){string suffix=r==0?"":(r+1).ToString();material.SetVector("_ShallowColor"+suffix,s.shallow[r]);material.SetVector("_ShadowColor"+suffix,s.shadow[r]);material.SetVector("_OutlineColor"+suffix,s.outline[r]);material.SetFloat("_AlbedoSmoothness"+suffix,s.smoothness[r]);}
            material.SetFloat("_NoseLineHoriDisp",s.nose.x);material.SetFloat("_NoseLineLkDnDisp",s.nose.y);material.SetFloat("_ShadowColorFadeByZ",s.fade);material.SetFloat("_ReceiveShadows",s.receive);material.SetVector("_DecolorizationContrast",s.decolorization);material.SetFloat("_Override",s.overrideAmount);
            material.SetTexture("_MainTex",Own(owned,Solid(s.diffuse)));material.SetTexture("_ZZZStandardPostColorMap",Own(owned,Solid(s.post)));material.SetTexture("_LightTex",Own(owned,Lightmap()));
            material.SetTextureScale("_MainTex",new Vector2(1.7f,.63f));material.SetTextureOffset("_MainTex",new Vector2(.18f,-.12f));material.SetTextureScale("_LightTex",new Vector2(.59f,1.4f));material.SetTextureOffset("_LightTex",new Vector2(-.13f,.21f));
            material.SetVector("_ZZZStandardActorPositionRadius",s.actorPositionRadius);material.SetVector("_ZZZStandardActorColor7",s.actorColor7);material.SetVector("_ZZZStandardActor8_13_EntityY_PackedW",s.actorOther);material.SetVector("_ZZZStandardAvatarMainColor",s.avatar);
            material.SetVector("_ZZZStandardAmbientGradientShape",s.gradientShape);material.SetVector("_ZZZStandardAmbientGradientColor",s.gradientColor);material.SetVector("_ZZZStandardCharacterAmbientBlackCanvas",s.ambientBlack);material.SetVector("_ZZZStandardActorAmbientSkin",s.ambientSkin);material.SetVector("_ZZZStandardActorAmbientOther",s.ambientOther);material.SetVector("_ZZZStandardLightTonemap",s.tonemap);material.SetVector("_ZZZStandardShadowState",s.shadowState);
            for(int p=0;p<6;p++){material.SetVector("_ZZZStandardPost"+PaletteNames[p],s.postPalette[p]);material.SetVector("_ZZZStandardSkin"+PaletteNames[p],s.skinPalette[p]);}
            material.SetVector("_ZZZFaceHeadRow0",s.head0);material.SetVector("_ZZZFaceHeadRow1",s.head1);material.SetVector("_ZZZFaceHeadRow2",s.head2);material.SetVector("_ZZZFaceMiddlePosition",s.middle);material.SetFloat("_ZZZFaceStencilReceiver",s.stencil);
            Require(material.GetFloat("_ZZZFaceQualifiedMask")==0&&material.GetFloat("_ZZZStandardQualifiedMask")==0,"Fixture must keep native qualification0.");
        }
        static Color Expected(Scenario s,Surface f,Camera camera,int debug)
        {
            if(debug==1)return new Color(0,511,1,0);
            if(debug==2)return new Color(s.post.r,s.post.g,s.post.b,s.diffuse.a);
            if(debug==3)return new Color(f.lightmap.x,f.lightmap.y,f.lightmap.z,f.receiver);
            if(debug==4)return new Color(f.routing.y,f.routing.x,f.routing.w,f.routing.z);
            var value=Oracle.Evaluate(OracleInput(s,f,camera));Require(value.metadata.x==0,"Raster fixture left the qualified Face scalar domain: "+value.metadata.x);
            if(debug==5)return new Color(f.regionCode,f.vertexAlpha,value.metadata.z,value.metadata.y);
            if(debug==6)return new Color(value.noseFactor.x,value.noseFactor.y,value.noseFactor.z,1);
            if(debug==7)return new Color(value.albedo.x,value.albedo.y,value.albedo.z,1);
            if(debug==8)return new Color(value.lighting.x,value.lighting.y,value.lighting.z,1);
            return debug==9?(Color)value.target1:(Color)value.target0;
        }
        static Oracle.Input OracleInput(Scenario s,Surface f,Camera camera)
        {
            return new Oracle.Input{
                diagnostic=Diagnostic(s),diffuse=new Vector4(s.post.r,s.post.g,s.post.b,s.diffuse.a),normal=V4(f.normal),position=V4(f.position),noseView=V4(f.noseView),routing=new Vector4(f.regionCode,f.vertexAlpha,f.routing.y,f.receiver),smoothness=s.smoothness,
                shallow0=s.shallow[0].linear,shallow1=s.shallow[1].linear,shallow2=s.shallow[2].linear,shadow0=s.shadow[0].linear,shadow1=s.shadow[1].linear,shadow2=s.shadow[2].linear,
                outline0=s.outline[0],outline1=s.outline[1],outline2=s.outline[2],head0=s.head0,head1=s.head1,head2=s.head2,
                material=new Vector4(s.tint.a,s.fade,s.receive,s.stencil),noseParams=s.nose,map=f.lightmap,final=new Vector4(s.decolorization.x,s.decolorization.y,s.overrideAmount,0),overrideColor=s.overrideColor,
                camera=V4(camera.transform.position),actorPositionRadius=s.actorPositionRadius,actorColor28=s.actorColor7,actorControls=new Vector4(s.actorColor7.w,s.actorOther.x,s.actorOther.y,s.actorOther.z),avatar=s.avatar,gradientShape=s.gradientShape,gradientColor=s.gradientColor,
                post0=s.postPalette[0],post1=s.postPalette[1],post2=s.postPalette[2],post3=s.postPalette[3],post4=s.postPalette[4],post5=s.postPalette[5],skin0=s.skinPalette[0],skin1=s.skinPalette[1],skin2=s.skinPalette[2],skin3=s.skinPalette[3],skin4=s.skinPalette[4],skin5=s.skinPalette[5],
                ambientBlack=s.ambientBlack,ambientSkin=s.ambientSkin,ambientOther=s.ambientOther,tonemap=new Vector4(s.tonemap.x,s.tonemap.y,s.actorOther.w,s.shadowState.x),shadow=new Vector4(s.shadowState.z,s.shadowState.w,s.shadowState.y,511),additional=V4(f.additional)};
        }
        static Surface SurfaceAt(Scenario s,Triangle triangle,Vector3 weights,Camera camera)
        {
            Vector2 angle=VertexAngle(s,triangle.model,XYZ(s.middle)),uv=Mix(triangle.uv,weights);
            float u=0,fallback=0,flag=0,region=0,vertexAlpha=0;Vector3 noseView=Vector3.zero;
            for(int v=0;v<3;v++)
            {
                u+=(angle.x>0?1-triangle.uv[v].x:triangle.uv[v].x)*weights[v];fallback+=(angle.x>0?triangle.uv3[v].y:triangle.uv3[v].x)*weights[v];
                uint blue=(uint)(triangle.colors[v].b*255f+.5f);flag+=(blue&16u)*weights[v];region+=(-.200000003f*(blue&3u)+.899999976f)*weights[v];vertexAlpha+=triangle.colors[v].a*weights[v];
                noseView+=(camera.transform.position-triangle.world[v])*weights[v];
            }
            bool uniformAlpha=triangle.colors[0].a==triangle.colors[1].a&&triangle.colors[1].a==triangle.colors[2].a;
            bool uniformBlue=triangle.colors[0].b==triangle.colors[1].b&&triangle.colors[1].b==triangle.colors[2].b;
            // A constant varying has zero raster derivatives and remains exact;
            // summing three independently rounded CPU weights can shift an ULP.
            if(uniformAlpha)vertexAlpha=triangle.colors[0].a;
            if(uniformBlue)region=-.200000003f*(((uint)(triangle.colors[0].b*255+.5f))&3u)+.899999976f;
            Color selected=SampleLightmap(new Vector2(u,uv.y)),raw=SampleLightmap(uv);
            return new Surface{position=Mix(triangle.world,weights),normal=Mix(triangle.normals,weights),additional=Mix(triangle.additional,weights),uv=uv,weights=weights,noseView=noseView,
                routing=new Vector4(u,angle.x,flag,fallback),receiver=1-s.actorOther.y,regionCode=region,vertexAlpha=vertexAlpha,lightmap=DecodeLightmap(selected,raw,flag,fallback),
                stable=Mathf.Abs(flag-.5f)>.0001f&&Mathf.Abs(Mathf.Clamp01(selected.g)-.4f)>.00015f&&Mathf.Abs(Mathf.Clamp01(selected.g)-.95f)>.00015f&&Mathf.Abs(region-.6f)>.00002f&&Mathf.Abs(region-.8f)>.00002f&&Mathf.Abs(region-.85f)>.00002f&&(uniformAlpha||Mathf.Abs(vertexAlpha-.5f)>.00002f)};
        }
        static void ValidateMissingAndDomain(Report report,Camera camera,Triangle triangle,Material material,int pass,List<UnityEngine.Object> owned)
        {
            var s=MakeScenario();Bind(material,s,owned);var masks=new List<int>{0};for(int bit=0;bit<9;bit++)masks.Add(511^(1<<bit));masks.Add(511);
            foreach(int mask in masks)
            {
                material.SetFloat("_ZZZFaceProvidedMask",mask);int missing=511&~mask;material.SetFloat("_ZZZFaceValueDebug",1);
                Check(report,"provided"+mask+"-qualified0-status",1,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>new Color(missing,511,missing==0?1:0,missing),true);report.maskFixtures++;
                if(missing==0)continue;material.SetFloat("_ZZZFaceValueDebug",0);Check(report,"provided"+mask+"-diagnostic",0,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>Diagnostic(s));report.maskFixtures++;
            }
            foreach(string local in new[]{"post","surface","angle"})
            {
                s=MakeScenario();Bind(material,s,owned);int missing=local=="post"?1:2;
                if(local=="post")material.SetFloat("_ZZZStandardPostColorAvailable",0);if(local=="surface")material.SetFloat("_ZZZFaceSurfaceAvailable",0);if(local=="angle")material.SetVector("_ZZZFaceMiddlePosition",s.actorPositionRadius);
                material.SetFloat("_ZZZFaceValueDebug",1);Check(report,"local-"+local+"-status",1,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>new Color(missing,511,0,missing),true);report.maskFixtures++;
                material.SetFloat("_ZZZFaceValueDebug",0);Check(report,"local-"+local+"-diagnostic",0,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>Diagnostic(s));report.maskFixtures++;
            }
            foreach(int domain in new[]{0,1,2,3})
            {
                s=MakeScenario();if(domain==0)s.tonemap.y=s.tonemap.x;if(domain==1)s.post.r=-.2f;if(domain==2)s.head1=s.head2=Vector4.zero;if(domain==3)s.smoothness=new Vector4(.666666687f,.666666687f,.666666687f,0);Bind(material,s,owned);
                material.SetFloat("_ZZZFaceValueDebug",1);Check(report,"source-domain"+domain+"-status",1,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>new Color(0,511,0,512),true);report.domainFixtures++;
                material.SetFloat("_ZZZFaceValueDebug",0);Check(report,"source-domain"+domain+"-diagnostic",0,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>Diagnostic(s));report.domainFixtures++;
            }
            s=MakeScenario();Bind(material,s,owned);material.SetFloat("_ZZZFaceValueMode",2);material.SetFloat("_ZZZFaceValueDebug",1);Check(report,"unsupported-mode2",1,camera,triangle,s,Draw(camera,triangle.mesh,triangle.model,material,pass),f=>new Color(511,511,0,511),true);report.maskFixtures++;
        }
        static void UniformColor(Triangle t,float blue,float alpha)
        {
            t.colors=Enumerable.Repeat(new Color(.2f,.7f,blue/255f,alpha),3).ToArray();t.mesh.colors=t.colors;
        }
        static void ValidateSkinAlphaAndHead(Report report,Camera camera,Triangle t,Material material,int pass,List<UnityEngine.Object> owned)
        {
            Color[] saved=t.colors;
            foreach(float diffuseAlpha in new[]{0f,.43f,1f})foreach(float materialAlpha in new[]{0f,.67f,1f})foreach(float vertexAlpha in new[]{.17f,.5f,.83f})
            {
                var s=MakeScenario();s.diffuse.a=diffuseAlpha;s.tint.a=materialAlpha;s.head0=Vector4.zero;s.head1=new Vector4(0,0,-1.6f,0);s.head2=new Vector4(.1f,1,.1f,0);UniformColor(t,16,vertexAlpha);Bind(material,s,owned);
                Color[] observedBoundary=null;
                if(vertexAlpha==.5f){material.SetFloat("_ZZZFaceValueDebug",5);observedBoundary=Draw(camera,t.mesh,t.model,material,pass);material.SetFloat("_ZZZFaceValueDebug",0);}
                Check(report,"alpha-roles-diffuse"+diffuseAlpha+"-material"+materialAlpha+"-vertex"+vertexAlpha,0,camera,t,s,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(s,f,camera,0),false,true,observedBoundary);report.alphaFixtures++;
                material.SetFloat("_ZZZFaceValueDebug",5);Check(report,"alpha-shared-skin-state-"+report.alphaFixtures,5,camera,t,s,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(s,f,camera,5),true,false,observedBoundary);report.alphaFixtures++;
            }
            foreach(float alpha in new[]{Previous(.5f),.5f,Adjacent(.5f)})
            {
                var s=MakeScenario();UniformColor(t,16,alpha);Bind(material,s,owned);material.SetFloat("_ZZZFaceValueDebug",5);
                Color[] observed=Draw(camera,t.mesh,t.model,material,pass);
                Check(report,"strict-vertex-alpha-"+BitConverter.SingleToInt32Bits(alpha),5,camera,t,s,observed,f=>Expected(s,f,camera,5),false,false,observed);report.alphaFixtures++;
                material.SetFloat("_ZZZFaceValueDebug",0);Check(report,"strict-vertex-alpha-color-"+BitConverter.SingleToInt32Bits(alpha),0,camera,t,s,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(s,f,camera,0),false,false,observed);report.alphaFixtures++;
            }
            t.colors=saved;t.mesh.colors=saved;
            foreach(bool allBlack in new[]{false,true})
            {
                var zero=MakeScenario();zero.post.r=0;if(allBlack)zero.post.g=zero.post.b=0;zero.overrideAmount=0;zero.decolorization=new Vector4(1,1,0,0);Bind(material,zero,owned);
                Check(report,allBlack?"all-black-post-overlay-positive-power":"zero-red-post-overlay-positive-power",0,camera,t,zero,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(zero,f,camera,0));report.rasterFixtures++;
            }
            var nose=MakeScenario();nose.head0=Vector4.zero;nose.head1=new Vector4(0,0,-1.6f,0);nose.head2=new Vector4(.1f,1,.1f,0);Bind(material,nose,owned);
            var witness=Check(report,"hdr-outline-nose-head-view",0,camera,t,nose,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(nose,f,camera,0),false,true);
            Require(witness.distinguishesWrongOutline>100,"HDR outline fixture must distinguish normalized/region-selected outline inputs.");report.rasterFixtures++;
            foreach(float stencil in new[]{Previous(.5f),.5f,Adjacent(.5f)})
            {
                var s=MakeScenario();s.stencil=stencil;Bind(material,s,owned);Check(report,"stencil-branch-"+BitConverter.SingleToInt32Bits(stencil),0,camera,t,s,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(s,f,camera,0));report.rasterFixtures++;
            }
        }
        static void ValidateHostileCandidate(Report report,Camera camera,Triangle t,Material material,int pass,List<UnityEngine.Object> owned)
        {
            var s=MakeScenario();Bind(material,s,owned);
            material.SetFloat("_ZZZStandardInputs",1);material.SetFloat("_UseVertexColor",1);material.SetFloat("_VertexColorStrength",1);material.SetFloat("_UseNormalMap",1);material.SetFloat("_NormalScale",5);material.SetFloat("_SurfaceType",1);material.SetFloat("_Cutoff",1);material.SetFloat("_AmbientStrength",7);material.SetFloat("_ReceiveShadow",0);material.SetFloat("_MatCapStrength",1);material.EnableKeyword("_MATCAP_ON");
            material.SetFloat("_UseOverlayTex",1);material.SetFloat("_ZZZOverlayAvailable",0);
            Check(report,"supplied-face-ignores-candidate-clip-tint-normal-matcap-and-generic-overlay",0,camera,t,s,Draw(camera,t.mesh,t.model,material,pass),f=>Expected(s,f,camera,0));report.hostileCandidateFixtures++;
            Check(report,"supplied-face-ignores-urp-fog-mainlight",0,camera,t,s,DrawHostile(camera,t.mesh,t.model,material,pass),f=>Expected(s,f,camera,0));report.hostileCandidateFixtures++;
            // The mode0 baseline is observed twice under different supplied-only
            // values, preserving its candidate behavior without calling it native.
            Bind(material,s,owned);material.SetFloat("_ZZZFaceValueMode",0);var baseline=Draw(camera,t.mesh,t.model,material,pass);
            material.SetFloat("_ZZZFaceProvidedMask",0);material.SetFloat("_ZZZStandardPostColorAvailable",0);material.SetFloat("_ZZZFaceSurfaceAvailable",0);material.SetVector("_ZZZFaceHeadRow1",new Vector4(8,-7,4,0));material.SetFloat("_ZZZFaceStencilReceiver",1);var changed=Draw(camera,t.mesh,t.model,material,pass);
            int compared=0;for(int i=0;i<baseline.Length;i++)if(Covered(baseline[i])){Require(MaxError(baseline[i],changed[i])==0,"Face mode0 changed from supplied-only values.");compared++;}Require(compared>100,"Face candidate baseline must cover the triangle.");report.hostileCandidateFixtures++;
        }
        static void ValidatePaletteConstant(Report report,Camera camera,Material material,int pass,bool reverse,List<UnityEngine.Object> owned)
        {
            var s=MakeScenario();s.tint=Color.white;s.post=Color.white;s.diffuse=Color.white;s.shallow=Enumerable.Repeat(Color.white,3).ToArray();s.shadow=Enumerable.Repeat(Color.white,3).ToArray();s.smoothness=new Vector4(.05f,.05f,.05f,0);
            s.actorPositionRadius=new Vector4(0,0,-2,100);s.actorColor7=new Vector4(.8f,.8f,.8f,1);s.actorOther=new Vector4(1,1,0,0);s.avatar=new Vector4(.8f,.8f,.8f,1);s.gradientShape=Vector4.zero;
            s.ambientBlack=s.ambientSkin=s.ambientOther=Vector4.zero;s.tonemap=new Vector4(100,200,0,0);s.shadowState=new Vector4(0,0,1,0);s.decolorization=new Vector4(1,1,0,0);s.overrideAmount=0;
            for(int p=0;p<6;p++)s.postPalette[p]=s.skinPalette[p]=Vector4.zero;s.postPalette[4]=new Vector4(1,0,0,0);s.postPalette[5]=new Vector4(0,0,1,0);
            s.head0=Vector4.zero;s.head1=new Vector4(0,1,0,0);s.head2=new Vector4(0,0,1,0);
            Matrix4x4 model=Matrix4x4.Rotate(Quaternion.Euler(13.5f,0,0));var t=MakeTriangle(camera,model,true,reverse,owned);UniformColor(t,16,.75f);t.additional=Enumerable.Repeat(Vector3.zero,3).ToArray();t.mesh.SetUVs(5,t.additional.ToList());
            Bind(material,s,owned);material.SetTexture("_LightTex",Own(owned,Solid(new Color(.5f,.5f,0,1))));material.SetFloat("_ZZZFaceValueDebug",8);
            // Constant-gate lightmap has a separate expected surface. Red Front
            // must be absent; source Sss blue must survive the actual material pass.
            int compared=0;float maximumRed=0,maximumGreen=0,minimumBlue=float.MaxValue;
            var pixels=Draw(camera,t.mesh,t.model,material,pass);foreach(Color pixel in pixels)if(Covered(pixel)){Require(Finite(pixel),"Palette sentinel nonfinite.");compared++;maximumRed=Mathf.Max(maximumRed,Mathf.Abs(pixel.r));maximumGreen=Mathf.Max(maximumGreen,Mathf.Abs(pixel.g));minimumBlue=Mathf.Min(minimumBlue,pixel.b);}
            Require(compared>100&&maximumRed<.00001f&&maximumGreen<.00001f&&minimumBlue>.05f,"Face source-derived Front/Sss blue-only raster sentinel failed.");report.rasterFixtures++;
            report.constantFrontSssPixels=compared;report.constantFrontSssMinimumBlue=minimumBlue;report.constantFrontSssMaximumRed=maximumRed;report.constantFrontSssMaximumGreen=maximumGreen;
        }
        static Result Check(Report report,string name,int debug,Camera camera,Triangle triangle,Scenario s,Color[] pixels,Func<Surface,Color> expected,bool exact=false,bool witnesses=false,Color[] observedBoundaryVaryings=null)
        {
            var r=new Result{fixture=name,debugMode=debug,perspective=!camera.orthographic,usesObservedBoundaryVaryings=observedBoundaryVaryings!=null,requestedVertexAlpha=triangle.colors[0].a};var projected=triangle.world.Select(p=>Project(camera,p)).ToArray();
            for(int y=0;y<Size;y+=2)for(int x=0;x<Size;x+=2)
            {
                int worldY=report.readbackRowsIncreaseWithWorldY?y:Size-1-y;Vector3 screen=Barycentric(new Vector2(2f*(x+.5f)/Size-1,2f*(worldY+.5f)/Size-1),projected[0],projected[1],projected[2]);
                bool inside=screen.x>.045f&&screen.y>.045f&&screen.z>.045f,outside=screen.x<-.045f||screen.y<-.045f||screen.z<-.045f;Color actual=pixels[y*Size+x];if(outside&&Covered(actual))r.coverageMismatches++;if(!inside)continue;
                Vector3 weights=new Vector3(screen.x/projected[0].w,screen.y/projected[1].w,screen.z/projected[2].w);weights/=weights.x+weights.y+weights.z;Surface f=SurfaceAt(s,triangle,weights,camera);
                if(observedBoundaryVaryings!=null)
                {
                    Color raw=observedBoundaryVaryings[y*Size+x];Require(Covered(raw)&&Finite(raw),"Boundary varying readback must be covered and finite.");
                    Require(Mathf.Abs(raw.r-f.regionCode)<=AbsoluteTolerance&&Mathf.Abs(raw.g-f.vertexAlpha)<=AbsoluteTolerance,"Boundary continuous varying left the independently predicted interpolation tolerance.");
                    f.regionCode=raw.r;f.vertexAlpha=raw.g;r.minimumObservedVertexAlpha=Mathf.Min(r.minimumObservedVertexAlpha,raw.g);r.maximumObservedVertexAlpha=Mathf.Max(r.maximumObservedVertexAlpha,raw.g);
                }
                if(!exact&&!f.stable){r.excludedDecodeBoundaryPixels++;continue;}
                Color reference=expected(f);Compare(r,actual,reference,exact,x,y);
                if(f.regionCode>.850000024f&&f.vertexAlpha<.5f)r.skinPixels++;else r.postPixels++;if(f.regionCode<.600000024f)r.region2Pixels++;else if(f.regionCode<.800000012f)r.region1Pixels++;else r.region0Pixels++;
                if(witnesses)Witness(r,s,triangle,f,camera,reference);
            }
            r.passed=r.comparedPixels>100&&r.coverageMismatches==0&&r.nonFinitePixels==0&&r.maximumNormalizedError<=1;report.results.Add(r);Require(r.passed,name+": error="+r.maximumAbsoluteError+", normalized="+r.maximumNormalizedError+", coverage="+r.coverageMismatches+", nonfinite="+r.nonFinitePixels);return r;
        }
        static void Witness(Result result,Scenario s,Triangle triangle,Surface surface,Camera camera,Color correct)
        {
            var input=OracleInput(s,surface,camera);
            var wrong=input;float blue=triangle.colors[0].b*surface.weights.x+triangle.colors[1].b*surface.weights.y+triangle.colors[2].b*surface.weights.z;wrong.routing.x=-.200000003f*(((uint)(blue*255+.5f))&3u)+.899999976f;
            if(MaxError(correct,Oracle.Evaluate(wrong).target0)>.002f)result.distinguishesPsRegionDecode++;
            wrong=input;wrong.routing.y=surface.regionCode>.850000024f&&surface.vertexAlpha<.5f?.9f:0;wrong.routing.x=wrong.routing.y==0?.9f:wrong.routing.x;
            if(MaxError(correct,Oracle.Evaluate(wrong).target0)>.002f)result.distinguishesWrongSkin++;
            wrong=input;wrong.ambientSkin=input.ambientOther;wrong.ambientOther=input.ambientSkin;
            if(MaxError(correct,Oracle.Evaluate(wrong).target0)>.002f)result.distinguishesWrongIndirect++;
            wrong=input;wrong.additional=Vector4.zero;if(MaxError(correct,Oracle.Evaluate(wrong).target0)>.002f)result.distinguishesDroppedAdditional++;
            wrong=input;wrong.outline2=surface.regionCode<.600000024f?input.outline2:surface.regionCode<.800000012f?input.outline1:input.outline0;
            if(MaxError(correct,Oracle.Evaluate(wrong).target0)>.002f)result.distinguishesWrongOutline++;
        }
        static void Compare(Result r,Color actual,Color expected,bool exact,int x,int y)
        {
            r.comparedPixels++;if(!Covered(actual))r.coverageMismatches++;if(!Finite(actual)||!Finite(expected)){r.nonFinitePixels++;return;}
            float error=MaxError(actual,expected),normalized=0;for(int c=0;c<4;c++){float delta=Mathf.Abs(actual[c]-expected[c]);bool exactChannel=r.debugMode==5?c>=2:exact;normalized=Mathf.Max(normalized,exactChannel?(delta==0?0:float.MaxValue):delta/(AbsoluteTolerance+RelativeTolerance*Mathf.Abs(expected[c])));}
            r.maximumNormalizedError=Mathf.Max(r.maximumNormalizedError,normalized);if(error>r.maximumAbsoluteError){r.maximumAbsoluteError=error;r.maximumErrorActual=actual;r.maximumErrorExpected=expected;r.maximumErrorPixelX=x;r.maximumErrorPixelY=y;}
        }
        static Color Diagnostic(Scenario s){Color tint=s.tint.linear;return new Color(s.diffuse.r*tint.r,s.diffuse.g*tint.g,s.diffuse.b*tint.b,1);}
        static float Previous(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value)-1);
        static float Adjacent(float value)=>BitConverter.Int32BitsToSingle(BitConverter.SingleToInt32Bits(value)+1);
        static void PinEvidence(Report report)
        {
            foreach(string path in new[]{ShaderDisk,IncludeRoot+"ZZZFaceMaterialBindings.hlsl",IncludeRoot+"ZZZFaceComposition.hlsl",IncludeRoot+"ZZZFaceLighting.hlsl",IncludeRoot+"ZZZFaceEyeSurface.hlsl",Root+"Tests~/ZZZ_URP/Editor/Source~/ZZZFaceCompositionChecks.cs",Root+"Tests~/ZZZ_URP/Editor/Source~/ZZZFaceLightingChecks.cs"})report.sources.Add(new Evidence{path=path,sha256=Hash(path)});
            Pin(report,NativeRoot+"vertex_DX11VertexSM50_00060.dxbc","b5d50f9126c5ff5ac79f0a47f9eb357cdd60655c373a8950400bff761b23f0dc");Pin(report,NativeRoot+"vertex_DX11VertexSM50_00060.parameters.json","849eecde53fbbea1cfb5e2a6ec0d53a120ccb64af5fc491c7209d13012953244");
            Pin(report,NativeRoot+"fragment_DX11PixelSM50_01500.dxbc","19fb654a71207f0e464e3e24d9b10a3695962feb06f1d88b1918c9c0a0f1cbc5");Pin(report,NativeRoot+"fragment_DX11PixelSM50_01500.parameters.json","39a3fe9b84b57b10ba0138f811c81dc68776223ee37a1a3b39bb8dedf0f1b8a1");
        }

        static Vector2 VertexAngle(Scenario s, Matrix4x4 model, Vector3 middle)
        {
            // Scalar instruction reference already qualified by FaceLightingChecks,
            // reproduced here to keep this fixture independent of production HLSL.
            Vector3 d = XYZ(s.actorPositionRadius) - middle, x = XYZ(model.GetColumn(0)), y = XYZ(model.GetColumn(1));
            if (!(d.sqrMagnitude > 0f) || !(x.sqrMagnitude > 0f) || !(y.sqrMagnitude > 0f)) return Vector2.zero;
            d /= Mathf.Sqrt(d.sqrMagnitude); Vector3 side = -x / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, x.sqrMagnitude));
            float upScale = 1f / Mathf.Sqrt(Mathf.Max(1.17549435e-38f, y.sqrMagnitude)), adjustment = .5f * Mathf.Abs(Vector3.Dot(side, d));
            d.x = adjustment * y.x * upScale + d.x; d.z = adjustment * y.z * upScale + d.z;
            float square = d.sqrMagnitude; if (!(square > 0f)) return Vector2.zero;
            float scale = 1f / Mathf.Sqrt(square); d.x *= scale; d.z *= scale; d.y = .00001f; d /= Mathf.Sqrt(d.sqrMagnitude);
            Matrix4x4 inverse = model.inverse; Vector3 local = XYZ(inverse.GetColumn(1)) * d.y; local = XYZ(inverse.GetColumn(0)) * d.x + local; local = XYZ(inverse.GetColumn(2)) * d.z + local;
            square = local.sqrMagnitude; if (!(square > 0f)) return Vector2.zero; local /= Mathf.Sqrt(square);
            float z = local.z, ly = local.y, maximum = Mathf.Max(Mathf.Abs(z), Mathf.Abs(ly)); if (!(maximum > 0f)) return Vector2.zero;
            float ratio = Mathf.Min(Mathf.Abs(z), Mathf.Abs(ly)) / maximum; square = ratio * ratio;
            float p = square * .0208350997f - .0851330012f; p = square * p + .180141002f; p = square * p - .330299497f; p = square * p + .999866009f;
            float angle = ratio * p; if (Mathf.Abs(ly) < Mathf.Abs(z)) angle += angle * -2f + 1.57079637f;
            if (ly < -ly) angle += BitConverter.Int32BitsToSingle(unchecked((int)0xc0490fdbu));
            if (Mathf.Max(-z, ly) >= -Mathf.Max(-z, ly) && Mathf.Min(-z, ly) < -Mathf.Min(-z, ly)) angle = -angle;
            return new Vector2(angle * .318309873f, 1f);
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
                colors = new[] { new Color(15.25f / 255f, .21f, 0f, .14f), new Color(128.25f / 255f, .76f, 17f / 255f, .35f), new Color(240.25f / 255f, .43f, 34f / 255f, .92f) },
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

        static Vector4 DecodeLightmap(Color selected, Color raw, float flag, float fallback)
        {
            float green = Mathf.Clamp01(selected.g);
            return new Vector4(flag > .5f ? Mathf.Clamp01(selected.r) : fallback, green > .400000006f && green < .949999988f ? green : Mathf.Clamp01(raw.g), flag > .5f ? Mathf.Clamp01(selected.a) : 1f, Mathf.Clamp01(raw.b));
        }

        static Color LightTexel(int x, int y) => new Color(.13f + .73f * x / (MapSize - 1f), .28f + .78f * x / (MapSize - 1f) + .05f * y / (MapSize - 1f), .19f + .61f * y / (MapSize - 1f), .27f + .57f * y / (MapSize - 1f));

        static Color SampleLightmap(Vector2 uv)
        {
            float x = uv.x * MapSize - .5f, y = uv.y * MapSize - .5f; int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            // Model D3D11's finite filter precision with rounded eight-bit
            // fractions. Adjacent bucket selection at rounding boundaries is
            // still a measured hardware residual, not a bit-exact claim.
            float fx = Mathf.Round((x - ix) * 256f) / 256f, fy = Mathf.Round((y - iy) * 256f) / 256f;
            Color lower = Color.LerpUnclamped(LightTexel(Mathf.Clamp(ix, 0, MapSize - 1), Mathf.Clamp(iy, 0, MapSize - 1)), LightTexel(Mathf.Clamp(ix + 1, 0, MapSize - 1), Mathf.Clamp(iy, 0, MapSize - 1)), fx);
            Color upper = Color.LerpUnclamped(LightTexel(Mathf.Clamp(ix, 0, MapSize - 1), Mathf.Clamp(iy + 1, 0, MapSize - 1)), LightTexel(Mathf.Clamp(ix + 1, 0, MapSize - 1), Mathf.Clamp(iy + 1, 0, MapSize - 1)), fx);
            return Color.LerpUnclamped(lower, upper, fy);
        }

        static Texture2D Lightmap()
        {
            var pixels = new Color[MapSize * MapSize]; for (int y = 0; y < MapSize; y++) for (int x = 0; x < MapSize; x++) pixels[y * MapSize + x] = LightTexel(x, y);
            var texture = new Texture2D(MapSize, MapSize, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; texture.SetPixels(pixels); texture.Apply(false, false); return texture;
        }

        static Texture2D Solid(Color value)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; texture.SetPixels(Enumerable.Repeat(value, 4).ToArray()); texture.Apply(false, false); return texture;
        }

        static Color[] Draw(Camera camera, Mesh mesh, Matrix4x4 model, Material material, int pass, Color? clear = null, bool hostile = false)
        {
            RenderTexture previous = RenderTexture.active;
            Matrix4x4 savedView = Shader.GetGlobalMatrix("unity_MatrixV"), savedProjection = Shader.GetGlobalMatrix("glstate_matrix_projection");
            string[] names = { "_WorldSpaceCameraPos", "_MainLightPosition", "_MainLightColor", "unity_LightData", "unity_FogParams", "unity_FogColor" }; var savedGlobals = names.Select(Shader.GetGlobalVector).ToArray(); var savedKeywords = Keywords.Select(Shader.IsKeywordEnabled).ToArray();
            var target = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
            var readback = new Texture2D(Size, Size, TextureFormat.RGBAFloat, false, true); var commands = new CommandBuffer { name = "ZZZ Face production supplied Forward validation" };
            try
            {
                target.Create(); commands.SetRenderTarget(target); commands.SetViewport(new Rect(0f, 0f, Size, Size)); commands.ClearRenderTarget(true, true, clear ?? Clear);
                commands.SetViewProjectionMatrices(camera.worldToCameraMatrix, camera.projectionMatrix); commands.SetGlobalVector("_WorldSpaceCameraPos", V4(camera.transform.position, 1f));
                commands.SetGlobalVector("_MainLightPosition", new Vector4(0f, 0f, 1f, 0f)); commands.SetGlobalVector("_MainLightColor", Vector4.one); commands.SetGlobalVector("unity_LightData", new Vector4(0f, 0f, 1f, 0f));
                foreach (string keyword in Keywords) commands.DisableShaderKeyword(keyword);
                if(hostile){commands.EnableShaderKeyword("FOG_EXP2");commands.SetGlobalVector("unity_FogParams", new Vector4(2f,1f,.9f,.5f));commands.SetGlobalVector("unity_FogColor",new Vector4(3f,.2f,.8f,1f));commands.SetGlobalVector("_MainLightColor",new Vector4(9f,4f,7f,1f));}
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

        static void Pin(Report report, string path, string expected) { string actual = Hash(path); report.sources.Add(new Evidence { path = path, sha256 = actual }); Require(actual == expected, "Pinned Face source differs: " + path); }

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

        static Vector3 WorldWeights(Vector3[] vertices, Vector3 point) { Vector3 e0 = vertices[1] - vertices[0], e1 = vertices[2] - vertices[0], d = point - vertices[0]; float aa = Vector3.Dot(e0, e0), ab = Vector3.Dot(e0, e1), bb = Vector3.Dot(e1, e1), da = Vector3.Dot(d, e0), db = Vector3.Dot(d, e1), denominator = aa * bb - ab * ab; float y = (bb * da - ab * db) / denominator, z = (aa * db - ab * da) / denominator; return new Vector3(1f - y - z, y, z); }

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

        static Color[] DrawHostile(Camera camera,Mesh mesh,Matrix4x4 model,Material material,int pass)=>Draw(camera,mesh,model,material,pass,null,true);
    }
}
#endif

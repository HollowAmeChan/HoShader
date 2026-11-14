using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using HoShader.ZMDURP;
using HoShader.ZMDURP.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Production material fragment versus hardware execution of unchanged original DXBC.</summary>
    public static class EndfieldNativeBodyReplayChecks
    {
        [Serializable] sealed class Manifest { public Row[] rows; public string facingReport,facingReportSha256; }
        [Serializable] sealed class Row
        {
            public string name,inputPath,inputSha256,reportPath,reportSha256,pixelSha256,rt0Path,rt0Sha256;
            public int width,height; public bool frontFace; public float backFaceNormalFlip;
            public float[] expectedCenter;
            public float materialType;
            public bool requirePostMainReorderingNegative,requireTintAlphaAoNegative,requireOmittedSaturationNegative;
            public VaryingInput varyings;
            public HairTShadow hairTResolvedShadow;
            public ScalarBinding[] materialScalars;public VectorBinding[] materialVectors;public TextureBinding[] materialTextures;
            public string[] materialKeywords;
        }
        [Serializable] sealed class ScalarBinding { public string name;public float value; }
        [Serializable] sealed class VectorBinding { public string name;public float[] values; }
        [Serializable] sealed class TextureBinding { public string name;public int slot; }
        [Serializable] sealed class VaryingInput { public float[] normal,tangent,uv,position; }
        [Serializable] sealed class HairTShadow
        {
            public float sceneR,roleG,castShadow;
            public Calibration calibration;
        }
        [Serializable] sealed class Calibration
        {
            public string inputPath,inputSha256,reportPath,reportSha256;
            public RawTarget[] renderTargets;
        }
        [Serializable] sealed class RawTarget { public int index,width,height;public string path,sha256,format; }
        [Serializable] sealed class NativeInput
        {
            public Constant[] constants; public TextureInput[] textures;public BufferInput[] buffers;
            public string vertexHlsl,pixelHlsl,boundary;
        }
        [Serializable] sealed class Constant { public int slot; public string stage; public float[] values; }
        [Serializable] sealed class TextureInput { public int slot,width,height,depth,rowPitch; public string path,format; }
        [Serializable] sealed class BufferInput { public int slot; public string path; }
        [Serializable] sealed class NativeReport { public bool passed,originalPixelShaderUnchanged,varyingSignatureValidated; public string inputSha256; public NativeProgram pixelShader; public NativeResource[] resources; public Rasterizer rasterizer; public RawTarget[] renderTargets; }
        [Serializable] sealed class Rasterizer { public bool frontCounterClockwise; }
        [Serializable] sealed class NativeProgram { public string path,sha256; }
        [Serializable] sealed class NativeResource { public string type,Path,sha256; public int Slot; }
        [Serializable] sealed class Observation
        {
            public string name,nativeInputSha256,nativeReportSha256,nativePixelSha256,nativeOutputSha256;
            public float materialType;
            public bool expectedFrontFace,observedFrontFace,facingCalibrationPassed,compiledBeforeFirstDraw,passed;
            public Color expected,actual,facingOracle,normalDiagnostic;
            public float maxAbsoluteError,maxRelativeError,tolerance;
            public int productionDraws,oracleDraws,nonfiniteComponents;
            public bool omittedSaturationNegativeRequired,omittedSaturationRejected;
            public string omittedSaturationSelection;
            public Color omittedSaturationActual;public float omittedSaturationError;public int negativeControlDraws;
            public bool postMainReorderingNegativeRequired,postMainReorderingRejected,tintAlphaAoNegativeRequired,tintAlphaAoRejected;
            public Color reorderedPostMainActual,tintAlphaAoActual;
            public float reorderedPostMainError,tintAlphaAoError;
            public int postMainReorderingNegativeDraws,tintAlphaAoNegativeDraws;
            public bool rawVaryingAdapter,rawVaryingCalibrationPassed,unmodifiedVertexChecked,unmodifiedVertexPassed;
            public Color rawNormal,rawTangent,rawUvDepth,rawPosition,unmodifiedVertexActual;
            public float rawVaryingError,unmodifiedVertexError;
            public int rawVaryingCalibrationDraws,unmodifiedVertexDraws;
            public bool hairTResolvedShadowBound;
            public string hairTShadowCalibrationInputSha256,hairTShadowCalibrationReportSha256,hairTShadowCalibrationPixelSha256,hairTShadowRawSha256;
            public Color hairTResolvedShadow;
        }
        [Serializable] sealed class SourceHash { public string file,sha256; }
        [Serializable] sealed class TextureUpload
        {
            public int slot,sourceWidth,sourceHeight,sourceRowPitch,uploadedWidth,uploadedHeight;
            public string path,sha256,wrapMode;
            public bool expandedConstant;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-native-material-whole-ps-v2",startedUtc,completedUtc,unity,device,api,colorSpace,manifest,manifestSha256,error;
            public string nativeFacingReportSha256;
            public string runnerSha256;
            public string boundary="Selected controlled dry material fixtures: original unchanged complete PS versus production material fragment. Body/Face use the unmodified production vertex stage. Explicit raw-varying rows use a temporary vertex adapter plus an unchanged production EndfieldFragment, with four independent GPU varying read-backs and default-frame unmodified-vertex cross-checks. Synthetic textures/CP, no punctual lights/weather/IV/fog. Not an original game frame, original-model VS or full-scene parity.";
            public bool passed; public List<Observation> observations=new List<Observation>();
            public List<SourceHash> productionSources=new List<SourceHash>();
            public List<TextureUpload> textureUploads=new List<TextureUpload>();
            public string mutation="Temporary exact production shader copies exercise omission of main saturation and, when explicitly required by the original manifest, incorrect post-main reordering and tinted-alpha AO. No production source is modified.";
        }
        const int Size=17;
        const float AbsoluteTolerance=2e-5f,RelativeTolerance=2e-5f;
        static Report report;
        static Manifest manifest;
        static string output,tempAssets;
        static int tick;
        static Scene scene;
        static Camera camera;
        static MeshRenderer surface;
        static MeshFilter filter;
        static Mesh front,back;
        static Material oracle;
        static Shader noSaturationShader,reorderedPostMainShader,tintAlphaAoShader,controlledVaryingsShader;
        static List<Object> disposable;
        static RenderPipelineAsset previousDefault,previousQuality;
        static bool settingsCaptured,previousAsync;
        static bool hasNonBody,hasRawVaryings;

        public static void Run()
        {
            report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,
                device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString()};
            try
            {
                if(!Application.isBatchMode)throw new InvalidOperationException("Use an isolated batchmode Unity process.");
                if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)throw new InvalidOperationException("Native replay reference requires D3D11.");
                string[] args=Environment.GetCommandLineArgs();int index=Array.IndexOf(args,"-endfieldNativeBodyManifest");
                if(index<0||index+1>=args.Length)throw new ArgumentException("Pass -endfieldNativeBodyManifest with the native replay manifest JSON.");
                report.manifest=Path.GetFullPath(args[index+1]);report.manifestSha256=Hash(report.manifest);
                manifest=JsonUtility.FromJson<Manifest>(File.ReadAllText(report.manifest));
                if(manifest?.rows==null||manifest.rows.Length<2)throw new InvalidDataException("At least two original front/back replay rows are required.");
                if(string.IsNullOrWhiteSpace(manifest.facingReport))throw new InvalidDataException("Independent original-raster facing report required.");
                report.nativeFacingReportSha256=Hash(manifest.facingReport);
                if(!string.IsNullOrEmpty(manifest.facingReportSha256))Verify(manifest.facingReport,manifest.facingReportSha256);
                hasNonBody=manifest.rows.Any(x=>x.materialType!=0);hasRawVaryings=manifest.rows.Any(HasVaryings);
                if(hasRawVaryings&&manifest.rows.Any(x=>!HasVaryings(x)))throw new InvalidDataException("Do not mix explicit raw-varying adapters with unmodified-vertex rows in one manifest.");
                report.runnerSha256=Hash(Path.GetFullPath("Assets/Editor/EndfieldNativeBodyReplayChecks.cs"));
                output=Path.GetFullPath("TestResults/"+(hasNonBody?"NativeMaterialReplayChecks/":"NativeBodyReplayChecks/")+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));Directory.CreateDirectory(output);
                disposable=new List<Object>();previousAsync=ShaderUtil.allowAsyncCompilation;previousDefault=GraphicsSettings.defaultRenderPipeline;
                previousQuality=QualitySettings.renderPipeline;settingsCaptured=true;ShaderUtil.allowAsyncCompilation=false;
                scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                tempAssets=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldNativeBodyReplay");Directory.CreateDirectory(tempAssets);AssetDatabase.Refresh();
                var renderer=ScriptableObject.CreateInstance<UniversalRendererData>();renderer.renderingMode=RenderingMode.Forward;
                AssetDatabase.CreateAsset(renderer,tempAssets+"/Renderer.asset");
                var pipeline=UniversalRenderPipelineAsset.Create(renderer);pipeline.supportsHDR=true;pipeline.msaaSampleCount=1;
                AssetDatabase.CreateAsset(pipeline,tempAssets+"/Pipeline.asset");
                GraphicsSettings.defaultRenderPipeline=pipeline;QualitySettings.renderPipeline=pipeline;
                RenderSettings.fog=false;RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=Color.black;RenderSettings.reflectionIntensity=0;
                var go=new GameObject("Whole Body comparison camera");camera=go.AddComponent<Camera>();
                camera.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);camera.orthographic=false;
                camera.fieldOfView=60;camera.nearClipPlane=.1f;camera.farClipPlane=10;camera.aspect=1;
                camera.cullingMask=1<<30;camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Color.clear;
                camera.allowHDR=true;camera.allowMSAA=false;var data=camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing=false;data.antialiasing=AntialiasingMode.None;data.dithering=false;
                var quad=new GameObject("Production Body constant-resource quad");quad.layer=30;quad.transform.position=new Vector3(0,0,2);
                filter=quad.AddComponent<MeshFilter>();surface=quad.AddComponent<MeshRenderer>();
                front=Quad(false);back=Quad(true);disposable.Add(front);disposable.Add(back);
                var light=new GameObject("Controlled directional").AddComponent<Light>();light.type=LightType.Directional;light.shadows=LightShadows.None;
                light.intensity=1;light.color=Color.white;light.transform.rotation=Quaternion.identity;RenderSettings.sun=light;
                string source=Path.GetFullPath("../Tools/endfield-front-face-oracle.shader.txt");
                File.Copy(source,tempAssets+"/Facing.shader");AssetDatabase.ImportAsset(tempAssets+"/Facing.shader",ImportAssetOptions.ForceSynchronousImport);
                oracle=new Material(AssetDatabase.LoadAssetAtPath<Shader>(tempAssets+"/Facing.shader"));disposable.Add(oracle);
                PrepareNegativeControl();
                Shader.SetGlobalVector("_EndfieldExternalFlags",Vector4.zero);Shader.SetGlobalVector("_EndfieldPunctualState",Vector4.zero);
                Shader.SetGlobalVector("_EndfieldPunctualResources",Vector4.zero);Shader.SetGlobalFloat("_EndfieldIlluminationScreenMaskValid",1);
                Shader.SetGlobalFloat("_EndfieldCharacterCubemapValid",0);
                tick=-3;EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }

        static void Tick()
        {
            try
            {
                if(++tick<0){EditorApplication.QueuePlayerLoopUpdate();return;}
                if(tick<manifest.rows.Length){RunRow(manifest.rows[tick]);EditorApplication.QueuePlayerLoopUpdate();return;}
                Finish(null);
            }
            catch(Exception e){Finish(e);}
        }

        static void RunRow(Row row)
        {
            Verify(row.inputPath,row.inputSha256);Verify(row.reportPath,row.reportSha256);Verify(row.rt0Path,row.rt0Sha256);
            var nativeReport=JsonUtility.FromJson<NativeReport>(File.ReadAllText(row.reportPath));
            if(!nativeReport.passed||!nativeReport.originalPixelShaderUnchanged||!nativeReport.varyingSignatureValidated
                ||!Same(nativeReport.pixelShader.sha256,row.pixelSha256)||nativeReport.rasterizer==null
                ||nativeReport.rasterizer.frontCounterClockwise!=row.frontFace)
                throw new InvalidDataException("Native report is not an unchanged, successful original PS replay: "+row.name);
            Verify(nativeReport.pixelShader.path,row.pixelSha256);
            foreach(var resource in nativeReport.resources??Array.Empty<NativeResource>())
                if(resource.type=="Texture")Verify(resource.Path,resource.sha256);
            if(row.expectedCenter==null||row.expectedCenter.Length!=4)throw new InvalidDataException("Expected raw RGBA missing.");
            byte[] raw=File.ReadAllBytes(row.rt0Path);int center=((row.height/2)*row.width+row.width/2)*16;
            for(int c=0;c<4;c++)if(BitConverter.ToSingle(raw,center+c*4)!=row.expectedCenter[c])throw new InvalidDataException("Manifest center differs from hashed original raw output.");
            for(int i=0;i<raw.Length;i++)if(raw[i]!=raw[center+i%16])throw new InvalidDataException("Original constant-varying reference is not uniform.");
            var input=JsonUtility.FromJson<NativeInput>(File.ReadAllText(row.inputPath));
            string vertex=Regex.Replace(input.vertexHlsl??"",@"\s+","");
            if(!HasVaryings(row))
            {
                foreach(string required in new[]{"o.pos=float3(0,0,2)","o.n=float3(0,0,-1)","o.t=float4(1,0,0,1)","o.uv=.5"})
                    if(!vertex.Contains(required))throw new InvalidDataException("Unsupported original controlled varying contract: "+required);
            }
            else
            {
                VerifyVarying(vertex,"pos",3,row.varyings.position);VerifyVarying(vertex,"n",3,row.varyings.normal);
                VerifyVarying(vertex,"t",4,row.varyings.tangent);VerifyVarying(vertex,"uv",2,row.varyings.uv);
            }
            var observation=new Observation{name=row.name,materialType=row.materialType,nativeInputSha256=Hash(row.inputPath),nativeReportSha256=Hash(row.reportPath),
                nativePixelSha256=row.pixelSha256,nativeOutputSha256=Hash(row.rt0Path),expectedFrontFace=row.frontFace,
                expected=new Color(row.expectedCenter[0],row.expectedCenter[1],row.expectedCenter[2],row.expectedCenter[3])};
            report.observations.Add(observation);
            filter.sharedMesh=row.frontFace?front:back;
            observation.facingOracle=Capture(oracle,0,row.name+"-facing",out int oracleFinite);observation.oracleDraws=1;
            observation.observedFrontFace=observation.facingOracle.r>.5f;
            observation.facingCalibrationPassed=observation.observedFrontFace==row.frontFace&&Mathf.Abs(observation.facingOracle.g-.25f)<1e-6f;
            if(!observation.facingCalibrationPassed)throw new InvalidDataException("Production raster facing does not match the independently calibrated native row.");
            var material=Configure(input,row,observation,nativeReport);disposable.Add(material);
            if(HasVaryings(row))CalibrateVaryings(material,row,observation);
            int pass=material.FindPass("ForwardLit");ShaderUtil.CompilePass(material,pass,true);
            observation.compiledBeforeFirstDraw=ShaderUtil.IsPassCompiled(material,pass);
            if(!observation.compiledBeforeFirstDraw)throw new InvalidOperationException("ForwardLit compile did not finish before first draw.");
            observation.actual=Capture(material,pass,row.name+"-production",out int nonfinite);observation.productionDraws=1;
            observation.nonfiniteComponents=nonfinite+oracleFinite;
            for(int c=0;c<4;c++)
            {
                float delta=Mathf.Abs(observation.actual[c]-observation.expected[c]);
                observation.maxAbsoluteError=Mathf.Max(observation.maxAbsoluteError,delta);
                observation.maxRelativeError=Mathf.Max(observation.maxRelativeError,delta/Mathf.Max(1e-8f,Mathf.Abs(observation.expected[c])));
            }
            observation.tolerance=AbsoluteTolerance+RelativeTolerance*Mathf.Max(Mathf.Max(Mathf.Abs(observation.expected.r),Mathf.Abs(observation.expected.g)),Mathf.Max(Mathf.Abs(observation.expected.b),Mathf.Abs(observation.expected.a)));
            observation.passed=observation.maxAbsoluteError<=observation.tolerance&&observation.nonfiniteComponents==0;
            if(HasVaryings(row))
            {
                observation.passed&=observation.rawVaryingCalibrationPassed;
                if(IsDefaultVarying(row.varyings))
                {
                    var unmodified=new Material(Shader.Find("HoShader/Endfield/URP/Character"));unmodified.CopyPropertiesFromMaterial(material);
                    unmodified.shaderKeywords=material.shaderKeywords;disposable.Add(unmodified);
                    observation.unmodifiedVertexActual=Capture(unmodified,unmodified.FindPass("ForwardLit"),row.name+"-unmodified-vertex",out int finite);
                    observation.unmodifiedVertexChecked=true;observation.unmodifiedVertexDraws=1;observation.nonfiniteComponents+=finite;
                    observation.unmodifiedVertexError=Difference(observation.unmodifiedVertexActual,observation.expected);
                    observation.unmodifiedVertexPassed=finite==0&&observation.unmodifiedVertexError<=observation.tolerance;
                    observation.passed&=observation.unmodifiedVertexPassed;
                }
            }
            float expectedLuma=observation.expected.r*.2126729041f+observation.expected.g*.715152204f+observation.expected.b*.0721750036f;
            float chroma=Mathf.Max(observation.expected.r,Mathf.Max(observation.expected.g,observation.expected.b))
                -Mathf.Min(observation.expected.r,Mathf.Min(observation.expected.g,observation.expected.b));
            // Final RGB can be bright solely because Cloth emission is added
            // AFTER S. Its luminance cannot establish source main activation.
            // Such rows use an explicit requirement from the independent
            // original main-color source cut, retaining the strict threshold.
            bool nativeEmission=row.materialType==1&&material.GetFloat("_EmissionStrength")!=0;
            observation.omittedSaturationNegativeRequired=row.requireOmittedSaturationNegative||(!nativeEmission&&expectedLuma>.7f&&chroma>.2f);
            observation.omittedSaturationSelection=row.requireOmittedSaturationNegative?"Explicit original main-color source-cut requirement"
                :nativeEmission?"Final emission brightness cannot infer main-S activation; no inferred requirement":"Legacy no-emission luminance/chroma selection";
            if(observation.omittedSaturationNegativeRequired)
            {
                var negative=new Material(noSaturationShader);negative.CopyPropertiesFromMaterial(material);negative.shaderKeywords=material.shaderKeywords;disposable.Add(negative);
                observation.omittedSaturationActual=Capture(negative,negative.FindPass("ForwardLit"),row.name+"-omitted-saturation",out int negativeFinite);
                observation.negativeControlDraws=1;observation.nonfiniteComponents+=negativeFinite;
                for(int c=0;c<4;c++)observation.omittedSaturationError=Mathf.Max(observation.omittedSaturationError,Mathf.Abs(observation.omittedSaturationActual[c]-observation.expected[c]));
                observation.omittedSaturationRejected=observation.omittedSaturationError>Mathf.Max(.001f,observation.tolerance*100)&&negativeFinite==0;
                observation.passed&=observation.omittedSaturationRejected;
            }
            observation.postMainReorderingNegativeRequired=row.requirePostMainReorderingNegative;
            if(row.requirePostMainReorderingNegative)
            {
                observation.postMainReorderingRejected=CaptureRegression(reorderedPostMainShader,material,row.name+"-reordered-post-main",
                    observation.expected,observation.tolerance,out observation.reorderedPostMainActual,out observation.reorderedPostMainError,out int finite);
                observation.postMainReorderingNegativeDraws=1;observation.nonfiniteComponents+=finite;
                observation.passed&=observation.postMainReorderingRejected;
            }
            observation.tintAlphaAoNegativeRequired=row.requireTintAlphaAoNegative;
            if(row.requireTintAlphaAoNegative)
            {
                observation.tintAlphaAoRejected=CaptureRegression(tintAlphaAoShader,material,row.name+"-tint-alpha-ao",
                    observation.expected,observation.tolerance,out observation.tintAlphaAoActual,out observation.tintAlphaAoError,out int finite);
                observation.tintAlphaAoNegativeDraws=1;observation.nonfiniteComponents+=finite;
                observation.passed&=observation.tintAlphaAoRejected;
            }
            // Independent production normal diagnostic aids localization; it is never substituted for the first full-color draw.
            var normal=new Material(material);disposable.Add(normal);normal.SetFloat("_DebugMode",2);
            observation.normalDiagnostic=Capture(normal,pass,row.name+"-normal",out _);
            Debug.Log("ZMD_BODY_DXBC "+(observation.passed?"PASS ":"FAIL ")+row.name+" expected="+observation.expected+" actual="+observation.actual+" error="+observation.maxAbsoluteError);
        }

        static Material Configure(NativeInput input,Row row,Observation observation,NativeReport originalReport)
        {
            var m=new Material(HasVaryings(row)?controlledVaryingsShader:Shader.Find("HoShader/Endfield/URP/Character"));
            bool hairTShadow=row.hairTResolvedShadow?.calibration!=null&&!string.IsNullOrEmpty(row.hairTResolvedShadow.calibration.inputPath);
            bool hairTSurface=row.materialType==3&&(row.materialScalars??Array.Empty<ScalarBinding>()).Any(x=>x.name=="_Surface"&&x.value>0.5f);
            if(hairTShadow!=hairTSurface)throw new InvalidDataException("HairT surface and explicit resolved-shadow calibration must be declared together.");
            if(row.materialType<0||row.materialType>4||row.materialType!=Mathf.Floor(row.materialType))throw new InvalidDataException("Only explicitly mapped Body/Cloth/Face/Hair/Eye fixtures are supported.");
            m.SetFloat("_MaterialType",row.materialType);m.SetFloat("_NativeIllumination",1);m.SetFloat("_SkinNative",1);
            m.SetFloat("_Cull",0);m.SetFloat("_Surface",0);m.SetFloat("_AlphaClip",0);m.SetFloat("_OutlineWidth",0);
            m.SetFloat("_UsePackedMap",0);m.SetFloat("_NormalEncoding",1);m.SetFloat("_OcclusionStrength",1);
            m.SetFloat("_UseDiffRamp",1);m.SetFloat("_SkinLutStrength",1);m.SetFloat("_SkinLutLayout",0);m.SetFloat("_SkinLutFlipY",0);
            m.SetFloat("_SpecularStrength",1);m.SetFloat("_FaceLipStrength",0);m.SetFloat("_FaceHighlightStrength",0);
            m.SetFloat("_MatcapStrength",0);m.SetFloat("_RimStrength",0);m.SetFloat("_EmissionStrength",0);m.SetFloat("_IndirectIntensity",0);
            m.SetFloat("_UseEmotionMap",0);m.SetFloat("_UseNativeHighlight",0);m.SetFloat("_BackFaceNormalFlip",row.backFaceNormalFlip);
            float[] global=CB(input,1),light=CB(input,3),shadow=CB(input,5),material=CB(input,6);
            if(material[5]!=row.backFaceNormalFlip)throw new InvalidDataException("Front/back scalar differs from hashed original CB.");
            if(global[4*4+3]!=0||global[(110+1)*4+1]<.5f)throw new InvalidDataException("This runner requires perspective camera and explicit native CustomTint.");
            if(row.materialType==0)
            {
                m.SetFloat("_Roughness",1-material[0]);m.SetFloat("_Reflectivity",material[1]);m.SetFloat("_Metallic",material[2]);m.SetFloat("_BumpScale",material[3]);
                m.SetVector("_BaseColor",Vector(material,6));m.SetFloat("_SkinRimOffScale",material[48]);m.SetVector("_SDFRimColor",Vector(material,13));
            }
            else if(row.materialScalars==null||row.materialVectors==null||row.materialTextures==null||row.materialKeywords==null)
                throw new InvalidDataException("Non-Body fixtures require explicit source-scalar/vector/resource/keyword mappings.");
            if(row.materialType==2)
                // The selected original Highlight keyword has unit texture contribution;
                // the UPM exposes its optional compatibility strength separately.
                m.SetFloat("_FaceLipStrength",row.materialKeywords.Contains("_HIGHLIGHT_MAP")?1:0);
            float[] perDraw=CB(input,2);
            if(perDraw.Length<20||(BitConverter.ToUInt32(BitConverter.GetBytes(perDraw[19]),0)&16u)!=0)
                throw new InvalidDataException("This runner requires the explicitly mapped non-skinned original per-draw reference-frame fallback.");
            var block=new MaterialPropertyBlock();block.SetVector("_EndfieldIlluminationState",new Vector4(1,2,1,0));
            // The controlled original VS supplies world-space varyings while
            // its PS reads a separate per-draw reference frame. The Unity
            // quad's translated object matrix is not that original frame.
            block.SetFloat("_SkinNativeReferenceFrameEnabled",1);
            block.SetVector("_SkinNativeReferenceFrameX",Vector(perDraw,0));
            block.SetVector("_SkinNativeReferenceFrameY",Vector(perDraw,1));
            block.SetVector("_SkinNativeReferenceFrameZ",Vector(perDraw,2));
            block.SetVector("_SkinNativeReferenceFrameOrigin",Vector(perDraw,3));
            block.SetVector("_EndfieldIlluminationPaletteOrigin",Vector(perDraw,3));
            block.SetFloat("_HairNativeReferenceFrameEnabled",1);
            block.SetVector("_HairNativeReferenceFrameX",Vector(perDraw,0));
            block.SetVector("_HairNativeReferenceFrameY",Vector(perDraw,1));
            block.SetVector("_HairNativeReferenceFrameZ",Vector(perDraw,2));
            for(int i=0;i<17;i++)block.SetVector("_EndfieldCharacterParams"+i,Vector(global,110+i));
            block.SetVector("_EndfieldSceneDirectionalDirection",Vector(light,0));block.SetVector("_EndfieldSceneDirectionalCustomData1",Vector(light,3));
            block.SetVector("_EndfieldSceneEnvironment0",Vector(global,29));block.SetVector("_EndfieldSceneExposure",Vector(global,27));
            block.SetFloat("_EndfieldSceneDirectionalShadowStrength",shadow[34*4]);
            if(row.materialType==0)
            {
                // These are hashed original GPU-CB values, not authored
                // inspector colors. Material Color properties undergo an
                // automatic sRGB conversion in Linear projects even when
                // written with SetVector; MPB.SetVector preserves raw bits.
                block.SetVector("_BaseColor",Vector(material,6));block.SetVector("_SDFRimColor",Vector(material,13));
                m.SetTexture("_BaseMap",FixtureTexture(input,14,TextureWrapMode.Repeat));m.SetTexture("_BumpMap",FixtureTexture(input,15,TextureWrapMode.Repeat));
                m.SetTexture("_DiffRampMap",FixtureTexture(input,11));m.SetTexture("_SkinShadowLUT",FixtureTexture(input,12));
            }
            foreach(var scalar in row.materialScalars??Array.Empty<ScalarBinding>())
            {if(!m.HasProperty(scalar.name))throw new InvalidDataException("Unknown source scalar mapping "+scalar.name);m.SetFloat(scalar.name,scalar.value);}
            foreach(var vector in row.materialVectors??Array.Empty<VectorBinding>())
            {
                bool textureTransform=vector.name.EndsWith("_ST",StringComparison.Ordinal)
                    &&m.HasProperty(vector.name.Substring(0,vector.name.Length-3));
                if((!m.HasProperty(vector.name)&&!textureTransform)||vector.values==null||vector.values.Length!=4)throw new InvalidDataException("Invalid source vector mapping "+vector.name);
                var value=new Vector4(vector.values[0],vector.values[1],vector.values[2],vector.values[3]);
                m.SetVector(vector.name,value);block.SetVector(vector.name,value);
            }
            foreach(var texture in row.materialTextures??Array.Empty<TextureBinding>())
            {
                if(!m.HasProperty(texture.name))throw new InvalidDataException("Unknown source texture mapping "+texture.name);
                // Original Base/Emotion/Highlight share s_linear_repeat; CMM,
                // SDF, RD and LUT use explicit linear-clamp shader samplers.
                var wrap=texture.name=="_BaseMap"||texture.name=="_EmotionMap"||texture.name=="_FaceLipMap"
                    ||texture.name=="_BumpMap"||texture.name=="_PackedMap"||texture.name=="_HairLineMap"||texture.name=="_HairStrokeMap"||texture.name=="_EmissionMap"
                    ?TextureWrapMode.Repeat:TextureWrapMode.Clamp;
                m.SetTexture(texture.name,FixtureTexture(input,texture.slot,wrap));
            }
            surface.SetPropertyBlock(block);
            // Native Hair220 inserts its punctual shadow texture before the
            // screen mask (t5); selected Body/Face/Iris programs use t4.
            // Bind the actual source resource, never an adjacent zero texture.
            Shader.SetGlobalFloat("_EndfieldHairTShadowInputsValid",0);
            Shader.SetGlobalFloat("_EndfieldIlluminationScreenMaskValid",hairTShadow?0:1);
            if(hairTShadow)BindHairTShadow(input,row,observation,originalReport);
            else
            {
                int screenMaskSlot=row.materialType==3?5:4;
                Shader.SetGlobalTexture("_EndfieldIlluminationScreenShadowMask",FixtureTexture(input,screenMaskSlot,TextureWrapMode.Clamp,Size));
            }
            EndfieldMaterialUtility.Validate(m,true);
            if(hairTShadow)
            {
                // The reference is a raw, unblended PS target. Preserve its
                // surface classification, but disable framebuffer blending
                // explicitly in this test material after utility validation.
                if(m.GetFloat("_Surface")!=1||row.materialScalars.Single(x=>x.name=="_SrcBlend").value!=1
                    ||row.materialScalars.Single(x=>x.name=="_DstBlend").value!=0)
                    throw new InvalidDataException("HairT whole-PS comparison requires declared One/Zero raw-output state.");
                m.SetFloat("_SrcBlend",1);m.SetFloat("_DstBlend",0);
            }
            if(row.materialKeywords!=null)m.shaderKeywords=row.materialKeywords;return m;
        }

        static void BindHairTShadow(NativeInput input,Row row,Observation observation,NativeReport originalReport)
        {
            if(row.materialType!=3)throw new InvalidDataException("HairT resolved shadow belongs only to Hair.");
            var shadow=row.hairTResolvedShadow;var calibration=shadow.calibration;
            if(calibration==null)throw new InvalidDataException("Independent HairT source-shadow calibration required.");
            Verify(calibration.inputPath,calibration.inputSha256);Verify(calibration.reportPath,calibration.reportSha256);
            var calibratedInput=JsonUtility.FromJson<NativeInput>(File.ReadAllText(calibration.inputPath));
            var calibratedReport=JsonUtility.FromJson<NativeReport>(File.ReadAllText(calibration.reportPath));
            if(!calibratedReport.passed||calibratedReport.originalPixelShaderUnchanged||!calibratedReport.varyingSignatureValidated
                ||!Same(calibratedReport.inputSha256,calibration.inputSha256)
                ||string.IsNullOrEmpty(calibratedInput.pixelHlsl)||calibratedInput.vertexHlsl!=input.vertexHlsl)
                throw new InvalidDataException("HairT calibration must be a separately identified controlled source cut with the same VS.");
            // Controlled HLSL is hashed inside the verified input JSON; the
            // native runner records its compiled DXBC identity without saving
            // another proprietary-derived binary. Do not invent a file path.
            if(!Regex.IsMatch(calibratedReport.pixelShader.sha256??"",@"\A[0-9A-Fa-f]{64}\z"))
                throw new InvalidDataException("Controlled HairT shader identity missing.");
            if(!string.IsNullOrEmpty(calibratedReport.pixelShader.path))Verify(calibratedReport.pixelShader.path,calibratedReport.pixelShader.sha256);
            if(calibratedInput.constants.Length!=input.constants.Length)throw new InvalidDataException("HairT calibration CB count differs.");
            foreach(var constant in input.constants)
            {
                var other=calibratedInput.constants.Single(x=>x.slot==constant.slot&&x.stage==constant.stage);
                if(!constant.values.SequenceEqual(other.values))throw new InvalidDataException("HairT calibration CB differs from original.");
            }
            if(calibratedReport.resources.Length!=originalReport.resources.Length)throw new InvalidDataException("HairT calibration resource count differs.");
            foreach(var resource in calibratedReport.resources)
            {
                string resourcePath=resource.type=="Texture"?resource.Path
                    :resource.type=="TypedBuffer"?calibratedInput.buffers.Single(x=>x.slot==resource.Slot).path
                    :throw new InvalidDataException("Unknown HairT calibration resource type.");
                Verify(resourcePath,resource.sha256);
                var original=originalReport.resources.Single(x=>x.Slot==resource.Slot&&x.type==resource.type);
                if(!Same(resource.sha256,original.sha256))throw new InvalidDataException("HairT calibration resource differs from original.");
            }
            foreach(var target in calibration.renderTargets)
            {
                Verify(target.path,target.sha256);
                var reported=calibratedReport.renderTargets.Single(x=>x.index==target.index);
                if(!Same(reported.sha256,target.sha256)||target.width!=reported.width||target.height!=reported.height)
                    throw new InvalidDataException("HairT calibration target identity differs from report.");
            }
            var raw=calibration.renderTargets.Single(x=>x.index==0);
            if(raw.format!="R32G32B32A32_Float")throw new InvalidDataException("HairT shadow calibration requires float32.");
            byte[] bytes=File.ReadAllBytes(raw.path);
            if(bytes.Length!=checked(raw.width*raw.height*16))throw new InvalidDataException("HairT shadow calibration raw size differs.");
            for(int offset=0;offset<bytes.Length;offset+=4)
            {
                float value=BitConverter.ToSingle(bytes,offset);
                if(float.IsNaN(value)||float.IsInfinity(value))throw new InvalidDataException("Nonfinite HairT shadow calibration.");
            }
            var valueRGBA=new Color(BitConverter.ToSingle(bytes,0),BitConverter.ToSingle(bytes,4),BitConverter.ToSingle(bytes,8),BitConverter.ToSingle(bytes,12));
            if(Difference(valueRGBA,new Color(shadow.sceneR,shadow.roleG,shadow.castShadow,1))!=0)
                throw new InvalidDataException("Declared HairT resolve differs from calibrated original source cut.");
            var textureInput=new NativeInput{textures=new[]{new TextureInput{slot=-1,path=raw.path,width=raw.width,height=raw.height,
                depth=1,rowPitch=raw.width*16,format=raw.format}}};
            var texture=FixtureTexture(textureInput,-1,TextureWrapMode.Clamp,Size);
            var command=new CommandBuffer();
            try {EndfieldExternalInputs.BindNativeHairTShadowInputs(command,texture);Graphics.ExecuteCommandBuffer(command);}
            finally {command.Release();}
            observation.hairTResolvedShadowBound=true;observation.hairTResolvedShadow=valueRGBA;
            observation.hairTShadowCalibrationInputSha256=calibration.inputSha256;
            observation.hairTShadowCalibrationPixelSha256=calibratedReport.pixelShader.sha256;
            observation.hairTShadowCalibrationReportSha256=calibration.reportSha256;observation.hairTShadowRawSha256=raw.sha256;
        }

        static void PrepareNegativeControl()
        {
            string shaderPath=AssetDatabase.GetAssetPath(Shader.Find("HoShader/Endfield/URP/Character"));
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath(shaderPath);
            string resolved=package==null?Path.GetFullPath(shaderPath):Path.Combine(package.resolvedPath,shaderPath.Substring(package.assetPath.Length).TrimStart('/','\\'));
            string[] sources=Directory.GetFiles(Path.GetDirectoryName(resolved))
                .Where(x=>x.EndsWith(".hlsl",StringComparison.OrdinalIgnoreCase)||x.EndsWith(".shader",StringComparison.OrdinalIgnoreCase))
                .OrderBy(x=>x,StringComparer.Ordinal).ToArray();
            foreach(string file in sources)report.productionSources.Add(new SourceHash{file=Path.GetFileName(file),sha256=Hash(file)});
            if(hasRawVaryings)
                controlledVaryingsShader=RegressionShader(sources,Path.GetFileName(shaderPath),"ControlledVaryings",null,null,null);
            noSaturationShader=RegressionShader(sources,Path.GetFileName(shaderPath),"NoMainComposition","EndfieldNativeMainComposition.hlsl",
                "return mad(saturation, mainColor - luminance, luminance);","return mainColor; // Controlled regression: original main saturation omitted.");
            if(manifest.rows.Any(x=>x.requirePostMainReorderingNegative))
                reorderedPostMainShader=RegressionShader(sources,Path.GetFileName(shaderPath),"ReorderedPostMain","EndfieldLighting.hlsl",
                    "nativeMainCompositionDelta=EndfieldNativeMainComposition(mainColor)-mainColor;",
                    "nativeMainCompositionDelta=EndfieldNativeMainComposition(mainColor+nativePostMainAdditive)-mainColor-nativePostMainAdditive;");
            if(manifest.rows.Any(x=>x.requireTintAlphaAoNegative))
                tintAlphaAoShader=RegressionShader(sources,Path.GetFileName(shaderPath),"TintAlphaAo","EndfieldLighting.hlsl",
                    "s.ao = lerp(1.0h,baseSample.a,_OcclusionStrength);","s.ao = lerp(1.0h,base.a,_OcclusionStrength);");
        }

        static Shader RegressionShader(string[] sources,string shaderFile,string name,string changedFile,string original,string replacement)
        {
            string target=tempAssets+"/"+name;Directory.CreateDirectory(target);
            foreach(string source in sources)File.Copy(source,Path.Combine(target,Path.GetFileName(source)));
            string text;
            if(changedFile!=null)
            {
                string changed=Path.Combine(target,changedFile);text=File.ReadAllText(changed);
                if(text.Split(new[]{original},StringSplitOptions.None).Length!=2)throw new InvalidDataException("Expected exactly one mutation cutpoint for "+name);
                File.WriteAllText(changed,text.Replace(original,replacement));
            }
            string shader=Path.Combine(target,shaderFile);text=File.ReadAllText(shader);
            const string shaderName="Shader \"HoShader/Endfield/URP/Character\"";
            if(text.Split(new[]{shaderName},StringSplitOptions.None).Length!=2)throw new InvalidDataException("Production shader name is not unique.");
            File.WriteAllText(shader,text.Replace(shaderName,"Shader \"Hidden/HoShader/Endfield/"+name+"\""));
            if(hasRawVaryings)AddControlledVaryings(target,shader);
            AssetDatabase.ImportAsset(shader.Replace('\\','/'),ImportAssetOptions.ForceSynchronousImport);
            var result=AssetDatabase.LoadAssetAtPath<Shader>(shader.Replace('\\','/'));
            if(result==null)throw new InvalidOperationException("Controlled regression shader did not import: "+name);
            return result;
        }

        static void AddControlledVaryings(string target,string shader)
        {
            // This adapter is isolated test infrastructure, never the
            // distributable vertex stage. It supplies the original oracle's
            // explicit PS inputs without URP's per-vertex normalization.
            string geometry=Path.Combine(target,"EndfieldGeometry.hlsl"),text=File.ReadAllText(geometry);
            const string vertex=@"
float4 _EndfieldReplayNormal,_EndfieldReplayTangent,_EndfieldReplayUv,_EndfieldReplayPosition;
float _EndfieldReplayMode;
EndfieldVaryings EndfieldControlledVertex(EndfieldAttributes input)
{
    EndfieldVaryings output=EndfieldVertex(input);
    output.positionCS=float4(output.positionCS.xy/output.positionCS.w,1.0,1.0);
    output.normalWS=_EndfieldReplayNormal.xyz;
    output.tangentWS=_EndfieldReplayTangent;
    output.uv=_EndfieldReplayUv.xy;
    output.positionWS=_EndfieldReplayPosition.xyz;
    return output;
}
";
            int end=text.LastIndexOf("#endif",StringComparison.Ordinal);if(end<0)throw new InvalidDataException("Geometry include guard missing.");
            File.WriteAllText(geometry,text.Insert(end,vertex));
            string lighting=Path.Combine(target,"EndfieldLighting.hlsl");text=File.ReadAllText(lighting);
            const string fragment=@"
half4 EndfieldControlledFragment(EndfieldVaryings input, FRONT_FACE_TYPE facing : FRONT_FACE_SEMANTIC) : SV_Target
{
    if(_EndfieldReplayMode>3.5)return half4(input.positionWS,1.0);
    if(_EndfieldReplayMode>2.5)return half4(input.uv,input.positionCS.z,input.positionCS.w);
    if(_EndfieldReplayMode>1.5)return input.tangentWS;
    if(_EndfieldReplayMode>0.5)return half4(input.normalWS,1.0);
    return EndfieldFragment(input,facing);
}
";
            end=text.LastIndexOf("#endif",StringComparison.Ordinal);if(end<0)throw new InvalidDataException("Lighting include guard missing.");
            File.WriteAllText(lighting,text.Insert(end,fragment));
            text=File.ReadAllText(shader);
            text=ReplaceFirst(text,"#pragma vertex EndfieldVertex","#pragma vertex EndfieldControlledVertex");
            text=ReplaceFirst(text,"#pragma fragment EndfieldFragment","#pragma fragment EndfieldControlledFragment");
            File.WriteAllText(shader,text);
        }

        static string ReplaceFirst(string text,string original,string replacement)
        {
            int at=text.IndexOf(original,StringComparison.Ordinal);if(at<0)throw new InvalidDataException("Controlled entry point missing: "+original);
            return text.Substring(0,at)+replacement+text.Substring(at+original.Length);
        }

        static void VerifyVarying(string vertex,string field,int count,float[] expected)
        {
            if(expected==null||expected.Length!=count||expected.Any(x=>float.IsNaN(x)||float.IsInfinity(x)))throw new InvalidDataException("Invalid declared varying "+field);
            var matches=Regex.Matches(vertex,@"o\."+field+@"=float"+count+@"\(([^)]*)\)");
            if(matches.Count!=1)throw new InvalidDataException("Original VS varying assignment must be unique: "+field);
            var values=matches[0].Groups[1].Value.Split(',');
            if(values.Length!=count)throw new InvalidDataException("Original VS varying arity differs: "+field);
            for(int c=0;c<count;c++)if(float.Parse(values[c].TrimEnd('f','F'),CultureInfo.InvariantCulture)!=expected[c])
                throw new InvalidDataException("Original VS varying bits differ from manifest: "+field);
        }

        // JsonUtility can instantiate an absent nested serializable class;
        // presence is determined by supplied data, never the object alone.
        static bool HasVaryings(Row row)=>row.varyings!=null&&new[]{row.varyings.normal,row.varyings.tangent,row.varyings.uv,row.varyings.position}.Any(x=>x!=null&&x.Length>0);

        static bool IsDefaultVarying(VaryingInput v)=>v.normal.SequenceEqual(new[]{0f,0f,-1f})
            &&v.tangent.SequenceEqual(new[]{1f,0f,0f,1f})&&v.uv.SequenceEqual(new[]{.5f,.5f})&&v.position.SequenceEqual(new[]{0f,0f,2f});

        static void CalibrateVaryings(Material material,Row row,Observation observation)
        {
            var v=row.varyings;observation.rawVaryingAdapter=true;
            Shader.SetGlobalVector("_EndfieldReplayNormal",new Vector4(v.normal[0],v.normal[1],v.normal[2],0));
            Shader.SetGlobalVector("_EndfieldReplayTangent",new Vector4(v.tangent[0],v.tangent[1],v.tangent[2],v.tangent[3]));
            Shader.SetGlobalVector("_EndfieldReplayUv",new Vector4(v.uv[0],v.uv[1],0,0));
            Shader.SetGlobalVector("_EndfieldReplayPosition",new Vector4(v.position[0],v.position[1],v.position[2],1));
            int pass=material.FindPass("ForwardLit"),nonfinite=0;
            try
            {
                Shader.SetGlobalFloat("_EndfieldReplayMode",1);observation.rawNormal=Capture(material,pass,row.name+"-raw-normal",out int n);nonfinite+=n;
                Shader.SetGlobalFloat("_EndfieldReplayMode",2);observation.rawTangent=Capture(material,pass,row.name+"-raw-tangent",out n);nonfinite+=n;
                Shader.SetGlobalFloat("_EndfieldReplayMode",3);observation.rawUvDepth=Capture(material,pass,row.name+"-raw-uv-depth",out n);nonfinite+=n;
                Shader.SetGlobalFloat("_EndfieldReplayMode",4);observation.rawPosition=Capture(material,pass,row.name+"-raw-position",out n);nonfinite+=n;
                observation.rawVaryingError=Mathf.Max(Difference(observation.rawNormal,new Color(v.normal[0],v.normal[1],v.normal[2],1)),
                    Difference(observation.rawTangent,new Color(v.tangent[0],v.tangent[1],v.tangent[2],v.tangent[3])),
                    Difference(observation.rawUvDepth,new Color(v.uv[0],v.uv[1],1,1)),
                    Difference(observation.rawPosition,new Color(v.position[0],v.position[1],v.position[2],1)));
                observation.rawVaryingCalibrationDraws=4;observation.nonfiniteComponents+=nonfinite;
                observation.rawVaryingCalibrationPassed=nonfinite==0&&observation.rawVaryingError<=1e-6f;
                if(!observation.rawVaryingCalibrationPassed)throw new InvalidDataException("Production fragment raw varying adapter differs from original manifest.");
            }
            finally{Shader.SetGlobalFloat("_EndfieldReplayMode",0);}
        }

        static float Difference(Color a,Color b){float error=0;for(int c=0;c<4;c++)error=Mathf.Max(error,Mathf.Abs(a[c]-b[c]));return error;}

        static bool CaptureRegression(Shader shader,Material material,string name,Color expected,float tolerance,out Color actual,out float error,out int nonfinite)
        {
            if(shader==null)throw new InvalidOperationException("Required controlled regression shader missing.");
            var negative=new Material(shader);negative.CopyPropertiesFromMaterial(material);negative.shaderKeywords=material.shaderKeywords;disposable.Add(negative);
            actual=Capture(negative,negative.FindPass("ForwardLit"),name,out nonfinite);error=0;
            for(int c=0;c<4;c++)error=Mathf.Max(error,Mathf.Abs(actual[c]-expected[c]));
            return error>Mathf.Max(.001f,tolerance*100)&&nonfinite==0;
        }

        static float[] CB(NativeInput input,int slot)
        { var c=input.constants.Single(x=>x.slot==slot&&x.stage=="PS");if(c.values==null)throw new InvalidDataException("Inline CB required.");return c.values; }
        static Vector4 Vector(float[] data,int row)=>new Vector4(data[row*4],data[row*4+1],data[row*4+2],data[row*4+3]);
        static Texture2D FixtureTexture(NativeInput input,int slot,TextureWrapMode wrap=TextureWrapMode.Clamp,int expandedSize=0)
        {
            var source=input.textures.Single(x=>x.slot==slot);if(source.format!="R32G32B32A32_Float"||source.depth!=1)throw new InvalidDataException("Fixture requires float32 Texture2D.");
            if(source.width<=0||source.height<=0||source.rowPitch<checked(source.width*16))throw new InvalidDataException("Invalid source texture dimensions/row pitch.");
            byte[] bytes=File.ReadAllBytes(source.path);
            if(bytes.Length!=checked(source.rowPitch*source.height))throw new InvalidDataException("Source texture payload does not match its declared row pitch/height.");
            int width=source.width,height=source.height;
            bool expanded=expandedSize>0&&(width<expandedSize||height<expandedSize);
            if(expanded){width=height=expandedSize;}
            byte[] pixels=new byte[checked(width*height*16)];
            if(expanded)
            {
                // Screen Load uses actual fragment integer coordinates. An
                // undersized original allocation may only be enlarged when
                // every source texel is byte-identical; never resample it.
                for(int y=0;y<source.height;y++)for(int x=0;x<source.width;x++)for(int c=0;c<16;c++)
                    if(bytes[y*source.rowPitch+x*16+c]!=bytes[c])throw new InvalidDataException("Cannot enlarge a nonconstant screen resource.");
                for(int offset=0;offset<pixels.Length;offset+=16)Buffer.BlockCopy(bytes,0,pixels,offset,16);
            }
            else for(int y=0;y<height;y++)Buffer.BlockCopy(bytes,y*source.rowPitch,pixels,y*width*16,width*16);
            // Preserve row order and float32 bits. The independent original
            // PS atlas fixtures validate addressing, rather than assuming a
            // PNG decoder or CPU color-space conversion is equivalent.
            var texture=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Bilinear,wrapMode=wrap};
            texture.LoadRawTextureData(pixels);texture.Apply(false,false);disposable.Add(texture);
            report.textureUploads.Add(new TextureUpload{slot=slot,path=source.path,sha256=Hash(source.path),sourceWidth=source.width,
                sourceHeight=source.height,sourceRowPitch=source.rowPitch,uploadedWidth=width,uploadedHeight=height,
                wrapMode=wrap.ToString(),expandedConstant=expanded});
            return texture;
        }
        static Mesh Quad(bool reverse)
        {
            var mesh=new Mesh{name=reverse?"Back-facing Body fixture":"Front-facing Body fixture"};
            mesh.vertices=new[]{new Vector3(-2,-2,0),new Vector3(2,-2,0),new Vector3(2,2,0),new Vector3(-2,2,0)};
            mesh.uv=Enumerable.Repeat(new Vector2(.5f,.5f),4).ToArray();mesh.normals=Enumerable.Repeat(Vector3.back,4).ToArray();
            mesh.tangents=Enumerable.Repeat(new Vector4(1,0,0,1),4).ToArray();
            mesh.triangles=reverse?new[]{0,1,2,0,2,3}:new[]{0,2,1,0,3,2};mesh.RecalculateBounds();return mesh;
        }
        static Color Capture(Material material,int pass,string name,out int nonfinite)
        {
            surface.sharedMaterial=material;ShaderUtil.CompilePass(material,pass,true);
            var target=new RenderTexture(Size,Size,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);target.Create();
            var tex=new Texture2D(Size,Size,TextureFormat.RGBAFloat,false,true);var previous=RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                RenderTexture.active=target;tex.ReadPixels(new Rect(0,0,Size,Size),0,0);tex.Apply();
                var data=tex.GetPixels();nonfinite=0;foreach(var color in data)for(int c=0;c<4;c++)if(float.IsNaN(color[c])||float.IsInfinity(color[c]))nonfinite++;
                File.WriteAllBytes(Path.Combine(output,name+".exr"),tex.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                return data[(Size/2)*Size+Size/2];
            }
            finally{RenderTexture.active=previous;Object.DestroyImmediate(tex);target.Release();Object.DestroyImmediate(target);}
        }
        static bool Same(string a,string b)=>string.Equals(a,b,StringComparison.OrdinalIgnoreCase);
        static string Hash(string path){using(var sha=SHA256.Create())using(var file=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");}
        static void Verify(string path,string hash){if(string.IsNullOrEmpty(hash)||!Same(Hash(path),hash))throw new InvalidDataException("SHA256 mismatch: "+path);}
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;report.completedUtc=DateTime.UtcNow.ToString("O");if(error!=null)report.error=error.ToString();
            report.passed=error==null&&report.observations.Count>=2&&report.observations.All(x=>x.passed);
            output=output??Path.GetFullPath("TestResults/NativeBodyReplayChecks/error");Directory.CreateDirectory(output);
            File.WriteAllText(Path.Combine(output,hasNonBody?"native-material-replay-checks.json":"native-body-replay-checks.json"),JsonUtility.ToJson(report,true));
            if(disposable!=null)foreach(var item in disposable)if(item!=null)Object.DestroyImmediate(item);
            if(settingsCaptured){GraphicsSettings.defaultRenderPipeline=previousDefault;QualitySettings.renderPipeline=previousQuality;ShaderUtil.allowAsyncCompilation=previousAsync;}
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            if(!string.IsNullOrEmpty(tempAssets)&&AssetDatabase.IsValidFolder(tempAssets))AssetDatabase.DeleteAsset(tempAssets);
            Debug.Log("ZMD_BODY_DXBC "+(report.passed?"PASS ":"FAIL ")+output+" "+report.error);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }
    }
}

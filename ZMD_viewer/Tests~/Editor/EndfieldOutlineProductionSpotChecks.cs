using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Actual Runtime Spot kernel, original-DXBC taps and physical D16; no scene load or publication.</summary>
    public static class EndfieldOutlineProductionSpotChecks
    {
        const string SourceSHA="a89f16c20162ba015417fc0f9902de454d7366bc04b09b7370d2a9f9ecd048d5";
        const float Tolerance=5e-6f;
        const string Output="TestResults/AkekuriFurNative/outline-spot-production-gpu.json";
        const string CompareInsertion="    uint probeIndex=_ProbeSpotCursor++;\n    if(probeIndex<9u)_ProbeSpotTaps[probeIndex]=float4(uv,depth,1);\n";
        const string FilteredInsertion="\n    _ProbeSpotFiltered=filtered;",StrengthInsertion="\n    _ProbeSpotStrength=strength;";
        [Serializable] sealed class Fixtures
        {public string schema,sourcePS;public bool passed;public int nativeEntry,reflectionEntry,fixtureCount;public int[] sourceNativeShadowRecords;public Fixture[] fixtures;}
        [Serializable] sealed class Fixture
        {
            public string name;public bool domainValid;public int stableSlice;
            public float[] positionWS,normalWS,lightPosition,biasFade,tileMinMax,atlasInfo,receiverColumns,biasedWorld,projectedClip,shadowCoord;
            public Tap[] taps;
        }
        [Serializable] sealed class Tap{public int index;public float[] uv;public float weight,compareDepth;}
        [Serializable] sealed class Row
        {
            public string name;public int stableSlice,tapCount;public bool domainValid,passed;
            public Vector4 actualProjection,sourceProjection,unmodified,reference,instrumented,observerSentinel;
            public float projectionError,visibilityError,filteredError,strengthError,tapUvError,tapDepthError,instrumentationError;
            public Vector4[] observedTaps;
        }
        [Serializable] sealed class Gate
        {public string name;public bool expectedResolved,actualResolved,passed;public float expectedVisibility,actualVisibility;}
        [Serializable] sealed class Report
        {
            public string schema="endfield-outline-runtime-spot9-gpu-v1",utc,unity,graphicsApi,error,fixtureSHA256,productionKernelSHA256,instrumentedSHA256;
            public string sourcePS_SHA256=SourceSHA;
            public bool passed,comparisonDirectionPassed,physicalD16PatternPassed,observerReconstructsRuntimeExactly;
            public int draws,fixtures,gateDraws;
            public float maximumProjectionError,maximumVisibilityError,maximumFilteredError,maximumStrengthError,
                maximumTapUvError,maximumTapDepthError,maximumInstrumentationError,tolerance=Tolerance;
            public List<Row> rows=new List<Row>();public List<Gate> gates=new List<Gate>();
            public string scope="Directly includes the actual Runtime EndfieldOutlineSpot.hlsl. Twenty-eight exact selected original-DXBC fixtures check the public Runtime projection cutpoint, unchanged Runtime final D16 visibility, independent source-tap/weight/fade hardware reference and each actual Runtime tap's UV/depth. A tests-only derivative adds only UAV/scalar observations; reversing all insertions must reconstruct the exact hash-locked Runtime text. Its final output is compared with the unchanged Runtime pass so instrumentation cannot silently replace the tested kernel. Synthetic physical D16 is filled by SV_Depth on the GPU, with no CPU PCF interpolation or captured atlas pixels. Source states/normals/receiver matrices are explicit fixture cutpoints; no scene/renderer ownership, normalized-normal producer, source skinning, whole PS, source image or Player parity. Kernel intentionally returns final1 early outside the source comparison domain; tap count0 there is value-equivalent to the original masked result, not a claim of original sampling instruction count. Existing Fur/Forward Spot paths remain unchanged.";
        }
        public static void RunBatch(){try{Run();if(Application.isBatchMode)EditorApplication.Exit(0);}catch(Exception error){Debug.LogException(error);if(Application.isBatchMode)EditorApplication.Exit(1);else throw;}}
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.graphicsShaderLevel>=50,"Use the sole original Viewer D3D11 device.");
            Need(Path.GetFullPath(Application.dataPath).TrimEnd('/','\\').Equals(Path.GetFullPath("D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets").TrimEnd('/','\\'),StringComparison.OrdinalIgnoreCase),"Use the original Viewer, never a project copy.");
            string input=Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_SPOT_FIXTURES");if(string.IsNullOrWhiteSpace(input))input="TestResults/AkekuriFurNative/outline-spot-original-fixtures.json";
            var document=JsonUtility.FromJson<Fixtures>(File.ReadAllText(input));
            Need(document!=null&&document.passed&&document.schema=="endfield-outline-spot9-original-fixtures-v1"&&document.sourcePS==SourceSHA
                &&document.nativeEntry==523&&document.reflectionEntry==453&&document.fixtureCount==28&&document.fixtures?.Length==28
                &&document.sourceNativeShadowRecords.SequenceEqual(new[]{944,945}),"Generate the exact Ake Outline source Spot fixtures first.");
            var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineSpotProduction");Need(shader!=null,"Stage the Spot C#/shader/instrumented include.");
            var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldOutlineSpot.hlsl");
            Need(package!=null,"The actual Runtime Spot package is unavailable.");string runtime=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineSpot.hlsl");
            string observer=Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)),"EndfieldOutlineSpotInstrumented.hlsl");
            VerifyObserver(runtime,observer);
            var report=new Report{utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString(),
                fixtureSHA256=Hash(input),productionKernelSHA256=Hash(runtime),instrumentedSHA256=Hash(observer),observerReconstructsRuntimeExactly=true,fixtures=document.fixtureCount};
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            var target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave};
            var image=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
            var command=new CommandBuffer{name="Actual Runtime Outline Spot9 versus original tap hardware reference"};
            var buffer=new GraphicsBuffer(GraphicsBuffer.Target.Structured,10,16);var atlases=new Dictionary<long,RenderTexture>();
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;var oldActive=RenderTexture.active;
            var matrices=new Matrix4x4[32];var positions=new Vector4[32];var biases=new Vector4[32];var tiles=new Vector4[32];var metadata=new Vector4[32];
            try
            {
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;Need(target.Create(),"Float diagnostic target unavailable.");
                for(int pass=0;pass<3;pass++)ShaderUtil.CompilePass(material,pass,true);CheckShader();
                var small=Atlas(64,32,false);Fill(small,0);Color zero=Draw(3);Fill(small,1);Color one=Draw(3);
                report.comparisonDirectionPassed=Mathf.Abs(zero.r)<Tolerance&&Mathf.Abs(zero.g-1)<Tolerance&&Mathf.Abs(one.r-1)<Tolerance&&Mathf.Abs(one.g)<Tolerance;
                Need(report.comparisonDirectionPassed,"Actual physical D16 comparison direction is not the audited source convention: "+zero+" / "+one);
                Fill(small,2);report.physicalD16PatternPassed=Mathf.Abs(Draw(3).r-.125f)<=1f/65535f;
                Need(report.physicalD16PatternPassed,"GPU SV_Depth pattern did not preserve physical D16 values.");
                foreach(var f in document.fixtures)
                {
                    Need(f.taps?.Length==9&&f.stableSlice>=0&&f.stableSlice<32,"All original source fixtures contain nine taps and a known stable source slice.");
                    Atlas((int)f.atlasInfo[2],(int)f.atlasInfo[3],true);var receiver=new Matrix4x4();for(int index=0;index<16;index++)receiver[index]=f.receiverColumns[index];
                    material.SetMatrix("_ProbeReceiver",receiver);material.SetVector("_ProbePosition",V(f.positionWS));material.SetVector("_ProbeNormal",V(f.normalWS));
                    material.SetVector("_ProbeLightPosition",V(f.lightPosition));material.SetVector("_ProbeBiasFade",V(f.biasFade));material.SetVector("_ProbeTile",V(f.tileMinMax));
                    material.SetVector("_ProbeAtlasInfo",V(f.atlasInfo));material.SetVector("_ProbeBiasedWorld",V(f.biasedWorld));
                    material.SetVector("_ProbeOriginalShadow",V(f.shadowCoord));material.SetVector("_ProbeOriginalClip",V(f.projectedClip));material.SetFloat("_ProbeDomainValid",f.domainValid?1:0);
                    var sourceTaps=new Vector4[9];foreach(var tap in f.taps){Need(tap.index>=0&&tap.index<9,"Original tap index differs.");sourceTaps[tap.index]=new Vector4(tap.uv[0],tap.uv[1],tap.weight,tap.compareDepth);}material.SetVectorArray("_ProbeOriginalTaps",sourceTaps);
                    var actual=Draw(0);var reference=Draw(1);var projection=Draw(2);var observed=Observe();
                    var row=new Row{name=f.name,stableSlice=f.stableSlice,domainValid=f.domainValid,unmodified=actual,reference=reference,
                        instrumented=observed.color,actualProjection=projection,sourceProjection=V(f.projectedClip),
                        observedTaps=f.domainValid?observed.taps.Take(9).ToArray():Array.Empty<Vector4>(),observerSentinel=observed.taps[9],
                        tapCount=Mathf.RoundToInt(observed.taps[9].x)};
                    row.projectionError=Error(projection,V(f.projectedClip));row.visibilityError=Mathf.Abs(actual.r-reference.r);
                    row.instrumentationError=Mathf.Max(Mathf.Abs(actual.r-observed.color.r),Mathf.Abs(actual.r-observed.taps[9].y));
                    Need(row.tapCount==(f.domainValid?9:0),"Runtime domain/tap count differs: "+f.name);
                    if(f.domainValid)
                    {
                        row.filteredError=Mathf.Abs(observed.color.g-reference.g);row.strengthError=Mathf.Abs(observed.color.b-reference.b);
                        foreach(var tap in f.taps){var value=observed.taps[tap.index];Need(Finite(value),"Runtime did not write a finite actual tap.");
                            row.tapUvError=Mathf.Max(row.tapUvError,Mathf.Abs(value.x-tap.uv[0]),Mathf.Abs(value.y-tap.uv[1]));row.tapDepthError=Mathf.Max(row.tapDepthError,Mathf.Abs(value.z-tap.compareDepth));}
                    }
                    row.passed=Max(row)<=Tolerance;report.rows.Add(row);
                    report.maximumProjectionError=Mathf.Max(report.maximumProjectionError,row.projectionError);report.maximumVisibilityError=Mathf.Max(report.maximumVisibilityError,row.visibilityError);
                    report.maximumFilteredError=Mathf.Max(report.maximumFilteredError,row.filteredError);report.maximumStrengthError=Mathf.Max(report.maximumStrengthError,row.strengthError);
                    report.maximumTapUvError=Mathf.Max(report.maximumTapUvError,row.tapUvError);report.maximumTapDepthError=Mathf.Max(report.maximumTapDepthError,row.tapDepthError);
                    report.maximumInstrumentationError=Mathf.Max(report.maximumInstrumentationError,row.instrumentationError);
                    // Bind the actual stable-slice Runtime wrapper for captured0/1 records.
                    if(f.name.StartsWith("capture-",StringComparison.Ordinal))
                    {
                        Array.Clear(metadata,0,32);matrices[f.stableSlice]=receiver;positions[f.stableSlice]=V(f.lightPosition);biases[f.stableSlice]=V(f.biasFade);tiles[f.stableSlice]=V(f.tileMinMax);metadata[f.stableSlice]=new Vector4(1,3,0,0);
                        BindTable(f.stableSlice);GateCheck(f.name+"-stable-wrapper",true,actual.r);
                    }
                }
                int currentSlice=1;BindTable(currentSlice);GateCheck("producer-unavailable",false,0,new Vector4(0,1,1,2));
                GateCheck("spot-policy-unavailable",false,0,new Vector4(1,1,0,2));GateCheck("explicit-no-cast",true,1,new Vector4(1,1,2,2));
                material.SetFloat("_ProbeStableSlice",31);GateCheck("absent-stable-slice31",false,0);
                foreach(float invalid in new[]{-1f,.5f,32f}){material.SetFloat("_ProbeStableSlice",invalid);GateCheck("invalid-slice-"+invalid,false,0);}
                material.SetFloat("_ProbeStableSlice",currentSlice);material.SetFloat("_ProbePackedType",1);GateCheck("point-path-withheld",false,0);material.SetFloat("_ProbePackedType",0);
                foreach(float npr in new[]{0f,1f,2f,4f}){material.SetFloat("_ProbeNprType",npr);GateCheck("npr-or-source-metadata-mismatch-"+npr,false,0);}material.SetFloat("_ProbeNprType",3);
                GateCheck("no-inline-shadow-request",false,0,null,5);
                report.passed=report.comparisonDirectionPassed&&report.physicalD16PatternPassed&&report.rows.Count==28&&report.rows.All(row=>row.passed)&&report.gates.All(gate=>gate.passed);
                Need(report.passed,"Actual Runtime Spot9 differs from the original instruction/physical D16 contract; inspect "+Output);
                Debug.Log($"ZMD_OUTLINE_SPOT_PRODUCTION_PASS fixtures=28 gates={report.gateDraws} draws={report.draws} visMax={report.maximumVisibilityError:R} tapUvMax={report.maximumTapUvError:R} projectionMax={report.maximumProjectionError:R}");
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Output));File.WriteAllText(Output,JsonUtility.ToJson(report,true)+"\n");
                ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;RenderTexture.active=oldActive;command.Release();buffer.Dispose();target.Release();
                foreach(var atlas in atlases.Values){atlas.Release();Object.DestroyImmediate(atlas);}Object.DestroyImmediate(target);Object.DestroyImmediate(image);Object.DestroyImmediate(material);
            }
            void BindTable(int slice)
            {
                material.SetMatrixArray("_EndfieldOutlineSpotWorldToShadow",matrices);material.SetVectorArray("_EndfieldOutlineSpotPositionBias",positions);
                material.SetVectorArray("_EndfieldOutlineSpotBiasFade",biases);material.SetVectorArray("_EndfieldOutlineSpotTileMinMax",tiles);material.SetVectorArray("_EndfieldOutlineSpotSliceMetadata",metadata);
                material.SetVector("_EndfieldOutlineSpotAtlasInfo",material.GetVector("_ProbeAtlasInfo"));material.SetVector("_EndfieldOutlineShadowState",new Vector4(1,1,1,2));
                material.SetFloat("_ProbeStableSlice",slice);material.SetFloat("_ProbeNprType",3);material.SetFloat("_ProbePackedType",0);
            }
            void GateCheck(string name,bool resolved,float visibility,Vector4? state=null,float mode=4)
            {
                material.SetVector("_EndfieldOutlineShadowState",state??new Vector4(1,1,1,2));var actual=Draw(mode);report.gateDraws++;
                report.gates.Add(new Gate{name=name,expectedResolved=resolved,actualResolved=actual.r>.5f,expectedVisibility=visibility,actualVisibility=actual.g,
                    passed=(actual.r>.5f)==resolved&&Mathf.Abs(actual.g-visibility)<=Tolerance});
            }
            RenderTexture Atlas(int width,int height,bool initialize)
            {
                long key=((long)width<<32)|(uint)height;
                if(!atlases.TryGetValue(key,out var atlas))
                {
                    atlas=new RenderTexture(new RenderTextureDescriptor(width,height){graphicsFormat=GraphicsFormat.None,depthStencilFormat=GraphicsFormat.D16_UNorm,msaaSamples=1,shadowSamplingMode=ShadowSamplingMode.CompareDepths})
                        {hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};Need(atlas.Create(),"Physical D16 atlas creation failed.");atlases.Add(key,atlas);
                    if(initialize)Fill(atlas,2);
                }
                material.SetTexture("_EndfieldOutlineSpotDepthAtlas",atlas,RenderTextureSubElement.Depth);return atlas;
            }
            void Fill(RenderTexture atlas,float pattern)
            {
                material.SetTexture("_EndfieldOutlineSpotDepthAtlas",null);material.SetFloat("_ProbePattern",pattern);command.Clear();command.SetRenderTarget(atlas);command.SetViewport(new Rect(0,0,atlas.width,atlas.height));
                command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);CheckShader();report.draws++;
                material.SetTexture("_EndfieldOutlineSpotDepthAtlas",atlas,RenderTextureSubElement.Depth);
            }
            Color Draw(float mode)
            {
                material.SetFloat("_ProbeMode",mode);command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));command.ClearRenderTarget(false,true,Color.magenta);
                command.DrawProcedural(Matrix4x4.identity,material,1,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);CheckShader();report.draws++;
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1,1),0,0);image.Apply(false,false);var color=image.GetPixel(0,0);Need(Finite(color),"Nonfinite Runtime Spot draw.");return color;
            }
            (Color color,Vector4[] taps) Observe()
            {
                var values=new Vector4[10];for(int index=0;index<10;index++)values[index]=new Vector4(float.NaN,float.NaN,float.NaN,float.NaN);buffer.SetData(values);
                command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));command.SetRandomWriteTarget(1,buffer,false);
                command.DrawProcedural(Matrix4x4.identity,material,2,MeshTopology.Triangles,3,1);command.ClearRandomWriteTargets();Graphics.ExecuteCommandBuffer(command);CheckShader();report.draws++;
                RenderTexture.active=target;image.ReadPixels(new Rect(0,0,1,1),0,0);image.Apply(false,false);buffer.GetData(values);var color=image.GetPixel(0,0);
                Need(Finite(color)&&Finite(values[9]),"The observer did not produce its scalar/cursor sentinel.");return(color,values);
            }
            void CheckShader(){foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        }
        static void VerifyObserver(string runtime,string observer)
        {
            Need(File.Exists(runtime)&&File.Exists(observer),"Run prepare_outline_spot_probe.py and stage the generated observer include beside the shader.");
            string text=Normalize(File.ReadAllText(observer));string[] lines=text.Split('\n');const string prefix="// RuntimeSHA256:";
            Need(lines.Length>2&&lines[1].StartsWith(prefix,StringComparison.Ordinal)&&lines[1].Substring(prefix.Length)==Hash(runtime),"The staged Spot observer belongs to a different Runtime kernel; regenerate it.");
            string reconstructed=string.Join("\n",lines.Skip(2));
            foreach(string insertion in new[]{CompareInsertion,FilteredInsertion,StrengthInsertion})
            {Need(reconstructed.Split(new[]{insertion},StringSplitOptions.None).Length==2,"Observer insertion count changed.");reconstructed=reconstructed.Replace(insertion,"");}
            Need(reconstructed==Normalize(File.ReadAllText(runtime)),"The observer changes Runtime arithmetic instead of only recording its actual cutpoints.");
        }
        static float Max(Row row)=>Mathf.Max(row.projectionError,row.visibilityError,row.filteredError,row.strengthError,row.tapUvError,row.tapDepthError,row.instrumentationError);
        static string Normalize(string text)=>text.Replace("\r\n","\n").TrimStart('\ufeff');
        static Vector4 V(float[] a)=>new Vector4(a[0],a.Length>1?a[1]:0,a.Length>2?a[2]:0,a.Length>3?a[3]:0);
        static bool Finite(Vector4 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)&&float.IsFinite(v.w);
        static bool Finite(Color v)=>float.IsFinite(v.r)&&float.IsFinite(v.g)&&float.IsFinite(v.b)&&float.IsFinite(v.a);
        static float Error(Color a,Vector4 b){float error=0;for(int index=0;index<4;index++)error=Mathf.Max(error,Mathf.Abs(a[index]-b[index]));return error;}
        static string Hash(string path){using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException(message);}
    }
}

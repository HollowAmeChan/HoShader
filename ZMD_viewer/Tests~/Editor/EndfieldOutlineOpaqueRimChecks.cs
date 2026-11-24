#pragma warning disable CS0649 // Deserialized fixture DTOs.
using System.Linq;
using Newtonsoft.Json.Serialization;
using System.Reflection;
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Original Ardelia Outline94 opaque NPR3 cutpoints only.
    /// Does not load/save scenes, exit the editor or publish depth/geometry.</summary>
    public static class EndfieldOutlineOpaqueRimChecks
    {
        const string PS="ba531aa9a0bfb47310fa1a1ab793d6aa0381fdf39da7cbcc666cecca91739cbf";
        const float AbsoluteTolerance=8e-6f;
        const int LinearDepthULPs=2;
        [Serializable]sealed class Proof{public string path,sha256;}
        [Serializable]sealed class Program{public string runtimeHash;public Proof source;}
        [Serializable]sealed class Expected
        {
            public float[] rawNormalViewXY,aspectDirection,rasterUV,depthUV,projectedLightDirection,tint,rawContribution,accumulatedColor;
            public float sampledLinearDepth,depthGapGate,weightedAttenuation,normalLight;
        }
        [Serializable]sealed class Fixture
        {
            public string name;public bool sourceDomainValid;public int nativeLightIndex;
            public float[] normal,screenParams,screenReciprocal,rasterPosition,zBufferParams,cameraBackward,lightDirection,lightColor,prelight,incomingColor;
            public float[][] viewColumns;
            public float sampledRawDepth,sourceFragmentWOperand,nprWidth,nprTint,activeAttenuation,nativeVisibilityOrRadialEligibility,alphaPremultiplyFactor;
            public Expected expected;
        }
        [Serializable]sealed class Document
        {
            public string schema;public bool passed;public int fixtureCount;public Program sourcePS;
            public Proof candidateHLSL,reusedPunctualKernel;public Fixture[] fixtures;
        }
        [Serializable]sealed class Mapping{public bool normativeMappingEstablished,sourceProjectionMappingEstablished,currentCameraMatrixMappingEstablished;}
        [Serializable]sealed class Position{public string formula;public Mapping readiness;}
        [Serializable]sealed class Followup{public string schema;public bool passed;public Position positionW;}
        [Serializable]sealed class Row
        {public string name,phase;public Vector4 actual,expected,allowedAbsoluteError;public float maxAbsError;}
        [Serializable]sealed class Report
        {
            public string schema="endfield-outline-opaque-rim-arithmetic-gpu-v1";
            public string scope="Seven independent physical RGBAFloat targets test the selected Ardelia Outline94 native526/ref455 opaque NPR3 source arithmetic against29 independently interpreted original-HEX fixtures: material-normal view projection, native screen bounds, point-depth query coordinates, supplied raw depth MAD/linearization, source v0.w gap gate, resolved visibility/attenuation, projected Rim direction, prelight .96 tint MAD, raw contribution and final alpha MAD into nonzero RGB. Source raw depth is an injected float, not a hardware texture fetch. The separate normative/source-VS/current-camera-matrix report establishes that D3D11 PS position.w is inverse interpolation reciprocal; this arithmetic helper injects that operand and does not itself prove the live fragment caller. No sampler pixels, source53..58 replay, current-camera normal/depth producer, Spot944 visibility, carrier geometry, full PS or frame parity is claimed.";
            public string unity,api,targetFormat,fixtureSchema,fixtureSHA256,candidateSHA256,punctualKernelSHA256,productionKernelSHA256,positionWContractSHA256,positionWFormula,error;
            public bool passed,productionKernelTested,newFragmentCallerGPUReadback,sourceDepthProducerRestored;
            public int fixtureCount,gpuDraws,expectedDraws,scalarChecks;
            public float absoluteTolerance=AbsoluteTolerance,maximumError,maximumLinearDepthError;
            public int linearDepthULPAllowance=LinearDepthULPs;
            public string toleranceScope="All non-linear-depth components use the predeclared8e-6 absolute tolerance. Only sampledLinearDepth (phase2.R) permits max(8e-6,2*ULP(expected)): reciprocal/division output spans .1 to10000, so a fixed small absolute epsilon would mistake permitted float reciprocal rounding for a source-math difference. Actual errors and per-lane thresholds are retained.";
            public List<Row> rows=new List<Row>();
        }
        static readonly string[] Phases={"raw view-normal XY / aspect direction","raster UV / original depth-query UV",
            "linear sample / source-W gap / attenuation / mapped NoL","projected light direction / defined-domain validity",
            "original two-MAD Rim tint","raw contribution before final alpha MAD","final MAD into incoming RGB"};

        public static void Run()=>RunKernel(false);
        public static void RunProduction()=>RunKernel(true);
        static void RunKernel(bool production)
        {
            var report=new Report{unity=Application.unityVersion,api=SystemInfo.graphicsDeviceType.ToString(),productionKernelTested=production,expectedDraws=29*7};
            string input=Environment.GetEnvironmentVariable("ENDFIELD_OUTLINE_OPAQUE_RIM_FIXTURES");
            if(string.IsNullOrWhiteSpace(input))input="TestResults/ArdeliaFurSource/outline-opaque-rim-depth-source-audit.json";
            string output="TestResults/ArdeliaFurSource/outline-opaque-rim-"+(production?"production":"candidate")+"-gpu.json";
            bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSRGB=GL.sRGBWrite;
            Material material=null;CommandBuffer command=null;var targets=new RenderTexture[7];
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.supportsAsyncGPUReadback,"Sole original Viewer D3D11/native async readback required.");
                // Newtonsoft is already a referenced dependency of the original
                // Viewer Editor. It preserves the frozen viewColumns jagged
                // arrays; Unity JsonUtility does not support that transport.
                var data=JsonConvert.DeserializeObject<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-ardelia-outline-opaque-rim-depth-source-v1"&&data.fixtureCount==29&&data.fixtures?.Length==29
                    &&data.sourcePS?.runtimeHash=="75576a00d3d97fdf"&&data.sourcePS?.source?.sha256==PS,"Original29 opaque Rim fixtures changed.");
                report.fixtureSchema=data.schema;report.fixtureSHA256=SHA(input);report.fixtureCount=29;
                string followup="TestResults/ArdeliaFurSource/outline-depth-producer-followup-source-audit.json";
                var mapping=JsonConvert.DeserializeObject<Followup>(File.ReadAllText(followup));
                Need(mapping!=null&&mapping.passed&&mapping.schema=="endfield-ardelia-outline-depth-producer-followup-source-v1"
                    &&mapping.positionW?.readiness?.normativeMappingEstablished==true&&mapping.positionW.readiness.sourceProjectionMappingEstablished
                    &&mapping.positionW.readiness.currentCameraMatrixMappingEstablished,"Missing independently established source/D3D11 position-W contract.");
                report.positionWContractSHA256=SHA(followup);report.positionWFormula=mapping.positionW.formula;
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineOpaqueRim");Need(shader!=null&&shader.isSupported,"Stage opaque Rim shader and candidate together.");
                string candidate=Path.Combine(Path.GetDirectoryName(AssetDatabase.GetAssetPath(shader)),"EndfieldOutlineOpaqueRimCandidate.hlsl");
                Need(File.Exists(candidate)&&SHA(candidate)==data.candidateHLSL.sha256,"Frozen opaque Rim candidate changed.");report.candidateSHA256=SHA(candidate);
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldPunctual.hlsl");
                Need(package!=null,"Runtime shader package missing.");string core=Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldPunctual.hlsl");
                Need(SHA(core)==data.reusedPunctualKernel.sha256,"Actual reused Punctual core changed.");report.punctualKernelSHA256=SHA(core);
                if(production)report.productionKernelSHA256=SHA(Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldOutlineOpaqueRim.hlsl"));
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};if(production)material.EnableKeyword("ENDFIELD_OUTLINE_OPAQUE_RIM_PRODUCTION");
                ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                for(int i=0;i<7;i++)
                {
                    targets[i]=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave,antiAliasing=1,name="Opaque Rim cutpoint "+i};
                    Need(targets[i].Create()&&targets[i].graphicsFormat==GraphicsFormat.R32G32B32A32_SFloat,"Independent raw float target allocation failed.");
                }
                report.targetFormat=targets[0].graphicsFormat.ToString();command=new CommandBuffer{name="Original Outline opaque NPR3 source cutpoints"};
                foreach(var f in data.fixtures)
                {
                    Need(f.sourceDomainValid&&f.expected!=null&&f.viewColumns?.Length==4,"Missing source-defined opaque Rim fixture.");
                    Set("_Raster",f.rasterPosition);Set("_ScreenReciprocal",f.screenReciprocal);Set("_NativeScreen",f.screenParams);Set("_Normal",f.normal);
                    Set("_View0",f.viewColumns[0]);Set("_View1",f.viewColumns[1]);Set("_View2",f.viewColumns[2]);Set("_ZParams",f.zBufferParams);
                    Set("_Backward",f.cameraBackward);Set("_LightDirection",f.lightDirection);Set("_LightColor",f.lightColor);Set("_Prelight",f.prelight);Set("_Incoming",f.incomingColor);
                    material.SetVector("_DepthOperand",new Vector4(f.sampledRawDepth,f.sourceFragmentWOperand,0,0));
                    material.SetVector("_Npr",new Vector4(f.nprWidth,f.nprTint,f.activeAttenuation,f.nativeVisibilityOrRadialEligibility));
                    var e=f.expected;var expected=new[]{new Vector4(e.rawNormalViewXY[0],e.rawNormalViewXY[1],e.aspectDirection[0],e.aspectDirection[1]),
                        new Vector4(e.rasterUV[0],e.rasterUV[1],e.depthUV[0],e.depthUV[1]),new Vector4(e.sampledLinearDepth,e.depthGapGate,e.weightedAttenuation,e.normalLight),
                        V(e.projectedLightDirection,1),V(e.tint,1),V(e.rawContribution,1),V(e.accumulatedColor,1)};
                    for(int phase=0;phase<7;phase++)
                    {
                        material.SetVector("_AlphaMode",new Vector4(f.alphaPremultiplyFactor,phase,0,0));
                        command.Clear();command.SetRenderTarget(targets[phase]);command.ClearRenderTarget(false,true,new Color(-100,-100,-100,-100));command.SetViewport(new Rect(0,0,1,1));
                        command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);report.gpuDraws++;CheckShader(shader);
                        var q=AsyncGPUReadback.Request(targets[phase],0);q.WaitForCompletion();Need(q.done&&!q.hasError&&q.GetData<byte>().Length==16,"Native RGBAFloat cutpoint readback failed.");var rgba=q.GetData<float>();Need(rgba.Length==4,"RGBAFloat stride changed.");
                        Check(f.name,phase,new Vector4(rgba[0],rgba[1],rgba[2],rgba[3]),expected[phase]);
                    }
                }
                Need(report.gpuDraws==203&&report.scalarChecks==812,"Not all seven original cutpoints executed.");report.passed=true;
                Debug.Log("ZMD_OUTLINE_OPAQUE_RIM_"+(production?"PRODUCTION":"CANDIDATE")+"_PASS draws="+report.gpuDraws+" max="+report.maximumError.ToString("R"));
                void Set(string name,float[] values)=>material.SetVector(name,V(values));
                void Check(string name,int phase,Vector4 actual,Vector4 expected)
                {
                    float maximum=0;Vector4 tolerance=new Vector4(AbsoluteTolerance,AbsoluteTolerance,AbsoluteTolerance,AbsoluteTolerance);
                    if(phase==2)tolerance.x=Mathf.Max(AbsoluteTolerance,LinearDepthULPs*ULP(expected.x));
                    var row=new Row{name=name,phase=Phases[phase],actual=actual,expected=expected,allowedAbsoluteError=tolerance};report.rows.Add(row);
                    for(int lane=0;lane<4;lane++)
                    {
                        Need(float.IsFinite(actual[lane])&&float.IsFinite(expected[lane]),"Nonfinite opaque Rim source cutpoint.");float error=Mathf.Abs(actual[lane]-expected[lane]);
                        maximum=Mathf.Max(maximum,error);row.maxAbsError=maximum;report.maximumError=Mathf.Max(report.maximumError,error);report.scalarChecks++;if(phase==2&&lane==0)report.maximumLinearDepthError=Mathf.Max(report.maximumLinearDepthError,error);
                        Need(error<=tolerance[lane],name+" / "+Phases[phase]+" lane"+lane+" actual="+actual[lane].ToString("R")+" expected="+expected[lane].ToString("R")+" error="+error.ToString("R")+" tolerance="+tolerance[lane].ToString("R"));
                    }
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                command?.Dispose();ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSRGB;
                foreach(var target in targets)if(target!=null){target.Release();Object.DestroyImmediate(target);}if(material!=null)Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(output));File.WriteAllText(output,SerializeReport(report)+"\n");
            }
        }
        static float ULP(float value)
        {float x=Mathf.Abs(value);int bits=BitConverter.SingleToInt32Bits(x);return BitConverter.Int32BitsToSingle(bits+1)-x;}
        static Vector4 V(float[] v,float? w=null)
        {Need(v!=null&&v.Length>=2&&v.Length<=4,"Explicit float2/3/4 fixture required.");return new Vector4(v[0],v[1],v.Length>2?v[2]:0,w??(v.Length>3?v[3]:0));}
        static string SHA(string path)
        {using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShader(Shader shader){foreach(var m in ShaderUtil.GetShaderMessages(shader))Need(m.severity.ToString()!="Error",m.message);}
        static void Need(bool b,string message){if(!b)throw new InvalidDataException(message);}
        sealed class FieldsOnlyResolver : DefaultContractResolver
        {
            protected override List<MemberInfo> GetSerializableMembers(Type type)
                => type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();
        }
        static string SerializeReport(object value)=>JsonConvert.SerializeObject(value,Formatting.Indented,
            new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()});

    }
}

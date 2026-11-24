#pragma warning disable CS0649
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Direct Runtime core checks only. Synchronous Pipeline-script
    /// entry; no scene loading, selecting, saving, camera render or editor exit.
    /// Does not validate the material scope flag or graph publication/caller.</summary>
    public static class EndfieldForwardHairRimChecks
    {
        const string SourcePS="b84f4d70ba795ada599a0f78ca4f60c6d1efa39f2974e293d2d694e7222e5cee";
        const string Input="TestResults/ArdeliaFurSource/forward-hair01-rim-original-fixtures.json";
        const string Output="TestResults/ArdeliaFurSource/forward-hair01-rim-production-gpu.json";
        const float RadialTolerance=3e-6f,GateTolerance=8e-6f;
        [Serializable]sealed class Evidence{public string path,sha256;}
        [Serializable]sealed class Program{public string runtimeHash;public Evidence source;}
        [Serializable]sealed class Radial
        {
            public string name,sourceKind;
            public float[] carrierWS,paletteOriginWS,lightDirectionWS,expectedPreviewRadial;
            public float[][] worldToSourceRotation,sourceToWorldRotation;
            public float expectedEligibility;
        }
        [Serializable]sealed class Depth
        {
            public string name;
            public float sampledRawDepth,fragmentPositionW,expectedGate,expectedWrongReciprocalGate,expectedLinearDepth;
            public float[] zBufferParams;
        }
        [Serializable]sealed class Document
        {
            public string schema;public bool passed;
            public int radialCount,depthCount,tintResearchCount;
            public Program sourcePS;public Radial[] radialFixtures;public Depth[] depthFixtures;
        }
        [Serializable]sealed class Row
        {public string name,phase;public Vector4 actual,expected,allowedError;public float maximumError;}
        [Serializable]sealed class Report
        {
            public string schema="endfield-forward-hair01-rim-production-core-gpu-v1";
            public string scope="Direct production EndfieldForwardHairRim.hlsl versus independently executed original Hair01 Forward220/ref46 "
                +"radial, negative-shadow eligibility and raw-W depth-gate cutpoints. Explicit preview source/world matrices and injected raw depth/W "
                +"are arithmetic adapter inputs. No actual fragment-W/texture fetch/producer/camera/material flag/context selection/scene or final RGB "
                +"acceptance;18 research-only tint fixtures are intentionally not tested or promoted in this round.";
            public string error,graphicsApi,fixtureSchema,fixtureSHA256,productionModuleSHA256;
            public bool passed,productionModuleDirectlyIncluded,shaderErrorsCheckedAfterEveryDraw;
            public int radialFixtures,depthFixtures,draws,expectedDraws;
            public float maximumError,radialTolerance=RadialTolerance,gateTolerance=GateTolerance;
            public List<Row> rows=new List<Row>();
        }

        public static void RunProduction()
        {
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            Material material=null;RenderTexture target=null;CommandBuffer command=null;
            var oldTarget=RenderTexture.active;bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSRGB=GL.sRGBWrite;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Run serially on D3D11 in the sole original Viewer.");
                string input=Environment.GetEnvironmentVariable("ENDFIELD_FORWARD_HAIR_RIM_FIXTURES");
                if(string.IsNullOrWhiteSpace(input))input=Input;
                var data=JsonConvert.DeserializeObject<Document>(File.ReadAllText(input));
                Need(data!=null&&data.passed&&data.schema=="endfield-forward-hair01-rim-original-fixtures-v1"
                    &&data.sourcePS?.runtimeHash=="3d2d6ee19fc7732f"&&data.sourcePS.source?.sha256==SourcePS
                    &&data.radialCount==20&&data.radialFixtures?.Length==20&&data.depthCount==15&&data.depthFixtures?.Length==15
                    &&data.tintResearchCount==18,"Require the frozen selected Hair01 original fixture inventory.");
                Need(Hash(data.sourcePS.source.path)==SourcePS,"Original Forward Hair01 DXBC bytes changed.");
                report.fixtureSchema=data.schema;report.fixtureSHA256=Hash(input);
                report.radialFixtures=data.radialCount;report.depthFixtures=data.depthCount;report.expectedDraws=data.radialCount+data.depthCount;
                var package=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldForwardHairRim.hlsl");
                Need(package!=null,"Production ForwardHairRim module is not installed.");
                report.productionModuleSHA256=Hash(Path.Combine(package.resolvedPath,"Runtime/Shaders/EndfieldForwardHairRim.hlsl"));
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/ForwardHairRim");
                Need(shader!=null&&shader.isSupported,"Stage only this test shader/helper in the original project.");
                material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;
                ShaderUtil.CompilePass(material,0,true);CheckShader(shader);
                target=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear)
                    {hideFlags=HideFlags.HideAndDontSave,antiAliasing=1};
                Need(target.Create(),"Unable to allocate one-pixel RGBAFloat diagnostic.");
                command=new CommandBuffer{name="Original Hair01 Forward radial/depth core"};
                foreach(var fixture in data.radialFixtures)
                {
                    material.SetFloat("_Mode",0);material.SetVector("_CarrierWS",V(fixture.carrierWS));
                    material.SetVector("_PaletteOriginWS",V(fixture.paletteOriginWS));material.SetVector("_LightDirectionWS",V(fixture.lightDirectionWS));
                    material.SetMatrix("_WorldToSource",M(fixture.worldToSourceRotation));material.SetMatrix("_SourceToWorld",M(fixture.sourceToWorldRotation));
                    Check(fixture.name,"source-space radial to preview / negative-index eligibility",
                        V(fixture.expectedPreviewRadial,fixture.expectedEligibility),Vector4.one*RadialTolerance);
                }
                foreach(var fixture in data.depthFixtures)
                {
                    material.SetFloat("_Mode",1);material.SetVector("_RawDepthAndW",new Vector4(fixture.sampledRawDepth,fixture.fragmentPositionW,0,0));
                    material.SetVector("_ZBufferParameters",V(fixture.zBufferParams));
                    float depthError=Mathf.Max(RadialTolerance,2*ULP(fixture.expectedLinearDepth));
                    Check(fixture.name,"original raw-W gate / wrong-reciprocal counterexample / linear sample",
                        new Vector4(fixture.expectedGate,fixture.expectedWrongReciprocalGate,fixture.expectedLinearDepth,1),
                        new Vector4(GateTolerance,GateTolerance,depthError,0));
                }
                Need(report.draws==report.expectedDraws,"Not all35 original/adapter cases were drawn.");
                report.productionModuleDirectlyIncluded=report.shaderErrorsCheckedAfterEveryDraw=report.passed=true;
                Debug.Log("ZMD_FORWARD_HAIR_RIM_PRODUCTION_CORE_PASS draws="+report.draws+" max="+report.maximumError.ToString("R"));

                void Check(string name,string phase,Vector4 expected,Vector4 allowed)
                {
                    command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,1,1));
                    command.ClearRenderTarget(false,true,Color.magenta);command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);
                    Graphics.ExecuteCommandBuffer(command);CheckShader(shader);
                    var readback=AsyncGPUReadback.Request(target,0);readback.WaitForCompletion();
                    Need(!readback.hasError&&readback.GetData<byte>().Length==16,"Native float readback failed.");
                    var raw=readback.GetData<float>();var actual=new Vector4(raw[0],raw[1],raw[2],raw[3]);float maximum=0;
                    for(int lane=0;lane<4;lane++)
                    {
                        Need(float.IsFinite(actual[lane]),"Nonfinite production output: "+name+" / "+phase);
                        maximum=Mathf.Max(maximum,Mathf.Abs(actual[lane]-expected[lane]));
                    }
                    report.rows.Add(new Row{name=name,phase=phase,actual=actual,expected=expected,allowedError=allowed,maximumError=maximum});
                    report.draws++;report.maximumError=Mathf.Max(report.maximumError,maximum);
                    for(int lane=0;lane<4;lane++)Need(Mathf.Abs(actual[lane]-expected[lane])<=allowed[lane],
                        "Forward Hair01 original cutpoint mismatch: "+name+" / "+phase+" lane="+lane+" actual="+actual[lane].ToString("R")+" expected="+expected[lane].ToString("R"));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSRGB;RenderTexture.active=oldTarget;
                command?.Release();if(target!=null){target.Release();Object.DestroyImmediate(target);}if(material!=null)Object.DestroyImmediate(material);
                Directory.CreateDirectory(Path.GetDirectoryName(Output));File.WriteAllText(Output,JsonConvert.SerializeObject(report,Formatting.Indented,
                    new JsonSerializerSettings{ContractResolver=new FieldsOnlyResolver()})+"\n");
            }
        }
        static Vector4 V(float[] value,float alpha=0)
        {Need(value!=null&&(value.Length==3||value.Length==4),"Expected source float3/4.");return new Vector4(value[0],value[1],value[2],value.Length==4?value[3]:alpha);}
        static Matrix4x4 M(float[][] rows)
        {Need(rows?.Length==3&&rows.All(r=>r?.Length==3),"Expected source three rotation rows.");var matrix=Matrix4x4.identity;for(int r=0;r<3;r++)for(int c=0;c<3;c++)matrix[r,c]=rows[r][c];return matrix;}
        static float ULP(float value){int bits=BitConverter.SingleToInt32Bits(Mathf.Abs(value));return BitConverter.Int32BitsToSingle(bits+1)-Mathf.Abs(value);}
        static string Hash(string path){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant();}
        static void CheckShader(Shader shader){foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);}
        static void Need(bool value,string message){if(!value)throw new InvalidDataException(message);}
        sealed class FieldsOnlyResolver:DefaultContractResolver
        {protected override List<MemberInfo> GetSerializableMembers(Type type)=>type.GetFields(BindingFlags.Public|BindingFlags.Instance).Cast<MemberInfo>().ToList();}
    }
}

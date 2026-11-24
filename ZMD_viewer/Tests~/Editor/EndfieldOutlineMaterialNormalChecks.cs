using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Run() only: no scene, Exit, Save or production mutation.</summary>
    public static class EndfieldOutlineMaterialNormalChecks
    {
        [Serializable] sealed class Fixture
        {
            public string name;public float[] carrier,matrixRowMajor,screen,jitter,encodedRGBA,
                expectedClipXYW,expectedUV,expectedPixelFloat,expectedSourceReturnedRGBA,expectedSourceNormal;
            public int[] expectedSourceUintPixel,expectedAdapterUintPixel;
            public bool expectedSourceLoadInBounds,expectedAdapterCoordinatesValid,spatialTexture;
        }
        [Serializable] sealed class Input{public string schema;public bool passed;public Fixture[] fixtures,guardFixtures;}
        [Serializable] sealed class Row
        {
            public string name;public bool passed,wrapperChecked,adapterValid,wrapperValid;
            public float clipError,uvError,normalError,wrapperError;public Vector4 clip,uv,decoded,wrapper,sourceFtou;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-outline-material-normal-production-kernel-v1",fixtureSHA256,productionSHA256,error;
            public string scope="Actual production PS carrier reprojection/ftou/normal decode plus one RG Load/coverage wrapper. Expected values are independently interpreted original94 instructions with injected decoded RGBA. Synthetic RGBAFloat/R8 textures; original GBuffer texels, actual producer VP/origin, R10 quantization and full scene remain separate validations.";
            public bool passed;public int draws;public float maximumError;public List<Row> rows=new List<Row>();
        }
        const string DirectoryPath="TestResults/ArdeliaFurSource/OutlineNormalInputs";
        public static void Run()
        {
            var report=new Report();Material material=null;CommandBuffer command=null;
            RenderTexture[] targets=null;Texture2D normals=null,coverage=null;
            bool oldAsync=ShaderUtil.allowAsyncCompilation;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.supportedRenderTargetCount>=5,"D3D11 five-MRT probe required.");
                string fixturePath=Path.Combine(DirectoryPath,"outline-normal-original-fixtures.json");
                byte[] bytes=File.ReadAllBytes(fixturePath);report.fixtureSHA256=Hash(bytes);
                var input=JsonConvert.DeserializeObject<Input>(System.Text.Encoding.UTF8.GetString(bytes));
                Need(input!=null&&input.passed&&input.schema=="endfield-outline-material-normal-original-fixtures-v1"&&input.fixtures?.Length>=30,"Regenerate original94 fixtures.");
                report.productionSHA256=Hash(File.ReadAllBytes("../../../ZMD_URP/Runtime/Shaders/EndfieldOutlineMaterialNormal.hlsl"));
                var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/OutlineMaterialNormalChecks");Need(shader!=null,"Stage production normal test shader.");
                ShaderUtil.allowAsyncCompilation=false;material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};ShaderUtil.CompilePass(material,0,true);Check(shader);
                targets=Enumerable.Range(0,5).Select(_=>new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){hideFlags=HideFlags.HideAndDontSave}).ToArray();
                foreach(var target in targets)Need(target.Create(),"Float MRT allocation failed.");
                normals=new Texture2D(16,8,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave};
                coverage=new Texture2D(16,8,TextureFormat.R8,false,true){hideFlags=HideFlags.HideAndDontSave};
                command=new CommandBuffer{name="Original94 production normal kernel and coverage controls"};
                foreach(var fixture in input.fixtures)
                {
                    bool wrapper=fixture.screen[0]==16&&fixture.screen[1]==8;
                    Draw(fixture,false,Vector4.one,wrapper,false);
                    if(wrapper&&fixture.expectedAdapterCoordinatesValid)Draw(fixture,true,Vector4.one,true,false);
                }
                foreach(var guard in input.guardFixtures)Draw(guard,false,Vector4.one,false,true);
                var stateFixture=input.fixtures.First(x=>x.screen[0]==16&&x.expectedAdapterCoordinatesValid);
                foreach(var state in new[]{Vector4.zero,new Vector4(1,0,1,0),new Vector4(1,1,0,0)})
                    Draw(stateFixture,false,state,true,false);
                report.passed=true;Debug.Log("ZMD_OUTLINE_MATERIAL_NORMAL_KERNEL_PASS draws="+report.draws+" max="+report.maximumError);

                void Draw(Fixture f,bool coverageZero,Vector4 state,bool wrapper,bool guard)
                {
                    var matrix=new Matrix4x4();for(int r=0;r<4;r++)for(int c=0;c<4;c++)matrix[r,c]=f.matrixRowMajor[r*4+c];
                    material.SetMatrix("_EndfieldOutlineMaterialNormalRasterVP",matrix);
                    material.SetVector("_EndfieldOutlineMaterialNormalState",new Vector4(state.x,state.y,state.z,0));
                    material.SetVector("_EndfieldOutlineMaterialNormalScreen",V4(f.screen));
                    material.SetVector("_EndfieldOutlineMaterialNormalJitterUV",new Vector4(f.jitter[0],f.jitter[1],0,0));
                    material.SetVector("_ProbeCarrier",new Vector4(f.carrier[0],f.carrier[1],f.carrier[2],1));
                    material.SetVector("_ProbeEncodedRGBA",guard?Vector4.zero:V4(f.expectedSourceReturnedRGBA));
                    material.SetFloat("_ProbeCheckWrapper",wrapper?1:0);
                    if(wrapper)
                    {
                        var colors=new Color[128];
                        for(int y=0;y<8;y++)for(int x=0;x<16;x++)colors[y*16+x]=f.spatialTexture
                            ?new Color((17*x+19)/1023f,(41*y+7)/1023f,.91f,1/3f):V4(f.encodedRGBA);
                        normals.SetPixels(colors);normals.Apply(false,false);
                        coverage.SetPixelData(Enumerable.Repeat((byte)(coverageZero?0:255),128).ToArray(),0);coverage.Apply(false,false);
                        material.SetTexture("_EndfieldOutlineMaterialNormalTexture",normals);material.SetTexture("_EndfieldOutlineMaterialNormalCoverage",coverage);
                    }
                    command.Clear();command.SetRenderTarget(targets.Select(x=>new RenderTargetIdentifier(x)).ToArray(),new RenderTargetIdentifier(BuiltinRenderTextureType.None));
                    command.SetViewport(new Rect(0,0,1,1));command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3);
                    Graphics.ExecuteCommandBuffer(command);Check(shader);report.draws++;
                    var values=new Vector4[5];
                    for(int i=0;i<5;i++)
                    {
                        var request=AsyncGPUReadback.Request(targets[i],0);request.WaitForCompletion();Need(!request.hasError,"Float MRT readback failed.");
                        var data=request.GetData<float>();Need(data.Length==4,"Unexpected float MRT extent.");values[i]=new Vector4(data[0],data[1],data[2],data[3]);
                        for(int lane=0;lane<4;lane++)Need(float.IsFinite(values[i][lane]),"Nonfinite diagnostic output.");
                    }
                    bool expectedWrapper=wrapper&&!coverageZero&&state.x==1&&state.y==1&&state.z==1&&f.expectedAdapterCoordinatesValid;
                    var row=new Row{name=f.name+(coverageZero?"-coverage0":"")+(state.x!=1||state.y!=1||state.z!=1?"-invalidstate"+state:""),
                        wrapperChecked=wrapper,clip=values[0],uv=values[1],decoded=values[2],wrapper=values[3],sourceFtou=values[4],
                        adapterValid=values[0].w==1,wrapperValid=values[3].w==1};
                    report.rows.Add(row);
                    Need(row.adapterValid==f.expectedAdapterCoordinatesValid,"Adapter coordinate gate differs: "+row.name);
                    if(!guard)
                    {
                        row.clipError=Error(values[0],f.expectedClipXYW);row.uvError=Error(values[1],f.expectedUV);
                        row.normalError=Error(values[2],f.expectedSourceNormal);
                        Need(row.clipError<=5e-6f&&row.uvError<=2e-6f&&row.normalError<=2e-6f,"Original arithmetic cutpoint mismatch: "+row.name);
                        Need(values[1].z==f.expectedAdapterUintPixel[0]&&values[1].w==f.expectedAdapterUintPixel[1],"Adapter ftou pixel mismatch: "+row.name);
                        Need(values[4].x==f.expectedSourceUintPixel[0]&&values[4].y==f.expectedSourceUintPixel[1],"Original unsigned ftou edge rule mismatch: "+row.name);
                    }
                    if(wrapper)
                    {
                        Need(row.wrapperValid==expectedWrapper,"Coverage/own-state wrapper gate differs: "+row.name);
                        if(expectedWrapper){row.wrapperError=Error(values[3],f.expectedSourceNormal);Need(row.wrapperError<=2e-6f,"Actual production RG Load decoded another texel: "+row.name);}
                        else Need(values[3].x==0&&values[3].y==0&&values[3].z==0,"Unavailable normal must have no fabricated fallback.");
                    }
                    row.passed=true;report.maximumError=Mathf.Max(report.maximumError,Mathf.Max(row.clipError,Mathf.Max(row.uvError,Mathf.Max(row.normalError,row.wrapperError))));
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                ShaderUtil.allowAsyncCompilation=oldAsync;command?.Release();if(material!=null)Object.DestroyImmediate(material);
                if(targets!=null)foreach(var target in targets)if(target!=null){target.Release();Object.DestroyImmediate(target);}
                if(normals!=null)Object.DestroyImmediate(normals);if(coverage!=null)Object.DestroyImmediate(coverage);
                Directory.CreateDirectory(DirectoryPath);File.WriteAllText(Path.Combine(DirectoryPath,"outline-normal-production-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new PublicFieldsOnly()}));
            }
        }
        sealed class PublicFieldsOnly:DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type,MemberSerialization memberSerialization)
                =>type.GetFields(BindingFlags.Public|BindingFlags.Instance)
                    .Select(field=>base.CreateProperty(field,MemberSerialization.Fields)).ToList();
        }
        static Vector4 V4(float[] values)=>new Vector4(values[0],values[1],values[2],values[3]);
        static float Error(Vector4 actual,float[] expected){float max=0;for(int i=0;i<expected.Length;i++)max=Mathf.Max(max,Mathf.Abs(actual[i]-expected[i]));return max;}
        static string Hash(byte[] data){using var sha=SHA256.Create();return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();}
        static void Need(bool valid,string reason){if(!valid)throw new InvalidDataException(reason);}
        static void Check(Shader shader){var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();Need(errors.Length==0,string.Join("\n",errors.Select(x=>x.message)));}
    }
}

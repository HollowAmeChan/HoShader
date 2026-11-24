using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using HoShader.ZMDURP;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldClothVfxChecks
    {
        [Serializable] sealed class Fixture
        {
            public int captureIndex,variation;
            public float[] cb22,cb23,cb24,cb25,cb26,cb27,cb28,cb29,cb30,cb31;
            public float[] baseUV,uv1,mainRGBA,blendRGBA,rawNormal,mappedNormal,view,expectedMainUV,expectedBlendUV,expectedAdditiveRGB;
            public float time,expectedRawCoverage,expectedDissolve,expectedTotalMaterialAlpha,expectedFresnel;
        }
        [Serializable] sealed class Document
        {public string schema,sourcePS,sourcePS_SHA256;public bool passed;public Fixture[] fixtures;}
        [Serializable] sealed class Row
        {public string phase;public int fixture,capture,variation;public Vector4 actual,expected;public float maxError,tolerance;public bool passed;}
        [Serializable] sealed class Report
        {
            public string graphicsApi,fixtureSHA256;public bool passed,shaderErrorsCheckedAfterEveryDraw=true;
            public int fixtureCount,draws;public bool timeTransportPassed;public float maxUVError,maxCoverageFresnelError,maxColorError;
            public string scope="Production Cloth VFX functions versus original-instruction CPU f32 fixtures from three captured CB/time windows and synthetic controls. Decoded Main/Blend texels, UV0/UV1 selectors; separate actual C# MPB/camera time API precedence. No real texture sampling, full Character Forward/importer, source GPU-stage, screen/projection UV or final-image parity claim.";
            public List<Row> rows=new List<Row>();
        }
        public static void RunBatch(){try{Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the original Viewer D3D11 device.");
            Need(Path.GetFullPath(Application.dataPath).Replace('\\','/').TrimEnd('/')=="D:/Unity_Fork/HoShader/Tests~/ZMD_viewer/UnityProject/Assets","Only the original Viewer project is allowed.");
            const string path="TestResults/ArdeliaFurSource/fur-vfx-fixtures.json";
            var data=JsonUtility.FromJson<Document>(File.ReadAllText(path));
            Need(data.passed&&data.schema=="endfield-fur-vfx-source-v1"&&data.fixtures?.Length==36
                &&data.sourcePS_SHA256=="871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                &&Hash(data.sourcePS)==data.sourcePS_SHA256,"Original VFX source identity/fixtures changed.");
            var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/ClothVfx");Need(shader!=null&&shader.isSupported,"Stage the VFX probe.");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            var target=new RenderTexture(4,4,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var cpu=new Texture2D(4,4,TextureFormat.RGBAFloat,false,true);
            var command=new CommandBuffer{name="Cloth VFX original-instruction fixture controls"};
            var previous=RenderTexture.active;bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;
            Vector4 oldCameraTime=Shader.GetGlobalVector(EndfieldExternalInputs.NativeVfxTime);
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString(),fixtureSHA256=Hash(path),fixtureCount=data.fixtures.Length};
            try
            {
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;target.Create();ShaderUtil.CompilePass(material,0,true);CheckShader();
                for(int index=0;index<data.fixtures.Length;index++)
                {
                    var f=data.fixtures[index];float[][] constants={f.cb22,f.cb23,f.cb24,f.cb25,f.cb26,f.cb27,f.cb28,f.cb29,f.cb30,f.cb31};
                    for(int row=0;row<constants.Length;row++)material.SetVector("_ProbeCB"+(22+row),V(constants[row]));
                    material.SetVector("_ProbeUV",new Vector4(f.baseUV[0],f.baseUV[1],f.uv1[0],f.uv1[1]));
                    material.SetVector("_ProbeMain",V(f.mainRGBA));material.SetVector("_ProbeBlend",V(f.blendRGBA));
                    material.SetVector("_ProbeNormal",V(f.rawNormal));material.SetVector("_ProbeMapped",V(f.mappedNormal));material.SetVector("_ProbeView",V(f.view));
                    material.SetFloat("_ProbeTime",f.time);
                    var uv=Draw(0);var coverage=Draw(1);var color=Draw(2);
                    report.maxUVError=Mathf.Max(report.maxUVError,Add("UV",uv,new Vector4(f.expectedMainUV[0],f.expectedMainUV[1],f.expectedBlendUV[0],f.expectedBlendUV[1]),5e-6f));
                    report.maxCoverageFresnelError=Mathf.Max(report.maxCoverageFresnelError,Add("coverage-fresnel-alpha",coverage,new Vector4(f.expectedRawCoverage,f.expectedDissolve,f.expectedTotalMaterialAlpha,f.expectedFresnel),5e-6f));
                    report.maxColorError=Mathf.Max(report.maxColorError,Add("HDR-color",color,new Vector4(f.expectedAdditiveRGB[0],f.expectedAdditiveRGB[1],f.expectedAdditiveRGB[2],1),2e-5f));
                    float Add(string phase,Vector4 actual,Vector4 expected,float tolerance)
                    {
                        float error=Error(actual,expected);report.rows.Add(new Row{phase=phase,fixture=index,capture=f.captureIndex,variation=f.variation,actual=actual,expected=expected,maxError=error,tolerance=tolerance,passed=error<=tolerance});return error;
                    }
                }
                foreach(float selector in new[]{0f,1f,1.49f,1.5f,2f})
                {
                    material.SetFloat("_ProbeUVSelector",selector);Vector4 actual=Draw(3);bool supported=selector<1.5f;
                    Need(actual.x==(supported?1:0),"Unverified screen/projection branch must report unsupported.");
                }
                foreach(var state in new[]{new Vector4(1,14,1,37),new Vector4(1,14,0,0),new Vector4(0,0,0,0),new Vector4(1,14,1,-12)})
                {
                    material.SetFloat("_ProbeMode",4);var properties=new MaterialPropertyBlock();
                    if(state.z>.5)EndfieldExternalInputs.BindNativeVfxTime(properties,state.w);else EndfieldExternalInputs.ClearNativeVfxTime(properties);
                    command.Clear();if(state.x>.5)EndfieldExternalInputs.BindNativeVfxTime(command,state.y);else EndfieldExternalInputs.ClearNativeVfxTime(command);
                    command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,4,4));
                    command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1,properties);
                    Graphics.ExecuteCommandBuffer(command);CheckShader();RenderTexture.active=target;
                    cpu.ReadPixels(new Rect(0,0,4,4),0,0);cpu.Apply(false,false);
                    float expected=state.z>.5?state.w:state.x>.5?state.y:123;
                    Need(cpu.GetPixel(2,2).r==expected,"Actor > camera > preview VFX time precedence failed.");report.draws++;
                }
                report.timeTransportPassed=true;
                report.passed=report.rows.Count==data.fixtures.Length*3&&report.rows.TrueForAll(x=>x.passed)&&report.timeTransportPassed;
                File.WriteAllText("TestResults/ArdeliaFurSource/cloth-vfx-production-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_CLOTH_VFX passed={report.passed} draws={report.draws} uv={report.maxUVError:R} coverage={report.maxCoverageFresnelError:R} color={report.maxColorError:R}");
                Need(report.passed,"Cloth VFX math differs from original source instructions.");
            }
            finally{Shader.SetGlobalVector(EndfieldExternalInputs.NativeVfxTime,oldCameraTime);RenderTexture.active=previous;ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;command.Release();target.Release();Object.DestroyImmediate(material);Object.DestroyImmediate(target);Object.DestroyImmediate(cpu);}
            Vector4 Draw(float mode)
            {
                material.SetFloat("_ProbeMode",mode);command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,4,4));
                command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);CheckShader();
                RenderTexture.active=target;cpu.ReadPixels(new Rect(0,0,4,4),0,0);cpu.Apply(false,false);var pixels=cpu.GetPixels();
                foreach(var pixel in pixels)for(int c=0;c<4;c++)Need(float.IsFinite(pixel[c]),"Nonfinite VFX output.");
                report.draws++;return pixels[10];
            }
            void CheckShader(){foreach(var m in ShaderUtil.GetShaderMessages(shader))Need(m.severity.ToString()!="Error",m.message);}
        }
        static Vector4 V(float[] v)=>new Vector4(v[0],v[1],v.Length>2?v[2]:0,v.Length>3?v[3]:0);
        static float Error(Vector4 a,Vector4 b)=>Mathf.Max(Mathf.Abs(a.x-b.x),Mathf.Abs(a.y-b.y),Mathf.Abs(a.z-b.z),Mathf.Abs(a.w-b.w));
        static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
        static void Need(bool okay,string why){if(!okay)throw new InvalidDataException(why);}
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldFurNormalChecks
    {
        [Serializable] sealed class Fixture
        { public bool mapped;public float[] normal,tangent,packed,expected;public float scale,frontBackFactor; }
        [Serializable] sealed class Document
        { public string schema,mappedPS,mappedPS_SHA256,noMapPS,noMapPS_SHA256;public bool passed;public Fixture[] fixtures; }
        [Serializable] sealed class Row
        { public int fixture;public bool mapped;public float nativeIllumination,error;public Vector4 actual,expected;public bool passed; }
        [Serializable] sealed class Report
        {
            public bool passed,sourceBC7SRGBPreserved;public string fixtureSHA256,graphicsApi;public int draws;public float maxError;
            public string scope="Production EndfieldNormalWS with actual Fur define, mapped and explicit no-map variants, independent of native-illumination gate. Original-instruction CPU f32 fixtures inject decoded t20 values and raw interpolated TBN/face factor; not actual mesh interpolation, source BC7 sample arithmetic or final-frame parity. Imported source BC7 graphics format checked separately.";
            public List<Row> rows=new List<Row>();
        }
        public static void RunBatch()
        {try{Run();EditorApplication.Exit(0);}catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}}
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use original Viewer on D3D11.");
            string path="TestResults/ArdeliaFurSource/fur-normal-fixtures.json";
            var data=JsonUtility.FromJson<Document>(File.ReadAllText(path));
            Need(data.passed&&data.schema=="endfield-fur-native-normal-source-v1"&&data.fixtures?.Length==144
                &&data.mappedPS_SHA256=="871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                &&Hash(data.mappedPS)==data.mappedPS_SHA256&&Hash(data.noMapPS)==data.noMapPS_SHA256,"Original normal fixtures changed.");
            var shader=Shader.Find("Hidden/HoShader/Endfield/Tests/FurNormal");Need(shader!=null&&shader.isSupported,"Normal probe missing.");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            var texture=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
            var target=new RenderTexture(4,4,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var cpu=new Texture2D(4,4,TextureFormat.RGBAFloat,false,true);
            var command=new CommandBuffer{name="Production Fur native normal source contract"};
            var oldTarget=RenderTexture.active;bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;
            var report=new Report{fixtureSHA256=Hash(path),graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            try
            {
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;target.Create();ShaderUtil.CompilePass(material,0,true);
                var source=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/EndfieldLocal/Ardelia/SourceTextures/T_actor_ardelia_fur_04_D.asset");
                Need(source!=null&&source.width==512&&source.height==512&&source.mipmapCount==10&&source.format==TextureFormat.BC7
                    &&GraphicsFormatUtility.IsSRGBFormat(source.graphicsFormat),"Imported Ardelia t20 must retain BC7 sRGB512/10mip.");
                report.sourceBC7SRGBPreserved=true;
                material.SetTexture("_BumpMap",texture);material.SetFloat("_MaterialType",1);material.SetFloat("_NormalEncoding",1);
                material.SetVector("_EndfieldNativeSurfaceSampling",new Vector4(1,-1,0,0));
                for(int index=0;index<data.fixtures.Length;index++)
                {
                    var f=data.fixtures[index];texture.SetPixel(0,0,V(f.packed));texture.Apply(false,false);
                    material.SetVector("_ProbeRawNormal",V(f.normal));material.SetVector("_ProbeRawTangent",V(f.tangent));
                    material.SetFloat("_ProbeFrontBackFactor",f.frontBackFactor);material.SetFloat("_BumpScale",f.scale);
                    material.SetFloat("_UseBumpMap",f.mapped?1:0);
                    foreach(float illumination in new[]{0f,1f})
                    {
                        material.SetFloat("_NativeIllumination",illumination);
                        command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,4,4));
                        command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                        command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1);Graphics.ExecuteCommandBuffer(command);
                        foreach(var message in ShaderUtil.GetShaderMessages(shader))Need(message.severity.ToString()!="Error",message.message);
                        RenderTexture.active=target;cpu.ReadPixels(new Rect(0,0,4,4),0,0);cpu.Apply(false,false);
                        Vector4 expected=V(f.expected);expected.w=1;float error=0;Color[] pixels=cpu.GetPixels();
                        foreach(var pixel in pixels)for(int c=0;c<4;c++){Need(float.IsFinite(pixel[c]),"Nonfinite normal");error=Mathf.Max(error,Mathf.Abs(pixel[c]-expected[c]));}
                        report.rows.Add(new Row{fixture=index,mapped=f.mapped,nativeIllumination=illumination,error=error,actual=pixels[10],expected=expected,passed=error<2e-6f});
                        report.maxError=Mathf.Max(report.maxError,error);report.draws++;
                    }
                }
                report.passed=report.rows.TrueForAll(x=>x.passed)&&report.sourceBC7SRGBPreserved;
                File.WriteAllText("TestResults/ArdeliaFurSource/fur-normal-production-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_FUR_NORMAL passed={report.passed} draws={report.draws} maxError={report.maxError:R}");
                Need(report.passed,"Fur mapped/no-map normal differs from original source.");
            }
            finally{ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;RenderTexture.active=oldTarget;command.Release();target.Release();Object.DestroyImmediate(material);Object.DestroyImmediate(texture);Object.DestroyImmediate(target);Object.DestroyImmediate(cpu);}
        }
        static Color V(float[] v)=>new Color(v[0],v[1],v[2],v.Length>3?v[3]:0);
        static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
        static void Need(bool okay,string why){if(!okay)throw new InvalidDataException(why);}
    }
}

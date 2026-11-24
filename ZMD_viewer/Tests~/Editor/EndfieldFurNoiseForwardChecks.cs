using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldFurNoiseForwardChecks
    {
        [Serializable] sealed class Fixture
        { public float layer, noise, direction, noiseSampleR, expectedGrade; public float[] expectedNoiseUV; public string fixtureCategory, layerFloat32Bits; }
        [Serializable] sealed class Slice { public string sha256; public string[] instructions; }
        [Serializable] sealed class Slices { public Slice tt; }
        [Serializable] sealed class Document
        { public bool passed; public string schema, sourcePS_SHA256, nativeObservationSHA256; public Fixture[] forwardFixtures; public Slices slices; }
        [Serializable] sealed class Row
        { public string category; public float layer, noise, direction, packedAO, gpuReferenceRed, idealRed, idealGrade, actual, expected, error; public bool passed; }
        [Serializable] sealed class Report
        {
            public bool passed, shaderErrorsCheckedAfterEveryDraw=true;
            public string graphicsApi, fixtureSHA256;
            public float maxError;
            public int draws;
            public string scope="Actual Character ForwardLit native ramp grade, with synthetic 2x2 RGBAFloat LinearRepeat noise. Expected UV uses measured original-token GPU flow; a separate direct GPU sample supplies reference R, followed by a bounded interpreter of the 12 original hex instructions. Ideal float filtering is reported separately. Source layer bits are authored UV1. Packed AO controls test reuse of t14.R. Does not prove captured BC7, derivatives/mips, full original PS, saved Ardelia material or final-frame parity.";
            public List<Row> rows=new List<Row>();
        }
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11,"Use the original Viewer D3D11 device.");
            const string root="TestResults/FurNoiseNativeSlice/";
            string path=root+"fur-noise-tt-fixtures.json";
            var data=JsonUtility.FromJson<Document>(File.ReadAllText(path));
            Need(data.passed&&data.schema=="endfield-fur-noise-tt-source-v1"&&data.forwardFixtures?.Length>0
                &&data.sourcePS_SHA256=="871a71ca1c5b93f113083fca06e91aff1d177cc327b445e0891770aac5197ee9"
                &&data.slices?.tt?.sha256=="29d5aeae16db528f9b58179a8806563f97bdf690d70fa7b1c8eaa71c51f30f9b"
                &&data.nativeObservationSHA256==Hash(root+"result-audit.json"),"Original source fixtures are not current.");
            var shader=Shader.Find("HoShader/Endfield/URP/Character");Need(shader!=null&&shader.isSupported,"Character shader missing.");
            var material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            var referenceShader=Shader.Find("Hidden/HoShader/Endfield/Tests/FurNoise");
            Need(referenceShader!=null&&referenceShader.isSupported,"Stage the direct sampler reference shader.");
            var reference=new Material(referenceShader){hideFlags=HideFlags.HideAndDontSave};
            var mesh=new Mesh{hideFlags=HideFlags.HideAndDontSave};
            mesh.vertices=new[]{new Vector3(-1,-1,0),new Vector3(3,-1,0),new Vector3(-1,3,0)};
            mesh.normals=new[]{Vector3.right,Vector3.right,Vector3.right};
            mesh.tangents=new[]{new Vector4(0,1,0,1),new Vector4(0,1,0,1),new Vector4(0,1,0,1)};
            mesh.uv=new[]{new Vector2(.37f,.41f),new Vector2(.37f,.41f),new Vector2(.37f,.41f)};
            mesh.triangles=new[]{0,1,2};mesh.bounds=new Bounds(Vector3.zero,Vector3.one*100);
            var direction=Tex(1,1);direction.SetPixel(0,0,new Color(.585f,.37f,1,0));direction.Apply(false,false);
            var noise=Tex(2,2);noise.SetPixels(new[]{new Color(.35f,0,0,1),new Color(.55f,0,0,1),new Color(.75f,0,0,1),new Color(.95f,0,0,1)});noise.Apply(false,false);
            var packed=Tex(1,1);
            var target=new RenderTexture(16,16,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var cpu=Tex(16,16);
            var command=new CommandBuffer{name="Production Fur Noise Forward grade and AO controls"};
            var oldVectors=new Dictionary<string,Vector4>();
            var report=new Report{graphicsApi=SystemInfo.graphicsDeviceType.ToString(),fixtureSHA256=Hash(path)};
            var oldTarget=RenderTexture.active;bool oldAsync=ShaderUtil.allowAsyncCompilation,oldSrgb=GL.sRGBWrite;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;GL.sRGBWrite=false;target.Create();
                Set("_MaterialType",1);Set("_NativeIllumination",1);Set("_NormalEncoding",1);Set("_UseBumpMap",0);Set("_BumpScale",0);
                Set("_UseCharacterFur",1);Set("_Surface",1);Set("_DebugMode",16);Set("_UsePackedMap",1);
                Set("_FurLengthIntensity",0);Set("_FurGravityStrength",0);Set("_FurFlowBaseStrength",1);
                Set("_FurCutoffStart",0);Set("_FurCutoffEnd",0);Set("_FurSharpen",0);Set("_FurEdgeFade",-2);
                Set("_FurTTIntensity",.618f);Set("_FurAO",1);Set("_FurColorEnable",0);Set("_FurDyeEnable",0);
                Set("_AlphaClip",0);Set("_BackFaceNormalFlip",1);Set("_Cull",0);Set("_ZWrite",0);Set("_ZTest",8);
                Set("_SrcBlend",1);Set("_DstBlend",0);Set("_AlphaSrcBlend",1);Set("_AlphaDstBlend",0);
                material.SetTexture("_FurDirMap",direction);material.SetTexture("_FurMap",noise);material.SetTexture("_PackedMap",packed);
                material.SetVector("_BaseMap_ST",new Vector4(1,1,0,0));material.SetVector("_FurMap_ST",new Vector4(1,1,0,0));
                material.EnableKeyword("_CHARACTER_FUR");material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.DisableKeyword("_CHARACTER_FUR_DYE");material.DisableKeyword("_CHARACTER_VFX_SPECIAL");
                for(int i=0;i<17;i++)Global("_EndfieldCharacterParams"+i,Vector4.zero);
                Global("_EndfieldCharacterParams1",new Vector4(0,0,0,1));
                Global("_EndfieldCharacterParams11",new Vector4(0,0,1,0));
                Global("_EndfieldCharacterParams12",new Vector4(1,0,0,0));
                Global("_EndfieldIlluminationState",new Vector4(1,0,0,0));
                Global("_EndfieldNativeSurfaceSampling",new Vector4(1,-1,0,0));
                Global("_WorldSpaceCameraPos",new Vector4(0,0,2,1));
                Global("_MainLightPosition",new Vector4(0,0,1,0));Global("_MainLightColor",Vector4.one);
                int pass=material.FindPass("ForwardLit");Need(pass>=0,"ForwardLit is missing.");ShaderUtil.CompilePass(material,pass,true);CheckShader();
                var view=Matrix4x4.identity;view.m22=-1;
                foreach(var f in data.forwardFixtures)
                {
                    Need(f.expectedNoiseUV?.Length==2,"Original GPU-derived UV missing.");
                    reference.SetFloat("_ProbeMode",3);reference.SetTexture("_ProbeNoiseTex",noise);
                    reference.SetVector("_ProbeSampleUV",new Vector4(f.expectedNoiseUV[0],f.expectedNoiseUV[1],0,0));
                    command.Clear();command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,16,16));
                    command.DrawProcedural(Matrix4x4.identity,reference,0,MeshTopology.Triangles,3,1);
                    Graphics.ExecuteCommandBuffer(command);RenderTexture.active=target;
                    cpu.ReadPixels(new Rect(0,0,16,16),0,0);cpu.Apply(false,false);
                    float referenceR=cpu.GetPixel(8,8).r;
                    foreach(var error in ShaderUtil.GetShaderMessages(referenceShader))Need(error.severity.ToString()!="Error",error.message);
                    float expectedGrade=SourceGrade(data.slices.tt.instructions,f,referenceR);
                    mesh.uv2=new[]{new Vector2(f.layer,f.layer),new Vector2(f.layer,f.layer),new Vector2(f.layer,f.layer)};
                    Set("_FurNoise",f.noise);Set("_FurDirMapEnable",f.direction);
                    foreach(float ao in new[]{0f,1f})
                    {
                        packed.SetPixel(0,0,new Color(0,0,ao,0));packed.Apply(false,false);
                        command.Clear();command.SetViewProjectionMatrices(view,Matrix4x4.identity);
                        foreach(var key in oldVectors.Keys)command.SetGlobalVector(key,Shader.GetGlobalVector(key));
                        command.SetRenderTarget(target);command.SetViewport(new Rect(0,0,16,16));
                        command.ClearRenderTarget(true,true,Color.magenta,1);command.DrawMesh(mesh,Matrix4x4.identity,material,0,pass);
                        Graphics.ExecuteCommandBuffer(command);CheckShader();RenderTexture.active=target;
                        cpu.ReadPixels(new Rect(0,0,16,16),0,0);cpu.Apply(false,false);
                        Color value=cpu.GetPixel(8,8);Need(float.IsFinite(value.r)&&float.IsFinite(value.g)&&float.IsFinite(value.b),"Nonfinite Forward output.");
                        float error=Mathf.Max(Mathf.Abs(value.r-expectedGrade),Mathf.Abs(value.g-expectedGrade),Mathf.Abs(value.b-expectedGrade));
                        report.rows.Add(new Row{category=f.fixtureCategory,layer=f.layer,noise=f.noise,direction=f.direction,packedAO=ao,gpuReferenceRed=referenceR,idealRed=f.noiseSampleR,idealGrade=f.expectedGrade,actual=value.r,expected=expectedGrade,error=error,passed=error<2e-5f});
                        report.maxError=Mathf.Max(report.maxError,error);report.draws++;
                    }
                }
                report.passed=report.rows.TrueForAll(x=>x.passed)&&report.draws==data.forwardFixtures.Length*2;
                File.WriteAllText(root+"fur-noise-forward-gpu.json",JsonUtility.ToJson(report,true));
                Debug.Log($"ZMD_FUR_NOISE_FORWARD passed={report.passed} draws={report.draws} maxError={report.maxError:R}");
                Need(report.passed,"Actual Forward FurNoise grade differs; inspect fur-noise-forward-gpu.json.");
            }
            finally
            {
                foreach(var pair in oldVectors)Shader.SetGlobalVector(pair.Key,pair.Value);
                ShaderUtil.allowAsyncCompilation=oldAsync;GL.sRGBWrite=oldSrgb;RenderTexture.active=oldTarget;
                command.Release();target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(cpu);
                Object.DestroyImmediate(direction);Object.DestroyImmediate(noise);Object.DestroyImmediate(packed);Object.DestroyImmediate(mesh);Object.DestroyImmediate(material);Object.DestroyImmediate(reference);
            }
            void Set(string name,float value)=>material.SetFloat(name,value);
            void Global(string name,Vector4 value){if(!oldVectors.ContainsKey(name))oldVectors[name]=Shader.GetGlobalVector(name);Shader.SetGlobalVector(name,value);}
            void CheckShader(){foreach(var error in ShaderUtil.GetShaderMessages(shader))Need(error.severity.ToString()!="Error",error.message);}
        }
        static Texture2D Tex(int w,int h)=>new Texture2D(w,h,TextureFormat.RGBAFloat,false,true){hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp};
        static float SourceGrade(string[] instructions,Fixture fixture,float sampledR)
        {
            // Bounded scalar register interpreter, not a second TT formula.
            var r=new Dictionary<string,float>{{"r12.w",1},{"cb6[14].z",fixture.noise},
                {"r8.w",sampledR},{"r7.x",.618f},{"v1.z",fixture.layer},{"r13.w",0}};
            foreach(string instruction in instructions)
            {
                int space=instruction.IndexOf(' ');string opcode=instruction.Substring(0,space);
                string[] a=Regex.Split(instruction.Substring(space+1),@",\s*(?![^()]*\))");
                float x=Read(a[1]),y=a.Length>2?Read(a[2]):0,z=a.Length>3?Read(a[3]):0;float value;
                switch(opcode)
                {
                    case "mul":case "mul_sat":value=(float)((double)x*y);break;
                    case "add":value=(float)((double)x+y);break;
                    case "mad":value=(float)((double)x*y+z);break;
                    case "max":value=Mathf.Max(x,y);break;
                    case "min":value=Mathf.Min(x,y);break;
                    default:throw new InvalidDataException("Unexpected original TT opcode "+opcode);
                }
                r[a[0]]=opcode.EndsWith("_sat",StringComparison.Ordinal)?Mathf.Clamp01(value):value;
            }
            return r["r7.x"]*.5f+.5f;
            float Read(string s)
            {
                if(s.StartsWith("-",StringComparison.Ordinal))return -Read(s.Substring(1));
                if(s.StartsWith("l(0x",StringComparison.Ordinal))return BitConverter.ToSingle(BitConverter.GetBytes(Convert.ToUInt32(s.Substring(4,s.Length-5),16)),0);
                return r[s];
            }
        }
        static string Hash(string p){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(p))).Replace("-","").ToLowerInvariant();}
        static void Need(bool okay,string reason){if(!okay)throw new InvalidDataException(reason);}
    }
}

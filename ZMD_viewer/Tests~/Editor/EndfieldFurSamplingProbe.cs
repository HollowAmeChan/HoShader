using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldFurSamplingProbe
    {
        [Serializable] sealed class Row
        { public string name; public Vector4 actual, expected; public float maxError; }
        [Serializable] sealed class Report
        {
            public bool passed;
            public string scope = "Production Fur texture samplers on synthetic mip sentinels and spatial colors. Tests native bias precedence and explicit linear-repeat/minmag-linear-mip-point semantics, not captured BC7 content or whole-frame parity.";
            public List<Row> rows = new List<Row>();
        }
        public static void RunBatch()
        {
            try { Run(); EditorApplication.Exit(0); }
            catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
        }
        public static void Run()
        {
            Need(SystemInfo.graphicsDeviceType == GraphicsDeviceType.Direct3D11, "Use the original Viewer on D3D11.");
            var shader = Shader.Find("Hidden/HoShader/Endfield/Tests/FurSamplingProbe");
            Need(shader != null && shader.isSupported, "Import FurSamplingProbe.shader.");
            var material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            ShaderUtil.CompilePass(material, 0, true);
            var direction = Sentinel(512, 16);
            var noise = Sentinel(32, 32);
            var spatial = new Texture2D(2, 2, TextureFormat.RGBAFloat, false, true) {
                filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0
            };
            spatial.SetPixels(new[] { new Color(0,0,0,1), new Color(1,0,0,1), new Color(0,1,0,1), new Color(1,1,0,1) });
            spatial.Apply(false, false);
            var target = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var pixels = new Texture2D(16, 16, TextureFormat.RGBAFloat, false, true);
            var cmd = new CommandBuffer { name = "Fur actual mip and spatial sampler controls" };
            var oldTarget = RenderTexture.active;
            var oldActor = Shader.GetGlobalVector("_EndfieldNativeSurfaceSampling");
            var oldCamera = Shader.GetGlobalVector("_EndfieldNativeMipBias");
            var oldUrp = Shader.GetGlobalVector("_GlobalMipBias");
            var report = new Report();
            try
            {
                target.Create(); material.SetTexture("_FurDirMap", direction); material.SetTexture("_FurMap", noise);
                Mip("actor override wins", 3.25f, new Vector4(1,-1,0,0), new Vector4(1,3,0,0), 2, 2);
                Mip("camera native fallback", 3.25f, Vector4.zero, new Vector4(1,-1,0,0), 2, 2);
                Mip("URP fallback", 3.25f, Vector4.zero, Vector4.zero, -1, 2);
                Mip("point mip below half", 1.25f, new Vector4(1,0,0,0), Vector4.zero, 2, 1);
                Mip("point mip above half", 1.75f, new Vector4(1,0,0,0), Vector4.zero, -2, 2);
                Mip("fractional actor bias", 2.25f, new Vector4(1,.4f,0,0), new Vector4(1,-3,0,0), -2, 3);
                Mip("minimum mip clamp", .25f, new Vector4(1,-1,0,0), Vector4.zero, 0, 0);
                Shader.SetGlobalVector("_EndfieldNativeSurfaceSampling", new Vector4(1,-1,0,0));
                material.SetTexture("_FurDirMap", spatial); material.SetTexture("_FurMap", spatial); material.SetFloat("_ProbeFixed", 1);
                Spatial("repeat seam bilinear", new Vector2(0,0), new Vector2(.5f,.5f));
                Spatial("texel center", new Vector2(.25f,.25f), Vector2.zero);
                Spatial("negative repeat", new Vector2(-.25f,.25f), new Vector2(1,0));
                Spatial("positive repeat", new Vector2(1.25f,.75f), new Vector2(0,1));
                report.passed = report.rows.TrueForAll(row => row.maxError < 2e-5f);
                Directory.CreateDirectory("TestResults/AkekuriFurNative");
                File.WriteAllText("TestResults/AkekuriFurNative/fur-sampling-gpu.json", JsonUtility.ToJson(report, true));
                Debug.Log($"ZMD_FUR_SAMPLING_GPU passed={report.passed} cases={report.rows.Count}");
                Need(report.passed, "Production Fur sampling differs from the source sampler contract; inspect fur-sampling-gpu.json.");
            }
            finally
            {
                Shader.SetGlobalVector("_EndfieldNativeSurfaceSampling", oldActor); Shader.SetGlobalVector("_EndfieldNativeMipBias", oldCamera);
                Shader.SetGlobalVector("_GlobalMipBias", oldUrp); RenderTexture.active = oldTarget;
                cmd.Release(); target.Release(); Object.DestroyImmediate(target); Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(direction); Object.DestroyImmediate(noise); Object.DestroyImmediate(spatial); Object.DestroyImmediate(material);
            }
            void Mip(string name, float lod, Vector4 actor, Vector4 camera, float urp, int mip)
            {
                Shader.SetGlobalVector("_EndfieldNativeSurfaceSampling", actor); Shader.SetGlobalVector("_EndfieldNativeMipBias", camera);
                Shader.SetGlobalVector("_GlobalMipBias", new Vector4(urp,0,0,0));
                material.SetFloat("_ProbeFixed", 0);
                material.SetVector("_ProbeScales", new Vector4(Mathf.Pow(2,lod)/512f, Mathf.Pow(2,lod)/32f, 0, 0));
                Check(name, new Vector4(mip*16/255f, 0, mip*32/255f, 0));
            }
            void Spatial(string name, Vector2 uv, Vector2 expected)
            {
                material.SetVector("_ProbeFixedUV", new Vector4(uv.x,uv.y,0,0));
                Check(name, new Vector4(expected.x,expected.y,expected.x,expected.y));
            }
            void Check(string name, Vector4 expected)
            {
                cmd.Clear(); cmd.SetRenderTarget(target); cmd.ClearRenderTarget(false,true,Color.magenta);
                cmd.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1); Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active=target; pixels.ReadPixels(new Rect(0,0,16,16),0,0); pixels.Apply(false,false);
                Vector4 actual=pixels.GetPixel(8,8); float max=0;
                for(int i=0;i<4;i++){Need(float.IsFinite(actual[i]),"Non-finite Fur sampler output.");max=Mathf.Max(max,Mathf.Abs(actual[i]-expected[i]));}
                report.rows.Add(new Row{name=name,actual=actual,expected=expected,maxError=max});
            }
        }
        static Texture2D Sentinel(int size, int multiplier)
        {
            var texture=new Texture2D(size,size,TextureFormat.RGBA32,true,true) {
                filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,anisoLevel=0
            };
            for(int mip=0;mip<texture.mipmapCount;mip++)
            {
                int length=Mathf.Max(1,size>>mip); var values=new Color32[length*length];
                for(int i=0;i<values.Length;i++)values[i]=new Color32((byte)(mip*multiplier),0,0,255);
                texture.SetPixels32(values,mip);
            }
            texture.Apply(false,false); return texture;
        }
        static void Need(bool valid,string message){if(!valid)throw new InvalidDataException(message);}
    }
}

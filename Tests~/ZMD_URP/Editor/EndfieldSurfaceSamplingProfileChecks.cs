using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldSurfaceSamplingProfileChecks
    {
        [Serializable] sealed class Check { public string name; public bool passed; }
        [Serializable] sealed class Draw { public string name; public Vector4 actor, camera, actual, expected; public float urp, maximumError; public bool passed; }
        [Serializable] sealed class Proof { public string path, sha256; }
        [Serializable] sealed class Report
        {
            public string schema="endfield-surface-sampling-profile-gpu-v1", startedUtc, completedUtc, device, api, error;
            public bool passed, globalsRestored;
            public List<Check> checks=new List<Check>(); public List<Draw> draws=new List<Draw>(); public List<Proof> sources=new List<Proof>();
            public string boundary="Actual production bias selector and renderer/index MPB publisher lifecycle. Textured mip/filter behavior is tested separately by NativeMipBiasGpuChecks. No game operation, animation, saved scene or source asset changes.";
        }
        static Report report;
        static void Require(string name,bool pass) { report.checks.Add(new Check{name=name,passed=pass}); if(!pass)throw new InvalidOperationException(name); }
        static string Hash(string path) { using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(File.ReadAllBytes(path))).Replace("-",""); }

        public static void Run()
        {
            string[] args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-endfieldSurfaceSamplingOutput");
            if(at<0||at+1>=args.Length)throw new ArgumentException("Supply -endfieldSurfaceSamplingOutput <new directory>.");
            string output=Path.GetFullPath(args[at+1]);if(Directory.Exists(output))throw new IOException("Keep historical output: "+output);
            Directory.CreateDirectory(output);
            report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString()};
            Vector4 oldUrp=Shader.GetGlobalVector("_GlobalMipBias"),oldNative=Shader.GetGlobalVector(EndfieldExternalInputs.NativeMipBias);
            bool oldAsync=ShaderUtil.allowAsyncCompilation;string temporary=null;
            GameObject go=null;Material material=null;EndfieldIlluminationProfile profile=null;
            try
            {
                Require("real GPU",SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null);
                string root=UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeSampling.hlsl").resolvedPath;
                foreach(string path in new[]{"Runtime/Shaders/EndfieldNativeSampling.hlsl","Runtime/EndfieldIlluminationPublisher.cs","Runtime/EndfieldIlluminationProfile.cs","Runtime/EndfieldExternalInputs.cs"})
                {string full=Path.Combine(root,path);report.sources.Add(new Proof{path=full,sha256=Hash(full)});}
                temporary=AssetDatabase.GenerateUniqueAssetPath("Assets/__EndfieldSurfaceSamplingProfileChecks");Directory.CreateDirectory(temporary);
                string shaderPath=temporary+"/Probe.shader";
                File.WriteAllText(shaderPath,@"Shader ""Hidden/EndfieldTests/SurfaceSamplingProfile"" { SubShader { Pass { Cull Off ZWrite Off ZTest Always HLSLPROGRAM
#pragma target 4.5
#pragma vertex vert
#pragma fragment frag
#include ""Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl""
#include ""Packages/com.hoshader.zmd-urp/Runtime/Shaders/EndfieldNativeSampling.hlsl""
float4 vert(uint id:SV_VertexID):SV_Position { return float4(id==2?3:-1,id==1?3:-1,0,1); }
float4 frag():SV_Target { return float4(EndfieldNativeSamplingBias(1),EndfieldNativeSamplingBias(0),_GlobalMipBias.x,_EndfieldNativeSurfaceSampling.x); }
ENDHLSL } } }");
                AssetDatabase.ImportAsset(shaderPath,ImportAssetOptions.ForceSynchronousImport);
                var shader=AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);Require("probe imported",shader!=null);
                material=new Material(shader);ShaderUtil.allowAsyncCompilation=false;ShaderUtil.CompilePass(material,0,true);
                Require("probe compiled",!ShaderUtil.GetShaderMessages(shader).Any(m=>m.severity.ToString()=="Error"));
                var source=AssetDatabase.LoadAssetAtPath<EndfieldIlluminationProfile>("Assets/EndfieldPreview/EndminOverviewIllumination.asset");
                Require("actual source profile exists",source!=null);profile=Object.Instantiate(source);
                profile.nativeSurfaceMipBiasEnabled=false;profile.nativeSurfaceMipBias=float.NaN;profile.nativeSurfaceMipBiasEvidence="";
                bool initiallyValid=profile.CanPublish(out string initialReason);
                Require("disabled field is inert: "+initialReason,initiallyValid);
                go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name="Temporary surface sampling publisher probe";
                var testCamera=go.AddComponent<Camera>();testCamera.enabled=false;
                var renderer=go.GetComponent<Renderer>();renderer.sharedMaterials=new[]{material,material};
                var rendererBlock=new MaterialPropertyBlock();rendererBlock.SetVector("_SurfaceForeign",new Vector4(7,8,9,10));renderer.SetPropertyBlock(rendererBlock);
                var indexBlock=new MaterialPropertyBlock();indexBlock.SetFloat("_SurfaceForeignFloat",37);renderer.SetPropertyBlock(indexBlock,1);
                var publisher=go.AddComponent<EndfieldIlluminationPublisher>();publisher.profile=profile;publisher.targetRenderers=new[]{renderer};
                publisher.verifiedPaletteOrigin=go.transform;publisher.paletteOriginEvidence="Controlled zero origin for publisher transport only.";
                profile.nativeSurfaceMipBiasEnabled=true;profile.nativeSurfaceMipBias=-1;profile.nativeSurfaceMipBiasEvidence="Controlled captured-minus-one fixture.";
                publisher.Apply(testCamera);renderer.GetPropertyBlock(rendererBlock);renderer.GetPropertyBlock(indexBlock,1);
                Vector4 actor=rendererBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling);
                Require("renderer receives captured bias",actor==new Vector4(1,-1,0,0));
                Require("existing index receives captured bias",indexBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==actor);
                var empty=new MaterialPropertyBlock();renderer.GetPropertyBlock(empty,0);Require("empty index remains empty",empty.isEmpty);
                Require("foreign renderer/index properties preserved",rendererBlock.GetVector("_SurfaceForeign")==new Vector4(7,8,9,10)&&indexBlock.GetFloat("_SurfaceForeignFloat")==37);
                DrawCase("default URP",material,Vector4.zero,Vector4.zero,new Vector4(.75f,.75f,.75f,0));
                DrawCase("camera override",material,Vector4.zero,new Vector4(1,.5f,0,0),new Vector4(.5f,.75f,.75f,0));
                DrawCase("actual renderer profile wins camera",material,actor,new Vector4(1,.5f,0,0),new Vector4(-1,.75f,.75f,1));
                DrawCase("actual index profile wins camera",material,indexBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling),new Vector4(1,.5f,0,0),new Vector4(-1,.75f,.75f,1));
                DrawCase("profile remains without camera override",material,actor,Vector4.zero,new Vector4(-1,.75f,.75f,1));
                profile.nativeSurfaceMipBiasEnabled=false;publisher.Apply(testCamera);renderer.GetPropertyBlock(rendererBlock);
                Require("opt out clears actor override",rendererBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==Vector4.zero);
                DrawCase("profile opt out preserves camera fallback",material,rendererBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling),new Vector4(1,.5f,0,0),new Vector4(.5f,.75f,.75f,0));
                profile.nativeSurfaceMipBiasEnabled=true;profile.nativeSurfaceMipBias=float.NaN;publisher.Apply(testCamera);renderer.GetPropertyBlock(rendererBlock);
                Require("NaN profile rejected and cleared",!profile.CanPublish(out _)&&rendererBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==Vector4.zero);
                profile.nativeSurfaceMipBias=float.PositiveInfinity;Require("Infinity rejected",!profile.CanPublish(out _));
                profile.nativeSurfaceMipBias=-1;profile.nativeSurfaceMipBiasEvidence="";Require("missing provenance rejected",!profile.CanPublish(out _));
                profile.nativeSurfaceMipBiasEvidence="Controlled fixture.";publisher.Apply(testCamera);publisher.targetRenderers=Array.Empty<Renderer>();publisher.Apply(testCamera);renderer.GetPropertyBlock(rendererBlock);renderer.GetPropertyBlock(indexBlock,1);
                Require("removed targets clear both MPB levels",rendererBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==Vector4.zero&&indexBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==Vector4.zero);
                publisher.targetRenderers=new[]{renderer};publisher.Apply(testCamera);publisher.enabled=false;renderer.GetPropertyBlock(rendererBlock);renderer.GetPropertyBlock(indexBlock,1);
                Require("disable clears both MPB levels",rendererBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==Vector4.zero&&indexBlock.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==Vector4.zero);
                Require("foreign fields survive lifecycle",rendererBlock.GetVector("_SurfaceForeign")==new Vector4(7,8,9,10)&&indexBlock.GetFloat("_SurfaceForeignFloat")==37);
            }
            catch(Exception e){report.error=e.ToString();Debug.LogException(e);}
            finally
            {
                if(go!=null)Object.DestroyImmediate(go);if(profile!=null)Object.DestroyImmediate(profile);if(material!=null)Object.DestroyImmediate(material);
                if(temporary!=null)AssetDatabase.DeleteAsset(temporary);
                Shader.SetGlobalVector("_GlobalMipBias",oldUrp);Shader.SetGlobalVector(EndfieldExternalInputs.NativeMipBias,oldNative);ShaderUtil.allowAsyncCompilation=oldAsync;
                report.globalsRestored=Shader.GetGlobalVector("_GlobalMipBias")==oldUrp&&Shader.GetGlobalVector(EndfieldExternalInputs.NativeMipBias)==oldNative;
                report.passed=string.IsNullOrEmpty(report.error)&&report.checks.All(c=>c.passed)&&report.draws.Count==6&&report.draws.All(d=>d.passed)&&report.globalsRestored;
                report.completedUtc=DateTime.UtcNow.ToString("O");File.WriteAllText(Path.Combine(output,"surface-sampling-profile-gpu.json"),JsonUtility.ToJson(report,true));
                Debug.Log("ENDFIELD_SURFACE_SAMPLING_PROFILE passed="+report.passed+" "+output);
                if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
            }
        }

        static void DrawCase(string name,Material material,Vector4 actor,Vector4 camera,Vector4 expected)
        {
            var rt=new RenderTexture(1,1,0,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);rt.Create();
            var read=new Texture2D(1,1,TextureFormat.RGBAFloat,false,true);var old=RenderTexture.active;
            try
            {
                var block=new MaterialPropertyBlock();block.SetVector(EndfieldExternalInputs.NativeSurfaceSampling,actor);
                using(var command=new CommandBuffer())
                {
                    command.SetGlobalVector("_GlobalMipBias",new Vector4(.75f,0,0,0));
                    if(camera.x>.5f)EndfieldExternalInputs.BindNativeSurfaceMipBias(command,camera.y);else EndfieldExternalInputs.ClearNativeSurfaceMipBias(command);
                    command.SetRenderTarget(rt);command.ClearRenderTarget(false,true,new Color(float.NaN,float.NaN,float.NaN,float.NaN));
                    command.DrawProcedural(Matrix4x4.identity,material,0,MeshTopology.Triangles,3,1,block);Graphics.ExecuteCommandBuffer(command);
                }
                RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,1,1),0,0);read.Apply();Color c=read.GetPixel(0,0);Vector4 actual=new Vector4(c.r,c.g,c.b,c.a);
                float error=Enumerable.Range(0,4).Max(i=>Mathf.Abs(actual[i]-expected[i]));
                bool pass=Enumerable.Range(0,4).All(i=>!float.IsNaN(actual[i])&&!float.IsInfinity(actual[i]))&&error<=1e-6f;
                report.draws.Add(new Draw{name=name,actor=actor,camera=camera,urp=.75f,actual=actual,expected=expected,maximumError=error,passed=pass});
                Require(name,pass);
            }
            finally{RenderTexture.active=old;Object.DestroyImmediate(read);rt.Release();Object.DestroyImmediate(rt);}
        }
    }
}

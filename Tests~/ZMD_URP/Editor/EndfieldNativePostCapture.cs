using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    /// <summary>Linear, ungraded scene input for the isolated original-DXBC post experiment.</summary>
    public static class EndfieldNativePostCapture
    {
        [Serializable] sealed class Input
        {
            public string name,path,sha256,format="R32G32B32A32_Float",rowOrder="Verbatim Unity Texture2D raw bytes after ReadPixels; downstream native replay must establish its own orientation.";
            public int width,height,nonfiniteComponents;
            public Vector3 cameraPosition;public Quaternion cameraRotation;public float verticalFov;
            public bool sourceOverviewRest,visorVisible,urpPostProcessing;
            public string boundary="Current UPM material and URP shadow adapter, source-static illumination, saved overview pose. Linear input to a separate original post candidate; not a captured original game frame.";
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-native-post-linear-input-v1",unity,device,api,colorSpace,error,startedUtc,completedUtc;
            public bool passed;public List<Input> inputs=new List<Input>();
        }
        static Camera camera;
        static string output;
        static int ticks;
        static Report report;

        [MenuItem("HoShader/Endfield/Capture linear input for original DXBC post")]
        public static void Run()
        {
            report=new Report{startedUtc=DateTime.UtcNow.ToString("O"),unity=Application.unityVersion,
                device=SystemInfo.graphicsDeviceName,api=SystemInfo.graphicsDeviceType.ToString(),colorSpace=QualitySettings.activeColorSpace.ToString()};
            try
            {
                if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)throw new InvalidOperationException("A real GPU is required.");
                string[] args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-endfieldNativePostCaptureOutput");
                output=Path.GetFullPath(at>=0&&at+1<args.Length?args[at+1]:
                    "TestResults/NativePostInput/"+DateTime.UtcNow.ToString("yyyyMMddTHHmmssfffZ"));
                if(Directory.Exists(output)&&Directory.EnumerateFileSystemEntries(output).Any())
                    throw new IOException("Refusing to overwrite frozen linear post input: "+output);
                Directory.CreateDirectory(output);
                ShaderUtil.allowAsyncCompilation=false;
                EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity");camera=Camera.main;
                if(camera==null)throw new InvalidDataException("Saved preview camera missing.");
                foreach(var animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))animator.enabled=false;
                var data=camera.GetUniversalAdditionalCameraData();data.renderPostProcessing=false;
                data.antialiasing=AntialiasingMode.None;data.dithering=false;
                camera.allowHDR=true;camera.allowMSAA=false;
                ticks=0;EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }
        static void Tick()
        {
            try
            {
                if(++ticks==3)
                {
                    var source=Object.FindFirstObjectByType<EndfieldSourceOverviewCamera>();
                    if(source==null)throw new InvalidDataException("Original Overview rest-camera contract missing.");
                    source.Apply(1920f/1080);Capture("source-overview-rest",1920,1080,true,true);
                    foreach(var controls in Object.FindObjectsByType<EndfieldPreviewControls>(FindObjectsSortMode.None))
                        foreach(var renderer in controls.optionalVisorRenderers??Array.Empty<Renderer>())if(renderer!=null)renderer.enabled=false;
                    EndfieldMenuStage.ConfigureSourceCamera(camera,EndfieldMenuStage.CameraPreset.ActiveClosePortrait);
                    camera.aspect=1;Capture("portrait-without-visor",1000,1000,false,false);
                    Finish(null);return;
                }
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }
        static void Capture(string name,int width,int height,bool source,bool visor)
        {
            foreach(var frame in Object.FindObjectsByType<EndfieldHeadBasis>(FindObjectsSortMode.None))frame.Apply();
            foreach(var frame in Object.FindObjectsByType<EndfieldSkinReferenceFrame>(FindObjectsSortMode.None))frame.Apply();
            foreach(var frame in Object.FindObjectsByType<EndfieldHairReferenceFrame>(FindObjectsSortMode.None))frame.Apply();
            foreach(var publisher in Object.FindObjectsByType<EndfieldIlluminationPublisher>(FindObjectsSortMode.None))publisher.Apply(camera);
            foreach(var publisher in Object.FindObjectsByType<EndfieldPunctualPublisher>(FindObjectsSortMode.None))publisher.Apply(camera);
            var row=new Input{name=name,width=width,height=height,sourceOverviewRest=source,visorVisible=visor,
                urpPostProcessing=camera.GetUniversalAdditionalCameraData().renderPostProcessing,
                cameraPosition=camera.transform.position,cameraRotation=camera.transform.rotation,verticalFov=camera.fieldOfView};
            report.inputs.Add(row);
            var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear){antiAliasing=1};target.Create();
            var readback=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);var previous=RenderTexture.active;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=target});
                RenderTexture.active=target;readback.ReadPixels(new Rect(0,0,width,height),0,0);readback.Apply();
                var pixels=readback.GetPixels();row.nonfiniteComponents=pixels.Sum(c=>(float.IsFinite(c.r)?0:1)+(float.IsFinite(c.g)?0:1)+(float.IsFinite(c.b)?0:1)+(float.IsFinite(c.a)?0:1));
                if(row.nonfiniteComponents!=0)throw new InvalidDataException("Nonfinite ungraded material input: "+name);
                byte[] raw=readback.GetRawTextureData<byte>().ToArray();row.path=Path.Combine(output,name+".rgba32f");File.WriteAllBytes(row.path,raw);
                using(var sha=SHA256.Create())row.sha256=BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","");
                File.WriteAllBytes(Path.Combine(output,name+".exr"),readback.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat));
                var png=new Texture2D(width,height,TextureFormat.RGB24,false,true);
                try{png.SetPixels(pixels.Select(c=>c.gamma).ToArray());png.Apply();File.WriteAllBytes(Path.Combine(output,name+"-ungraded-display.png"),png.EncodeToPNG());}
                finally{Object.DestroyImmediate(png);}
            }
            finally{RenderTexture.active=previous;target.Release();Object.DestroyImmediate(target);Object.DestroyImmediate(readback);}
        }
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;report.error=error?.ToString()??"";report.completedUtc=DateTime.UtcNow.ToString("O");
            report.passed=error==null&&report.inputs.Count==2&&report.inputs.All(r=>!r.urpPostProcessing&&r.nonfiniteComponents==0&&!string.IsNullOrEmpty(r.sha256));
            if(output!=null)File.WriteAllText(Path.Combine(output,"linear-inputs.json"),JsonUtility.ToJson(report,true));
            if(error!=null)Debug.LogException(error);else Debug.Log("ENDFIELD_NATIVE_POST_INPUT "+(report.passed?"PASS ":"FAIL ")+output);
            if(Application.isBatchMode)EditorApplication.Exit(report.passed?0:1);
        }
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    // Controlled URP adapter comparison; no native screen-shadow claim or asset save.
    public static class EndfieldShadowAdapterCapture
    {
        static UniversalRenderPipelineAsset original,study;
        static RenderPipelineAsset quality;
        static Camera camera;
        static Light key;
        static int tick;
        static string output;
        static readonly List<string> evidence=new List<string>();
        public static void Run()
        {
            try
            {
                output=Path.GetFullPath("TestResults/ShadowAdapter");Directory.CreateDirectory(output);evidence.Clear();
                ShaderUtil.allowAsyncCompilation=false;
                EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity");
                camera=Camera.main;key=Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Single(l=>l.type==LightType.Directional);
                if(camera==null)throw new InvalidOperationException("Preview camera missing.");
                EndfieldMenuStage.ConfigureSourceCamera(camera,EndfieldMenuStage.CameraPreset.ActiveClosePortrait);
                original=GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;quality=QualitySettings.renderPipeline;
                if(original==null)throw new InvalidOperationException("Preview URP asset missing.");
                study=Object.Instantiate(original);study.name="Temporary URP shadow adapter diagnostic";
                GraphicsSettings.defaultRenderPipeline=study;QualitySettings.renderPipeline=study;
                foreach(var animator in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None))animator.enabled=false;
                evidence.Add("URP adapter only; identical saved pose/material/light/camera. No scene or pipeline asset is saved. Native screen R/G remains unresolved.");
                Configure(2048,false);tick=0;EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }
        static void Configure(int resolution,bool soft)
        {
            study.mainLightShadowmapResolution=resolution;
            var so=new SerializedObject(study);var property=so.FindProperty("m_SoftShadowsSupported");
            if(property==null)throw new InvalidOperationException("URP soft-shadow setting missing.");
            property.boolValue=soft;
            var shadowQuality=so.FindProperty("m_SoftShadowQuality");
            if(shadowQuality==null)throw new InvalidOperationException("URP soft-shadow quality setting missing.");
            shadowQuality.intValue=(int)SoftShadowQuality.High;so.ApplyModifiedPropertiesWithoutUndo();
            key.shadows=LightShadows.Soft;
            evidence.Add("resolution="+resolution+" softSupport="+study.supportsSoftShadows+" quality=High distance="+study.shadowDistance+" lightBias="+key.shadowBias+" normalBias="+key.shadowNormalBias);
        }
        static void Tick()
        {
            try
            {
                tick++;
                if(tick==3){Capture("01-2048-hard");Configure(2048,true);}
                if(tick==6){Capture("02-2048-soft-high");Configure(4096,true);}
                if(tick==9){Capture("03-4096-soft-high");Configure(8192,true);}
                if(tick==12){Capture("04-8192-soft-high");study.shadowDistance=4.5f;Configure(4096,true);}
                if(tick==15){Capture("05-4096-soft-high-distance4_5");Finish(null);return;}
                EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }
        static void Capture(string name)
        {
            foreach(var frame in Object.FindObjectsByType<EndfieldSkinReferenceFrame>(FindObjectsSortMode.None))frame.Apply();
            foreach(var frame in Object.FindObjectsByType<EndfieldHairReferenceFrame>(FindObjectsSortMode.None))frame.Apply();
            foreach(var publisher in Object.FindObjectsByType<EndfieldIlluminationPublisher>(FindObjectsSortMode.None))publisher.Apply(camera);
            var rt=new RenderTexture(1000,1000,24,RenderTextureFormat.ARGBHalf){antiAliasing=4};rt.Create();
            RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});
            var previous=RenderTexture.active;RenderTexture.active=rt;
            var read=new Texture2D(1000,1000,TextureFormat.RGBAFloat,false,true);
            read.ReadPixels(new Rect(0,0,1000,1000),0,0);read.Apply();RenderTexture.active=previous;
            var colors=read.GetPixels();
            for(int i=0;i<colors.Length;i++)
            {
                var color=colors[i];if(float.IsNaN(color.r)||float.IsInfinity(color.r)||float.IsNaN(color.g)||float.IsInfinity(color.g)||float.IsNaN(color.b)||float.IsInfinity(color.b))throw new InvalidDataException("Nonfinite shadow diagnostic.");
                colors[i]=color.gamma;
            }
            var png=new Texture2D(1000,1000,TextureFormat.RGB24,false);png.SetPixels(colors);png.Apply();
            File.WriteAllBytes(Path.Combine(output,name+".png"),png.EncodeToPNG());
            Object.DestroyImmediate(read);Object.DestroyImmediate(png);rt.Release();Object.DestroyImmediate(rt);
            evidence.Add(name+": one render request, finite float readback; image inspection required.");
        }
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;GraphicsSettings.defaultRenderPipeline=original;QualitySettings.renderPipeline=quality;
            if(study!=null)Object.DestroyImmediate(study);
            if(output!=null)File.WriteAllText(Path.Combine(output,"comparison.txt"),string.Join("\n",evidence)+"\n"+(error?.ToString()??"CAPTURE COMPLETE; not a parity pass."));
            if(error!=null)Debug.LogException(error);else Debug.Log("ENDFIELD_SHADOW_ADAPTER_CAPTURE COMPLETE "+output);
            if(Application.isBatchMode)EditorApplication.Exit(error==null?0:1);
        }
    }
}

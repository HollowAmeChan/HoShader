using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace HoShader.ZMD.Tests
{
    public static class EndfieldSurfacePreviewReloadChecks
    {
        const string Scene="Assets/EndfieldPreview/EndministratorPreview.unity";
        [Serializable] sealed class Report
        {
            public string schema="endfield-surface-preview-reload-v1",startedUtc,completedUtc,output,error,sceneBefore,sceneAfter,poseBefore,poseAfter,cameraBefore,cameraAfter,beforeRawSha256,afterRawSha256;
            public bool passed,filesUnchanged;public int submitRequests,nonfiniteComponents;public float maximumImageError;
            public List<string> checks=new List<string>();
            public string boundary="Saved shadow-free surface preview. Temporary persistent Neutral is not original post. Exact two-request comparison verifies this saved pose/camera reload only, not original-game image parity.";
        }
        static Report report;static int phase,ticks;static Color[] before;static Dictionary<string,string> inputHashes;
        static string Hash(byte[] b){using(var s=SHA256.Create())return BitConverter.ToString(s.ComputeHash(b)).Replace("-","");}
        static string HashFile(string p)=>Hash(File.ReadAllBytes(p));
        static void Check(bool ok,string text){if(!ok)throw new InvalidOperationException(text);report.checks.Add(text);}
        public static void Run()
        {
            try
            {
                string[] args=Environment.GetCommandLineArgs();int at=Array.IndexOf(args,"-endfieldSurfaceReloadOutput");
                if(at<0||at+1>=args.Length)throw new ArgumentException("Supply -endfieldSurfaceReloadOutput.");
                string output=Path.GetFullPath(args[at+1]);if(Directory.Exists(output))throw new IOException("Preserve historical output: "+output);
                Directory.CreateDirectory(output);report=new Report{output=output,startedUtc=DateTime.UtcNow.ToString("O")};
                EditorSceneManager.OpenScene(Scene);Check(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"saved scene initially clean");
                EndfieldPreviewControlChecks.Verify(report.output);
                Check(true,"runtime Start and visor toggles keep unsupported shadow overlays disabled");
                EndfieldHairTMaterialChecks.Verify(report.output);
                Check(true,"independent saved HairT material/state/texture checks passed without source edits");
                inputHashes=Directory.GetFiles("Assets/EndfieldPreview","*",SearchOption.AllDirectories).ToDictionary(p=>p,HashFile);
                report.sceneBefore=HashFile(Scene);Validate();
                phase=0;ticks=0;EditorApplication.update+=Tick;EditorApplication.QueuePlayerLoopUpdate();
            }
            catch(Exception e){Finish(e);}
        }
        static void Validate()
        {
            var scene=UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var roots=scene.GetRootGameObjects();
            var renderers=roots.SelectMany(g=>g.GetComponentsInChildren<Renderer>(true)).ToArray();
            Check(renderers.Length>10&&renderers.All(r=>r.shadowCastingMode==ShadowCastingMode.Off),"all scene renderer cast modes off");
            Check(roots.SelectMany(g=>g.GetComponentsInChildren<Light>(true)).All(l=>l.shadows==LightShadows.None),"all scene light shadows off");
            var urp=GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            Check(urp!=null&&!urp.supportsMainLightShadows&&!urp.supportsAdditionalLightShadows,"pipeline main/additional shadows disabled");
            var data=new SerializedObject(urp).FindProperty("m_RendererDataList");
            for(int i=0;i<data.arraySize;i++){var renderer=data.GetArrayElementAtIndex(i).objectReferenceValue as UniversalRendererData;Check(renderer!=null&&renderer.rendererFeatures.Count==0,"renderer has zero custom features");}
            var volume=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/EndfieldPreview/StudioVolume.asset");
            Check(volume!=null&&volume.components.Count==1&&volume.components.All(c=>c!=null),"volume has one real persisted component");
            Check(volume.components[0] is Tonemapping tone&&tone.mode.value==TonemappingMode.Neutral&&AssetDatabase.GetAssetPath(tone)==AssetDatabase.GetAssetPath(volume),"Neutral component is a persistent subasset");
            Check(!volume.components.Any(c=>c is ColorAdjustments||c is Bloom),"no unverified grading or custom Bloom");
            var pubs=roots.SelectMany(g=>g.GetComponentsInChildren<EndfieldIlluminationPublisher>(true)).ToArray();Check(pubs.Length==1,"one actor illumination publisher");
            foreach(var pub in pubs)
            {
                Check(pub.profile!=null&&pub.profile.CanPublish(out _)&&pub.profile.nativeSurfaceMipBiasEnabled&&pub.profile.nativeSurfaceMipBias==-1&&!string.IsNullOrWhiteSpace(pub.profile.nativeSurfaceMipBiasEvidence),"saved captured surface bias is valid -1");
                pub.Apply(Camera.main);var block=new MaterialPropertyBlock();
                foreach(var target in pub.targetRenderers)
                {
                    target.GetPropertyBlock(block);Check(block.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==new Vector4(1,-1,0,0),target.name+" renderer sampling published");
                    for(int i=0;i<target.sharedMaterials.Length;i++){target.GetPropertyBlock(block,i);if(!block.isEmpty)Check(block.GetVector(EndfieldExternalInputs.NativeSurfaceSampling)==new Vector4(1,-1,0,0),target.name+" existing index sampling published");}
                }
            }
        }
        static string Pose()
        {
            var builder=new StringBuilder();
            foreach(var t in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true)))
            {builder.Append(t.name).Append('|');foreach(float v in new[]{t.localPosition.x,t.localPosition.y,t.localPosition.z,t.localRotation.x,t.localRotation.y,t.localRotation.z,t.localRotation.w,t.localScale.x,t.localScale.y,t.localScale.z})builder.Append(v.ToString("R",CultureInfo.InvariantCulture)).Append(',');}
            return Hash(Encoding.UTF8.GetBytes(builder.ToString()));
        }
        static string CameraHash(Camera c)=>Hash(Encoding.UTF8.GetBytes(string.Join(",",Enumerable.Range(0,16).Select(i=>c.worldToCameraMatrix[i].ToString("R",CultureInfo.InvariantCulture)))+"/"+string.Join(",",Enumerable.Range(0,16).Select(i=>c.projectionMatrix[i].ToString("R",CultureInfo.InvariantCulture)))));
        static void Tick()
        {
            try
            {
                if(++ticks<3){EditorApplication.QueuePlayerLoopUpdate();return;}
                var camera=Camera.main;Check(camera!=null,"saved main camera exists");
                string pose=Pose(),cameraHash=CameraHash(camera);Color[] pixels=Capture(camera,phase==0?"before-reload":"after-reload");
                if(phase==0)
                {
                    before=pixels;report.poseBefore=pose;report.cameraBefore=cameraHash;
                    EditorSceneManager.OpenScene(Scene);Validate();phase=1;ticks=0;EditorApplication.QueuePlayerLoopUpdate();return;
                }
                report.poseAfter=pose;report.cameraAfter=cameraHash;Check(report.poseBefore==pose&&report.cameraBefore==cameraHash,"pose and camera matrices identical after reopen");
                for(int i=0;i<pixels.Length;i++)for(int c=0;c<4;c++)report.maximumImageError=Mathf.Max(report.maximumImageError,Mathf.Abs(pixels[i][c]-before[i][c]));
                Check(report.maximumImageError<=1e-6f,"saved scene renders identically after reopen");
                var actor=Object.FindFirstObjectByType<EndfieldIlluminationPublisher>();
                EndfieldStaticMeshTangentSnapshot.Export(actor.gameObject,report.output);
                Check(!UnityEngine.SceneManagement.SceneManager.GetActiveScene().isDirty,"read-only reload left scene clean");Finish(null);
            }
            catch(Exception e){Finish(e);}
        }
        static Color[] Capture(Camera camera,string name)
        {
            const int width=1280,height=960;var rt=new RenderTexture(width,height,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);rt.Create();
            var read=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);var previous=RenderTexture.active;Texture2D png=null;
            try
            {
                RenderPipeline.SubmitRenderRequest(camera,new UniversalRenderPipeline.SingleCameraRequest{destination=rt});report.submitRequests++;
                RenderTexture.active=rt;read.ReadPixels(new Rect(0,0,width,height),0,0);read.Apply();var pixels=read.GetPixels();
                string raw=Path.Combine(report.output,name+".rgba32f");using(var writer=new BinaryWriter(File.Create(raw)))foreach(var color in pixels)for(int c=0;c<4;c++){float v=color[c];if(float.IsNaN(v)||float.IsInfinity(v))report.nonfiniteComponents++;writer.Write(v);}
                if(phase==0)report.beforeRawSha256=HashFile(raw);else report.afterRawSha256=HashFile(raw);
                Check(report.nonfiniteComponents==0,"rendered components finite");
                png=new Texture2D(width,height,TextureFormat.RGB24,false);png.SetPixels(pixels.Select(c=>c.gamma).ToArray());png.Apply();File.WriteAllBytes(Path.Combine(report.output,name+".png"),png.EncodeToPNG());return pixels;
            }
            finally{RenderTexture.active=previous;Object.DestroyImmediate(read);if(png!=null)Object.DestroyImmediate(png);rt.Release();Object.DestroyImmediate(rt);}
        }
        static void Finish(Exception error)
        {
            EditorApplication.update-=Tick;
            if(report!=null)
            {
                report.error=error?.ToString()??"";report.sceneAfter=File.Exists(Scene)?HashFile(Scene):"missing";
                report.filesUnchanged=inputHashes!=null&&inputHashes.All(x=>File.Exists(x.Key)&&HashFile(x.Key)==x.Value);
                report.passed=error==null&&report.filesUnchanged&&report.nonfiniteComponents==0&&report.submitRequests==2;
                report.completedUtc=DateTime.UtcNow.ToString("O");File.WriteAllText(Path.Combine(report.output,"surface-preview-reload.json"),JsonUtility.ToJson(report,true));
            }
            if(error!=null)Debug.LogException(error);bool passed=report!=null&&report.passed;Debug.Log("ENDFIELD_SURFACE_RELOAD passed="+passed);
            if(Application.isBatchMode)EditorApplication.Exit(passed?0:1);
        }
    }
}

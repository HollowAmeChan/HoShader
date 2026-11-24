using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Reflection;
using HoShader.ZMDURP.Universal;
using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>Runs in the caller's loaded canonical scene. No scene loading,
    /// saving, installation, editor exit, or material modification.</summary>
    public static class EndfieldOutlineProducerSceneChecks
    {
        const int Width=960, Height=720;
        const string Character="chr_0025_ardelia";
        const string Output="TestResults/ArdeliaFurSource/OutlineNormalInputs";
        const string ProbeName="Hidden/HoShader/Endfield/Tests/NativePreGBMatrixProbe";
        static readonly string[] Labels={"native-normal-r10","native-coverage-r8","native-selected-depth-r32","geometric-normal-r10","geometric-depth-r32"};

        [Serializable] sealed class BufferRow
        { public string label,sha256; public int bytes,coveredPixels,nonzeroWords; }
        [Serializable] sealed class RenderRow
        {
            public string name,status,png; public int camera,frame,sourceDraws,mappedDraws;
            public bool probe; public List<BufferRow> buffers=new List<BufferRow>();
        }
        [Serializable] sealed class Comparison
        {
            public string name; public float maxHDR,maxAlpha;
            public int changedHDRPixels,changedNativeWords,changedCoverageBytes,changedNativeDepthWords,changedGeometryWords,changedGeometryDepthWords;
        }
        [Serializable] sealed class ProbeRow
        {
            public string name,origin,actualUnityProjectionConvention;
            public int camera,frame,subject,width,height,normalTexture,coverageTexture;
            public bool targetFlipped;
            public Vector3 carrierWS,cpuSourceClipXYW;
            public Vector2 cpuUV,cpuPixel;
            public float ownedVPMaxError,viewMaxError,actualVPProductMaxError,ownedVsClipMaxError,sourceClipMaxError,uvMaxError;
            public float unityProjectionVsOwnedMaxError;
            public float[] cpuProjection,cpuView,cpuOwnedVP;
            public Vector4[] sameProducerGPU;
        }
        [Serializable] sealed class Report
        {
            public string schema="endfield-outline-producer-same-pass-scene-v1";
            public string scope="Loaded sole canonical Viewer; eight fixed-time Ardelia hair-closeup renders. A non-writing ColorMask0/ZWriteOff/StencilKeep diagnostic executes after the actual ten NativePreGB draws, before owned input reset. Checks frozen producer Frame against GPU owned VP/UNITY P/VP/View, exact owner/grid/no-TAA and actual owned-VS clip/source-order projected pixel; five raw buffers and full HDR/alpha must repeat when adding/removing the diagnostic. Matrices are observed in the producer, never stale post-render globals. This does not validate source camera/animation/environment pixels, opaque Outline consumer/raster/stencil, native product disable, or a source RG framebuffer. UNITY matrices are reported separately from the dedicated owned-VP producer VS.";
            public string restoration="Typed camera/viewer/actor controls snapshots; no EditorJsonUtility, SaveScene, SaveAssets or scene installation. Existing dirty state is neither assumed clean nor saved.";
            public string utc,unity,graphicsApi,error;
            public bool passed; public int renders,gpuProbeDraws;
            public List<RenderRow> rows=new List<RenderRow>();
            public List<Comparison> comparisons=new List<Comparison>();
            public List<ProbeRow> probes=new List<ProbeRow>();
        }
        sealed class Capture
        { public Color[] hdr; public Dictionary<string,byte[]> buffers=new Dictionary<string,byte[]>(); }

        public static void RunLoaded()=>RunLoadedViewer(Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include));

        public static void RunLoadedViewer(EndfieldViewerController viewer)
        {
            var report=new Report{utc=DateTime.UtcNow.ToString("o"),unity=Application.unityVersion,graphicsApi=SystemInfo.graphicsDeviceType.ToString()};
            bool oldAsync=ShaderUtil.allowAsyncCompilation;
            ViewerState state=null; Material probe=null; RenderTexture target=null;
            try
            {
                Need(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Direct3D11&&SystemInfo.supportsAsyncGPUReadback,"Requires the original D3D11 Viewer and raw GPU readback.");
                Need(viewer!=null&&viewer.characters!=null,"Loaded canonical Viewer missing.");
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==Character);
                Need(index>=0&&viewer.characters[index].IsAvailable,"Loaded Ardelia actor unavailable.");
                state=new ViewerState(viewer);
                Directory.CreateDirectory(Output); ShaderUtil.allowAsyncCompilation=false;
                Shader shader=Shader.Find(ProbeName); Need(shader!=null,"Stage the existing NativePreGBMatrixProbe shader before RunLoaded.");
                probe=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                ShaderUtil.CompilePass(probe,0,true); CheckShaders(shader);
                if(viewer.selectedCharacter!=index)Need(viewer.SelectCharacter(index),"Cannot select the saved Ardelia actor.");
                viewer.SetPaused(true);viewer.SetInterfaceVisible(false);
                if(viewer.document!=null)viewer.document.enabled=false;
                var actor=viewer.Character; actor.controls.showControls=false;
                Camera camera=actor.controls.previewCamera;
                var native=camera.GetComponent<EndfieldNativePreGB>();
                Need(native!=null&&native.isActiveAndEnabled&&native.subject!=null&&native.bindings?.Length==10,"The saved camera must already own the ten-draw native PreGB; this check never installs it.");
                Need(native.subject.IsChildOf(actor.root.transform)||native.subject==actor.root.transform,"Native producer subject belongs to another actor.");
                Need(!camera.orthographic,"The saved Ardelia closeup requires perspective.");
                var additional=camera.GetUniversalAdditionalCameraData();
                Need(additional.antialiasing!=UnityEngine.Rendering.Universal.AntialiasingMode.TemporalAntiAliasing,"Temporal jitter is outside this producer contract.");
                var hair=actor.root.GetComponentsInChildren<SkinnedMeshRenderer>(true).Single(x=>x.name=="S_actor_ardelia_hair_01_lod0");
                Need(hair.enabled&&hair.gameObject.activeInHierarchy,"Source hair renderer hidden.");
                Vector3 front=Vector3.ProjectOnPlane(camera.transform.position-actor.root.transform.position,Vector3.up);
                Need(front.sqrMagnitude>1e-8f,"Saved camera cannot define a frontal closeup."); front.Normalize();
                Vector3 center=hair.bounds.center;
                camera.fieldOfView=30;camera.aspect=Width/(float)Height;
                camera.transform.SetPositionAndRotation(center+front*1.2f,Quaternion.LookRotation(-front,Vector3.up));
                // Off-center in both axes keeps the floor test away from the
                // exact pixel boundary of a camera-centered point.
                Vector3 carrier=center+camera.transform.right*.0317f+camera.transform.up*.0239f;
                target=new RenderTexture(Width,Height,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
                    {name="Transient sole-scene producer proof",antiAliasing=1,hideFlags=HideFlags.HideAndDontSave};
                Need(target.Create(),"HDR proof target allocation failed.");camera.targetTexture=target;

                Render("initialization-warm",false,false);
                var warmed=Render("stabilization-warm",false,false);
                var baseline=Render("source-baseline-no-probe",false,true);
                NeedHDRSame("precontrol fixed-time stability",warmed,baseline);
                var observed=Render("source-same-pass-probe",true,true);
                NeedAllSame("probe has no material/coverage/depth/HDR writes",baseline,observed);
                var repeated=Render("source-same-pass-probe-repeat",true,true);
                NeedAllSame("same-pass probe repeat",baseline,repeated);
                var without=Render("source-probe-removed",false,true);
                NeedAllSame("probe removed",baseline,without);
                var restored=Render("source-same-pass-probe-restored",true,true);
                NeedAllSame("probe restored",baseline,restored);
                var final=Render("source-final-no-probe",false,true);
                NeedAllSame("final original producer",baseline,final);
                Need(report.renders==8&&report.gpuProbeDraws==3,"The frozen eight-render/three same-producer diagnostic sequence changed.");
                report.passed=true;
                Debug.Log("ZMD_OUTLINE_PRODUCER_SCENE_PASS renders="+report.renders+" gpuProbeDraws="+report.gpuProbeDraws);

                Capture Render(string name,bool observe,bool raw)
                {
                    int expectedFrame=Time.frameCount;
                    var replies=new Dictionary<string,EndfieldNativePreGB.Readback>();
                    var errors=new List<string>(); EndfieldNativePreGB.MatrixProbeReadback matrix=null;
                    if(raw)native.RequestReadback(value=>
                    {
                        if(value==null){errors.Add("Null raw reply");return;}
                        if(!string.IsNullOrEmpty(value.error)){errors.Add(value.error);return;}
                        if(value.camera!=camera.GetInstanceID()||value.frame!=expectedFrame||value.width!=Width||value.height!=Height){errors.Add("Raw reply owner/frame/grid mismatch");return;}
                        if(!Labels.Contains(value.label)||replies.ContainsKey(value.label)){errors.Add("Missing/duplicate/unexpected raw label "+value.label);return;}
                        replies.Add(value.label,value);
                    });
                    if(observe)native.RequestMatrixProbe(probe,carrier,value=>matrix=value);
                    var row=new RenderRow{name=name,probe=observe,camera=camera.GetInstanceID(),frame=expectedFrame};report.rows.Add(row);
                    camera.Render();report.renders++;CheckShaders(shader,Shader.Find("HoShader/Endfield/URP/Character"));
                    AsyncGPUReadback.WaitAllRequests();
                    Need(native.LastExecutedCameraInstanceId==camera.GetInstanceID()&&native.LastExecutedFrame==expectedFrame,"Producer did not execute for this camera/frame: "+native.LastStatus);
                    row.status=native.LastStatus;row.sourceDraws=native.LastExecutedDrawCount;row.mappedDraws=native.LastMappedNormalDrawCount;
                    Need(row.sourceDraws==10&&row.mappedDraws==10,"The saved all-ten mapped normal producer changed scope.");
                    var capture=new Capture{hdr=ReadHDR(target)};
                    Need(errors.Count==0,string.Join("; ",errors));
                    if(raw)
                    {
                        Need(replies.Count==5,"Expected five actual raw attachments; received "+replies.Count+"; status="+native.LastStatus);
                        foreach(string label in Labels)
                        {
                            byte[] data=replies[label].data;
                            Need(data!=null&&data.Length==Width*Height*(label=="native-coverage-r8"?1:4),"Raw attachment stride mismatch: "+label);
                            capture.buffers.Add(label,data);
                            var summary=new BufferRow{label=label,bytes=data.Length,sha256=Hash(data)};
                            if(label=="native-coverage-r8")
                            {
                                Need(data.All(x=>x==0||x==255),"Native coverage must remain exact zero/one.");
                                summary.coveredPixels=data.Count(x=>x==255);Need(summary.coveredPixels>100,"No visible real native material normals.");
                            }
                            else
                            {
                                for(int i=0;i<data.Length;i+=4)if(data[i]!=0||data[i+1]!=0||data[i+2]!=0||data[i+3]!=0)summary.nonzeroWords++;
                                if(label.EndsWith("depth-r32",StringComparison.Ordinal))
                                {
                                    var values=new float[Width*Height];Buffer.BlockCopy(data,0,values,0,data.Length);
                                    Need(values.All(x=>float.IsFinite(x)&&x>=0&&x<=1),"Nonfinite/out-of-range raw depth: "+label);
                                }
                            }
                            row.buffers.Add(summary);
                        }
                    }
                    if(observe)
                    {
                        Need(matrix!=null,"The producer did not execute its same-pass matrix observation: "+native.LastStatus);
                        Need(string.IsNullOrEmpty(matrix.error),matrix.error);
                        ValidateProbe(name,matrix,native,camera,carrier,expectedFrame,report);
                        report.gpuProbeDraws++;
                    }
                    if(name=="source-baseline-no-probe")
                    {row.png=Path.Combine(Output,"producer-hair-closeup.png");WritePng(row.png,capture.hdr);}
                    return capture;
                }
                void NeedHDRSame(string name,Capture a,Capture b)
                {
                    var c=Compare(name,a,b);Need(c.maxHDR==0&&c.maxAlpha==0,name+" changed HDR/alpha: "+c.maxHDR.ToString("R")+"/"+c.maxAlpha.ToString("R"));
                }
                void NeedAllSame(string name,Capture a,Capture b)
                {
                    var c=Compare(name,a,b);
                    Need(c.maxHDR==0&&c.maxAlpha==0&&c.changedNativeWords==0&&c.changedCoverageBytes==0&&c.changedNativeDepthWords==0&&c.changedGeometryWords==0&&c.changedGeometryDepthWords==0,
                        name+" failed exact five-buffer/HDR restoration.");
                }
                Comparison Compare(string name,Capture a,Capture b)
                {
                    var c=new Comparison{name=name};report.comparisons.Add(c);
                    for(int p=0;p<a.hdr.Length;p++)
                    {
                        var d=a.hdr[p]-b.hdr[p];float delta=Mathf.Max(Mathf.Abs(d.r),Mathf.Abs(d.g),Mathf.Abs(d.b));
                        c.maxHDR=Mathf.Max(c.maxHDR,delta);c.maxAlpha=Mathf.Max(c.maxAlpha,Mathf.Abs(d.a));if(delta!=0)c.changedHDRPixels++;
                    }
                    if(a.buffers.Count==5&&b.buffers.Count==5)
                    {
                        c.changedNativeWords=Changed(a.buffers[Labels[0]],b.buffers[Labels[0]],4);
                        c.changedCoverageBytes=Changed(a.buffers[Labels[1]],b.buffers[Labels[1]],1);
                        c.changedNativeDepthWords=Changed(a.buffers[Labels[2]],b.buffers[Labels[2]],4);
                        c.changedGeometryWords=Changed(a.buffers[Labels[3]],b.buffers[Labels[3]],4);
                        c.changedGeometryDepthWords=Changed(a.buffers[Labels[4]],b.buffers[Labels[4]],4);
                    }
                    return c;
                }
            }
            catch(Exception error){report.error=error.ToString();throw;}
            finally
            {
                // Restore before releasing the temporary render target.
                state?.Restore();
                if(target!=null){target.Release();Object.DestroyImmediate(target);}
                if(probe!=null)Object.DestroyImmediate(probe);
                ShaderUtil.allowAsyncCompilation=oldAsync;
                Directory.CreateDirectory(Output);File.WriteAllText(Path.Combine(Output,"producer-scene-gpu.json"),JsonConvert.SerializeObject(report,Formatting.Indented,new JsonSerializerSettings{ContractResolver=new PublicFieldsOnly()}));
            }
        }

        static void ValidateProbe(string name,EndfieldNativePreGB.MatrixProbeReadback result,EndfieldNativePreGB native,
            Camera camera,Vector3 carrier,int expectedFrame,Report report)
        {
            var f=result.frame;var live=native.LastMaterialNormalFrame;Vector4[] q=result.values;
            Need(q?.Length==24&&q.All(Finite),"Same-producer UAV did not supply 24 finite float4 values.");
            Need(f.IsValid&&f.CameraId==camera.GetInstanceID()&&f.FrameIndex==expectedFrame&&f.SubjectId==native.subject.GetInstanceID(),"Frozen producer Frame owner does not match the actual current camera/frame/Transform subject.");
            Need(f.Width==Width&&f.Height==Height&&f.NormalTextureId!=0&&f.CoverageTextureId!=0&&f.NormalTextureId!=f.CoverageTextureId,"Frozen Frame has invalid grid/attachment identities.");
            Need(live.IsValid&&live.CameraId==f.CameraId&&live.FrameIndex==f.FrameIndex&&live.SubjectId==f.SubjectId&&live.NormalTextureId==f.NormalTextureId&&live.CoverageTextureId==f.CoverageTextureId&&MatrixError(live.RasterVP,f.RasterVP)==0,"Readback Frame differs from the producer's execution publication.");
            Need(q[0].Equals(new Vector4(1,1,1,0))&&q[1].Equals(f.ScreenSize)&&q[2].Equals(Vector4.zero),"GPU producer state/grid/no-TAA differs from the owned Frame.");
            Need(q[3].Equals(new Vector4(f.CameraId,f.FrameIndex,f.SubjectId,(float)f.NormalOrigin)),"Same-pass GPU owner differs from the frozen CPU integer owner (diagnostic float transport).");
            bool flip=SystemInfo.graphicsUVStartsAtTop&&f.NormalOrigin==UnityEngine.Rendering.RenderGraphModule.TextureUVOrigin.BottomLeft;
            Need(f.TargetFlipped==flip,"Producer flip was not derived from the native normal attachment origin.");
            var expectedProjection=GL.GetGPUProjectionMatrix(camera.projectionMatrix,flip);
            Need(MatrixError(f.RasterProjection,expectedProjection)<=1e-6f,"Owned producer projection differs from CPU projection converted for its own attachment origin.");
            Need(MatrixError(f.RasterView,camera.worldToCameraMatrix)<=1e-6f,"Owned producer view differs from the actual camera view.");
            Matrix4x4 owned=Rows(q,4),actualP=Rows(q,8),actualVP=Rows(q,12),actualV=Rows(q,16);
            var row=new ProbeRow{name=name,camera=f.CameraId,frame=f.FrameIndex,subject=f.SubjectId,width=f.Width,height=f.Height,
                normalTexture=f.NormalTextureId,coverageTexture=f.CoverageTextureId,origin=f.NormalOrigin.ToString(),targetFlipped=f.TargetFlipped,
                carrierWS=carrier,sameProducerGPU=q,cpuProjection=Elements(f.RasterProjection),cpuView=Elements(f.RasterView),cpuOwnedVP=Elements(f.RasterVP)};
            report.probes.Add(row);
            row.ownedVPMaxError=MatrixError(owned,f.RasterVP);row.viewMaxError=MatrixError(actualV,f.RasterView);
            row.actualVPProductMaxError=MatrixError(actualVP,actualP*actualV);row.unityProjectionVsOwnedMaxError=MatrixError(actualP,f.RasterProjection);
            Need(row.ownedVPMaxError==0&&row.viewMaxError<=1e-6f&&row.actualVPProductMaxError<=2e-5f,"Same-producer owned VP/actual UNITY view/actual P*V was not transmitted consistently.");
            float unflippedError=MatrixError(actualP,GL.GetGPUProjectionMatrix(camera.projectionMatrix,false));
            float flippedError=MatrixError(actualP,GL.GetGPUProjectionMatrix(camera.projectionMatrix,true));
            row.actualUnityProjectionConvention=unflippedError<=1e-6f?"GL GPU projection flip=false":flippedError<=1e-6f?"GL GPU projection flip=true":"different (reported, not used by owned producer VS)";
            // UNITY P/VP may retain a different target convention. The dedicated
            // producer VS uses the explicitly bound owned matrix observed above.
            Vector4 clip=f.RasterVP*new Vector4(carrier.x,carrier.y,carrier.z,1);
            row.ownedVsClipMaxError=VectorError(q[22],clip);Need(row.ownedVsClipMaxError<=3e-5f,"Actual owned VS helper clip differs from Frame VP.");
            Vector3 sourceClip=SourceClip(carrier,f.RasterVP);row.cpuSourceClipXYW=sourceClip;
            row.sourceClipMaxError=Mathf.Max(Mathf.Abs(q[20].x-sourceClip.x),Mathf.Abs(q[20].y-sourceClip.y),Mathf.Abs(q[20].z-sourceClip.z));
            Need(row.sourceClipMaxError<=3e-5f&&sourceClip.z>0,"Source-order PS carrier projection differs from the frozen Frame.");
            var uv=new Vector2(Mad(sourceClip.x/sourceClip.z,.5f,.5f),1-Mad(sourceClip.y/sourceClip.z,.5f,.5f));
            row.cpuUV=uv;row.cpuPixel=new Vector2(Mathf.Floor(uv.x*Width),Mathf.Floor(uv.y*Height));
            row.uvMaxError=Mathf.Max(Mathf.Abs(q[21].x-uv.x),Mathf.Abs(q[21].y-uv.y));
            Need(uv.x>0&&uv.x<1&&uv.y>0&&uv.y<1&&row.uvMaxError<=2e-6f,"Projected scene carrier is outside the positive-W native grid or has incorrect UV.");
            Need(q[21].z==row.cpuPixel.x&&q[21].w==row.cpuPixel.y,"Source positive ftou/floor differs from the actual same-pass projected carrier.");
            Need(q[23].Equals(new Vector4(1,1,.5f,.5f)),"Probe did not execute at its requested pixel center or the source/owned VS guards rejected the carrier.");
        }
        static Vector3 SourceClip(Vector3 p,Matrix4x4 m)
        {
            float X(int r){float a=p.y*m[r,1];a=Mad(m[r,0],p.x,a);a=Mad(m[r,2],p.z,a);return a+m[r,3];}
            return new Vector3(X(0),X(1),X(3));
        }
        static float Mad(float x,float y,float z)=>(float)((double)x*y+z);
        static float[] Elements(Matrix4x4 m){var a=new float[16];for(int r=0;r<4;r++)for(int c=0;c<4;c++)a[r*4+c]=m[r,c];return a;}
        static Matrix4x4 Rows(Vector4[] a,int offset){var m=new Matrix4x4();for(int r=0;r<4;r++)m.SetRow(r,a[offset+r]);return m;}
        static float MatrixError(Matrix4x4 a,Matrix4x4 b){float e=0;for(int i=0;i<16;i++)e=Mathf.Max(e,Mathf.Abs(a[i]-b[i]));return e;}
        static float VectorError(Vector4 a,Vector4 b){float e=0;for(int i=0;i<4;i++)e=Mathf.Max(e,Mathf.Abs(a[i]-b[i]));return e;}
        static bool Finite(Vector4 v)=>float.IsFinite(v.x)&&float.IsFinite(v.y)&&float.IsFinite(v.z)&&float.IsFinite(v.w);
        static int Changed(byte[] a,byte[] b,int stride){Need(a.Length==b.Length,"Raw comparison length changed.");int count=0;for(int i=0;i<a.Length;i+=stride){bool d=false;for(int k=0;k<stride;k++)d|=a[i+k]!=b[i+k];if(d)count++;}return count;}
        static string Hash(byte[] value){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(value)).Replace("-","").ToLowerInvariant();}
        static Color[] ReadHDR(RenderTexture target)
        {
            var image=new Texture2D(Width,Height,TextureFormat.RGBAHalf,false,true){hideFlags=HideFlags.HideAndDontSave};var old=RenderTexture.active;
            try{RenderTexture.active=target;image.ReadPixels(new Rect(0,0,Width,Height),0,0);image.Apply(false,false);var p=image.GetPixels();Need(p.All(x=>Finite(x)),"Nonfinite actual scene HDR/alpha.");return p;}
            finally{RenderTexture.active=old;Object.DestroyImmediate(image);}
        }
        static void WritePng(string path,Color[] colors)
        {
            var image=new Texture2D(Width,Height,TextureFormat.RGB24,false,true){hideFlags=HideFlags.HideAndDontSave};
            try{image.SetPixels(colors.Select(c=>(c/(1+Mathf.Max(0,c.maxColorComponent))).gamma).ToArray());image.Apply(false,false);File.WriteAllBytes(path,image.EncodeToPNG());}
            finally{Object.DestroyImmediate(image);}
        }
        static void CheckShaders(params Shader[] shaders)
        {foreach(var shader in shaders){Need(shader!=null,"Required scene/probe shader absent.");var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").Select(x=>x.file+":"+x.line+": "+x.message).ToArray();Need(errors.Length==0,string.Join("\n",errors));}}
        static void Need(bool condition,string message){if(!condition)throw new InvalidDataException(message);}

        sealed class PublicFieldsOnly:DefaultContractResolver
        {
            protected override IList<JsonProperty> CreateProperties(Type type,MemberSerialization memberSerialization)
                =>type.GetFields(BindingFlags.Public|BindingFlags.Instance)
                    .Select(field=>base.CreateProperty(field,MemberSerialization.Fields)).ToList();
        }

        sealed class ViewerState
        {
            readonly EndfieldViewerController viewer;readonly int selected,motion;readonly float time;readonly bool paused,visible,document,viewerLoop;
            readonly ActorState[] actors;
            internal ViewerState(EndfieldViewerController value)
            {
                viewer=value;selected=value.selectedCharacter;motion=value.SelectedMotion;time=value.NormalizedTime;paused=value.Controls!=null&&value.Controls.paused;
                visible=value.interfaceVisible;document=value.document!=null&&value.document.enabled;viewerLoop=value.loop;
                actors=value.characters.Where(x=>x!=null).Select(x=>new ActorState(x)).ToArray();
            }
            internal void Restore()
            {
                if(viewer==null)return;
                if(selected>=0&&selected<viewer.characters.Length&&viewer.characters[selected]?.IsAvailable==true)
                {
                    if(viewer.selectedCharacter!=selected)viewer.SelectCharacter(selected);
                    if(motion>=0&&viewer.SelectedMotion!=motion)viewer.PlayMotion(motion);
                    viewer.Seek(time);viewer.SetPaused(paused);
                }
                viewer.selectedCharacter=selected;viewer.loop=viewerLoop;
                foreach(var actor in actors)actor.Restore();
                viewer.SetInterfaceVisible(visible);if(viewer.document!=null)viewer.document.enabled=document;
            }
        }
        sealed class ActorState
        {
            readonly EndfieldViewerCharacter actor;readonly bool active,enabled,show,external,paused,loop,animatorEnabled;
            readonly int clip;readonly float time,speed;readonly CameraState camera;
            internal ActorState(EndfieldViewerCharacter value)
            {
                actor=value;active=value.root!=null&&value.root.activeSelf;var c=value.controls;
                if(c==null)return;enabled=c.enabled;show=c.showControls;external=c.externalInterface;paused=c.paused;loop=c.loop;clip=c.selectedClip;speed=c.playbackSpeed;
                time=c.UsesDirectTransformPlayback?c.DirectNormalizedTime:c.animator!=null?c.animator.GetCurrentAnimatorStateInfo(0).normalizedTime:0;
                animatorEnabled=c.animator!=null&&c.animator.enabled;if(c.previewCamera!=null)camera=new CameraState(c.previewCamera);
            }
            internal void Restore()
            {
                var c=actor.controls;if(c!=null)
                {
                    if(c.selectedClip!=clip)c.PlayClip(clip);c.Scrub(time);
                    c.paused=paused;c.loop=loop;c.playbackSpeed=speed;c.showControls=show;c.externalInterface=external;c.enabled=enabled;
                    if(c.animator!=null)c.animator.enabled=animatorEnabled;
                }
                if(actor.root!=null)actor.root.SetActive(active);camera?.Restore();
            }
        }
        sealed class CameraState
        {
            readonly Camera camera;readonly Vector3 position;readonly Quaternion rotation;readonly float fov,aspect;readonly bool enabled;readonly RenderTexture target;
            internal CameraState(Camera value){camera=value;position=value.transform.position;rotation=value.transform.rotation;fov=value.fieldOfView;aspect=value.aspect;enabled=value.enabled;target=value.targetTexture;}
            internal void Restore(){if(camera==null)return;camera.targetTexture=target;camera.fieldOfView=fov;camera.aspect=aspect;camera.enabled=enabled;camera.transform.SetPositionAndRotation(position,rotation);}
        }
    }
}

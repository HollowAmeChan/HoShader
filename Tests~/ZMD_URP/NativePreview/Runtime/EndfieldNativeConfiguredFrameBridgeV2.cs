using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using MatrixRow=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.MatrixRow;
using PoseEvidence=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.PoseEvidence;
using CameraEvidence=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.CameraEvidence;
using RendererEvidence=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.RendererEvidence;
using ImportedBindingEvidence=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.ImportedBindingEvidence;
using FrameEvidence=HoShader.ZMDURP.ResearchAnimatedBridgeV1.EndfieldNativeAnimatedFrameBridgeV1.FrameEvidence;
namespace HoShader.ZMDURP.ResearchAnimatedConfiguredBridgeV2
{
    [DefaultExecutionOrder(32000)]
    [DisallowMultipleComponent]
    public sealed class EndfieldNativeConfiguredFrameBridgeV2 : MonoBehaviour
    {
        public Camera fixedCamera;
        public Animator animator;
        public Transform actorRoot;
        public string sourceBindingPath,sourceBindingSha256;
        public Matrix4x4 sourceToPreview=Matrix4x4.identity;
        [Tooltip("Fixed coordinate basis from the locked original actor CB, not a frozen bone pose. Keeps raw Forward/light/shadow globals in their original native world.")]
        public Matrix4x4 nativeWorldFromAuthoredSource=Matrix4x4.identity;
        public Matrix4x4 importedActorRestWorld=Matrix4x4.identity;
        public Matrix4x4 sourceActorRestWorld=Matrix4x4.identity;
        public NativeAnimatedBoneBindingV1[] bindings=new NativeAnimatedBoneBindingV1[0];
        public int paletteCapacityBytes=8413184;
        public bool projectionRenderIntoTexture=true;
        [Tooltip("Explicit clip transport branch only. +1 is ordinary native D3D clip Y; no implicit scene reflection.")]
        public float nativeClipYSign=1;
        public string qualification="SOURCE_ANIMATION_SNAPSHOT_INPUTS_CANDIDATE_NOT_PHYSICAL_VARYING_OR_SCENE_ACCEPTED";
        public NativeAnimatedFramePacketV1 Latest { get; private set; }
        public int targetWidth=2560,targetHeight=1600;
        public NativeAnimatedConfiguredPacketV2 LatestConfigured{get;private set;}
        public string LastFailure { get; private set; }
        public event Action<NativeAnimatedConfiguredPacketV2> FrameReady;
        NativeCapturedCameraConfigurationV2 priorConfiguration;
        NativeBindingContractV2 contract;
        NativeFramePoseV1 priorPose;
        NativeCameraFrameV1 priorCamera;
        NativeImportedFrameSnapshotV1 priorImported;
        int lastFrame=-1;

        void OnEnable()
        {
            ResetHistory();
            RenderPipelineManager.beginCameraRendering+=BeginCamera;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=BeginCamera;ResetHistory();
        }
        public void ResetHistory(){priorPose=null;priorCamera=null;priorImported=null;Latest=null;LatestConfigured=null;priorConfiguration=null;lastFrame=-1;LastFailure=null;contract=null;}
        void RequireBinding()
        {
            if(contract!=null)return;
            if(fixedCamera==null||animator==null||actorRoot==null||bindings==null||bindings.Length==0
                ||string.IsNullOrEmpty(sourceBindingPath)||string.IsNullOrEmpty(sourceBindingSha256))
                throw new InvalidDataException("Bake explicit source-rest/imported-rest bindings in the fresh isolated candidate first.");
            byte[] raw=File.ReadAllBytes(sourceBindingPath);string hash;
            using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(raw)).Replace("-","");
            if(!string.Equals(hash,sourceBindingSha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original V2 source binding identity changed.");
            contract=JsonUtility.FromJson<NativeBindingContractV2>(System.Text.Encoding.UTF8.GetString(raw));contract.Validate();
            if(bindings.Select(b=>b.sourceIdentity).Distinct().Count()!=bindings.Length)throw new InvalidDataException("Source Transform binding identities must be unique.");
            if(nativeClipYSign!=1&&nativeClipYSign!=-1)throw new InvalidDataException("Explicit +/-1 clip Y candidate is required.");
        }
        void BeginCamera(ScriptableRenderContext context,Camera camera)
        {
            if(!Application.isPlaying||camera!=fixedCamera||Time.frameCount==lastFrame)return;
            lastFrame=Time.frameCount;
            try
            {
                RequireBinding();
                if(!animator.enabled||!animator.gameObject.activeInHierarchy||animator.speed<=0)
                    throw new InvalidDataException("Real enabled Animator natural playback is required for this animated candidate.");
                string cameraId="real-animator-camera:"+camera.GetInstanceID();
                var toNative=Matrix(nativeWorldFromAuthoredSource)*Matrix(sourceToPreview).Inverse();
                var imported=new NativeImportedFrameSnapshotV1{actorRootWorld=Matrix(actorRoot.localToWorldMatrix)};
                var pose=new NativeFramePoseV1{stamp=Time.frameCount,cameraIdentity=cameraId,
                    actorWorld=toNative*imported.actorRootWorld*Matrix(importedActorRestWorld).Inverse()*Matrix(sourceToPreview)*Matrix(sourceActorRestWorld)};
                foreach(var b in bindings)
                {
                    // Destroyed/missing mappings remain absent and reject only dependent renderers.
                    if(b.importedBone==null)continue;
                    var importedWorld=Matrix(b.importedBone.localToWorldMatrix);imported.sourceBoneImportedWorld.Add(b.sourceIdentity,importedWorld);
                    pose.sourceBoneWorld.Add(b.sourceIdentity,toNative*importedWorld*Matrix(b.importedToSourceRestCorrection));
                }
                var sample=CameraSample(camera,pose.stamp,cameraId);
                var configuration=NativeCapturedCameraConfigurationV2.Capture(camera,sample,sourceToPreview,nativeWorldFromAuthoredSource,targetWidth,targetHeight,projectionRenderIntoTexture,nativeClipYSign);
                if(priorPose==null){priorPose=pose;priorCamera=sample;priorImported=imported;priorConfiguration=configuration;Latest=null;LatestConfigured=null;LastFailure="WARMUP_NO_GENUINE_PREVIOUS_FRAME";return;}
                var packet=new NativeAnimatedFramePacketV1{current=pose,previous=priorPose,currentCamera=sample,previousCamera=priorCamera,
                    currentImported=imported,previousImported=priorImported,packed=EndfieldNativeAnimatedFrameCoreV1.Pack(contract,pose,priorPose,paletteCapacityBytes),unityFrame=Time.frameCount,realtime=Time.realtimeSinceStartupAsDouble};
                var state=animator.GetCurrentAnimatorStateInfo(0);packet.animatorState=state.fullPathHash;packet.animatorNormalizedTime=state.normalizedTime;
                packet.animatorClips=animator.GetCurrentAnimatorClipInfo(0).Select(x=>x.clip==null?"<null>":x.clip.name).ToArray();
                Latest=packet;LatestConfigured=new NativeAnimatedConfiguredPacketV2(packet,configuration,priorConfiguration);priorPose=pose;priorCamera=sample;priorImported=imported;priorConfiguration=configuration;LastFailure=null;FrameReady?.Invoke(LatestConfigured);
            }
            catch(Exception ex)
            {
                // An invalid frame breaks history; never silently use a stale or equal previous pose.
                Latest=null;LatestConfigured=null;priorPose=null;priorCamera=null;priorImported=null;priorConfiguration=null;LastFailure=ex.GetType().Name+": "+ex.Message;
            }
        }
        NativeCameraFrameV1 CameraSample(Camera camera,long stamp,string cameraId)
        {
            if(camera.orthographic||camera.aspect<=0)throw new InvalidDataException("This provider declares the saved perspective camera contract.");
            var nativeToPreview=Matrix(sourceToPreview)*Matrix(nativeWorldFromAuthoredSource).Inverse();
            var nativeCamera=nativeToPreview.Inverse()*Matrix(camera.transform.localToWorldMatrix);
            // Construct VP around the same rounded float32 origin emitted into the CB.
            // This avoids cancellation of large captured-world translations in Unity float math.
            var origin=new[]{(double)NativeMatrixV1.CheckedFloat(nativeCamera[0,3]),(double)NativeMatrixV1.CheckedFloat(nativeCamera[1,3]),(double)NativeMatrixV1.CheckedFloat(nativeCamera[2,3])};
            var projection=GL.GetGPUProjectionMatrix(camera.nonJitteredProjectionMatrix,projectionRenderIntoTexture);
            var jittered=GL.GetGPUProjectionMatrix(camera.projectionMatrix,projectionRenderIntoTexture);
            // Standard perspective subpixel jitter may only alter P02/P12. Other changes require an explicit producer.
            for(int i=0;i<16;i++)if(i!=8&&i!=9&&Mathf.Abs(projection[i]-jittered[i])>1e-6f)
                throw new InvalidDataException("Projection contains a non-subpixel jitter difference.");
            if(Mathf.Abs(projection[3,2])<.5f)throw new InvalidDataException("Unsupported perspective homogeneous basis.");
            double jx=-(jittered[0,2]-projection[0,2])/projection[3,2]*.5;
            double jy=(jittered[1,2]-projection[1,2])/projection[3,2]*.5*nativeClipYSign;
            var relative=Matrix(projection)*Matrix(camera.worldToCameraMatrix)*nativeToPreview*NativeMatrixV1.Translation(origin[0],origin[1],origin[2]);
            var columns=relative.Columns();for(int col=0;col<4;col++)columns[col*4+1]*=nativeClipYSign;
            return new NativeCameraFrameV1{stamp=stamp,cameraIdentity=cameraId,relativeViewProjection=new NativeMatrixV1(columns),origin=origin,jitter=new[]{jx,jy}};
        }
        public static NativeMatrixV1 Matrix(Matrix4x4 m){var v=new float[16];for(int i=0;i<16;i++)v[i]=m[i];return new NativeMatrixV1(v);}
        public FrameEvidence ExportLatest(string freshDirectory)
        {
            if(Latest==null)throw new InvalidOperationException("No current packet with genuine previous camera/pose: "+LastFailure);
            if(Directory.Exists(freshDirectory)||File.Exists(freshDirectory))throw new IOException("Never overwrite a prior animated-frame receipt.");
            Directory.CreateDirectory(freshDirectory);var p=Latest;string palettePath=Path.Combine(Path.GetFullPath(freshDirectory),"palette.uint4.bin");
            File.WriteAllBytes(palettePath,p.packed.palette);string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(p.packed.palette)).Replace("-","");
            PoseEvidence Pose(NativeFramePoseV1 v)=>new PoseEvidence{stamp=v.stamp,cameraIdentity=v.cameraIdentity,actorWorldColumnMajor=v.actorWorld.Columns(),bones=v.sourceBoneWorld.Select(b=>new MatrixRow{identity=b.Key,worldColumnMajor=b.Value.Columns()}).ToArray()};
            CameraEvidence Cam(NativeCameraFrameV1 v)=>new CameraEvidence{stamp=v.stamp,cameraIdentity=v.cameraIdentity,relativeViewProjectionColumnMajor=v.relativeViewProjection.Columns(),origin=v.origin,jitter=v.jitter};
            var evidence=new FrameEvidence{qualification=qualification,sourceBindingPath=sourceBindingPath,sourceBindingSha256=sourceBindingSha256,palettePath=palettePath,paletteSha256=hash,
                paletteBytes=p.packed.palette.Length,usedRows=p.packed.usedRows,unityFrame=p.unityFrame,realtime=p.realtime,animatorNormalizedTime=p.animatorNormalizedTime,animatorState=p.animatorState,
                animatorClips=p.animatorClips,
                sourceToPreviewColumnMajor=Matrix(sourceToPreview).Columns(),nativeWorldFromAuthoredSourceColumnMajor=Matrix(nativeWorldFromAuthoredSource).Columns(),
                importedActorRestWorldColumnMajor=Matrix(importedActorRestWorld).Columns(),sourceActorRestWorldColumnMajor=Matrix(sourceActorRestWorld).Columns(),
                currentImportedActorWorldColumnMajor=p.currentImported.actorRootWorld.Columns(),previousImportedActorWorldColumnMajor=p.previousImported.actorRootWorld.Columns(),
                importedBindings=bindings.Where(v=>p.currentImported.sourceBoneImportedWorld.ContainsKey(v.sourceIdentity)&&p.previousImported.sourceBoneImportedWorld.ContainsKey(v.sourceIdentity))
                    .Select(v=>new ImportedBindingEvidence{identity=v.sourceIdentity,path=v.sourcePath,currentImportedWorldColumnMajor=p.currentImported.sourceBoneImportedWorld[v.sourceIdentity].Columns(),previousImportedWorldColumnMajor=p.previousImported.sourceBoneImportedWorld[v.sourceIdentity].Columns(),correctionColumnMajor=Matrix(v.importedToSourceRestCorrection).Columns()}).ToArray(),
                current=Pose(p.current),previous=Pose(p.previous),currentCamera=Cam(p.currentCamera),previousCamera=Cam(p.previousCamera),
                renderers=p.packed.renderers.Select(r=>new RendererEvidence{rendererName=r.rendererName,ready=r.ready,missingIdentities=r.missingIdentities,currentBaseRow=r.currentBaseRow,previousBaseRow=r.previousBaseRow,sourceBoneCount=r.sourceBoneCount}).ToArray()};
            File.WriteAllText(Path.Combine(freshDirectory,"frame-inputs-v1.json"),JsonUtility.ToJson(evidence,true));return evidence;
        }
    }
}

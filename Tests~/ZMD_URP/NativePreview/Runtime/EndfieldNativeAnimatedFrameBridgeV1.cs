using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.ResearchAnimatedBridgeV1
{
    [Serializable] public sealed class NativeAnimatedBoneBindingV1
    {
        public string sourceIdentity,sourcePath,importedRelativePath;
        public Transform importedBone;
        public Matrix4x4 importedToSourceRestCorrection;
    }
    [Serializable] public sealed class NativeAnimatedConstantDefinitionV1 { public string stage;public int slot; }
    public sealed class NativeImportedFrameSnapshotV1
    {
        public NativeMatrixV1 actorRootWorld;
        public readonly Dictionary<string,NativeMatrixV1> sourceBoneImportedWorld=new Dictionary<string,NativeMatrixV1>(StringComparer.Ordinal);
    }
    public sealed class NativeAnimatedFramePacketV1
    {
        public NativeFramePoseV1 current,previous;
        public NativeCameraFrameV1 currentCamera,previousCamera;
        public NativePackedFrameV1 packed;
        public NativeImportedFrameSnapshotV1 currentImported,previousImported;
        public int unityFrame,animatorState;public double realtime,animatorNormalizedTime;public string[] animatorClips;
        // Original source aliases are explicitly checked before patching. No material CB is rebuilt.
        public byte[][] EmitDrawConstants(string rendererName,NativeAnimatedConstantDefinitionV1[] definitions,byte[][] originals)
        {
            if(definitions==null||originals==null||definitions.Length!=originals.Length)throw new ArgumentException("Complete original constants required.");
            int Index(string stage,int slot)
            {
                int[] found=Enumerable.Range(0,definitions.Length).Where(i=>definitions[i].stage==stage&&definitions[i].slot==slot).ToArray();
                if(found.Length!=1)throw new InvalidDataException("Exact named native constant definition required: "+stage+"/"+slot);return found[0];
            }
            int vs0=Index("vs",0),vs1=Index("vs",1),vs2=Index("vs",2),ps0=Index("ps",0),ps1=Index("ps",1);
            if(!originals[vs1].SequenceEqual(originals[ps0])||!originals[vs2].SequenceEqual(originals[ps1]))
                throw new InvalidDataException("Source VS1=PS0 and VS2=PS1 physical alias contract changed.");
            var row=packed.renderers.Single(x=>x.rendererName==rendererName);
            if(!row.ready)throw new InvalidDataException("Renderer has unresolved current/previous source bone identities: "+rendererName);
            var result=originals.Select(b=>(byte[])b.Clone()).ToArray();
            result[vs0]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(originals[vs0],currentCamera,previousCamera);
            result[vs1]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(originals[vs1],currentCamera);result[ps0]=(byte[])result[vs1].Clone();
            result[vs2]=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(originals[vs2],row,current,previous);result[ps1]=(byte[])result[vs2].Clone();
            return result;
        }
        public byte[][] EmitRoleCasterConstants(string rendererName,NativeAnimatedConstantDefinitionV1[] definitions,byte[][] originals,NativeMatrixV1 explicitWorldShadowViewProjection)
        {
            if(definitions==null||originals==null||definitions.Length!=originals.Length)throw new ArgumentException("Complete role source constants required.");
            int Index(int slot)
            {
                int[] found=Enumerable.Range(0,definitions.Length).Where(i=>definitions[i].stage=="vs"&&definitions[i].slot==slot).ToArray();
                if(found.Length!=1)throw new InvalidDataException("Exact role caster VS constant slot required: "+slot);return found[0];
            }
            var row=packed.renderers.Single(x=>x.rendererName==rendererName);if(!row.ready)throw new InvalidDataException("Unmapped role caster renderer: "+rendererName);
            var result=originals.Select(b=>(byte[])b.Clone()).ToArray();int cb0=Index(0),cb1=Index(1),cb2=Index(2);
            result[cb0]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(originals[cb0],currentCamera,previousCamera);
            result[cb1]=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(originals[cb1],row,current,previous);
            result[cb2]=EndfieldNativeAnimatedFrameCoreV1.EmitWorldShadowViewProjection(originals[cb2],explicitWorldShadowViewProjection);
            return result;
        }
    }

    /// <summary>Research real-Animator raw input provider. Never draws or grafts captured depth.
    /// The coordinating pipeline consumes one immutable packet for caster/PreGB/visibility/SH/Forward.
    /// It must finish consuming/uploading each packet before reuse; buffers are owned by that pipeline.
    /// Native camera clip transport is an explicit candidate pending the physical varying gate.</summary>
    [DefaultExecutionOrder(32000)]
    [DisallowMultipleComponent]
    public sealed class EndfieldNativeAnimatedFrameBridgeV1 : MonoBehaviour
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
        public string LastFailure { get; private set; }
        public event Action<NativeAnimatedFramePacketV1> FrameReady;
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
        public void ResetHistory(){priorPose=null;priorCamera=null;priorImported=null;Latest=null;lastFrame=-1;LastFailure=null;contract=null;}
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
                if(priorPose==null){priorPose=pose;priorCamera=sample;priorImported=imported;Latest=null;LastFailure="WARMUP_NO_GENUINE_PREVIOUS_FRAME";return;}
                var packet=new NativeAnimatedFramePacketV1{current=pose,previous=priorPose,currentCamera=sample,previousCamera=priorCamera,
                    currentImported=imported,previousImported=priorImported,packed=EndfieldNativeAnimatedFrameCoreV1.Pack(contract,pose,priorPose,paletteCapacityBytes),unityFrame=Time.frameCount,realtime=Time.realtimeSinceStartupAsDouble};
                var state=animator.GetCurrentAnimatorStateInfo(0);packet.animatorState=state.fullPathHash;packet.animatorNormalizedTime=state.normalizedTime;
                packet.animatorClips=animator.GetCurrentAnimatorClipInfo(0).Select(x=>x.clip==null?"<null>":x.clip.name).ToArray();
                Latest=packet;priorPose=pose;priorCamera=sample;priorImported=imported;LastFailure=null;FrameReady?.Invoke(packet);
            }
            catch(Exception ex)
            {
                // An invalid frame breaks history; never silently use a stale or equal previous pose.
                Latest=null;priorPose=null;priorCamera=null;priorImported=null;LastFailure=ex.GetType().Name+": "+ex.Message;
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
        [Serializable] public sealed class MatrixRow { public string identity;public double[] worldColumnMajor; }
        [Serializable] public sealed class PoseEvidence { public long stamp;public string cameraIdentity;public double[] actorWorldColumnMajor;public MatrixRow[] bones; }
        [Serializable] public sealed class CameraEvidence { public long stamp;public string cameraIdentity;public double[] relativeViewProjectionColumnMajor,origin,jitter; }
        [Serializable] public sealed class RendererEvidence { public string rendererName;public bool ready;public string[] missingIdentities;public uint currentBaseRow,previousBaseRow;public int sourceBoneCount; }
        [Serializable] public sealed class ImportedBindingEvidence { public string identity,path;public double[] currentImportedWorldColumnMajor,previousImportedWorldColumnMajor,correctionColumnMajor; }
        [Serializable] public sealed class FrameEvidence
        {
            public string schema="endfield-real-animator-native-input-frame-v1",qualification,sourceBindingPath,sourceBindingSha256,palettePath,paletteSha256;
            public int paletteBytes,usedRows,unityFrame;public double realtime,animatorNormalizedTime;public int animatorState;public string[] animatorClips;
            public PoseEvidence current,previous;public CameraEvidence currentCamera,previousCamera;public RendererEvidence[] renderers;
            public double[] sourceToPreviewColumnMajor,nativeWorldFromAuthoredSourceColumnMajor,importedActorRestWorldColumnMajor,sourceActorRestWorldColumnMajor,currentImportedActorWorldColumnMajor,previousImportedActorWorldColumnMajor;
            public ImportedBindingEvidence[] importedBindings;
        }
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

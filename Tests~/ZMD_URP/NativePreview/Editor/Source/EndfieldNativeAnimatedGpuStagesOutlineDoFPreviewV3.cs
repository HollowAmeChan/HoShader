using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using HoShader.ZMDURP;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedForwardV1;
using HoShader.ZMDURP.ResearchAnimatedCasterV1;
using HoShader.ZMDURP.ResearchAnimatedPipelineV2;
using HoShader.ZMDURP.ResearchReceiver105SamePacketV1;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;
using HoShader.ZMDURP.ResearchAnimatedGpuStagesV2;
using HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2;
using HoShader.ZMDURP.ResearchAnimatedOutlinesV3;
using HoShader.ZMDURP.ResearchShaderQualificationV1;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredOutlineGpuStagesV3
{
    public sealed class NativeAnimatedPreGbLiveOutlineDoFPreviewV3
    {public NativeConfiguredPreGbProductsV2 SourceCharacter;public RenderTexture[] Colors;public RenderTexture FullDepthStencil,CopiedDepth,HalfDepthStencil;}
    public sealed class NativeAnimatedRoleLiveOutlineDoFPreviewV3
    {public RenderTexture D16Atlas,RoleAtlasR16,ShadowMaskRG,PunctualR16;}
    public sealed class NativeAnimatedVisibilityLiveOutlineDoFPreviewV3{public RenderTexture SH;public string DynamicCapsuleConstantsSha256;}
    public sealed class NativeAnimatedColorLiveOutlineDoFPreviewV3{public NativeGpuFrameStampV1 Stamp;public RenderTexture HDR,Motion,DepthStencil;public bool PostApplied{get;internal set;}}
    public sealed class NativeAnimatedGpuPreparedOutlineDoFPreviewV3
    {
        public NativeImmutableFrameV1 Frame;public NativeConfiguredStageCameraRowsV2 Camera;public NativeConfiguredImmutableFrameV2 ConfiguredFrame;
        public NativeConfiguredPreGbFrozenV2 PreGb;public byte[][][] ForwardConstants,RoleConstants;public byte[] Palette;public byte[][] RoleReceiverConstants,VisibilityConstants,ReceiverActualConstants;public byte[] ActualPreGbGlobal;
        public NativeConfiguredPostSubmissionV2 Post;public NativeConfiguredOutlineFrozenV3 Outlines;
        public NativeSamePacketCapsulesV1 Capsules;public EndfieldNativeConfiguredFloorRasterV2.Frozen Floor;
        public EndfieldNativeConfiguredSamePacketWall86V2.Frozen Wall;
        public FrozenNativeReceiver105ConstantsV1 Receiver;public NativePunctualCpuPacketV2 Punctual;
        internal EndfieldNativeRoleCasterChainCandidateV3 RoleChain;
        public NativeAnimatedPreGbLiveOutlineDoFPreviewV3 LivePreGb{get;internal set;}
        public NativeAnimatedRoleLiveOutlineDoFPreviewV3 LiveRoles{get;internal set;}
    }
    /// <summary>Concrete actual native GPU stages for the CPU coordinator. This
    /// owns a real command stream and mutable GPU resources, consumes no captured
    /// depth/normal/motion/HDR/SH/atlas image, and executes only when the caller
    /// explicitly calls ExecuteRecordedCommands. Shader/raster/scene acceptance
    /// remains an actual checker gate. Fixed source lights, neutral receiver
    /// controls, floor87/capsule unresolved numeric gates are retained.</summary>
    public sealed class EndfieldNativeAnimatedGpuStagesOutlineDoFPreviewV3:
        INativeSameCameraStagesV1<NativeAnimatedGpuPreparedOutlineDoFPreviewV3,NativeAnimatedPreGbLiveOutlineDoFPreviewV3,NativeAnimatedRoleLiveOutlineDoFPreviewV3,NativeAnimatedVisibilityLiveOutlineDoFPreviewV3,NativeAnimatedColorLiveOutlineDoFPreviewV3,NativeAnimatedColorLiveOutlineDoFPreviewV3>,IDisposable
    {
        readonly EndfieldNativeConfiguredPreGbV2 preGb;readonly EndfieldNativeConfiguredDepthBridgeV2 afterFloorDepth;
        readonly EndfieldNativeRoleCasterDrawCandidateV3[] casters;readonly EndfieldNativeForwardCharacterV3 forward;
        readonly EndfieldNativeConfiguredFloorRasterV2 floor;readonly EndfieldNativeDynamicVisibilityRasterV2 visibility;readonly INativePunctualStagePortV2 punctual;
        readonly EndfieldNativeConfiguredSamePacketWall86V2 wall;
        readonly EndfieldNativeConfiguredPostV2 post;readonly EndfieldNativeConfiguredOutlineChainV3 outlines;NativeConfiguredImmutableFrameV2 nextConfigured;
        readonly EndfieldNativeReceiver105SamePacketConstantsV1 receiverConstants;readonly EndfieldNativeReceiver105Raster receiver;
        readonly NativeReceiver105NeutralControlsV1 receiverControls;
        readonly Shader roleBridgeShader,roleResolveShader;readonly byte[][] roleReceiverTemplates;readonly byte[] transformTemplate,globalTemplate,shTemplate;
        readonly Texture originalLogLut;readonly bool includeVisor;readonly int firstPreGbGlobalIndex;
        readonly Action<CommandBuffer,NativeAnimatedPreGbLiveOutlineDoFPreviewV3> observeCurrentPreGb;
        readonly Action<CommandBuffer,string,RenderTexture,RenderTexture> observeBoundary;
        readonly Action<CommandBuffer,int,RenderTexture[],RenderTexture> observeOutlineBoundary;
        readonly List<string> recordedStageNames=new List<string>();
        readonly RenderTexture hdr,motion,sh,shadowRG;readonly CommandBuffer commands;
        readonly string shaderQualificationDirectory;
        NativeSynchronousShaderCommandScopeV1 shaderCommandScope;int shaderStreamOrdinal;bool shaderInventoryCaptured;string shaderQualificationFailure;
        NativeAnimatedGpuPreparedOutlineDoFPreviewV3 active;NativeGpuFrameStampV1 stamp;bool disposed,recorded,submitted,everRecorded;
        public RenderTexture HdrForReadback=>hdr;public RenderTexture MotionForReadback=>motion;public RenderTexture ShForReadback=>sh;
        public RenderTexture DisplayForPreview=>post.CurrentCompletedDisplay??hdr;public EndfieldNativeConfiguredPostV2 PostOwner=>post;
        public RenderTexture PunctualNativeDepthForReadback=>punctual.NativeDepthAtlasForReadback;
        public bool HasRecordedCommands=>recorded;public bool CommandsSubmitted=>submitted;
        public string ShaderQualificationFailure=>shaderQualificationFailure;
        public string[] RecordedStageNames=>recordedStageNames.ToArray();
        public NativeAnimatedGpuPreparedOutlineDoFPreviewV3 CurrentPrepared=>active;
        public string AfterFloorDepthSamplerState=>SamplerState(afterFloorDepth.FullCopiedDepth);
        public string AfterFloorHalfDepthSamplerState=>SamplerState(afterFloorDepth.HalfDepthStencil);
        public bool OriginalFloor87RasterAccepted=>false;public bool OriginalCapsuleNumericGatePassed=>false;public bool NativeCapsuleCullRecovered=>false;public bool PostAccepted=>false;
        public EndfieldNativeAnimatedGpuStagesOutlineDoFPreviewV3(EndfieldNativeConfiguredPreGbV2 sourcePreGb,EndfieldNativeConfiguredDepthBridgeV2 depthBridgeAfterCurrentFloor,
            EndfieldNativeRoleCasterDrawCandidateV3[] originalRoleCasters,Shader originalRoleBridge,Shader originalRoleResolve,byte[][] originalRoleReceiverConstants,
            EndfieldNativeForwardCharacterV3 sourceForward,EndfieldNativeConfiguredSamePacketWall86V2 sourceWall,EndfieldNativeConfiguredFloorRasterV2 sourceFloor,EndfieldNativeDynamicVisibilityRasterV2 dynamicVisibility,
            INativePunctualStagePortV2 samePacketPunctual,EndfieldNativeReceiver105SamePacketConstantsV1 source105Constants,EndfieldNativeReceiver105Raster source105,
            NativeReceiver105NeutralControlsV1 explicitReceiverControls,byte[] originalTransform1536,byte[] originalGlobal3328,byte[] originalSh256,Texture originalLogShLut,bool explicitIncludeVisor,
            EndfieldNativeSceneInputCandidateV3.Row exactFirstPreGbRow,EndfieldNativeConfiguredPostV2 configuredPost,EndfieldNativeConfiguredOutlineChainV3 sourceOutlines,string shaderQualificationEvidenceDirectory,Action<CommandBuffer,NativeAnimatedPreGbLiveOutlineDoFPreviewV3> observeActualCurrentPreGb=null,Action<CommandBuffer,string,RenderTexture,RenderTexture> observeStageBoundary=null,Action<CommandBuffer,int,RenderTexture[],RenderTexture> observeOutlines=null)
        {
            shaderQualificationDirectory=Path.Combine(shaderQualificationEvidenceDirectory??throw new ArgumentNullException(nameof(shaderQualificationEvidenceDirectory)),"ShaderQualification");
            preGb=sourcePreGb??throw new ArgumentNullException(nameof(sourcePreGb));afterFloorDepth=depthBridgeAfterCurrentFloor??throw new ArgumentNullException(nameof(depthBridgeAfterCurrentFloor));
            // This bridge instance is newly owned by this caller. The frozen V3
            // allocator predates the resolver's full explicit sampler contract:
            // RenderTexture defaults for aniso/bias must never become policy.
            // Establish state once before any consumer, then fail on drift.
            RequireOwnedBridgeSampler(afterFloorDepth.FullCopiedDepth);
            RequireOwnedBridgeSampler(afterFloorDepth.HalfDepthStencil);
            post=configuredPost??throw new ArgumentNullException(nameof(configuredPost));observeBoundary=observeStageBoundary;
            outlines=sourceOutlines??throw new ArgumentNullException(nameof(sourceOutlines));observeOutlineBoundary=observeOutlines;
            if(originalRoleCasters?.Length!=9||!originalRoleCasters.Select(c=>c.Contract.@event).SequenceEqual(Enumerable.Range(15,9)))throw new ArgumentException("All9 original role casters required.");casters=originalRoleCasters.ToArray();
            roleBridgeShader=originalRoleBridge??throw new ArgumentNullException(nameof(originalRoleBridge));roleResolveShader=originalRoleResolve??throw new ArgumentNullException(nameof(originalRoleResolve));roleReceiverTemplates=Clone(originalRoleReceiverConstants);
            if(roleReceiverTemplates.Length!=3||roleReceiverTemplates[0].Length!=1536||roleReceiverTemplates[1].Length!=3328||roleReceiverTemplates[2].Length!=6400)throw new ArgumentException("Exact original b0/b1/b3 role receiver windows required.");
            forward=sourceForward??throw new ArgumentNullException(nameof(sourceForward));floor=sourceFloor??throw new ArgumentNullException(nameof(sourceFloor));visibility=dynamicVisibility??throw new ArgumentNullException(nameof(dynamicVisibility));punctual=samePacketPunctual??throw new ArgumentNullException(nameof(samePacketPunctual));
            wall=sourceWall??throw new ArgumentNullException(nameof(sourceWall));
            receiverConstants=source105Constants??throw new ArgumentNullException(nameof(source105Constants));receiver=source105??throw new ArgumentNullException(nameof(source105));receiverControls=explicitReceiverControls??throw new ArgumentNullException(nameof(explicitReceiverControls));
            if(originalTransform1536?.Length!=1536||originalGlobal3328?.Length!=3328||originalSh256?.Length!=256||originalLogShLut==null)throw new ArgumentException("Original explicit Visibility camera/global/SH/LUT templates required.");
            transformTemplate=(byte[])originalTransform1536.Clone();globalTemplate=(byte[])originalGlobal3328.Clone();shTemplate=(byte[])originalSh256.Clone();originalLogLut=originalLogShLut;includeVisor=explicitIncludeVisor;
            if(exactFirstPreGbRow?.@event!=42||exactFirstPreGbRow.constants==null)throw new ArgumentException("Exact event42 constant definitions required; byte extents do not disambiguate VS/PS aliases.");
            var indices=Enumerable.Range(0,exactFirstPreGbRow.constants.Length).Where(i=>exactFirstPreGbRow.constants[i].stage=="vs"&&exactFirstPreGbRow.constants[i].slot==1).ToArray();
            if(indices.Length!=1||exactFirstPreGbRow.constants[indices[0]].capturedBytes!=3328)throw new InvalidDataException("Unique complete source42 VS b1 Global required.");firstPreGbGlobalIndex=indices[0];observeCurrentPreGb=observeActualCurrentPreGb;
            try{commands=new CommandBuffer{name="Real same-packet animated native full material stages"};hdr=Make(2560,1600,GraphicsFormat.B10G11R11_UFloatPack32,"Native same-packet HDR");motion=Make(2560,1600,GraphicsFormat.A2B10G10R10_UNormPack32,"Native same-packet motion");sh=Make(1280,800,GraphicsFormat.R16G16B16A16_SFloat,"Native source-bone same-packet SH");shadowRG=Make(2560,1600,GraphicsFormat.R8G8_UNorm,"Native current role resolve RG");}catch{Dispose();throw;}
        }
        public void BindConfiguredFrame(NativeConfiguredImmutableFrameV2 configured)
        {Alive();if(configured==null||active!=null||recorded||submitted||nextConfigured!=null)throw new InvalidOperationException("Bind exactly one immutable actual camera configuration before Submit.");nextConfigured=configured;}
        public NativeAnimatedGpuPreparedOutlineDoFPreviewV3 Prepare(NativeImmutableFrameV1 frame,EndfieldNativeForwardPacketEmitterV1.FrozenForwardInputs forwardInputs,EndfieldNativeRoleCasterPacketEmitterV1.FrozenRoleInputs roleInputs,NativeWorldShadowFrameV1 light,NativeSamePacketCapsulesV1 capsules)
        {
            Alive();if(active!=null||recorded||submitted)throw new InvalidOperationException("Previous actual GPU packet still retained.");frame.Stamp.Require(forwardInputs.Stamp);frame.Stamp.Require(roleInputs.Stamp);frame.Stamp.Require(light.Stamp);capsules.Require(frame.Stamp);
            var configured=nextConfigured??throw new InvalidOperationException("Freeze actual camera config and bind its extended identity before coordinator Submit.");configured.RequireOriginal(frame);nextConfigured=null;
            var camera=new NativeConfiguredStageCameraRowsV2(frame,configured,transformTemplate,globalTemplate);var frozenPreGb=preGb.Freeze(frame,configured,camera);
            var roleCb=Enumerable.Range(0,9).Select(roleInputs.CopyDrawConstants).ToArray();
            for(int d=0;d<9;d++)for(int c=0;c<casters[d].Contract.constants.Length;c++)
            {var def=casters[d].Contract.constants[c];if(def.stage=="vs"&&def.slot==0)roleCb[d][c]=camera.PatchTransform(roleCb[d][c]);if(def.stage=="ps"&&def.slot==0)roleCb[d][c]=camera.PatchGlobal(roleCb[d][c]);}
            byte[][] receiverCb=Clone(roleReceiverTemplates);receiverCb[0]=camera.PatchTransform(receiverCb[0]);receiverCb[1]=camera.PatchGlobal(receiverCb[1]);
            // Source105 borrows the actual current PreGB Global camera windows,
            // not a whole material/light block from the separately derived camera.
            byte[][] firstPreGb=frozenPreGb.CopyDrawConstants(0);byte[] actualPreGbGlobal=firstPreGb[firstPreGbGlobalIndex];if(actualPreGbGlobal.Length!=3328)throw new InvalidDataException("Current source42 VS b1 extent differs.");
            camera.RequireGlobalCameraFields(actualPreGbGlobal);var receiverFrozen=receiverConstants.Freeze(frame,frame.Stamp,actualPreGbGlobal,light);
            var prepared=new NativeAnimatedGpuPreparedOutlineDoFPreviewV3{Frame=frame,ConfiguredFrame=configured,Camera=camera,PreGb=frozenPreGb,Outlines=outlines.Freeze(frame,configured,camera,forwardInputs.CopyPalette()),ActualPreGbGlobal=(byte[])actualPreGbGlobal.Clone(),ReceiverActualConstants=camera.PatchReceiverConstants(receiverFrozen.CopyConstants()),ForwardConstants=camera.PatchForwardCameraWindows(forwardInputs.CopyConstants()),RoleConstants=roleCb,Palette=forwardInputs.CopyPalette(),RoleReceiverConstants=receiverCb,
                VisibilityConstants=new[]{camera.CopyTransform(),camera.CopyGlobal(),(byte[])shTemplate.Clone(),capsules.CopyPhysicalConstants()},Capsules=capsules,Floor=floor.Freeze(camera),Wall=wall.Freeze(camera),Receiver=receiverFrozen,Punctual=punctual.Freeze(frame)};
            frame.Stamp.Require(prepared.Punctual.Stamp);return prepared;
        }
        public NativeStageProductV1<NativeAnimatedPreGbLiveOutlineDoFPreviewV3> RecordPreGb(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeStageContextV1 context)
        {
            Alive();if(active!=null||recorded||submitted)throw new InvalidOperationException("Only one pending actual native frame is permitted.");p.Frame.Stamp.Require(context.Stamp);active=p;stamp=context.Stamp;commands.Clear();recordedStageNames.Clear();recorded=true;everRecorded=true;
            shaderStreamOrdinal++;shaderCommandScope=new NativeSynchronousShaderCommandScopeV1(commands);
            RequireOwnedBridgeSampler(afterFloorDepth.FullCopiedDepth);RequireOwnedBridgeSampler(afterFloorDepth.HalfDepthStencil);
            var source=preGb.Record(commands,p.PreGb,true,0,73);source.Require(p.ConfiguredFrame);var colors=source.Colors;var full=source.FullDepthStencil;
            p.LivePreGb=new NativeAnimatedPreGbLiveOutlineDoFPreviewV3{SourceCharacter=source,Colors=colors,FullDepthStencil=full,CopiedDepth=afterFloorDepth.FullCopiedDepth,HalfDepthStencil=afterFloorDepth.HalfDepthStencil};recordedStageNames.Add("CHARACTER_PREGB42_49_AND_INITIAL58_68");
            p.Outlines.Require(p.ConfiguredFrame,stamp);outlines.Record(commands,p.Outlines,colors,full,true,stamp,observeOutlineBoundary);recordedStageNames.Add("CURRENT_ORIGINAL_OUTLINES50_51_52_SHARED5MRT_D32S8");
            floor.ApplyFramePacket(p.Floor);floor.Record54(commands,colors,full,stamp);
            // The first accepted V2 bridge precedes the newly current floor.
            // Recompute58/68 from the actual post-floor DS before any consumer.
            afterFloorDepth.Record(commands,full,73);
            observeBoundary?.Invoke(commands,"post-floor54",full,null);
            recordedStageNames.Add("CURRENT_FLOOR54_AND_RECOMPUTED58_68");observeCurrentPreGb?.Invoke(commands,p.LivePreGb);return context.Product(p.LivePreGb);
        }
        public NativeStageProductV1<NativeAnimatedRoleLiveOutlineDoFPreviewV3> RecordRoleCasterAtlasResolve(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeStageContextV1 context,NativeStageProductV1<NativeAnimatedPreGbLiveOutlineDoFPreviewV3> input)
        {
            Check(p,context);var pre=input.Require(context);for(int d=0;d<9;d++)casters[d].UploadSourcePose(p.RoleConstants[d],p.Palette);
            p.RoleChain=new EndfieldNativeRoleCasterChainCandidateV3(casters,roleBridgeShader,roleResolveShader,p.RoleReceiverConstants,pre.CopiedDepth,pre.Colors[2],pre.Colors[3]);p.RoleChain.RecordAtlas(commands,includeVisor,true,new Rect(0,0,1024,1024));p.RoleChain.RecordResolve(commands,shadowRG,pre.FullDepthStencil);
            recordedStageNames.Add("CURRENT_ROLE_D16_R16_AND_RESOLVE_RG");var punctualAtlas=punctual.UploadAndRecord(commands,p.Punctual);CheckTexture(punctualAtlas,6144,4096,GraphicsFormat.R16_UNorm);recordedStageNames.Add("CURRENT_PUNCTUAL16_CASTERS_D16_R16");
            p.LiveRoles=new NativeAnimatedRoleLiveOutlineDoFPreviewV3{D16Atlas=p.RoleChain.NativeDepthAtlas,RoleAtlasR16=p.RoleChain.ResolverAtlas,ShadowMaskRG=shadowRG,PunctualR16=punctualAtlas};return context.Product(p.LiveRoles);
        }
        public NativeStageProductV1<NativeAnimatedVisibilityLiveOutlineDoFPreviewV3> RecordVisibilitySH(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeStageContextV1 context,NativeStageProductV1<NativeAnimatedPreGbLiveOutlineDoFPreviewV3> input,NativeStageProductV1<NativeAnimatedRoleLiveOutlineDoFPreviewV3> role)
        {Check(p,context);var pre=input.Require(context);role.Require(context);visibility.ApplyFramePacket(stamp,p.VisibilityConstants,p.Capsules,pre.CopiedDepth,pre.Colors[3],originalLogLut);visibility.UpdateCapsuleConstants(p.Capsules);visibility.Record(commands,sh,pre.HalfDepthStencil,stamp);recordedStageNames.Add("CURRENT_SOURCE_BONE_CAPSULE_VISIBILITY_SH");return context.Product(new NativeAnimatedVisibilityLiveOutlineDoFPreviewV3{SH=sh,DynamicCapsuleConstantsSha256=p.Capsules.ConstantsSha256});}
        public NativeStageProductV1<NativeAnimatedColorLiveOutlineDoFPreviewV3> RecordForwardAndScene(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeStageContextV1 context,NativeStageProductV1<NativeAnimatedPreGbLiveOutlineDoFPreviewV3> input,NativeStageProductV1<NativeAnimatedRoleLiveOutlineDoFPreviewV3> roleInput,NativeStageProductV1<NativeAnimatedVisibilityLiveOutlineDoFPreviewV3> visibilityInput)
        {
            Check(p,context);var pre=input.Require(context);var roles=roleInput.Require(context);var vis=visibilityInput.Require(context);
            commands.SetRenderTarget(hdr);commands.ClearRenderTarget(RTClearFlags.Color,Color.clear,0,0);commands.SetRenderTarget(motion);commands.ClearRenderTarget(RTClearFlags.Color,new Color(0,0,0,2f/3f),0,0);
            forward.ApplyFramePacket(new EndfieldNativeForwardCharacterV3.FramePacket(stamp.CameraInstanceId,checked((ulong)stamp.SourceFrame),p.ForwardConstants,p.Palette,roles.ShadowMaskRG,roles.PunctualR16,pre.CopiedDepth));forward.Record(commands,hdr,motion,pre.FullDepthStencil,new Rect(0,0,2560,1600),true,stamp.CameraInstanceId,checked((ulong)stamp.SourceFrame),true);
            observeBoundary?.Invoke(commands,"beforeWall",pre.FullDepthStencil,hdr);
            wall.ApplyFramePacket(p.Wall);wall.Record(commands,hdr,motion,pre.FullDepthStencil,stamp);recordedStageNames.Add("CURRENT_ORIGINAL_WALL86_RIGID_MESH_SAME_CAMERA_SOURCE_AUTHORED_STATE");
            observeBoundary?.Invoke(commands,"afterWall",pre.FullDepthStencil,hdr);
            floor.Record87(commands,hdr,motion,pre.FullDepthStencil,stamp);
            observeBoundary?.Invoke(commands,"after87",pre.FullDepthStencil,hdr);
            p.Receiver.Require(context.Stamp);p.Camera.RequireGlobalCameraFields(p.ReceiverActualConstants[1]);p.Camera.RequireGlobalCameraFields(p.ReceiverActualConstants[4]);
            var receiverPacket=new EndfieldNativeReceiver105Raster.FramePacket(stamp.CameraInstanceId,checked((ulong)stamp.SourceFrame),p.ReceiverActualConstants,vis.SH,roles.RoleAtlasR16,receiverControls.Csm,receiverControls.Cloud,receiverControls.Asm,receiverControls.AbLut);receiver.ApplyFramePacket(receiverPacket);receiver.Record(commands,hdr,pre.FullDepthStencil,new Rect(0,0,2560,1600),false,stamp.CameraInstanceId,checked((ulong)stamp.SourceFrame),true);
            observeBoundary?.Invoke(commands,"final",pre.FullDepthStencil,hdr);
            recordedStageNames.Add("CURRENT_FORWARD78_85_FLOOR87_AND_RECEIVER105_R11_R10");return context.Product(new NativeAnimatedColorLiveOutlineDoFPreviewV3{Stamp=stamp,HDR=hdr,Motion=motion,DepthStencil=pre.FullDepthStencil});
        }
        public NativeStageProductV1<NativeAnimatedColorLiveOutlineDoFPreviewV3> RecordPostAfterForward(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeStageContextV1 context,NativeStageProductV1<NativeAnimatedPreGbLiveOutlineDoFPreviewV3> pre,NativeStageProductV1<NativeAnimatedColorLiveOutlineDoFPreviewV3> color,NativeHistoryEligibilityV1 history)
        {Check(p,context);pre.Require(context);var current=color.Require(context);stamp.Require(current.Stamp);p.ConfiguredFrame.RequireOriginal(p.Frame);p.Camera.RequireGlobalCameraFields(p.ActualPreGbGlobal);p.Post=post.Record(commands,p.ConfiguredFrame,p.Frame,stamp,p.ActualPreGbGlobal,current.HDR,current.Motion,current.DepthStencil);current.PostApplied=post.Mode!=NativeConfiguredPostModeV2.NoPost;recordedStageNames.Add("CONFIGURED_POST_"+post.Mode+"_EXPLICIT_EXTENDED_CUT_"+p.Post.ExplicitExtendedConfigurationCut);return color;}
        public void ExecuteRecordedCommands()
        {
            Alive();if(!recorded||submitted)throw new InvalidOperationException("Exactly one explicit execution per complete or faulted native command stream required.");
            // Late frame-local role/receiver/post Materials exist only after recording.
            // A partial-recording cleanup observes an incomplete inventory once, then
            // still executes the same owned stream and genuine completion barrier.
            if(!shaderInventoryCaptured)
            {
                shaderInventoryCaptured=true;var qualification=NativeShaderPassQualificationV1.Capture(this,Path.Combine(shaderQualificationDirectory,"first-owned-material-passes-v1.json"),true);
                if(!qualification.qualified)RememberShaderQualificationFailure("The actual first-stream 56-material/66-pass qualification failed: "+UnityEngine.JsonUtility.ToJson(qualification));
            }
            if(shaderCommandScope==null)throw new InvalidOperationException("The current owned command stream has no paired synchronous shader scope.");
            string report=shaderStreamOrdinal<=3?Path.Combine(shaderQualificationDirectory,"stream"+shaderStreamOrdinal.ToString("D3")+"-synchronous-execution-v1.json"):null;
            var execution=shaderCommandScope.CloseExecuteAndReport(()=>{submitted=true;Graphics.ExecuteCommandBuffer(commands);},report);
            if(!execution.qualified)RememberShaderQualificationFailure("The actual command-local/immediate shader scope was not fully qualified: "+UnityEngine.JsonUtility.ToJson(execution));
        }
        public void CompleteAfterGpuBarrier(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeGpuFrameStampV1 expected)
        {
            Alive();if(!ReferenceEquals(active,p)||!recorded||!submitted)throw new InvalidOperationException("Execute the actual recorded native command stream before completion.");stamp.Require(expected);
            var wait=AsyncGPUReadback.Request(hdr,0);wait.WaitForCompletion();if(!wait.done||wait.hasError||wait.GetData<byte>().Length!=2560*1600*4)throw new InvalidOperationException("Actual final HDR completion barrier failed; retain every frame resource.");
            if(post.Pending!=null)post.CompleteOrAbandonAfterActualBarrier(()=>WaitActualFinalReader(post.Pending.Display??hdr));
            if(outlines.IsGpuUsePending)outlines.AcknowledgeGpuCompletion(stamp);
            if(visibility.IsGpuUsePending)visibility.AcknowledgeGpuCompletion(stamp);if(floor.IsGpuUsePending)floor.AcknowledgeGpuCompletion(stamp);if(wall.IsGpuUsePending)wall.AcknowledgeGpuCompletion(stamp);if(receiver.IsGpuUsePending)receiver.AcknowledgeGpuCompletion();if(punctual.IsGpuUsePending)punctual.AcknowledgeGpuCompletion(stamp);if(p.LivePreGb?.SourceCharacter!=null)preGb.CompleteAfterExecution(p.LivePreGb.SourceCharacter);p.RoleChain?.Dispose();p.RoleChain=null;active=null;stamp=null;recorded=false;submitted=false;shaderCommandScope=null;commands.Clear();
        }
        void RememberShaderQualificationFailure(string failure){if(shaderQualificationFailure==null)shaderQualificationFailure=failure;}
        void Check(NativeAnimatedGpuPreparedOutlineDoFPreviewV3 p,NativeStageContextV1 c){Alive();if(!ReferenceEquals(active,p)||!recorded||submitted)throw new InvalidOperationException("Current unsubmitted native stage chain required.");stamp.Require(c.Stamp);p.ConfiguredFrame.RequireOriginal(p.Frame);}
        static void WaitActualFinalReader(RenderTexture t){var r=AsyncGPUReadback.Request(t,0);r.WaitForCompletion();if(!r.done||r.hasError||r.GetData<byte>().Length==0)throw new InvalidOperationException("Actual final post/downstream reader barrier failed; retain all owners.");}
        static byte[][] Clone(byte[][] a){if(a==null)throw new ArgumentNullException(nameof(a));return a.Select(b=>(byte[])b.Clone()).ToArray();}
        static void RequireOwnedBridgeSampler(RenderTexture t)
        {if(t==null||!t.IsCreated()||t.filterMode!=FilterMode.Point||t.wrapModeU!=TextureWrapMode.Clamp||t.wrapModeV!=TextureWrapMode.Clamp||t.wrapModeW!=TextureWrapMode.Clamp||t.anisoLevel!=0||t.mipMapBias!=0)throw new InvalidOperationException("Caller-owned post-floor bridge must retain explicit PointClamp/aniso0/mipBias0: "+SamplerState(t));}
        static string SamplerState(Texture t)=>t==null?"NULL":t.filterMode+"/"+t.wrapModeU+"/"+t.wrapModeV+"/"+t.wrapModeW+"/aniso"+t.anisoLevel+"/mipBias"+t.mipMapBias.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        static RenderTexture Make(int w,int h,GraphicsFormat format,string label){var t=new RenderTexture(new RenderTextureDescriptor(w,h){graphicsFormat=format,depthStencilFormat=GraphicsFormat.None,msaaSamples=1,useMipMap=false,autoGenerateMips=false}){name=label,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};if(!t.Create()||t.graphicsFormat!=format||t.sRGB){Destroy(t);throw new NotSupportedException("Exact same-packet color target unavailable.");}return t;}
        static void CheckTexture(RenderTexture t,int w,int h,GraphicsFormat f){if(t==null||!t.IsCreated()||t.width!=w||t.height!=h||t.graphicsFormat!=f||t.antiAliasing!=1||t.mipmapCount!=1||t.sRGB)throw new InvalidDataException("The actual same-packet punctual producer did not return its native R16 target.");}
        static void Destroy(Object o){if(o==null)return;if(o is RenderTexture t)t.Release();if(Application.isPlaying)Object.Destroy(o);else Object.DestroyImmediate(o);}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}
        public void Dispose(){if(disposed)return;if(recorded||submitted||active!=null)throw new InvalidOperationException("Retain native stage resources until the actual GPU barrier completes.");if(everRecorded)post?.ShutdownAfterActualLastReaderBarrier(()=>WaitActualFinalReader(post.CurrentCompletedDisplay??hdr));else post?.DisposeBeforeAnyRecording();commands?.Dispose();Destroy(hdr);Destroy(motion);Destroy(sh);Destroy(shadowRG);disposed=true;}
    }
}

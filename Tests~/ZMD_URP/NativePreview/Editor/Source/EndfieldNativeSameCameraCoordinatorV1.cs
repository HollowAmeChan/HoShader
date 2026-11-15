using System;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedForwardV1;
using HoShader.ZMDURP.ResearchAnimatedCasterV1;
using HoShader.ZMDURP.ResearchDynamicCapsuleV1;

namespace HoShader.ZMDURP.ResearchAnimatedCoordinatorV1
{
    public enum NativeCoordinatorStateV1{Idle,Preparing,AwaitingGpuCompletion,FaultedAwaitingGpuCompletion}
    public sealed class NativeHistoryEligibilityV1
    {
        public readonly bool CanUseHistory;public readonly string Reason;
        internal NativeHistoryEligibilityV1(NativeGpuFrameStampV1 last,NativeGpuFrameStampV1 current)
        {
            if(last==null){Reason="FIRST_COMPLETED_FRAME";return;}
            if(last.CameraInstanceId!=current.CameraInstanceId){Reason="CAMERA_CHANGED";return;}
            if(last.SourceFrame!=current.PreviousSourceFrame){Reason="NON_ADJACENT_PROVIDER_HISTORY";return;}
            if(last.CurrentGpuStateSha256!=current.PreviousGpuStateSha256){Reason="PREVIOUS_GPU_STATE_DOES_NOT_MATCH_COMPLETED_CURRENT";return;}
            CanUseHistory=true;Reason="GENUINE_SAME_CAMERA_ADJACENT_GPU_STATE";
        }
    }
    public sealed class NativeStageContextV1
    {
        public NativeGpuFrameStampV1 Stamp{get;}
        bool alive=true;
        internal NativeStageContextV1(NativeGpuFrameStampV1 stamp){Stamp=stamp;}
        public NativeStageProductV1<T> Product<T>(T product)
        {RequireAlive();if(object.ReferenceEquals(product,null))throw new ArgumentNullException(nameof(product));return new NativeStageProductV1<T>(this,product);}
        internal void RequireAlive(){if(!alive)throw new InvalidOperationException("GPU frame resource lease has ended.");}
        internal void RequireSame(NativeStageContextV1 other)
        {RequireAlive();if(!object.ReferenceEquals(this,other))throw new InvalidDataException("A resource came from another frame lease, even if its labels match.");Stamp.Require(other.Stamp);}
        internal void Invalidate(){alive=false;}
    }
    public sealed class NativeStageProductV1<T>
    {
        readonly NativeStageContextV1 context;readonly T product;
        internal NativeStageProductV1(NativeStageContextV1 owner,T value){context=owner;product=value;}
        public NativeGpuFrameStampV1 Stamp=>context.Stamp;
        public T Require(NativeStageContextV1 expected){if(expected==null)throw new ArgumentNullException(nameof(expected));expected.RequireSame(context);return product;}
    }
    /// <summary>Adapter contract for the real native pipeline. Prepare is CPU-only
    /// and must not upload or record GPU work. Record methods append to the same
    /// camera command stream; they must use the supplied immutable inputs and real
    /// products from earlier stages, never a captured depth/atlas/SH/color image.
    /// CompleteAfterGpuBarrier must perform a genuine fence/readback completion
    /// before any buffer is uploaded again. No default or fallback stage exists.</summary>
    public interface INativeSameCameraStagesV1<TPrepared,TPreGb,TRole,TVisibility,TForward,TFinal>
    {
        TPrepared Prepare(NativeImmutableFrameV1 frame,EndfieldNativeForwardPacketEmitterV1.FrozenForwardInputs forward,EndfieldNativeRoleCasterPacketEmitterV1.FrozenRoleInputs role,NativeWorldShadowFrameV1 light,NativeSamePacketCapsulesV1 capsules);
        NativeStageProductV1<TPreGb> RecordPreGb(TPrepared prepared,NativeStageContextV1 frame);
        NativeStageProductV1<TRole> RecordRoleCasterAtlasResolve(TPrepared prepared,NativeStageContextV1 frame,NativeStageProductV1<TPreGb> preGb);
        NativeStageProductV1<TVisibility> RecordVisibilitySH(TPrepared prepared,NativeStageContextV1 frame,NativeStageProductV1<TPreGb> preGb,NativeStageProductV1<TRole> role);
        NativeStageProductV1<TForward> RecordForwardAndScene(TPrepared prepared,NativeStageContextV1 frame,NativeStageProductV1<TPreGb> preGb,NativeStageProductV1<TRole> role,NativeStageProductV1<TVisibility> visibility);
        NativeStageProductV1<TFinal> RecordPostAfterForward(TPrepared prepared,NativeStageContextV1 frame,NativeStageProductV1<TPreGb> preGb,NativeStageProductV1<TForward> forward,NativeHistoryEligibilityV1 history);
        void CompleteAfterGpuBarrier(TPrepared prepared,NativeGpuFrameStampV1 stamp);
    }
    /// <summary>Executable CPU coordinator and FrameReady subscription for one
    /// native same-camera pipeline. Actual stage implementations and all native
    /// GPU acceptance remain separate gates. It freezes all source constants
    /// before the first Record, rejects frame-resource mixing, and forbids a new
    /// frame upload/disposal until an explicit genuine GPU barrier has completed.</summary>
    public sealed class EndfieldNativeSameCameraCoordinatorV1<TPrepared,TPreGb,TRole,TVisibility,TForward,TFinal>:IDisposable
    {
        public sealed class RecordedFrame
        {
            public readonly NativeGpuFrameStampV1 Stamp;public readonly NativeHistoryEligibilityV1 History;
            public readonly NativeStageContextV1 Context;public readonly NativeStageProductV1<TFinal> Final;
            internal RecordedFrame(NativeStageContextV1 context,NativeHistoryEligibilityV1 history,NativeStageProductV1<TFinal> final){Stamp=context.Stamp;Context=context;History=history;Final=final;}
        }
        readonly EndfieldNativeForwardPacketEmitterV1 forwardEmitter;readonly EndfieldNativeRoleCasterPacketEmitterV1 roleEmitter;
        readonly EndfieldNativeDynamicCapsuleWriterV1 capsuleWriter;readonly int[] capsuleSelection;readonly string capsuleSelectionProvenance;
        readonly INativeSameCameraStagesV1<TPrepared,TPreGb,TRole,TVisibility,TForward,TFinal> stages;
        EndfieldNativeAnimatedFrameBridgeV1 provider;int attachedCamera;
        Func<NativeImmutableFrameV1,NativeWorldShadowFrameV1> lightProvider;
        TPrepared pendingPrepared;NativeStageContextV1 pendingContext;bool disposed;
        NativeGpuFrameStampV1 lastCompleted;
        public NativeCoordinatorStateV1 State{get;private set;}
        public string LastFailure{get;private set;}
        public RecordedFrame LatestRecorded{get;private set;}
        public NativeGpuFrameStampV1 LastCompleted=>lastCompleted;
        public event Action<RecordedFrame> FrameRecorded;
        public event Action<Exception> Failed;
        public EndfieldNativeSameCameraCoordinatorV1(EndfieldNativeForwardPacketEmitterV1 forward,EndfieldNativeRoleCasterPacketEmitterV1 role,EndfieldNativeDynamicCapsuleWriterV1 capsules,int[] explicitOrderedCapsuleSelection,string selectionProvenance,INativeSameCameraStagesV1<TPrepared,TPreGb,TRole,TVisibility,TForward,TFinal> nativeStages)
        {forwardEmitter=forward??throw new ArgumentNullException(nameof(forward));roleEmitter=role??throw new ArgumentNullException(nameof(role));capsuleWriter=capsules??throw new ArgumentNullException(nameof(capsules));capsuleSelection=(int[])(explicitOrderedCapsuleSelection??throw new ArgumentNullException(nameof(explicitOrderedCapsuleSelection))).Clone();capsuleSelectionProvenance=string.IsNullOrWhiteSpace(selectionProvenance)?throw new ArgumentException("Explicit capsule selection provenance required."):selectionProvenance;stages=nativeStages??throw new ArgumentNullException(nameof(nativeStages));}
        public void Attach(EndfieldNativeAnimatedFrameBridgeV1 source,int cameraInstanceId,Func<NativeImmutableFrameV1,NativeWorldShadowFrameV1> sameFrameLightProvider)
        {
            RequireIdle();if(!object.ReferenceEquals(provider,null)||object.ReferenceEquals(source,null)||cameraInstanceId==0||sameFrameLightProvider==null)throw new InvalidOperationException("A unique live provider, camera and explicit light provider are required.");
            provider=source;attachedCamera=cameraInstanceId;lightProvider=sameFrameLightProvider;provider.FrameReady+=OnFrameReady;
        }
        public void Detach()
        {RequireIdle();if(!object.ReferenceEquals(provider,null))provider.FrameReady-=OnFrameReady;provider=null;lightProvider=null;attachedCamera=0;}
        void OnFrameReady(NativeAnimatedFramePacketV1 packet)
        {try{Submit(packet,attachedCamera,lightProvider);}catch(Exception error){LastFailure=error.ToString();Failed?.Invoke(error);}}
        public RecordedFrame Submit(NativeAnimatedFramePacketV1 providerPacket,int cameraInstanceId,Func<NativeImmutableFrameV1,NativeWorldShadowFrameV1> explicitLight)
        {
            RequireIdle();State=NativeCoordinatorStateV1.Preparing;LastFailure=null;LatestRecorded=null;
            bool recordsMayBePending=false;
            try
            {
                var frame=new NativeImmutableFrameV1(providerPacket,cameraInstanceId);
                if(lastCompleted!=null&&lastCompleted.CameraInstanceId==frame.Stamp.CameraInstanceId&&frame.Stamp.SourceFrame<=lastCompleted.SourceFrame)throw new InvalidDataException("A completed source frame cannot be replayed as a new live frame.");
                var light=(explicitLight??throw new ArgumentNullException(nameof(explicitLight)))(frame);frame.Stamp.Require(light?.Stamp);
                var forward=forwardEmitter.Freeze(frame.CopyProviderInputs(),cameraInstanceId);forward.RequireSameNativeState(frame.Stamp);
                var role=roleEmitter.Freeze(frame.CopyProviderInputs(),cameraInstanceId,light);role.Require(frame.Stamp);
                var capsules=NativeSamePacketCapsulesV1.Emit(frame,capsuleWriter,capsuleSelection,capsuleSelectionProvenance);capsules.Require(frame.Stamp);
                pendingPrepared=stages.Prepare(frame,forward,role,light,capsules);
                pendingContext=new NativeStageContextV1(frame.Stamp);var context=pendingContext;
                // A Record may partially append/execute commands before throwing.
                // Retain every lease and lock uploads until the barrier succeeds.
                recordsMayBePending=true;State=NativeCoordinatorStateV1.AwaitingGpuCompletion;
                var pre=stages.RecordPreGb(pendingPrepared,context);Require(pre,context);
                var shadows=stages.RecordRoleCasterAtlasResolve(pendingPrepared,context,pre);Require(shadows,context);
                var visibility=stages.RecordVisibilitySH(pendingPrepared,context,pre,shadows);Require(visibility,context);
                var color=stages.RecordForwardAndScene(pendingPrepared,context,pre,shadows,visibility);Require(color,context);
                var history=new NativeHistoryEligibilityV1(lastCompleted,frame.Stamp);
                var final=stages.RecordPostAfterForward(pendingPrepared,context,pre,color,history);Require(final,context);
                LatestRecorded=new RecordedFrame(context,history,final);FrameRecorded?.Invoke(LatestRecorded);return LatestRecorded;
            }
            catch(Exception error)
            {
                LastFailure=error.ToString();
                if(recordsMayBePending)State=NativeCoordinatorStateV1.FaultedAwaitingGpuCompletion;
                else{pendingContext?.Invalidate();pendingContext=null;pendingPrepared=default(TPrepared);State=NativeCoordinatorStateV1.Idle;}
                throw;
            }
        }
        static void Require<T>(NativeStageProductV1<T> product,NativeStageContextV1 context)
        {if(product==null)throw new InvalidDataException("A native stage returned no real same-frame product.");product.Require(context);}
        public void CompleteAfterGpuBarrier()
        {
            if(disposed||pendingContext==null||(State!=NativeCoordinatorStateV1.AwaitingGpuCompletion&&State!=NativeCoordinatorStateV1.FaultedAwaitingGpuCompletion))throw new InvalidOperationException("No recorded GPU frame can be completed.");
            // A failing barrier preserves the pending lock and valid resources.
            stages.CompleteAfterGpuBarrier(pendingPrepared,pendingContext.Stamp);
            if(State==NativeCoordinatorStateV1.AwaitingGpuCompletion&&LatestRecorded!=null)lastCompleted=pendingContext.Stamp;
            pendingContext.Invalidate();pendingContext=null;pendingPrepared=default(TPrepared);LatestRecorded=null;State=NativeCoordinatorStateV1.Idle;
        }
        void RequireIdle(){if(disposed)throw new ObjectDisposedException(GetType().Name);if(State!=NativeCoordinatorStateV1.Idle)throw new InvalidOperationException("A native frame is preparing or GPU use is still pending.");}
        public void Dispose(){if(disposed)return;RequireIdle();Detach();disposed=true;}
    }
}

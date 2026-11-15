using System;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchDoFRuntimeAdapterV1;
using HoShader.ZMDURP.ResearchNativeSizePostV1;
using HoShader.ZMDURP.ResearchBloomDisplayRuntimeV1;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    public enum NativeConfiguredPostModeV2 { NoPost=0,DoF117Raw=1,NativeSizeNoUpscaleFP16=2,NativeSizeBloom352=3 }
    public sealed class NativeConfiguredPostSubmissionV2
    {
        public readonly NativeConfiguredImmutableFrameV2 ConfiguredFrame;public readonly byte[] CurrentGlobal;
        public NativeDoFSamePacketSubmissionV1 DoF{get;internal set;}public NativeBloomDisplaySubmissionV1 Bloom{get;internal set;}public NativeNoUpscaleCurrentFp16V1 Fp16{get;internal set;}
        public bool FullyRecorded{get;internal set;}public bool ActualLastReaderBarrierCompleted{get;internal set;}public bool HistoryPromoted{get;internal set;}
        public RenderTexture Display{get;internal set;}public bool ExplicitExtendedConfigurationCut{get;internal set;}
        internal NativeConfiguredPostSubmissionV2(NativeConfiguredImmutableFrameV2 frame,byte[] currentGlobal){ConfiguredFrame=frame;CurrentGlobal=(byte[])currentGlobal.Clone();}
    }
    /// <summary>Single serialized post owner with an explicit extended configured
    /// identity bridge to unchanged original-stamp adapters. Completion covers the
    /// final downstream readback before any upstream coordinator lease is ended.</summary>
    public sealed class EndfieldNativeConfiguredPostV2
    {
        readonly NativeConfiguredPostModeV2 mode;readonly EndfieldNativeDoFSamePacketRuntimeAdapterV1 dof;readonly EndfieldNativeSizeNoUpscaleBridgeV1 bridge;readonly EndfieldNativeSamePacketBloomDisplayAdapterV1 bloom;readonly NativePostEnvironmentModeV1 environment;
        NativeConfiguredPostSubmissionV2 pending,last;bool disposed;
        public NativeConfiguredPostSubmissionV2 Pending=>pending;public NativeConfiguredPostSubmissionV2 LastCompleted=>last;
        public NativeDoFSamePacketSubmissionV1 PendingDoF=>pending?.DoF??dof?.PendingSubmission;
        public NativeConfiguredPostModeV2 Mode=>mode;public RenderTexture CurrentCompletedDisplay=>last?.Display;
        public string DoFConfigurationSha256=>dof?.ConfigurationSha256;public bool IsGpuUsePending=>pending!=null||dof?.IsGpuUsePending==true||bridge?.IsGpuUsePending==true||bloom?.IsGpuUsePending==true;
        public EndfieldNativeConfiguredPostV2(NativeConfiguredPostModeV2 selected,ComputeShader[] fiveDoF,NativeDoFCapturedProfileV1 profile,ComputeShader nativeSizeTransfer,EndfieldNativeSamePacketBloomDisplayAdapterV1 explicitBloom,NativePostEnvironmentModeV1 explicitEnvironment)
        {
            if(!Enum.IsDefined(typeof(NativeConfiguredPostModeV2),selected)||!Enum.IsDefined(typeof(NativePostEnvironmentModeV1),explicitEnvironment))throw new ArgumentOutOfRangeException("Explicit post/environment choice required.");mode=selected;environment=explicitEnvironment;bloom=explicitBloom;
            if(mode!=NativeConfiguredPostModeV2.NoPost)dof=new EndfieldNativeDoFSamePacketRuntimeAdapterV1(fiveDoF,profile,NativeDoFInputTransportV1.PointDepthMotionWithOwnedR11Copies);
            if((int)mode>=(int)NativeConfiguredPostModeV2.NativeSizeNoUpscaleFP16)bridge=new EndfieldNativeSizeNoUpscaleBridgeV1(nativeSizeTransfer,2560,1600);
            if(mode==NativeConfiguredPostModeV2.NativeSizeBloom352&&bloom==null)throw new ArgumentNullException(nameof(explicitBloom));
        }
        public NativeConfiguredPostSubmissionV2 Record(CommandBuffer commands,NativeConfiguredImmutableFrameV2 configured,NativeImmutableFrameV1 frame,NativeGpuFrameStampV1 stamp,byte[] currentGlobal,RenderTexture hdr,RenderTexture motion,RenderTexture depth)
        {
            if(disposed||IsGpuUsePending||commands==null||configured==null||currentGlobal?.Length!=3328)throw new InvalidOperationException("One current configured post stream after a real prior completion required.");configured.RequireOriginal(frame);frame.Stamp.Require(stamp);
            var ticket=new NativeConfiguredPostSubmissionV2(configured,currentGlobal);pending=ticket;
            bool link=last!=null&&last.HistoryPromoted&&configured.OriginalStamp.SourceFrame==last.ConfiguredFrame.OriginalStamp.SourceFrame+1&&configured.PreviousConfiguredStateSha256==last.ConfiguredFrame.CurrentConfiguredStateSha256&&configured.CurrentHistoryConfigurationSha256==last.ConfiguredFrame.CurrentHistoryConfigurationSha256;
            ticket.ExplicitExtendedConfigurationCut=configured.ConfigurationChanged||!link;
            if(mode==NativeConfiguredPostModeV2.NoPost){ticket.Display=hdr;ticket.FullyRecorded=true;return ticket;}
            ticket.DoF=dof.Record(commands,frame,stamp,currentGlobal,hdr,motion,depth,ticket.ExplicitExtendedConfigurationCut);ticket.Display=ticket.DoF.Product117.Require(stamp);
            if((int)mode>=(int)NativeConfiguredPostModeV2.NativeSizeNoUpscaleFP16){ticket.Fp16=NativeNoUpscaleCurrentFp16V1.RecordBridge(commands,stamp,ticket.DoF.Product117,bridge);ticket.Display=ticket.Fp16.Require(stamp);}
            if(mode==NativeConfiguredPostModeV2.NativeSizeBloom352){ticket.Bloom=bloom.Record(commands,frame,stamp,currentGlobal,ticket.Fp16,environment);ticket.Display=ticket.Bloom.LinearGuiPreview.Require(stamp);}
            ticket.FullyRecorded=true;return ticket;
        }
        public void CompleteOrAbandonAfterActualBarrier(Action genuineBarrierAfterLastReader)
        {
            if(disposed||pending==null||genuineBarrierAfterLastReader==null)throw new InvalidOperationException("Current configured post owner and actual final reader barrier required.");var ticket=pending;genuineBarrierAfterLastReader();ticket.ActualLastReaderBarrierCompleted=true;
            Action verify=()=>{if(!ticket.ActualLastReaderBarrierCompleted||!ReferenceEquals(pending,ticket))throw new InvalidOperationException("The same genuine final-reader barrier was not completed.");};
            bool promote=ticket.FullyRecorded;
            if(bloom?.PendingSubmission!=null){var bp=bloom.PendingSubmission;if(promote&&bp.State==NativeBloomDisplaySubmissionStateV1.Recorded)bloom.Complete(bp,verify);else{bloom.AbandonPendingAfterGpuBarrier(bp,verify);promote=false;}}
            if(bridge?.IsGpuUsePending==true){verify();bridge.AcknowledgeGpuCompletion();}
            if(dof?.PendingSubmission!=null){var dp=dof.PendingSubmission;if(promote&&dp.State==NativeDoFSubmissionStateV1.Recorded)dof.CompleteHistory(dp,verify);else{dof.AbandonPendingAfterGpuBarrier(dp,verify);promote=false;}}
            ticket.HistoryPromoted=promote;if(promote)last=ticket;pending=null;
        }
        public void ShutdownAfterActualLastReaderBarrier(Action genuineBarrier)
        {
            if(disposed)return;if(genuineBarrier==null)throw new ArgumentNullException(nameof(genuineBarrier));genuineBarrier();bool completed=true;Action verify=()=>{if(!completed)throw new InvalidOperationException("Shutdown final reader barrier missing.");};
            bloom?.ShutdownAfterGpuBarrier(verify);if(bridge?.IsGpuUsePending==true)bridge.AcknowledgeGpuCompletion();dof?.ShutdownAfterGpuBarrier(verify);bloom?.Dispose();bridge?.Dispose();dof?.Dispose();pending=null;last=null;disposed=true;
        }
        public void DisposeBeforeAnyRecording()
        {
            if(disposed)return;if(pending!=null||last!=null||IsGpuUsePending)throw new InvalidOperationException("No-work constructor cleanup cannot release any recorded owner.");bloom?.Dispose();bridge?.Dispose();dof?.Dispose();disposed=true;
        }
    }
}

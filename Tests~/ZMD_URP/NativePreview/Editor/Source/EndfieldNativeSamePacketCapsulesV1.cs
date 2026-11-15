using System;
using HoShader.ZMDURP.ResearchDynamicCapsuleV1;

namespace HoShader.ZMDURP.ResearchAnimatedCoordinatorV1
{
    /// <summary>Cannot accept precomputed/captured capsule output. Derives raw
    /// capsule constants from this immutable FrameReady packet's current pose.
    /// Original-game numeric and native-manager culling gates remain false.</summary>
    public sealed class NativeSamePacketCapsulesV1
    {
        public NativeGpuFrameStampV1 Stamp{get;}
        public string ConstantsSha256{get;}
        public string LocalContractSha256{get;}
        public string SelectionProvenance{get;}
        public bool OriginalCapturedNumericGatePassed=>false;
        public bool NativeRuntimeCullOrderRecovered=>false;
        readonly byte[] constants;readonly int[] selection;
        NativeSamePacketCapsulesV1(NativeImmutableFrameV1 frame,EndfieldNativeDynamicCapsuleWriterV1 writer,int[] explicitSelection,string selectionProvenance)
        {
            if(frame==null||writer==null)throw new ArgumentNullException("A real immutable source frame and pinned source-local capsule writer are required.");
            var source=frame.CopyProviderInputs();Stamp=frame.Stamp;Stamp.Require(NativeGpuFrameStampV1.Create(source,Stamp.CameraInstanceId));
            var emitted=writer.EmitSelected(source.current,explicitSelection,selectionProvenance);emitted.RequireSamePose(source.current);
            constants=emitted.CopyPhysicalConstants();selection=emitted.CopySourceSelection();ConstantsSha256=NativeGpuFrameStampV1.Hash(constants);
            LocalContractSha256=emitted.LocalContractSha256;SelectionProvenance=emitted.SelectionProvenance;
        }
        public static NativeSamePacketCapsulesV1 Emit(NativeImmutableFrameV1 frame,EndfieldNativeDynamicCapsuleWriterV1 writer,int[] explicitSelection,string selectionProvenance)=>new NativeSamePacketCapsulesV1(frame,writer,explicitSelection,selectionProvenance);
        public byte[] CopyPhysicalConstants()=>(byte[])constants.Clone();
        public int[] CopySourceSelection()=>(int[])selection.Clone();
        public void Require(NativeGpuFrameStampV1 expected)=>Stamp.Require(expected);
    }
}

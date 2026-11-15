using System;
using System.IO;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using HoShader.ZMDURP.ResearchAnimatedPunctualV1;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP.ResearchAnimatedGpuStagesV2
{
    /// <summary>Strict reference-bound CPU/GPU adapter of the real independent
    /// sixteen-draw punctual producer. Freeze invokes only the pure emitter;
    /// neither a capture atlas nor a relabelled foreign packet is accepted.</summary>
    public sealed class EndfieldNativePunctualStagePortV2:INativePunctualStagePortV2
    {
        readonly EndfieldNativePunctualCasterPacketEmitterV1 emitter;
        readonly EndfieldNativePunctualCasterAtlasV1 producer;
        EndfieldNativePunctualCasterPacketEmitterV1.FrozenPunctualInputs frozen;
        NativePunctualCpuPacketV2 prepared;bool disposed;
        public bool IsGpuUsePending=>producer.IsGpuUsePending;
        public RenderTexture NativeDepthAtlasForReadback=>producer.NativeDepthAtlasForReadback;
        public EndfieldNativePunctualStagePortV2(EndfieldNativePunctualCasterPacketEmitterV1 cpuEmitter,EndfieldNativePunctualCasterAtlasV1 actualProducer)
        {emitter=cpuEmitter??throw new ArgumentNullException(nameof(cpuEmitter));producer=actualProducer??throw new ArgumentNullException(nameof(actualProducer));}
        public NativePunctualCpuPacketV2 Freeze(NativeImmutableFrameV1 frame)
        {Idle();var result=emitter.Freeze(frame);result.Require(frame.Stamp);var packet=new NativePunctualCpuPacketV2(result.Stamp,result.CopyConstants(),result.CopyPalette(),result.FixedSourceWorldLightQualification);frozen=result;prepared=packet;return packet;}
        public RenderTexture UploadAndRecord(CommandBuffer commands,NativePunctualCpuPacketV2 packet)
        {Idle();if(commands==null||!ReferenceEquals(prepared,packet)||frozen==null)throw new InvalidDataException("Use the exact private punctual Freeze result from the current stage Prepare.");frozen.Require(packet.Stamp);return producer.UploadAndRecord(commands,frozen);}
        public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected)
        {Alive();if(!producer.IsGpuUsePending||prepared==null||frozen==null)throw new InvalidOperationException("No current stamped punctual GPU work is pending.");prepared.Stamp.Require(expected);producer.AcknowledgeGpuCompletion(expected);frozen=null;prepared=null;}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}void Idle(){Alive();if(producer.IsGpuUsePending)throw new InvalidOperationException("Retain every punctual draw allocation until the actual shared GPU barrier completes.");}
        public void Dispose(){if(disposed)return;Idle();producer.Dispose();frozen=null;prepared=null;disposed=true;}
    }
}

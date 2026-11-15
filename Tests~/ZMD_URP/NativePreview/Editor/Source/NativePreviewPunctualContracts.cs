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

namespace HoShader.ZMDURP.ResearchAnimatedGpuStagesV2
{
    public sealed class NativePunctualCpuPacketV2
    {
        public readonly NativeGpuFrameStampV1 Stamp;public readonly string FixedSourceLightsQualification;
        readonly byte[][][] constants;readonly byte[] palette;
        public NativePunctualCpuPacketV2(NativeGpuFrameStampV1 stamp,byte[][][] source16Constants,byte[] fullPalette,string fixedSourceLightsQualification)
        {if(stamp==null||source16Constants?.Length!=16||fullPalette?.Length!=8413184||string.IsNullOrWhiteSpace(fixedSourceLightsQualification))throw new ArgumentException("All16 same-packet punctual caster windows and explicit fixed source lights required.");Stamp=stamp;constants=source16Constants.Select(r=>r.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();palette=(byte[])fullPalette.Clone();FixedSourceLightsQualification=fixedSourceLightsQualification;if(NativeGpuFrameStampV1.Hash(palette)!=stamp.PaletteSha256)throw new InvalidDataException("Punctual palette is not from this frame.");}
        public byte[][][] CopyConstants()=>constants.Select(r=>r.Select(b=>(byte[])b.Clone()).ToArray()).ToArray();public byte[] CopyPalette()=>(byte[])palette.Clone();
    }
    /// <summary>Mandatory actual native16-caster producer. Implementations must
    /// raster real D16 and GPU-Load bridge to R16; capture atlas upload is excluded.
    /// The standalone original punctual oracle/old image is never a live product.</summary>
    public interface INativePunctualStagePortV2:IDisposable
    {
        bool IsGpuUsePending{get;}
        RenderTexture NativeDepthAtlasForReadback{get;}
        NativePunctualCpuPacketV2 Freeze(NativeImmutableFrameV1 frame);
        RenderTexture UploadAndRecord(CommandBuffer commands,NativePunctualCpuPacketV2 packet);
        void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected);
    }
}

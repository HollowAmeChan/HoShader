using System;
using System.Collections.Generic;
using FileId=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId;

namespace HoShader.ZMDURP.ResearchAnimatedContinuousDoFEditorV2c
{
    [Serializable] public sealed class NativeOutlineOutputV3{public string name,storageFormat;public int width,height;public FileId file;}
    [Serializable] public sealed class NativeOutlineBoundaryV3{public string name;public int sourceEvent;public NativeOutlineOutputV3[] outputs;}
    [Serializable] public sealed class NativeOutlineBoundaryContainerV3{public NativeOutlineBoundaryV3[] boundaries;}
    [Serializable] public sealed class NativeOutlineConstantExportV3{public string stage,name;public int slot;public FileId file;}
    [Serializable] public sealed class NativeOutlineDrawExportV3{public int @event;public NativeOutlineConstantExportV3[] constants;}
    [Serializable] public sealed class NativeOutlineRendererMapV3{public int @event,matchingPreGBEvent,sourceBoneCount;public string name;public uint currentBaseRow,previousBaseRow;}
    [Serializable] public sealed class NativeOutlineFrameExportV3
    {
        public string schema="endfield-dynamic-outline-frame-export-v1";
        public int ordinal,camera;public long sourceFrame,previousFrame;
        public string packetSha256,currentGpuStateSha256,previousGpuStateSha256,configuredPacketSha256,currentConfiguredStateSha256,previousConfiguredStateSha256,paletteSha256;
        public FileId completePalette,outlineBoundaryReceipt;public NativeOutlineDrawExportV3[] draws;public NativeOutlineRendererMapV3[] rendererMaps;public NativeOutlineBoundaryV3[] boundaries;
    }
    [Serializable] public sealed class NativeOutlineSessionExportV3
    {
        public string schema="endfield-dynamic-outline-session-export-v1";
        public string qualification="ACTUAL_CURRENT_NATIVE_OUTLINE_INPUTS_AND_RAW_BOUNDARIES_REQUIRE_INDEPENDENT_ORIGINAL_DXBC_ORACLE";
        public bool originalDynamicStrictRasterAccepted=false,wholeSceneAccepted=false;
        public FileId sourceSession,sourceClosureManifest,dataSetManifest,proofPins;
        public List<NativeOutlineFrameExportV3> frames=new List<NativeOutlineFrameExportV3>();
    }
}

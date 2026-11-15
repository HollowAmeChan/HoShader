using System;
using System.Linq;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;

namespace HoShader.ZMDURP.ResearchAnimatedCoordinatorV1
{
    /// <summary>Owns one private snapshot of FrameReady data. Each stage receives
    /// a disposable independent managed copy; no provider or sibling stage can
    /// change the canonical frame or another stage's constants/palette.</summary>
    public sealed class NativeImmutableFrameV1
    {
        readonly NativeAnimatedFramePacketV1 source;
        public NativeGpuFrameStampV1 Stamp{get;}
        public NativeImmutableFrameV1(NativeAnimatedFramePacketV1 providerPacket,int cameraInstanceId)
        {NativeGpuFrameStampV1.Create(providerPacket,cameraInstanceId);source=Clone(providerPacket);Stamp=NativeGpuFrameStampV1.Create(source,cameraInstanceId);}
        public NativeAnimatedFramePacketV1 CopyProviderInputs()=>Clone(source);
        static NativeFramePoseV1 Pose(NativeFramePoseV1 p)
        {var n=new NativeFramePoseV1{stamp=p.stamp,cameraIdentity=p.cameraIdentity,actorWorld=new NativeMatrixV1(p.actorWorld.Columns())};foreach(var b in p.sourceBoneWorld)n.sourceBoneWorld.Add(b.Key,new NativeMatrixV1(b.Value.Columns()));return n;}
        static NativeCameraFrameV1 Camera(NativeCameraFrameV1 c)=>new NativeCameraFrameV1{stamp=c.stamp,cameraIdentity=c.cameraIdentity,relativeViewProjection=new NativeMatrixV1(c.relativeViewProjection.Columns()),origin=(double[])c.origin.Clone(),jitter=(double[])c.jitter.Clone()};
        static NativeAnimatedFramePacketV1 Clone(NativeAnimatedFramePacketV1 p)=>new NativeAnimatedFramePacketV1
        {
            current=Pose(p.current),previous=Pose(p.previous),currentCamera=Camera(p.currentCamera),previousCamera=Camera(p.previousCamera),
            packed=new NativePackedFrameV1{palette=(byte[])p.packed.palette.Clone(),usedRows=p.packed.usedRows,currentStamp=p.packed.currentStamp,previousStamp=p.packed.previousStamp,cameraIdentity=p.packed.cameraIdentity,
                renderers=p.packed.renderers.Select(r=>new NativeRendererFrameV1{rendererName=r.rendererName,ready=r.ready,currentBaseRow=r.currentBaseRow,previousBaseRow=r.previousBaseRow,sourceBoneCount=r.sourceBoneCount,missingIdentities=r.missingIdentities==null?new string[0]:(string[])r.missingIdentities.Clone()}).ToArray()},
            unityFrame=p.unityFrame,animatorState=p.animatorState,realtime=p.realtime,animatorNormalizedTime=p.animatorNormalizedTime,animatorClips=p.animatorClips==null?new string[0]:(string[])p.animatorClips.Clone()
        };
    }
}

using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;

namespace HoShader.ZMDURP.ResearchAnimatedCoordinatorV1
{
    /// <summary>Canonical identity of actual float32 rows consumed by the native
    /// shaders, float32 bone-world inputs to the capsule producer, and the entire
    /// raw current/previous palette. No serialized double
    /// representation, JsonUtility formatting, captured depth, or history image
    /// contributes to this identity. This type creates no Unity/GPU objects.</summary>
    public sealed class NativeGpuFrameStampV1
    {
        public readonly int CameraInstanceId;
        public readonly long SourceFrame,PreviousSourceFrame;
        public readonly string CurrentGpuStateSha256,PreviousGpuStateSha256,PaletteSha256,PacketSha256;
        NativeGpuFrameStampV1(int camera,NativeAnimatedFramePacketV1 p)
        {
            CameraInstanceId=camera;SourceFrame=p.current.stamp;PreviousSourceFrame=p.previous.stamp;
            PaletteSha256=Hash(p.packed.palette);
            CurrentGpuStateSha256=State(p,false);PreviousGpuStateSha256=State(p,true);
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s,new UTF8Encoding(false),true))
            {
                w.Write("endfield-native-gpu-frame-stamp-v1");w.Write(camera);w.Write(SourceFrame);w.Write(PreviousSourceFrame);
                w.Write(CurrentGpuStateSha256);w.Write(PreviousGpuStateSha256);w.Write(PaletteSha256);w.Write(p.packed.palette.Length);
                w.Flush();PacketSha256=Hash(s.ToArray());
            }
        }
        public static NativeGpuFrameStampV1 Create(NativeAnimatedFramePacketV1 p,int camera)
        {
            string expected="real-animator-camera:"+camera;
            if(camera==0||p?.current==null||p.previous==null||p.currentCamera==null||p.previousCamera==null||p.packed?.palette==null
                ||p.current.stamp<=p.previous.stamp||p.previous.stamp<0||p.packed.currentStamp!=p.current.stamp||p.packed.previousStamp!=p.previous.stamp
                ||p.currentCamera.stamp!=p.current.stamp||p.previousCamera.stamp!=p.previous.stamp
                ||new[]{p.current.cameraIdentity,p.previous.cameraIdentity,p.currentCamera.cameraIdentity,p.previousCamera.cameraIdentity,p.packed.cameraIdentity}.Any(x=>x!=expected)
                ||p.packed.palette.Length!=8413184||p.packed.renderers==null||p.packed.renderers.Length!=12
                ||p.current.sourceBoneWorld.Count!=315||p.previous.sourceBoneWorld.Count!=315
                ||!p.current.sourceBoneWorld.Keys.OrderBy(k=>k,StringComparer.Ordinal).SequenceEqual(p.previous.sourceBoneWorld.Keys.OrderBy(k=>k,StringComparer.Ordinal))
                ||p.packed.renderers.Any(r=>r==null||!r.ready)||p.packed.renderers.Select(r=>r.rendererName).Distinct(StringComparer.Ordinal).Count()!=12
                ||p.packed.renderers.Sum(r=>r.sourceBoneCount)!=400)
                throw new InvalidDataException("A genuine complete original12-renderer same-camera packet is required.");
            int nextRow=0;
            foreach(var r in p.packed.renderers)
            {
                long bytes=checked((3L+3L*r.sourceBoneCount)*16L);
                int count=checked(3+3*r.sourceBoneCount);
                if(r.sourceBoneCount<=0||r.currentBaseRow!=nextRow||r.previousBaseRow!=nextRow+count||(long)r.currentBaseRow*16+bytes>p.packed.palette.Length||(long)r.previousBaseRow*16+bytes>p.packed.palette.Length)
                    throw new InvalidDataException("Native renderer palette range exceeds the immutable frame.");
                nextRow=checked(nextRow+2*count);
            }
            if(p.packed.usedRows!=nextRow)throw new InvalidDataException("Native original source-order palette extent differs from the packet.");
            return new NativeGpuFrameStampV1(camera,p);
        }
        public void Require(NativeGpuFrameStampV1 other)
        {
            if(other==null||CameraInstanceId!=other.CameraInstanceId||SourceFrame!=other.SourceFrame||PreviousSourceFrame!=other.PreviousSourceFrame||PacketSha256!=other.PacketSha256)
                throw new InvalidDataException("Different camera, current/previous frame, or GPU-consumed packet.");
        }
        static string State(NativeAnimatedFramePacketV1 p,bool previous)
        {
            var pose=previous?p.previous:p.current;
            // Emission is shared with the physically gated native VS producer.
            byte[] camera=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(new byte[1536],p.currentCamera,p.previousCamera);
            byte[] jitter=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(new byte[3328],previous?p.previousCamera:p.currentCamera);
            using(var s=new MemoryStream())using(var w=new BinaryWriter(s,new UTF8Encoding(false),true))
            {
                w.Write("endfield-native-gpu-state-v1");w.Write(pose.stamp);w.Write(pose.cameraIdentity);
                w.Write(camera,previous?912:512,64);w.Write(camera,previous?1296:704,12);w.Write(jitter,312,8);
                // Capsule production consumes these source-world matrices after
                // the same explicit float32 conversion, independently of skin
                // bindposes. Pin them without any raw-double serialization.
                w.Write(pose.sourceBoneWorld.Count);
                foreach(var bone in pose.sourceBoneWorld.OrderBy(b=>b.Key,StringComparer.Ordinal))
                {w.Write(bone.Key);foreach(float value in bone.Value.FloatColumns())w.Write(value);}
                foreach(var r in p.packed.renderers.OrderBy(r=>r.rendererName,StringComparer.Ordinal))
                {
                    byte[] instance=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(new byte[256],r,p.current,p.previous);
                    // A logical current state must equal the next packet's
                    // previous state despite occupying the separate prior-pose
                    // storage region. The full PacketSha still pins every byte
                    // and the validated deterministic original row layout.
                    w.Write(r.rendererName);w.Write(r.sourceBoneCount);
                    w.Write(instance,previous?96:0,64);
                    int begin=checked((int)(previous?r.previousBaseRow:r.currentBaseRow)*16),count=checked((3+3*r.sourceBoneCount)*16);
                    w.Write(p.packed.palette,begin,count);
                }
                w.Flush();return Hash(s.ToArray());
            }
        }
        public static string Hash(byte[] data){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");}
    }
}

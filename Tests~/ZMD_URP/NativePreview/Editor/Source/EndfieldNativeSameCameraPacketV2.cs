using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using HoShader.ZMD.Research;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using UnityEngine;
using UnityEngine.Rendering;
using FileId=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId;
using Row=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.Row;

namespace HoShader.ZMDURP.ResearchAnimatedPipelineV2
{
    /// <summary>A native camera/pose state identity. No GPU resource can change its
    /// camera or sequence by being relabelled as a different pipeline stage.</summary>
    public sealed class NativeSameCameraStampV2
    {
        public readonly int CameraInstanceId;
        public readonly ulong SourceFrame,PreviousSourceFrame;
        public readonly string CameraIdentity,CurrentStateSha256,PreviousStateSha256,PacketSha256;
        internal NativeSameCameraStampV2(int camera,NativeAnimatedFramePacketV1 packet,string packetSha)
        {
            if(camera==0||packet==null||packet.current==null||packet.previous==null||packet.currentCamera==null||packet.previousCamera==null)
                throw new ArgumentException("Complete genuine current/previous native camera packet required.");
            CameraIdentity="real-animator-camera:"+camera;
            if(packet.current.stamp<=packet.previous.stamp||packet.previous.stamp<0||new[]{packet.current.cameraIdentity,packet.previous.cameraIdentity,packet.currentCamera.cameraIdentity,packet.previousCamera.cameraIdentity}.Any(x=>x!=CameraIdentity)
                ||packet.currentCamera.stamp!=packet.current.stamp||packet.previousCamera.stamp!=packet.previous.stamp)
                throw new InvalidDataException("Cannot borrow previous camera/pose or relabel an unrelated camera.");
            CameraInstanceId=camera;SourceFrame=checked((ulong)packet.current.stamp);PreviousSourceFrame=checked((ulong)packet.previous.stamp);PacketSha256=packetSha;
            CurrentStateSha256=StateHash(packet.current,packet.currentCamera);PreviousStateSha256=StateHash(packet.previous,packet.previousCamera);
        }
        public void RequireSame(NativeSameCameraStampV2 other)
        {
            if(other==null||CameraInstanceId!=other.CameraInstanceId||SourceFrame!=other.SourceFrame||PreviousSourceFrame!=other.PreviousSourceFrame||PacketSha256!=other.PacketSha256||CurrentStateSha256!=other.CurrentStateSha256||PreviousStateSha256!=other.PreviousStateSha256)
                throw new InvalidDataException("All stage products must originate from the exact immutable native packet.");
        }
        static string StateHash(NativeFramePoseV1 pose,NativeCameraFrameV1 camera)
        {
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream,new System.Text.UTF8Encoding(false),true))
            {
                writer.Write("endfield-native-camera-pose-state-v1");writer.Write(pose.cameraIdentity);writer.Write(pose.stamp);
                foreach(double v in pose.actorWorld.Columns())writer.Write(v);
                foreach(var bone in pose.sourceBoneWorld.OrderBy(x=>x.Key,StringComparer.Ordinal)){writer.Write(bone.Key);foreach(double v in bone.Value.Columns())writer.Write(v);}
                foreach(double v in camera.relativeViewProjection.Columns())writer.Write(v);foreach(double v in camera.origin)writer.Write(v);foreach(double v in camera.jitter)writer.Write(v);
                writer.Flush();return EndfieldNativeSameCameraPacketV2.Hash(stream.ToArray());
            }
        }
    }

    /// <summary>Owns cloned raw CBs and the one full genuine current/previous
    /// palette. Captured images/depth are never accepted as frame products.</summary>
    public sealed class EndfieldNativeSameCameraPacketV2
    {
        public readonly NativeSameCameraStampV2 Stamp;
        readonly byte[][][] constants;
        readonly byte[] palette;
        internal EndfieldNativeSameCameraPacketV2(NativeAnimatedFramePacketV1 packet,int camera,Row[] originalRows,string[] rendererNames)
        {
            if(originalRows==null||originalRows.Length!=8||rendererNames?.Length!=8||!originalRows.Select(r=>r.@event).SequenceEqual(Enumerable.Range(42,8)))throw new ArgumentException("All original ordered native42-49 contracts required.");
            if(packet?.packed?.palette==null||packet.packed.palette.Length!=8413184||packet.packed.renderers?.Length!=12||packet.packed.renderers.Any(r=>!r.ready)||packet.packed.renderers.Sum(r=>r.sourceBoneCount)!=400
                ||packet.packed.currentStamp!=packet.current.stamp||packet.packed.previousStamp!=packet.previous.stamp||packet.packed.cameraIdentity!=packet.current.cameraIdentity)
                throw new InvalidDataException("All12 source renderers/all400 source palette slots must be ready.");
            constants=new byte[8][][];palette=(byte[])packet.packed.palette.Clone();
            for(int d=0;d<8;d++)
            {
                var row=originalRows[d];constants[d]=EmitStrictPreGbConstants(packet,rendererNames[d],row);
            }
            using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
            {
                writer.Write("endfield-native-immutable-pre-gbuffer-packet-v1");writer.Write(camera);writer.Write(packet.current.stamp);writer.Write(packet.previous.stamp);
                writer.Write(palette.Length);writer.Write(palette);foreach(var draw in constants)foreach(var raw in draw){writer.Write(raw.Length);writer.Write(raw);}
                writer.Flush();Stamp=new NativeSameCameraStampV2(camera,packet,Hash(stream.ToArray()));
            }
        }
        static byte[][] EmitStrictPreGbConstants(NativeAnimatedFramePacketV1 packet,string rendererName,Row row)
        {
            var originals=row.constants.Select(c=>Read(c.data)).ToArray();var result=originals.Select(b=>(byte[])b.Clone()).ToArray();
            int Index(string stage,int slot)
            {var found=Enumerable.Range(0,row.constants.Length).Where(i=>row.constants[i].stage==stage&&row.constants[i].slot==slot).ToArray();if(found.Length!=1)throw new InvalidDataException("Exact original constant slot required.");return found[0];}
            var ps=row.constants.Where(c=>c.stage=="ps").OrderBy(c=>c.slot).ToArray();bool extended=row.@event==46||row.@event==47;
            if(!ps.Select(c=>c.slot).SequenceEqual(Enumerable.Range(0,extended?4:3)))throw new InvalidDataException("Unexpected original PreGB PS layout.");
            foreach(var c in ps)
            {int v=Index("vs",extended?c.slot:c.slot+1),p=Index("ps",c.slot);if(!originals[v].SequenceEqual(originals[p])||row.constants[v].capturedBytes!=row.constants[p].capturedBytes)throw new InvalidDataException("Strict original full-window PS/VS alias changed: "+row.@event+"/"+c.slot);}
            var renderer=packet.packed.renderers.Single(r=>r.rendererName==rendererName);if(!renderer.ready)throw new InvalidDataException("Original renderer is not fully mapped.");
            int vs0=Index("vs",0),vs1=Index("vs",1),vs2=Index("vs",2);
            result[vs0]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB0(originals[vs0],packet.currentCamera,packet.previousCamera);
            result[vs1]=EndfieldNativeAnimatedFrameCoreV1.EmitCameraCB1(originals[vs1],packet.currentCamera);
            result[vs2]=EndfieldNativeAnimatedFrameCoreV1.EmitInstance(originals[vs2],renderer,packet.current,packet.previous);
            foreach(var c in ps)result[Index("ps",c.slot)]=(byte[])result[Index("vs",extended?c.slot:c.slot+1)].Clone();
            return result;
        }
        public byte[] CopyPalette()=>(byte[])palette.Clone();
        public byte[][] CopyDrawConstants(int draw)=>constants[draw].Select(b=>(byte[])b.Clone()).ToArray();
        public void RequireExactPreparedRows(Row[] rows)
        {
            if(rows?.Length!=8)throw new InvalidDataException("All same-snapshot rows required.");
            for(int d=0;d<8;d++)for(int c=0;c<constants[d].Length;c++)if(!constants[d][c].SequenceEqual(Read(rows[d].constants[c].data)))throw new InvalidDataException("CPU prepared snapshot CB differs from the real provider emitter.");
            if(rows.Any(r=>!Read(r.skinMatrices).SequenceEqual(palette)))throw new InvalidDataException("CPU prepared snapshot does not contain the same genuine palette.");
        }
        public static NativeAnimatedFramePacketV1 ReadExportedFrame(FileId file)
        {
            var f=JsonUtility.FromJson<EndfieldNativeAnimatedFrameBridgeV1.FrameEvidence>(System.Text.Encoding.UTF8.GetString(Read(file)));
            if(f==null||f.schema!="endfield-real-animator-native-input-frame-v1"||f.importedBindings?.Length!=315)throw new InvalidDataException("Genuine complete exported natural packet required.");
            if(Hash(File.ReadAllBytes(f.sourceBindingPath))!=f.sourceBindingSha256)throw new InvalidDataException("Original source bone/bindpose contract changed.");
            byte[] raw=File.ReadAllBytes(f.palettePath);if(Hash(raw)!=f.paletteSha256||raw.Length!=f.paletteBytes)throw new InvalidDataException("Exported raw palette changed.");
            NativeFramePoseV1 Pose(EndfieldNativeAnimatedFrameBridgeV1.PoseEvidence e)
            {var p=new NativeFramePoseV1{stamp=e.stamp,cameraIdentity=e.cameraIdentity,actorWorld=new NativeMatrixV1(e.actorWorldColumnMajor)};foreach(var b in e.bones)p.sourceBoneWorld.Add(b.identity,new NativeMatrixV1(b.worldColumnMajor));return p;}
            NativeCameraFrameV1 Camera(EndfieldNativeAnimatedFrameBridgeV1.CameraEvidence e)=>new NativeCameraFrameV1{stamp=e.stamp,cameraIdentity=e.cameraIdentity,relativeViewProjection=new NativeMatrixV1(e.relativeViewProjectionColumnMajor),origin=(double[])e.origin.Clone(),jitter=(double[])e.jitter.Clone()};
            return new NativeAnimatedFramePacketV1{current=Pose(f.current),previous=Pose(f.previous),currentCamera=Camera(f.currentCamera),previousCamera=Camera(f.previousCamera),
                packed=new NativePackedFrameV1{palette=raw,usedRows=f.usedRows,currentStamp=f.current.stamp,previousStamp=f.previous.stamp,cameraIdentity=f.current.cameraIdentity,
                    renderers=f.renderers.Select(r=>new NativeRendererFrameV1{rendererName=r.rendererName,ready=r.ready,missingIdentities=r.missingIdentities,currentBaseRow=r.currentBaseRow,previousBaseRow=r.previousBaseRow,sourceBoneCount=r.sourceBoneCount}).ToArray()},
                unityFrame=f.unityFrame,realtime=f.realtime,animatorState=f.animatorState,animatorNormalizedTime=f.animatorNormalizedTime,animatorClips=f.animatorClips};
        }
        public static byte[] Read(FileId f)
        {if(f==null||!Path.IsPathRooted(f.path??""))throw new InvalidDataException("Frozen absolute source identity required.");byte[] b=File.ReadAllBytes(f.path);if(b.Length!=f.bytes||Hash(b)!=f.sha256)throw new InvalidDataException("Frozen source changed: "+f.path);return b;}
        public static string Hash(byte[] b){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(b)).Replace("-","");}
    }

    internal sealed class NativeFrameResourceLeaseV2
    {
        bool active=true;
        internal void Require(){if(!active)throw new InvalidOperationException("This frame lease completed; its reused textures may no longer be consumed under an old packet stamp.");}
        internal void Release(){Require();active=false;}
    }
    public sealed class NativeStampedTextureV2
    {
        public readonly NativeSameCameraStampV2 Stamp;
        readonly RenderTexture resource;
        readonly NativeFrameResourceLeaseV2 lease;
        public RenderTexture Resource{get{lease.Require();return resource;}}
        public readonly string Producer;
        internal NativeStampedTextureV2(NativeSameCameraStampV2 stamp,RenderTexture resource,string producer,NativeFrameResourceLeaseV2 owner)
        {if(stamp==null||resource==null||!resource.IsCreated()||string.IsNullOrEmpty(producer)||owner==null)throw new ArgumentException("Actual created resource and producer required.");Stamp=stamp;this.resource=resource;Producer=producer;lease=owner;}
        public RenderTexture Require(NativeSameCameraStampV2 stamp){Stamp.RequireSame(stamp);return Resource;}
    }

    public sealed class NativePreGbProductsV2
    {
        public readonly NativeSameCameraStampV2 Stamp;
        readonly NativeFrameResourceLeaseV2 lease=new NativeFrameResourceLeaseV2();
        public readonly NativeStampedTextureV2[] Colors;
        public readonly NativeStampedTextureV2 FullDepthStencil,FullCopiedDepth,HalfDepthStencil;
        internal NativePreGbProductsV2(NativeSameCameraStampV2 stamp,EndfieldNativeSceneInputTargetsV3 targets,EndfieldNativeSceneDepthBridgeCandidateV3 bridge)
        {
            Stamp=stamp;Colors=targets.Colors.Select((rt,i)=>new NativeStampedTextureV2(stamp,rt,"Native42-49.MRT"+i,lease)).ToArray();
            FullDepthStencil=new NativeStampedTextureV2(stamp,targets.DepthStencil,"Native42-49.D32S8",lease);FullCopiedDepth=new NativeStampedTextureV2(stamp,bridge.FullCopiedDepth,"Native58.R32.Load",lease);HalfDepthStencil=new NativeStampedTextureV2(stamp,bridge.HalfDepthStencil,"Native68.D32S8.Min2x2",lease);
        }
        internal void Release(){lease.Release();}
    }
}

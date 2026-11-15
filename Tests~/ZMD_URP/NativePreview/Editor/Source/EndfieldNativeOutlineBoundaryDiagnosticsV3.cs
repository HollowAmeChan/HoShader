using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedOutlinesV3
{
    /// <summary>Queues four actual same-stream5MRT/fullD32S8 snapshots.
    /// No Execute, Clear, material mutation or acceptance decision occurs here.
    /// Every raw is persisted before the root evaluates contributions/parity.</summary>
    public sealed class EndfieldNativeOutlineBoundaryDiagnosticsV3:IDisposable
    {
        [Serializable] public sealed class FileId { public string path,sha256;public long bytes; }
        [Serializable] public sealed class SavedOutput { public string name,storageFormat;public int width,height;public FileId file; }
        [Serializable] public sealed class Boundary { public string name;public int sourceEvent;public List<SavedOutput> outputs=new List<SavedOutput>(); }
        [Serializable] public sealed class Receipt
        {
            public string schema="endfield-outline-boundary-raw-receipt-v3",packetSha256,currentGpuStateSha256,previousGpuStateSha256,configuredPacketSha256,currentConfiguredStateSha256,previousConfiguredStateSha256;
            public long sourceFrame,previousFrame;public int camera,width,height;
            public bool ownerCommandStreamSubmitted,allSnapshotReadbacksCompleted,allRawPersistedBeforeAnyAcceptance;
            public bool originalParityAccepted=false,continuousOutlinesAccepted=false;
            public List<Boundary> boundaries=new List<Boundary>();
        }
        sealed class Snapshot
        {
            public readonly RenderTexture[] colors=new RenderTexture[5];public ComputeBuffer ds;
            public readonly byte[][] raw=new byte[7][];public int sourceEvent;public string name;
        }
        readonly ComputeShader helper;readonly int width,height;readonly List<Snapshot> snapshots=new List<Snapshot>();
        Receipt current;CommandBuffer ownerCommands;bool active,submitted,readbacksCompleted,persisted,disposed;
        public bool IsGpuUsePending=>active;
        public int RecordedBoundaryCount=>snapshots.Count;
        public bool AllSnapshotReadbacksCompleted=>readbacksCompleted;
        public bool IsCapturePersisted=>persisted;
        public string LastReceiptPath{get;private set;}
        public EndfieldNativeOutlineBoundaryDiagnosticsV3(ComputeShader exactNativeReadbackHelper,int fullWidth=2560,int fullHeight=1600)
        {
            helper=exactNativeReadbackHelper??throw new ArgumentNullException(nameof(exactNativeReadbackHelper));
            if(fullWidth!=2560||fullHeight!=1600)throw new ArgumentException("Exact native full-resolution2560x1600 outline targets required.");width=fullWidth;height=fullHeight;
            if(!helper.HasKernel("DumpNative"))throw new InvalidDataException("Established DumpNative depth/stencil helper required.");
        }
        public void BeginFrame(long sourceFrame,long previousFrame,int camera,string packetSha256,string currentGpuStateSha256,string previousGpuStateSha256,string configuredPacketSha256,string currentConfiguredStateSha256,string previousConfiguredStateSha256)
        {
            Alive();if(active||snapshots.Count!=0||sourceFrame!=previousFrame+1||previousFrame<0||camera==0)throw new InvalidOperationException("Release actual previous snapshot owners before starting one genuine adjacent frame.");
            foreach(var s in new[]{packetSha256,currentGpuStateSha256,previousGpuStateSha256,configuredPacketSha256,currentConfiguredStateSha256,previousConfiguredStateSha256})if(s==null||s.Length!=64||s.Any(c=>!Uri.IsHexDigit(c)))throw new InvalidDataException("Complete physical and configured frame hash identity required.");
            current=new Receipt{sourceFrame=sourceFrame,previousFrame=previousFrame,camera=camera,width=width,height=height,packetSha256=packetSha256,currentGpuStateSha256=currentGpuStateSha256,previousGpuStateSha256=previousGpuStateSha256,configuredPacketSha256=configuredPacketSha256,currentConfiguredStateSha256=currentConfiguredStateSha256,previousConfiguredStateSha256=previousConfiguredStateSha256};
            active=true;submitted=false;readbacksCompleted=false;persisted=false;LastReceiptPath=null;
        }
        public void Record(CommandBuffer commands,int sourceEvent,RenderTexture[] colors,RenderTexture fullDepthStencil)
        {
            Alive();if(!active||submitted||commands==null||(ownerCommands!=null&&!ReferenceEquals(ownerCommands,commands))||snapshots.Count>=4||sourceEvent!=49+snapshots.Count)throw new InvalidOperationException("Queue exactly before50/after50/after51/after52 in the same owner command buffer, before submitting it.");
            var formats=new[]{GraphicsFormat.B10G11R11_UFloatPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.A2B10G10R10_UNormPack32,GraphicsFormat.R8G8B8A8_SRGB};
            if(colors?.Length!=5||colors.Where((t,i)=>t==null||!t.IsCreated()||t.width!=width||t.height!=height||t.graphicsFormat!=formats[i]||t.antiAliasing!=1||t.mipmapCount!=1).Any()||fullDepthStencil==null||!fullDepthStencil.IsCreated()||fullDepthStencil.width!=width||fullDepthStencil.height!=height||fullDepthStencil.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||fullDepthStencil.stencilFormat!=GraphicsFormat.R8_UInt||fullDepthStencil.antiAliasing!=1)throw new InvalidDataException("Queue the actual same five native MRTs and fullD32S8, without format conversion.");
            ownerCommands=commands;var snapshot=new Snapshot{sourceEvent=sourceEvent,name=sourceEvent==49?"before50":"after"+sourceEvent};snapshots.Add(snapshot);
            for(int i=0;i<5;i++)
            {
                var d=colors[i].descriptor;d.depthStencilFormat=GraphicsFormat.None;d.stencilFormat=GraphicsFormat.None;d.enableRandomWrite=false;d.useMipMap=false;d.autoGenerateMips=false;d.mipCount=1;d.msaaSamples=1;d.memoryless=RenderTextureMemoryless.None;
                var copy=new RenderTexture(d){name="Outline current "+snapshot.name+" raw MRT"+i,hideFlags=HideFlags.HideAndDontSave,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,anisoLevel=0,mipMapBias=0};snapshot.colors[i]=copy;
                if(!copy.Create()||copy.graphicsFormat!=formats[i])throw new NotSupportedException("Exact outline snapshot target allocation failed.");commands.CopyTexture(colors[i],copy);
            }
            snapshot.ds=new ComputeBuffer(checked(width*height*2),4,ComputeBufferType.Structured);int kernel=helper.FindKernel("DumpNative");
            commands.SetComputeIntParams(helper,"_Size",width,height);commands.SetComputeTextureParam(helper,kernel,Shader.PropertyToID("_NativeDepth"),fullDepthStencil,0,RenderTextureSubElement.Depth);commands.SetComputeTextureParam(helper,kernel,Shader.PropertyToID("_NativeStencil"),fullDepthStencil,0,RenderTextureSubElement.Stencil);commands.SetComputeBufferParam(helper,kernel,"_NativeWords",snapshot.ds);commands.DispatchCompute(helper,kernel,(width+7)/8,(height+7)/8,1);
        }
        public void MarkOwnerCommandStreamSubmitted()
        {Alive();if(!active||submitted||snapshots.Count==0)throw new InvalidOperationException("Mark exactly once after the real owner ExecuteCommandBuffer.");submitted=true;current.ownerCommandStreamSubmitted=true;}
        public Receipt CaptureAndPersist(string freshDirectory)
        {
            Alive();if(!active||!submitted||persisted||snapshots.Count!=4)throw new InvalidOperationException("Exactly four actually submitted current snapshots must precede capture.");
            string folder=Path.GetFullPath(freshDirectory).TrimEnd('\\','/'),assets=Path.GetFullPath(Application.dataPath).TrimEnd('\\','/');
            if(folder.Equals(assets,StringComparison.OrdinalIgnoreCase)||folder.StartsWith(assets+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||Directory.Exists(folder)||File.Exists(folder))throw new IOException("Fresh raw evidence directory outside Assets required.");Directory.CreateDirectory(folder);
            // Requests are ordered after the submitted owner commands. Every
            // completed readback is a genuine hardware completion barrier for
            // its snapshot; no caller-supplied pass flag is trusted instead.
            foreach(var snapshot in snapshots)
            {
                for(int i=0;i<5;i++)
                {
                    var request=AsyncGPUReadback.Request(snapshot.colors[i],0);request.WaitForCompletion();if(!request.done||request.hasError)throw new IOException("Actual outline MRT snapshot readback failed.");snapshot.raw[i]=request.GetData<byte>().ToArray();if(snapshot.raw[i].Length!=width*height*4)throw new IOException("Physical native MRT snapshot extent differs.");
                }
                var ds=AsyncGPUReadback.Request(snapshot.ds);ds.WaitForCompletion();if(!ds.done||ds.hasError)throw new IOException("Actual outline D32/S8 snapshot readback failed.");var words=ds.GetData<uint>();if(words.Length!=width*height*2)throw new IOException("Physical fullDS snapshot extent differs.");
                snapshot.raw[5]=new byte[width*height*4];snapshot.raw[6]=new byte[width*height*4];
                // Raw evidence is explicitly little-endian uint32 storage.
                // Split without allocating two temporary byte arrays per pixel.
                for(int i=0;i<width*height;i++)
                {
                    int offset=i*4;uint depth=words[2*i],stencil=words[2*i+1];
                    snapshot.raw[5][offset]=(byte)depth;snapshot.raw[5][offset+1]=(byte)(depth>>8);snapshot.raw[5][offset+2]=(byte)(depth>>16);snapshot.raw[5][offset+3]=(byte)(depth>>24);
                    snapshot.raw[6][offset]=(byte)stencil;snapshot.raw[6][offset+1]=(byte)(stencil>>8);snapshot.raw[6][offset+2]=(byte)(stencil>>16);snapshot.raw[6][offset+3]=(byte)(stencil>>24);
                }
            }
            readbacksCompleted=true;current.allSnapshotReadbacksCompleted=true;
            // Persist all28 raw arrays before reporting any material/DS gate.
            // This helper intentionally performs no such acceptance decision.
            current.boundaries.Clear();
            foreach(var snapshot in snapshots)
            {
                var boundary=new Boundary{name=snapshot.name,sourceEvent=snapshot.sourceEvent};current.boundaries.Add(boundary);
                for(int i=0;i<7;i++)
                {
                    string name=i<5?"mrt"+i:i==5?"depth32":"stencil32";string path=Path.Combine(folder,snapshot.name+"-"+name+".raw");byte[] raw=snapshot.raw[i];
                    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read))f.Write(raw,0,raw.Length);
                    boundary.outputs.Add(new SavedOutput{name=name,storageFormat=i<5?snapshot.colors[i].graphicsFormat.ToString():i==5?"D32 float bits":"S8 as uint32",width=width,height=height,file=new FileId{path=path,bytes=raw.LongLength,sha256=Hash(raw)}});
                }
            }
            current.allRawPersistedBeforeAnyAcceptance=true;LastReceiptPath=Path.Combine(folder,"outline-boundary-raw-receipt-v3.json");
            using(var f=new FileStream(LastReceiptPath,FileMode.CreateNew,FileAccess.Write,FileShare.Read))using(var w=new StreamWriter(f,new System.Text.UTF8Encoding(false)))w.Write(JsonUtility.ToJson(current,true)+"\n");persisted=true;return current;
        }
        public void ReleaseCompletedFrame()
        {Alive();if(!active||!submitted||!readbacksCompleted||!persisted)throw new InvalidOperationException("Persist every actual completed snapshot before release.");Release();}
        public void AbandonAfterActualGpuBarrier(Action actualFinalReaderBarrier)
        {Alive();if(!active||!submitted||actualFinalReaderBarrier==null)throw new InvalidOperationException("A submitted fault stream still needs a real caller barrier.");actualFinalReaderBarrier();Release();}
        public void AbandonUnsubmittedFrameAfterOwnerDiscard(Action discardUnsubmittedOwnerCommandStream)
        {Alive();if(!active||submitted||discardUnsubmittedOwnerCommandStream==null)throw new InvalidOperationException("Explicitly discard the unsubmitted owner command stream before releasing its queued snapshot references.");discardUnsubmittedOwnerCommandStream();Release();}
        public void CancelEmptyFrame()
        {Alive();if(!active||submitted||ownerCommands!=null||snapshots.Count!=0)throw new InvalidOperationException("Only a frame with no recorded command can be cancelled without owner discard or an actual barrier.");Release();}
        void Release(){foreach(var s in snapshots){s.ds?.Dispose();foreach(var t in s.colors)if(t!=null){t.Release();Object.DestroyImmediate(t);}}snapshots.Clear();current=null;ownerCommands=null;active=false;submitted=false;readbacksCompleted=false;persisted=false;}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}
        static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
        public void Dispose(){if(disposed)return;if(active||snapshots.Count!=0)throw new InvalidOperationException("Retain outline snapshot owners until actual readback/caller final barrier and explicit release.");disposed=true;}
    }
}

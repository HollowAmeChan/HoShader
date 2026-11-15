using System;
using System.IO;
using System.Text;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using HoShader.ZMDURP.ResearchAnimatedConfiguredBridgeV2;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredGpuStagesV2
{
    /// <summary>Second, explicit configured-frame identity. The frozen V1 stamp
    /// still pins its complete physical packet; this identity additionally pins
    /// actual current/previous camera clip/configuration and projection inputs.
    /// It cannot be relabeled by supplying an unrelated external camera later.</summary>
    public sealed class NativeConfiguredImmutableFrameV2
    {
        readonly NativeImmutableFrameV1 source;
        readonly NativeCapturedCameraConfigurationV2 current,previous;
        public NativeGpuFrameStampV1 OriginalStamp=>source.Stamp;
        public readonly string CurrentConfiguredStateSha256,PreviousConfiguredStateSha256,ConfiguredPacketSha256;
        public string CurrentHistoryConfigurationSha256=>current.HistoryConfigurationSha256;
        public string PreviousHistoryConfigurationSha256=>previous.HistoryConfigurationSha256;
        public bool ConfigurationChanged=>CurrentHistoryConfigurationSha256!=PreviousHistoryConfigurationSha256;
        public NativeConfiguredImmutableFrameV2(NativeAnimatedConfiguredPacketV2 input,int camera)
        {
            if(input==null)throw new ArgumentNullException(nameof(input));source=new NativeImmutableFrameV1(input.SourcePacket,camera);current=input.CurrentCamera.Copy();previous=input.PreviousCamera.Copy();var p=source.CopyProviderInputs();current.RequireSample(p.currentCamera);previous.RequireSample(p.previousCamera);
            CurrentConfiguredStateSha256=State(source.Stamp.CurrentGpuStateSha256,current.CanonicalSha256);PreviousConfiguredStateSha256=State(source.Stamp.PreviousGpuStateSha256,previous.CanonicalSha256);ConfiguredPacketSha256=State("endfield-extended-configured-packet-v2:"+source.Stamp.PacketSha256,CurrentConfiguredStateSha256+PreviousConfiguredStateSha256);
        }
        public NativeImmutableFrameV1 CopyOriginalImmutableFrame()=>new NativeImmutableFrameV1(source.CopyProviderInputs(),OriginalStamp.CameraInstanceId);
        public NativeCapturedCameraConfigurationV2 CopyCurrentConfiguration()=>current.Copy();public NativeCapturedCameraConfigurationV2 CopyPreviousConfiguration()=>previous.Copy();
        public void RequireOriginal(NativeImmutableFrameV1 other){if(other==null)throw new ArgumentNullException(nameof(other));OriginalStamp.Require(other.Stamp);var p=other.CopyProviderInputs();current.RequireSample(p.currentCamera);previous.RequireSample(p.previousCamera);}
        public void Require(NativeConfiguredImmutableFrameV2 other){if(other==null||ConfiguredPacketSha256!=other.ConfiguredPacketSha256)throw new InvalidDataException("Different immutable configured camera+packet identity.");OriginalStamp.Require(other.OriginalStamp);}
        static string State(string a,string b){using(var m=new MemoryStream())using(var w=new BinaryWriter(m,new UTF8Encoding(false),true)){w.Write("endfield-configured-state-v2");w.Write(a);w.Write(b);w.Flush();return NativeGpuFrameStampV1.Hash(m.ToArray());}}
    }
}

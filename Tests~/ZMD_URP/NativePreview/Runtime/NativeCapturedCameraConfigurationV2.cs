using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using HoShader.ZMDURP.ResearchAnimatedBridgeV1;
using UnityEngine;

namespace HoShader.ZMDURP.ResearchAnimatedConfiguredBridgeV2
{
    [Serializable] public sealed class NativeCapturedCameraConfigurationEvidenceV2
    {
        public long sourceFrame;public string cameraIdentity,canonicalSha256,historyConfigurationSha256;
        public int width,height;public float nearClip,farClip,fov,aspect,clipYSign;public bool renderIntoTexture;
        public float[] cameraLocalToWorld,cameraWorldToCamera,projectionNonJittered,projectionJittered,gpuProjectionNonJittered,gpuProjectionJittered;
        public double[] nativeToPreview;
    }
    /// <summary>Immutable actual-camera configuration frozen in the same provider
    /// callback as its current pose and VP. No captured Global or inferred far is
    /// substituted. Exact construction inputs become part of a second canonical
    /// identity in the configured pipeline, in addition to the frozen V1 stamp.</summary>
    public sealed class NativeCapturedCameraConfigurationV2
    {
        readonly NativeCapturedCameraConfigurationEvidenceV2 data;
        public long SourceFrame=>data.sourceFrame;public string CameraIdentity=>data.cameraIdentity;
        public int Width=>data.width;public int Height=>data.height;public float Near=>data.nearClip;public float Far=>data.farClip;
        public string CanonicalSha256=>data.canonicalSha256;public string HistoryConfigurationSha256=>data.historyConfigurationSha256;
        NativeCapturedCameraConfigurationV2(NativeCapturedCameraConfigurationEvidenceV2 value){data=Clone(value);ValidateScalars();data.canonicalSha256=Hash(Canonical(false));data.historyConfigurationSha256=Hash(Canonical(true));}
        public NativeCapturedCameraConfigurationEvidenceV2 CopyEvidence()=>Clone(data);
        public byte[] CopyCanonicalBytes()=>Canonical(false);public byte[] CopyHistoryCanonicalBytes()=>Canonical(true);
        public NativeCapturedCameraConfigurationV2 Copy()=>new NativeCapturedCameraConfigurationV2(data);
        public static NativeCapturedCameraConfigurationV2 Capture(Camera camera,NativeCameraFrameV1 sample,Matrix4x4 sourceToPreview,Matrix4x4 nativeWorldFromSource,int width,int height,bool renderIntoTexture,float clipY)
        {
            if(camera==null||sample==null||camera.orthographic||camera.usePhysicalProperties||camera.lensShift!=Vector2.zero)throw new InvalidDataException("Explicit ordinary perspective camera required.");
            var standard=Matrix4x4.Perspective(camera.fieldOfView,camera.aspect,camera.nearClipPlane,camera.farClipPlane);RequireMatrixBits(standard,camera.nonJitteredProjectionMatrix,"Actual camera nonjittered projection must equal its explicit fov/aspect/near/far construction.");
            var basis=EndfieldNativeAnimatedFrameBridgeV1.Matrix(sourceToPreview)*EndfieldNativeAnimatedFrameBridgeV1.Matrix(nativeWorldFromSource).Inverse();
            var e=new NativeCapturedCameraConfigurationEvidenceV2{sourceFrame=sample.stamp,cameraIdentity=sample.cameraIdentity,width=width,height=height,nearClip=camera.nearClipPlane,farClip=camera.farClipPlane,fov=camera.fieldOfView,aspect=camera.aspect,clipYSign=clipY,renderIntoTexture=renderIntoTexture,
                cameraLocalToWorld=Columns(camera.transform.localToWorldMatrix),cameraWorldToCamera=Columns(camera.worldToCameraMatrix),projectionNonJittered=Columns(camera.nonJitteredProjectionMatrix),projectionJittered=Columns(camera.projectionMatrix),gpuProjectionNonJittered=Columns(GL.GetGPUProjectionMatrix(standard,renderIntoTexture)),gpuProjectionJittered=Columns(GL.GetGPUProjectionMatrix(camera.projectionMatrix,renderIntoTexture)),nativeToPreview=basis.Columns()};
            var result=new NativeCapturedCameraConfigurationV2(e);result.RequireSample(sample);return result;
        }
        public void RequireSample(NativeCameraFrameV1 sample)
        {
            if(sample==null||sample.stamp!=SourceFrame||sample.cameraIdentity!=CameraIdentity)throw new InvalidDataException("Configured camera frame identity differs.");sample.Validate();
            var basis=new NativeMatrixV1(data.nativeToPreview);var local=new NativeMatrixV1(data.cameraLocalToWorld);var nc=basis.Inverse()*local;var origin=Enumerable.Range(0,3).Select(i=>(double)NativeMatrixV1.CheckedFloat(nc[i,3])).ToArray();
            var vp=new NativeMatrixV1(data.gpuProjectionNonJittered)*new NativeMatrixV1(data.cameraWorldToCamera)*basis*NativeMatrixV1.Translation(origin[0],origin[1],origin[2]);var columns=vp.Columns();for(int c=0;c<4;c++)columns[c*4+1]*=data.clipYSign;
            RequireFloatBits(new NativeMatrixV1(columns).FloatColumns(),sample.relativeViewProjection.FloatColumns(),"Actual packet VP differs from frozen real camera construction.");RequireFloatBits(origin.Select(NativeMatrixV1.CheckedFloat).ToArray(),sample.origin.Select(NativeMatrixV1.CheckedFloat).ToArray(),"Actual packet origin differs from frozen camera.");
            float p32=data.gpuProjectionNonJittered[11];double jx=-(data.gpuProjectionJittered[8]-data.gpuProjectionNonJittered[8])/p32*.5,jy=(data.gpuProjectionJittered[9]-data.gpuProjectionNonJittered[9])/p32*.5*data.clipYSign;RequireFloatBits(new[]{(float)jx,(float)jy},sample.jitter.Select(NativeMatrixV1.CheckedFloat).ToArray(),"Actual packet jitter differs from frozen camera.");
        }
        void ValidateScalars(){if(data.sourceFrame<0||string.IsNullOrEmpty(data.cameraIdentity)||data.width!=2560||data.height!=1600||data.nearClip<=0||data.farClip<=data.nearClip||!float.IsFinite(data.farClip)||data.fov<=0||data.fov>=179||BitConverter.ToInt32(BitConverter.GetBytes(data.aspect),0)!=BitConverter.ToInt32(BitConverter.GetBytes((float)data.width/data.height),0)||data.clipYSign!=1||!data.renderIntoTexture||new[]{data.cameraLocalToWorld,data.cameraWorldToCamera,data.projectionNonJittered,data.projectionJittered,data.gpuProjectionNonJittered,data.gpuProjectionJittered}.Any(a=>a?.Length!=16||a.Any(v=>!float.IsFinite(v)))||data.nativeToPreview?.Length!=16)throw new InvalidDataException("Complete same-camera configured2560x1600 reversed-Z perspective inputs required. "+ScalarValidationDiagnostic());}
        string ScalarValidationDiagnostic()
        {
            var issues=new System.Collections.Generic.List<string>();
            if(data.sourceFrame<0)issues.Add("negative-frame");if(string.IsNullOrEmpty(data.cameraIdentity))issues.Add("missing-camera-identity");if(data.width!=2560)issues.Add("width");if(data.height!=1600)issues.Add("height");if(data.nearClip<=0)issues.Add("near-not-positive");if(data.farClip<=data.nearClip)issues.Add("far-not-after-near");if(!float.IsFinite(data.farClip))issues.Add("far-nonfinite");if(data.fov<=0||data.fov>=179)issues.Add("fov-range");
            int actualAspect=BitConverter.ToInt32(BitConverter.GetBytes(data.aspect),0),expectedAspect=BitConverter.ToInt32(BitConverter.GetBytes((float)data.width/data.height),0);if(actualAspect!=expectedAspect)issues.Add("aspect-storage-bits");if(data.clipYSign!=1)issues.Add("clip-y");if(!data.renderIntoTexture)issues.Add("render-into-texture");
            var matrices=new[]{data.cameraLocalToWorld,data.cameraWorldToCamera,data.projectionNonJittered,data.projectionJittered,data.gpuProjectionNonJittered,data.gpuProjectionJittered};var names=new[]{"local-to-world","world-to-camera","nonjittered-projection","jittered-projection","nonjittered-gpu-projection","jittered-gpu-projection"};for(int i=0;i<matrices.Length;i++)if(matrices[i]?.Length!=16||matrices[i].Any(v=>!float.IsFinite(v)))issues.Add(names[i]);if(data.nativeToPreview?.Length!=16)issues.Add("native-to-preview-length");
            return "scalar-failures=["+string.Join(",",issues)+"];aspect-bits="+actualAspect.ToString("X8")+"/"+expectedAspect.ToString("X8")+";dims="+data.width+"x"+data.height+";near="+data.nearClip.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+";far="+data.farClip.ToString("R",System.Globalization.CultureInfo.InvariantCulture)+";fov="+data.fov.ToString("R",System.Globalization.CultureInfo.InvariantCulture);
        }
        byte[] Canonical(bool history){using(var stream=new MemoryStream())using(var w=new BinaryWriter(stream,new UTF8Encoding(false),true)){w.Write(history?"endfield-camera-history-config-v2":"endfield-actual-camera-configured-frame-v2");if(!history){w.Write(data.sourceFrame);w.Write(data.cameraIdentity);}w.Write(data.width);w.Write(data.height);foreach(float f in new[]{data.nearClip,data.farClip,data.fov,data.aspect,data.clipYSign})w.Write(f);w.Write(data.renderIntoTexture);foreach(float f in data.projectionNonJittered)w.Write(f);foreach(double d in data.nativeToPreview)w.Write(d);if(!history){foreach(var a in new[]{data.cameraLocalToWorld,data.cameraWorldToCamera,data.projectionJittered,data.gpuProjectionNonJittered,data.gpuProjectionJittered})foreach(float f in a)w.Write(f);}w.Flush();return stream.ToArray();}}
        public static void RequireFloatBits(float[] a,float[] b,string why){if(a?.Length!=b?.Length||a==null)throw new InvalidDataException(why);for(int i=0;i<a.Length;i++)if(BitConverter.ToInt32(BitConverter.GetBytes(a[i]),0)!=BitConverter.ToInt32(BitConverter.GetBytes(b[i]),0))throw new InvalidDataException(why+" word"+i+" "+a[i].ToString("R")+" / "+b[i].ToString("R"));}
        static void RequireMatrixBits(Matrix4x4 a,Matrix4x4 b,string why)=>RequireFloatBits(Columns(a),Columns(b),why);
        static float[] Columns(Matrix4x4 m){var a=new float[16];for(int i=0;i<16;i++)a[i]=m[i];return a;}
        static NativeCapturedCameraConfigurationEvidenceV2 Clone(NativeCapturedCameraConfigurationEvidenceV2 a)=>new NativeCapturedCameraConfigurationEvidenceV2{sourceFrame=a.sourceFrame,cameraIdentity=a.cameraIdentity,canonicalSha256=a.canonicalSha256,historyConfigurationSha256=a.historyConfigurationSha256,width=a.width,height=a.height,nearClip=a.nearClip,farClip=a.farClip,fov=a.fov,aspect=a.aspect,clipYSign=a.clipYSign,renderIntoTexture=a.renderIntoTexture,cameraLocalToWorld=(float[])a.cameraLocalToWorld.Clone(),cameraWorldToCamera=(float[])a.cameraWorldToCamera.Clone(),projectionNonJittered=(float[])a.projectionNonJittered.Clone(),projectionJittered=(float[])a.projectionJittered.Clone(),gpuProjectionNonJittered=(float[])a.gpuProjectionNonJittered.Clone(),gpuProjectionJittered=(float[])a.gpuProjectionJittered.Clone(),nativeToPreview=(double[])a.nativeToPreview.Clone()};
        static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
    }
    public sealed class NativeAnimatedConfiguredPacketV2
    {
        public readonly NativeAnimatedFramePacketV1 SourcePacket;public readonly NativeCapturedCameraConfigurationV2 CurrentCamera,PreviousCamera;
        public NativeAnimatedConfiguredPacketV2(NativeAnimatedFramePacketV1 source,NativeCapturedCameraConfigurationV2 current,NativeCapturedCameraConfigurationV2 previous){SourcePacket=source??throw new ArgumentNullException(nameof(source));CurrentCamera=current?.Copy()??throw new ArgumentNullException(nameof(current));PreviousCamera=previous?.Copy()??throw new ArgumentNullException(nameof(previous));CurrentCamera.RequireSample(source.currentCamera);PreviousCamera.RequireSample(source.previousCamera);}
    }
}

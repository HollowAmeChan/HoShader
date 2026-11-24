using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Candidate only. Producer attachment owns its VP/origin; late
    /// camera color is never consulted. Frame contains scalar/matrix copies.
    /// The producer VS must actually use this VP before publishing the Frame.</summary>
    public static class EndfieldOutlineMaterialNormalInputsCandidate
    {
        const string Prefix="_EndfieldOutlineMaterialNormal";
        static readonly int State=Shader.PropertyToID(Prefix+"State");
        static readonly int Screen=Shader.PropertyToID(Prefix+"Screen");
        static readonly int Jitter=Shader.PropertyToID(Prefix+"JitterUV");
        static readonly int Owner=Shader.PropertyToID(Prefix+"Owner");
        static readonly int VP=Shader.PropertyToID(Prefix+"RasterVP");
        static readonly int Normals=Shader.PropertyToID(Prefix+"Texture");
        static readonly int Coverage=Shader.PropertyToID(Prefix+"Coverage");

        public readonly struct Frame
        {
            public bool IsValid {get;}
            public int CameraId {get;}
            public int FrameIndex {get;}
            public int SubjectId {get;}
            public int Width {get;}
            public int Height {get;}
            public int NormalTextureId {get;}
            public int CoverageTextureId {get;}
            public TextureUVOrigin NormalOrigin {get;}
            public bool TargetFlipped {get;}
            public Matrix4x4 RasterProjection {get;}
            public Matrix4x4 RasterView {get;}
            public Matrix4x4 RasterVP {get;}
            public Vector4 ScreenSize=>new Vector4(Width,Height,1f/Width,1f/Height);
            public Vector4 JitterUV=>Vector4.zero; // Current source-kind is no-TAA only.
            internal Frame(in EndfieldOutlineCameraInputs.Frame plan,int subject,Texture normals,Texture coverage,
                TextureUVOrigin origin,bool flipped,Matrix4x4 projection)
            {
                IsValid=true;CameraId=plan.CameraId;FrameIndex=plan.FrameIndex;SubjectId=subject;
                Width=plan.Width;Height=plan.Height;NormalTextureId=normals.GetInstanceID();
                CoverageTextureId=coverage.GetInstanceID();NormalOrigin=origin;TargetFlipped=flipped;
                RasterProjection=projection;RasterView=plan.View;RasterVP=projection*plan.View;
            }
        }

        /// <summary>One current graph's execution publication. The consumer
        /// records this reference, NOT an as-yet-unpublished Frame value.
        /// Clear from ContextItem.Reset. Do not retain across graph/cameras.</summary>
        public sealed class Publication
        {
            Frame frame;
            public void Clear()=>frame=default;
            // Call after all verified producer draws were enqueued using the
            // owned VP (and after any same-pass diagnostic draw), before Reset.
            public void Publish(in Frame completed)=>frame=completed;
            public bool TryGet(int camera,int frameIndex,int subject,out Frame value)
            {
                value=default;
                if(!frame.IsValid||frame.CameraId!=camera||frame.FrameIndex!=frameIndex||frame.SubjectId!=subject)return false;
                value=frame;return true;
            }
        }

        /// <summary>Inside the actual NativePreGB raster execution, with both
        /// attachments already declared as this pass's write targets.</summary>
        public static bool TryCreateAtProducer(in EndfieldOutlineCameraInputs.Frame plan,int subject,
            in TextureHandle normalHandle,in TextureHandle coverageHandle,in RasterGraphContext context,
            out Frame frame,out string reason)
        {
            frame=default;
            if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer)
                return Fail("Only current verified D3D11 reversed-Z attachment transport is available.",out reason);
            if(!plan.IsValid||plan.Source!=EndfieldOutlineCameraInputs.SourceKind.PublicUrpWithoutTemporalJitter
                ||plan.Camera==null||plan.Camera.GetInstanceID()!=plan.CameraId||plan.FrameIndex!=Time.frameCount||subject==0)
                return Fail("Invalid current camera/no-TAA/subject plan.",out reason);
            if(!Textures(normalHandle,coverageHandle,plan.Width,plan.Height,out var normals,out var coverage,out reason))return false;
            var origin=context.GetTextureUVOrigin(in normalHandle);
            if(context.GetTextureUVOrigin(in coverageHandle)!=origin)
                return Fail("Normal/coverage write attachments have different origins.",out reason);
            bool flipped=SystemInfo.graphicsUVStartsAtTop&&origin==TextureUVOrigin.BottomLeft;
            Matrix4x4 projection=GL.GetGPUProjectionMatrix(plan.ProjectionCPU,flipped);
            if(!Finite(projection)||!Finite(plan.View)||!Finite(projection*plan.View))
                return Fail("Nonfinite producer projection/view.",out reason);
            frame=new Frame(in plan,subject,normals,coverage,origin,flipped,projection);
            reason=string.Empty;return true;
        }

        /// <summary>Binds only the owned scalar/matrix inputs. Never bind a
        /// just-written MRT as an SRV during its producer pass. Dedicated PreGB
        /// VS calls EndfieldNativePreGBOwnedRasterPosition from the candidate HLSL.
        /// This makes this Frame's VP the actual raster projection.</summary>
        public static bool TryBindProducer(in Frame frame,int camera,int subject,
            in TextureHandle normalHandle,in TextureHandle coverageHandle,in RasterGraphContext context,out string reason)
        {
            Reset(context.cmd);
            if(!Validate(frame,camera,subject,normalHandle,coverageHandle,context,out reason))return false;
            context.cmd.SetViewport(new Rect(0,0,frame.Width,frame.Height));
            context.cmd.DisableScissorRect();
            BindValues(frame,context.cmd);reason=string.Empty;return true;
        }

        /// <summary>Call only inside a later pass declaring UseTexture(Read)
        /// for BOTH normal and coverage. No active-color orientation inference.</summary>
        public static bool TryBindConsumer(in Frame frame,int camera,int subject,
            in TextureHandle normalHandle,in TextureHandle coverageHandle,in RasterGraphContext context,out string reason)
        {
            Reset(context.cmd);
            if(!Validate(frame,camera,subject,normalHandle,coverageHandle,context,out reason))return false;
            context.cmd.SetGlobalTexture(Normals,normalHandle);
            context.cmd.SetGlobalTexture(Coverage,coverageHandle);
            BindValues(frame,context.cmd);reason=string.Empty;return true;
        }

        static bool Validate(in Frame frame,int camera,int subject,in TextureHandle normalHandle,
            in TextureHandle coverageHandle,in RasterGraphContext context,out string reason)
        {
            if(!frame.IsValid||frame.CameraId!=camera||frame.SubjectId!=subject||frame.FrameIndex!=Time.frameCount)
                return Fail("Producer Frame camera/frame/subject ownership differs from this draw.",out reason);
            if(!Textures(normalHandle,coverageHandle,frame.Width,frame.Height,out var normals,out var coverage,out reason))return false;
            if(normals.GetInstanceID()!=frame.NormalTextureId||coverage.GetInstanceID()!=frame.CoverageTextureId
                ||context.GetTextureUVOrigin(in normalHandle)!=frame.NormalOrigin
                ||context.GetTextureUVOrigin(in coverageHandle)!=frame.NormalOrigin)
                return Fail("Producer resource identity/origin differs from the frozen Frame.",out reason);
            reason=string.Empty;return true;
        }
        static bool Textures(in TextureHandle normalHandle,in TextureHandle coverageHandle,int width,int height,
            out Texture normals,out Texture coverage,out string reason)
        {
            normals=coverage=null;
            if(!normalHandle.IsValid()||!coverageHandle.IsValid()||width<1||height<1)
                return Fail("Missing declared native material-normal/coverage handles.",out reason);
            normals=normalHandle;coverage=coverageHandle;
            if(normals==null||coverage==null||normals.GetInstanceID()==coverage.GetInstanceID()
                ||normals.width!=width||normals.height!=height||coverage.width!=width||coverage.height!=height
                ||normals.dimension!=TextureDimension.Tex2D||coverage.dimension!=TextureDimension.Tex2D
                ||normals.graphicsFormat!=GraphicsFormat.A2B10G10R10_UNormPack32||coverage.graphicsFormat!=GraphicsFormat.R8_UNorm
                ||normals is RenderTexture normalRT&&normalRT.antiAliasing!=1
                ||coverage is RenderTexture coverageRT&&coverageRT.antiAliasing!=1)
                return Fail("Require exact independent single-sample R10/R8 current camera grid.",out reason);
            reason=string.Empty;return true;
        }
        static void BindValues(in Frame frame,RasterCommandBuffer cmd)
        {
            cmd.SetGlobalMatrix(VP,frame.RasterVP);
            cmd.SetGlobalVector(Screen,frame.ScreenSize);cmd.SetGlobalVector(Jitter,frame.JitterUV);
            cmd.SetGlobalVector(Owner,new Vector4(frame.CameraId,frame.FrameIndex,frame.SubjectId,(float)frame.NormalOrigin));
            // valid, preview-world normal space, current no-TAA source-kind.
            // Exact integer ownership stays CPU-side, not float ID comparison.
            cmd.SetGlobalVector(State,new Vector4(1,1,1,0));
        }
        public static void Reset(RasterCommandBuffer cmd)
        {
            cmd.SetGlobalVector(State,Vector4.zero);cmd.SetGlobalVector(Owner,Vector4.zero);
            cmd.SetGlobalVector(Screen,Vector4.zero);cmd.SetGlobalVector(Jitter,Vector4.zero);cmd.SetGlobalMatrix(VP,Matrix4x4.identity);
            // Clear only owned flags. Shared Receiver/Fur/HairT/Shadow globals
            // and their atlas bindings must remain untouched.
        }
        static bool Finite(Matrix4x4 m){for(int i=0;i<16;i++)if(float.IsNaN(m[i])||float.IsInfinity(m[i]))return false;return true;}
        static bool Fail(string value,out string reason){reason=value;return false;}
    }
}

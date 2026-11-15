using System;
using System.IO;
using HoShader.ZMDURP.ResearchAnimatedCoordinatorV1;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace HoShader.ZMDURP.ResearchAnimatedGpuStagesV2
{
    /// <summary>Fresh Research candidate. The accepted original VisibilitySH
    /// shaders are unchanged. This only adds same-packet uploads, explicit real
    /// resources, selectable source instance count and GPU pending-use guards.
    /// It never loads a capture capsule/depth/normal image or modifies production.</summary>
    public sealed class EndfieldNativeDynamicVisibilityRasterV2:IDisposable
    {
        static readonly string[] Names={"EndfieldVisibilityTransformVariables","EndfieldVisibilityShaderVariablesGlobal","EndfieldVisibilitySHConstData","EndfieldVisibilityCapsuleData"};
        static readonly int[] Extents={1536,3328,256,6400};
        readonly ComputeBuffer[] constants=new ComputeBuffer[4];readonly Material material;readonly Mesh sphere;
        NativeGpuFrameStampV1 stamp;bool disposed,pending,applied;int count;
        public bool IsGpuUsePending=>pending;
        public EndfieldNativeDynamicVisibilityRasterV2(Shader shader,Mesh exactOriginalSphere)
        {
            if(shader==null||shader.name!="Hidden/HoShader/Endfield/NativeVisibilitySH"||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11||!SystemInfo.usesReversedZBuffer||!SystemInfo.supportsInstancing)throw new NotSupportedException("Unchanged original VisibilitySH and reversed-Z D3D11 instancing required.");
            ValidateSphere(exactOriginalSphere);sphere=exactOriginalSphere;
            try{material=new Material(shader){name="Research same-packet dynamic native VisibilitySH",hideFlags=HideFlags.HideAndDontSave,enableInstancing=true};for(int i=0;i<4;i++){constants[i]=new ComputeBuffer(Extents[i]/4,4,ComputeBufferType.Constant);material.SetConstantBuffer(Shader.PropertyToID(Names[i]),constants[i],0,Extents[i]);}}catch{Dispose();throw;}
        }
        public void ApplyFramePacket(NativeGpuFrameStampV1 frame,byte[][] exactConstants,NativeSamePacketCapsulesV1 capsules,Texture fullR32Depth,Texture packedNormal,Texture originalLogLut)
        {
            Idle();if(frame==null||exactConstants?.Length!=4)throw new ArgumentException("Full explicit same-packet raw inputs required.");capsules.Require(frame);
            for(int i=0;i<4;i++)if(exactConstants[i]?.Length!=Extents[i])throw new InvalidDataException("Visibility raw CB window differs: "+i);
            byte[] dynamicCapsules=capsules.CopyPhysicalConstants();if(NativeGpuFrameStampV1.Hash(exactConstants[3])!=NativeGpuFrameStampV1.Hash(dynamicCapsules))throw new InvalidDataException("Visibility capsule CB is not the current source-bone product.");
            count=Count(dynamicCapsules);Texture(fullR32Depth,2560,1600,GraphicsFormat.R32_SFloat);Texture(packedNormal,2560,1600,GraphicsFormat.A2B10G10R10_UNormPack32);Texture(originalLogLut,256,1,GraphicsFormat.R8G8B8A8_UNorm);
            for(int i=0;i<4;i++)constants[i].SetData(Words(exactConstants[i]));
            material.SetTexture("_InputDepthTexture",fullR32Depth);material.SetTexture("_CameraDepthTexture",fullR32Depth);material.SetTexture("_GBufferTexture1",packedNormal);material.SetTexture("_LogSHLutTex",originalLogLut);stamp=frame;applied=true;
        }
        public void UpdateCapsuleConstants(NativeSamePacketCapsulesV1 capsules)
        {Idle();if(!applied)throw new InvalidOperationException("Apply explicit camera/global/resources first.");capsules.Require(stamp);byte[] raw=capsules.CopyPhysicalConstants();count=Count(raw);constants[3].SetData(Words(raw));}
        public void Record(CommandBuffer commands,RenderTexture sh,RenderTexture samePacketHalfDepthStencil,NativeGpuFrameStampV1 expected)
        {
            Idle();if(!applied||commands==null)throw new InvalidOperationException("Apply the complete current frame before Record.");stamp.Require(expected);Texture(sh,1280,800,GraphicsFormat.R16G16B16A16_SFloat);
            if(samePacketHalfDepthStencil==null||!samePacketHalfDepthStencil.IsCreated()||samePacketHalfDepthStencil.width!=1280||samePacketHalfDepthStencil.height!=800||samePacketHalfDepthStencil.depthStencilFormat!=GraphicsFormat.D32_SFloat_S8_UInt||samePacketHalfDepthStencil.antiAliasing!=1)throw new InvalidDataException("Actual PreGB source68 half D32S8 required.");
            pending=true;commands.SetRenderTarget(new RenderTargetIdentifier(sh),new RenderTargetIdentifier(samePacketHalfDepthStencil));commands.SetViewport(new Rect(0,0,1280,800));commands.ClearRenderTarget(RTClearFlags.Color,Color.clear,0,0);commands.SetInvertCulling(true);
            if(count>0)commands.DrawMeshInstancedProcedural(sphere,0,material,1,count);commands.SetInvertCulling(false);
        }
        public void AcknowledgeGpuCompletion(NativeGpuFrameStampV1 expected){Alive();if(!pending)throw new InvalidOperationException("No Visibility GPU use is pending.");stamp.Require(expected);pending=false;}
        static int Count(byte[] raw){float value=BitConverter.ToSingle(raw,0);if(!float.IsFinite(value)||value<0||value>10||value!=(int)value)throw new InvalidDataException("Explicit selection of the recovered ten source capsules required.");return(int)value;}
        static uint[] Words(byte[] raw){var w=new uint[raw.Length/4];Buffer.BlockCopy(raw,0,w,0,raw.Length);return w;}
        static void Texture(Texture texture,int width,int height,GraphicsFormat format){if(texture==null||texture.dimension!=TextureDimension.Tex2D||texture.width!=width||texture.height!=height||texture.mipmapCount!=1||texture.graphicsFormat!=format||texture is RenderTexture rt&&(!rt.IsCreated()||rt.antiAliasing!=1||rt.sRGB))throw new InvalidDataException("Exact current Visibility resource format/extent required.");}
        static void ValidateSphere(Mesh m)
        {if(m==null||m.vertexCount!=79||m.subMeshCount!=1||m.GetTopology(0)!=MeshTopology.Triangles||m.GetIndexCount(0)!=336)throw new InvalidDataException("Exact original79-vertex/336-index sphere required.");var s=m.GetSubMesh(0);var b=new Bounds(Vector3.zero,Vector3.one);if(s.firstVertex!=0||s.vertexCount!=79||s.baseVertex!=0||s.indexStart!=0||s.indexCount!=336||s.bounds!=b||m.bounds!=b)throw new InvalidDataException("Original sphere extent/bounds differ.");}
        void Alive(){if(disposed)throw new ObjectDisposedException(GetType().Name);}
        void Idle(){Alive();if(pending)throw new InvalidOperationException("Visibility constants cannot change while GPU use is pending.");}
        public void Dispose(){if(disposed)return;Idle();foreach(var c in constants)c?.Dispose();if(material!=null){if(Application.isPlaying)Object.Destroy(material);else Object.DestroyImmediate(material);}disposed=true;}
    }
}

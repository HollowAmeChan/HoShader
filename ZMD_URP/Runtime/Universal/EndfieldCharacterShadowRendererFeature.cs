using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Graph-local cast resources. Native role resolve is reused with
    /// explicit live FBX receiver and current-camera coordinate adapters.</summary>
    public sealed class EndfieldCharacterShadowProduct : ContextItem
    {
        public TextureHandle RoleAtlas { get; internal set; }
        public TextureHandle RoleDepthAtlas { get; internal set; }
        public TextureHandle RoleMask { get; internal set; }
        public TextureHandle HairTMask { get; internal set; }
        public TextureHandle PunctualVisibility { get; internal set; }
        public TextureHandle PunctualAtlas { get; internal set; }
        public TextureHandle PunctualDepthAtlas { get; internal set; }
        public int CameraInstanceId { get; internal set; }
        public int ShadowedLightCount { get; internal set; }
        internal EndfieldOutlineShadowInputs.Snapshot NativeOutlineShadowInputs { get; set; }
        internal EndfieldNativeRoleReceiverInputs.Completion NativeRolePublication {get;set;}
        public TextureHandle GeometricRoleMask {get;internal set;}
        public override void Reset()
            { RoleAtlas=RoleDepthAtlas=RoleMask=GeometricRoleMask=HairTMask=PunctualVisibility=PunctualAtlas=PunctualDepthAtlas=TextureHandle.nullHandle;CameraInstanceId=ShadowedLightCount=0;NativeOutlineShadowInputs=default;NativeRolePublication=null; }
    }

    public sealed class EndfieldCharacterShadowRendererFeature : ScriptableRendererFeature
    {
        [Serializable] public sealed class Settings
        {
            public Shader nativeResolveShader;
            public Shader utilityShader;
        }
        public Settings settings=new Settings();
        public int LastExecutedCameraInstanceId { get; private set; }
        public int LastExecutedFrame { get; private set; }=-1;
        public string LastStatus { get; private set; }="Not recorded.";
        public string LastOutlineInputStatus { get; private set; }="Not recorded.";
        public sealed class DebugReadback
        {
            public string label, error;
            public int cameraInstanceId, frame, width, height, expectedReadbacks;
            public TextureFormat format;
            public byte[] data;
        }
        int debugCamera;
        Action<DebugReadback> debugCallback;
        /// <summary>One-shot diagnostic readbacks from the next matching graph.
        /// Callbacks carry raw GPU rows, without an assumed image Y origin.</summary>
        public void RequestDebugReadbacks(int cameraInstanceId,Action<DebugReadback> callback)
        {
            if(callback==null)throw new ArgumentNullException(nameof(callback));
            if(debugCallback!=null)throw new InvalidOperationException("A shadow debug request is already pending.");
            debugCamera=cameraInstanceId;debugCallback=callback;
        }
        Material nativeResolve,utility;
        readonly ComputeBuffer[] constants=new ComputeBuffer[3];
        static readonly string[] ConstantNames={"EndfieldRoleTransformVariables","EndfieldRoleShaderVariablesGlobal","EndfieldRoleShadowData"};
        static readonly int[] ConstantFloatCounts={45*4,106*4,395*4};
        ResetPass begin,end;
        CastPass pass;

        public override void Create()
        {
            begin=new ResetPass(RenderPassEvent.BeforeRendering,"Endfield clear character cast inputs");
            end=new ResetPass(RenderPassEvent.AfterRendering,"Endfield release character cast inputs");
            pass=new CastPass(this);
        }
        bool EnsureResources()
        {
            if(settings==null)settings=new Settings();
            if(settings.nativeResolveShader==null)settings.nativeResolveShader=Shader.Find("Hidden/HoShader/Endfield/NativeRoleShadowResolve");
            if(settings.utilityShader==null)settings.utilityShader=Shader.Find("Hidden/HoShader/Endfield/CharacterShadowUtility");
            if(settings.nativeResolveShader==null||settings.utilityShader==null)return false;
            if(nativeResolve==null||nativeResolve.shader!=settings.nativeResolveShader)
            {CoreUtils.Destroy(nativeResolve);nativeResolve=CoreUtils.CreateEngineMaterial(settings.nativeResolveShader);}
            if(utility==null||utility.shader!=settings.utilityShader)
            {CoreUtils.Destroy(utility);utility=CoreUtils.CreateEngineMaterial(settings.utilityShader);}
            for(int i=0;i<3;i++)
            {
                if(constants[i]==null)constants[i]=new ComputeBuffer(ConstantFloatCounts[i],4,ComputeBufferType.Constant);
                nativeResolve.SetConstantBuffer(Shader.PropertyToID(ConstantNames[i]),constants[i],0,ConstantFloatCounts[i]*4);
                utility.SetConstantBuffer(Shader.PropertyToID(ConstantNames[i]),constants[i],0,ConstantFloatCounts[i]*4);
            }
            return nativeResolve.shader.isSupported&&utility.shader.isSupported;
        }
        public override void AddRenderPasses(ScriptableRenderer renderer,ref RenderingData renderingData)
        {
            if(pass==null)Create();
            pass.ConfigureInput(ScriptableRenderPassInput.Depth);
            renderer.EnqueuePass(begin);renderer.EnqueuePass(pass);renderer.EnqueuePass(end);
        }
        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(nativeResolve);CoreUtils.Destroy(utility);nativeResolve=utility=null;
            for(int i=0;i<3;i++){constants[i]?.Dispose();constants[i]=null;}
        }
        sealed class ResetPass:ScriptableRenderPass
        {
            readonly string label;sealed class Data{}
            public ResetPass(RenderPassEvent when,string label){renderPassEvent=when;this.label=label;}
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
            {
                using(var builder=graph.AddRasterRenderPass<Data>(label,out _))
                {
                    builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((Data _,RasterGraphContext context)=>
                    {
                        context.cmd.SetGlobalFloat(EndfieldExternalInputs.NativeShadowMaskValid,0);
                        context.cmd.SetGlobalFloat(EndfieldExternalInputs.HairTShadowInputsValid,0);
                        context.cmd.SetGlobalFloat("_EndfieldFurRoleShadowValid",0);
                        context.cmd.SetGlobalFloat("_EndfieldFurLegacyRoleForDiagnostics",0);
                        context.cmd.SetGlobalVector(EndfieldExternalInputs.PunctualResources,Vector4.zero);
                        context.cmd.SetGlobalVector("_EndfieldPunctualDepthZBufferParams",Vector4.zero);
                        context.cmd.SetGlobalVector("_EndfieldPunctualScreenParams",Vector4.zero);
                    });
                }
            }
        }
        sealed class CastPass:ScriptableRenderPass
        {
            readonly EndfieldCharacterShadowRendererFeature owner;
            sealed class AtlasData
            {public EndfieldCharacterShadow.Frame frame;public TextureHandle depth;public Matrix4x4 gpuVP;public Rect viewport;public bool role;}
            sealed class SpotAtlasData {public EndfieldCharacterShadow.Frame frame;public TextureHandle depth;}
            sealed class BridgeData{public TextureHandle depth;public Material utility;}
            sealed class SamplerProbeData {public TextureHandle depth;public Material utility;}
            sealed class RoleData
            {
                public EndfieldCharacterShadowRendererFeature owner;
                public EndfieldCharacterShadow.Frame frame;
                public TextureHandle atlas,depth,normals,ownerTexture,depthStencil,output;
                public int width,height,camera,frameNumber;
                public bool publish;
            }
            sealed class HairData
            {
                public EndfieldCharacterShadow.Frame frame;public TextureHandle rawRole,atlas,depthAtlas;
                public Material utility;public int width,height;
            }
            sealed class PunctualData
            {
                public EndfieldCharacterShadowRendererFeature owner;
                public EndfieldCharacterShadow.Frame frame;
                public TextureHandle output,depth,normals,ownerTexture,depthStencil,cameraDepth;
                public TextureHandle[] atlases;
                public TextureHandle nativeDepthAtlas;
                public Matrix4x4[] spotMatrices;
                public int width,height,camera,frameNumber;
                public bool cameraDepthValid;
                public Vector4 zParams;
            }
            sealed class DebugData
            {
                public TextureHandle[] textures;
                public string[] labels;
                public TextureFormat[] formats;
                public int[] widths,heights,slices;
                public int camera,frame;
                public Action<DebugReadback> callback;
            }
            public CastPass(EndfieldCharacterShadowRendererFeature owner)
            {this.owner=owner;renderPassEvent=(RenderPassEvent)((int)RenderPassEvent.BeforeRenderingOpaques+1);}
            public override void RecordRenderGraph(RenderGraph graph,ContextContainer frameData)
            {
                var product=frameData.GetOrCreate<EndfieldCharacterShadowProduct>();product.Reset();
                owner.LastOutlineInputStatus="No current-camera source Shadow Frame was built.";
                var cameraData=frameData.Get<UniversalCameraData>();var camera=cameraData.camera;
                var source=camera!=null?camera.GetComponent<EndfieldCharacterShadow>():null;
                if(source==null||!source.isActiveAndEnabled)return;
                source.LastRoleMaskValid=source.LastPunctualVisibilityValid=false;
                source.LastRoleCasterDrawCount=source.LastPunctualCasterDrawCount=source.LastHairTReceiverDrawCount=source.LastResolvedLights=0;
                if(cameraData.renderType!=CameraRenderType.Base||camera.cameraType!=CameraType.Game
                    ||cameraData.xr!=null&&cameraData.xr.enabled||camera.orthographic||camera.rect!=new Rect(0,0,1,1)
                    ||cameraData.cameraTargetDescriptor.useDynamicScale||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11
                    ||!SystemInfo.usesReversedZBuffer)
                {Reject(source,"Live original role filtering currently requires a perspective fixed-resolution D3D11 reversed-Z Game base camera.");return;}
                var receivers=frameData.GetOrCreate<EndfieldCharacterReceiverProduct>();
                var receiverSource=camera.GetComponent<EndfieldCharacterReceiver>();
                if(!receivers.IsValid||receivers.CameraInstanceId!=camera.GetInstanceID()||receiverSource==null||receiverSource.subject!=source.subject||receiverSource.roleIndex!=0)
                {Reject(source,"Current-camera role0 owner/oct-normal/depth/stencil receiver product is missing or belongs to another actor.");return;}
                if(!owner.EnsureResources()){Reject(source,"Assign supported native role resolve and live shadow utility shaders.");return;}
                int width=receivers.Width,height=receivers.Height;
                var gpuProjection=GL.GetGPUProjectionMatrix(cameraData.GetProjectionMatrix(),true);
                if(!source.TryBuild(camera,width,height,gpuProjection,cameraData.GetViewMatrix(),out var frame,out string reason))
                {Reject(source,reason);return;}
                product.CameraInstanceId=camera.GetInstanceID();
                // Freeze the same policy used to create this graph's actual atlas handles.
                bool roleCastingEnabled=source.enableRoleShadows;
                bool punctualCastingEnabled=source.enablePunctualShadows;
                bool outlineReady=EndfieldOutlineShadowInputs.TryBuild(camera,Time.frameCount,frame,
                    roleCastingEnabled?EndfieldOutlineShadowInputs.CastPolicy.SourceEnabled:EndfieldOutlineShadowInputs.CastPolicy.ExplicitNoCast,
                    punctualCastingEnabled?EndfieldOutlineShadowInputs.CastPolicy.SourceEnabled:EndfieldOutlineShadowInputs.CastPolicy.ExplicitNoCast,
                    out var outlineInputs,out var outlineReason);
                product.NativeOutlineShadowInputs=outlineReady?outlineInputs:default;
                owner.LastOutlineInputStatus=outlineReady
                    ?"Frozen current-camera raw Role4 and original stable-slice Spot receiver inputs."
                    :outlineReason;
                // A failed new Outline snapshot must not break the established HairT/Fur producers.
                // Native Outline's own validity remains zero and its shader must clip, never fall back.
                if(roleCastingEnabled)
                {
                    var nativeRole=camera.GetComponent<EndfieldNativeRoleReceiver>();
                    var roleDepth=RecordAtlas(graph,frame,frame.roleGpuVP,frame.roleAtlasWidth,frame.roleAtlasHeight,frame.roleViewport,true,"role0");
                    var roleAtlas=RecordBridge(graph,roleDepth,frame.roleAtlasWidth,frame.roleAtlasHeight,"role0");
                    var mask=graph.CreateTexture(new TextureDesc(width,height){name="Endfield live opaque native role RG",format=GraphicsFormat.R8G8_UNorm,
                        clearBuffer=true,clearColor=Color.white,filterMode=FilterMode.Point,msaaSamples=MSAASamples.None});
                    using(var builder=graph.AddUnsafePass<RoleData>("Endfield original role resolve on live classified receivers",out var data))
                    {
                        data.owner=owner;data.frame=frame;data.atlas=roleAtlas;data.depth=receivers.RawDepth;data.normals=receivers.Normals;
                        data.ownerTexture=receivers.Owner;data.depthStencil=receivers.DepthStencil;data.output=mask;data.width=width;data.height=height;
                        data.camera=camera.GetInstanceID();data.frameNumber=Time.frameCount;
                        data.publish=nativeRole==null;
                        builder.UseTexture(roleAtlas,AccessFlags.Read);builder.UseTexture(data.depth,AccessFlags.Read);builder.UseTexture(data.normals,AccessFlags.Read);
                        builder.UseTexture(data.ownerTexture,AccessFlags.Read);builder.UseTexture(data.depthStencil,AccessFlags.Read);builder.UseTexture(mask,AccessFlags.WriteAll);
                        if(data.publish)builder.SetGlobalTextureAfterPass(mask,EndfieldExternalInputs.NativeShadowMask);
                        builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc(static(RoleData d,UnsafeGraphContext context)=>
                        {
                            var cmd=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);UploadConstants(cmd,d.frame,d.owner);
                            cmd.SetGlobalTexture("_EFRR_Depth",d.depth);cmd.SetGlobalTexture("_EFRR_Normal",d.normals);
                            cmd.SetGlobalTexture("_EFRR_Owner",d.ownerTexture);cmd.SetGlobalTexture("_EFRR_Atlas",d.atlas);
                            cmd.SetRenderTarget(d.output,d.depthStencil);cmd.SetViewport(new Rect(0,0,d.width,d.height));
                            cmd.ClearRenderTarget(false,true,Color.white);cmd.DrawProcedural(Matrix4x4.identity,d.owner.nativeResolve,1,MeshTopology.Triangles,3,1);
                            if(d.publish)cmd.SetGlobalFloat(EndfieldExternalInputs.NativeShadowMaskValid,1);
                            d.frame.source.LastRoleMaskValid=d.publish;d.frame.source.LastRoleCasterDrawCount=d.frame.draws.Length;
                            d.owner.LastExecutedCameraInstanceId=d.camera;d.owner.LastExecutedFrame=d.frameNumber;
                            d.frame.source.LastExecutedCameraInstanceId=d.camera;d.frame.source.LastExecutedFrame=d.frameNumber;
                            d.owner.LastStatus=d.frame.source.LastStatus="Recorded original Gather16 raw role resolve from current animated caster and shared native-layout receiver attachments.";
                        });
                    }
                    product.RoleAtlas=roleAtlas;product.RoleDepthAtlas=roleDepth;product.RoleMask=mask;
                    product.GeometricRoleMask=mask;
                    product.HairTMask=RecordHairT(graph,frame,mask,roleAtlas,roleDepth,receivers.DepthStencil,width,height);
                    if(nativeRole!=null)
                    {
                        product.RoleMask=EndfieldNativeRoleReceiverInputs.Record(graph,frameData,camera,nativeRole,frame,
                            roleAtlas,receivers.Normals,width,height,owner.nativeResolve,owner.constants,out var publication);
                        product.NativeRolePublication=publication;
                    }
                }
                if(frame.punctualLights.Length>0)
                {
                    var atlases=new TextureHandle[punctualCastingEnabled?frame.punctualLights.Length:0];var matrices=new Matrix4x4[atlases.Length];
                    var spotDepth=punctualCastingEnabled?RecordPunctualAtlas(graph,frame):TextureHandle.nullHandle;
                    var spotAtlas=punctualCastingEnabled?RecordBridge(graph,spotDepth,6144,4096,"original punctual tiles"):TextureHandle.nullHandle;
                    for(int i=0;i<atlases.Length;i++)
                    {
                        atlases[i]=spotAtlas;matrices[i]=frame.punctualMatrices[i];
                    }
                    var visibility=graph.CreateTexture(new TextureDesc(width,height){name="Endfield live current-camera punctual cast visibility",
                        dimension=TextureDimension.Tex2DArray,slices=EndfieldPunctualPublisher.MaximumLights,format=GraphicsFormat.R8_UNorm,
                        clearBuffer=false,filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,msaaSamples=MSAASamples.None});
                    var resources=frameData.Get<UniversalResourceData>();var cameraDepth=resources.cameraDepthTexture;
                    bool depthValid=cameraDepth.IsValid();
                    using(var builder=graph.AddUnsafePass<PunctualData>("Endfield source punctual and Rim live cast visibility",out var data))
                    {
                        data.owner=owner;data.frame=frame;data.output=visibility;data.atlases=atlases;data.spotMatrices=matrices;data.nativeDepthAtlas=spotDepth;
                        data.depth=receivers.RawDepth;data.normals=receivers.Normals;data.ownerTexture=receivers.Owner;data.depthStencil=receivers.DepthStencil;
                        data.width=width;data.height=height;data.camera=camera.GetInstanceID();data.frameNumber=Time.frameCount;
                        data.cameraDepth=cameraDepth;data.cameraDepthValid=depthValid;
                        data.zParams=depthValid?EndfieldPunctualVisibilityRendererFeature.DepthParameters(camera.nearClipPlane,camera.farClipPlane,true):Vector4.zero;
                        builder.UseTexture(visibility,AccessFlags.WriteAll);
                        if(spotAtlas.IsValid())builder.UseTexture(spotAtlas,AccessFlags.Read);
                        if(spotDepth.IsValid())
                        {
                            builder.UseTexture(spotDepth,AccessFlags.Read);
                            builder.SetGlobalTextureAfterPass(spotDepth,Shader.PropertyToID("_EndfieldSpotDepthAtlas"));
                        }
                        builder.UseTexture(data.depth,AccessFlags.Read);builder.UseTexture(data.normals,AccessFlags.Read);builder.UseTexture(data.ownerTexture,AccessFlags.Read);
                        builder.UseTexture(data.depthStencil,AccessFlags.Read);
                        builder.SetGlobalTextureAfterPass(visibility,EndfieldExternalInputs.PunctualShadowVisibility);
                        if(depthValid){builder.UseTexture(cameraDepth,AccessFlags.Read);builder.SetGlobalTextureAfterPass(cameraDepth,EndfieldExternalInputs.PunctualCameraDepth);}
                        builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                        builder.SetRenderFunc((PunctualData d,UnsafeGraphContext context)=>
                        {
                            var cmd=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);UploadConstants(cmd,d.frame,d.owner);
                            for(int slice=0;slice<EndfieldPunctualPublisher.MaximumLights;slice++)
                            {cmd.SetRenderTarget(d.output,0,CubemapFace.Unknown,slice);cmd.ClearRenderTarget(false,true,Color.white);}
                            cmd.SetViewport(new Rect(0,0,d.width,d.height));
                            cmd.SetGlobalTexture("_EFRR_Depth",d.depth);cmd.SetGlobalTexture("_EFRR_Normal",d.normals);cmd.SetGlobalTexture("_EFRR_Owner",d.ownerTexture);
                            var transparentMatrices=new Matrix4x4[EndfieldPunctualPublisher.MaximumLights];
                            var transparentPositions=new Vector4[EndfieldPunctualPublisher.MaximumLights];
                            var transparentBiases=new Vector4[EndfieldPunctualPublisher.MaximumLights];
                            var transparentTiles=new Vector4[EndfieldPunctualPublisher.MaximumLights];
                            for(int i=0;i<d.atlases.Length;i++)
                            {
                                var light=d.frame.punctualLights[i];
                                var contract=d.frame.punctualContracts[i];
                                transparentMatrices[light.slice]=d.spotMatrices[i];
                                transparentPositions[light.slice]=new Vector4(light.position.x,light.position.y,light.position.z,contract.biasAndFade.x);
                                transparentBiases[light.slice]=contract.biasAndFade;
                                transparentTiles[light.slice]=contract.tileMinMax;
                                cmd.SetGlobalTexture("_EFRR_Atlas",d.atlases[i]);cmd.SetGlobalMatrix("_EndfieldSpotWorldToShadow",d.spotMatrices[i]);
                                cmd.SetGlobalTexture("_EndfieldSpotDepthAtlas",d.nativeDepthAtlas);
                                cmd.SetGlobalVector("_EndfieldSpotPositionBias",new Vector4(light.position.x,light.position.y,light.position.z,contract.biasAndFade.x));
                                cmd.SetGlobalVector("_EndfieldSpotAtlasInfo",new Vector4(1f/6144,1f/4096,6144,4096));
                                cmd.SetGlobalVector("_EndfieldSpotBiasFade",contract.biasAndFade);cmd.SetGlobalVector("_EndfieldSpotTile",contract.tileMinMax);
                                var color=new RenderTargetIdentifier(d.output,0,CubemapFace.Unknown,light.slice);
                                cmd.SetRenderTarget(color,d.depthStencil);cmd.DrawProcedural(Matrix4x4.identity,d.owner.utility,1,MeshTopology.Triangles,3,1);
                            }
                            cmd.SetGlobalMatrixArray("_EndfieldTransparentSpotWorldToShadow",transparentMatrices);
                            cmd.SetGlobalVectorArray("_EndfieldTransparentSpotPositionBias",transparentPositions);
                            cmd.SetGlobalVectorArray("_EndfieldTransparentSpotBiasFade",transparentBiases);
                            cmd.SetGlobalVectorArray("_EndfieldTransparentSpotTile",transparentTiles);
                            cmd.SetGlobalVector("_EndfieldPunctualDepthZBufferParams",d.zParams);
                            cmd.SetGlobalVector("_EndfieldPunctualScreenParams",d.cameraDepthValid?new Vector4(d.width,d.height,1f+1f/d.width,1f+1f/d.height):Vector4.zero);
                            cmd.SetGlobalVector(EndfieldExternalInputs.PunctualResources,new Vector4(1,d.cameraDepthValid?1:0,EndfieldPunctualPublisher.MaximumLights,d.atlases.Length>0?1:0));
                            d.frame.source.LastPunctualVisibilityValid=true;d.frame.source.LastResolvedLights=d.atlases.Length;
                            d.frame.source.LastPunctualCasterDrawCount=d.frame.punctualDraws.Length*d.atlases.Length;
                            d.frame.source.LastExecutedCameraInstanceId=d.camera;d.frame.source.LastExecutedFrame=d.frameNumber;
                            d.owner.LastExecutedCameraInstanceId=d.camera;d.owner.LastExecutedFrame=d.frameNumber;
                            d.owner.LastStatus=d.frame.source.LastStatus=d.atlases.Length>0
                                ?"Current animated source-matrix role and punctual atlases with original Gather16 / nine-comparison PCF published. Current FBX/receiver adapters remain explicit."
                                :"Current-camera valid white punctual visibility and real depth published for the explicit no-cast policy; source Rim lamps remain active.";
                        });
                    }
                    var punctualProduct=frameData.GetOrCreate<EndfieldPunctualVisibilityProduct>();
                    punctualProduct.Visibility=visibility;punctualProduct.CameraDepth=depthValid?cameraDepth:TextureHandle.nullHandle;
                    punctualProduct.CameraInstanceId=camera.GetInstanceID();punctualProduct.SliceCount=EndfieldPunctualPublisher.MaximumLights;punctualProduct.HasCastOcclusion=punctualCastingEnabled;
                    product.PunctualVisibility=visibility;product.ShadowedLightCount=atlases.Length;
                    product.PunctualAtlas=spotAtlas;
                    product.PunctualDepthAtlas=spotDepth;
                }
                RecordDebugReadbacks(graph,frame,product,receivers,camera.GetInstanceID());
            }

            void RecordDebugReadbacks(RenderGraph graph,EndfieldCharacterShadow.Frame frame,
                EndfieldCharacterShadowProduct product,EndfieldCharacterReceiverProduct receivers,int camera)
            {
                if(owner.debugCallback==null||owner.debugCamera!=camera)return;
                var textures=new System.Collections.Generic.List<TextureHandle>();
                var labels=new System.Collections.Generic.List<string>();
                var formats=new System.Collections.Generic.List<TextureFormat>();
                var widths=new System.Collections.Generic.List<int>();var heights=new System.Collections.Generic.List<int>();
                var slices=new System.Collections.Generic.List<int>();
                void Add(TextureHandle texture,string label,int width,int height,TextureFormat format,int slice=0)
                {if(!texture.IsValid())return;textures.Add(texture);labels.Add(label);widths.Add(width);heights.Add(height);formats.Add(format);slices.Add(slice);}
                Add(product.RoleAtlas,"role-atlas",frame.roleAtlasWidth,frame.roleAtlasHeight,TextureFormat.RFloat);
                Add(product.RoleMask,"role-mask",receivers.Width,receivers.Height,TextureFormat.RGBA32);
                if(product.NativeRolePublication!=null)Add(product.GeometricRoleMask,"geometric-role-mask",receivers.Width,receivers.Height,TextureFormat.RGBA32);
                Add(product.HairTMask,"hairt-mask",receivers.Width,receivers.Height,TextureFormat.RGBA32);
                Add(product.PunctualAtlas,"punctual-atlas",6144,4096,TextureFormat.RFloat);
                if(product.PunctualDepthAtlas.IsValid())
                    Add(RecordCompareProbe(graph,product.PunctualDepthAtlas),"punctual-compare-probe",2,1,TextureFormat.RFloat);
                foreach(var light in frame.punctualLights)
                    Add(product.PunctualVisibility,"punctual-slice-"+light.slice,receivers.Width,receivers.Height,TextureFormat.RFloat,light.slice);
                Add(receivers.RawDepth,"receiver-depth",receivers.Width,receivers.Height,TextureFormat.RFloat);
                Add(receivers.Owner,"receiver-owner",receivers.Width,receivers.Height,TextureFormat.RGBA32);
                Add(receivers.Normals,"receiver-normal",receivers.Width,receivers.Height,TextureFormat.RGBA32);
                using(var builder=graph.AddUnsafePass<DebugData>("Endfield one-shot actual character shadow GPU readbacks",out var data))
                {
                    data.textures=textures.ToArray();data.labels=labels.ToArray();data.formats=formats.ToArray();
                    data.widths=widths.ToArray();data.heights=heights.ToArray();data.slices=slices.ToArray();
                    data.camera=camera;data.frame=Time.frameCount;data.callback=owner.debugCallback;
                    foreach(var texture in data.textures)builder.UseTexture(texture,AccessFlags.Read);
                    builder.AllowPassCulling(false);
                    builder.SetRenderFunc((DebugData d,UnsafeGraphContext context)=>
                    {
                        var cmd=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                        for(int i=0;i<d.textures.Length;i++)
                        {
                            var callback=d.callback;
                            var result=new DebugReadback {label=d.labels[i],cameraInstanceId=d.camera,frame=d.frame,
                                width=d.widths[i],height=d.heights[i],format=d.formats[i],expectedReadbacks=d.textures.Length};
                            cmd.RequestAsyncReadback((Texture)d.textures[i],0,0,d.widths[i],0,d.heights[i],d.slices[i],1,d.formats[i],request=>
                            {
                                if(request.hasError)result.error="GPU readback failed.";
                                else result.data=request.GetData<byte>().ToArray();
                                callback(result);
                            });
                        }
                    });
                }
                owner.debugCallback=null;owner.debugCamera=0;
            }
            TextureHandle RecordCompareProbe(RenderGraph graph,TextureHandle depth)
            {
                var target=graph.CreateTexture(new TextureDesc(2,1){name="Endfield actual punctual comparison sampler diagnostic",format=GraphicsFormat.R32_SFloat,
                    clearBuffer=false,filterMode=FilterMode.Point,msaaSamples=MSAASamples.None});
                using(var builder=graph.AddRasterRenderPass<SamplerProbeData>("Endfield empty-depth and hardware comparison direction probe",out var data))
                {
                    data.depth=depth;data.utility=owner.utility;builder.UseTexture(depth,AccessFlags.Read);builder.SetRenderAttachment(target,0,AccessFlags.Write);
                    builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((SamplerProbeData d,RasterGraphContext context)=>
                    {context.cmd.SetGlobalTexture("_EndfieldSpotDepthAtlas",d.depth);context.cmd.DrawProcedural(Matrix4x4.identity,d.utility,3,MeshTopology.Triangles,3,1);});
                }
                return target;
            }

            TextureHandle RecordAtlas(RenderGraph graph,EndfieldCharacterShadow.Frame frame,Matrix4x4 gpuVP,int width,int height,Rect viewport,bool role,string label)
            {
                var atlas=graph.CreateTexture(new TextureDesc(width,height){name="Endfield live D16 atlas "+label,
                    format=GraphicsFormat.D16_UNorm,isShadowMap=false,clearBuffer=false,filterMode=FilterMode.Point,
                    wrapMode=TextureWrapMode.Clamp,msaaSamples=MSAASamples.None});
                using(var builder=graph.AddUnsafePass<AtlasData>("Endfield animated original-alpha casters "+label,out var data))
                {
                    data.frame=frame;data.depth=atlas;data.gpuVP=gpuVP;data.viewport=viewport;data.role=role;
                    builder.UseTexture(atlas,AccessFlags.WriteAll);builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((AtlasData d,UnsafeGraphContext context)=>
                    {
                        var cmd=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);
                        cmd.SetRenderTarget(d.depth);cmd.ClearRenderTarget(RTClearFlags.Depth,Color.clear,1,0);
                        cmd.SetViewport(d.viewport);cmd.SetGlobalMatrix("_EndfieldCharacterAtlasGpuVP",d.gpuVP);cmd.SetGlobalDepthBias(0,0);
                        foreach(var draw in d.frame.draws)cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.casterPass);
                        cmd.SetGlobalDepthBias(0,0);
                    });
                }
                return atlas;
            }
            TextureHandle RecordPunctualAtlas(RenderGraph graph,EndfieldCharacterShadow.Frame frame)
            {
                var atlas=graph.CreateTexture(new TextureDesc(6144,4096){name="Endfield current original punctual D16 atlas",
                    format=GraphicsFormat.D16_UNorm,isShadowMap=true,clearBuffer=false,filterMode=FilterMode.Bilinear,
                    wrapMode=TextureWrapMode.Clamp,msaaSamples=MSAASamples.None});
                using(var builder=graph.AddUnsafePass<SpotAtlasData>("Endfield animated original punctual matrix and tile casters",out var data))
                {
                    data.frame=frame;data.depth=atlas;builder.UseTexture(atlas,AccessFlags.WriteAll);
                    builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((SpotAtlasData d,UnsafeGraphContext context)=>
                    {
                        var cmd=CommandBufferHelpers.GetNativeCommandBuffer(context.cmd);cmd.SetRenderTarget(d.depth);
                        cmd.ClearRenderTarget(RTClearFlags.Depth,Color.clear,1,0);cmd.SetGlobalDepthBias(0,0);
                        for(int i=0;i<d.frame.punctualLights.Length;i++)
                        {
                            var tile=d.frame.punctualContracts[i].tileMinMax;
                            cmd.SetViewport(new Rect(tile.x*6144,tile.y*4096,(tile.z-tile.x)*6144,(tile.w-tile.y)*4096));
                            cmd.SetGlobalMatrix("_EndfieldCharacterAtlasGpuVP",d.frame.punctualCasterGpuVPs[i]);
                            foreach(var draw in d.frame.punctualDraws)cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.casterPass);
                        }
                        cmd.SetGlobalDepthBias(0,0);
                    });
                }
                return atlas;
            }
            TextureHandle RecordBridge(RenderGraph graph,TextureHandle depth,int width,int height,string label)
            {
                var atlas=graph.CreateTexture(new TextureDesc(width,height){name="Endfield exact D16 to R16 atlas "+label,
                    format=GraphicsFormat.R16_UNorm,filterMode=FilterMode.Trilinear,wrapMode=TextureWrapMode.Clamp,clearBuffer=false,msaaSamples=MSAASamples.None});
                using(var builder=graph.AddRasterRenderPass<BridgeData>("Endfield D16 Load to R16 "+label,out var data))
                {
                    data.depth=depth;data.utility=owner.utility;builder.UseTexture(depth,AccessFlags.Read);builder.SetRenderAttachment(atlas,0,AccessFlags.Write);
                    builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((BridgeData d,RasterGraphContext context)=>
                    {context.cmd.SetGlobalTexture("_EndfieldShadowAtlasDepth",d.depth);context.cmd.DrawProcedural(Matrix4x4.identity,d.utility,0,MeshTopology.Triangles,3,1);});
                }
                return atlas;
            }
            TextureHandle RecordHairT(RenderGraph graph,EndfieldCharacterShadow.Frame frame,TextureHandle rawRole,TextureHandle atlas,TextureHandle depthAtlas,TextureHandle depthStencil,int width,int height)
            {
                var target=graph.CreateTexture(new TextureDesc(width,height){name="Endfield current HairT strengthened role RG",format=GraphicsFormat.R8G8_UNorm,
                    filterMode=FilterMode.Point,clearBuffer=false,msaaSamples=MSAASamples.None});
                using(var builder=graph.AddRasterRenderPass<HairData>("Endfield HairT independent role resolve at current geometry",out var data))
                {
                    data.frame=frame;data.rawRole=rawRole;data.atlas=atlas;data.depthAtlas=depthAtlas;data.utility=owner.utility;data.width=width;data.height=height;
                    builder.UseTexture(rawRole,AccessFlags.Read);builder.UseTexture(atlas,AccessFlags.Read);builder.SetRenderAttachment(target,0,AccessFlags.Write);
                    builder.UseTexture(depthAtlas,AccessFlags.Read);
                    builder.SetGlobalTextureAfterPass(depthAtlas,Shader.PropertyToID("_EndfieldFurRoleDepthAtlas"));
                    builder.SetRenderAttachmentDepth(depthStencil,AccessFlags.Read);builder.SetGlobalTextureAfterPass(target,EndfieldExternalInputs.HairTShadowInputs);
                    builder.AllowPassCulling(false);builder.AllowGlobalStateModification(true);
                    builder.SetRenderFunc((HairData d,RasterGraphContext context)=>
                    {
                        context.cmd.SetGlobalTexture("_EndfieldOpaqueRoleMask",d.rawRole);context.cmd.SetGlobalFloat("_EndfieldCharacterDirectionalStrength",d.frame.strength);
                        context.cmd.DrawProcedural(Matrix4x4.identity,d.utility,2,MeshTopology.Triangles,3,1);
                        context.cmd.SetGlobalTexture("_EndfieldCharacterRoleAtlas",d.atlas);
                        context.cmd.SetGlobalMatrix("_EndfieldCharacterRoleWorldToShadow",d.frame.worldToShadow);
                        context.cmd.SetGlobalVector("_EndfieldCharacterRoleLightRay",new Vector4(d.frame.roleLightRay.x,d.frame.roleLightRay.y,d.frame.roleLightRay.z,0));
                        context.cmd.SetGlobalVector("_EndfieldCharacterRoleBias",d.frame.roleBias);
                        context.cmd.SetGlobalVector("_EndfieldCharacterRoleAtlasInfo",d.frame.roleAtlasInfo);
                        context.cmd.SetGlobalVector("_EndfieldCharacterRoleTile",new Vector4(d.frame.roleViewport.x/d.frame.roleAtlasWidth,d.frame.roleViewport.y/d.frame.roleAtlasHeight,
                            d.frame.roleViewport.width/d.frame.roleAtlasWidth,d.frame.roleViewport.height/d.frame.roleAtlasHeight));
                        context.cmd.SetGlobalMatrix("_EndfieldFurRoleWorldToShadow",d.frame.worldToShadow);
                        context.cmd.SetGlobalVector("_EndfieldFurRoleLightRay",new Vector4(d.frame.furRoleLightRay.x,d.frame.furRoleLightRay.y,d.frame.furRoleLightRay.z,0));
                        context.cmd.SetGlobalVector("_EndfieldFurRoleBias",d.frame.roleBias);
                        context.cmd.SetGlobalVector("_EndfieldFurRoleAtlasInfo",d.frame.roleAtlasInfo);
                        context.cmd.SetGlobalVector("_EndfieldFurRoleTile",new Vector4(d.frame.roleViewport.x/d.frame.roleAtlasWidth,d.frame.roleViewport.y/d.frame.roleAtlasHeight,
                            d.frame.roleViewport.width/d.frame.roleAtlasWidth,d.frame.roleViewport.height/d.frame.roleAtlasHeight));
                        context.cmd.SetGlobalFloat("_EndfieldFurRoleStrength",d.frame.strength);
                        context.cmd.SetGlobalFloat("_EndfieldFurLegacyRoleForDiagnostics",Mathf.Clamp(d.frame.source.furRoleFilterForDiagnostics,0,3));
                        context.cmd.SetGlobalFloat("_EndfieldFurRoleShadowValid",1);
                        foreach(var draw in d.frame.hairTDraws)context.cmd.DrawRenderer(draw.renderer,draw.material,draw.submesh,draw.hairTPass);
                        context.cmd.SetGlobalFloat(EndfieldExternalInputs.HairTShadowInputsValid,1);
                        d.frame.source.LastHairTReceiverDrawCount=d.frame.hairTDraws.Length;
                    });
                }
                return target;
            }
            static void UploadConstants(CommandBuffer cmd,EndfieldCharacterShadow.Frame frame,EndfieldCharacterShadowRendererFeature owner)
            {
                // Upload is queued in the executing command stream. Repeated
                // camera submissions cannot overwrite a prior recorded graph's
                // constants through a CPU SetData before that graph executes.
                cmd.SetBufferData(owner.constants[0],frame.transformConstants);
                cmd.SetBufferData(owner.constants[1],frame.globalConstants);
                cmd.SetBufferData(owner.constants[2],frame.shadowConstants);
            }
            void Reject(EndfieldCharacterShadow source,string reason){owner.LastStatus=source.LastStatus=reason;}
        }
    }
}

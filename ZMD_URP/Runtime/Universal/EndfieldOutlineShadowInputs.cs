using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>
    /// Current graph's frozen native Outline Role4 and direct Spot9 inputs.
    /// Build immediately after this camera's successful CharacterShadow.TryBuild.
    /// Owner/policy come from that recording call site; never infer them at Bind
    /// from mutable component state. Texture reads remain explicitly declared
    /// by the owning Overlay raster pass. No original resolve CB is reused.
    /// </summary>
    internal static class EndfieldOutlineShadowInputs
    {
        internal enum CastPolicy
        {
            Unavailable = 0,
            SourceEnabled = 1,
            ExplicitNoCast = 2
        }

        // Scoped shader ABI. No shared Fur/HairT/Punctual property is written here.
        internal const string StateName = "_EndfieldOutlineShadowState";
        internal const string OwnerName = "_EndfieldOutlineShadowOwner";
        internal const string RoleDepthName = "_EndfieldOutlineRoleDepthAtlas";
        internal const string SpotDepthName = "_EndfieldOutlineSpotDepthAtlas";
        internal const string RoleMatrixName = "_EndfieldOutlineRoleWorldToShadow";
        internal const string RoleRayName = "_EndfieldOutlineRoleLightRay";
        internal const string RoleBiasName = "_EndfieldOutlineRoleBias";
        internal const string RoleAtlasInfoName = "_EndfieldOutlineRoleAtlasInfo";
        internal const string RoleTileName = "_EndfieldOutlineRoleTileOffsetSize";
        internal const string RoleStrengthName = "_EndfieldOutlineRoleStrength";
        internal const string SpotMatrixName = "_EndfieldOutlineSpotWorldToShadow";
        internal const string SpotPositionName = "_EndfieldOutlineSpotPositionBias";
        internal const string SpotBiasName = "_EndfieldOutlineSpotBiasFade";
        internal const string SpotTileName = "_EndfieldOutlineSpotTileMinMax";
        internal const string SpotMetadataName = "_EndfieldOutlineSpotSliceMetadata";
        internal const string SpotAtlasInfoName = "_EndfieldOutlineSpotAtlasInfo";

        static readonly int State = Shader.PropertyToID(StateName), Owner = Shader.PropertyToID(OwnerName);
        static readonly int RoleDepth = Shader.PropertyToID(RoleDepthName), SpotDepth = Shader.PropertyToID(SpotDepthName);
        static readonly int RoleMatrix = Shader.PropertyToID(RoleMatrixName), RoleRay = Shader.PropertyToID(RoleRayName);
        static readonly int RoleBias = Shader.PropertyToID(RoleBiasName), RoleAtlasInfo = Shader.PropertyToID(RoleAtlasInfoName);
        static readonly int RoleTile = Shader.PropertyToID(RoleTileName), RoleStrength = Shader.PropertyToID(RoleStrengthName);
        static readonly int SpotMatrix = Shader.PropertyToID(SpotMatrixName), SpotPosition = Shader.PropertyToID(SpotPositionName);
        static readonly int SpotBias = Shader.PropertyToID(SpotBiasName), SpotTile = Shader.PropertyToID(SpotTileName);
        static readonly int SpotMetadata = Shader.PropertyToID(SpotMetadataName), SpotAtlasInfo = Shader.PropertyToID(SpotAtlasInfoName);

        internal readonly struct Spot
        {
            internal int StableSlice { get; }
            internal string SourceId { get; }
            internal Matrix4x4 ReceiverWorldToShadow { get; }
            internal Vector4 PositionBias { get; }
            internal Vector4 BiasAndFade { get; }
            internal Vector4 TileMinMax { get; }
            internal Vector4 AtlasInfo { get; }
            internal EndfieldPunctualPublisher.NprKind NprKind { get; }
            internal Spot(int slice, string sourceId, Matrix4x4 matrix, Vector4 position, Vector4 bias,
                Vector4 tile, Vector4 atlasInfo, EndfieldPunctualPublisher.NprKind kind)
            {
                StableSlice=slice;SourceId=sourceId;ReceiverWorldToShadow=matrix;
                PositionBias=position;BiasAndFade=bias;TileMinMax=tile;AtlasInfo=atlasInfo;NprKind=kind;
            }
        }

        /// <summary>Private arrays belong exclusively to this snapshot. Getters return values,
        /// never original Frame/contract arrays or writable arrays owned by the snapshot.</summary>
        internal readonly struct Snapshot
        {
            internal bool IsValid { get; }
            internal Camera Camera { get; }
            internal int CameraId { get; }
            internal int FrameIndex { get; }
            internal CastPolicy RolePolicy { get; }
            internal CastPolicy SpotPolicy { get; }
            internal Matrix4x4 RoleWorldToShadow { get; }
            internal Vector3 RoleRawLightRay { get; }
            internal Vector2 RoleBias { get; }
            internal Vector4 RoleTileOffsetSize { get; }
            internal Vector4 RoleAtlasInfo { get; }
            /// <summary>Source ShadowData34.x. Apply exactly once in the source
            /// Main gate AFTER raw Role4 comparison. It is not a second PCF multiplier.</summary>
            internal float DirectionalStrength { get; }
            internal Vector4 SpotAtlasInfo { get; }
            internal int SpotLightCount { get; }
            readonly Matrix4x4[] spotMatrices;
            readonly Vector4[] spotPositions, spotBiases, spotTiles, spotMetadata;
            readonly string[] spotSourceIds;

            internal Snapshot(Camera camera, int frameIndex, CastPolicy rolePolicy, CastPolicy spotPolicy,
                EndfieldCharacterShadow.Frame source, Vector4 roleTile, Vector4 spotAtlasInfo,
                Matrix4x4[] matrices, Vector4[] positions, Vector4[] biases, Vector4[] tiles,
                Vector4[] metadata, string[] sourceIds, int count)
            {
                IsValid=true;Camera=camera;CameraId=camera.GetInstanceID();FrameIndex=frameIndex;
                RolePolicy=rolePolicy;SpotPolicy=spotPolicy;RoleWorldToShadow=source.worldToShadow;
                RoleRawLightRay=source.furRoleLightRay;RoleBias=source.roleBias;
                RoleTileOffsetSize=roleTile;RoleAtlasInfo=source.roleAtlasInfo;DirectionalStrength=source.strength;
                SpotAtlasInfo=spotAtlasInfo;SpotLightCount=count;
                // Clone even builder-local arrays: the constructor never retains
                // an externally mutable input, including future fixture callers.
                spotMatrices=(Matrix4x4[])matrices.Clone();spotPositions=(Vector4[])positions.Clone();
                spotBiases=(Vector4[])biases.Clone();spotTiles=(Vector4[])tiles.Clone();
                spotMetadata=(Vector4[])metadata.Clone();spotSourceIds=(string[])sourceIds.Clone();
            }

            internal bool TryGetSpot(int stableSlice, out Spot spot)
            {
                spot=default;
                if(!IsValid||stableSlice<0||stableSlice>=EndfieldPunctualPublisher.MaximumLights
                    ||spotMetadata[stableSlice].x!=1f)return false;
                spot=new Spot(stableSlice,spotSourceIds[stableSlice],spotMatrices[stableSlice],spotPositions[stableSlice],
                    spotBiases[stableSlice],spotTiles[stableSlice],SpotAtlasInfo,
                    (EndfieldPunctualPublisher.NprKind)(int)spotMetadata[stableSlice].y);
                return true;
            }

            internal void BindOwnedConstants(RasterCommandBuffer cmd)
            {
                cmd.SetGlobalMatrix(RoleMatrix,RoleWorldToShadow);
                cmd.SetGlobalVector(RoleRay,new Vector4(RoleRawLightRay.x,RoleRawLightRay.y,RoleRawLightRay.z,0));
                cmd.SetGlobalVector(EndfieldOutlineShadowInputs.RoleBias,new Vector4(RoleBias.x,RoleBias.y,0,0));
                cmd.SetGlobalVector(EndfieldOutlineShadowInputs.RoleAtlasInfo,RoleAtlasInfo);
                cmd.SetGlobalVector(RoleTile,RoleTileOffsetSize);cmd.SetGlobalFloat(RoleStrength,DirectionalStrength);
                cmd.SetGlobalVector(EndfieldOutlineShadowInputs.SpotAtlasInfo,SpotAtlasInfo);
                cmd.SetGlobalMatrixArray(SpotMatrix,spotMatrices);cmd.SetGlobalVectorArray(SpotPosition,spotPositions);
                cmd.SetGlobalVectorArray(SpotBias,spotBiases);cmd.SetGlobalVectorArray(SpotTile,spotTiles);
                cmd.SetGlobalVectorArray(SpotMetadata,spotMetadata);
            }
        }

        /// <summary>Call only immediately after this camera's successful source.TryBuild.
        /// Source Frame currently lacks its own recording ownership fields: the caller
        /// supplies these current values, not values inferred from a stale global.</summary>
        internal static bool TryBuild(Camera currentCamera, int currentFrameIndex, EndfieldCharacterShadow.Frame source,
            CastPolicy rolePolicy, CastPolicy spotPolicy, out Snapshot snapshot, out string reason)
        {
            snapshot=default;
            if(currentCamera==null||currentFrameIndex!=Time.frameCount||source==null||source.source==null
                ||source.source.GetComponent<Camera>()!=currentCamera)
                return Fail("Build only from the current camera's fresh CharacterShadow Frame in this recording.",out reason);
            if(!KnownPolicy(rolePolicy)||!KnownPolicy(spotPolicy))
                return Fail("Role and Spot require explicit source-enabled or intentional no-cast policies.",out reason);
            if(source.shadowConstants==null||source.shadowConstants.Length!=395*4)
                return Fail("The original prepared ShadowData395-row array is missing.",out reason);
            if(!Finite(source.worldToShadow)||!Finite(source.furRoleLightRay)||!Finite(source.roleBias)
                ||!Finite(source.roleAtlasInfo)||!Finite(source.strength))
                return Fail("Nonfinite prepared Role matrix/raw ray/bias/atlas/strength.",out reason);
            if(source.furRoleLightRay.sqrMagnitude<=0||source.roleAtlasInfo.x<=0||source.roleAtlasInfo.y<=0
                ||source.roleAtlasInfo.z<=0||source.roleAtlasInfo.w<=0)
                return Fail("The original Role raw ray or atlas extents are invalid.",out reason);
            Vector4 roleTile=Row(source.shadowConstants,218),spotInfo=Row(source.shadowConstants,64);
            if(!Finite(roleTile)||roleTile.z<=0||roleTile.w<=0||!Finite(spotInfo))
                return Fail("Original Role offset/size or Spot atlas-info source fields are invalid.",out reason);
            // Source-role row203 in source.shadowConstants was normalized for the old
            // opaque resolver. Use source.furRoleLightRay, which preserves the raw ray.
            if(source.roleAtlasInfo!=Row(source.shadowConstants,233)||source.roleBias!=new Vector2(source.shadowConstants[188*4],source.shadowConstants[188*4+1])
                ||source.strength!=source.shadowConstants[34*4])
                return Fail("Prepared Role scalar fields disagree with their frozen source rows.",out reason);
            if(source.punctualLights==null||source.punctualContracts==null||source.punctualMatrices==null
                ||source.punctualLights.Length!=source.punctualContracts.Length||source.punctualLights.Length!=source.punctualMatrices.Length
                ||source.punctualLights.Length>EndfieldPunctualPublisher.MaximumLights)
                return Fail("The source stable-slice Spot light/contract/receiver-matrix arrays do not match.",out reason);
            int count=source.punctualLights.Length,maximum=EndfieldPunctualPublisher.MaximumLights;
            if(count>0&&(spotInfo.x<=0||spotInfo.y<=0||spotInfo.z<=0||spotInfo.w<=0))
                return Fail("Shadowed source lights require the actual source ShadowData64 atlas info.",out reason);
            var matrices=new Matrix4x4[maximum];var positions=new Vector4[maximum];var biases=new Vector4[maximum];
            var tiles=new Vector4[maximum];var metadata=new Vector4[maximum];var ids=new string[maximum];
            for(int index=0;index<count;index++)
            {
                var light=source.punctualLights[index];var contract=source.punctualContracts[index];int slice=light.slice;
                if(slice<0||slice>=maximum||metadata[slice].x!=0||contract==null||contract.visibilitySlice!=slice
                    ||string.IsNullOrWhiteSpace(light.sourceId)||string.IsNullOrWhiteSpace(contract.evidence)
                    ||light.kind!=EndfieldPunctualPublisher.Kind.Spot||!Finite(light.position)
                    ||!Finite(source.punctualMatrices[index])||!Finite(contract.biasAndFade)||!Finite(contract.tileMinMax))
                    return Fail("Invalid or duplicate original Spot identity/slice/receiver inputs at index "+index+".",out reason);
                if(contract.tileMinMax.z<=contract.tileMinMax.x||contract.tileMinMax.w<=contract.tileMinMax.y)
                    return Fail("Original Spot min/max tile is empty at stable slice "+slice+".",out reason);
                matrices[slice]=source.punctualMatrices[index]; // RECEIVER, never punctualCasterGpuVPs.
                positions[slice]=new Vector4(light.position.x,light.position.y,light.position.z,contract.biasAndFade.x);
                biases[slice]=contract.biasAndFade;tiles[slice]=contract.tileMinMax;
                metadata[slice]=new Vector4(1,(float)light.nprKind,0,0);ids[slice]=light.sourceId;
            }
            snapshot=new Snapshot(currentCamera,currentFrameIndex,rolePolicy,spotPolicy,source,roleTile,spotInfo,
                matrices,positions,biases,tiles,metadata,ids,count);
            reason=string.Empty;return true;
        }

        /// <summary>
        /// The caller must declare UseTexture(Read) for every supplied depth handle
        /// consumed under SourceEnabled, plus AllowGlobalStateModification(true),
        /// before execution. This method does not declare graph resources.
        /// Bind immediately before the dedicated Outline draw and Reset in finally.
        /// SourceEnabled missing handles are a failure; ExplicitNoCast is a separate
        /// intentional policy whose shader returns visibility1 without sampling.
        ///
        /// State=(valid,Role CastPolicy,Spot CastPolicy,number of source shadow lights).
        /// Owner=(cameraId,frameIndex,max stable slices,transport schema1).
        /// Role comparison returns RAW4; source Main computes
        /// mad(DirectionalStrength,rawRole-1,1) exactly once (PS line811).
        /// Neither this transport nor the raw filter premultiplies that strength.
        /// </summary>
        internal static bool TryBind(in Snapshot snapshot, int expectedCameraId, in TextureHandle roleDepth,
            in TextureHandle spotDepth, in RasterGraphContext context, out string reason)
        {
            Reset(context.cmd);
            if(!snapshot.IsValid||snapshot.Camera==null||snapshot.Camera.GetInstanceID()!=snapshot.CameraId
                ||snapshot.CameraId!=expectedCameraId||snapshot.FrameIndex!=Time.frameCount)
                return Fail("Outline shadow snapshot does not belong to this current camera/frame.",out reason);
            if(snapshot.RolePolicy==CastPolicy.SourceEnabled&&!roleDepth.IsValid())
                return Fail("Native Outline Role4 requires the declared current RoleDepthAtlas.",out reason);
            if(snapshot.SpotPolicy==CastPolicy.SourceEnabled&&snapshot.SpotLightCount>0&&!spotDepth.IsValid())
                return Fail("Native Outline Spot9 requires the declared current PunctualDepthAtlas.",out reason);
            snapshot.BindOwnedConstants(context.cmd);
            if(snapshot.RolePolicy==CastPolicy.SourceEnabled)context.cmd.SetGlobalTexture(RoleDepth,roleDepth);
            if(snapshot.SpotPolicy==CastPolicy.SourceEnabled&&snapshot.SpotLightCount>0)context.cmd.SetGlobalTexture(SpotDepth,spotDepth);
            context.cmd.SetGlobalVector(Owner,new Vector4(snapshot.CameraId,snapshot.FrameIndex,EndfieldPunctualPublisher.MaximumLights,1));
            context.cmd.SetGlobalVector(State,new Vector4(1,(float)snapshot.RolePolicy,(float)snapshot.SpotPolicy,snapshot.SpotLightCount));
            reason=string.Empty;return true;
        }

        /// <summary>Own validity/owner only. Shared Fur/HairT/Punctual globals and
        /// their textures remain valid for subsequent transparent draws.</summary>
        internal static void Reset(in RasterGraphContext context)=>Reset(context.cmd);
        internal static void Reset(RasterCommandBuffer cmd)
        {
            if(cmd==null)throw new ArgumentNullException(nameof(cmd));
            cmd.SetGlobalVector(State,Vector4.zero);cmd.SetGlobalVector(Owner,Vector4.zero);
        }
        static Vector4 Row(float[] values,int row)=>new Vector4(values[row*4],values[row*4+1],values[row*4+2],values[row*4+3]);
        static bool KnownPolicy(CastPolicy policy)=>policy==CastPolicy.SourceEnabled||policy==CastPolicy.ExplicitNoCast;
        static bool Finite(float value)=>float.IsFinite(value);
        static bool Finite(Vector2 value)=>Finite(value.x)&&Finite(value.y);
        static bool Finite(Vector3 value)=>Finite(value.x)&&Finite(value.y)&&Finite(value.z);
        static bool Finite(Vector4 value)=>Finite(value.x)&&Finite(value.y)&&Finite(value.z)&&Finite(value.w);
        static bool Finite(Matrix4x4 value){for(int index=0;index<16;index++)if(!Finite(value[index]))return false;return true;}
        static bool Fail(string message,out string reason){reason=message;return false;}
    }
}

using System;
using FileId=HoShader.ZMD.Research.EndfieldNativeSceneInputCandidateV3.FileId;
namespace HoShader.ZMDURP.ResearchAnimatedGpuStageEditorV2
{
    public static class EndfieldNativeAnimatedGpuStageActualCheckV2
    {
        [Serializable] public sealed class TextureBinding{public int slot;public string assetPath,sourceProvenance;public FileId sourceFile;}
        [Serializable] public sealed class DrawBinding{public int @event,sourceCull;public TextureBinding[] textures;}
        [Serializable] public sealed class BaseConfig{public string schema,projectPath,installedAssetRoot;public FileId sceneManifest,depthConstants;public DrawBinding[] draws;public bool explicitStateConfirmed,invertCulling;public uint fullStencilSeed,halfStencilSeed;}
        [Serializable] public sealed class RoleTexture{public int @event,width,height,mips;public bool srgb;public FileId sourceRaw;}
        [Serializable] public sealed class RoleConfig{public string schema,installedAssetRoot;public FileId casterManifest;public FileId[] receiverConstants;public RoleTexture[] casterTextures;public bool sourceInvertCulling;}
        [Serializable] public sealed class Visibility{public string shaderAssetPath;public FileId[] constants;public FileId sphereVertices,sphereIndices,logShLut;}
        [Serializable] public sealed class VisibilityConfig{public Visibility visibility;}
        [Serializable] public sealed class FloorTexture{public int slot,width,height,mipCount;public FileId payload;}
        [Serializable] public sealed class Floor{public string shaderAssetPath;public FileId shaderSource,sourceVertices,sourceIndices;public FileId[] sourceIncludes,vertexConstants,pixelConstants;public FloorTexture[] textures;public int controlledSampler,sourceCull,sourceStencilRef;public bool invertCulling;}
        [Serializable] public sealed class FloorConfig{public Floor floor54,floor87;}
        [Serializable] public sealed class ReceiverSetup{public FileId[] tenTemplates;public string staticTemplateSha256;public FileId fixedWorldLightPrefix,sourceVertices,sourceIndices;}
        [Serializable] public sealed class ReceiverResources{public FileId abLut,neutralCsmAsm,neutralCloud;}
        [Serializable] public sealed class FrameSpec{public FileId naturalFrame,snapshotScene,originalSoActual,originalSoAudit,physicalActual,physicalAudit;public string canonicalPacketSha256;}
        [Serializable] public sealed class Configuration
        {
            public string schema,project,outputDirectory,installedAssetRoot,forwardAssetRoot,receiverShaderAssetPath,punctualFactoryType;
            public FileId baselineConfig,originalPreGbManifest,roleConfig,forwardManifest,sourceBinding,capsuleLocalManifest,visibilityConfig,floorConfig,receiverSetup,receiverResources,punctualConfiguration,readbackSource,forwardQualification;
            public FileId[] lockedInputs;public FrameSpec[] frames;public string[] rendererNames;public int[] explicitCapsuleSelection;public string capsuleSelectionProvenance;public bool includeVisor;
        }
    }
}

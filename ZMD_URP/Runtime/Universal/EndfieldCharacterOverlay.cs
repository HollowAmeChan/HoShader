using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoShader.ZMDURP.Universal
{
    /// <summary>Original eye/hair Overlay contract on this camera's live actor.
    /// Material formulas are original; current Unity skinning/view/receiver
    /// attachments and decoded punctual enumeration are explicit adapters.</summary>
    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    [AddComponentMenu("HoShader/Endfield/Character Overlay")]
    public sealed class EndfieldCharacterOverlay : MonoBehaviour
    {
        public Transform subject;
        public bool visualEnabled = true;
        public Texture3D integratedLightScattering;
        [Min(0)] public float opaqueOcclusionTolerance = .002f;
        [TextArea] public string sourceFogEvidence;
        [SerializeField] Vector4[] capturedFog;
        [SerializeField] Matrix4x4 sourceToWorld = Matrix4x4.identity;
        [SerializeField] SkinnedMeshRenderer lateHairRenderer;
        [SerializeField] int lateHairMaterialSlot = -1;
        [SerializeField] int lateHairRendererIndex = -1;
        [SerializeField, TextArea] string lateHairEvidence;
        [SerializeField] bool publishEarlyPreDepth;
        [SerializeField, TextArea] string earlyPreDepthEvidence;
        [Tooltip("Original _DirectionalLightDirection.x used by the Overlay view-X offset; not the transformed URP light direction.")]
        public float sourceDirectionalLightX;

        public int LastExecutedCameraInstanceId { get; internal set; }
        public int LastExecutedFrame { get; internal set; } = -1;
        public int LastExecutedDrawCount { get; internal set; }
        public int LastPreDepthDrawCount { get; internal set; }
        public int LastIrisStencilDrawCount { get; internal set; }
        public int LastLateHairDrawCount { get; internal set; }
        public int LastDepthBridgeDrawCount { get; internal set; }
        public string LastStatus { get; internal set; } = "Not rendered.";

        public bool PublishEarlyPreDepth => publishEarlyPreDepth;
        [NonSerialized] public bool suppressEarlyDepthPublicationForDiagnostics;
        internal bool HasEarlyPreDepthEvidence => !string.IsNullOrWhiteSpace(earlyPreDepthEvidence);

        /// <summary>Opt in only when captured early cards and later ordinary
        /// transparents share depth. The private stencil remains isolated.</summary>
        public void SetEarlyPreDepthContract(bool publish, string evidence)
        {
            if (publish && (HasLateHairContract || string.IsNullOrWhiteSpace(evidence)))
                throw new ArgumentException("Early PreDepth publication requires shared source-depth evidence and no late-Hair contract.");
            publishEarlyPreDepth = publish;
            earlyPreDepthEvidence = evidence;
        }

        public void SetLateHairContract(SkinnedMeshRenderer renderer, int materialSlot, int rendererIndex, string evidence)
        {
            if (renderer == null || subject == null || !renderer.transform.IsChildOf(subject)
                || renderer.sharedMesh == null || renderer.sharedMesh.subMeshCount == 0 || materialSlot < 0
                || materialSlot >= renderer.sharedMaterials.Length || rendererIndex < 0 || string.IsNullOrWhiteSpace(evidence))
                throw new ArgumentException("Require an actor HairT submesh, the dedicated camera renderer index and capture evidence.");
            lateHairRenderer = renderer;
            lateHairMaterialSlot = materialSlot;
            lateHairRendererIndex = rendererIndex;
            lateHairEvidence = evidence;
        }

        internal bool HasLateHairContract => lateHairRendererIndex >= 0;

        internal bool TryGetLateHair(UniversalCameraData cameraData, out SkinnedMeshRenderer renderer, out int slot)
        {
            renderer = lateHairRenderer;
            slot = lateHairMaterialSlot;
            var asset = UniversalRenderPipeline.asset;
            if (asset == null || lateHairRendererIndex < 0 || lateHairRendererIndex >= asset.rendererDataList.Length
                || renderer == null || slot < 0 || string.IsNullOrWhiteSpace(lateHairEvidence) || subject == null
                || !renderer.transform.IsChildOf(subject) || !renderer.enabled || !renderer.gameObject.activeInHierarchy
                || renderer.sharedMesh == null || renderer.sharedMesh.subMeshCount == 0 || slot >= renderer.sharedMaterials.Length
                || asset.rendererDataList[lateHairRendererIndex] is not UniversalRendererData data
                || !ReferenceEquals(asset.GetRenderer(lateHairRendererIndex), cameraData.renderer)) return false;
            int layer = 1 << renderer.gameObject.layer;
            return (data.transparentLayerMask.value & layer) == 0 && (cameraData.camera.cullingMask & layer) != 0;
        }

        public void SetFogContract(byte[] sourceGlobals, Matrix4x4 sourceToPreview, string evidence)
        {
            capturedFog=EndfieldSourceFogInputs.ReadGlobals(sourceGlobals,sourceToPreview,evidence);
            sourceToWorld=sourceToPreview;sourceFogEvidence=evidence;
        }
        internal bool TryGetFog(Camera camera, out Vector4[] fog, out Matrix4x4 worldToSource,
            out Vector4 sourceCamera, out Vector4 sourceBackward, out string reason)
        {
            if(!EndfieldSourceFogInputs.TryGet(camera,capturedFog,sourceToWorld,sourceFogEvidence,integratedLightScattering,
                out fog,out worldToSource,out sourceCamera,out sourceBackward,out reason))return false;
            if (!float.IsFinite(sourceDirectionalLightX) || !float.IsFinite(opaqueOcclusionTolerance) || opaqueOcclusionTolerance < 0)
            { reason = "Overlay light offset or opaque depth tolerance is invalid."; return false; }
            reason = null; return true;
        }

    }
}

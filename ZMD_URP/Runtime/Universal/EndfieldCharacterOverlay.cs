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
            if (sourceGlobals == null || sourceGlobals.Length < 88*16 || string.IsNullOrWhiteSpace(evidence))
                throw new ArgumentException("Require original global fog rows71..87 and provenance.");
            if (!Rigid(sourceToPreview)) throw new ArgumentException("Require a rigid finite source-to-preview coordinate map.");
            var fog = new Vector4[17];
            for (int row=0; row<17; row++) for (int column=0; column<4; column++)
            {
                float value = BitConverter.ToSingle(sourceGlobals,(row+71)*16+column*4);
                if (!float.IsFinite(value)) throw new ArgumentException("Source fog contains non-finite fields.");
                fog[row][column] = value;
            }
            capturedFog = fog; sourceToWorld = sourceToPreview; sourceFogEvidence = evidence;
        }
        internal bool TryGetFog(Camera camera, out Vector4[] fog, out Matrix4x4 worldToSource,
            out Vector4 sourceCamera, out Vector4 sourceBackward, out string reason)
        {
            fog = capturedFog; worldToSource = sourceToWorld.inverse;
            sourceCamera = worldToSource.MultiplyPoint3x4(camera.transform.position);
            sourceBackward = worldToSource.MultiplyVector(-camera.transform.forward);
            if (fog == null || fog.Length != 17 || string.IsNullOrWhiteSpace(sourceFogEvidence) || !Rigid(sourceToWorld))
            { reason = "Explicit source fog rows and source-to-world contract are missing."; return false; }
            foreach (var row in fog) for(int c=0;c<4;c++) if (!float.IsFinite(row[c]))
            { reason = "Non-finite source fog field."; return false; }
            if (fog[12].z > 0 && integratedLightScattering == null)
            { reason = "Original volumetric fog is active; its 3D integrated-scattering resource must be supplied."; return false; }
            if (!float.IsFinite(sourceDirectionalLightX) || !float.IsFinite(opaqueOcclusionTolerance) || opaqueOcclusionTolerance < 0)
            { reason = "Overlay light offset or opaque depth tolerance is invalid."; return false; }
            reason = null; return true;
        }
        static bool Rigid(Matrix4x4 m)
        {
            for(int i=0;i<16;i++) if (!float.IsFinite(m[i])) return false;
            Vector3 x=m.GetColumn(0),y=m.GetColumn(1),z=m.GetColumn(2);
            return Mathf.Abs(x.sqrMagnitude-1)<1e-4f && Mathf.Abs(y.sqrMagnitude-1)<1e-4f && Mathf.Abs(z.sqrMagnitude-1)<1e-4f
                && Mathf.Abs(Vector3.Dot(x,y))<1e-4f && Mathf.Abs(Vector3.Dot(x,z))<1e-4f && Mathf.Abs(Vector3.Dot(y,z))<1e-4f
                && Mathf.Abs(Vector3.Dot(Vector3.Cross(x,y),z)-1)<1e-4f
                && Mathf.Abs(m.m30)+Mathf.Abs(m.m31)+Mathf.Abs(m.m32)+Mathf.Abs(m.m33-1)<1e-4f;
        }
    }
}

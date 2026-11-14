using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP
{
    /// <summary>Publishes actor CPs per renderer and updates camera-follow for each rendering camera.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class EndfieldIlluminationPublisher : MonoBehaviour
    {
        public EndfieldIlluminationProfile profile;
        public Renderer[] targetRenderers;
        [Tooltip("Optional exact native palette origin. Leave null when its identity has not been recovered.")]
        public Transform verifiedPaletteOrigin;
        [Tooltip("Verified native-origin coordinate in the assigned imported Transform; normally zero. Preserves explicit exporter coordinate corrections.")]
        public Vector3 verifiedPaletteOriginLocalOffset;
        [TextArea] public string paletteOriginEvidence;
        [Tooltip("If no verified origin exists, explicitly permit a horizontal-geometric-normal probe adapter for research.")]
        public bool permitGeometricProbeAdapter;
        public string LastPublicationStatus { get; private set; }

        static readonly int StateId = Shader.PropertyToID("_EndfieldIlluminationState");
        static readonly int OriginId = Shader.PropertyToID("_EndfieldIlluminationPaletteOrigin");
        static readonly int ForcedSceneShadowId = Shader.PropertyToID("_EndfieldForcedSceneShadow");
        static readonly int SurfaceSamplingId = Shader.PropertyToID("_EndfieldNativeSurfaceSampling");
        static readonly int[] CpIds = CreateCpIds();
        MaterialPropertyBlock block;
        readonly HashSet<Renderer> previous = new HashSet<Renderer>();
        readonly HashSet<Renderer> current = new HashSet<Renderer>();

        static int[] CreateCpIds()
        {
            var result = new int[17];
            for (int i = 0; i < result.Length; i++) result[i] = Shader.PropertyToID("_EndfieldCharacterParams" + i);
            return result;
        }
        void OnEnable() { RenderPipelineManager.beginCameraRendering -= BeginCamera; RenderPipelineManager.beginCameraRendering += BeginCamera; }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= BeginCamera; Clear(); }
        void OnDestroy() { RenderPipelineManager.beginCameraRendering -= BeginCamera; Clear(); }
        void BeginCamera(ScriptableRenderContext context, Camera camera) { Apply(camera); }

        public void Apply(Camera camera)
        {
            if (block == null) block = new MaterialPropertyBlock();
            if (!isActiveAndEnabled) { Clear(); LastPublicationStatus = "Publisher is disabled."; return; }
            current.Clear();
            foreach (Renderer target in targetRenderers ?? System.Array.Empty<Renderer>())
                if (target != null) current.Add(target);
            foreach (Renderer target in previous)
                if (target != null && !current.Contains(target)) ClearTarget(target);
            if (current.Count == 0) { previous.Clear(); LastPublicationStatus = "No target renderers."; return; }
            Vector3 origin=verifiedPaletteOrigin!=null?verifiedPaletteOrigin.TransformPoint(verifiedPaletteOriginLocalOffset):Vector3.zero;
            bool originValid = verifiedPaletteOrigin != null && !string.IsNullOrWhiteSpace(paletteOriginEvidence)
                && EndfieldPropertyBlocks.Finite(verifiedPaletteOriginLocalOffset) && EndfieldPropertyBlocks.Finite(origin);
            string reason = "No profile assigned.";
            bool valid = profile != null && profile.CanPublish(out reason)
                && (!profile.cameraFollow || camera != null)
                && (originValid || permitGeometricProbeAdapter);
            Vector3 cameraDirection = Vector3.zero;
            if (valid && profile.cameraFollow)
            {
                cameraDirection = EndfieldIlluminationProfile.CameraFollowDirection(camera.transform.forward, profile.cameraFollowBias);
                if (!EndfieldPropertyBlocks.Finite(cameraDirection)) { valid = false; reason = "Camera-follow direction is not finite."; }
            }
            LastPublicationStatus = valid ? "Published explicit profile; see source and scene provenance."
                : reason ?? "Camera or verified palette origin / explicit probe adapter is missing.";
            foreach (Renderer target in current)
            {
                EndfieldPropertyBlocks.Modify(target, block, destination =>
                {
                destination.SetVector(StateId, valid ? new Vector4(1,
                    profile.nativeDirectionalInputs ? (profile.nativeDirectionalDirection ? 2 : 1) : 0, originValid ? 1 : 0,
                    profile.allowURPAdditionalLights ? 1 : 0) : Vector4.zero);
                destination.SetFloat("_EndfieldCharacterCubemapValid", 0);
                destination.SetVector(SurfaceSamplingId, valid && profile.nativeSurfaceMipBiasEnabled
                    ? new Vector4(1, profile.nativeSurfaceMipBias, 0, 0) : Vector4.zero);
                destination.SetVector(ForcedSceneShadowId, valid && profile.nativeForcedSceneShadow
                    ? new Vector4(1, profile.forcedSceneShadowVisibility, 0, 0) : Vector4.zero);
                if (valid)
                {
                    for (int i = 0; i < 17; i++)
                    {
                        Vector4 cp = profile.characterParams[i];
                        if (i == 11 && profile.cameraFollow)
                        {
                            cp.x = cameraDirection.x; cp.y = cameraDirection.y; cp.z = cameraDirection.z;
                        }
                        destination.SetVector(CpIds[i], cp);
                    }
                    destination.SetVector("_EndfieldSceneDirectionalDirection", profile.directionalDirection);
                    destination.SetVector("_EndfieldSceneDirectionalColor", profile.directionalColor);
                    destination.SetVector("_EndfieldSceneDirectionalCustomData1", profile.directionalCustomData1);
                    destination.SetVector("_EndfieldSceneDirectionalCustomData2", profile.directionalCustomData2);
                    destination.SetVector("_EndfieldSceneEnvironment0", profile.environmentGlobalParams0);
                    destination.SetVector("_EndfieldSceneExposure", profile.exposureWithMiscParams);
                    destination.SetVector("_EndfieldSceneAutoIVMain", profile.autoIVMain);
                    destination.SetVector("_EndfieldSceneAutoIVSkin", profile.autoIVSkin);
                    destination.SetFloat("_EndfieldSceneDirectionalShadowStrength", profile.directionalShadowStrength);
                    destination.SetVector(OriginId, originValid ? (Vector4)origin : Vector4.zero);
                    bool cubeValid=profile.characterCubemap!=null&&!string.IsNullOrWhiteSpace(profile.cubemapEvidence);
                    if(cubeValid)destination.SetTexture("_EndfieldCharacterCubemap",profile.characterCubemap);
                    destination.SetFloat("_EndfieldCharacterCubemapValid",cubeValid?1:0);
                }
                });
            }
            previous.Clear();
            foreach (Renderer target in current) previous.Add(target);
        }
        void ClearTarget(Renderer target)
        {
            if (target == null) return;
            EndfieldPropertyBlocks.Modify(target, block, destination => {
                destination.SetVector(StateId, Vector4.zero);
                destination.SetFloat("_EndfieldCharacterCubemapValid", 0);
                destination.SetVector(ForcedSceneShadowId, Vector4.zero);
                destination.SetVector(SurfaceSamplingId, Vector4.zero);
            });
        }
        void Clear()
        {
            if (block == null) block = new MaterialPropertyBlock();
            foreach (Renderer target in previous) ClearTarget(target);
            previous.Clear();
            LastPublicationStatus = "Publication cleared.";
        }
    }
}

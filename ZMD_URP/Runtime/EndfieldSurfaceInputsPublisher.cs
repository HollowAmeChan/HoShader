using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMDURP
{
    /// <summary>Publishes independently recovered surface inputs without requiring a lighting profile.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class EndfieldSurfaceInputsPublisher : MonoBehaviour
    {
        public Renderer[] targetRenderers = Array.Empty<Renderer>();
        public bool nativeMipBiasEnabled;
        public float nativeMipBias;
        [TextArea] public string nativeMipBiasEvidence;
        public bool nativeVfxTimeEnabled;
        [Tooltip("Absolute source _VFXParams0.w. Fixed unless an explicit caller updates it; no inferred relationship to an animation clip.")]
        public float nativeVfxTime;
        [TextArea] public string nativeVfxTimeEvidence;
        public string LastPublicationStatus { get; private set; }

        MaterialPropertyBlock block;
        readonly HashSet<Renderer> previous = new HashSet<Renderer>();
        readonly HashSet<Renderer> current = new HashSet<Renderer>();

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.beginCameraRendering += BeginCamera;
        }
        void OnDisable() { RenderPipelineManager.beginCameraRendering -= BeginCamera; Clear(); }
        void OnDestroy() { RenderPipelineManager.beginCameraRendering -= BeginCamera; Clear(); }
        void BeginCamera(ScriptableRenderContext context, Camera camera) => Apply();

        public void Apply()
        {
            if (block == null) block = new MaterialPropertyBlock();
            if (!isActiveAndEnabled) { Clear(); return; }
            current.Clear();
            foreach (Renderer target in targetRenderers ?? Array.Empty<Renderer>())
                if (target != null) current.Add(target);
            foreach (Renderer target in previous)
                if (target != null && !current.Contains(target)) ClearTarget(target);
            bool mipValid = nativeMipBiasEnabled && EndfieldPropertyBlocks.Finite(nativeMipBias)
                && !string.IsNullOrWhiteSpace(nativeMipBiasEvidence);
            bool timeValid = nativeVfxTimeEnabled && EndfieldPropertyBlocks.Finite(nativeVfxTime)
                && !string.IsNullOrWhiteSpace(nativeVfxTimeEvidence);
            foreach (Renderer target in current)
                EndfieldPropertyBlocks.Modify(target, block, destination =>
                {
                    if (mipValid) EndfieldExternalInputs.BindNativeSurfaceMipBias(destination, nativeMipBias);
                    else EndfieldExternalInputs.ClearNativeSurfaceMipBias(destination);
                    if (timeValid) EndfieldExternalInputs.BindNativeVfxTime(destination, nativeVfxTime);
                    else EndfieldExternalInputs.ClearNativeVfxTime(destination);
                });
            previous.Clear();
            foreach (Renderer target in current) previous.Add(target);
            LastPublicationStatus = current.Count == 0 ? "No target renderers."
                : "Published surface inputs: mip=" + mipValid + ", time=" + timeValid + ". See per-input evidence.";
        }

        void ClearTarget(Renderer target)
        {
            if (target == null) return;
            EndfieldPropertyBlocks.Modify(target, block, destination =>
            {
                EndfieldExternalInputs.ClearNativeSurfaceMipBias(destination);
                EndfieldExternalInputs.ClearNativeVfxTime(destination);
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

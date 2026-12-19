using System;
using HoUrpExtension.AttributeComposite;
using HoUrpExtension.Debugging;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.ObjectBuffer
{
    /// <summary>Publishes surface queries before draws and resolves screen queries after the buffer producers.</summary>
    internal sealed class HoRegionMaskPublication : IDisposable
    {
        internal const RenderPassEvent FirstScreenResolveEvent =
            (RenderPassEvent)((int)RenderPassEvent.BeforeRenderingOpaques + 1);

        private readonly HoAttributeCompositeSettings runtimeSettings = new HoAttributeCompositeSettings();
        private readonly HoAttributeCompositePass pass;
        private readonly HoACSurfacePublicationPass surfacePublication;
        private readonly HoAttributeCompositeDebugPass debugPass;
        private readonly HoRegionMaskMaterialSemantics materialSemantics = new();
        private Material resolveMaterial;
        private Material debugMaterial;
        private Shader resolveShader;
        private Shader debugShader;
        private bool warnedMissingResolveShader;
        private bool warnedMissingDebugShader;
        private readonly HoObjectBufferRendererFeature owner;
#if UNITY_EDITOR
        internal string MissingInput => materialSemantics.MissingInput;
#endif

        internal HoRegionMaskPublication(HoObjectBufferRendererFeature owner)
        {
            this.owner = owner;
            HoAttributeCompositeConsumerRegistry.EnsureInitialized();
            pass = new HoAttributeCompositePass();
            surfacePublication = new HoACSurfacePublicationPass();
            debugPass = new HoAttributeCompositeDebugPass();
        }

        internal void Enqueue(ScriptableRenderer renderer, in RenderingData renderingData, HoObjectBufferVolume volume,
            RenderPassEvent? identityEvent)
        {
            Camera camera = renderingData.cameraData.camera;
            HoAttributeCompositeConsumerRegistry.Remove(owner, camera);
#if UNITY_EDITOR
            materialSemantics.MissingInput = null;
#endif
            ResolveSettings(owner.MaskSettings, volume);
            if (!runtimeSettings.enabled)
            {

                return;
            }

            materialSemantics.Enqueue(renderer);
            bool wantsDebug = WantsDebugView(runtimeSettings, renderingData.cameraData.cameraType);
            EnsureMaterials(wantsDebug);
            if (resolveMaterial == null)
                return;

            // Region Mask identity and the default Geometry Buffer outputs share BeforeRenderingOpaques.
            // Resolve in the next slot so the surface inputs can be recorded first.
            int firstResolveEvent = (int)FirstScreenResolveEvent;
            if (identityEvent.HasValue)
                firstResolveEvent = Mathf.Max(firstResolveEvent, (int)identityEvent.Value + 1);
            runtimeSettings.passEvent = (RenderPassEvent)Mathf.Max(firstResolveEvent, (int)runtimeSettings.passEvent);

            pass.UploadLaneCatalogIfNeeded();
            renderer.EnqueuePass(surfacePublication);
            pass.Setup(runtimeSettings, resolveMaterial);
            renderer.EnqueuePass(pass);

            if (wantsDebug && debugMaterial != null)
            {
                HoAttributeCompositeDemandDebug.Declare(camera, owner, runtimeSettings);
                debugPass.Setup(runtimeSettings, debugMaterial);
                debugPass.Enqueue(renderer, camera);
            }

        }

        public void Dispose()
        {
            HoAttributeCompositeConsumerRegistry.Remove(owner);
            materialSemantics.Dispose();
            pass.Dispose();

            CoreUtils.Destroy(resolveMaterial);
            CoreUtils.Destroy(debugMaterial);
        }

        private void ResolveSettings(HoAttributeCompositeSettings settings, HoObjectBufferVolume volume)
        {
            runtimeSettings.CopyFrom(settings);
            runtimeSettings.enabled = settings != null && HoVolumeActivation.IsEnabled(volume, volume?.enable)
                && volume.publishQueries.value;
            if (!runtimeSettings.enabled)
                return;
            if (volume.maskDebugMode.overrideState) runtimeSettings.debugMode = volume.maskDebugMode.value;
            if (volume.maskDebugCategory.overrideState) runtimeSettings.debugCategory = volume.maskDebugCategory.value;
            if (volume.maskDebugTarget.overrideState) runtimeSettings.debugTarget = volume.maskDebugTarget.value;
            if (volume.maskDebugSemanticName.overrideState) runtimeSettings.debugSemanticName = volume.maskDebugSemanticName.value;
            if (volume.maskDebugSelectionName.overrideState) runtimeSettings.debugSelectionName = volume.maskDebugSelectionName.value;
            if (volume.maskDebugGroupId.overrideState) runtimeSettings.debugGroupId = volume.maskDebugGroupId.value;
            if (volume.maskDebugInSceneView.overrideState) runtimeSettings.debugInSceneView = volume.maskDebugInSceneView.value;
            if (volume.maskDebugInGameView.overrideState) runtimeSettings.debugInGameView = volume.maskDebugInGameView.value;
        }

        internal static void ResetCameraState()
        {
            HoAttributeCompositeBindings.ResetGlobalState();
            HoRegionMaskSemanticCapturePass.ResetGlobalState();
        }

        private static bool WantsDebugView(HoAttributeCompositeSettings activeSettings, CameraType cameraType)
        {
            if (activeSettings.debugMode == HoAttributeCompositeDebugMode.Off)
            {
                return false;
            }

            bool isSceneView = cameraType == CameraType.SceneView;
            return isSceneView ? activeSettings.debugInSceneView : activeSettings.debugInGameView;
        }

        private void EnsureMaterials(bool includeDebug)
        {
            EnsureMaterial(ref resolveMaterial, ref resolveShader, HoAttributeCompositeShaderConstants.ResolveShaderName, ref warnedMissingResolveShader);
            if (includeDebug)
                EnsureMaterial(ref debugMaterial, ref debugShader, HoAttributeCompositeShaderConstants.DebugShaderName, ref warnedMissingDebugShader);
        }

        private static void EnsureMaterial(ref Material material, ref Shader cachedShader, string shaderName, ref bool warned)
        {
            Shader shader = Shader.Find(shaderName);
            if (material != null && cachedShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(material);
            material = null;
            cachedShader = shader;
            if (shader == null)
            {
                if (!warned)
                {
                    warned = true;
                    Debug.LogWarning($"[Ho Region Mask] 找不到 shader '{shaderName}'，相关步骤会跳过。");
                }

                return;
            }

            material = CoreUtils.CreateEngineMaterial(shader);
        }
    }
}

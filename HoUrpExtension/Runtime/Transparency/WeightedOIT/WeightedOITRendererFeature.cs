using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.OIT
{
    [DisallowMultipleRendererFeature(HoVolumeNames.WeightedOIT, volumeControlsActivation = true)]
    [Tooltip("使用 Volume 启用加权透明合成。")]
    public sealed class WeightedOITRendererFeature : ScriptableRendererFeature
    {

        [SerializeField]
        private WeightedOITSettings settings = new WeightedOITSettings();

        private WeightedOITClearPass clearPass;
        private WeightedOITAccumulationPass accumulationPass;
        private WeightedOITCompositePass compositePass;
        private Material compositeMaterial;
        private bool registeredCameraReset;

        public WeightedOITSettings Settings => settings;

        public override void Create()
        {
            RegisterCameraReset();
            clearPass = new WeightedOITClearPass();
            accumulationPass = new WeightedOITAccumulationPass();
            // The graph composite reads the current color and swaps in its result.
            // This requires a camera color texture even on otherwise direct-to-target cameras.
            compositePass = new WeightedOITCompositePass { requiresIntermediateTexture = true };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (!ShouldRender(in renderingData))
            {
                return;
            }

            EnsureMaterial();
            if (compositeMaterial == null)
            {
                return;
            }

            clearPass.Setup(settings);
            accumulationPass.Setup(settings);
            compositePass.Setup(settings, compositeMaterial);

            renderer.EnqueuePass(clearPass);
            renderer.EnqueuePass(accumulationPass);
            renderer.EnqueuePass(compositePass);
        }

        protected override void Dispose(bool disposing)
        {
            UnregisterCameraReset();
            HoOITAccumulationBindings.ResetGlobals();
            CoreUtils.Destroy(compositeMaterial);
            clearPass = null;
            accumulationPass = null;
            compositePass = null;
            compositeMaterial = null;
        }

        private void RegisterCameraReset()
        {
            if (registeredCameraReset)
            {
                return;
            }

            RenderPipelineManager.beginCameraRendering += ResetOITState;
            registeredCameraReset = true;
        }

        private void UnregisterCameraReset()
        {
            if (!registeredCameraReset)
            {
                return;
            }

            RenderPipelineManager.beginCameraRendering -= ResetOITState;
            registeredCameraReset = false;
        }

        private static void ResetOITState(ScriptableRenderContext context, Camera camera)
        {
            HoOITAccumulationBindings.ResetGlobals();
        }

        private bool ShouldRender(in RenderingData renderingData)
        {
            var volume = VolumeManager.instance.stack?.GetComponent<HoWeightedOITVolume>();
            if (settings == null || !HoVolumeActivation.IsEnabled(volume, volume?.enable))
            {
                return false;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            return cameraType == CameraType.Game || cameraType == CameraType.SceneView;
        }

        private void EnsureMaterial()
        {
            if (compositeMaterial != null)
            {
                return;
            }

            Shader shader = settings.compositeShader != null
                ? settings.compositeShader
                : Shader.Find(WeightedOITShaderConstants.CompositeShaderName);

            if (shader == null)
            {
                Debug.LogWarning($"Ho-WeightedOIT could not find composite shader '{WeightedOITShaderConstants.CompositeShaderName}'.");
                return;
            }

            compositeMaterial = CoreUtils.CreateEngineMaterial(shader);
        }
    }
}

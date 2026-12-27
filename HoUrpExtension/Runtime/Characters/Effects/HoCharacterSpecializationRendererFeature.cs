using HoUrpExtension.AttributeComposite;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.CharacterSpecialization
{
    [DisallowMultipleRendererFeature(HoVolumeNames.CharacterSpecialization, volumeControlsActivation = true)]
    [Tooltip("安装角色捕获与合成。用同名 Volume 控制效果和调试。")]
    public sealed class HoCharacterSpecializationRendererFeature : ScriptableRendererFeature
    {
        [SerializeField]
        private HoCharacterSpecializationSettings settings = new HoCharacterSpecializationSettings();

        [SerializeField, HideInInspector]
        private bool captureShadowInputsEnabled;

        private readonly HoCharacterSpecializationSettings runtimeSettings = new HoCharacterSpecializationSettings();
        private HoCharacterSpecializationPass pass;
        private HoCapsuleAOPass capsuleAOPass;
        private HoCharacterRimPass rimLightPass;
        private readonly HoCharacterLightingPass lightingPass = new();
        private Material compositeMaterial;
        private Material captureClearMaterial;
        private Material captureShadowResolveMaterial;
        private Material captureAdditionalShadowResolveMaterial;
        private Material faceHairDiffuseMaterial;
        private Material subjectOutlineMaterial;
        private Material objectSemanticMaterial;
        private Shader compositeShader;
        private Shader captureClearShader;
        private Shader faceHairDiffuseShader;
        private Shader subjectOutlineShader;
        private Shader objectSemanticShader;
        private bool warnedMissingCompositeShader;
        private bool warnedMissingCaptureClearShader;
        private bool warnedMissingFaceHairDiffuseShader;
        private bool warnedMissingSubjectOutlineShader;
        private bool warnedMissingObjectSemanticShader;

        public HoCharacterSpecializationSettings Settings => settings;
        public bool CaptureShadowInputsEnabled
        {
            get => captureShadowInputsEnabled;
            set => captureShadowInputsEnabled = value;
        }
#if UNITY_EDITOR
        internal string MissingInput => pass?.MissingInput;
        internal string LightingIssue => lightingPass.Issue;
        internal string RimLightIssue => rimLightPass?.Status;
        internal string CapsuleAOIssue => capsuleAOPass?.Status;
#endif

        public override void Create()
        {
            HoAttributeCompositeConsumerRegistry.EnsureInitialized();
            // Global fallback also initializes independently of this feature.
            HoCharacterRimShaderState.Initialize();
            rimLightPass?.Dispose();
            rimLightPass = new HoCharacterRimPass();
            pass?.Dispose();
            pass = new HoCharacterSpecializationPass();
            capsuleAOPass?.Dispose();
            capsuleAOPass = new HoCapsuleAOPass();
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            Camera camera = renderingData.cameraData.camera;
#if UNITY_EDITOR
            if (pass != null) pass.MissingInput = null;
#endif
            HoAttributeCompositeConsumerRegistry.Remove(this, camera);
            HoCharacterSpecializationVolume volume = GetVolumeComponent();
            HoCharacterSpecializationSettings activeSettings = ResolveSettings(in renderingData, volume);
            if (activeSettings != null && volume.Effects.value.rimLightEnabled)
            {
                rimLightPass.Setup(volume.Effects.value.RimLightConfiguration, camera);
                renderer.EnqueuePass(rimLightPass);
            }
            else rimLightPass?.SetInactive(camera);
            // Capsule AO overlays opaque color independently of the capture chain.
            if (activeSettings != null && volume.Effects.value.capsuleAOEnabled)
            {
                capsuleAOPass.Setup(volume.Effects.value);
                renderer.EnqueuePass(capsuleAOPass);
            }
            else capsuleAOPass?.SetInactive();
            // Actor lighting is independent of the capture chain. Enqueue first so the
            // existing character composition can apply its authored hair shadow on top.
            bool lighting = lightingPass.Setup(camera, activeSettings, volume != null && volume.actorLighting.value);
            if (lighting) renderer.EnqueuePass(lightingPass);
            bool composite = ShouldRender(in renderingData, activeSettings);
            if (composite) EnsureMaterial(activeSettings);
            if (!composite || compositeMaterial == null)
            {
                if (lighting)
                    HoAttributeCompositeConsumerRegistry.DeclareForCamera(camera, this, "Ho-CharacterLighting", null,
                        resources: HoACDemandResources.Geometry | HoACDemandResources.Identity);
#if UNITY_EDITOR
                if (composite && pass != null) pass.MissingInput = "角色合成材质不可用，请检查 Shader 资源。";
#endif
                return;
            }

            // 消费者登记：声明本 feature 读了 schema 里哪些名字。
            // 这里读的就是物体位那 8 条 lane；名字解析不到会在 AC 的 feature 面板里报出来。
            HoAttributeCompositeConsumerRegistry.DeclareSemantics(
                renderingData.cameraData.camera, this, "Ho-CharacterSpecialization", new[]
                {
                    "CharacterFull", "Face", "FrontHair", "Eye",
                    "EyeRevealArea", "Body", "Reserved"
                }, HoACDemandResources.Geometry | (lighting ? HoACDemandResources.Identity : HoACDemandResources.None));

            if (captureShadowInputsEnabled && captureShadowResolveMaterial == null)
            {
                Shader resolve = Resources.Load<Shader>("HoCharacterCaptureShadowResolve");
                if (resolve != null)
                    captureShadowResolveMaterial = CoreUtils.CreateEngineMaterial(resolve);
            }
            if (captureShadowInputsEnabled && captureAdditionalShadowResolveMaterial == null)
            {
                Shader resolve = Resources.Load<Shader>("HoAdditionalScreenShadowResolve");
                if (resolve != null)
                {
                    var keyword = new LocalKeyword(resolve, "_HO_CAPTURE_SHADOW_SURFACE");
                    if (keyword.isValid)
                    {
                        captureAdditionalShadowResolveMaterial = CoreUtils.CreateEngineMaterial(resolve);
                        captureAdditionalShadowResolveMaterial.SetKeyword(keyword, true);
                    }
                }
            }

            pass?.Setup(
                activeSettings,
                compositeMaterial,
                captureClearMaterial,
                faceHairDiffuseMaterial,
                subjectOutlineMaterial,
                objectSemanticMaterial,
                captureShadowInputsEnabled,
                captureShadowResolveMaterial,
                captureAdditionalShadowResolveMaterial);
            if (activeSettings.debugMode != HoCharacterSpecializationDebugMode.Off) pass.Enqueue(renderer, renderingData.cameraData.camera);
            else renderer.EnqueuePass(pass);
        }

        protected override void Dispose(bool disposing)
        {
            HoAttributeCompositeConsumerRegistry.Remove(this);
            lightingPass.Dispose();
            pass?.Dispose();
            pass = null;
            capsuleAOPass?.Dispose();
            capsuleAOPass = null;
            rimLightPass?.Dispose();
            rimLightPass = null;
            CoreUtils.Destroy(compositeMaterial);
            CoreUtils.Destroy(captureClearMaterial);
            CoreUtils.Destroy(captureShadowResolveMaterial);
            CoreUtils.Destroy(captureAdditionalShadowResolveMaterial);
            CoreUtils.Destroy(faceHairDiffuseMaterial);
            CoreUtils.Destroy(subjectOutlineMaterial);
            CoreUtils.Destroy(objectSemanticMaterial);
            compositeMaterial = null;
            captureClearMaterial = null;
            captureShadowResolveMaterial = null;
            captureAdditionalShadowResolveMaterial = null;
            faceHairDiffuseMaterial = null;
            subjectOutlineMaterial = null;
            objectSemanticMaterial = null;
            compositeShader = null;
            captureClearShader = null;
            faceHairDiffuseShader = null;
            subjectOutlineShader = null;
            objectSemanticShader = null;
        }

        private bool ShouldRender(in RenderingData renderingData, HoCharacterSpecializationSettings activeSettings)
        {
            if (activeSettings == null)
            {
                return false;
            }

            if (!activeSettings.eyeRevealEnabled
                && !activeSettings.hairDropShadowEnabled
                && !activeSettings.faceHairDiffuseEnabled
                && !activeSettings.subjectOutlineEnabled
                && !activeSettings.enhancedOutlineEnabled
                && activeSettings.debugMode == HoCharacterSpecializationDebugMode.Off)
            {
                return false;
            }

            CameraType cameraType = renderingData.cameraData.cameraType;
            return cameraType == CameraType.Game || cameraType == CameraType.SceneView;
        }

        private HoCharacterSpecializationSettings ResolveSettings(in RenderingData renderingData, HoCharacterSpecializationVolume volume)
        {
            CameraType cameraType = renderingData.cameraData.cameraType;
            if (volume == null || !volume.IsActiveForCamera(cameraType))
            {
                return null;
            }

            runtimeSettings.CopyFrom(settings);
            volume.CopyEffectsTo(runtimeSettings);
            if (volume.scalePixelEffectsWithResolution.overrideState)
                runtimeSettings.scalePixelEffectsWithResolution = volume.scalePixelEffectsWithResolution.value;
            bool showDebug = cameraType == CameraType.SceneView ? volume.debugInSceneView.value : volume.debugInGameView.value;
            runtimeSettings.debugMode = showDebug ? volume.debugMode.value : HoCharacterSpecializationDebugMode.Off;
            return runtimeSettings;
        }

        private static HoCharacterSpecializationVolume GetVolumeComponent()
        {
            VolumeStack stack = VolumeManager.instance != null ? VolumeManager.instance.stack : null;
            return stack != null ? stack.GetComponent<HoCharacterSpecializationVolume>() : null;
        }

        private void EnsureMaterial(HoCharacterSpecializationSettings activeSettings)
        {
            Shader shader = activeSettings != null && activeSettings.compositeShader != null
                ? activeSettings.compositeShader
                : Shader.Find(HoCharacterSpecializationShaderConstants.CompositeShaderName);

            EnsureMaterial(
                ref compositeMaterial,
                ref compositeShader,
                shader,
                HoCharacterSpecializationShaderConstants.CompositeShaderName,
                ref warnedMissingCompositeShader,
                "HoCharacterSpecialization is unavailable because shader '{0}' could not be found.");

            EnsureMaterial(
                ref faceHairDiffuseMaterial,
                ref faceHairDiffuseShader,
                activeSettings != null && activeSettings.faceHairDiffuseShader != null
                    ? activeSettings.faceHairDiffuseShader
                    : Shader.Find(HoCharacterSpecializationShaderConstants.FaceHairDiffuseShaderName),
                HoCharacterSpecializationShaderConstants.FaceHairDiffuseShaderName,
                ref warnedMissingFaceHairDiffuseShader,
                "HoCharacterSpecialization face hair diffuse is unavailable because shader '{0}' could not be found.");

            EnsureMaterial(
                ref subjectOutlineMaterial,
                ref subjectOutlineShader,
                activeSettings != null && activeSettings.subjectOutlineShader != null
                    ? activeSettings.subjectOutlineShader
                    : Shader.Find(HoCharacterSpecializationShaderConstants.SubjectOutlineShaderName),
                HoCharacterSpecializationShaderConstants.SubjectOutlineShaderName,
                ref warnedMissingSubjectOutlineShader,
                "HoCharacterSpecialization outline field is unavailable because shader '{0}' could not be found.");

            EnsureMaterial(
                ref objectSemanticMaterial,
                ref objectSemanticShader,
                Shader.Find(HoCharacterSpecializationShaderConstants.ObjectSemanticShaderName),
                HoCharacterSpecializationShaderConstants.ObjectSemanticShaderName,
                ref warnedMissingObjectSemanticShader,
                "HoCharacterSpecialization object semantics are unavailable because shader '{0}' could not be found.");

            Shader clearShader = Shader.Find(HoCharacterSpecializationShaderConstants.CaptureClearShaderName);
            EnsureMaterial(
                ref captureClearMaterial,
                ref captureClearShader,
                clearShader,
                HoCharacterSpecializationShaderConstants.CaptureClearShaderName,
                ref warnedMissingCaptureClearShader,
                "HoCharacterSpecialization capture clear falls back to CommandBuffer clear because shader '{0}' could not be found.");
        }

        private static void EnsureMaterial(
            ref Material material,
            ref Shader cachedShader,
            Shader shader,
            string shaderName,
            ref bool warnedMissingShader,
            string warningFormat)
        {
            if (material != null && cachedShader == shader)
            {
                return;
            }

            CoreUtils.Destroy(material);
            material = null;
            cachedShader = shader;
            if (shader == null)
            {
                if (!warnedMissingShader)
                {
                    warnedMissingShader = true;
                    Debug.LogWarning(string.Format(warningFormat, shaderName));
                }

                return;
            }

            material = CoreUtils.CreateEngineMaterial(shader);
        }
    }
}

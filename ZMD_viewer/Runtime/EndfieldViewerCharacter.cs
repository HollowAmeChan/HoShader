using System;
using UnityEngine;
using HoShader.ZMD.Tests;
using HoShader.ZMDURP.Universal;

namespace HoShader.ZMD.Viewer
{
    /// <summary>A scene-bound actor contract. Register a complete, independently audited actor;
    /// a character name alone cannot synthesize its material or render-feature bindings.</summary>
    [Serializable]
    public sealed class EndfieldViewerCharacter
    {
        public EndfieldCharacterDefinition definition;
        public GameObject root;
        public Animator animator;
        public EndfieldPreviewControls controls;
        [Tooltip("Allows a saved material-only actor to preview the body before native AO/DoF/overlay/shadow inputs are audited.")]
        public bool materialPreviewOnly;
        [TextArea] public string renderContractEvidence;
        public bool IsAvailable => definition != null && definition.motions != null && root != null
            && animator != null && controls != null && controls.previewCamera != null
            && (materialPreviewOnly ? HasBasicContract : HasCameraContract);

        bool HasBasicContract => controls.animator == animator && controls.previewCamera != null;

        public bool HasCameraContract
        {
            get
            {
                if (controls == null || controls.previewCamera == null || animator == null || string.IsNullOrWhiteSpace(renderContractEvidence)) return false;
                var c = controls.previewCamera;
                var ao = c.GetComponent<EndfieldGroundContactOcclusion>();
                var dof = c.GetComponent<EndfieldCameraNativeDepthOfField>();
                var overlay = c.GetComponent<EndfieldCharacterOverlay>();
                var shadow = c.GetComponent<EndfieldCharacterShadow>();
                var receiver = c.GetComponent<EndfieldCharacterReceiver>();
                var floorShadow = c.GetComponent<EndfieldStageShadow>();
                return ao != null && ao.subject == animator.transform && ao.sourceLocalCapsules != null
                    && ao.originalLogShLut != null && ao.originalAbLut != null && ao.receiverMaterial64 != null && ao.floor != null
                    && dof != null && dof.subject == animator.transform && dof.capturedProfile160 != null
                    && overlay != null && overlay.subject == animator.transform
                    && shadow != null && shadow.subject == animator.transform && shadow.punctualPublisher != null
                    && !string.IsNullOrWhiteSpace(shadow.capturedRoleEvidence)
                    && receiver != null && receiver.subject == animator.transform
                    && floorShadow != null && floorShadow.subject == animator.transform && floorShadow.floor == ao.floor
                    && controls.animator == animator && controls.sourceOverview != null && controls.sourceOverview.targetCamera == c;
            }
        }
    }
}

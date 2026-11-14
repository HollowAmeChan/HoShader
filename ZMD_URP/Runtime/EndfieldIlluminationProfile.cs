using System;
using UnityEngine;

namespace HoShader.ZMDURP
{
    /// <summary>Explicit source data contract. No game profile or inferred defaults are bundled.</summary>
    [CreateAssetMenu(menuName = "HoShader/Endfield/Illumination profile")]
    public sealed class EndfieldIlluminationProfile : ScriptableObject
    {
        public enum EvidenceStatus { Unresolved, SourceStatic, ConstructorFallback, CapturedFrame, Adapter }
        [Serializable] public struct ChannelEvidence
        {
            public string channel;
            public EvidenceStatus status;
            public string source;
        }

        [Tooltip("One vector per native CP0..CP16 slot. CP2/3 are already CPU AutoTintColor output.")]
        public Vector4[] characterParams = new Vector4[17];
        public ChannelEvidence[] evidence = Array.Empty<ChannelEvidence>();
        [TextArea] public string sourceEvidence;
        [Tooltip("Opt in only for a research profile whose constructor fallbacks are documented.")]
        public bool permitConstructorFallbacks;
        public bool cameraFollow;
        [Tooltip("X is the minimum camera pitch; Y is added to camera yaw, in degrees.")]
        public Vector2 cameraFollowBias;
        [Tooltip("Original HG globals if verified; otherwise the URP main light is an explicit adapter.")]
        public bool nativeDirectionalInputs;
        [Tooltip("Enable only when native scene direction was independently recovered. CP camera mode can bypass this input.")]
        public bool nativeDirectionalDirection;
        public Vector4 directionalDirection, directionalColor, directionalCustomData1, directionalCustomData2;
        [Tooltip("Explicit environment factor. Record source/adapter provenance below.")]
        public Vector4 environmentGlobalParams0;
        [Tooltip("X affects environment, Y is applied once to the final scene-linear material output.")]
        public Vector4 exposureWithMiscParams;
        public float directionalShadowStrength = 1;
        [Tooltip("Explicit captured surface SampleBias input. Published per renderer; does not alter URP globals or unbiased HairLine/LOD0 lookups.")]
        public bool nativeSurfaceMipBiasEnabled;
        public float nativeSurfaceMipBias;
        [TextArea] public string nativeSurfaceMipBiasEvidence;
        [Tooltip("Opt in only for the original fully forced scene-shadow branch (DirectionalShadowParams2.w >= .99). Does not replace character-atlas visibility or a valid native RG producer.")]
        public bool nativeForcedSceneShadow;
        public float forcedSceneShadowVisibility = 1;
        [TextArea] public string forcedSceneShadowEvidence;
        [TextArea] public string sceneInputEvidence;
        [Tooltip("AutoTint mode requires the original resolved IV input. A constant is only useful for a controlled fixture.")]
        public bool resolvedAutoIV;
        public Vector4 autoIVMain, autoIVSkin;
        [Tooltip("URP additional lights remain an adapter; native operator Spec/Rim/Fog lights have different responses.")]
        public bool allowURPAdditionalLights;
        public Cubemap characterCubemap;
        [TextArea] public string cubemapEvidence;

        public bool CanPublish(out string reason)
        {
            if (characterParams == null || characterParams.Length != 17)
            { reason = "Exactly 17 CP vectors are required."; return false; }
            for (int i = 0; i < 17; i++)
                for (int c = 0; c < 4; c++)
                    if (!Finite(characterParams[i][c]))
                    { reason = "Non-finite CP value."; return false; }
            // These are the consumers of the current base/direct port. CP10
            // weather and the unported rim channels are never inferred here.
            int[] requiredSlots = { 0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13 };
            foreach (int slot in requiredSlots)
                for (int c = 0; c < 4; c++)
                {
                    if (slot == 11 && c < 3 && cameraFollow) continue;
                    if (!ChannelAvailable(slot, c))
                    { reason = "Missing evidence for CP" + slot + "." + "xyzw"[c]; return false; }
                }
            foreach(int c in new[]{0,1,3})
                if (!ChannelAvailable(16,c))
                { reason = "Missing evidence for CP16."+"xyzw"[c]; return false; }
            if (characterParams[1].y < .5f && !resolvedAutoIV)
            { reason = "Auto shadow tint requires original resolved IV inputs."; return false; }
            if (!Finite(environmentGlobalParams0.x) || !Finite(exposureWithMiscParams.x)
                || !Finite(exposureWithMiscParams.y) || !Finite(directionalShadowStrength)
                || string.IsNullOrWhiteSpace(sceneInputEvidence))
            { reason = "Scene globals need finite values and provenance."; return false; }
            if (nativeSurfaceMipBiasEnabled && (!Finite(nativeSurfaceMipBias)
                || string.IsNullOrWhiteSpace(nativeSurfaceMipBiasEvidence)))
            { reason = "Native surface mip bias needs a finite source value and provenance."; return false; }
            if (nativeForcedSceneShadow && (!Finite(forcedSceneShadowVisibility)
                || string.IsNullOrWhiteSpace(forcedSceneShadowEvidence)))
            { reason = "Forced scene-shadow input needs a finite source value and provenance."; return false; }
            if (cameraFollow && (!Finite(cameraFollowBias.x) || !Finite(cameraFollowBias.y)))
            { reason = "Camera-follow bias must be finite."; return false; }
            if (nativeDirectionalInputs && (!Finite(directionalCustomData1)
                || (nativeDirectionalDirection && !Finite((Vector3)directionalDirection))))
            { reason = "Enabled native directional inputs must be finite."; return false; }
            if (characterParams[1].y < .5f && (!Finite(autoIVMain) || !Finite(autoIVSkin)))
            { reason = "Resolved Auto IV inputs must be finite."; return false; }
            reason = null;
            return true;
        }

        bool ChannelAvailable(int slot, int component)
        {
            string name = "CP" + slot + "." + "xyzw"[component];
            foreach (ChannelEvidence item in evidence ?? Array.Empty<ChannelEvidence>())
                if (item.channel == name)
                    return item.status == EvidenceStatus.SourceStatic || item.status == EvidenceStatus.CapturedFrame
                        || item.status == EvidenceStatus.Adapter
                        || (permitConstructorFallbacks && item.status == EvidenceStatus.ConstructorFallback);
            return false;
        }
        static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
        static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        static bool Finite(Vector4 value) => Finite(value.x) && Finite(value.y) && Finite(value.z) && Finite(value.w);

        public static Vector3 CameraFollowDirection(Vector3 cameraForward, Vector2 bias)
        {
            Vector3 euler = Quaternion.LookRotation(cameraForward, Vector3.up).eulerAngles;
            float pitch = Mathf.Max(euler.x > 180 ? euler.x - 360 : euler.x, bias.x) * Mathf.Deg2Rad;
            float yaw = (euler.y + bias.y) * Mathf.Deg2Rad;
            return new Vector3(-Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch),
                -Mathf.Cos(yaw) * Mathf.Cos(pitch));
        }
    }
}

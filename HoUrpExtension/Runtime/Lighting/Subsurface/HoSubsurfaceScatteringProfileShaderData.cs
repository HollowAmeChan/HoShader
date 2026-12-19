using UnityEngine;
// SSS 的输入全部来自 AC 门面（覆盖率吃 OB 身份池、表面数值吃 SB），MB 在这条链上已经没有输入：

namespace HoUrpExtension.SubsurfaceScattering
{
    internal static class HoSubsurfaceScatteringProfileShaderData
    {
        private static readonly Vector4[] ProfileIds = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];
        private static readonly Vector4[] ProfileDiffusionParams = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];
        private static readonly Vector4[] ProfileTransmissionParams = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];
        private static readonly Vector4[] ProfileShapeParams = new Vector4[HoSubsurfaceScatteringSettings.MaxProfileCount];

        public static void Set(Material material, HoSubsurfaceScatteringSettings settings)
        {
            Build(settings);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileIdsId, ProfileIds);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileDiffusionParamsId, ProfileDiffusionParams);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileTransmissionParamsId, ProfileTransmissionParams);
            material.SetVectorArray(HoSubsurfaceScatteringShaderConstants.ProfileShapeParamsId, ProfileShapeParams);
        }

        private static void Build(HoSubsurfaceScatteringSettings settings)
        {
            HoSubsurfaceScatteringProfileSettings[] profiles = settings.profiles;
            for (int i = 0; i < HoSubsurfaceScatteringSettings.MaxProfileCount; i++)
            {
                HoSubsurfaceScatteringProfileSettings profile = profiles != null && i < profiles.Length ? profiles[i] : null;
                bool enabled = profile != null && profile.enabled;
                int profileId = profile != null ? profile.profileId : i + 1;
                Color diffusionColor = profile != null ? profile.diffusionColor : settings.color;
                Color transmissionColor = profile != null ? profile.transmissionColor : settings.transmissionColor;

                ProfileIds[i] = new Vector4(
                    enabled ? Mathf.Clamp(profileId, 0, 255) : -1.0f,
                    enabled ? 1.0f : 0.0f,
                    0.0f,
                    0.0f);

                ProfileDiffusionParams[i] = new Vector4(
                    PackRadius(enabled ? profile.diffusionRadius : settings.radius, 24.0f),
                    enabled ? Mathf.Clamp01(profile.sourcePreserve) : Mathf.Clamp01(settings.sourcePreserve),
                    diffusionColor.r,
                    diffusionColor.g);

                ProfileTransmissionParams[i] = new Vector4(
                    enabled ? Mathf.Clamp01(profile.transmissionStrength) : Mathf.Clamp01(settings.transmissionStrength),
                    PackRadius(enabled ? profile.transmissionRadius : settings.transmissionRadius, 24.0f),
                    transmissionColor.r,
                    transmissionColor.g);

                ProfileShapeParams[i] = new Vector4(
                    enabled ? Mathf.Max(0.0f, profile.thicknessScale) : 1.0f,
                    diffusionColor.b,
                    transmissionColor.b,
                    diffusionColor.a);
            }
        }

        private static float PackRadius(float radius, float maxRadius)
        {
            float normalized = Mathf.Clamp01(Mathf.Max(0.0f, radius) / Mathf.Max(0.0001f, maxRadius));
            return normalized * normalized * maxRadius;
        }
    }
}

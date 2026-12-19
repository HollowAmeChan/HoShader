using HoUrpExtension.Shadows;
using UnityEngine;

namespace HoUrpExtension.CharacterShadow
{
    public enum HoCharacterShadowResolution { R512 = 512, R1024 = 1024, R2048 = 2048, R4096 = 4096 }
    public enum HoCharacterShadowDebugMode { Off, Atlas, Character, [InspectorName("All")] All = 255 }

    /// <summary>One camera's resolved atlas inputs. Only Ho Shadows owns serialized defaults.</summary>
    internal readonly struct HoCharacterShadowRenderConfig
    {
        internal readonly int resolution;
        internal readonly int maxCharacters;
        internal readonly int maxAtlasSize;
        internal readonly float softnessRadiusWorld;
        internal readonly float pcfRadiusTexels;
        internal readonly float depthBias;
        internal readonly float normalBias;
        internal readonly float filterPaddingTexels;

        internal HoCharacterShadowRenderConfig(HoShadowsCharacterSettings settings, HoShadowsVolume volume, bool screen)
        {
            resolution = (int)HoShadowsVolume.Value(volume.characterResolution, settings.resolution);
            maxCharacters = Mathf.Clamp(settings.maxCharacters, 1, 16);
            maxAtlasSize = Mathf.Clamp(settings.maxAtlasSize, 2048, 16384);
            softnessRadiusWorld = volume.characterSoftnessWorld.value;
            pcfRadiusTexels = HoShadowsVolume.Value(volume.characterSoftnessRadius, settings.softnessRadius);
            depthBias = Mathf.Max(0, settings.depthBias);
            normalBias = Mathf.Max(0, settings.normalBias);
            filterPaddingTexels = screen ? 2f : 1f;
        }
    }
}

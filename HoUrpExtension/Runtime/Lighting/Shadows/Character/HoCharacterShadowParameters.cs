using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.CharacterShadow
{
    [Serializable]
    public sealed class HoCharacterShadowResolutionParameter : VolumeParameter<HoCharacterShadowResolution>
    {
        public HoCharacterShadowResolutionParameter(HoCharacterShadowResolution value, bool overrideState = false)
            : base(value, overrideState)
        {
        }

        public override void Interp(HoCharacterShadowResolution from, HoCharacterShadowResolution to, float t)
        {
            value = t > 0.0f ? to : from;
        }
    }

    [Serializable]
    public sealed class HoCharacterShadowDebugModeParameter : VolumeParameter<HoCharacterShadowDebugMode>
    {
        public HoCharacterShadowDebugModeParameter(HoCharacterShadowDebugMode value, bool overrideState = false)
            : base(value, overrideState)
        {
        }

        public override void Interp(HoCharacterShadowDebugMode from, HoCharacterShadowDebugMode to, float t)
        {
            value = t > 0.0f ? to : from;
        }
    }

}

using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HoUrpExtension.AttributeComposite
{
    [Serializable]
    public sealed class HoACDebugCategoryParameter : VolumeParameter<HoACDebugCategory>
    {
        public HoACDebugCategoryParameter(HoACDebugCategory value, bool overrideState = false) : base(value, overrideState) { }
        public override void Interp(HoACDebugCategory from, HoACDebugCategory to, float t) { value = t > 0f ? to : from; }
    }

    [Serializable]
    public sealed class HoAttributeCompositeDebugModeParameter : VolumeParameter<HoAttributeCompositeDebugMode>
    {
        public HoAttributeCompositeDebugModeParameter(HoAttributeCompositeDebugMode value, bool overrideState = false)
            : base(value, overrideState)
        {
        }

        public override void Interp(HoAttributeCompositeDebugMode from, HoAttributeCompositeDebugMode to, float t)
        {
            value = t > 0.0f ? to : from;
        }
    }

    /// <summary>
    /// 调试语义名称的离散 Volume 参数；不在名字之间插值。
    /// </summary>
    [Serializable]
    public sealed class HoACSemanticNameParameter : VolumeParameter<string>
    {
        public HoACSemanticNameParameter(string value, bool overrideState = false) : base(value, overrideState) { }
        public override void Interp(string from, string to, float t) { value = t > 0f ? to : from; }
    }

}

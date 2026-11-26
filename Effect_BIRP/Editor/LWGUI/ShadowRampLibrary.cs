#if HO_HAS_SHADOW_RAMP
using UnityEditor;

namespace HoShader.EffectBIRP.Editor
{
    internal static class ShadowRampLibrary
    {
        [InitializeOnLoadMethod]
        private static void Register() => global::LWGUI.ShadowRampStorage.RegisterLibrary("Effect", "Assets/HoShadowCurves/Effect");
    }
}
#endif

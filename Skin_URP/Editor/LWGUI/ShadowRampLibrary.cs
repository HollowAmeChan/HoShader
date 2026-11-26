#if HO_HAS_SHADOW_RAMP
using UnityEditor;

namespace HoShader.SkinStylizedURP.Editor
{
    internal static class ShadowRampLibrary
    {
        [InitializeOnLoadMethod]
        private static void Register() => global::LWGUI.ShadowRampStorage.RegisterLibrary("Skin", "Assets/HoShadowCurves/Skin", "Packages/com.hoshader.skin-urp-stylized/Runtime");
    }
}
#endif

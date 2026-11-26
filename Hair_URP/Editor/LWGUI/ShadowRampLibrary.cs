#if HO_HAS_SHADOW_RAMP
using UnityEditor;

namespace HoShader.HairURP.Editor
{
    internal static class ShadowRampLibrary
    {
        [InitializeOnLoadMethod]
        private static void Register() => global::LWGUI.ShadowRampStorage.RegisterLibrary("Hair", "Assets/HoShadowCurves/Hair", "Packages/com.hoshader.hair-urp/Runtime");
    }
}
#endif

#if HO_HAS_SHADOW_RAMP
using UnityEditor;

namespace HoShader.ClothURP.Editor
{
    internal static class ShadowRampLibrary
    {
        [InitializeOnLoadMethod]
        private static void Register() => global::LWGUI.ShadowRampStorage.RegisterLibrary("Cloth", "Assets/HoShadowCurves/Cloth", "Packages/com.hoshader.cloth-urp/Runtime/Ramps");
    }
}
#endif

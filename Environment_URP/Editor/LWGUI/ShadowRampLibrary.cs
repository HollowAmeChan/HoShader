using UnityEditor;

namespace HoShader.EnvironmentURP.Editor
{
    internal static class ShadowRampLibrary
    {
        [InitializeOnLoadMethod]
        private static void Register() => global::LWGUI.ShadowRampStorage.RegisterLibrary("Environment",
            "Assets/HoShadowCurves/Environment", "Packages/com.hoshader.environment-urp/Runtime/Ramps");
    }
}

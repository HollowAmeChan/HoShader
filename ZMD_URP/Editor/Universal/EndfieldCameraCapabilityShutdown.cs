using UnityEditor;

namespace HoShader.ZMDURP.Universal.Editor
{
    /// <summary>Flush only on actual editor teardown/reload. The runtime path
    /// remains asynchronous for ordinary frames, scene changes and resizes.</summary>
    [InitializeOnLoad]
    static class EndfieldCameraCapabilityShutdown
    {
        static EndfieldCameraCapabilityShutdown()
        {
            AssemblyReloadEvents.beforeAssemblyReload += EndfieldCameraCapabilityResourceRetirement.CompleteSubmittedForShutdown;
            EditorApplication.quitting += EndfieldCameraCapabilityResourceRetirement.CompleteSubmittedForShutdown;
        }
    }
}

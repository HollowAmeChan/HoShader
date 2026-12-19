using HoUrpExtension.CharacterSpecialization;
using UnityEditor;

namespace HoUrpExtension.Editor.CharacterSpecialization
{
    [InitializeOnLoad]
    internal static class HoCharacterReferenceFrameResourceLifecycle
    {
        static HoCharacterReferenceFrameResourceLifecycle()
        {
            AssemblyReloadEvents.beforeAssemblyReload += HoCharacterReferenceFrameBuffer.ReleaseResources;
            EditorApplication.quitting += HoCharacterReferenceFrameBuffer.ReleaseResources;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.ExitingEditMode || state == PlayModeStateChange.ExitingPlayMode)
                    HoCharacterReferenceFrameBuffer.ReleaseResources();
            };
        }
    }
}

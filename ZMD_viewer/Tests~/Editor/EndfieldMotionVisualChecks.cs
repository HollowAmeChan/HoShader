using UnityEditor;
using UnityEditor.SceneManagement;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldMotionVisualChecks
    {
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/EndfieldPreview/EndministratorPreview.unity");
            EditorApplication.EnterPlaymode();
        }
    }
}

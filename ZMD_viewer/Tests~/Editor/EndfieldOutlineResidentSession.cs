using System;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    // Invoked through Pipeline script run, outside Assets. Never saves or exits
    // the sole Editor; this allows successive serial GPU checks on one scene.
    public static class EndfieldOutlineResidentSession
    {
        public static string OpenCanonical()
        {
            const string path = "Assets/EndfieldPreview/EndministratorPreview.unity";
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Direct3D11)
                throw new InvalidOperationException("Require the original project's D3D11 Editor.");
            var current = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (current.isDirty) throw new InvalidOperationException("Refuse to replace a dirty scene.");
            if (current.path != path) EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            current = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            return $"Loaded {current.path}; D3D11; roots={current.rootCount}; dirty={current.isDirty}; no save.";
        }
        public static string ReopenSavedForValidation()
        {
            // Only this agent-owned hidden session has generated transient test
            // state. Read the saved scene again; never serialize that test state.
            if(!Application.isBatchMode||SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Direct3D11)
                throw new InvalidOperationException("Require the sole background D3D11 Viewer.");
            const string path="Assets/EndfieldPreview/EndministratorPreview.unity";
            EditorSceneManager.OpenScene(path,OpenSceneMode.Single);
            return "Reopened saved canonical scene for readonly GPU validation; no save.";
        }
    }
}

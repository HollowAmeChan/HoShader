using System;
using UnityEditor.SceneManagement;
using UnityEditor;
using System.Linq;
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
        public static string RefreshAndCheck()
        {
            AssetDatabase.Refresh();
            var shader=Shader.Find("HoShader/Endfield/URP/Character");
            if(shader==null)throw new InvalidOperationException("Production Character shader missing.");
            var errors=ShaderUtil.GetShaderMessages(shader).Where(x=>x.severity.ToString()=="Error").ToArray();
            if(errors.Length!=0)throw new InvalidOperationException(string.Join("\n",errors.Select(x=>x.message)));
            return "Production scripts compiled; Character shader errors=0; no save.";
        }
        public static string ValidateOutlineEntryInputs()
        {
            var viewer=UnityEngine.Object.FindFirstObjectByType<EndfieldViewerController>(FindObjectsInactive.Include);
            if(viewer==null)throw new InvalidOperationException("Canonical Viewer missing.");
            int previous=viewer.selectedCharacter;
            try
            {
                int index=Array.FindIndex(viewer.characters,x=>x?.definition?.characterId==HoShader.ZMD.Viewer.Editor.EndfieldArdeliaNativePreGB.CharacterId);
                if(index<0||!viewer.SelectCharacter(index))throw new InvalidOperationException("Ardelia unavailable.");
                HoShader.ZMD.Viewer.Editor.EndfieldArdeliaNativeOutlineEntry.Validate(viewer.Character);
                return "Source88..93 entry source/asset/owner/Role/fog preflight passed; no install/render/save.";
            }
            finally{if(previous>=0&&viewer.selectedCharacter!=previous)viewer.SelectCharacter(previous);}
        }
    }
}

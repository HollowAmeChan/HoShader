using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
namespace HoShader.ZMD.Viewer.Tests.Editor
{
    public static class EndfieldAvatarDescribe
    {
        [MenuItem("HoShader/Endfield Viewer/Describe source Avatars")]
        public static void RunBatch()
        {
            var output = "TestResults/RigDiagnostics/avatar-describe.txt";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            using var w = new StreamWriter(output, false);
            foreach (var p in new[] { "Assets/EndfieldLocal/Laevatain/model.fbx", "Assets/EndfieldLocal/Yvonne/model.fbx" })
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(p);
                w.WriteLine(p + " assets=" + all.Length);
                foreach (var a in all) w.WriteLine("  type=" + a.GetType().FullName + " name=" + a.name);
                foreach (var a in all.OfType<Avatar>())
                    w.WriteLine(p + " avatar=" + a.name + " id=" + a.GetInstanceID() + " valid=" + a.isValid + " human=" + a.isHuman);
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
    }
}

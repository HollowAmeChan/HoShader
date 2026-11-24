using System;
using UnityEditor;
using UnityEngine;

namespace HoShader.ZMD.Viewer.Tests.Editor
{
    /// <summary>One serial kernel sequence, then one canonical-scene load.</summary>
    public static class EndfieldOutlineBatchChecks
    {
        public static void RunBatch()
        {
            try
            {
                EndfieldOutlineLightingChecks.Run();
                EndfieldOutlineRole4Checks.Run();
                // Infrastructure also owns the prelight check, sole scene
                // load and final success/failure exit. Never overwrite it.
                EndfieldOutlineInfrastructureChecks.RunBatch();
                return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                else throw;
            }
        }
    }
}

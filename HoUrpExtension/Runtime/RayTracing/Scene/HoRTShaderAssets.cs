#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HoUrpExtension.RT
{
    // Store program references in the Renderer Data subasset. The same assets are
    // then available in a Player, without an AssetDatabase or shader lookup by name.
    internal static class HoRTShaderAssets
    {
        internal const string Root = "Packages/com.hoshader.urp-extension/Runtime/RayTracing/";

        internal static bool Load<T>(ref T field, string path) where T : Object
        {
            if (field != null) return false;
            field = AssetDatabase.LoadAssetAtPath<T>(path);
            return field != null;
        }

        internal static bool LoadSeries(ref ComputeShader[] fields, string prefix, int count)
        {
            bool changed = fields == null || fields.Length != count;
            if (changed) Array.Resize(ref fields, count);
            for (int i = 0; i < count; i++)
                if (fields[i] == null) changed |= Load(ref fields[i], $"{prefix}{i:00}.compute");
            return changed;
        }
    }
}
#endif

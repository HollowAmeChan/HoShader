using System;
using System.Reflection;
using UnityEngine;

namespace HoShader.ZMD.Viewer
{
    /// <summary>Optional MC1 public API bridge. Seeks must not carry velocities from
    /// an unrelated pose. No SDK source or data is included in this package.</summary>
    internal static class EndfieldViewerClothReset
    {
        internal static void AfterDiscontinuity(Transform subject)
        {
            if (subject == null) return;
            foreach (var component in subject.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null || !component.isActiveAndEnabled || component.GetType().FullName != "MagicaCloth.MagicaBoneCloth") continue;
                var reset = component.GetType().GetMethod("ResetCloth", BindingFlags.Public | BindingFlags.Instance, null, Type.EmptyTypes, null);
                reset?.Invoke(component, null);
            }
        }
    }
}

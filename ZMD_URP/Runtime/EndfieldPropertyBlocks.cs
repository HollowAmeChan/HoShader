using System;
using UnityEngine;

namespace HoShader.ZMDURP
{
    /// <summary>Preserves foreign properties at both Unity MPB precedence levels.</summary>
    internal static class EndfieldPropertyBlocks
    {
        internal static void Modify(Renderer target, MaterialPropertyBlock scratch,
            Action<MaterialPropertyBlock> modifyOwnedProperties)
        {
            if (target == null) return;
            if (scratch == null) scratch = new MaterialPropertyBlock();
            target.GetPropertyBlock(scratch);
            modifyOwnedProperties(scratch);
            target.SetPropertyBlock(scratch);
            // A nonempty material-index block completely replaces the renderer
            // block. Update existing blocks in place; never create an index
            // block from a renderer block or copy unrelated tint values into it.
            int count = target.sharedMaterials.Length;
            for (int index = 0; index < count; index++)
            {
                target.GetPropertyBlock(scratch, index);
                if (scratch.isEmpty) continue;
                modifyOwnedProperties(scratch);
                target.SetPropertyBlock(scratch, index);
            }
        }

        internal static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
        internal static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}

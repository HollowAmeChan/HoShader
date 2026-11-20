using System;
using UnityEngine;

namespace HoShader.WUWA.Viewer
{
    // Local evidence asset. Captured constants stay in the ignored Unity project.
    // Material.SetVectorArray is transient; this asset restores it after reload.
    public sealed class WuwaNativeCapture : ScriptableObject
    {
        [Serializable]
        public sealed class Slot
        {
            public string part, shaderHash, materialSha256;
            public Vector4[] material = new Vector4[192];
            public Vector4[] primitive = new Vector4[64];
            public Vector4[] lighting = new Vector4[64];
        }

        public Slot[] slots = Array.Empty<Slot>();

        // The Viewer uses component-local geometry. The capture's component was
        // rotated 92 degrees in UE world space. Keep evidence unchanged and move
        // directional constants into the Viewer's basis when binding them.
        public Vector3 ComponentDirection(int slot, Vector3 world)
        {
            var p = slots[slot].primitive;
            return new Vector3(Vector3.Dot((Vector3)p[0], world),
                Vector3.Dot((Vector3)p[1], world), Vector3.Dot((Vector3)p[2], world));
        }

        public Vector4[] LocalPrimitive(int slot)
        {
            var p = (Vector4[])slots[slot].primitive.Clone();
            var up = ComponentDirection(slot, new Vector3(p[27].z, p[28].y, p[29].x));
            var forward = ComponentDirection(slot, new Vector3(p[27].w, p[28].z, p[29].y));
            var right = ComponentDirection(slot, new Vector3(p[28].x, p[28].w, p[29].z));
            p[27].z = up.x; p[28].y = up.y; p[29].x = up.z;
            p[27].w = forward.x; p[28].z = forward.y; p[29].y = forward.z;
            p[28].x = right.x; p[28].w = right.y; p[29].z = right.z;
            return p;
        }

        public Vector4[] LocalLighting(int slot)
        {
            var values = (Vector4[])slots[slot].lighting.Clone();
            foreach (int index in new[] { 23, 42 })
            {
                var xyz = ComponentDirection(slot, (Vector3)values[index]);
                values[index] = new Vector4(xyz.x, xyz.y, xyz.z, values[index].w);
            }
            return values;
        }

        public void Apply(Material material, int slot)
        {
            if (!material || material.shader.name != "HoShader/WutheringWaves/URP/Character/ForwardRecovered") return;
            if (slot < 0 || slot >= slots.Length || slots[slot].material.Length != 192)
                throw new InvalidOperationException("Missing native WUWA constant buffer for slot " + slot);
            material.SetVectorArray("_WuwaNativeMaterial", slots[slot].material);
            material.SetVectorArray("_WuwaNativePrimitive", LocalPrimitive(slot));
            material.SetVectorArray("_WuwaNativeLighting", LocalLighting(slot));
            material.SetFloat("_WuwaNativeReady", 1);
        }
    }
}

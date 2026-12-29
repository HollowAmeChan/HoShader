using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HoLive.Motion
{
    // A neutral material and isolated CPU skinning avoid running a show's render pipeline or user scripts.
    internal sealed class HoMotionSkin : IDisposable
    {
        sealed class Part
        {
            public string group;
            public SkinnedMeshRenderer skin;
            public Mesh mesh;
            public Texture[] maps;
        }

        readonly List<Part> parts = new List<Part>();
        readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
        readonly Material material;
        RenderTexture target;
        public readonly Dictionary<string, bool> Groups = new Dictionary<string, bool>();
        public bool Available => material && parts.Count > 0;

        public HoMotionSkin(HoMotionRig rig, Shader shader)
        {
            if (!shader || !shader.isSupported || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return;
            material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                foreach (var src in rig.Source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (!src.enabled || !src.sharedMesh || !Visible(src.transform, rig.Source)) continue;
                    var mapped = Array.ConvertAll(src.bones, rig.Mirror);
                    if (mapped.Length == 0 || !Array.Exists(mapped, t => t != null)) continue;
                    var sk = rig.Mirror(src.transform).gameObject.AddComponent<SkinnedMeshRenderer>();
                    sk.enabled = false;
                    sk.sharedMesh = src.sharedMesh;
                    sk.bones = mapped;
                    sk.rootBone = rig.Mirror(src.rootBone);
                    sk.localBounds = src.localBounds;
                    for (int j = 0; j < sk.sharedMesh.blendShapeCount; j++)
                        sk.SetBlendShapeWeight(j, src.GetBlendShapeWeight(j));
                    var maps = Array.ConvertAll(src.sharedMaterials, Base);
                    string group = src.transform.parent && src.transform.parent != rig.Source
                        ? src.transform.parent.name : src.name;
                    Groups[group] = true;
                    parts.Add(new Part { group = group, skin = sk, maps = maps, mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave } });
                }
            }
            catch { Dispose(); throw; }
        }

        static bool Visible(Transform t, Transform root)
        {
            for (; t && t != root; t = t.parent) if (!t.gameObject.activeSelf) return false;
            return true;
        }

        static Texture Base(Material mat)
        {
            if (mat)
            {
                foreach (string key in new[] { "_BaseMap", "_MainTex", "_BaseColorMap", "_DiffuseMap" })
                    if (mat.HasProperty(key) && mat.GetTexture(key) is Texture2D tex) return tex;
            }
            return Texture2D.whiteTexture;
        }

        public Texture Draw(Vector3 focus, Quaternion orbit, float height, Vector2 size)
        {
            int width = Mathf.Clamp(Mathf.RoundToInt(size.x), 8, 2048);
            int pixels = Mathf.Clamp(Mathf.RoundToInt(size.y), 8, 2048);
            if (!target || target.width != width || target.height != pixels)
            {
                Release();
                target = new RenderTexture(width, pixels, 24, RenderTextureFormat.ARGB32)
                {
                    name = "HoLive motion preview", hideFlags = HideFlags.HideAndDontSave,
                    antiAliasing = 2
                };
                target.Create();
            }
            var eye = orbit * Vector3.forward;
            float half = height * .5f;
            float side = half * width / pixels;
            var proj = Matrix4x4.Ortho(-side, side, -half, half, .01f, 20);
            var view = Matrix4x4.Scale(new Vector3(1, 1, -1)) *
                Matrix4x4.TRS(focus + eye * 10, orbit * Quaternion.Euler(0, 180, 0), Vector3.one).inverse;
            var matrix = GL.GetGPUProjectionMatrix(proj, true) * view;
            using var cmd = new CommandBuffer { name = "HoLive · Motion" };
            cmd.SetRenderTarget(target);
            cmd.ClearRenderTarget(true, true, new Color(0, 0, 0, 0));
            block.SetMatrix("_HoClip", matrix);
            block.SetVector("_HoEye", eye);
            foreach (var part in parts)
            {
                if (!Groups[part.group]) continue;
                part.skin.BakeMesh(part.mesh);
                for (int i = 0; i < part.mesh.subMeshCount; i++)
                {
                    block.SetTexture("_MainTex", i < part.maps.Length ? part.maps[i] : Texture2D.whiteTexture);
                    cmd.DrawMesh(part.mesh, part.skin.localToWorldMatrix, material, i, 0, block);
                }
            }
            var previous = RenderTexture.active;
            try { Graphics.ExecuteCommandBuffer(cmd); }
            finally { RenderTexture.active = previous; }
            return target;
        }

        void Release()
        {
            if (!target) return;
            target.Release();
            Object.DestroyImmediate(target);
            target = null;
        }

        public void Dispose()
        {
            Release();
            foreach (var p in parts) Object.DestroyImmediate(p.mesh);
            if (material) Object.DestroyImmediate(material);
        }
    }
}

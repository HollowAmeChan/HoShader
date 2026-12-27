using System;
using System.Collections.Generic;
using HoUrpExtension.ObjectBuffer;
using UnityEngine;

namespace HoUrpExtension.CharacterSpecialization
{
    /// <summary>Artistic key and fill sources, scoped to the Region Mask on this actor.</summary>
    [ExecuteAlways, DisallowMultipleComponent]
    [AddComponentMenu("Rendering/Ho Character Lighting")]
    public sealed class HoCharacterLighting : MonoBehaviour
    {
        internal static readonly HashSet<HoCharacterLighting> Active = new();
        public const string KeyId = "key";

        [Tooltip("只改变本角色已有的前发投影方向。停用主光时恢复前发投影原来的设置。")]
        public bool followKey = true;
        [SerializeField] private HoCharacterLight key = new(KeyId);
        [SerializeField] private List<HoCharacterLight> fills = new();

        private HoObjectBufferGroup owner;
        public HoObjectBufferGroup Owner => owner ? owner : owner = GetComponent<HoObjectBufferGroup>();
        public HoCharacterLight Key => key;
        public IReadOnlyList<HoCharacterLight> Fills => fills;

        private void OnEnable() => Active.Add(this);
        private void OnDisable() => Active.Remove(this);

        // Avoid requesting geometry and surface identity for a rig with all its lights muted.
        // A timeline may lift an authored zero, so defer its exact evaluation to graph recording.
        internal static bool HasSources(Camera camera)
        {
            foreach (var actor in Active)
            {
                if (!actor || !actor.isActiveAndEnabled || !actor.Owner || !actor.Owner.isActiveAndEnabled) continue;
                bool animated = HoCharacterLightingPlayback.Find(camera, actor) != null;
                if (CanContribute(actor.key, animated)) return true;
                foreach (var fill in actor.fills)
                    if (CanContribute(fill, animated)) return true;
            }
            return false;

            static bool CanContribute(HoCharacterLight light, bool animated) =>
                light != null && light.enabled && (animated || light.intensity > 0);
        }

        public HoCharacterLight FindLight(string id)
        {
            if (id == KeyId) return key;
            if (!string.IsNullOrEmpty(id))
                foreach (var fill in fills)
                    if (fill != null && fill.Id == id) return fill;
            return null;
        }

        public HoCharacterLight AddFill(string id = null)
        {
            id ??= Guid.NewGuid().ToString("N");
            if (string.IsNullOrWhiteSpace(id) || FindLight(id) != null)
                throw new ArgumentException("Use a unique non-empty ID within this actor.", nameof(id));
            var light = new HoCharacterLight(id) { intensity = .1f, cameraAngles = new Vector2(-35, 10) };
            fills.Add(light);
            return light;
        }

        public bool RemoveFill(string id) => id != KeyId && FindLight(id) is { } light && fills.Remove(light);
    }

    [Serializable]
    public sealed class HoCharacterLight
    {
        [SerializeField, HideInInspector] private string id;
        public string Id => id;
        internal HoCharacterLight(string id) => this.id = id;

        public bool enabled = true;
        public string label;
        [Tooltip("只读取旋转，沿蓝轴照向角色。留空时使用当前相机的角度。")]
        public Transform direction;
        [Tooltip("相对镜头的光源位置。水平正值在画面右侧，垂直正值在上方，单位为度。")]
        public Vector2 cameraAngles = new(20, 25);
        [ColorUsage(false, true)] public Color color = Color.white;
        [Min(0)] public float intensity = .25f;
        [Range(0, 1), Tooltip("0 为均匀补光，1 按世界法线与光源夹角使用渐变。")]
        public float normalInfluence = 1f;
        [Tooltip("从背光到迎光的颜色和透明度乘数。黑色或透明只会收掉这盏灯的贡献。")]
        public Gradient ramp = new()
        {
            colorKeys = new[] { new GradientColorKey(Color.black, 0), new GradientColorKey(Color.white, 1) }
        };
        [Tooltip("留空作用于整个角色。有值时只接收所属 Ho Region Mask 的本地选区。")]
        public string selectionId;

        internal Vector3 LightDirection(Camera camera, Vector2 angles)
        {
            if (direction) return -direction.forward;
            return camera.transform.rotation * Quaternion.Euler(angles.y, -angles.x, 0) * Vector3.back;
        }
    }
}

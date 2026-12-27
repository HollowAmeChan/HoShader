using System.Collections.Generic;
using UnityEngine;

namespace HoUrpExtension.VolumeLight
{
    public enum HoVolumeLightQuality { SD, HD }
    public enum HoVolumeLightOcclusion
    {
        [InspectorName("实时")] Realtime,
        [InspectorName("烘焙背景")] BakedBackground
    }

    [ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(Light))]
    [AddComponentMenu("Rendering/Ho Volume Light Source")]
    public sealed class HoVolumeLightSource : MonoBehaviour
    {
        internal static readonly List<HoVolumeLightSource> Active = new();
        [InspectorName("质量"), Tooltip("SD 保留光束范围与相机深度，跳过光源遮挡。HD 跟随灯光的阴影开关，默认实时捕获，也可使用固定布景遮挡。两档都不改变物体表面的阴影。")]
        public HoVolumeLightQuality quality = HoVolumeLightQuality.HD;
        [InspectorName("空气遮挡"), Tooltip("烘焙背景只使用选定布景的阴影。需要角色截断光束时请保留实时。")]
        public HoVolumeLightOcclusion occlusion = HoVolumeLightOcclusion.Realtime;
        [Min(0), InspectorName("体积亮度")] public float intensity = 8;
        [ColorUsage(false, true), InspectorName("体积染色")] public Color tint = Color.white;
        [Range(16, 256), InspectorName("采样步数")] public int stepCount = 64;
        [Range(128, 2048), InspectorName("HD 每面分辨率")] public int shadowResolution = 512;
        [Range(0, 1), InspectorName("阴影强度"), Tooltip("只调整空气里的阴影。设为 0 会跳过这盏灯的体积阴影捕获，保留物体表面的投影。")]
        public float shadowStrength = 1;
        [Min(.01f), InspectorName("光源柔化半径"), Tooltip("限制接近光源时的反平方亮斑，不改变 Light.range。")]
        public float sourceRadius = .25f;
        [Range(0, 1), InspectorName("范围软边")] public float edgeSoftness = .15f;
        [InspectorName("忽略聚光灯 Cookie"), Tooltip("聚光灯默认使用 URP 灯光图集。勾选后只在空气里忽略图案，物体表面照明保持不变。")]
        public bool ignoreCookie;
        [Range(0, 179), InspectorName("独立光柱外角"), Tooltip("单位为度。0 跟随 Light。大于 0 时只改变可见光柱宽度，保留内外角比例。物表、Cookie 和投影仍按实际灯光计算。")]
        public float beamAngle;
        [Min(0), InspectorName("出光口半径（米）"), Tooltip("仅 SD 且 Light 未指定 Cookie 的聚光灯生效。以灯原点为出光面，输入世界空间半径，0 保持原点出光。只改变空气里的束形，不随 Transform 缩放。")]
        public float apertureRadius;
        [InspectorName("稳定窄束轴心亮度"), Tooltip("仅补偿 URP 在极窄角时的中心衰减，不改变真实灯光强度，也不补偿空气路径长度。")]
        public bool stabilizeBeam;
        [Min(1), InspectorName("最大轴心增益")] public float maxBeamGain = 16;
        [InspectorName("采样抖动"), Tooltip("蓝噪声打散规律条纹；此局部版本不使用时域历史。")]
        public bool jitter = true;
        public string Status { get; internal set; } = "等待 Ho-VolumeLight Feature";
        private Light cachedLight;
        internal Light Source => cachedLight ? cachedLight : (cachedLight = GetComponent<Light>());
        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() { Active.Remove(this); Status = "已关闭"; }
        private void OnDestroy() => Active.Remove(this);
    }
}

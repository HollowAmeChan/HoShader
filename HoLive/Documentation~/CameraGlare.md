# 节目相机的灯面星芒

[HoLive 手册](index.md) · [镜片与光学中心](Lens.md) · [灯具规格](Fixtures.md)

`HoLive.HoLiveGlare` 将选定灯组的发光镜片交给这台相机。光刺的中心跟随真实灯头，长轴跟随画幅。观众、舞台大屏和高亮服装不会因亮度高而自动入选。一个多眼灯只产生一枚星芒。

## 在已有舞台上启用

1. 选中节目机位的透视 Base Camera，添加 **HoLive → Lens Glare**。
2. 把已有 `HoLiveRig` 拖到「演出灯组」。填写「组名」会按 `rig.groups` 的 ID 精确筛选，留空取该 Rig 全部灯具。「追加单灯」可以单独用，也可以和组一起用。同一台灯最多提交一次。
3. 在 Game 视图查看。先把「镜片柔光增益」调成 0，确定光刺朝向与长度，再加回柔光。关掉组件可检查原画面。不会改写灯具、材质、Volume、Renderer Data 或其他相机。

只有镜片的 Lens 档也可选。做视频转播时，给需要星芒的机位单独挂组件。只想让主相机看见星芒时，副机位留空即可。无需增加 Renderer Feature。

## 取值

| 参数 | 默认 | 调整依据 |
| --- | ---: | --- |
| 光刺增益 `spikeGain` | 1 | 控制方向明确的横、竖、斜光刺。设 0 关闭这层 |
| 横向长芒 `longStreak` | 开 | 开启时横轴更长，滚转镜头时仍对齐画幅 |
| 星芒长度 `lengthAt1080` | 64 | 按画面高度缩放的轮廓基准，并非最终宽度。设 0 关闭两层 |
| 近景长度补偿 `closeup` | 1 | 根据镜片的投影半径连续放大，最多 3.6 倍。0 保持固定轮廓 |
| 镜片柔光增益 `glowGain` | 0.7 | 只为选中的发光面计算增强星芒柔光。关闭此层仍可使用光刺 |
| 柔光朝向衰减 `glowDirection` | 0.65 | 越大越偏向只让正对镜头的灯出现柔光。不会收窄实际光束 |
| 自动采样 `automatic` | 开 | 在 LateUpdate 中采样。离线出帧或晚于此时移动机位时关闭它，按下面的顺序手动采样 |

全景中大量白灯并排时，可先试 55、0.73、0.58（长度、光刺、柔光）。彩色摇头灯较稀时可试 64、0.91、0.72。两组数值只改变这台相机的光学叠加。拍摄前应先定好舞台曝光。

近景补偿按该机位入选灯面中最大的有效投影确定共用轮廓，缩减远处小灯的强度。这个估计发生在 GPU 深度测试前。很大的前景灯被遮挡或穿越画边时，若希望远排灯完全保持原长度，设 `closeup = 0`，或把前景灯排除出该机位的分组。

## 按帧采样

```csharp
using HoLive;
using HoLive.Control;
using UnityEngine;

static class Shot
{
    public static int Sample(Camera camera, HoLiveRig rig, double seconds)
    {
        var glare = camera.GetComponent<HoLiveGlare>();
        glare.automatic = false;
        glare.rig = rig;
        // 仅对已经绑定编排的 Rig 采样。宿主也可直接对灯具 Apply 或 PaintLens。
        if (rig.Sheet != null) rig.Sample(seconds);
        // 先定好镜头、输出尺寸和宽高比。离线渲染时先绑定 targetTexture。
        return glare.Sample();
    }
}
```

当宿主通过 `LoadByAddress` 构造临时绑定且没有填 `rig.groups`，把要拍的灯传给 `fixtures`。配置数组可提前缓存。每次 `Sample()` 都覆盖本机位的上次结果。手动模式下，黑场、跳帧或停止渲染时可以调用 `Clear()`。禁用组件会释放本机位的光学列表。

## 边界与排查

- `Supported` 为 false 表示当前 HoUrpExtension 缺少配套的 `HoLightOptics` 接口。此时组件静默跳过，其他灯光继续工作。成功绑定后，`SupportsGlow` 指示柔光是否可用。
- 使用单视图透视 Base Game 相机、Render Graph 和有效的相机深度。不支持正交、Overlay、立体或 Scene 视图自动添加光刺。已由演出脚本独占 `HoLightOptics` 的机位，先释放该列表，再重新启用此组件。
- `Submitted` 统计进入 GPU 深度测试前的灯面数。镜片背向、熄灭、整组灯格变黑、渲染器隐藏、相机层排除及视锥外会降低计数。灯格按实亮数量混合主色和副色，包含第 25 颗。编辑模式刚打开场景时，开启 `applyOnEnable` 的灯可回读初始值，显式的 `PaintLens` 熄灯仍优先。
- 镜片中心附近以 9 个深度样本决定可见度。遮住亮点时整枚星芒淡出。未写入深度的透明物体无法提供这种遮挡。镜片仍露出时，光刺可以横过前景轮廓。演出专用的人脸保护和避让由宿主处理。
- 需要每盏灯独立的艺术指令或相机专属体积光口径时，使用[底层灯面接口](Lens.md)。`HoLiveGlare` 只负责星芒，不修改 SD、HD、Cookie 或阴影。

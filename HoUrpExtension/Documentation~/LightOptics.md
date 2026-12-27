# 灯面光刺与相机口径

[渲染扩展](index.md) · [体积光](Renderer.md) · [镜头后处理](Post.md)

## 使用范围

`HoUrpExtension.VolumeLight.HoLightOptics` 给一台透视 Base 游戏相机提交一组发光面和可选的空气光参数。适用于 Windows、D3D12、单视图和 URP Render Graph。它通过相机渲染开始回调入队，使用当前相机深度，在相机后处理前绘制，无需新增 Renderer Feature。未创建实例的相机保持原有路径。

- 灯面光刺与光束分开开关。光刺锚定世界坐标中的镜片，长轴保持屏幕水平。镜片中心和周围八点按相机深度判定遮挡。透明物体需要写入可采样的相机深度才参与遮挡。
- 增强星芒只接收可见镜片的半分辨率 HDR 亮点，调用 Ho Post 的 Glow 定向通道。这里不从相机画面中提取亮点。该通道或关键字不可用时，`SupportsGlow` 为假，仍可使用灯面光刺。
- 灯具可以只提交发光面，不要求 Unity Light。整束口径依赖已启用的 Ho Volume Light、有效的大气介质和实际可见的 SD 光源。与灯面的开关互相独立。

## 最小调用

下面的脚本将灯面朝向作为可见性输入。把脚本挂在节目相机上，给 `face` 指定一个正向朝出光方向的变换。保持一台相机一个实例，在镜头、骨骼和灯光采样后更新，在渲染之外提交。多个灯组共享同一个实例。

```csharp
using HoUrpExtension.VolumeLight;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class StageOptics : MonoBehaviour
{
    public Transform face;
    HoLightOptics view;

    void OnEnable() => view = new HoLightOptics(GetComponent<Camera>());
    void LateUpdate()
    {
        view.Begin(lengthAt1080: 64, longStreak: true, spikeGain: 1, glowGain: .6f);
        if (!face) return;
        var toEye = (view.Camera.transform.position - face.position).normalized;
        float dot = Mathf.Clamp01(Vector3.Dot(face.forward, toEye));
        view.AddGlare(face.position, face.forward, .1f, Color.white, 4 * dot, dot * dot);
    }
    void OnDisable() => view?.Dispose();
}
```

每次 `Begin` 清空上次提交。暂停后可重复渲染这一组数据。下一次采样即使没有灯也要调用 `Begin` 或 `Clear`，避免残留。换相机时先释放旧实例，正常退出时调用 `Dispose`。重复绑定同一相机会抛出异常。正交、叠加、立体、多层目标和预览相机不在支持范围。

| 接口 | 约定 |
|---|---|
| `Begin(lengthAt1080, longStreak, spikeGain, glowGain)` | 长度以 1080 行画面中的像素为基准。两个增益可分别归零。灯面光刺默认启用，增强星芒默认关闭。 |
| `AddGlare(center, forward, radius, linearTint, strength, glowScale)` | 中心、朝向和有效半径按世界坐标与米传入。颜色是线性 RGB。强度由调用者按朝向、编排或景别计算。末项单独乘到柔光。背面、相机外和无效输入会被过滤。 |
| `SetAperture(source, radius, angle, minimumSoftness)` | 整束使用独立口径，半径以米计。外角为度，传 0 沿用光束外角。柔化半径只设下限。 |
| `AddNearField(source, center, forward, radius, linearTint, distance, strength, minimumSoftness)` | 只补灯口至指定距离的近场光，沿该段平滑减弱到零。原有远束由体积光继续绘制。此项是叠加光，适合保留旧编排的远端外形。 |
| `GlareCount` 和 `BeamCount` | 当前接受的发光面和光束请求数量。相机深度与体积光裁剪可能继续减少实际可见数量。 |

## 常见问题

**灯口过亮。** 出光半径改变近距离截面，`sourceRadius` 限制近端亮度。先调柔化半径，再按需要调空气外角。保持灯光自身的照明参数不变。

**提交光束返回 false。** 同一相机的一次采样中，每盏灯只接受一种光束模式。已有正口径的源、HD、Point、指定 Cookie 的聚光灯、停用或熄灭的源都跳过。灯上既有的物理口径优先。相机参数只在该视图记录本地体积光时读取，任何时候都不会回写光源。

**光刺压到人物。** 先只开灯面光刺检查深度。镜片中心被挡住时整枚星芒应淡出，中心可见时光刺可能跨过前景轮廓。需保护脸部可让宿主按镜片到眼睛的屏幕距离降低 `strength`。

**灯很多。** 实例数据每 24 盏分一批。所有批次先写入同一张镜片亮点图，再统一计算一次增强星芒。两个增益都为零时不分配这两张柔光纹理。

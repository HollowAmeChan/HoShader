# 灯面取样与镜头光效

[HoLive 手册](index.md) · [灯具规格](Fixtures.md) · [编排协议](Cues.md)

已有节目相机和演出灯组时，可直接添加 [HoLive → Lens Glare](CameraGlare.md)。以下接口供需要逐灯编排的宿主使用。一台相机只绑定一份光学列表。

## 灯面和光束各自取值

先按演出时间采样灯组，再于相机和灯头就位后调用 `HoLive.Fixtures.HoFixtureLens.TryRead`。它只读当前状态，支持只有镜片的 Lens、Surface 和 Volume 三档设备。一个多眼灯提供一个整体光学中心，全部灯格熄灭时跳过该灯。需要逐颗星芒的装置应分别提供各颗发光面的中心与半径。

| 取样 | 含义 |
|---|---|
| `Center`、`Forward` | 世界空间的镜片前盖中心和出光方向，前盖向外留 1 毫米以避开玻璃自身深度 |
| `Radius` | 复用 `HoFixtureAperture.Measure` 取得灯面投影短半轴，单位米。吊装、灯架缩放和扫动都在当次测量中体现 |
| `Color`、`LinearTint`、`Power` | 当前主色、按最大分量归一的线性色和灯面功率。单独调用 `PaintLens` 后要传入一个复用的 `MaterialPropertyBlock` 读取覆盖值 |
| `Facing(viewer)` | 朝向观察点的夹角余弦。正面为 1，背向为负 |
| `Response(viewer, narrowMix, out glowScale, exponent)` | 返回宽角光刺强度系数，另给柔光独立系数。混合量为 1、指数取默认值 8.35 时，偏转 30° 的柔光约余 30%，偏转 50° 约余 2.5% |
| `MatchBeamAngle(angle, radius, distance, minimumSlopeRatio)` | 通过减小空气光外角，尽量保持指定距离处的原束宽。外角为度，距离为米。斜率下限用于限制极窄束的收缩程度 |

## 一台相机绘制多盏灯

下面是宿主代码。项目需要引用同批 `HoLive.Runtime` 和 `HoUrpExtension.Runtime`，扩展包里需提供 `HoUrpExtension.VolumeLight.HoLightOptics`。灯具包的取样本身不依赖这个新增渲染类型。脚本不改现有器材、光照、动作或场景配置。

```csharp
using HoLive.Fixtures;
using HoUrpExtension.VolumeLight;
using UnityEngine;

[RequireComponent(typeof(Camera))]
public sealed class ConcertGlare : MonoBehaviour
{
    public HoFixture[] lamps;
    HoLightOptics view;
    MaterialPropertyBlock paint;

    void OnEnable()
    {
        paint = new MaterialPropertyBlock();
        view = new HoLightOptics(GetComponent<Camera>());
    }

    // 由导演在每次灯光和镜头采样结束后调用。
    public void Sample()
    {
        view.Begin(lengthAt1080: 64, longStreak: true, spikeGain: 1, glowGain: .7f);
        if (lamps == null) return;
        foreach (var lamp in lamps)
        {
            if (!HoFixtureLens.TryRead(lamp, out var face, paint)) continue;
            if ((view.Camera.cullingMask & (1 << lamp.lens.gameObject.layer)) == 0) continue;
            float facing = face.Response(view.Camera.transform.position, .65f, out float glow);
            view.AddGlare(face.Center, face.Forward, face.Radius, face.LinearTint,
                Mathf.Sqrt(face.Power) * facing, glow);
        }
    }

    void OnDisable() => view?.Dispose();
}
```

同一台相机只创建一个光效列表，多组灯在一次 `Begin` 后依次提交。镜头剪切、反打或全组停用时调用 `Clear`。灯面光刺不依赖全屏后处理，适合单独验证。增强星芒只处理可见灯芯。朝向衰减、遮挡、亮度和颜色可以分别检查。实际演出中，近景保护、角色让光、哪组灯出镜及歌曲强弱由导演决定。

新灯的物理出光口径由库存与 `HoFixtureAperture` 管理。需要临时比较旧场馆的点束和截锥时，可调用 `view.SetAperture`，保留原灯设置。已经有独立半径的光束优先沿用器材配置。镜片几何本身不决定舞台编排的体积亮度。

## 开发验证

在隔离的 HoLive 工程将源码仓库的 `HoLive/Tests~/HoFixtureLensChecks.cs` 复制到 `Assets/Editor`，运行 `HoFixtureLensChecks.Run` 检查 21 种灯具的落地、吊装、完整及紧凑版本。HoUrpExtension 的 `HoLightOpticsTests` 覆盖相机隔离、深度遮挡、跨批绘制与清空释放。

# 切镜、相机输出和检查画面

[Renderer 和 Volume](Renderer.md) · [后处理](Post.md)

## 先看画面和帧率

进入 **Play**，切到 **Game** 窗口，点击右上角的 **Stats**。展开的统计面板里可以查看 FPS，再点一次关闭。这个数字反映编辑器里当前游戏视图的运行情况，不能单独用来判断某个滤镜的耗时。[Unity 6.3 渲染统计窗口](https://docs.unity3d.com/6000.3/Documentation/Manual/RenderingStatistics.html)

排查画面时，按出现问题的环节选择预览。几何缓冲可以检查深度、法线和材质表面，区域遮罩可以查看选区成员，Ho Shadows 可以检查角色图集和接收结果，光追可以对照原始结果与重建结果。出片前逐项关闭游戏视图中的调试输出。

## 预览与出片分开配置

用不同的 Volume Profile 保存预览和出片配置。固定相机、姿态、分辨率、光照、采样种子和预热次数，保证对照时只改变想检查的选项。

- 想查看原始光追阴影时，选择原始参考模式，再设样本数。SIGMA 预览有自己的重建设置，两者的样本含义不同。
- 动画跳帧、硬切和切换到另一套投影时，先通知当前机位切镜，再让新镜头正常渲染。连续运动时保留历史。
- 同一游戏帧内重复请求相机，直接光、间接光和光追阴影的降噪使用相同的游戏时间。跨帧降噪会考虑帧间隔。比较这类画面时也要固定播放过程和预热。
- 导出更大尺寸时，先提高相机实际渲染尺寸，再申请匹配的输出。把小画面复制到更大的纹理只会放大现有细节。

## 给屏幕或导出工具取图

脚本使用 `HoUrpExtension.CameraOutput`。单视图 Game 相机从 **Base Camera** 订阅，叠加相机跟随对应的 Base。在主线程、绘制回调之外申请和释放。订阅不会启动相机，也不会写入文件。

| 阶段 | 获取的画面 |
| --- | --- |
| `HoCameraColorStage.BeforePost` | 在管线后处理前复制，已经过前面的光照混合和透明物绘制 |
| `HoCameraColorStage.Program` | 默认阶段，包含普通后处理，在最终显示编码及屏幕覆盖层之前复制 |

同一个 Base 相机、宽高和阶段共享一张输出纹理。每个使用者单独保存自己的 `Lease`，用完调用 `Dispose()`。最后一个订阅释放时才回收共享纹理。相机栈在解析最终目标时产生一份输出。

```csharp
using HoUrpExtension.CameraOutput;
using UnityEngine;

public sealed class CameraFeed : MonoBehaviour
{
    [SerializeField] Camera source;
    HoCameraOutput.Lease feed;

    void OnEnable()
    {
        feed = HoCameraOutput.Acquire(source, 2560, 1440, HoCameraColorStage.Program);
    }

    public RenderTexture Current =>
        feed != null && !feed.Unavailable && feed.Ready ? feed.Image : null;

    public void CutToNextShot()
    {
        HoCameraHistory.Cut(source, clearOutput: true);
    }

    void OnDisable()
    {
        feed?.Dispose();
        feed = null;
    }
}
```

`HoCameraHistory.Cut(camera)` 通知使用历史的效果在下一次渲染时重置。默认保留上一次输出，适合舞台屏幕等待新画面。传 `clearOutput: true` 会立即清空该相机的共享输出并重置复制次数。只清屏可用 `HoCameraOutput.Clear(camera)`。

## 输出异常时

- `Acquire` 返回空值时，检查相机、单视图、目标纹理类型以及宽高范围。不要把订阅得到的纹理再设为同一相机的渲染目标。
- `Ready` 表示已经有画面。需要等待下一张时同时检查 `Count` 是否变化。`Unavailable` 表示当前源或复制路径不可用，不应继续把旧图当作新图。
- 修改订阅尺寸或切换源相机时，释放本使用者的旧订阅，再重新申请。源相机先被销毁时，可以调用 `HoCameraOutput.Collect()` 清理失效项。
- 输出保持相机颜色空间，支持时使用半精度 HDR。文件编码、色彩转换、是否保留透明度由导出端决定。

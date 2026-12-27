# 相机输出、切镜与时域历史

[扩展手册](index.md) · [Renderer 和 Volume](Renderer.md) · [后处理](Post.md) · [HoLive 舞台屏幕](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Documentation~/Rendering.md)

[HoCameraOutput](../Runtime/CameraOutput/HoCameraOutput.cs) 将一台 Base 相机及其叠加栈在指定阶段的颜色复制到共享 RenderTexture。调用方通过 `Lease` 订阅，负责消费、编码与释放订阅。单独申请输出不会触发渲染，也不会写入文件。

VMD 序列、独立相机和离线脚本可通过 [HoUnityTools 相机组件](PostTimeline.md#用-hounitytools-自动跟随)在最终机位确定后自动通知切镜。普通切镜保留上一张屏幕输出。临时导演覆盖原始运镜时，按屏幕最终呈现的机位判断。

## 预览与出片分开配置

用不同的 Volume Profile 保存预览和出片配置。固定相机、姿态、分辨率、光照、采样种子和预热次数，保证对照时只改变想检查的选项。

- 想查看原始光追阴影时，选择原始参考模式，再设样本数。SIGMA 预览有自己的重建设置，两者的样本含义不同。
- 动画跳帧、硬切和切换到另一套投影时，先通知当前机位切镜，再让新镜头正常渲染。连续运动时保留历史。
- 同一游戏帧内重复请求相机，直接光、间接光和光追阴影的降噪使用相同的游戏时间。跨帧降噪会考虑帧间隔。比较这类画面时也要固定播放过程和预热。
- 使用[速度模糊](Post.md#速度模糊)时保持 Game 相机启用，先提交姿态与时间，再让相机正常渲染。硬切首帧保持清晰。要复现连续镜头中的某帧，先在同一镜头渲染前一姿态，再跨一个 Unity 帧渲染目标。若叠加其它时域效果，按最长的预热要求处理。相机禁用后手动连续调用 `Camera.Render()` 的蒙皮速度可能失真，先用「运动矢量」预览核实。
- 导出更大尺寸时，先提高相机实际渲染尺寸，再申请匹配的输出。把小画面复制到更大的纹理只会放大现有细节。

## 给屏幕或导出工具取图

在主线程、绘制回调之外申请和释放。`Acquire` 接收单视图 Base 相机，若指定目标纹理，维度必须为 `Tex2D`，宽高各在 `1…SystemInfo.maxTextureSize` 内。只有 Game 相机在 URP 渲染时入队，叠加相机跟随对应的 Base。

| 阶段 | 获取的画面 |
| --- | --- |
| `HoCameraColorStage.BeforePost` | `BeforeRenderingPostProcessing - 1`，已完成光照混合与透明物绘制 |
| `HoCameraColorStage.Program` | 默认阶段 `AfterRendering - 1`，含普通后处理，位于最终显示编码及屏幕覆盖层之前 |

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

## 订阅状态与输出异常

- `Acquire` 返回空值时，检查相机、单视图、目标纹理类型以及宽高范围。不要把订阅得到的纹理再设为同一相机的渲染目标。
- 同时检查 `!Unavailable && Ready`。`Count` 记录提交复制的次数，用来区分上次画面和新提交。清屏会归零。读取像素或编码时还要等待 GPU 回读完成。
- `Unavailable` 为真时检查源和订阅的生命周期、Blitter 的 `Bilinear` 通道、立体视图、自身回读、活动颜色无效或直接写后台缓冲。已申请但从未产生画面时确认该相机实际渲染，且相机栈解析到最终目标。
- `HoCameraOutput.StreamCount` 表示共享输出流数量，`Lease.Consumers` 表示本流订阅数。多块屏幕尺寸与阶段一致时可以共用一次复制。
- 修改订阅尺寸或切换源相机时，释放本使用者的旧订阅，再重新申请。源相机先被销毁时，可以调用 `HoCameraOutput.Collect()` 清理失效项。
- 输出保持相机颜色空间，优先使用 `ARGBHalf`，不支持时使用 `Default`。文件编码、色彩转换、是否保留透明度由导出端决定。

## 定位画面差异

按[帧数据](FrameData.md)依次检查深度与法线、材质表面、区域成员、角色图集与接收结果、原始光追及重建结果。对比 `BeforePost` 与 `Program` 确定差异是否出现在后期阶段。出片前关闭 Game 视图的调试输出。

[Game 视图 Stats](https://docs.unity3d.com/6000.3/Documentation/Manual/RenderingStatistics.html) 的 FPS 反映编辑器当前运行情况。区分复制与滤镜开销时，在相同输出尺寸下对照启用和关闭订阅两次采样，检查 `Ho Camera Output` 标记。

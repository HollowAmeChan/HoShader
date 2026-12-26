# Stage Screen · 舞台屏幕、机位和视频

[Effect URP](index.md) · [灯带与程序画面](StageLighting.md) · [组件实现](../Runtime/HoStageScreen.cs) · [预设](../Runtime/HoStagePresets.cs)

适用 Unity 6000.3、HoURP / URP 17.3。Shader 可单独使用。组件依赖项目启用内置 Video 模块 `com.unity.modules.video`。自定义程序集调用组件时，引用 `HoShader.EffectURP.Runtime` 并导入 `HoShader.EffectURP`。

## 网格、画幅与材质槽

`Ho/Effect/URP/Stage Screen` 使用不透明自发光表面，默认剔除背面。`_MainTex` 接纹理或 RenderTexture，无输入时为黑色。UV0 以正面左下为 (0, 0)、右上为 (1, 1)，弧形按展开弧长分配 U，跨网格显示时按全屏 UV 划分各段。

**实体宽高比** 使用展开宽度除以高度。12 m × 4 m 填 3。Contain 保留完整画面并补黑边，Cover 居中裁切铺满，Stretch 拉伸铺满。片源宽高比为 0 时读取纹理尺寸，非方形像素或图集需填写内容比例。画面倒置时核对上下翻转。

**HoShader → Effect URP → Stage Screen** 组件可针对单个材质槽换源。`targetRenderer` 留空时取本物体 Renderer，指定其他物体时须在同一场景。索引从 0 开始。自动宽高比仅适合占满本地 XY 包围盒的平屏。默认使用材质画面，关闭自动比例和外部时间时不会写入属性块。

单选组件可查看输入状态与原图。裁切、点阵、亮度和调色需查看实际输出机位。

## 逐屏亮度与 CueGain

多块屏幕可以共用同一台相机或播放器。逐屏设置 `HoStageScreen.CueGain`，再调用 `Refresh()` 或 `SetTime(seconds)`。倍率乘在材质槽原有的 `_Brightness` 上，有属性块时沿用属性块的基础亮度。连续采样不会重复相乘。这个值只在本次运行有效，演出控制器在跳帧时应按绝对时间重新计算。

```csharp
wing.CueGain = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(13, 48, frame));
wing.SetTime(frame / 30.0);
```

设为 0 可熄屏并继续维持视频和转播输入。恢复为 1 时释放临时亮度覆盖，原有材质及其属性块不变。负值按 0 处理，非有限数值按 1 处理。如果要停止相机渲染或播放器，仍然由它们各自的所有者控制。

## 四种面板预设

在 Package Manager 的 Samples 页导入 **Stage Displays**，可直接试用四种屏幕材质。LED 适合远景大屏，Tubes 使用成排灯管，CRT 引入扫描线、屏幕弯曲和色差，Clean 关闭这些效果便于检查原画面。

在程序中对独立材质调用 `HoStagePresets.ApplyScreen(material, HoScreenStyle.Crt)`，可选 `Led`、`Tubes`、`Crt` 和 `Clean`。预设覆盖面板亮度、对比、饱和度及图案参数。贴图、时间、画幅、裁切、色调、上下翻转、熄屏和剔除方式保持原值。切换预设不会更改机位或播放器。

## 七种画面来源

| InputMode | 指定字段 | 行为 |
| --- | --- | --- |
| `Material` | 材质 `_MainTex` | 使用材质原画面。可只覆盖外部时钟或 XY 比例。 |
| `Texture` | `sourceTexture` | 从 2D 贴图或普通 2D RT 取图，只覆盖指定材质槽。 |
| `CameraTarget` | `sourceCamera` | 读取已有 `targetTexture`，不启用原机位。原机位或当前启用的 URP 叠加机位能看到本屏幕层时拒绝显示。 |
| `CameraCopy` | `sourceCamera`、`width`、`height`、`excludedLayers` | Play 中创建独立机位与带 mip 的 RT，默认 1280 × 720。每帧复制源机位参数和位置，自动剔除本屏幕所在层及额外排除层。 |
| `VideoPlayer` | `videoPlayer` | 读取已有播放器的目标 RT 或解码纹理。建议播放器设为 API Only。原播放器负责播放、声音、循环和定位。 |
| `VideoClip` | `videoClip`、`loopClip` | Play 中创建独立的静音 API Only 播放器，默认循环。可按外部时间逐帧定位。 |
| `ProgramCapture` | `sourceCamera`、`width`、`height` | Play 中订阅节目机位的颜色输出。复用原机位的渲染，新建信号的首帧为黑。同机位拍摄本屏会形成画中画。 |

复制机位、独立视频和节目回授在编辑模式下保持黑屏，进入 Play 后创建。`Status` 显示等待状态或配置错误。`OutputTexture` 返回输入纹理，缺少输入时可为空。`CopyCamera` 仅在复制机位已创建时有效。

### 机位返送和防反馈

- 把**所有显示面**放到专用 GameObject Layer，例如 `StageScreen`。保留支架、灯具、角色在原层，主录制机位仍应能看到屏幕。若显示面和角色同在 Default 层，复制机位会同时剔除角色。不同屏幕使用多个层时，在 `excludedLayers` 中补充其他屏幕层。
- 使用 `CameraTarget` 时，手动从源机位及其叠加机位的 Culling Mask 去掉屏幕层。直接给材质或 `Texture` 传 RT 时，组件无法知道哪些机位向其写入，所有写入机位均需自行剔除屏幕层。
- 复制机位使用独立 URP Base 机位，默认关闭后处理、XR、MSAA 和动态分辨率，不复制额外脚本、机位堆栈与自定义 Renderer 配置。RT 优先使用 ARGBHalf，设备不支持时回退默认格式。给它与原片相同的宽高比可保持常规透视机位的取景。自定义投影、特殊后处理或精确返送可先生成专用 RT。
- 同一画面驱动多块屏幕时，只创建一个复制机位。其他屏幕用 `Texture` 引用其 `OutputTexture`。主屏禁用、切换输入或修改分辨率后，应更新其他屏幕的引用。多个面共用同一 Renderer 的同一材质槽时，一个组件即可。

### 节目回授 · Program Capture

适合在大屏显示实际节目机位已渲染的构图、人物与 Ho 后处理。选择「节目回授」，把主摄像机拖到「源机位」。选单视图的 Base 机位，先设 960 × 540 并保持画幅与节目机位一致。主屏比画面宽时，按需要改材质的「完整」或「铺满」。源机位正常播放或由录制器提交渲染即可，组件不启用它，不改动它的遮罩或目标纹理。

- 每次创建回授 RT 时先清为黑色。屏幕先读取上一次源机位渲染留下的内容，源机位渲染到 CapturePass 后才写入下一次要显示的画面。加入已有的共享信号时，可立即看到上一次画面。同一机位照到自己的屏幕时，会形成逐层缩小的画中画。建议先把屏幕亮度调到 0.6–0.9，防止重复曝光。若希望屏幕中没有屏幕，选择 `CameraCopy` 并给所有屏幕设置独立层。
- **时序**。延迟按源机位渲染次数计算。源机位先于其他机位完成渲染时，其他机位可能在同一游戏帧就读到新图。暂停源机位后保留上一张。离线序列从任意时刻起录时，可先正常渲染一次源机位预热，再开始出片。反复渲染同一时刻会继续累积回授。切源时调用 `Refresh()`，在渲染回调之外更改设置。`SetTime()` 只控制屏幕时间，`RenderCameraNow()` 和「自动渲染」只控制复制机位。
- **画面范围**。在 HoURP 17.3 的 RenderGraph 路径，`CameraCaptureBridge` 读取 CapturePass 的 `cameraColor`。启用的 Ho ImageProcess 在这个位置之前生效。更晚的最终锐化、画面缩放、显示编码、屏幕空间 Overlay UI 和调试叠加可能与最终输出不同。选多机位堆栈中的 Base，一次相机栈渲染可能经过多个回调。需要可预测的一次回授时请用单独的 Base 机位。当前适用 2D 单视图，不支持 XR 纹理数组。
- `ProgramCaptureCount` 记录当前信号的复制命令提交数。新建信号从零起算，共享信号沿用已有计数。至少提交过一次且信号可用时 `ProgramFrameReady` 为真。两者都不等待 CPU 回读。回授按源颜色缓冲的完整局部画幅采样到固定尺寸，源分辨率变化时自动重采样。桌面 D3D12 默认保持「上下翻转」关闭。特殊渲染器若已翻转输入，可在屏幕材质里手动更正。
- 每次回调有一次全屏双线性复制和 mip 生成，可能让 URP 额外保留中间颜色纹理。没有新增摄像机，也没有 CPU 像素回读。960 × 540 的单张 ARGBHalf 回授 RT 含 mip 约 5.3 MiB，1920 × 1080 约 21 MiB，不含管线自身的缓存。

#### 多屏共享

默认由每个组件独立通过 `CameraCaptureBridge` 订阅。若多块屏幕播放同一信号，可由一块屏幕订阅，其余组件用 `Texture` 引用它的 `OutputTexture`。重建或切源后要更新其他屏幕的引用。

[HoLive 共享节目源](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Runtime/Output/HoLiveProgramFeed.cs)提供了相关实现。宿主也可以给 `HoStageScreen.ProgramFeedFactory` 注册一个工厂，以源机位、宽、高为键共享捕获。每次申请返回独立的 `IHoStageProgramFeed`，即使底层画面相同也要支持逐个释放。工厂自行管理捕获回调与纹理。最后一个订阅释放后再清理对应资源。

- `Source` 必须匹配传入的机位，`Image` 应为已创建、宽高相符的单视图 2D RT，不能直接返回机位的目标纹理。`Count` 为已提交的复制次数，`Unavailable` 表示信号暂不可用。
- 注册后，工厂返回空值或无效信号时组件显示黑屏并在 `Status` 报错。只有未注册工厂时才走内置捕获。
- 更换工厂、输入、源机位或尺寸后调用 `Refresh()`。各组件只释放自己的订阅，保留其他屏幕和宿主管理的资源。

```csharp
using HoShader.EffectURP;
using UnityEngine;

static void ShowProgram(HoStageScreen screen, Camera program)
{
    screen.sourceCamera = program;
    screen.width = 960;
    screen.height = 540;
    screen.input = HoStageScreen.InputMode.ProgramCapture;
    screen.Refresh();
}
```

## 材质调校

| 用途 | 属性 | 调法 |
| --- | --- | --- |
| 取图 | `_MainTex`、`_MainTex_ST`、`_ScreenAspect`、`_SourceAspect`、`_FitMode`、`_FlipY`、`_Cull` | 画幅 0 拉伸、1 完整、2 铺满。纹理缩放偏移在画幅校正后应用，边界采用 Clamp。 |
| 发光与黑场 | `_Tint`、`_Brightness`、`_Contrast`、`_Saturation`、`_BlackLevel`、`_Blackout` | HDR 染色与亮度相乘，对比度以 0.18 为中点。`_Blackout` 从 0 到 1 淡出至纯黑，保留几何遮挡。光晕由最终机位的 HDR 和 Ho Glow 控制，使用 Ho 后处理时避免再叠加内置 Bloom。 |
| LED | `_LEDStrength`、`_Rows`、`_DotSize`、`_PixelSnap`、`_Phosphor` | 全屏纵向行数决定间距，列数由实体比例推算。灯珠大小为直径占间距的比例。RGB 荧光条独立控制。 |
| 灯管 | `_TubeStrength`、`_TubeCount`、`_TubeAxis` | 方向 0 横管、1 竖管，数量按与管垂直的方向计。 |
| CRT | `_ScanlineStrength`、`_Scanlines`、`_ScanSpeed`、`_Curvature`、`_Chroma`、`_Vignette` | 扫描速度以行/秒计，可反向。曲率只改变取图 UV，屏幕几何弯曲需由网格提供。边缘色差按源纹理像素计。 |
| 时间 | `_UseExternalTime`、`_ScreenTime` | 关闭时使用 Unity 时间。开启时以秒数决定滚动扫描线相位。 |

**弧形主屏的起点**可用 `Cover`、亮度 1.4、点阵强度 0.28、120 行、灯管强度 0.10、48 根横管。先用白色与肤色校准曝光，再逐项增加细节。纯净画面可把 LED、荧光条、灯管和扫描线强度均设为 0。

远景或斜视时，Shader 根据屏幕导数逐渐淡出无法分辨的灯珠、RGB 条纹、灯管谐波与扫描线。贴图采样的梯度取自连续 UV。输入本身存在高频文字或线条时，仍建议生成 mip 并检查实际输出分辨率下的运动画面。视频解码纹理通常没有 mip。

## 按时间录制

实时返送保留 `autoRenderCamera = true`。手动逐帧录制时，将其关闭，在角色和源机位的位置更新完成后、主机位渲染之前调用以下代码。须处于 Play，且位于渲染回调之外。

```csharp
using HoShader.EffectURP;
using UnityEngine;

static bool RenderFeed(HoStageScreen screen, Camera source, double seconds)
{
    screen.input = HoStageScreen.InputMode.CameraCopy;
    screen.sourceCamera = source;
    screen.autoRenderCamera = false;
    screen.SetTime(seconds);
    return screen.RenderCameraNow();
}
```

`SetTime` 启用外部时钟并刷新组件。`RenderCameraNow()` 返回是否成功提交 URP 单机位渲染请求。外部时间只影响扫描线和自有视频，机位运动、场景动画、借用的播放器及程序纹样需由各自控制器推进到同一时刻。

独立 `VideoClip` 的定位是异步操作。下面为协程片段，在目标帧就绪后再采集画面。连续拖动时间时，组件等待当前请求完成再处理最新时间。推荐固定帧率素材。

```csharp
using System.Collections;
using HoShader.EffectURP;
using UnityEngine;

static IEnumerator SeekFeed(HoStageScreen screen, double seconds)
{
    screen.SetTime(seconds);
    double deadline = Time.realtimeSinceStartupAsDouble + 5.0;
    while (!screen.VideoFrameReady)
    {
        if (Time.realtimeSinceStartupAsDouble >= deadline)
            throw new System.TimeoutException(screen.Status);
        yield return null;
    }
    // 此时再执行本帧采集。
}
```

目标帧向下取整，循环时按总帧数取余，非循环时停在末帧。若解码器不支持精确定位，检查 `Status` 和源视频帧率。恢复实时播放时将 `externalTime` 设为 `false` 后调用 `Refresh()`。组件常规刷新在 `LateUpdate` 进行，脚本改字段后可主动调用 `Refresh()` 立即生效。

## 生命周期

- 组件不会改写共享材质、借用的机位、播放器或输入纹理。它在指定槽位使用 `MaterialPropertyBlock`，接管时保留原槽位属性块，原槽为空时复制 Renderer 级属性。禁用、替换目标或退回无覆盖的材质模式时恢复原槽内容。每个材质槽请只安排一个属性块写入者，避免覆盖动画或其他组件的实时修改。
- 节目回授会在切换输入、停用组件、失去有效材质槽时释放当前订阅。源机位已被销毁时，下一次刷新也会释放订阅。内置捕获使用 Unity 的 `CameraCaptureBridge`，建议销毁机位前先停用相关屏幕或切源并调用 `Refresh()`，让 Unity 在机位仍有效时注销回调。
- 自建资源归当前组件所有。禁用、切换来源或销毁组件时会清理相关机位、RT 和播放器。需要长时间持有画面时，请复制到独立 RT。
- 排查黑屏时按顺序检查材质槽、输入状态、显示面层、剔除遮罩、UV 和熄屏值。返送画面黑边优先核对实体与片源比例。

Unity 参考文档见 [Camera.CopyFrom](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Camera.CopyFrom.html)、[Renderer.SetPropertyBlock](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Renderer.SetPropertyBlock.html)、[VideoPlayer.texture](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Video.VideoPlayer-texture.html) 和 [VideoPlayer.seekCompleted](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Video.VideoPlayer-seekCompleted.html)。

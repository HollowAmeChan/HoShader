# 按时间控制 Ho 后处理

[图层与遮罩](Post.md) · [效果目录](Effects.md) · [滤镜参数速查](PostFilterFields.md) · [时间表格式](HoPostTimeline.schema.json) · [相机切镜与输出](Output.md)

一份脚本时间表驱动已有的 Ho 后处理图层。相机、录制程序、音频播放头或 PlayableDirector 都能提供时间。无需安装 Timeline 包或搭建轨道编辑器。先在 Renderer 挂载 Ho 后处理，再在生效的 Volume 里打开「启用图层」，启用所需图层。脚本不能打开这些开关。

## 用 HoUnityTools 自动跟随

使用 [HoUnityTools 演出组件](https://github.com/HollowAmeChan/HoUnityTools/blob/master/Documentation~/playback.md) 时，`com.hoshader.urp-extension` 的 Unity 包版本需要为 `0.1.1` 或以上。对应组件由工具包提供。只使用下方脚本 API 时无需安装工具包。

1. 在输出相机上添加 `Ho Camera Playback`。VMD 演出指定主序列。独立相机可直接跟随本机的 VMD Camera Player 或 HoCamera。
2. 只想同步切镜时保留空表。需要逐参数动画时，选择提供实际列表的 Volume 和时间表 JSON。角色补光另选每个 Ho Character Lighting 及其灯光 JSON。每个相机、角色组合单独绑定。
3. 最终镜头由导演脚本接管时，每帧用 `OverrideShot` 告知连续或硬切。完全外部驱动时改用 `Submit`。同一台相机已有绑定时先释放，避免另一段脚本重复绑定。

## 接入已有相机

在 Unity 主线程调用。`source` 要取自实际提供列表的 Profile。若宿主已经实例化 `volume.profile`，请取实例上的组件。读取前无需复制 Profile，绑定过程不会改写资产。以下方法可放在现有的相机控制脚本里。

```csharp
using HoUrpExtension.PostProcessing;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class ShotLook : MonoBehaviour
{
    HoPostPlayback playback;

    public string Inventory(HoPostVolume source) => HoPostTimeline.Describe(source);

    public void StartShot(Camera output, HoPostVolume source, string json)
    {
        var plan = HoPostTimeline.Parse(json).Compile(source);
        playback = plan.Bind(output);
    }

    public void BeforeCamera(double seconds) => playback.Sample(seconds);
    public void BeforeCapture(int frame) => playback.SetFrame(frame);
    public void Reload(string json) => playback.Replace(HoPostTimeline.Parse(json));

    public void StopShot()
    {
        playback?.Dispose();
        playback = null;
    }

    void OnDisable() => StopShot();
}
```

1. 在选定 Profile 上执行 `Inventory`。结果是 JSON，包含 `layerId`、用途备注 `bindingKey`、当前类型、启用状态、参数、单位类型、范围和初值。可按[滤镜参数速查](PostFilterFields.md)查字段，再用当前清单核对通道和有效范围。先检查 `access`、`mask`、`history` 和 `clock`。清单只说明配置，实际相机输入仍以本帧 Render Graph 为准。
2. 用清单中的真实 ID 替换示例里的 `stage-id`。按 [时间表 Schema](HoPostTimeline.schema.json) 校验结构，再调用 `StartShot` 一次。预检通过后可复用 `HoPostPlan` 分别绑定多台相机。每台相机只能有一个有效绑定。换相机或换源 Profile 前先 `StopShot`。
3. 每次提交相机前调用 `BeforeCamera` 或 `BeforeCapture`。可直接传入 `director.time`，也可按整数帧逐张出片。在相机开始绘制以后改时间只影响下次提交。开始绑定时位于第 0 帧，时间停留在最后一次采样处，负时间归零。
4. 同一源上替换时间表用 `Reload`，保留当前秒数。解析、类型或范围失败会抛出异常，旧表继续生效。停用时释放绑定，后续画面读取原列表及 Unity 时间。需要单独查值时可调用 `plan.TryEvaluate(frame, layerId, field, out Vector4 value)`。返回 `false` 表示未编排此字段或目标已失效，返回值不代表相机已执行绘制。

## 已有 PlayableDirector 时怎样接

演出已经使用 `PlayableDirector` 时，可在宿主脚本里用下例。它在目标相机每次开始绘制时读取演出秒数，自动跟随暂停、定位和倒跳。使用 Unity 内置的 Director 模块，无需给后处理包增加 Timeline 依赖。只有自己的录制时钟时，直接用上一节的 `BeforeCapture` 即可。

```csharp
using System;
using HoUrpExtension.PostProcessing;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Rendering;

public sealed class PostDirectorLink : IDisposable
{
    readonly PlayableDirector director;
    readonly Camera output;
    HoPostPlayback playback;

    public PostDirectorLink(PlayableDirector director, Camera output, HoPostPlan plan)
    {
        if (!director) throw new ArgumentNullException(nameof(director));
        this.director = director;
        this.output = output;
        playback = plan.Bind(output);
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    void BeforeCamera(ScriptableRenderContext context, Camera current)
    {
        if (!director || !output || playback == null || !playback.IsBound)
        {
            Dispose();
            return;
        }
        if (current == output) playback.Sample(director.time);
    }

    public void Dispose()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        playback?.Dispose();
        playback = null;
    }
}
```

宿主持有 `PostDirectorLink`，开始镜头时执行 `link = new PostDirectorLink(director, output, HoPostTimeline.Parse(json).Compile(source))`。停止演出、禁用宿主或切换 Profile 时执行 `link?.Dispose()` 并清空引用。切镜另按下文通知相机历史。同一台相机只选一个绑定，不要同时调用 `StartShot`。示例不主动播放、暂停或写入 Director，也不占用其他相机。

手动定位时先设置 `director.time`，再执行 `director.Evaluate()` 让本次动作和相机就位，最后提交相机渲染。逐帧出片时用 `director.time = frame * (double)fpsDen / fpsNum`，避免整数除法。若宿主已经在相机回调中更新时间，把采样直接放到宿主完成定位之后，避免两个回调的执行顺序影响画面。

## 两条轨道的一次转场

同一份调色层在第 60 到 120 帧从 0 档曝光过渡到加一档。第 90 帧的曝光值由两段各贡献一半。后半段只移动软光 A 的位置，颜色、半径和软光 B 保持 Profile 中的设置。先在图层里把软光 A 的中心强度调到正值。连续片段的 ID 在所属轨道内唯一。

```json
{
  "version": 1,
  "fpsNum": 30,
  "fpsDen": 1,
  "tracks": [
    {
      "id": "stage.exposure",
      "layerId": "stage-id",
      "effect": "StageGrade",
      "field": "exposureEV",
      "clips": [
        { "id": "verse", "start": 0, "end": 120, "fadeOut": 60, "value": [0] },
        { "id": "chorus", "start": 60, "end": 210, "fadeIn": 60, "fadeOut": 30, "value": [1] }
      ]
    },
    {
      "id": "stage.left",
      "layerId": "stage-id",
      "effect": "StageGrade",
      "field": "lightACenter",
      "priority": 20,
      "order": 1,
      "clips": [
        { "id": "pan", "start": 90, "end": 210, "fadeIn": 10, "fadeOut": 30,
          "weight": 1, "smooth": true, "value": [0.2, 0.7], "to": [0.65, 0.6] }
      ]
    }
  ]
}
```

## 在不同舞台复用同一张表

假设两座舞台都有镜头辉光，其中一座还多挂了一层灯饰柔光。分别展开要控制的图层，在「用途备注」里填自己的文字。两座舞台可以把用于镜头的那一层都写成「镜头辉光」。文字随项目定，允许中文、空格和标点，可留空。包内没有用途词表，也不会按类型、图层名或排列顺序自动挑一层。

1. 在每座舞台的实际 Volume 上导出清单。每条后处理轨道从 `layerId` 和 `bindingKey` 中选一个。前者指向具体图层，后者引用该列表的一条备注。备注去掉首尾空白后精确比较，区分大小写。
2. 直接用同一份 JSON 对各自的 `HoPostVolume` 调用 `Compile`。编译时把备注解析为本地 ID，之后移动图层或改备注不会让播放中的轨道换目标。想换目标时重新编译。重置参数保留备注，复制整个 Profile 也保留，单独复制图层或从预设添加时留空。
3. 指定 `optional: true` 只允许目标缺失，例如没有灯饰柔光的舞台。用 `plan.SkippedTrackIds` 查看跳过的轨道。全部缺失时不会接管相机的后处理时钟。普通备注可以重复，但被轨道引用的备注必须唯一，关闭的层也参与查重。遇到歧义、类型不符、不可写字段或错误片段，编译失败。关闭的层依旧关闭。
4. 用 [5 秒样例](PostStageCue.example.json) 试拍。需要发光层「镜头辉光」、渐变层「上下渐变」和深度雾层「远景雾」。另一层发光「灯饰柔光」可省略。这些文字只属于本例。第 36 帧仅让镜头辉光乘 1.2，第 90 帧叠加重拍，第 114 帧灯饰柔光可单独响应，第 138 帧开始恢复底值。

旧表继续用第 1 版。使用备注、可选轨道或运算符时写 `"version": 2`，让旧播放器拒绝新表，避免把倍率当作绝对值。导出清单的格式号仍为 1。角色受光表沿用角色自己的灯光 ID，不从后处理图层找灯。

### 设置绝对值或相对变化

运算符写在片段的 `op` 上。以图层强度 0.4 为例，满权重时有以下结果。

| 运算 | 片段写法 | 得到的强度 |
|---|---|---|
| 指定值 | `"op": "set", "value": [0.6]` | 0.6 |
| 增加 | `"op": "add", "value": [0.1]` | 0.5 |
| 减少 | `"op": "subtract", "value": [0.1]` | 0.3 |
| 倍乘 | `"op": "multiply", "value": [1.5]` | 0.6 |

- 省略 `op` 时使用 `set`。离散参数只能指定值。相对运算同样支持 `to`、`smooth`、淡入和淡出。颜色与向量按分量运算，保持原数组长度。角度的绝对目标走短弧，相对变化先插值偏移量或倍率，再将结果环绕到角度范围。
- 每帧从当前源参数重算，不累积上一帧的结果。相对数值可以超出参数自身的范围，例如强度可以乘 1.5。每段先计算目标并限制在合法范围，再按权重混合。
- 同一优先级的片段读取同一输入，求目标的加权平均。要先乘再加，把倍率轨放在 `priority: 0`，增量轨放在 `priority: 1`。强度 0.4 乘 1.5 后再加 0.2，得到 0.8。高优先级片段结束后，若倍率仍生效，结果回到 0.6。

## 三层转场样例

[三秒转场](PostFilterFields.md#三秒转场)使用[这份 JSON](PostFilterCue.example.json)。前两层改变颜色和光晕位置，最后一层控制黑边。示例包括短弧角度、双分量位置、显示空间颜色和整数切换。

## 四层屏幕效果样例

[StageScreen.example.json](StageScreen.example.json) 是一个 30 帧每秒的短镜头。第 30 至 59 帧，青色发光扫描线、光晕、三向色差和分块错位一起出现。第 60 帧恢复到原列表的值。适合测试脚本播放、逐张出片和倒序重取。

| 顺序 | 图层与模式 | 时间表中待替换的 ID |
|---|---|---|
| 1 | VHS → 独立发光扫描线 | `scan-id` |
| 2 | 发光 → 正常 | `glow-id` |
| 3 | RGB 分离 → 三向色差 | `split-id` |
| 4 | 故障艺术 → RGB 块噪声 | `noise-id` |

在测试 Profile 上用新建图层的默认值，保持各层开关已打开，先把这四层的**图层强度**设为 0。发光里的独立「强度」保留默认值。表内每个 ID 替换为清单中对应的真实 `layerId`。同类图层有多个时明确选择一个，切勿只按显示名匹配。时间表只改指定字段，颜色、连续强度和离散种子可以同帧出现。

脚本可把样例解析到内存再绑定。下面的方法接收四层的实际 ID。调用前仍需确认它们所在的 Profile、顺序、启用状态和模式。编译器会检查图层 ID 和效果类型，无法替调用方判断该选哪一层。

```csharp
public static HoPostPlan ScreenPlan(string json, HoPostVolume source,
    string scan, string glow, string split, string noise)
{
    var timeline = HoPostTimeline.Parse(json);
    foreach (var track in timeline.tracks)
        track.layerId = track.layerId switch
        {
            "scan-id" => scan, "glow-id" => glow,
            "split-id" => split, "noise-id" => noise,
            _ => throw new System.FormatException(track.layerId)
        };
    return timeline.Compile(source);
}
```

同一秒重复采样时使用相同参数和时钟。图层次序、相机上游、画幅、历史和素材仍会影响结果。样例只组合现有图层，未声明与某款游戏的合成顺序或像素一致。

## 按角色调灯

[角色受光](FrameData.md#角色受光)和普通图层可以使用同一个播放头。两者各自绑定时间表。角色灯表支持原有绝对值片段和第 2 版的相对运算，沿用相同的重叠规则。每个「相机、角色」组合分别绑定一次，脚本不会改变预设、Transform、角色组件或 Volume 开关。

```csharp
using HoUrpExtension.CharacterSpecialization;
using HoUrpExtension.PostProcessing;

// actor 来自角色根节点。初始化时导出清单，生成脚本后绑定一次。
string inventory = HoCharacterLightingPlayback.Describe(actor);
var lights = HoCharacterLightingPlayback.Bind(camera, actor, HoPostTimeline.Parse(json));

// 每次送出该相机之前，按秒数或帧号取样。
lights.Sample(director.time);
// 逐帧出片时也可以调用 lights.SetFrame(frame);

// 镜头结束或宿主停用时释放。
lights.Dispose();
```

`effect` 写 `CharacterLight`。`layerId` 填 `key` 或该角色某盏补光的 ID。检查器可复制 ID，代码可用 `actor.AddFill("bounce")` 指定，之后用 `actor.FindLight("bounce")` 取得这盏灯。名称和排列顺序不参与匹配。角色灯表独立于 Ho Post 绑定，无需为它新建普通后处理图层。下例在 1 秒内逐渐增加主光强度，30 帧处回到组件值。

```json
{
  "version": 1, "fpsNum": 30, "fpsDen": 1,
  "tracks": [
    { "id": "key-up", "layerId": "key", "effect": "CharacterLight", "field": "intensity",
      "clips": [{ "id": "rise", "start": 0, "end": 30, "value": [0.05], "to": [0.35] }] }
  ]
}
```

- `intensity` 范围 0 到 64，`colorLinear` 接收三个线性分量，每项 0 到 64，`normalInfluence` 范围 0 到 1。已停用的灯保持关闭，强度为 0 的已启用灯可以被轨道提亮。
- 方向来源留空时还可写 `azimuth`（水平 −180° 至 180°，取短弧）和 `elevation`（仰角 −90° 至 90°）。指定 Transform 后由它决定方向，绑定时拒绝角度轨道。临时换成 Transform 也会暂停原有角度轨道。
- 需要平面渐变或 MatCap 时，普通后处理中的 `PostLighting` 可以复制多层，用各自的 ID 调 `brightness`、`opacity`、`normalInfluence`、`litColor`、`unlitColor`、`shadowAmount` 等。其余参数按直线、中心或 MatCap 模式查看清单。该滤镜沿用原有混合和暗部压低逻辑，不能控制前发投影。

## 如何读值

- `fpsNum / fpsDen` 表达表内帧率，例如 `30000 / 1001`。片段生效区间为 `[start, end)`。起点含在内，终点回到下一片段或底值。`to` 表示结束边界上的目标，按整段时长插值。要在某帧固定落到目标值，让下一段从该帧开始保持目标。
- `value` 始终是数组。标量和开关用一个数，`Pair` 用两个，`LinearRgb`、`Srgb`、`Position` 和矩阵行 `Coefficients` 用三个。`Srgb` 用于渐变的起点和终点颜色，按显示空间数值混合。线性 RGB 使用当前着色器工作空间，数值可以超过 1 的字段以清单的上限为准。标为 `Degrees` 的角度沿最短方向变化。`Step` 必须是整数，不允许渐变目标。`smooth` 同时平滑渐变和淡入淡出，默认线性。
- 淡入、淡出单位是帧，两者之和不能超过片段长度。每段权重是淡入、淡出中较小的系数乘 `weight`，未填时为 1，显式 0 保持零。每个字段从当前 Profile 值独立开始。同优先级按各段权重取平均，合计小于 1 时由下级补足。优先级从低到高依次混入。调亮曝光不会重置前一轨写入的颜色。
- 离散字段在本级总权重达到 0.5 时选权重最大的片段。同权依次选 `order` 较大、轨道 ID 较大、片段 ID 较大的项，字符串按序号比较。`priority` 和 `order` 都默认为 0。实际绘制顺序始终取自 Volume 列表。时间表的数组顺序不改图层顺序。
- 相同类型可以重复，绑定使用 `layerId`，重命名或移动图层不影响绑定。编辑器重置保留 ID，新复制的图层获得新 ID。删除、重复、替换类型、切换通道或改用自定义材质会让不再匹配的绑定跳过。另一个 Volume 接管列表期间不应用这份时间表。改动类型、通道或列表来源后请重新导出清单并编译。
- 50 种内置普通滤镜都支持 `intensity` 和[各自的专用参数](PostFilterFields.md)。原本已启用且强度为零的层可以被动画拉起。RTDI、RTGI、两个自定义材质入口和自定义覆盖保持只读。内置的软光、暗角、景深、星芒等高级模式先在图层里选择，再驱动该模式消费的参数。不要用时间表更改渲染阶段、材质、深度来源、遮罩身份或图层开关。

## 给脚本生成器的提示

- 清单按当前显示顺序列出所有层。`enabled` 与 `overridesLayers` 描述这份 Volume，图层自己的 `enabled` 独立保存。`access` 为 `fields` 时可写清单里的参数。`lighting` 和 `readOnly` 不接受时间轨道。`passIndex` 是生成清单时使用的着色器通道。
- `mask` 表示需要遮罩输入。`maskPreview` 表示正在看遮罩调试。`clock` 表示使用相机时钟，`history` 提示需要前一姿态或历史画面。速度模糊的脸部保护单独读取身份，通用 `mask` 仍为假。开启后还要结合实际 Renderer、相机和选区检查。
- 每个字段的 `activeInMode` 描述导出时所选的模式和槽位状态。假如发光仍是正常模式，星芒角度可写但不会用于画面。目标跟焦中的 `focusDistance` 是备用值，目标可用时先看 `focusOffset`。暗角色散的开关、网点形状、光斑变焦的对焦模式等也能被时间表改变。图标槽位要先分配贴图。这个标志用于提醒，不会阻止保存轨道。
- `value` 是当前设置，可能保留旧 Profile 中未使用的默认值。绝对值用清单的 `min` 和 `max` 检查每个分量。相对运算限制的是计算后的目标。`tintLinear` 只写 RGB，留下原 Alpha。需要独立调 Alpha 时先查本层有没有 `tintAlpha`。`intensity` 指图层总强度，特效内部的发光增益等另有各自字段。
- 图层未启用、当前模式没用到参数、总强度始终为 0、遮罩预览或没有相应选区，都可能导致合法的时间表看不出变化。检查以上条件后，再检查是否有另一份 Volume 接管列表。
- 一个 Profile 能同时供多台相机使用，绑定和播放位置按相机隔离。主线程先读取源 Volume。安装包内不保存场次、相机或演出的文件路径。不要直接在共享 Profile 上逐帧改值。

## 速度模糊参数

对已启用的 [速度模糊](Post.md#速度模糊) 图层填写 `effect = "MotionBlur"`，按 `layerId` 指定目标。同一相机上重复图层各自取值，使用同一份管线运动。输出帧率与预览在图层上设置。

| 字段 | 单位与范围 | 用途 |
| --- | --- | --- |
| `shutterAngle` | 0 到 360 度 | 按曝光时长线性插值。从 0 到 360 的中点是 180 |
| `sampleCount` | 整数 2 到 32 | 阶跃切换，不能填小数或用 `to` 连续扫过 |
| `maxLengthPx`、`minMotionPx` | 0 到 64、0 到 4 像素 | 限制整段位移和忽略微动 |
| `faceProtection` | 0 到 1 | 0 保留真实运动，1 保护已登记的脸和眼睛 |
| `depthTolerance` | 0.001 到 0.2 | 前后景相对深度容差 |
| `intensity` | 0 到 1 | 混合整层结果 |

用 `SetFrame(n)` 或 `Sample(seconds)` 在渲染前提交与动画同一时刻的姿态。绑定时间表只保证该帧参数可定位。运动取决于上一次实际渲染的姿态，连续两次改时间而不渲染无法产生速度。同一 Unity 帧内改到不同时间会跳过当前模糊。长距离跳转会主动放弃上一姿态，短跳、换机位或更换动作也应显式调用 `HoCameraHistory.Cut(camera)`。

## 时间、切镜和出片

- 绑定后，同一列表里的内置湍流置换、视频游戏、胶片、故障艺术、颗粒、粒子、天空神光、集中线、电视、VHS 和天气都使用这台相机的秒数，RGB 分离的三向模式也使用它。即使时间表只写了其中一层，其余这些动态效果仍按同一时钟播放。另一台相机和未绑定的列表继续使用各自的时间。
- 变更帧率层按 `floor(秒数 × 目标帧率)` 分段。首次进入该段时保存当次渲染的上游画面。倒跳、切镜、替换时间表和解除绑定都会重新取得画面。精确跳到停格中间时，先渲染该段第一张真实源帧，再渲染目标帧。多段历史叠加时从镜头起点顺放最稳妥。场景动画、光照和其他时域效果由各自宿主处理。
- 真正切换镜头时，宿主按[相机切镜说明](Output.md)调用 `HoCameraHistory.Cut(camera)`。单纯预览某个参数无需重置整台相机的历史。播放脚本不会开启光追、改动其它 Feature 或写入共享 Volume。

## 校验和失败处理

[编译器](../Runtime/Post/Animation/HoPostTimeline.cs) 检查版本、帧率、图层 ID 或备注、类型、参数名、运算符、数组维度、值域、重复 ID 与时段。未知参数会失败。Unity 的 `JsonUtility` 会忽略未知 JSON 属性，且无法可靠区分重复键。脚本生成的文件先用上面的 Schema 和导出清单做严格检查。仓库另含离线校验工具，运行方法见仓库开发计划。Unity 运行时不依赖 Python。清单和时间表可以保存到调用方自己的目录，不要写到安装包内。

# 用 JSON 编排演出

[演出手册](../../Documentation~/index.md) · [编排字段与校验](../../Documentation~/Cues.md) · [照明和节目画面](../../Documentation~/Rendering.md)

## 直接摆放器材

在 Package Manager 的 HoLive 包中导入 **Programmed performance**，把 [Equipment Stage.prefab](Equipment%20Stage.prefab) 拖到舞台地面。麦架底座为原点，观众在 +Z 方向。以原点为中心预留约 10 m × 6 m 的台面，吊梁中心高 3.72 m。台板、顶部吊点、幕布、相机和大气效果由宿主提供。

摆入场景时 18 只灯均为中性白。播放样例后切换到淡紫、玫瑰粉和白光。后排四只装饰灯在 **Ho Kit Example** 上调 Accent A 和 Accent B。其余 14 只灯在 `KitLighting.json` 内分别编排。已经导入到 Assets 的样例是项目副本，包更新后仍保留原来的设置。

这个样例引用了六套组合、两个乐器音箱、一只航空箱、两块灯板和两根光管。展开即可移动或替换单件。进入 Play 后，`HoKitExample` 按地址绑定 [KitLighting.json](KitLighting.json) 的 14 台灯，单独驱动后排 `wall/01`、`wall/02`、`tube/01`、`tube/02` 的分色。将后排灯写进编排后，样例会把这些地址交给编排控制。演示的前 8 秒是 240 帧，之后维持各通道最后一键的节拍运动。

- 外部驱动时，关闭 **Ho Kit Example** 上的 Auto Play，调用 `example.Sample(frame / 30.0)`。保留 HoLiveRig 上的 Cues 为空，Auto Play 关闭。
- 只取静态布局时，禁用 **Ho Kit Example**，或单独拖入 [Kits](../../Runtime/Stock/Prefabs/Kits) 里的预制件。移除带地址的灯前，先停用示例或同步改编排。
- 各组合使用独立前缀。要在同一场地放多套样例，可以保留各自的驱动和寻址根。若共用一个根和编排，需同步改地址和 JSON。

## 从空场景生成灯具和观众

导入样例后，在已配置 URP 的场景内把 `HoLiveExample` 加到空物体。将包内 `Runtime/Stock/Fixtures.asset` 和样例 `Performance.json` 拖到对应字段。指定 `artist` 可跟随演员，否则跟随父物体。相机、布景和灯光渲染选项沿用宿主。进入播放后生成 6 台摇头灯和 1 个应援区。

关闭 `autoPlay`，从外部在示例 Start 结束后调用 `example.Rig.SetFrame(112)` 或 `example.Rig.Sample(seconds)`。自有场景可直接创建 `HoLiveRig`，给 `groups` 和 `library` 赋值，再 `Load(json)`。`Load` 不写入文件，也不会把一份验证失败的编排替换到当前绑定中。接入持续播放时若要从头开始，请调用 `SetFrame(0)`。

## 按地址生成编排

[ByAddress.json](ByAddress.json) 可以在样例的 `Start` 完成后用于 `example.Rig.LoadByAddress(json, example.transform, performer)`，其中 `performer` 是要跟随的 Transform。也可以直接在样例 `Start` 末尾把 `Rig.Load(performance.text)` 更换为 `Rig.LoadByAddress(performance.text, transform, artist ? artist : transform)` 并指定这份文件。它只接管最外侧两盏灯和一个观众区。按地址重载不会改写预设的 `groups` 和 `stageSpace`。

- 对于手动分组模式，仅使用 `group` 和 `keys`，调用 `Load`。按地址模式下，每个通道还要提供非空的 `fixtures` 或 `audience` 数组，元素为各自的 `address` 字符串。地址必须与清单逐字匹配。`keys` 中同名的 `audience` 则是观众亮度数值。
- `JsonUtility.ToJson(HoLiveInventory.Capture(root), true)` 可以生成一份场馆清单。将 `output=Lens` 的设备用于镜面发光，`Surface` 另有物表光，`Volume` 再提供空气光束。`cells` 表示该型号参与编排的灯珠数。
- 生成器先用包根目录 [Documentation~/HoLiveCue.schema.json](../../Documentation~/HoLiveCue.schema.json) 做格式验证。它采用 JSON Schema 2020-12，限定大小写与六位十六进制颜色，拦截未知字段。Unity 内置 JsonUtility 会忽略未知字段。递增、渐变跨度、重叠分配、目标和图案可用性在实际绑定时检查。失败时捕获异常并保留上次有效编排。
- 每一帧由一个时钟控制，现场演出脚本对 `rig.Controls(device)` 为真的灯具和观众区跳过自己的采样，再用同一个绝对时钟驱动 rig。若源时间轴和编排的 fps 不同，请用 `Sample(seconds)`。

## 三组灯的联动样例

[KitLighting.json](KitLighting.json) 驱动 [三套库存组合](../../Documentation~/Equipment.md) 中的 14 盏灯。新建空物体作为 `stageRoot`，按下表放入组合。以下位置为相对父物体的局部坐标，单位米。保持默认旋转，观众方向为 +Z。

|嵌套预制件|局部位置|地址前缀|
|---|---|---|
|Beam Bridge|(0, 3.72, −1.55)|bridge/|
|Four PAR Stand|(−2.98, 0, −1.55)|stand/|
|Deck Edge|(0, 0, 2.04)|edge/|

下面的 `cue` 是导入的 KitLighting.json 文本资源，`library` 指向 Fixtures.asset。让 `HoLiveRig` 的 Cues 字段保持空白，按地址脚本负责绑定。默认 120 BPM、每秒 30 帧，前 8 秒可采样第 0 至 239 帧。

```csharp
var rig = stageRoot.gameObject.AddComponent<HoLive.Control.HoLiveRig>();
rig.library = library;
rig.LoadByAddress(cue.text, stageRoot);
rig.SetFrame(0);
rig.autoPlay = true;
```

吊桥两端由交叉扫光切到扇形扫光，中间扩散窗和台口做分色移位。脚灯和双排灯只用发光面，十台灯输出空气光。需要在宿主启用 Ho Volume Light，并让灯光区域覆盖有密度的 Ho Atmosphere Region。示例不修改场馆的 Renderer、曝光或后处理。

## 数据约定

- 版本 1，帧号从 0 开始。`fps` 和 `bpm` 为正数。`beatZero` 是第一个拍点的秒数，支持负值。
- 手动绑定时 `channel.group` 对应 `HoGroup.id`。按地址绑定时它是唯一的通道名称，设备由 `fixtures` 和 `audience` 数组决定。一个组可以同时绑定多盏灯和多个应援区。灯序决定从主色到副色及追逐的方向。同一对象只允许由一个通道控制。
- 每个通道必须有第 0 帧关键帧。`frame` 严格递增。`fade` 从当前关键帧开始向新状态平滑过渡指定帧数，不能覆盖下一键。首键无过渡。每键完整采样，省略字段回到 [HoKey 声明的默认值](../../Runtime/Control/HoCueSheet.cs)。
- `primary`、`secondary` 为 HTML 色值，解析后转线性。`intensity` 为总强度。`period` 单位是拍，`phase` 和 `stagger` 是周期份额。`pulse`、`chase` 取 0 到 1。
- `aim` 支持 Fixed、Crossing、Fan、Parallel、Orbit、Audience、Follow。前六种目标由舞台局部米制 `center`、`radius`、`spread` 控制。Follow 需绑定 `follow`，偏移量按舞台朝向叠加。方向目标在过渡期间插值。
- `surface`、`air`、`lens` 依次控制 Unity 灯功率、体积倍率、镜片亮度。`angle` 为角度，`inner` 为内锥占比。`gobo` 取 −1 关闭，0、1、2、3 对应横纹、扇形、点阵、光环。`roll` 为角度，`spin` 为每拍度数。图案和稳定开关从新键的首帧生效。
- `cellMask` 为亮灯位图，默认 −1 全亮。`cellAlt` 选择使用 `cellColor` 的灯珠，默认 0。位图采用十进制整数，最多 25 位有效，最大值 33554431，低位开始计数，每盏灯只读自身灯珠数的位。`cellStep` 是每拍移位颗数，支持负值。按绝对拍数乘速度向零取整，再循环移位。`cellMix` 为 0 到 1，默认 1。图案在新键首帧切换，整灯的强度和主色仍按原规则过渡。示例第 90 帧起，副色分配给连续三颗灯珠并逆向轮换。
- `call` 取 Still、Sway、Pump、Wave、Jump。`audience` 控制光棒增益。`motion` 从 0 到 2，`sync` 和 `alternate` 从 0 到 1。`seatWave` 和 `rowWave` 分别控制横向和纵向相位差。动作模式和节拍从新键首帧生效。

样例在帧 0、90、210 更换灯光与观众状态。灯组和观众组可独立改写。需要从另一脚本接管编排时，将 `autoPlay` 设为 false，确保每帧只有一个时钟写入。

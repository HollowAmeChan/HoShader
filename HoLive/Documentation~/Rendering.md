# 照明、应援区和节目画面

[HoLive 手册](index.md) · [灯具与逐格编排](Fixtures.md) · [编排字段](Cues.md) · [HoUrpExtension 相机输出](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Documentation~/Output.md)

同一演出时刻可以驱动灯光、观众和屏幕。灯具与观众通过 `Apply` 更新场景状态，节目画面由源机位实际完成的渲染更新。`SetFrame` 只定位编排涉及的灯和应援区，歌手姿态、视频进度与主相机需由宿主同步。

## 单灯输出

[HoFixtureLibrary.Create](../Runtime/Fixtures/HoFixtureLibrary.cs) 按 `HoFixtureOutput` 决定是否实例化 Light 和体积灯。运行时 [HoFixture](../Runtime/Fixtures/HoFixture.cs) 只驱动已有组件。

| 输出档 | 组件与参数 | 观察点 |
| --- | --- | --- |
| `Lens` | `lensPower` 驱动 Stage Marquee 镜面发光，`PaintLens` 可只改灯面 | 画面有亮点，光晕还需曝光与 Bloom。灯格位图不产生独立光源 |
| `Surface` | 额外建立 Spot Light。`lightPower > 0.0001` 时启用，`angle` 控制外角，`core` 控制内角比例 | 光斑落在接收面。检查 Light 范围、图层、逐像素附加光和目标材质 |
| `Volume` | 再增加 `HoVolumeLightSource`。底层灯开启且 `beamPower > 0.0001` 时启用 | 空气光束取决于可见介质。`airAngle = 0` 跟随灯角，正值可独立控制光束角度 |

- **默认值有三套。** `HoFixtureState.Default` 为白色，`lightPower / beamPower / lensPower` 为 38 / 340 / 4，外角 9°。库存单灯的 `initial` 会按型号覆盖参数，灯面增益 1.12。JSON 未填字段则按 [HoKey 默认值](Cues.md#灯光与运动字段) 求值。保留已有灯型调校时，从 `lamp.initial` 复制状态再修改。
- **空气光束。** 当前机位的 Renderer 与 Volume 需启用 **Ho Atmosphere** 和 **Ho VolumeLight**。所有已加载场景合计只能启用一个 [Ho Atmosphere Region](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Runtime/World/Atmosphere/Regions/HoAtmosphereRegionRegistry.cs)，覆盖光路且「介质密度」「体积光参与」均大于 0。`HoFixtureLibrary.Create` 生成的 `Volume` 灯默认 SD、48 步、光源柔化半径 0.56，Light 阴影关闭。部分型号初始空气增益为 0。
- **角色经过光束。** SD 保留相机深度，跳过灯光方向遮挡。需要角色在空气中投影时使用 HD、实时遮挡并启用 Light 阴影，检查灯与体积组件的阴影强度。
- **固定背景灯。** [烘焙筛选](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Editor/World/Spatial/HoVisibilityPlan.cs)会排除自身或任一父级带 HoLive 脚本的灯具与投影网格。暂停演出、停用脚本或固定灯具位置都不能解除此限制。需要[烘焙空气遮挡](https://github.com/HollowAmeChan/HoShader/blob/main/HoUrpExtension/Documentation~/Renderer.md#给固定背景灯烘焙空气遮挡)时，在独立层级使用普通点光源或聚光灯，手动添加 **Rendering → Ho Volume Light Source**。该组件默认 HD、实时、64 步、每面 512。
- **图案与熄灭。** `AimAt` 用世界目标，`Apply` 在瞄准后设置投影旋转和颜色。`Blackout()` 同时关闭三个输出。停用单灯组件且物体仍在播放层级时也会熄灯。重新启用会根据 `applyOnEnable` 应用初始值，下一次采样恢复编排。

## 新舞台的第一轮校光

先保存一份可重复采样的节目画面。记下相机、画幅、分辨率、时刻、切镜后经过的帧数、Renderer Data 和实际使用的 Volume。给新节目使用独立的 Profile。复用同一套 Renderer 时，先确认选灯范围和投射物层能同时服务原来的机位。

1. **看布景。** 保持相机和跟焦目标不动，单独隐藏表演者的绘制。检查贴图、烘焙、反射、地台接收阴影和屏幕黑位。再恢复表演者检查遮挡。改了投射物或接收者就单独记一组结果。
2. **只开一组灯。** 分别看镜片、落地光斑、空气束和投影。直接比较 `lightPower`、`beamPower` 和 `lensPower` 的数字没有意义。用相同编排重建旧节目时，先核对 [Create 和 CreateLegacy](Fixtures.md)。对比灯面开口、外角和光束功率，已有预制件与重新创建的灯要分开检查。
3. **分清空气和镜头。** 分别开关空气束、深度雾、局部雾和镜头光斑。只给指定灯做星芒时用[相机灯面星芒](CameraGlare.md)。绑定 Rig 却留空组名会选择全部组。全屏发光还会接收大屏、荧光棒和地板高光。两条路径需要叠加时，在全景、逆光和近景各看一次。
4. **最后检查镜头。** 先确定焦点和最大半径，再看高光边缘、泛光、曝光与调色。用小灯、近处遮挡物和明亮屏幕检查光斑。对比同一帧的后期前画面与节目输出，区分光源已过亮和镜头扩散过强。

保留一组便于返回的测试机位，至少包含正面全景、逆光、低机位地台和硬切。暂停重取、连续播放、跳回后再次播放要分开看。检查没有绑定演出的相机也能照常出图。

## 应援区

![应援区在 GPU 上按排与座位产生波浪](Wave.png)

[HoAudienceSection](../Runtime/Audience/HoAudienceSection.cs) 使用一份共享材质和每区一张生成网格。`HoAudienceLayout.Default` 为 16 列、6 排，间距 0.60 m、排深 0.81 m、抬升 0.26 m。首排中心为原点，面向局部 +Z，后排向 −Z 延伸。`radius` 为 0 时直排，正值用于弧形看台。

| 参数 | 规则 |
| --- | --- |
| `columns`、`rows` | 限制到 1–160 列、1–60 排，每区上限 **2400 个座位**，按布局总数检查，降低上座率不能绕过上限 |
| `aisleEvery`、`aisleWidth` | 默认每 8 列留 0.82 m 走道 |
| `occupancy`、`doubleSticks`、`seed` | 默认 0.935、0.31、311。生成后的实际人数与光棒数见 `People`、`Sticks` |
| `distant` | 远景简化。按视锥可剔除的范围拆分看台。地面、台阶和近景角色由场馆提供 |
| `surface` | 使用 `library.audience`。布局或材质改动时调用 `Rebuild`。普通姿态采样复用网格，禁用区块会释放生成网格 |

`HoAudienceSection.Create` 接父级、地址、局部位置、旋转、布局和材质。`HoAudienceState` 驱动 Still、Sway、Pump、Wave、Jump 以及双色、同步度和相位，不需要每帧重建模型。

### 可替换的观众外观

在 Project 里选择 **Create → HoLive → Audience Appearance**，把生成的 `HoAudienceAppearance` 资产拖到每个区的 `appearance`。空槽继续使用内置人形。源文件、模型和演出配色可以全部放在使用方工程。

| 配置 | 约定 |
| --- | --- |
| `body`、`distantBody` | 可读 Mesh，只有一个三角形子网格并带法线。正面朝局部 +Z，+Y 向上，原点是摇摆中心。远区由 `layout.distant` 选择简模，没有有效简模时使用近模。都不可用时区块告警并回退到人形 |
| `pivot`、`scale`、`rocking` | 以每个座位的地面中心为原点。高度、模型缩放和随节奏摇摆幅度可独立调整 |
| `stickSocket`、`gripLength` | 右侧握点按座位空间填写，左侧镜像 X。荧光棒独立生成，复用原有单双棒、颜色和动作 |
| `primary`、`secondary`、`secondaryFraction`、`brightness` | 两种身体色、第二种颜色的比例与整体亮度。网格顶点 RGB 是线性乘数，Alpha 为分区染色权重，0 可保留眼睛等原色。没有顶点色时默认白色且完全染色 |

```csharp
// 同一个资产可以给多个区使用。传 null 恢复默认外观。
section.SetAppearance(profile);
section.Apply(state, time);
```

首次创建时也可用 `HoAudienceSection.Create(parent, id, position, rotation, plan, material, layer, profile)`。运行时切换用 `SetAppearance`，修改同一外观资产或其网格后调用一次 `Rebuild()`。两者都会重置运动历史，适合在换场或硬切时执行。停用区块在下次启用时重建。

继续使用 `library.audience` 材质。每区合成单网格，复用相同布局和种子能保留座位、随机相位与持棒侧。色彩、深度、法线和运动矢量共享姿态。外观使用顶点色，不复制源模型的材质、纹理、骨骼或动画。内存与席数乘以单体顶点数成正比，建议使用简模并拆区。外观是场馆配置，节目数据仍只驱动应援状态。

## 运动历史和硬切

连续向前采样且间隔不超过 0.15 秒时，观众保留上次姿态、幅度、同步度和座位波形以计算运动矢量。倒序或跨越更长时间会重置历史。同一渲染帧重复提交相同样本可复用已有运动。暂停后首个绘制帧的机位共享原运动记录，下一帧清除观众自身的速度并保留相机运动。

相邻帧硬切时，观众姿态历史与相机的时域效果需分别处理。以下调用在主线程、绘制回调外执行。多机位共用一次状态采样，每个实际切换镜头的机位单独通知。

```csharp
foreach (var section in sections)
    section.ResetHistory();

HoUrpExtension.CameraOutput.HoCameraHistory.Cut(camera, clearOutput: false);
rig.Sample(seconds);
```

## 节目画幅和临时参数

**独立输出**　需要固定节目画幅时，在导演脚本中持有 `HoLiveProgramOutput`。在渲染前调用 `Present(program, display, material, width, height)`。两台相机均为 Base，节目机先绘制，显示机随后绘制。显示机应是专用空相机，裁剪层为 0，关掉后处理。用 `HoProgramFrame.shader` 创建材质并持有引用，或提供自己的显示材质。其第 0 个 Pass 读取 `_Program`，用 `_Framing.xy` 居中适配显示目标。画幅辅助器持有传感器纹理和显示机的启用状态，节目机已有其他输出时会让出控制。退出或停用时 `Dispose()`。请同时核对 `Image` 和最终显示，确认 `Presentations` 随显示机绘制增加。该路径不要求任何光斑或灯光 Feature。

**图集**　`HoFlareAtlas` 把 `HoFlareProfile` 的图块投影到传感器，`Append` 返回本次写入的候选四边形数。灯头和独立镜头轨分别追加，可单独归零。图集 UV、逐灯换槽、时间和强度由节目提供。深度遮挡在后续绘制发生，候选数和最终可见数量可能不同。接入点见 HoUrpExtension 包内 `Documentation~/LightOptics.md` 的「逐相机提交光束、图集与粒子」。

**临时调光**　用 `HoLiveVolumeLease` 的 `Bind(volume)` 取得工作副本，先检查该对象是否已有演出驱动。按效果和唯一用途备注识别可写层，手动轨不写，重名跳过并报告。停止驱动时调用 `Dispose()`，恢复先前已有的实例，保留外部后来安装的实例。需要制作长期预设时另存目标参数，避免直接保存运行时副本、临时 LUT 或其他人的新增层。

## 节目回授

**HoShader → Effect URP → Stage Screen** 的 **节目回授 / Program Capture** 模式可订阅 Game 的单视图 Base 机位。屏幕的 `sourceCamera`、`width`、`height` 决定订阅。`HoLiveProgramFeed.Install` 在场景加载前注册工厂，尊重项目已设置的 `HoStageScreen.ProgramFeedFactory`。

- 默认适配器使用 `HoCameraOutput.Acquire` 的 `Program` 阶段。同一相机、尺寸、阶段共享输出。不同分辨率分别分配。源相机须真正参与渲染，订阅本身不会启动相机。
- `ProgramFrameReady` 判断画面可用性。`ProgramCaptureCount` 表示已提交的 GPU 复制次数，等待新帧要对比计数。首次复制前为黑场，此后读最近一次画面。不要将共享纹理指定为源相机自己的目标纹理。
- 默认切镜保留上次节目画面。`Cut(camera, clearOutput: true)` 清空该机位所有共享输出并重置计数。仅清屏用 `HoCameraOutput.Clear(camera)`。手动获取的每份订阅单独 `Dispose()`，最后一份释放才回收共享纹理。
- `HoStageScreen` 的外部时钟控制扫描线和自有视频片段。节目源相机和借用的 Video Player 有各自的时钟。检查回授延迟时同时对照相机刷新、屏幕状态与采样时刻。

[回授适配器源码](../Runtime/Output/HoLiveProgramFeed.cs) · [Stage Screen 组件](https://github.com/HollowAmeChan/HoShader/blob/main/Effect_URP/Runtime/HoStageScreen.cs)

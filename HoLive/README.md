# HoLive

给 Unity 演唱会用的可编程灯具、吊装结构和应援区。入口是 `HoFixture.Apply`、`HoAudienceSection.Apply` 和 `HoLiveRig.SetFrame`。用固定秒数或指定帧采样，可由离线渲染、AI 生成的 JSON 或项目自有的演出脚本驱动。全部器材与材质在包内，独立于歌手、场馆、音乐和机位表。

![Unity 实机渲染的灯具、音箱与舞台器材](Documentation~/equipment.png)

[灯具](Runtime/Stock/Prefabs) 有 21 种落地与吊装灯型。[Props](Runtime/Stock/Prefabs/Props) 有 15 件音响、支撑和场务道具。[Kits](Runtime/Stock/Prefabs/Kits) 有 6 套可拆开的嵌套组合。通过 [器材与摆放说明](Documentation~/Equipment.md) 查找原点、面向、拼接尺寸和灯光编排样例。

## 接入 Ho 渲

使用 Unity 6000.3、HoURP 17.3、Render Graph、线性颜色和 DX12。HoLive 是 HoShader 下的独立 UPM 包，保留 `com.hollow.holive` 包名。先配置 HoURP 和 Config，再从同一份 HoShader 源码加载 HoUrpExtension、Effect URP、Environment URP 和 HoLive。每个目录都可以直接在 Package Manager 选择 `package.json`。

本地工程的 `Packages/manifest.json` 中，以下依赖直接指向源码目录。按本机位置调整盘符和仓库路径。

```json
{
  "com.unity.render-pipelines.universal": "file:D:/Unity_Fork/HoUrp17.3.0",
  "com.unity.render-pipelines.universal-config": "file:D:/Unity_Fork/HoUrpConfig17.0.3",
  "com.hoshader.urp-extension": "file:D:/Unity_Fork/HoShader/HoUrpExtension",
  "com.hoshader.effect-urp": "file:D:/Unity_Fork/HoShader/Effect_URP",
  "com.hoshader.environment-urp": "file:D:/Unity_Fork/HoShader/Environment_URP",
  "com.hollow.holive": "file:D:/Unity_Fork/HoShader/HoLive"
}
```

使用安装包时，在 [HoShader 发布页](https://github.com/HollowAmeChan/HoShader/releases) 选择同一批次的上述四个模块，最后安装 `com.hollow.holive-日期号.tgz`。旧扩展的脚本 GUID 和后处理结构不同，已有场景需要同步迁移 Renderer、Volume 和直接挂载的组件。

开启逐像素附加光，密集舞台优先使用 Forward+。看到镜头光斑需要合适的曝光和 Bloom。空气中的光柱还需在当前 Renderer 和 Volume 中启用 Ho Volume Light。屏幕和发光材质来自 Effect URP，外壳来自 Environment URP。HoLive 在进入播放时为 HoStageScreen 注册共享节目画面，已设置的自定义工厂保留。无需增设 Timeline 编辑器。

在 Package Manager 导入 [Programmed performance](Samples~/Automation/README.md)，将 `Equipment Stage` 拖入场景即可按地址试跑整套布景。也可以拖入 [预制件](Runtime/Stock/Prefabs) 或绑定 [Fixtures.asset](Runtime/Stock/Fixtures.asset)。编辑器建场脚本通过 `HoLive.Editor.HoStockBuilder.Load()` 读取库，运行时传入序列化引用。不要在玩家代码中调用编辑器 API。

## 灯具

|类型|光学结构|落地零姿态宽 × 高 × 深，米|典型用途|
|---|---|---|---|
|Spot|单透镜，带环纹|0.473 × 0.616 × 0.416|窄光、Gobo 投影|
|Wash|19 眼阵列|0.496 × 0.593 × 0.311|铺光、侧逆光|
|Blinder|四眼、保护杆|0.482 × 0.506 × 0.241|乐句强调、观众光|
|Strip|12 眼条灯|1.080 × 0.242 × 0.166|阶沿、地排、线形灯阵|
|Beam|长筒窄束单透镜|0.496 × 0.733 × 0.556|扫光、逆光、顶桥|
|Par|单眼长筒|0.296 × 0.353 × 0.324|台脚、梁下照明|
|Par7|七眼圆盘|0.312 × 0.311 × 0.181|侧架、局部染色|
|Duo|双眼并列|0.516 × 0.360 × 0.219|小型乐队台|
|Mini9|3 × 3 方阵|0.296 × 0.280 × 0.149|低位脚灯|
|Matrix25|5 × 5 方阵|0.680 × 0.676 × 0.265|侧塔、图案墙|
|TwinBar|两组 2 × 6|0.962 × 0.267 × 0.177|台唇、屏幕边框|
|Strobe|八段扩散窗|0.690 × 0.262 × 0.168|顶棚、短促强调，默认常亮|
|Foot5|五点短条|0.394 × 0.168 × 0.134|短台阶、暗间隔|
|PixelTube|十六段半圆光管|0.218 × 1.161 × 0.213|立式轮廓、乐手前景|
|Bank8|双列四排、八只独立反光杯|0.492 × 0.859 × 0.310|侧塔、灯墙和低位逆光|
|Marquee8|八球泡、直线灯槽|1.058 × 0.227 × 0.185|剧院檐口和化妆镜框|
|Halo12|中空灯环、十二段弧窗|0.708 × 0.699 × 0.280|吊装光环、台框|
|FresnelDoor|单镜头和四片固定遮扉|0.434 × 0.632 × 0.551|剧场侧光和人物轮廓|
|Dome|乳白半球和护圈|0.364 × 0.332 × 0.235|台口、延伸台和台阶|
|Lantern|八道护条包覆单只灯胆|0.360 × 0.628 × 0.281|街景、门廊和檐下|
|Petal7|花心与六片弧面花瓣|0.451 × 0.826 × 0.319|花坛和景观边缘|

单灯、灯架与示例的静置灯珠均为中性白。新建单灯的灯面增益为 1.12，实景演出仍读取自己的初始值和编排。库存镜面材质启用 Stage Marquee 的反光杯细节。看[安装与分区编号](Documentation~/Equipment.md#白光与逐格编排)了解各型号的灯格和遮扉限制。

每种具有落地与双灯夹倒挂版本。包内有 42 个完整预制件。通过 `HoFixtureLibrary.Create(..., compact: true)` 选择相应的 42 组紧凑网格。灯具按创建参数选择网格，静态道具由 LODGroup 自动切换。转轴、灯头、镜片和光源分离。`pan` 绕局部 Y，正 `tilt` 朝底座的局部上方，灯头光轴为局部 +Z。`AimAt` 接收世界位置。`roll` 仅旋转投影。`address` 指定演出内的稳定地址。

```csharp
var t = new HoLive.HoLiveTime(seconds, 120, 0, 30);
var lamp = library.Create(parent, "balcony/A01", HoFixtureModel.Spot,
    new Vector3(0, 7, 3), hanging: true, output: HoFixtureOutput.Volume);
lamp.AimAt(performer.position + Vector3.up * 1.1f);
var state = HoFixtureState.Default;
state.cookie = library.gobos[2];
state.roll = (float)(t.Beat * 15 % 360);
lamp.Apply(state, t);
```

创建一次，逐帧调用瞄准与采样。`Lens` 只绘制镜面和机身，`Surface` 增加 Spot Light，`Volume` 再增加 Ho 局部体积光。物理灯、空气增益、发光面分别使用 `lightPower`、`beamPower`、`lensPower`。光柱依赖启用的 Light。`angle` 控制落地范围，`airAngle=0` 跟随它，正值可单独调空气光束宽度。`stabilize` 让窄束扫向摄影机时更稳定。`Blackout()` 同时关闭三路。颜色直接传线性值。材质参数经每个 Renderer 的属性块传入。

## 吊装与音箱

![直桁架与吊装灯具](Documentation~/Hanging.png)

`HoLive.Structures.HoStructureBuilder` 的 `Span`、`Ring` 返回 `HoTrussPath`。`t` 从 0 到 1，圆环支持反向和局部圆弧。`ClampRoot` 与 `ClampRotation` 共同确定灯夹位置和转向。环形吊装用 `HoFixtureGeometry.ClampHalfSpan(model)` 读取左右夹半距并补偿曲率。`Hanger` 生成吊索。`LineArray` 的发声方向为局部 +Z，支持指定箱体数和逐箱下倾角。

```csharp
var b = new HoStructureBuilder(compact: true);
var rail = b.Ring(new Vector3(0, 9, 0), 6, .36f);
var fx = library.Create(parent, "crown/01", HoFixtureModel.Wash,
    rail.ClampRoot(.25f, clampHalfSpan: HoFixtureGeometry.ClampHalfSpan(HoFixtureModel.Wash)), true, HoFixtureOutput.Lens);
fx.transform.localRotation = rail.ClampRotation(.25f);
var part = b.Build("Crown");
filter.sharedMesh = part.Mesh;
surface.sharedMaterials = part.Slots.Select(slot => library.finishes[(int)slot]).ToArray();
```

`BassCabinet(center, rotation, width)` 生成低音箱。箱宽默认 1.12，宽高深比 1 ∶ 1.2 ∶ 0.76。定位点是前障板中心，局部 +Z 朝观众。完整模型含音盆、压圈、拱形护条、导相孔、侧提手和背面接口。远景档保留相同的外形尺寸和挂点。

```csharp
var bank = new HoStructureBuilder(compact: false);
HoCabinetFace face = bank.BassCabinet(new Vector3(0, .72f, 0), Quaternion.identity, 1.2f);
Vector3 stripStart = face.RailStart, stripEnd = face.RailEnd;
Vector3 rimOuter = face.Rim(90f, .007f), rimInner = face.Rim(90f, -.007f);
var cabinet = bank.Build("Bass");
```

返回的点与传入的 `center` 共用坐标系。灯条长轴用 `RailStart` 与 `RailEnd`，灯环按 `Rim(角度, 径向偏移)` 取点，零度沿 `Right`，90 度沿 `Up`。偏移量的单位是米。两路发光面由演出另建，可各自换颜色、追逐或关闭。两只箱体合批的检查样例见 [HoStructureChecks](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Tests~/HoStructureChecks.cs)。

示例使用 `System.Linq`、`HoLive.Structures` 和 `HoLive.Fixtures`。网格由调用方保存为资源或在不再使用时释放。大场馆按可剔除区域分批生成。以上是舞台视觉模型，尺寸仅用于构图。

## 逐灯珠控制

![同一镜片网格上的分色与熄灭](Documentation~/cells.png)

每种灯具用 `HoFixture.CellCount` 读取可控灯格数，最多 25 格。用 `HoLensCells` 的两个位图控制亮灭和副色，最低位为第 0 颗。`onMask = -1` 全亮，`alternateMask` 的置位灯珠使用 `alternate`。`mix` 从原状过渡至图案，默认结构值 0 关闭图案。`Shift` 支持跨首尾正转和反转。灯珠共用一个 Renderer 和材质，场景照明和体积光仍是整灯的光源。

```csharp
var state = HoFixtureState.Default;
state.color = new Color(.12f,.6f,1);
var gold = new Color(1,.5f,.075f);
state.cells = new HoLensCells(-1, 0x7e, gold); // Wash 的六颗内圈
wash.Apply(state, clock);

var chase = new HoLensCells(0x777, 0x222, gold);
int tick = (int)System.Math.Floor(clock.Beat * 4);
strip.PaintLens(state.color, 2, clock, chase.Shift(strip.CellCount,tick));
```

Wash 的第 0 颗在中心，1 至 6 为内圈，7 至 18 为外圈。Blinder 采用四位顺序，`9` 表示一组对角。只控制镜片时可调用 `PaintLens`。不传图案可恢复整面单色。独立镜片图案要求 HoShader 的 Stage Marquee 支持 `_CellMap`。Matrix25 的第 25 格还需要 `_CellMapHigh`，请同期更新 Effect URP。

## 观众

![应援区的 GPU 波浪](Documentation~/Wave.png)

`HoAudienceLayout.Default` 的原点在首排中心，面向 +Z，后排延伸到 −Z。`step` 是每排抬升，`radius` 是弧形看台半径，零为直排。行列、间距、走道、上座率、双棒比例和随机种子决定几何。每区最多 2,400 个座位。远排启用 `distant`，按看台分区以便视锥剔除。地面、台阶和栏杆由场馆提供。

`HoAudienceSection.Create` 每区生成一份网格，GPU 驱动身体、手臂和光棒。只在布局变动时 `Rebuild`。`HoAudienceState` 可选 Still、Sway、Pump、Wave、Jump，支持双色、节拍、同步度、横排与纵排相位。每次调用 `Apply` 使用绝对时钟。造型适合全景和中景，近距离人物特写另配角色。

连续采样时会保留上一帧姿势、幅度、同步度和座位波形来计算运动矢量。倒序定位和跨度超过 0.15 秒的采样会自动清除历史。相邻帧硬切镜头时，在该帧调用 `section.ResetHistory()` 再采样。

同一帧内多台相机可以共用一次采样。重复提交相同姿势也会保留前一帧动作。暂停采样后，下一渲染帧清零观众自身动作的速度，仍保留相机运动。恢复时继续用原演出时钟调用 `Apply` 即可。离线出图允许先采样再延后绘制，首次绘制的所有机位共享该样本的动作历史。

## AI 编排与局部接管

```csharp
string inventory = JsonUtility.ToJson(HoLiveInventory.Capture(stageRoot), true);
// 把清单与 schema 提供给编排程序，再将返回的 JSON 绑定到场馆。
rig.library = library;
rig.autoPlay = false;
rig.LoadByAddress(json, stageRoot, performer);
rig.SetFrame(112);
```

`stageRoot` 是场馆坐标系。清单按地址排序，含灯具型号、输出类型、灯珠、位置、朝向及观众区容量和当前人数。`generated=false` 时人数与光棒数尚未生成。设备地址在各自类别内必须非空且唯一。位置单位随场馆根变换，建议一单位一米。

用 [JSON Schema](Documentation~/HoLiveCue.schema.json) 检查返回格式，参考 [按地址的样例](Samples~/Automation/ByAddress.json)。`LoadByAddress` 只认场馆下列明的地址，包含停用对象。数组次序决定追逐、渐变和观众区相位。名称区分大小写，不能在不同通道重复分配同一对象。未提及的设备不写入，现场脚本可用 `rig.Controls(device)` 跳过已接管的设备。热切换时要由现场脚本恢复移出编排的设备，或者先主动熄灯。绑定一次即可，换表或重建场馆后重新绑定。

## 中断与恢复

- 禁用单灯后，播放时关闭光源、体积和发光镜片。编辑模式下调用 `Blackout()` 或再采样一次即可。重新启用后在下一次采样恢复。
- 图案库可以在运行时替换。图案丢失只使受影响的灯组熄灭，其他组和应援继续执行。恢复有效图案后自动恢复。
- AI 热更新建议调用 `Load(json)` 或用全新的编排对象调用 `Bind`。解析或绑定失败时保留上一个有效编排。直接修改当前 `Sheet` 的对象字段无法回滚。

## 可重建性

- [编排样例与数据约定](Samples~/Automation/README.md)
- [Unity 回归方法](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Tests~/README.md)
- [改动记录](CHANGELOG.md)

`Runtime/Stock` 是可直接使用的烘焙资源。仅在修改源几何或材质时，从可写的本地包运行 `HoLive.Editor.HoStockBuilder.Bake`。该步骤更新整个器材库，普通接入无需执行。重建本次七种灯、光学材质及三组灯架的中性白光可用 `HoStockBuilder.BakeScenicFixtures()`。从 Beam 起重建网格与预制件可用 `HoStockBuilder.BakeAdditionalFixtures()`，只重做道具及组合可调用 `HoPropBuilder.Bake()`。

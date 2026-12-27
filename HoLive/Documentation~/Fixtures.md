# 灯具规格、结构与生成 API

[HoLive 手册](index.md) · [安装与组合](Equipment.md) · [灯光输出条件](Rendering.md) · [逐格编排字段](Cues.md)

[库存器材库](../Runtime/Stock/Fixtures.asset) 供运行时引用。[HoFixtureLibrary](../Runtime/Fixtures/HoFixtureLibrary.cs) 按型号、安装方向和紧凑级别选取网格。`Create` 的位置相对父级，`scale` 必须为正且有限，`layer` 为 0–31，名称与地址建议分组维护。默认创建落地、完整网格、`Volume` 输出。

## 灯具与落地尺寸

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

单灯、灯架与示例的静置灯珠均为中性白。新建单灯的灯面增益为 1.12，实景演出仍读取自己的初始值和编排。库存镜面材质启用 Stage Marquee 的反光杯细节。参阅[安装与分区编号](Equipment.md#白光与逐格编排)了解各型号的灯格和遮扉限制。

每种具有落地与双灯夹倒挂版本。包内有 42 个完整预制件。通过 `HoFixtureLibrary.Create(..., compact: true)` 选择相应的 42 组紧凑网格。灯具按创建参数选择网格，静态道具由 LODGroup 自动切换。转轴、灯头、镜片和光源分离。`pan` 绕局部 Y，正 `tilt` 朝底座的局部上方，灯头光轴为局部 +Z。`AimAt` 接收世界位置。`roll` 仅旋转投影。`address` 指定演出内的稳定地址。

```csharp
// 场馆初始化时创建，后续保留 lamp。
var lamp = library.Create(parent, "balcony/A01", HoFixtureModel.Spot,
    new Vector3(0, 7, 3), hanging: true, output: HoFixtureOutput.Volume);

// 采样阶段读取绝对时钟和目标位置。
var t = new HoLive.HoLiveTime(seconds, 120, 0, 30);
lamp.AimAt(performer.position + Vector3.up * 1.1f);
var state = lamp.initial;  // 继承当前灯型的体积增益与外角。无 Cookie 时使用灯面口径。
state.beamPower *= Mathf.Lerp(.6f, 1f, .5f + .5f * Mathf.Cos((float)t.Beat * 2f * Mathf.PI));
lamp.Apply(state, t);
```

创建一次，逐帧调用瞄准与采样。`Lens` 只绘制镜面和机身，`Surface` 增加 Spot Light，`Volume` 再增加 Ho 局部体积光。物理灯、空气增益、发光面分别使用 `lightPower`、`beamPower`、`lensPower`。光柱依赖启用的 Light。`angle` 控制落地范围，`airAngle=0` 跟随它，正值可单独调空气光束宽度。`stabilize` 让窄束扫向摄影机时更稳定。`Blackout()` 同时关闭三路。颜色直接传线性值。材质参数经每个 Renderer 的属性块传入。

## 出光口径与默认体积亮度

新灯可直接拖入 [Aperture 单灯](../Runtime/Stock/Prefabs/Aperture) 或 [Aperture 组合](../Runtime/Stock/Prefabs/Aperture/Kits)。42 个单灯和 Beam Bridge、Four PAR Stand、Deck Edge 三套组合链接原预制件，保留挂点、寻址、材质和灯面颜色。搭配提供 `HoVolumeLightSource.apertureRadius` 的 HoUrpExtension 使用。只在 **SD、Spot、无 Cookie** 时改变空气光束的截面。HD、Cookie、表面投影与阴影继续使用原有光路。

|使用情形|做法|
|---|---|
|新建灯具|`library.Create(..., output: HoFixtureOutput.Volume)` 自动按灯面设置半径、空气外角与增益。用 `lamp.initial` 起笔保留该型号的默认值。|
|保留旧演出|旧场景和基础预制件无自动迁移。按脚本重新生成原版灯光时改用同签名的 `library.CreateLegacy(...)`。旧渲染包缺少口径字段时，`Create` 也会使用原版设置。|
|旧灯只需有限口径|在有 `HoFixture`、镜片和体积光源的灯具根物体添加 [HoFixtureAperture](../Runtime/Fixtures/HoFixtureAperture.cs)。增益、外角、柔化半径均保持原值。近场可能会更亮。禁用该组件会将口径归零。|
|旧灯同时采用新标定|对选中的灯调用 `if (HoFixtureLibrary.SetLensDefaults(lamp)) lamp.Apply(lamp.initial, t);` 一次。它替换初始空气外角、体积增益和柔化半径。已编排的灯具请先保存自定义参数。|

口径组件以灯面网格局部 X、Y 包围盒的半轴为基准，投影到垂直于光轴的平面，取变换后椭圆的短半轴。单位为世界米。灯头转动、父级缩放和倾斜吊装时会重新测量。多眼或长条灯按整片灯面拟合一个圆形出光口，每只灯仍只用一个体积光源。自制灯请让镜片平面位于局部 XY，发光口中心与 Emitter 光轴对齐。

下表以原始尺寸标定。空气外角使用全角。按 8 米处的几何束宽计算，新半角的正切等于旧半角的正切减去标称半径除以 8 米。之后缩放只更新口径，逐帧变焦由 `airAngle` 控制。空气增益和 `sourceRadius` 依据均匀介质下的侧视亮度调节，后者控制近场反平方衰减的柔化。亮度随舞台雾密度与曝光变化，远景需要更强光柱时可单独提 `beamPower`。

|型号|出光半径 m|表面外角 °|空气外角 °|体积增益|柔化半径 m|
|---|---:|---:|---:|---:|---:|
|Beam|0.109|5|2.24|128|2.08|
|Spot|0.086|9|7.77|128|2.28|
|Wash|0.117|30|28.43|46|2.12|
|Blinder|0.157|42|40.03|30|1.54|
|Par|0.063|17|16.12|68|1.06|
|Par7|0.076|28|26.97|36|0.86|
|Duo|0.063|44|43.22|29|0.90|
|Matrix25|0.261|52|48.94|18|1.16|
|Bank8|0.153|44|42.10|20|1.09|
|FresnelDoor|0.093|33|31.77|38|1.15|

其余 11 款灯具保留零体积增益，已预设各自的口径和空气外角。需要光束时提高 `beamPower`，并保持 `lightPower` 大于零。只输出 `Lens` 或 `Surface` 时不会附加口径组件。`HoFixtureState.Default` 仍是原有通用值，显式传入的编排参数优先。

## 吊装与音箱

![直桁架与吊装灯具](Hanging.png)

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

![同一镜片网格上的分色与熄灭](cells.png)

每种灯具用 `HoFixture.CellCount` 读取可控灯格数，最多 25 格。用 `HoLensCells` 的两个位图控制亮灭和副色，最低位为第 0 颗。`onMask = -1` 全亮，`alternateMask` 的置位灯珠使用 `alternate`。`mix` 从原状过渡至图案，默认结构值 0 关闭图案。`Shift` 支持跨首尾正转和反转。灯珠共用一个 Renderer 和材质，场景照明和体积光仍是整灯的光源。

```csharp
var state = HoFixtureState.Default;
state.color = new Color(.12f,.6f,1);
var gold = new Color(1,.5f,.075f);
state.cells = new HoLensCells(-1, 0x7e, gold); // Wash 的六颗内圈
wash.Apply(state, clock);

var chase = new HoLensCells(0x777, 0x222, gold);
int tick = (int)(clock.Beat * 4);
strip.PaintLens(state.color, 2, clock, chase.Shift(strip.CellCount,tick));
```

Wash 的第 0 颗在中心，1 至 6 为内圈，7 至 18 为外圈。Blinder 采用四位顺序，`9` 表示一组对角。只控制镜片时可调用 `PaintLens`。不传图案可恢复整面单色。独立镜片图案要求 HoShader 的 Stage Marquee 支持 `_CellMap`。Matrix25 的第 25 格还需要 `_CellMapHigh`，请同期更新 Effect URP。

## 库存重建

**以下操作会写入可写源码包的 `Runtime/Stock`。** 仅为修改库存几何、材质或预制件时使用。运行时用序列化的 `HoFixtureLibrary` 引用。编辑器工具可通过 `HoLive.Editor.HoStockBuilder.Load()` 读取现成库。

| 编辑器入口 | 重建范围 |
| --- | --- |
| [HoStockBuilder.Bake](../Editor/HoStockBuilder.cs) | 整库，含材质、图案、灯具、道具和组合 |
| `HoStockBuilder.BakeApertureVariants()` | 只重建 45 个光学变体。需要先有基础预制件和支持有限口径的渲染包 |
| `HoStockBuilder.BakeAdditionalFixtures()` | 从 Beam 起的灯具网格和预制件 |
| `HoStockBuilder.BakeScenicFixtures()` | 从 Bank8 起的灯具、光学材质和带灯组合的中性白光 |
| [HoPropBuilder.Bake](../Editor/HoPropBuilder.cs) | 单件道具和组合 |
| [HoKitBuilder.Bake](../Editor/HoKitBuilder.cs) | 组合预制件 |

`HoFixtureLibrary.Index` 保持最初四款的 16 个序列化槽位不变。其他型号每款占连续 4 个槽，落地和吊装共用相同细节级别的 Pan、Tilt 和 Lens。当前 84 组库存配置与 42 个独立灯具预制件分别计数。检查挂点、编号、颜色和复用关系可参考 [HoLive 源码测试](https://github.com/HollowAmeChan/HoShader/blob/main/HoLive/Tests~/README.md)。

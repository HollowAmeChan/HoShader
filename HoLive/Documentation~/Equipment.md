# HoLive 舞台器材

[演出手册](index.md)　·　[规格与生成 API](Fixtures.md)　·　[灯具](../Runtime/Stock/Prefabs)　·　[单件道具](../Runtime/Stock/Prefabs/Props)　·　[组合](../Runtime/Stock/Prefabs/Kits)

以一单位一米建模。下文中的方向都是物体局部坐标。灯具和音响默认朝 +Z，返听的 +Z 指向演员。几何尺寸为虚拟舞台设计值。音响用于画面布置，未附加音频处理或空间声场。

在新舞台布灯时，可拖入 [Aperture 单灯](../Runtime/Stock/Prefabs/Aperture) 或 [带灯组合](../Runtime/Stock/Prefabs/Aperture/Kits)。这些变体沿用下表中的安装点和寻址。原版预制件继续保留点出光。请参阅[灯面口径与体积光标定](Fixtures.md#出光口径与默认体积亮度)。

![独立棚灯下的灯具、音响与推车器材](equipment.png)

## 白光与逐格编排

灯具默认朝局部 +Z。独立灯具的 `initial.color`、Light 和库存发光材质使用中性白，`initial.lensPower` 为 1.12。三个带灯组合的灯面增益为 1.4。显式设置的颜色、灯格和编排仍由各自的场景控制。若想把旧实例改为同一外观，只需还原该灯的颜色、灯面增益和灯格覆盖，保留它的地址与朝向。

| 灯具 | 灯格编号，从 0 开始 | 使用提示 |
| --- | --- | --- |
| Bank8 | 自上而下，每排依次为局部 −X、+X | 窄塔竖排。0x55 和 0xAA 交替点亮两列 |
| Marquee8 | 从局部 −X 到 +X | 球泡排可按格追逐 |
| Halo12 | 从顶端起沿圆周顺时针 | 中心留空，分段弧窗支持移位 |
| FresnelDoor | 单格 | 四片遮扉是固定几何。切光需用角度和 Cookie 另做 |
| Dome | 单格 | 台沿朝前或向上，留出半球凸起空间 |
| Lantern | 单格 | 格栅内是单只发光灯胆，默认关闭空气光束 |
| Petal7 | 0 为花心，1–6 从顶端沿圆周顺时针 | 单独点亮花心用 1，只亮外圈用 0x7E |

以下是同一组设备施加双色分区后的实拍。灯格颜色影响发光面，Light 和体积光仍按整台灯计算。

![HoLive 分区示例](equipment-cue.png)

## 先摆组合

需要整套摆位时，导入 [Programmed performance](../Samples~/Automation/README.md#直接摆放器材)，把 `Equipment Stage` 拖入场景即可试演。它引用下表全部六套组合。组合由嵌套预制件构成，单件仍可替换。另存为场馆自己的预制件后再调整灯位，可以在包更新时保留自己的编排与尺寸。

|预制件|组成和原点|放置方式|
|---|---|---|
|[Plaza PA](../Runtime/Stock/Prefabs/Kits/Plaza%20PA.prefab)|立麦、两只主扩、四只返听。原点在立麦脚下|观众在 +Z，外侧两只返听略向后收。若主扩落在台下，单独下移两只主扩|
|[Beam Bridge](../Runtime/Stock/Prefabs/Kits/Beam%20Bridge.prefab)|四米桁架、两台 Beam、两台 Par7 和一台 Strobe。原点在梁中心|灯在前侧下弦，地址从 `bridge/01` 到 `bridge/05`|
|[Array Pair](../Runtime/Stock/Prefabs/Kits/Array%20Pair.prefab)|二米桁架、两列六节音箱、四条吊索。原点在梁中心|两吊框分别在梁下 0.50 m 和 0.77 m。改变音箱位置后同步重建吊索|
|[Four PAR Stand](../Runtime/Stock/Prefabs/Kits/Four%20PAR%20Stand.prefab)|双侧斜撑三脚架和四只筒灯。原点在地面|横杆沿 X，中心高 2.30 m。地址从 `stand/01` 到 `stand/04`|
|[Deck Edge](../Runtime/Stock/Prefabs/Kits/Deck%20Edge.prefab)|两台 Foot5、两台 Par、一台 TwinBar。原点在灯排底部中心|沿 X 每 2.60 m 放一组。地址从 `edge/01` 到 `edge/05`|
|[Loaded Cart](../Runtime/Stock/Prefabs/Kits/Loaded%20Cart.prefab)|平板推车与航空箱。原点在地面|装载面高 0.20 m。航空箱绕 Y 旋转 90°，中心对齐防滑垫|

[KitLighting.json](../Samples~/Automation/KitLighting.json) 可直接接管上表三个带灯组合的 14 个地址。将三组放在同一父物体下，使用 [样例中的坐标和绑定方式](../Samples~/Automation/README.md#三组灯的联动样例)。增加相同组合时，先为每一组分配唯一前缀，再导出清单。同一份 JSON 内的地址也要同步改名。

```csharp
// 对每个新实例执行一次。示例得到 balcony/bridge/01 等地址。
foreach (var f in instance.GetComponentsInChildren<HoFixture>(true))
    f.address = "balcony/" + f.address;

var inventory = HoLiveInventory.Capture(stageRoot);
var json = JsonUtility.ToJson(inventory, true);
```

## 单件与安装点

|预制件|关键尺寸与朝向|
|---|---|
|Wedge Monitor|斜面向上约 50°，脚垫接地。短边侧面有插口和凹把手|
|Tripod PA|柱心正下方为原点。支脚沿 +Z 伸出，背面有接线和收线环|
|Line Array 6 / 12|顶部吊框中心为原点。六节版首箱下倾 3°，逐节加 5°。十二节版首箱下倾 1°，逐节加 3°|
|Bass Cabinet|底面原点，正面大圆口。自定义灯环和线灯可使用 `HoStructureBuilder.BassCabinet` 返回的定位点|
|Amp Half Stack / Amp Full Stack|一层或两层箱体叠放，上置旋钮箱头。背面预留走线空间|
|Vocal Mic|原点在握柄中央。网头球心在局部 (0, 0, 0.106)，半径 0.025 m|
|Mic Stand|圆盘底面原点。夹座轴心高 1.41 m。旋转子物体 `Clip` 的本地 X 调整俯仰，默认 −20°。嵌套手持麦可单独挂到手骨|
|Road Case / Platform Cart|轮子接地，箱锁朝 +Z。推把在 −Z，载物垫中心为 (0, 0.20, 0.042)|
|Crowd Barrier|沿 X 每 2 m 拼接，朝 +Z 为观众侧，深 0.62 m|
|Truss 2m / Truss 4m|梁中心为原点。节距为 2 m 或 4 m，法兰略超出端部。下弦管中心在 Y = −0.18 m、Z = ±0.18 m|
|Light Stand|横杆沿 X，管径 50 mm。挂灯时根节点沿 Y 低于管中心 0.085 m|

## 网格与控制

- 灯具的 Floor 和 Hanging 各有 21 个预制件。按生成参数选择紧凑版本，转轴、镜头和发光面位置保持一致。前 16 个库槽位维持原有排列。新增型号通过 `HoFixtureLibrary.Index` 取对应网格。
- 静态道具的 LODGroup 在屏幕相对高度 0.18 附近切换，受相机和 LOD Bias 影响。远景保留航空箱银边和音箱面板的材质区分。程序化合批可用 `new HoStructureBuilder(compact: true)` 将简模压到至多两种材质，或传入 `preserveFinishes: true` 保持分色。
- Mini9 和 Matrix25 从局部 −X、+Y 角开始，沿 +X 排满一行后向下。TwinBar 先处理 −X 一侧的十二格，每组先上排，再下排。PixelTube 从插座向顶端编号。发光面上的位图可独立控制亮灭和副色，场景光与体积光各自按整台灯计算。
- `new HoLensCells(16777217, 16777216, Color.cyan)` 点亮方阵首尾两格并给末格副色。同步更新 HoShader Effect URP 的 Stage Marquee，低 24 位和第 25 位分别传入 `_CellMap` 与 `_CellMapHigh`，保留低位精度。
- 只换组合可执行 `HoLive.Editor.HoKitBuilder.Bake()`。通过 `HoPropBuilder.Bake()` 更新道具时会同时重建组合。所有构建步骤仅供可写的开发仓库使用，详见[库存重建范围](Fixtures.md#库存重建)。

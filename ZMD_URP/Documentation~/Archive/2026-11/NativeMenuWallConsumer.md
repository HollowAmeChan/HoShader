# 原始角色展示墙体的独立 GPU 入口

更新：2026-11-15。对象为 `061736` 抓帧 event 86、`GeoSphere001`、`HGRP/Effect/VFXBaseV2/ForwardOnly`。

本阶段把墙体拆成可单独验证的 PS、原始 VS、原网格入口。当前预览场景没有被替换；材质资产、模型资产和场景资产没有为本研究重建。投射阴影仍单独搁置。

## 已通过的完整 PS 验证

原始未改 PS DXBC：

```text
F8849E812223C15F5099686A703E37929432A9C621DCB89538FEC81FE3E7271E
```

`EndfieldNativeMenuWallCore.hlsl` 保留完整原始 PS 运算和两个 MRT 输出。生成过程对符号名和 SPIRV-Cross 语义编号做机械恢复，并反向还原至原始 HLSL 全文相等；没有改写核心材质运算。

`EndfieldNativeMenuWallConsumer` 是独立 PS 消费入口：调用者提供四组 raw CB、两张显式纹理和受控 varying。`NativeConsumerClamp`、`NativeConsumerRepeat` 的主纹理采样器是明确的研究控制项，噪声使用 repeat；这不代表已恢复游戏 live sampler。

真实 Unity 6000.3.15f1、D3D11、RTX 4060、Linear 下，10 个用例 × 2 MRT × 32×24×4，共 **61,440 个 float 分量，失败 0，非有限值 0，最大绝对误差 0**。实际 raw 输出与独立 D3D11 原始 DXBC oracle 的 raw 输出逐字节相同。

| 用例 | 明确测试内容 |
|---|---|
| captured-material-clamp / repeat | 相同受控纹理和原材质参数，Clamp/Repeat 可见差异 |
| hdr-grading | HDR 色彩、曝光及全局调制 |
| disable-vertex-color | 顶点色开关 |
| dissolve-edge | 溶解边缘与自发光 |
| near-camera-fade | 近相机淡出 |
| inkwash-disturbance | 水墨扰动 |
| transparent-multiply | 透明乘色分支 |
| lod-dither-opacity | 不透明度及抖动 |
| partial-mask | 部分权重/遮罩 |

另有一个独立 GPU 校准 draw，以 CPU 确定的坐标 marker 验证物理 raw 行、MRT 顺序、float 纹理上传、`Texture.Load` 和显式 inline LinearClamp 中心采样。离线复核重新读取两份校准 raw，1,768 个分量与独立 CPU marker 逐字节一致。

证据：

```text
Tests~/ZMD_URP/Research/NativeMenuWall_20261115/fixtures-v2/wall-consumer-fixtures.json
  SHA256 E4794AA4D9B6800F775F4A60A903A49115B5B4F6E28BF966DC0E30FC5817E3D7

Tests~/ZMD_URP/UnityProject/TestResults/NativeMenuWall-20261115-0752/native-menu-wall-checks.json
Tests~/ZMD_URP/Research/NativeMenuWall_20261115/unity-independent-raw-review-v1.json
  SHA256 0A0C71B669D83E6561BBF78BB4D3AF2D6FD85FB298406999558677E48BD77D4C
```

此 PS 通过结果只覆盖完整 PS 消费数学：受控 fullscreen VS、合成非恒定纹理、明确 CB patches、明确采样器及 BlendOff/depth-off 状态。它不单独证明原 VS、原网格、BC7 源贴图、游戏 live state 或整帧图像一致。

## 原始 VS 与网格适配的离线 GPU 验证

原始未改 VS DXBC：

```text
0BC5F2D341EF5019247EFCE481BDB94DA87BB65DA736E204A1D41016A33A4F7A
```

`EndfieldNativeMenuWallVertex.hlsl` 保留原 VS 的完整运算，包括当前/上一帧变换、camera-relative 坐标、TAA jitter、原 UV/颜色分支和原 skin 分支接口。SPIRV-Cross 附带的隐式 base-instance CB 被改为函数的显式参数；本捕获的 base-instance 和 instance index 均为零。

原 IA 契约：

| 输入 | 观察到的布局 |
|---|---|
| POSITION0 | slot 0，stride 16，offset 0，float3 |
| TEXCOORD0/1/4 | 全部引用 slot 1 的同一 float2，stride 8，offset 0 |
| COLOR0 | slot 3，stride **0**，offset 4，UNORM8，值 `(1,1,1,1)` |
| BLENDWEIGHTS0 | slot 3，stride **0**，offset 16，UNORM8，值 `(1,0,0,0)` |
| BLENDINDICES0 | slot 3，stride **0**，offset 0，UINT8，值全部为 0 |

`EndfieldNativeMenuWallMeshVertex.hlsl` 从原网格 POSITION/UV0 显式生成这些已观察到的输入。float2 扩展为 `(u,v,0,1)`；没有向原网格添加猜测顶点色。源 JSON 的 position/UV float32 字节与捕获 IA 对应字段逐字节相同。

独立 CLI 在硬件 D3D11 上，以原 VS DXBC 直接创建 stream-output stage，读取原网格全部 1,028 顶点的 22 float + 1 uint 输出。它没有启动 Unity、游戏或桌面窗口。原始 VS 与机械移植版比较 **22,616 float + 1,028 uint，0 失败**，固定绝对/相对容差 `2e-5`，最大绝对误差 `1.1444091796875e-5`。这不是逐位相等声明。

生产单 UV adapter 输出与完整 IA 机械移植输出逐字节相同。独立校准覆盖五个 CB、UNORM/UINT stride-zero 输入、三路 float2 扩展及两个实例，共 416 分量；CPU 预期与 GPU raw 实际逐字节相同。两种受控 fragment 均通过 D3DCompile，并验证 VS/PS 语义、类型和 register linkage。

证据：

```text
Tests~/ZMD_URP/Research/NativeMenuWallVertex_20261115/fixtures-v3/vertex-math-audit.json
  SHA256 E6FC1BBB75A13210AC3BE5D8F00E1E43F0B210640903CD9283E2EBF6B4FEB4D1
```

原 draw 的 `asuint(VS b3 row4.w)` 为 0，明确走非蒙皮分支。原 skin 算法和 `_VertexSkinMatrices` 资源声明保留；没有伪造 live skin SRV，也没有把本结果推广到蒙皮分支。

## 原网格 + 完整 BC7 + 原 CB 的 Unity 独立入口

新增 `EndfieldNativeMenuWallCaptured` 和 hidden shader `Hidden/HoShader/Endfield/NativeMenuWallCaptured`。调用 `RecordCapturedMesh` 使用原网格、identity Unity object matrix 和原始捕获 CB；顶点 shader 使用原 camera-relative/TAA 投影，不使用 Unity 自由相机矩阵。

| 阶段 | raw CB 声明字节数 |
|---|---|
| VS b0–b4 | 32 / 1312 / 1760 / 65520 / 304 |
| PS b0–b3 | 448 / 1760 / 65360 / 464 |

运行时检查所有字节数、rigid flag 和共享 VS/PS CB 前缀一致性。只允许该捕获的单实例入口。调用者提供经独立检验的 `GeoSphere001` 原网格；GPU checker 会逐 float 和全部索引再次核实已保存资产。

GPU checker `EndfieldNativeMenuWallCapturedChecks.Run` 的固定输入为：

- 已导入的 `Assets/EndfieldPreview/NativeStage061736/Meshes/GeoSphere001.asset`，1,028 顶点、5,400 UInt16 索引。
- 原 `T_D_CharWall` 的 5,592,432 字节 BC7 payload、全部 12 个 authored mip、sRGB，不翻转、不解压重压、不生成 mip。
- 原 VS/PS 物理 CB pool 对应窗口，无参数 patches。
- 捕获 `_ScreenSize` 对应 **2560×1600** 画幅，双 RGBA32F MRT 和同尺寸 D32 depth attachment。
- 主纹理分别使用明确的 trilinear Clamp / Repeat 控制项；噪声是显式 4×4 sRGB 控制纹理。捕获的四项 InkWash 控制均为 0。

checker 不创建或保存材质、场景、网格或纹理资产。它保存四份原始 MRT raw 和两张明确标注处理方式的诊断 PNG，并检查已有 scene/prefab/material/原 mesh 文件哈希未变。PNG 只作查看，raw 才是数值证据。

```powershell
# 主任务串行启动后台 Unity；本研究子任务不启动 Unity。
-executeMethod HoShader.ZMD.Tests.EndfieldNativeMenuWallCapturedChecks.Run `
-endfieldCapturedWallInput D:\Unity_Fork\HoShader\Tests~\ZMD_URP\Research\NativeMenuWallVertex_20261115\captured-unity-v1\captured-wall-unity-input.json `
-endfieldCapturedWallOutput <新的隔离结果目录>
```

输入 manifest SHA256：`94B15125CFE510E15231E28F23EFCC3467D7236F3DB7AB0325E753EA669B64F6`。

### 实际原网格 Unity GPU checkpoint

主任务已执行上述入口并通过。独立离线复核重新读取全部实际文件，而非只读取 `passed` 标记：

- D3D11 / RTX 4060，两个真实 DrawMesh、四份 65,536,000 字节 raw；合计 **65,536,000 个 float 分量，非有限值为 0**。
- 每份 MRT 都覆盖完整 **4,096,000 像素**，输出范围与报告相等。
- 原 1,028v / 5,400i mesh 通过逐 float / 索引校验；当前 mesh 资产哈希与 checker 的 before/after 一致。
- 源 BC7 全块、12 个 mip、sRGB 与 raw CB 全部通过；四组 VS/PS 共享前缀字节一致。
- 当前这组捕获材质/UV/全 mip 输入下，Clamp 与 Repeat 的 RT0 和 RT1 分别逐字节相同。不能用此相同结果推断原 live sampler。
- 源 preview 资产未改，原 raster oracle/live state/game-frame parity 三个标记仍为 false。

```text
Tests~/ZMD_URP/UnityProject/TestResults/NativeCapturedWallChecks-20261115-074829-763/captured-menu-wall-gpu.json

RT0 SHA256 3576191AD1F1E2D16287E54B6DABBDC1B55A6A23BA9D4042F3A8C2E5AFCCE79E
RT1 SHA256 C690FC2330E96A7E436E476DCB6B6EC68F06391BD2EF82BF412B46A14770702E

Tests~/ZMD_URP/Research/NativeMenuWallVertex_20261115/captured-unity-independent-review-v1.json
  SHA256 D34E5AB4B1F4E59368BB183567D34C9C95A9F4BA96366C17881F8DF206D47FD1
```

此 checkpoint 说明真实原网格和完整原 BC7 已在 Unity GPU 中实际出现，尚未宣告与原游戏整张图像一致。后续角色合成研究使用新的独立副本，见 `NativeWallSceneStudy.md`。

## 尚未闭合的边界

1. 当前研究 fixture 未提供完整原 VS+PS、IA、源 BC7 的独立 DXBC **raster** oracle。已有 SO oracle 不足以作为 Unity 整张原 mesh raster 图像的原生对照。
2. 原 live main/noise sampler、cull/blend/depth/stencil 等完整 raster state 未由本阶段证据闭合；当前 shader 明确采用 CullOff、BlendOff、ZTestAlways、ZWriteOff 研究控制状态。
3. 源 BC7 asset 的块、mip、header 闭合，不等于 live GPU payload 已逐字节匹配。
4. 固定捕获 CB 包含原绝对 root、camera-relative 当前/上一帧矩阵和 jitter，不能当成自由机位材质使用。正式可动 stage 接入还需独立明确坐标、相机和 temporal contract。
5. 原始阴影、角色 AO/rim/灯光及后期是其他阶段；本入口不以墙体通过结果代替它们的验收。
6. 外球相关的 `T_default_mro_MRO` 仍缺原 `.resS`。独立单 bundle manager 读取 `9f92bbd1e0f2191cffd3be18.ab` 只得到一个 CAB header、两个对象，resource cache / bundle node 为空；没有伪造 MRO payload。证据位于 `D:\ZMD_unpack\work\stage_mro_resource_probe_20261115\probe3\bundle-nodes.json`，bundle SHA256 `6415598D07BF26090F3AE631D4746F19CB4608C33FCE39B93A89FA24903DFCFF`。本墙体入口不依赖该缺失外球纹理。

失败的历史 fixture 不被覆盖：PS `fixtures-v1` 使用了陈旧 runner；VS v1 尚无独立传输校准、v2 尚无生产 mesh adapter/linkage 闭合。当前有效 PS 是 v2，离线 VS 是 v3。

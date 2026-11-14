# 061736 展示界面原始舞台与材质消费者

2026-11-15。仅分析用户已保存的 `FrameAnalysis-2026-11-15-061736` 和当前 build 的本机原始资源；本轮没有操作游戏、追加抓帧、启动 Unity 或修改预览。本记录完成资源与消费者证据闭合，**不表示舞台已移植或整景像素一致**。

## 原始四 mesh 与五个实际 draw

原 prefab 是 `CharInfoChar`，位于 `f541a468fdd3d4348ad8680c.ab` / `CAB-45edfbd38d2a68534810c905ce39aff4`。四个节点共同隶属原 `Mesh` Transform；保留本地 TRS 和原索引顺序。Quad/Plane 来自游戏安装目录的 `Endfield_Data/Resources/unity default resources`，不是编辑器临时生成的替代 mesh。

| 原节点 / 材质 | 顶点 / 索引 | 061736 event / 原 pass | 几何证据 |
| --- | ---: | --- | --- |
| `SphereOutside` / `M_CharInfo_outside` | 509 / 2304 | 53 / `HGBuffer` | 全部 POSITION float32 原字节、全部索引顺序相等 |
| `CharFloorEffect` / `M_CharInfoFloor_graph_0_material` | 4 / 6 | 54 / `HGBuffer`，87 / `ForwardOnly` | 两个 draw 都与原 Quad 全量相等 |
| `GeoSphere001` / `M_charInfo_wall` | 1028 / 5400 | 86 / `ForwardOnly` | 全部 POSITION float32 原字节、全部索引顺序相等 |
| `ShadowPlane` / `M_CharInfo_ShadowReceiver` | 121 / 600 | 105 / `ShadowReceiver` | 与游戏原 Plane 全量相等 |

已导出原 mesh 的 positions/normals/tangents/colors/UV0–3、indices/submeshes，原 Renderer/Material/Shader/Texture PPtr 与全部源材质属性。五个 draw 的 VB layout/offset/stride 和原始 CB 切片另存。几何身份比较读取 backing `.buf` 的真实 offset，不能用 `.txt` 打印的部分顶点行代替；原始顺序无需旋转、重新匹配或翻转三角形。

原 `Mesh` parent 的 position=`(-1.9700003,0,-1.5599998)`、rotation=`(0,-.0914292,0,.9958116)`、scale=1；结合四节点原 TRS 和原 Lua CharInfo root translation=`(-300,300,-300)`，与五个 draw 的 captured objectToWorld 最大绝对差 `1.396389e-5`。这项是浮点矩阵一致性，不宣称逐字节相等，也不使用画面拟合来替代原变换。

## 原始程序与参数关联

原 Shader 对象、inline blob、native entry 和 parameter entry 由序列化 slot/row 直接关联；所选原 DXBC 的 3dmigoto FNV64 同实际 VS/PS hash 一致。

| event | 原 Shader | VS / PS runtime FNV64 | native / parameter |
| ---: | --- | --- | --- |
| 53 | `HGRP/Lit` | `c00d350fffbf007c` / `aba2414cfa1f268a` | 467/0、468/0、469/1、832/0、833/0、834/1 共用同一对代码 |
| 54 | `HGRP/Effect/VFXDistanceField` | `b3d90b261d528645` / `3b49b70e0c131597` | 18/13 或 19/13 |
| 86 | `HGRP/Effect/VFXBaseV2` | `0b2c21d04a1299b5` / `50d5e538409d32dc` | **2149/698 唯一** |
| 87 | `HGRP/Effect/VFXDistanceField` | `b3d90b261d528645` / `986fa44907a0e15a` | 8/3 或 9/3 |
| 105 | `HGRP/CharacterNPR_ShadowReceiver` | `a94ba6c724889352` / `62949e6e6656810e` | **3/1 唯一** |

地面 9/19 含源材质有效 `_APPLY_COLOR_BANDING_DITHER`，8/18 不含，但代码和 parameter 相同。外球也有无效于所选代码的 keyword 候选。报告保留全部候选；hash 不能区分这些候选，不能选一个编号后声称唯一运行时 keyword 已证实。

共有 **9 份唯一原 VS/PS**（event 54/87 共用 VS），均已反编译并生成 `ExactSymbolHLSL`。6 份所选 parameter record 包含原 `UnityPerDrawArray` struct，所有 descriptor 尾部均精确消费到末尾；9 份代码的实际 b/t/s 声明均成功映射原名。符号重命名可反向逐字节恢复原反编译文本。系统 `d3dcompiler_47.dll` 离线编译 9 对命名前后 HLSL，所有非 `RDEF` 块的原字节相等（含 SHEX、输入输出签名、STAT）；`RDEF` 的资源名称本来就改变。这只验证重命名未改变编译指令，不是原 DXBC 与重编译程序的 GPU 等价验收。

所选 PS 原 DXBC SHA256：

| event | SHA256 |
| ---: | --- |
| 53 | `0F4DFE669D4642DDD48C29C571B24DA0BAF56E1D121F7CCD1C21A77B476F954A` |
| 54 | `20B7CAF186A6CFA565F2B6BFDD7505E25CA8960D0C4EA7370AD0BF1C2CAD9154` |
| 86 | `F8849E812223C15F5099686A703E37929432A9C621DCB89538FEC81FE3E7271E` |
| 87 | `088CECC8554D97202E56F504277A643A790F0089C315ADA560C6DFB3C118D4C0` |
| 105 | `5AEBA88D729049446AA358D48A6B66D5A69F033F03BC433043D937B03A76697D` |

## 原材质属性与真实线性 CB 值

五个实际 PS 的 `UnityPerMaterial` 已按 capture `first_constant*16` 读取原 pool，并保存原 CB bytes、offset/size、float32 与 uint32 位解释和字段布局；所选可见字段数分别为 20、12、43、12、7。全部源属性另保留（墙 246 floats/41 colors；地面 30/2；receiver 5/2；外球 382/46），不能将所选程序没有使用的源属性删除后称为完整材质。

| 参数 | 序列化源值 | 061736 实际 CB 值 | 结论 |
| --- | --- | --- | --- |
| 墙 `_TintColor.rgb` | `.9169811` | `.821434497833252` | 与 RGB sRGB→linear 数值变换误差小于 `1.4e-7` |
| 地面 `_TintColor.rgb` | `.90188676` | `.791151165962219` | 与 RGB sRGB→linear 数值变换误差小于 `1.3e-7` |
| receiver `_ShadowColor.rgb` | `.6981132` | `.445306181907654` | 与 RGB sRGB→linear 数值变换误差小于 `4.3e-9` |
| receiver `_CapsuleAoColor.rgb` | `.24999997` | `.0508760772645473` | 与 RGB sRGB→linear 数值变换误差小于 `1.2e-9` |
| 地面 `_BlendTint.a` | **`.043137256`** | **`.0117647061124444`**（54 与 87 均相同） | 实际运行时差异；不自动推导原因，不用源值覆盖 |
| 墙 `_MainTexUVRotateMat` | `(1,0,0,1)` | `(1,-0,0,1)` | 仅 signed-zero 字节差异 |

receiver 的 `_DisableSceneShadow=1`、`_DisableCharacterSelfShadow=0`、`_CircleFade=1`、`_CircleFadeDistance=1.257`、`_CircleFadeSmoothness=2.141` 均与源 float32 字节一致。源 Color 不应直接作为已经线性化的 GPU 值上传；同时也不能把所有源/runtime 差异都自动解释成色彩空间转换。

## 原纹理和缺项

| 原纹理 | 原块 / mips / bytes | 实际采样格式 | 原 payload SHA256 |
| --- | --- | --- | --- |
| `T_D_CharWall` | BC7 / 12 / 5,592,432 | event86 t0 `BC7_UNORM_SRGB` | `FFBAF2F9814463A4082DEBC94E61D2E85A5ECBB4F12BF05E5F2B983277384F53` |
| `T_D_CharFloor` | BC7 / 12 / 5,592,432 | event54/87 t1 `BC7_UNORM` | `09155D8E3B19BEC5AB9A22F1D5D7E615B4018076048453F2972EDAFFA4947405` |
| `deco_charInfo_floor_output_1` | BC7 / 1 / 4,194,304 | event54/87 t0 `BC7_UNORM` | `14508ABECF45AB78EC485621A33C41EC6818FFEFC662B2EF7331321F01D3797E` |

三个 payload 保留原 GPU 压缩块、原 mip 顺序和每级 offset/length，没有 decode、Y flip、remip 或重压缩。独立 header exporter 对 52 textures/13 materials 零解析失败，三张原 header 均精确消费原对象；原 wall color_space=1、两张 floor=0，与所选实际格式一并保留，不只依赖名称推断。

外球 `_MROMap` 的 `T_default_mro_MRO` 原 header/PPtr 已解析：4×4 DXT1、1 mip、8 bytes；`CAB-d29c4e95cbb3b4d25d7f11ebc90d49ca.resS` 不在当前闭合输入中。通用模型导出器因此失败，失败报告保留；四个 mesh 已由独立原数组导出成功。**没有伪造默认 MRO，也没有把导出器失败误判成 mesh 缺失。**

061736 只有纹理 descriptor，没有纹理图像 payload。原源纹理 SHA 与运行时资源 FNV/hash 是不同证据，不能仅凭尺寸/格式、槽位和资源名就声称 live pixel payload 相等。

## ShadowReceiver 与脚底 AO 的真实接口

event105 的原名映射为：t0=`_CSMShadowmapTex`（1×1），t1=`_CharacterShadowmapTex`（4096×2048），t2=`_CloudShadowTex`（4×4），t3=`_ASMShadowmapTex`（1×1），t4=`_ABLutTex`（256×1 RGBA8），t5=`_VisibilitySHRT`（1280×800 RGBA16F）。CB 还包括 `ShadowData`、`_LightDataBuffer`、`VisibilitySHConstData`，不能只用一张通用阴影图代替这些输入。

原 PS 在屏幕 UV=`SV_Position.xy * _ScreenSize.zw` 采样 `_VisibilitySHRT` 的四通道，使用 `_ABLutTex`、`_ABParams`、`_FHatParams` 解码可见性 SH 形式的数据；最后得到的遮蔽系数混合 receiver RGB 与 `_CapsuleAoColor.rgb`。这条消费链直接存在于原 PS（`ExactSymbolHLSL/draw105-ps.hlsl` 的 415–469 行）。它是脚底暗部的具体输入合同，不能直接将普通 SSAO 的单通道权重改名为同一数据。

此轮只保留接口与证据，尚未闭合 SH/胶囊 AO 的 producer、编码、深度/法线/像素身份、atlas/filter、混合状态或同帧图像；继续遵守暂缓投射阴影的优先级。Ho 的 CharacterShadow/GTAO/Contact 是否可复用，要逐项确认原输入语义，不能因名字接近就宣称已适配。

墙 event86 还保留 `_InkWashDistortNoiseTex` t1（源 PPtr null、`_InkWashDistortIntensity=0`）；地面 event87 有 `_IntegratedLightScattering` t2，capture 有绑定但无图像 payload。这些应作为外部管线接口保留，不能为通过场景搭建而生成伪造纹理。

## 可复算证据与后续接入

本机原始资产、完整 JSON、DXBC/HLSL、CB 和脚本留在忽略研究目录：

```text
D:/ZMD_unpack/work/live_capture_20261114/stage-ground-audit-061736/
```

`stage-consumer-dto.json` 是下阶段原几何/材质移植的统一入口；其中保留原 TRS/PPtr、全部 mesh 文件引用、五 draw 的 VB layout、CB 原窗口、真实线性/runtime 值、全部程序候选和外部资源接口。`source/stage-source.json` 保留全源属性，不要求继续使用 XIYAG 舞台近似。`close_selected_stage_reflection.py`、`compile_selected_stage_symbols.py`、`build_stage_consumer_dto.py` 可在隔离目录重算；原 assets/程序不分发进 UPM。

| 证据文件 | SHA256 |
| --- | --- |
| 原 061736 log | `C87488A79223DE01DC635311DF40344174714399FF22A251A8855733312E7873` |
| `source/stage-source.json` | `80EDAF543EE2754E47566283DF1F8332695C2A6889FF9271D065B3CB7D27A6FE` |
| `stage-frame-audit.json` | `5988E7E00FA2C595ADA6E7AA7E1C7ACF6C203ADBF4DA45836CBE7DD141E182C1` |
| `stage-consumer-dto.json` | `2FFD11880827A4436585397BA8B1DD31A6715D095CDB839241A23BD13E10D4C6` |
| `selected/ExactSymbolHLSL/exact-symbol-report.json` | `330BF333BC5362CA963A6017AC70CE1B7474BD78C8554A9E835265BB02804F3F` |
| `selected/CompiledValidation/compile-validation.json` | `464717675953AAE85AEF2E1EE8462B7270CCCDE6BD9019F899E3760DD5BEC6BA` |

下阶段先接原四 mesh/材质消费者和实际运行时参数，再补原状态与同机位图像对照。原算术/原资源/真实预览/GPU或视觉等价仍分别验收；本次 evidence PASS 不能作为整景或材质最终验收。

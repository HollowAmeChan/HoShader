# 原生角色场景输入合同：固定捕获姿态的逐位证据

2026-11-15，固定姿态输入验收记录。原 `FrameAnalysis-2026-11-15-061736` 的角色 PreGBuffer draws42–49 已完成两层独立验收：未修改原 VS DXBC 与最小迁移 VS 的 native StreamOutput 全组件逐位相等；Unity 实际 Mesh、原始 CB 和 structured palette 绑定产生的全部原 VS 输出位值也逐位相等。**该结论只覆盖这组固定捕获输入，尚不接受最终材质画面、动画或完整展示场景。** 原先笼统的“原 VS / Unity physical varying 完全未验收”已不适用于本组输入；其他姿态、程序与生产链仍须单独验证。

## 输入与资源合同

当前实现仍是隔离 Research candidate。V5 复用 `EndfieldNativeSceneInputCandidateV3` 的真实 Mesh/原始缓冲上传和 `Record(CommandBuffer)`；它不会注册相机、自动创建 Renderer Feature 或发布跨相机有效标志。调用方显式绑定五 MRT、纯深度 D32S8、viewport、Cull/invert-culling，并负责命令顺序与 GPU 完成后的释放。

输入必须来自逐 draw 的原 IA，不能套用统一 Body 布局，也不能传入已经由 Unity 蒙皮的 FBX Mesh。原 POSITION、packed NORMAL/TANGENT、UV、weight/index 的存储位型与格式须保留；不得额外 normalize 法线、补造 previous pose 或隐式替换矩阵。原 palette 为 stride16 的 `StructuredBuffer<uint4>`，包含完整 current/previous 区段；全部 stage CB、实例索引与 palette bases 保留捕获原值。当前只验证单实例、instanceID/baseInstance 为0；Animator 到原 raw CB/palette 的动态转换未验证。

原 IA 全部53个声明通道已按实际 header/slot/stride/offset 审计。V4 修正六个来源错误：42 的 TEXCOORD4、weights、indices，43 的 TEXCOORD4，以及48的 weights、indices。42/43 的 TEXCOORD4 实为复用 UV0 的 float2；42/48 的 weights 来自 stride0 常量 `FF000000`，indices 是独立的 UInt8 通道。旧输入会使42/48原 VS 输出显著失配；43的错误来源在本姿态未激活数值差异，不能借此宣称所有分支都覆盖。

V5 只给 VS 的 float output globals 和对应 output-struct 字段添加 `precise`，恢复原 MAD 顺序；wrapper 只另取唯一 V5 shader 名称。PS、修正后的 IA、CB、palette、indices、纹理绑定及受控状态不变。MRT0为 `B10G11R11_UFloatPack32`，MRT1/2/3为 `A2B10G10R10_UNormPack32`，MRT4为 `R8G8B8A8_SRGB`；全深度为 `D32_SFloat_S8_UInt`。58输出全尺寸R32深度副本，68输出半尺寸D32S8的2×2 minimum。原编码 motion 不能替换成普通 URP velocity，原 packed normal/metadata 不能直接当作常规法线贴图。

## 实际通过的范围

Native gate 直接执行两份未修改原 VS DXBC，并对照迁移候选。8 draws分别覆盖 captured IA / split IA、indexed / all-vertices、original / candidate及两种不同NaN预填：共128次D3D11 draw、64组比较。独审重读170,239,936 bytes SO和205,073,184 bytes实际GPU上传回读；所有声明组件按uint32位型完全相等，float有限，SO统计与两次预填结果一致。旧候选即使只有微小浮点差异也保持失败；阈值未放宽。

Unity physical gate调用同一 V5 VS entry，使用真实V3 Mesh创建和 `SetConstantBuffer` / palette绑定。仅诊断 indices改成0…N−1的points；原 `SV_Position` 保留为比较payload，另用精确二进制grid位置输出到七张uint4 MRT。独立32,768-point控制先证明七MRT、固定原始行序、负零/NaN位模式和完整覆盖；不从原expected拟合或自动翻转行序。之后每组原输入在两种实测不同preclear下各执行一次。

| 原draw | 顶点数 | 每顶点原输出组件 | 两次原组件比较word数 |
| --- | ---: | ---: | ---: |
| 42 | 276 | 19 | 10,488 |
| 43 | 508 | 19 | 19,304 |
| 44 | 27,314 | 23 | 1,256,444 |
| 45 | 7,811 | 23 | 359,306 |
| 46 | 1,807 | 19 | 68,666 |
| 47 | 3,424 | 23 | 157,504 |
| 48 | 1,548 | 23 | 71,208 |
| 49 | 7,900 | 23 | 363,400 |
| 合计 | 50,588 | 全部声明组件 | 2,306,320 |

Unity V2实际exit0、1个独立控制draw和16个原输入诊断draw。独审重新核验437项文件身份及231份整数MRT raw，共121,110,528 bytes；全部原组件、121,904个padding words、instance/vertex metadata、11,847,136个背景words和重复结果均零差异。uint4纹理读回经纯整数 `Texture2D<uint4>.Load → RWStructuredBuffer<uint> → ComputeBuffer.GetData`，helper DXBC无浮点转换，已知位模式控制也实际通过。V1因Unity不支持该uint4格式的texture AsyncGPUReadback而在首次控制读回停止，0个角色draw/0份raw；失败现场和V1源均保留。

V5原五MRT/深度桥也已实际exit0：649,662个角色深度像素，native depth有限且在D32范围，normal metadata与36/52 stencil分类无差异，全尺寸58copy和半尺寸68min逐位正确。它是资源/数据关系检查，不能代替原PS/三角形光栅化或完整画面的对照。复用的旧V3 checker仍写有 `originalVsGpuParity=false` 和历史limitations；原报告不改，本页新的VS结论由下列独立native与Unity varying审计给出。

## 固定证据

路径相对 `Tests~/ZMD_URP/`；均为已落盘原始字节的SHA256，非视觉相似度分数。

| 证据 | SHA256 |
| --- | --- |
| `Research/NativeCharacterVsParity_20261115/prepared-v1/ia-correction-evidence-v1.json` | `066B26C446AC85BFB0C40327D8EBBD3968B7E55FDBB271D776EC90D9BC45163C` |
| `Research/NativeCharacterVsParity_20261115/IndependentPrecisionAudit-v3/independent-actual-audit-v3.json` | `9D4742B16B251F8B52A2F28B61C3D5C42CB200C680C97535830C143A44FB01FE` |
| `Research/NativeSceneInputProducerV5_20261115/prepared-v1/scene-inputs-v5.json` | `FA28B40B8E745AD331CD8AD62568F55E751C43E563234637345EDF1A1C4F00AB` |
| `UnityProject/TestResults/NativeSceneInput-20261115-122518-536-v5/actual-scene-input-report-v3.json` | `F5402016ACC7305DC895273316162BDC1CB03076CF5F1A9CBCEE1D7518E7626F` |
| `Research/NativeSceneInputProducerV5_20261115/IndependentActualAudit-v1/independent-actual-input-audit-v5.json` | `EBF7DD7999843AE7FB465E25AABD2FF140D5A10255121FFF2C12A8283D0CDBEF` |
| `UnityProject/TestResults/NativeUnityCharacterVarying-20261115-123711-437-v2/actual-unity-varying-report-v2.json` | `C9A47C2412DC0B43FE3670D7670A3A79B877AEA3B96EB5104350B426160106B5` |
| `Research/NativeUnityCharacterVaryingV2_20261115/IndependentActualAudit-v2/independent-actual-v2.json` | `C501E6CF705B7BAF2C7A27E80B643B337AE4A23B726386EB9551CC8CA3BBD12A` |

## 仍须验收

本次闭合的是这组原始输入到原VS全部输出的固定姿态合同。它不接受原PS在真实三角形插值/导数/纹理LOD下的全图输出、未知live sampler/state-object、捕获外姿态/keyword/角色、动态raw current/previous palette转换或跨帧history。轮廓50–52、原墙地/角色caster与receiver、VisibilitySH/role-shadow等真实场景输入及相机调度应分别对原程序验收；这些结果不会由本页自动继承。最终灯光、材质、后处理、动画展示场景与同帧游戏画面对照仍是独立验收目标。

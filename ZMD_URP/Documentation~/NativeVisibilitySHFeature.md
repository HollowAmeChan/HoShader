# 原生 VisibilitySH 专用 Renderer Feature

2026-11-15。`EndfieldNativeVisibilitySHRendererFeature` 位于可选的
`HoShader.ZMDURP.Universal` 程序集，调度现有的原生 event69 胶囊 SH raster。
基础角色材质仍不依赖任何自定义 Feature。它输出原始四分量 SH 系数，
不是标量 SSAO，也不直接把相机颜色压暗。

## 已通过的实际链

本次使用原始角色42–49的完整网格、纠正后的逐 draw IA、原始贴图、CB与
palette，在 Unity 中重新绘制真实 preGBuffer。随后把同一 GPU 对象的
full-depth copy、packed oct normal 和已填充的 half D32S8 直接交给
生产 `EndfieldNativeVisibilitySHRaster` 与本 Feature。没有把 SH 结果
经 CPU 上传回去冒充生产者。

最终审查版本 V2 在隐藏 Unity 6000.3.15f1 / D3D11 / Linear / RTX4060
实际运行，编译消息为空：

| 检查 | 实际结果 |
|---|---|
| 原角色 preGBuffer | 8个完整draw，649,662个depth覆盖像素 |
| source58 copy / source68 minimum | 全部depth位型精确；stencil保持 |
| 原始69 DXBC对照 | 同输入、同7个CB窗口、原sphere/LUT；整张RGBA16F精确 |
| Feature输出 | 8,192,000 bytes / 4,096,000 FP16分量，0差异 |
| 显式下游RenderGraph读取 | 同样8,192,000 bytes，0差异 |
| 当前相机调度 | 3次真实render request，只有1次Feature记录；5个imports |
| 其它相机 / 未Arm的相机 | 不消费submission，不发布有效product，不改SH |
| 重复Arm | 拒绝，保留原待处理submission |
| 设置清理 | 还原原pipeline、quality、MSAA与SRP batcher设置 |

最终V2的直接raster、Feature和下游共24,576,000 raw bytes均独立复核。
V2与V1的真实depth、normal、half-depth/stencil和所有原程序常量逐字节
相同后，才复用已经实际运行的原始69 oracle；没有把旧解析球/墙夹具
作为新真实输入的预期值。

## 输入与所有权

调用方先将 Feature 加到 URP17 renderer，再为目标相机创建
`EndfieldNativeVisibilitySHSubmission`。构造函数显式接收以下输入：

| 输入 | 合同 |
|---|---|
| full-depth copy | 2560×1600，线性R32_FLOAT，单mip，真实source58语义 |
| oct normals | 2560×1600，原R10G10B10A2_UNORM packed数据 |
| half depth/stencil | 1280×800，真实D32S8；调用方已生产depth和stencil |
| SH output | 1280×800，线性RGBA16F；不得与输入alias |
| Log-SH LUT | 原256×1线性RGBA8，单mip，已验证LinearClamp策略 |
| sphere | 原79顶点/336索引，完整submesh/bounds元数据 |
| raw constant windows | 按Transform、Global、SHConst、Capsule顺序：1536、3328、256、6400 bytes |
| winding与prior invert | 显式原native front及调用方原先的invert-culling状态 |

构造函数复制常量到自己拥有的buffer，并创建不拥有底层纹理的RTHandle
wrapper。调用方保有纹理、mesh和submission，直至实际GPU执行和所有
reader结束。相机、目标格式或mesh后来失效，会在Arm和登记前再次拒绝。

在每次需要执行的相机render之前调用 `submission.Arm()`。Feature在
`BeforeRenderingOpaques` 登记一条unsafe RenderGraph pass：四个输入
声明Read，SH声明Write，保持halfDS不变，只清SH颜色，再绘制原十胶囊。
Feature在finally恢复显式prior invert-culling状态。

后续同一图内的receiver从 `frameData` 取得
`EndfieldNativeVisibilitySHProduct`，检查 `IsValid` 和相机身份，再把
`Coefficients` 声明为Read。handle只属于当前图，不能缓存给下一帧。
此Feature不设置全局valid，不合成floor，不替换相机颜色，不把同一
份AO贡献同时乘到材质和后期。

当前常量是构造时快照；骨骼、capsule或相机CB发生变化时必须提交新的
正确常量/资源。重复Arm旧对象不会更新这些数据，不能据此声称动画胶囊
已经恢复。动态数据上传和跨相机资源关联仍需独立生产者。

## 异常恢复

未被相机取走的Armed submission可 `CancelPending()`；正常执行完且
GPU引用结束后可 `Dispose()`。登记后的图仍可能引用imports，期间
Dispose会拒绝。

若拥有该图的renderer在记录回调之前失败，调用方必须先确认renderer
已经丢弃/展开该图、所有可能引用imports的GPU任务均已结束，才能调用
`AcknowledgeDiscardedGraph()`，随后Dispose。此方法是显式所有权确认，
不会替调用方取消RenderGraph或等待GPU，也不允许把失败submission重新Arm。
正常三次render是真实执行；四项失败所有权协议检查使用明确标注的
状态模拟，**不代表已实测引擎内部的异常RenderGraph恢复**。

## 仍未验收

本次输入仍是固定捕获姿态、角色only和显式受控的half stencil73。
原日志没有给出该half-stencil的清理/分类来源；不能把73称为已恢复的
场景语义。该实验没有地板54、外球53、outline50–52，也没有动态骨骼到
capsule的CPU repack。原105/floor receiver、脚与地板接触AO、真实带动作
整景和原游戏最终像素仍待接入；输出非零和逐raw精确均不能替代这些项。

## 本机可追溯证据

下列相对路径以 `Tests~/ZMD_URP/` 为根。原模型、纹理、GPU输出及研究
脚本保持在Git忽略的隔离目录，没有放进UPM扫描范围。

| 证据 | SHA256 |
|---|---|
| `Research/NativeVisibilityFeatureV1_20261115/candidate-delivery-v2.json` | 见该清单内逐文件锁定身份 |
| `Research/NativeVisibilityFeatureV1_20261115/actual-feature-config-ready-v2.json` | `EE77C1F552D40019C8BA0A5CAE6BC254CD7EAC1B133943744A08557096B6E3DE` |
| `Research/NativeVisibilityFeatureV1_20261115/independent-feature-actual-audit-v2.json` | `8257FC7154AD0C27B9BB7DA28431286D9CDCB54C65E251F1FF5A2E4D85782BD0` |
| `Research/NativeVisibilityFeatureV1_20261115/IndependentActualAudit-v1/independent-real-input-visibility-audit-v1.json` | `E2D14B0B4D170FB667D2C3B1E2C8941236F1D97D172ECB83DF031C9D4A2051D5` |
| `Runtime/Universal/EndfieldNativeVisibilitySHRendererFeature.cs`（相对UPM根） | `536D20E79124327B39931066EB8A04A96571B15830E8DF2CF04FB5F08F008965` |

实际报告位于
`UnityProject/TestResults/NativeVisibilityFeature-20261115-123549-809-v2/actual-scene-visibility-feature-report-v2.json`。
入口为隔离导入的
`HoShader.ZMD.Research.EndfieldNativeSceneVisibilityFeatureActualCheckV2.Run`，
显式参数 `-endfieldSceneConfig <上述V2配置>` 与
`-endfieldSceneOutput <不存在的新目录>`，使用 `-batchmode -force-d3d11`。
旧失败和V1输出完整保留。

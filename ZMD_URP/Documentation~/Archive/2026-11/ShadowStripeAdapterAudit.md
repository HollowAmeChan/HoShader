# 面罩投影条纹与 URP shadow adapter 审计

2026-11-14。**尚未闭合原版阴影还原。** 本轮默认 14 组同姿态 GPU 对照已定位：当前预览脸部的大条纹主要由可见的 `cloth_03_lod0` 面罩主体进入 URP 主光 shadow caster 后产生。它不是仅凭截图猜测的脸部 self-acne，也不能用“把 bias 改小”“把面罩隐藏”“关闭阴影”作为原版恢复的验收依据。

本审计只处理当前 adapter 的污染归因。它没有证明 URP shadow producer、caster 列表、深度采样或投影边界与终末地原版一致；清除条纹也不自动代表原版正确。

## 证据身份与固定条件

隔离工程目录为 `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/UnityProject`。捕获由独立 `HoShader.ZMD.Tests.EndfieldShadowBiasCapture.Run` 完成，未修改生产 shader，未保存 scene、pipeline 或材质资产。进程已退出，本轮没有同时启动其他 Unity/GPU 实验。

| 项目 | 身份 |
| --- | --- |
| 原始捕获目录 | `TestResults/ShadowBias/20261114T103956081Z` |
| 原始报告 | `shadow-bias-caster-diagnostic.json` |
| 原始报告 SHA-256 | `D8AC282668BECE9FECB4590F40AD4B63E0AB17A80E96148B584601B463F8CF12` |
| 捕获 UTC | `2026-11-14T10:39:56.0780031Z` 至 `2026-11-14T10:40:17.8630104Z` |
| 独立 C# 源 SHA-256 | `E91574695158CF4DF67A72E394F20266947394CE1A6102CBA662C84A39B99639` |
| 固定骨骼／renderer 矩阵 pose SHA-256 | `AC8A933D7380E41E244DF626077FCC2C9D69DD0C8453D6549721F48CD7E83D59` |
| GPU 结果 | `captureComplete=true`、`assetFilesUnchanged=true`、`allPosesUnchanged=true` |

第 01 组使用 scene 保存相机，尺寸 1333×1000。第 02–14 组使用固定 ActiveClosePortrait，均为 1000×1000，逐组 view/projection 矩阵完全相同。全部 14 组在捕获前后保持同一 pose hash；renderer 的 `enabled`、接收阴影与材质状态不变，仅按组改变 casting mode、临时 LightData 与临时 pipeline 设置。原始图像没有采样动画或在组间恢复成另一个姿态。

每组保存完整线性 RGBA32F raw、FLOAT EXR 与显式 gamma PNG。这里的 float 是相机 pipeline／后处理之后的线性目标，不能冒称原版 pre-tonemap HDR。CPU 独立解码证明全部 14 个 raw／EXR 有限，并且 EXR 整幅、每分量精确等于 raw；只允许报告记录的垂直行序转换。PNG 只用于可视检查，不参与线性数值误差。

历史 input 原字节已冻结，今后重建 live Assets 不需回滚即可重算：49 条 `report.inputs` 加上静态审计额外 4 条来源，共 53 条。映射为 `Research/ShadowStripeAudit_20261114/shadow-bias-frozen-inputs-20261114T103956081Z.json`，SHA-256 为 `31C9CA25B0DCA96D8BED69F81FF308F8158126DCD5FB187340CE6603FC679846`。冻结目录在 `Tests~` 中，不被 Unity 扫描；它只是本机历史输入快照，不是 UPM 分发资产。

## 已证明的 bias 来源配置问题

捕获时保存 scene 的唯一 enabled directional light 只有 Transform＋Light，没有 `UniversalAdditionalLightData`。Light 序列化为 `.035 / .15`，pipeline `PreviewURP.asset` 为 `1 / 1`。实际 URP 17.3.0 `InitializeShadowData` 的选择条件是：

```csharp
if (data && !data.usePipelineSettings)
    // 使用 light.shadowBias / light.shadowNormalBias
else
    // 使用 urpAsset.shadowDepthBias / shadowNormalBias
```

因此旧 Builder 写入 Light 的 `.035/.15` 没有生效；旧日志若据此暗示实际 shadow bias 也是 `.035/.15`，就是配置／观测错误。第 02 组 legacy pipeline `1/1` 与第 03 组显式 per-light `1/1` 的整幅 RGBA32F **逐位完全相同**，两者 raw SHA-256 均为 `24B8327B3104187CC8FB1B12B7593D71B1E6D2B29EFD37AF77EF7A210F1B4F0C`，实跑支持了这一源码预测。

第 04 组真正使用显式 per-light `.035/.15` 后，图像发生变化但大条纹仍然存在。配置 bug 已证实；“修正成较小数值即可恢复原版”已被这轮图像否定。

URP 对 directional light 以 `texelSize=(2/projection.m00)/resolution` 将两个 setting 换成负的世界偏移，再由 `ApplyShadowBias` 沿 light direction 与法线作用。setting 不是直接的米数。当前 fixed hard 条件为 2048、shadowDistance=12、1 cascade、softSupport=false。

`Shader.GetGlobal` 观察到的 `_ShadowBias` 为：

| 显式 setting | observed `_ShadowBias.xy` |
| --- | --- |
| `1/1` | `(-0.006769935134798288, -0.006769935134798288)` |
| `.035/.15` | `(-0.0002369477297179401, -0.0010154902702197433)` |

这里只能称最后观察到的 global，不能把它提升成已抓取的最终 key-light caster draw 常量。本轮未从 global 获取到主 shadowmap RenderTexture，因此最终 GPU depth format 不可用。源码请求 16-bit depth 不等于已验证实际 D16 backend format。

## 14 组 caster 对照的归因

全部默认条件均保持 shadow 开启及面罩可见。`visor-no-cast` 只关闭投影，不隐藏面罩；`only-*` 只保留对应原本有效 caster，其余 renderer 保持可见、接收阴影。

| 组号 | 操作 | 对大条纹的观察 |
| --- | --- | --- |
| 02／03 | legacy pipeline 1/1／显式 per-light 1/1 | 完整图像精确相同，均有条纹 |
| 04 | 显式 `.035/.15`，原 caster 列表 | 条纹仍存在，位置／强度改变 |
| 05 | `1/1`，visor 不投影 | 大条纹消失，面罩仍可见 |
| 06 | `1/1`，face 不投影 | 大条纹仍存在 |
| 07 | `1/1`，只保留 visor 投影 | 重现大条纹 |
| 08 | `1/1`，只保留 face 投影 | 无该大条纹 |
| 09–12 | `.035/.15` 下重复 05–08 | 同方向支持面罩投影归因 |
| 13 | `1/1`，只保留 cloth03 面罩主体投影 | 与 07 整幅 RGBA32F 精确相同 |
| 14 | `1/1`，只保留 cloth05 的原有效投影 | **enabledCasters=0**，不是有效阳性 caster 对照 |

cloth05 在保存 scene 原本 `enabled=false`。本轮严格保留 visibility，所以不能声称 case 14 测出了启用的 shadow card 行为，也不能将删掉 cloth05 当作当前条纹修复。第 07 与 13 组 raw SHA-256 同为 `F7620339CBCE2750B97DC88969BB38D537E920D98B57CE20DE32117B0CD2636D`，逐分量数组比较也为完全相同。

## 固定下脸区域的成对数值

区域取显示图像左上角原点、半开矩形 `(355,365)–(430,390)`，共 1,875 像素；先在原 portrait 选择，再固定用于全部 13 个 portrait。它是固定下脸图像框，不是 object-ID 或 skin-only mask。较大的 faceViewport 投影框包含面罩／头发，不能把其均值称作纯皮肤残差。

下表由原始 float32 RGBA 数据计算，raw bottom-up 行序只做一次垂直翻转来对应 PNG 坐标；float32 绝对差用 float64 累计均值，无 epsilon、无阈值。单位是当前相机线性目标值，**不是原版游戏 fidelity 误差**。

| 对照 | meanAbs RGB | maxAbs RGB | RGB 改变像素 |
| --- | --- | --- | --- |
| 02 ↔ 03：来源选择等价 | 0 | 0 | 0 |
| 03 ↔ 04：真正改小 bias | 0.0824349124 | 0.7164420485 | 848 |
| 03 ↔ 05：去 visor cast | 0.3406711715 | 1.4917570353 | 1,472 |
| 03 ↔ 06：去 face cast | 0.0285792936 | 0.7358934879 | 257 |
| 07 ↔ 13：visor 与 cloth03 | 0 | 0 | 0 |
| 07 ↔ 08：only visor 与 only face | 0.3573899388 | 1.4917570353 | 1,558 |
| 05 ↔ 08：无 visor 与 only face | 0 | 0 | 0 |
| 04 ↔ 09：小 bias 下去 visor cast | 0.4208999860 | 1.4917570353 | 1,795 |
| 04 ↔ 10：小 bias 下去 face cast | 0 | 0 | 0 |
| 04 ↔ 11：小 bias 下 only visor | 0 | 0 | 0 |
| 04 ↔ 12：小 bias 下 only face | 0.4208999860 | 1.4917570353 | 1,795 |
| 09 ↔ 12：小 bias 下无 visor 与 only face | 0 | 0 | 0 |

这些数值与原图／接触表一起支持当前大条纹主要来自 cloth03 的 URP 投影。case 03↔06 非零也说明不能宣称完全没有 face self-shadow 贡献。此阶段只定位 caster 来源，尚未将机制进一步唯一归因于 depth precision、alias、normal bias、网格几何或原版材质／caster state 的某一项。

## 排查过但尚不能替代原版 producer 的内容

当前生产 caster 的光向量、normal transform、bias 与近面 clamp 顺序和 stock URP 一致：`_LightDirection=-localToWorld.column2`，没有额外反向；世界 normal 默认归一化；世界 position/normal 经过 `ApplyShadowBias`、`TransformWorldToHClip`、`ApplyShadowClamping`。receiver 以 per-fragment float3 世界位置计算 `TransformWorldToShadowCoord`。静态检查未发现额外反向、错误单位乘法、漏归一化或误插值 ShadowCoord 的明确 bug。单 cascade 不支持把条纹解释成级联接缝。

实际项目 URP cache 与 `HoUrp17.3.0` 的 `Shadows.hlsl`、`ShadowCasterPass.hlsl`、`ShaderVariablesFunctions.hlsl`、`ShadowUtils.cs` 逐字节相同。这只是当前 adapter 的实现核对，未验证原模型每个 normal 或原版 shadow producer。

历史 `ShadowAdapter` 的 soft／分辨率对比混合了采样与 bias：无 AdditionalLightData 时 GetShadowBias soft fallback 为 Medium、kernelRadius=2.5；提高分辨率同时减小同 frustum 下的世界 bias。不能把历史 2048 soft 更亮或更平滑直接解释成原版恢复。更改 shadow distance 的组还改变了 frustum。

历史 `EndfieldWholePs-20261114T0945Z` 的 portrait 在 stage0，旧 no-scene-shadow 在 stage11，中途 stage1 已 `Sample(1.5f)`，不是严格同姿态 on/off。旧 without-visor 一次改变 visibility 与 casting，也不是 cast-only。本轮 14 组消除了这两项混杂。

## 尚未执行的后续实验与验收门槛

独立脚本支持、但本轮**没有运行**的扩展 15–18 组：High PCF `1/3.5` 以保持 world-bias 系数、High PCF `1/1`、8192 hard `4/4` 以保持系数、8192 hard `1/1`。实际 light fitting 的 projection 仍需独立验证。不能把未执行组列为 PASS，也不能通过这些局部比较替代原版 shadowmap／caster／sampler 的闭合。

父任务计划的最小 Builder 修正是显式建立 LightData 并固定 per-light `1/1`，保留已测 baseline、消除无效 `.035/.15` 字段误导；同时将 no-scene-shadow 调到 stage0，同 pose、同镜头、恢复 visor 后捕获。**本文件未宣称该新 Build 已运行或已解决条纹；新 Build 的读回应单独补记。**

验收仍需闭合原版主阴影 producer 的 light-space 参数、caster 选择／state、bias 与比较采样；与原版可比参考的脸部投影边界／接触关系；至少多个 pose／视角及面罩与脸间距变化。仅得到干净脸部、跑通受控快照或无编译错误，均不足以验收完全材质还原。

## 本机复算与可视核查

本机 Research 根为 `D:/Unity_Fork/HoShader/Tests~/ZMD_URP/Research/ShadowStripeAudit_20261114`。其中：

| 文件 | SHA-256 |
| --- | --- |
| 原始静态审计 `shadow-stripe-cpu-audit.json` | `964503C56EC45AF6F50F04CD12D883907D72DABA9BB58A4081473087957E92E3` |
| 完整 CPU 读回 `shadow-bias-readback-20261114T103956081Z.json` | `CE9357D990A336440930D57CF505ADD6D3F2FF1DC525306217D0095A04A7992E` |
| 成对 CPU 读回 `shadow-bias-pairwise-20261114T103956081Z.json` | `6E1896528A9E5DB203031B849DC211988BFB602E0E8FB8A1CDA0CEC3C6BDE07D` |
| 下脸接触表 `shadow-bias-lower-face-20261114T103956081Z.png` | `3772666980072F0F434C1162B9A09A55D41FC006F9E2B9DDA4B1E30471D1AA27` |

`read_shadow_bias_capture.py --report <原始报告>` 自动选择同 timestamp 的冻结映射，复核全部输入、raw／EXR、相机／pose／visibility／caster 集合／bias 来源与记录差值。`read_shadow_bias_pairs.py --report <原始报告>` 复核冻结输入和图像身份，重算成对全图与固定 ROI。两者只读取已有文件并输出 Research 派生结果，均不会启动 Unity／GPU。

下脸接触表从原始 PNG 的 `(285,300)–(485,425)` 区域逐像素裁取，以 2 倍 nearest 放大；黄框表示固定数值 ROI，标签／黄框仅属于派生接触表。原始 raw、EXR、PNG 与原始报告没有覆盖改写。原始静态 CPU JSON 保留 `newGpuCaptureExecuted=false`，如实表示它产生于本轮 GPU 之前；不能改写该历史记录来冒充 GPU 结果。

# 证据标准与当前集成基线

更新：2026-11-16。本页整理既有源代码、场景、材质及运行报告，本次归档没有重新运行 Unity。当前有效验收汇总为[查看器 Validation](../../../ZMD_viewer/Documentation~/Validation.md)，详细旧报告保留各自执行时身份与结果。

## 六个独立证据轴

| 轴 | 通过的最小条件 | 不可推出的结论 |
| --- | --- | --- |
| S 来源身份 | build/capture/event/程序 hash 与原始 DTO/CB/纹理身份可追溯 | 文件名像原作不等于来源闭合 |
| R 资源保真 | 原 block、mip、布局、format、sRGB、ST/keyword/state 保留；保存后重载 | PNG 看起来一样不等于原 payload；资源不等于消费 |
| A 算法对照 | 未改原 oracle、固定输入/容差、正负控制；明确 VS/PS 与采样/精度范围 | helper 正确不等于材质 caller 或屏幕生产者正确 |
| I 实时集成 | 活动相机/当前帧真正执行；资源生产/消费一致；A/B 可见且方向正确 | feature 在 RendererData 列表里不等于执行 |
| P 持久与运行 | 保存重开、普通启动 API、实际 Player、自然 Animator、无运行错误 | batch 强制 API 成功不等于 Hub 普通打开成功 |
| V 游戏视觉 | 同镜头、同姿态、同曝光、同资源版本的游戏参考与差异分析 | 单张美观截图、网页近似、自动指标或总像素相近不等于整帧一致 |

“原生算法 + URP 适配”可同时拥有 S/A 和 I/P 证据；适配边界必须继续显式列出。没有选择 V 的报告不得改写为视觉完全一致。

## 可复核基线

下表的 `TestResults/` 相对于仓库根的唯一预览工程 `Tests~/ZMD_viewer/UnityProject`。报告内历史绝对路径保留原样，必要时按下方映射寻找同一文件，不能修改冻结 hash 来使旧路径看似从未存在。

| 证据 | 已记录结果 | 范围 |
| --- | --- | --- |
| `MaterialChecks/material-checks-whole-ps-snapshot-pass.json` | 603 断言/154 生产材质采样，另有 3 次独立 screen Load GPU oracle | 状态/编译/有限值/功能/数值混合断言，不是 603 个独立公式 |
| [WholePsSnapshotAudit](../Archive/2026-11/WholePsSnapshotAudit.md) | 同源码快照 83 生产 VS + 149 raw-varying fixture；maxAbs 2.3841858e-7 / 4.7683716e-7 | 所选 8 个 PS 的受控输入；149 条中适配 VS 明确标记；不验证原模型整帧 |
| [NativeSurfaceMipBiasContract](../Archive/2026-11/NativeSurfaceMipBiasContract.md) | 100 draw/400 观测，Disable/ForceEnable 各自通过；独立原生 bias=-1 | 实际多 mip 与 sampler 合同；不把捕获 -1 写到 URP 全局 |
| `FormalCapabilities-20261116-v8/capability-preview.json` | 保存重开；AO10、DoF11、Overlay3、role9、punctual16，HairT 独立1 draw；材料文件不变 | 女管原场景、两个验证分辨率；A/B 有贡献，不声称游戏整帧像素等价 |
| `OrdinaryStartup-20261116-v9/` | 无 API override 的 D3D11；原保存 scene hash 不变；1279×899 的 AO 差异 89,252 像素 | 修复 Hub 普通启动 D3D12 导致 feature 被拒绝及 odd Game-view 尺寸问题 |
| `PlayerValidation-20261116-v12-ordinary-api/` | 普通 D3D11；自然原动作 4.200924 秒；当前相机/帧能力有效；MC1 五组；runtimeErrors 空 | 原工程迁移前的 Player 基线；不代替后续 Viewer 整合验收 |
| [v13 当前交付](../../../ZMD_viewer/Documentation~/Validation.md) | Build、Viewer 控制及采样画面、当前 native 能力与五组 MC1 回归通过 | 唯一外层工程、保存的 D3D11；24 动作为 3 基准 + 21 用户 FBX 派生，原生 VFS 可播仍为 0 |
| `EditorStartup/ordinary-game-camera.json` | 普通交互 Editor Game 相机 3840×2160，allCapabilitiesCurrent=true | 是 Game 输出，不是 Scene View 或 Inspector 材质小窗 |

材质报告 SHA256：`48FCBC2875D5D43830F7ACDDD48DFD71DE64D198679D1874C229F0FC75D1C95B`。所有细项 fixture 数量保留在其原审计中；不得将不同快照/不同层次的数字相加成为覆盖率。

## 迁移映射与历史状态

| 历史路径/结论 | 当前解释 |
| --- | --- |
| `Tests~/ZMD_URP/UnityProject`、中间路径 `ZMD_viewer/Tests~/UnityProject` | 唯一原工程现位于仓库根 `Tests~/ZMD_viewer/UnityProject`，处于两个 UPM 根以外；不是新建副本 |
| `Tests~/ZMD_URP/Research` | 原 shader 算法研究仍留在原位置；不因工程迁移而重新提取/复制一份 |
| 较早“Overlay 未实现 / role producer 缺失 / punctual 白图” | 对当时快照成立；当前正式能力看 FeatureIntegration、TechnicalAudit/03 和 v13 验收，不反改旧原证据 |
| 较早“当前 post 为 Neutral / 尚无 AO/DoF” | 属于历史 preview；当前正式 Display、AO、DoF 接入及其适配见各项集成文档 |
| `PunctualVisibilityFeature` 的 NoCastOcclusion | 仍是明确可用的退化策略；当前真正遮挡由 CharacterShadow feature 提供，旧 publisher 不得覆盖它 |

## 更新记录必须包含

1. 技术 ID、受影响的源码及 source hash、资源版本/角色/variant、使用的工程/scene。
2. 输入和输出域、纹理格式、sampler、精度、图内 ordering、对象/相机/帧身份。
3. 预声明 fixture/expected/容差、负例、失败现场与修复前后报告路径。
4. 实际普通启动 API 与 override 标记；自然动作采样时长；保存重开/Player。
5. 哪个证据轴被推进、哪个适配或未支持分支仍存在。

D3D11 非 XR、非 MSAA、完整 viewport 的 base Game camera 是现有主要验收域。修改支持域需新增案例；不能仅删除运行时 guard 就宣布支持 D3D12、XR、stacked camera 或任意动态分辨率。

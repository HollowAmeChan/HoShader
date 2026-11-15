# 原前向八 draw 的实际 Unity 对照

2026-11-15。此项验证隔离 Research 原程序适配器，不代表基础 UPM 的普通材质已经自动接入该完整协调器，也不构成原游戏同帧整景验收。

## 最后六字差异的来源

V14 原生对照修复了 draw85 的 sampler ABI，但其比较采样器仍设为 D3D11 `GreaterEqual`。自有隐藏 Unity 编辑器在 draw79 HDR、draw79 motion 和 draw85 HDR 后的原生插件回调实际读出 `ComparisonFunc=5`，即 `Greater`。因此“V14 只差六个 HDR 字”并不是同状态下的着色器差异。

V15 只把原生比较函数从 7 改为 5。原 VS/PS、IA、完整 CB、palette、SRV 输入、其余 sampler 字段和渲染状态全部保留；没有改材质公式、贴图或容差。root 串行实际执行后，独立比较结果为：

| 产品 | 对照结果 |
| --- | --- |
| draw78–85 每次累计 HDR 原始存储字 | 八次全部零差；原始 DXBC 与候选两侧均对上实际 Unity。 |
| 每次累计 motion 完整图 SHA | 八次全部相同。原生侧未逐次保存 motion raw，故此行是完整图 SHA 核对。 |
| 最终 R11 HDR / R10 motion / D32 depth / S8 的 uint32 导出 | 四产品原始文件逐字零差。 |
| 实际 Unity CB / VB | 36 个完整 CB、9 个 VB 与对应输入逐字相同。 |
| 实际 Unity 编译诊断 | 无。既有编译 shader 复用，状态探针不重新编译 32 个 shader。 |

实际覆盖为固定输入下的 649662 个角色像素。历史 V14 和 Unity 实际报告中原有的失败状态不重写；新参考及独立报告解释了失败参考的状态问题。

## 范围限制

- 原生插件只观察自有测试编辑器，没有游戏访问、注入、抓帧、桌面或输入控制。
- 回调执行时 Unity 已清空 PS SRV。CPU 纹理绑定、输入哈希和结果一致，不等于观察到了 draw 时的 SRV view。
- 没有 Unity 每次绘制后的独立 depth/stencil raw，只有最终真实 raw；不把最终四产品相同扩大为逐 draw depth/stencil 读回。
- 输入是明确的原 014649 相机与固定 061736 姿态组合，使用已列明的源纹理和阴影控制。它不是两份捕获之间不存在差别的声明，也不是完整游戏帧重放。
- 真 Unity 顶点 physical-varying 门禁另已核验八 draw 全部 50588 个顶点及 1512348 个输出字；它不能独立代替本项片元、采样和实际输出对照。
- 连续自然动画、统一当前相机深度参数、完整墙地环境和时域后期仍分别验收。

## 本机证据

以下路径相对 `Tests~/ZMD_URP/`，大体积原始输出不随包分发。

| 文件 | SHA256 |
| --- | --- |
| `Research/UnityForwardActualBindingsV1_20261115/IndependentActualAudit-v1/independent-actual-forward-bindings-audit-v1.json` | `4EC8822736785548E1343AC742F3B70CE7D6B93F0D9BDB0EDC5CCDB6B406AD1B` |
| `Research/NativeForwardSamplerGreaterControlV15_20261115/independent-actual-forward-greater-audit-v15.json` | `838925EB4FD3F8E5723EC298AEF4CB9B019443CB54406AA949B0564AB99AE6E3` |
| `Research/NativeForwardSamplerGreaterControlV15_20261115/correct-abi-gt-native-reference-v15.json` | `7CF4B5194305EA0BF32790217C43FAEB44B0F736474E210C4E6C64518125416B` |

实际 Unity 输出位于 `UnityProject/TestResults/ForwardActualBindings-20261115-v1`；V15 原生实际输出位于 `Research/NativeForwardSamplerGreaterControlV15_20261115/Execution-20261115-1726-v15`。旧六字严格门槛未放宽，差异因实际状态一致而清零。

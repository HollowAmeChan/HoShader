# Shader 逆向下一步

更新日期：2026-11-21。当前目标是把锁暝角色的材质表面和可以在标准 URP
Forward pass 内完成的光照先闭合；独立 Renderer Feature 才能提供的阴影、AO、SSR、
曝光和最终合成暂不启用。

## 已落地的第一段

`Runtime/Shaders/Character/WuwaCharacterURP.shader` 是第一版可调 Forward 消费者：

- 复用已逐值取证的 Body packed normal 解码和 tangent-space 到 world-space 的 TBN。
- 使用 `MainTex`、`FTM`、`N`、`RGID` 的显式槽位，直接采样原始底色和法线输入。
- 用标准 URP 主光、SH ambient、wrapped diffuse、简单高光和 rim 项完成可见表面。
- `_WuwaEnableShadow`、`_WuwaEnableAO`、`_WuwaEnableSSR`、`_WuwaEnableExposure` 默认是 `0`。打开它们只走预留接口，不代表原游戏的
  shadow map 或 AO pass 已还原。

`WuwaCharacterLighting.hlsl` 把 direct light、shadow attenuation 和 AO 接口分开，
便于后续把 WWMI 的独立 pass 接回同一个表面结果。Viewer 仍默认使用
`SurfaceInputs` 诊断材质，避免把这版基线误报成原游戏最终画面。

Viewer 现在默认进入 Forward 材质模式；材质诊断下拉框的第 0 项就是
`总和还原 / Full recovered`，原来的 0–10 共 11 项诊断仍保留在后面。
选择任意诊断项会临时切换回诊断材质，重新选择第 0 项再回到 Forward。Unity 菜单 `HoShader > WUWA > Use Forward Character Shader`
仍可为七个材质创建本地 Forward 资产，保存到忽略的 `Assets/WuwaPreview/Materials/Forward`；
`Restore Diagnostic Character Materials` 可恢复场景源材质。切换后的四个独立特性开关仍为 0。

Up preshader 已把 `DecodeShadowThreshold=0.5`、`DecodeSpecThreshold=0.9`、
`SolidShadowStrength=0.1`、`ToonRimWidth=0.05` 接入 Forward 材质常量；这轮只接入
可在普通材质 pass 内验证的 toon band/rim，尚未声称完成游戏内最终 deferred 对齐。
固定画面检查保留在 `D:\WUWA_unpack\work\viewer-validation\forward-material-view.png`。

## 证据边界

锁暝六个材质的 Material CB 位于 `b4`，Eye 位于 `b5`；12 个主表面 VS/PS 已与
WWMI shader hash 精确匹配，且 2,141 项 preshader 输出与实帧 Material CB 在 `1e-5`
内闭合。主表面 PS 写入七个 MRT，因此它们本身不是最终屏幕颜色。

下一轮要把以下输入逐项绑定到 Forward 版本：

1. 从每个叶材质的 preshader / texture binding 建立 BaseColor、Mask、Normal、Region
   的真实参数表，避免把 Body 合同套到 Hair、Face、Eye。
2. 用 GBuffer consumer A/B 的取证结果校准 diffuse、rim、specular 和 region 分支。
3. 单独记录 shadow/AO/SSR/exposure 的 resource、write epoch 和 shader，先保持接口关闭。

原始 DXBC、反编译 HLSL、Material JSON、lighting trace 和固定参考帧位于
`D:\WUWA_unpack\work\material-research`；该目录是本地证据，不进入 UPM。

本轮 lighting trace 已确认 fullbody draw 195 (`a718cc4513776c30`) 与 draw 197
(`5da634325e406e1a`) 是 GBuffer consumer，draw 175 (`2c282223`) 产生独立 AO
资源。它们的 deferred accumulation、projected-depth、AO、SSR 和 exposure 消费不能
直接塞进角色材质；逐行审计见 `D:\WUWA_unpack\work\shader-reverse-next\lighting-reverse.md`。

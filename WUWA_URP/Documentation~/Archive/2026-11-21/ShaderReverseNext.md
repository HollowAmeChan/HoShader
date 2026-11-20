# Shader 逆向下一步

更新日期：2026-11-21。当前目标是把锁暝角色的材质表面和可以在标准 URP
Forward pass 内完成的光照先闭合；独立 Renderer Feature 才能提供的阴影、AO、SSR、
曝光和最终合成暂不启用。

## 已落地的原生材质分支

`Runtime/Shaders/Character/WuwaCharacterURP.shader` 按捕获材质分支重建当前 dry material MRT，并接入 toon-12 deferred consumer 的角色路径：

- 复用已逐值取证的 Body packed normal 解码和 tangent-space 到 component-local native 的 TBN。
- 使用每个分区实际的 `MainTex`、`FTM`、`N`、`RGID`/HN/HM/SDF/Eye 纹理槽位。
- Body：连续双 RegionID、原始法线 TBN、skin/damage gate、区域 toon ramp、MatCap/EnvBRDF/spec、材质 shadow 与 subsurface。
- Hair/Bangs：三段 HairRamp 高光、HueShift、HM 掩码、逐材质 noise 与区域 ramp。
- Face：Head basis 镜像 SDF、区域 ramp 与材质 shadow。
- Eye：捕获视差、HeightLight、procedural/SecondLight、SDF 阴影。
- `_WuwaEnableShadow`、`_WuwaEnableAO`、`_WuwaEnableSSR`、`_WuwaEnableExposure` 默认是 `0`。打开它们只走预留接口，不代表原游戏的
  shadow map 或 AO pass 已还原。

`WuwaNativeCapture` 资产保存 7 个原始 Material/Primitive/Lighting CB；Binder 在运行时克隆材质后重新上传数组，并把抓帧角色世界旋转转换到 Viewer component-local basis。shadow atlas、screen AO、SSR、曝光接口默认关闭。

Viewer 现在默认进入 Forward 材质模式；材质诊断下拉框的第 0 项就是
`总和还原 / Full recovered`，原来的 0–10 共 11 项诊断仍保留在后面。
选择任意诊断项会临时切换回诊断材质，重新选择第 0 项再回到 recovered shader。菜单 `HoShader > WUWA > Update Native Materials` 根据本机 WWMI captures 重建忽略的常量资产和七份 Forward 材质。

三种 Body preshader 的 DecodeShadow/Spec、SolidShadow、Region、Roughness、MatCap
和 Ramp 参数均从 padded native CB 读取；Hair/Face/Eye 各自使用对应捕获 CB。
这轮只移植可在普通材质 pass 内完成的 dry toon consumer，尚未声称完成游戏内最终 deferred 对齐。
实际 URP/D3D11 七组中间输出位于 `D:\WUWA_unpack\work\viewer-validation\native-render-validation.json` 与 `native-*.exr/png`；当前截图只确认 shader 有效渲染，不作为整帧 parity 证据。

## 证据边界

锁暝六个材质的 Material CB 位于 `b4`，Eye 位于 `b5`；12 个主表面 VS/PS 已与
WWMI shader hash 精确匹配，且 2,141 项 preshader 输出与实帧 Material CB 在 `1e-5`
内闭合。主表面 PS 写入七个 MRT，因此它们本身不是最终屏幕颜色。

尚未闭合的原生分支：

1. 将两个 draw epoch 的顶点/骨骼流重建为 `Suoming_CapturedFullbody` / `Suoming_CapturedCloseup` 静态 Mesh；菜单 `HoShader > WUWA > Import WWMI Captured Poses` 可重建。
2. 在相同静态 pose/camera 下比对 captured 原始 MRT 与当前像素结果，继续记录颜色空间、纹理 mip、view basis 和量化误差。
3. Hair/Face 湿润、Face Sparkle、Cloth Sparkle/SecondColor、Up XingHen 等 active effect 尚未接入。
4. Screen-depth rim、shadow atlas、AO/SSR、曝光及后续合成保留为独立接口。

原始 DXBC、反编译 HLSL、Material JSON、lighting trace 和固定参考帧位于
`D:\WUWA_unpack\work\material-research`；该目录是本地证据，不进入 UPM。

本轮 lighting trace 已确认 fullbody draw 195 (`a718cc4513776c30`) 与 draw 197
(`5da634325e406e1a`) 是 GBuffer consumer，draw 175 (`2c282223`) 产生独立 AO
资源。它们的 deferred accumulation、projected-depth、AO、SSR 和 exposure 消费不能
直接塞进角色材质；逐行审计见 `D:\WUWA_unpack\work\shader-reverse-next\lighting-reverse.md`。
